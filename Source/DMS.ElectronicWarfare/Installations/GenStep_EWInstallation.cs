using System;
using System.Collections.Generic;
using System.Linq;
using Fortified;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Grid plans use x,y from the top left of the sheet, before rotation.</summary>
public sealed class EWLayoutDef : Def
{
    public int width, height, points, perimeterLines;
    [NoTranslate] public string roster, patrolPriority;
    [NoTranslate] public List<string> walls = new(), frames = new(), patrols = new(), aprons = new();
    [NoTranslate] public List<string> serviceRoads = new(), cameras = new();
    [NoTranslate] public string doors, passages, vault, terminals, realityAnchors, archives, supplies, scanners;
    [NoTranslate] public string sentries, cannons, posts, loadingBays, largeTowers, smallTowers;
    [NoTranslate] public string yards, wreckSites, lightBerths, mediumBerths, heavyBerths;
    [NoTranslate] public string supplyRoles, armaments;
    [NoTranslate] public string controlRooms, dataRooms, workshops, stores, crewRooms, powerRooms;

    // Roster order: fixed posts, ground patrols, then separate Falcon flights.
    internal static readonly (string name, int power)[] Kinds =
    {
        ("Tarbosaurus", 500), ("Gravekeeper", 400), ("Iguana", 300),
        ("Dogge", 100), ("Soldat", 40), ("Hyrax", 20), ("Falcon", 20)
    };
    internal int[] Counts => roster.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
    internal int[] Priorities => patrolPriority.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
    internal List<string> InventoryRoles => (supplyRoles + " " + armaments)
        .Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
    internal static IEnumerable<IntVec3> Parse(string line)
    {
        if (line.NullOrEmpty()) yield break;
        foreach (string token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var xy = token.Split(',');
            yield return new IntVec3(int.Parse(xy[0]), 0, int.Parse(xy[1]));
        }
    }

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var error in base.ConfigErrors()) yield return error;
        if (Counts.Length != Kinds.Length || Counts.Any(i => i < 0) || Counts.Take(3).Sum() != Parse(posts).Count())
            yield return "Invalid EW garrison roster";
        if (patrols.Count == 0 || patrols.Any(p => Parse(p).Count() < 2)) yield return "Missing patrol route";
        if (patrolPriority.NullOrEmpty() || Priorities.Length != patrols.Count || Priorities.Any(x => x <= 0))
            yield return "Every patrol route needs a positive priority";
        if (Parse(vault).Any() != (Parse(terminals).Count() is 2 or 3)) yield return "Invalid vault configuration";
        var anchors = Parse(realityAnchors).ToList();
        if (anchors.Count != (points >= 20000 ? 3 : 0) || anchors.Distinct().Count() != anchors.Count ||
            (anchors.Count > 0 && anchors.Count != Parse(terminals).Count()))
            yield return "High-tier installations need three distinct reality anchors, one per terminal.";
        if (perimeterLines < 1 || perimeterLines > walls.Count) yield return "Invalid perimeter length";
        if (aprons.Any(a => Parse(a).Count() != 2)) yield return "Each apron needs two corners";
        foreach (string line in cameras)
        {
            var pair = Parse(line).ToArray();
            if (pair.Length != 2 || pair[0].DistanceToSquared(pair[1]) != 1)
                yield return "Each EW camera needs a floor cell and an adjacent supporting wall: " + line;
        }
        if (supplyRoles.NullOrEmpty() || supplyRoles.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length != Parse(supplies).Count())
            yield return "Each supply point must specify its room use";
        var strings = new[] { doors, passages, vault, terminals, realityAnchors, archives, supplies, scanners,
            sentries, cannons, posts, loadingBays, largeTowers, smallTowers, yards, wreckSites,
            lightBerths, mediumBerths, heavyBerths,
            controlRooms, dataRooms, workshops, stores, crewRooms, powerRooms };
        foreach (var p in walls.Concat(frames).Concat(patrols).Concat(aprons).Concat(serviceRoads).Concat(cameras).Concat(strings).SelectMany(Parse))
            if (p.x < 0 || p.z < 0 || p.x >= width || p.z >= height) yield return "Out-of-bounds cell: " + p;
    }
}

public sealed class GenStep_EWInstallation : GenStep
{
    [NoTranslate] public string key;
    internal const string Fixtures = "DMS_EW_PlacedFixtures";
    internal const string Footprint = "DMS_EW_InstallationFootprint";
    internal const string Slab = "DMS_EW_InstallationSlab";
    public override int SeedPart => 87176503;

    public override void Generate(Map map, GenStepParams parms)
    {
        if (map.Parent is not EWInstallationSite site || site.coreLoot.NullOrEmpty()) return;
        var plan = DefDatabase<EWLayoutDef>.GetNamed("DMS_EW_Plan_" + key);
        new EWInstallationBuilder(map, site.Faction, plan).Build(key, site.coreLoot);
        site.buildingsAssigned = true;
    }

    // Keep the early structure step (400) so vanilla reserves the site before
    // landing and spawn selection. Plants (900) and chunks (970) come later.
    public override void PostMapInitialized(Map map, GenStepParams parms)
    {
        if (map.Parent is not EWInstallationSite ||
            !MapGenerator.TryGetVar<HashSet<IntVec3>>(Footprint, out var cells)) return;
        EWInstallationBuilder.ClearDebris(map, cells, MapGenerator.GetVar<HashSet<Thing>>(Fixtures));
        // A later ruin sketch can lay its own floor even inside a used rect.
        // Restore only the paved cells, never the surrounding cleanup margin.
        foreach (var c in MapGenerator.GetVar<HashSet<IntVec3>>(Slab))
            if (c.GetTerrain(map) != TerrainDefOf.Concrete)
                map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
    }
}

/// <summary>All generation state is scoped to a single map, never cached on a shared GenStep.</summary>
internal sealed partial class EWInstallationBuilder
{
    private readonly Map map;
    private readonly Faction faction;
    private readonly EWLayoutDef plan;
    private readonly Rot4 rotation;
    private readonly CellRect area;
    private readonly HashSet<IntVec3> walls = new(), reserved = new(), streets = new();
    private readonly HashSet<IntVec3> ground = new(), indoor = new(), clearance = new();
    private readonly List<List<IntVec3>> rooms = new();
    private readonly HashSet<Thing> fixtures = new();
    private readonly List<IntVec3> sensors = new();
    private readonly List<CompPowerTrader> devices = new();
    private CellRect vault;
    private bool hasVault;
    private string siteKey;
    private static ThingDef Def(string name) => EWInstallationLoot.Item(name);

    internal EWInstallationBuilder(Map map, Faction faction, EWLayoutDef plan)
    {
        this.map = map;
        this.faction = faction;
        this.plan = plan;
        rotation = Rot4.Random;
        int width = rotation.IsHorizontal ? plan.height : plan.width;
        int height = rotation.IsHorizontal ? plan.width : plan.height;
        // Never crop a terminal or put a gun at the map edge. World site declares a 250-cell minimum.
        if (width + 12 > map.Size.x || height + 12 > map.Size.z)
            throw new InvalidOperationException("EW site received a map smaller than its minimum footprint: " + map.Size);
        int best = int.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            var center = i == 0 ? map.Center : map.Center + new IntVec3(Rand.RangeInclusive(-12,12), 0, Rand.RangeInclusive(-12,12));
            var candidate = CellRect.CenteredOn(center, width, height);
            if (!candidate.ExpandedBy(6).InBounds(map)) continue;
            int score = MapGenerator.UsedRects.Any(r => r.Overlaps(candidate)) ? width * height : 0;
            for (int z = candidate.minZ; z <= candidate.maxZ; z += 6)
                for (int x = candidate.minX; x <= candidate.maxX; x += 6)
                {
                    var c = new IntVec3(x, 0, z);
                    if (c.GetEdifice(map) != null || !c.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy)) score++;
                }
            if (score < best) { area = candidate; best = score; }
            if (score == 0) break;
        }
    }

    private IntVec3 Cell(IntVec3 p)
    {
        int x = p.x, z = plan.height - 1 - p.z;
        return rotation.AsInt switch
        {
            1 => new IntVec3(area.minX + z, 0, area.maxZ - x),
            2 => new IntVec3(area.maxX - x, 0, area.maxZ - z),
            3 => new IntVec3(area.maxX - z, 0, area.minZ + x),
            _ => new IntVec3(area.minX + x, 0, area.minZ + z)
        };
    }
    private IEnumerable<IntVec3> Cells(string line) => EWLayoutDef.Parse(line).Select(Cell);

    private void Trace(string line, HashSet<IntVec3> into)
    {
        var prev = IntVec3.Invalid;
        foreach (var dest in Cells(line))
        {
            if (prev.IsValid)
            {
                while (prev.x != dest.x || prev.z != dest.z)
                {
                    into.Add(prev);
                    if (prev.x != dest.x) prev.x += Math.Sign(dest.x - prev.x);
                    if (prev.z != dest.z) prev.z += Math.Sign(dest.z - prev.z);
                }
            }
            prev = dest;
            into.Add(dest);
        }
    }

    internal void Build(string key, List<Thing> payload)
    {
        siteKey = key;
        MapGenerator.UsedRects.Add(area);
        MapGenerator.SetVar(GenStep_EWInstallation.Fixtures, fixtures);
        foreach (string line in plan.walls.Concat(plan.frames)) Trace(line, walls);
        foreach (string line in plan.patrols) Trace(line, streets);
        var doors = Cells(plan.doors).ToHashSet();
        var terminals = Cells(plan.terminals).ToList();
        hasVault = terminals.Count > 0;
        if (hasVault)
        {
            vault = CellRect.CenteredOn(Cells(plan.vault).Single(), 11, 11);
            reserved.UnionWith(vault);
            reserved.UnionWith(vault.ExpandedBy(1).EdgeCells);
        }
        foreach (var pos in terminals.Concat(Cells(plan.archives)).Concat(Cells(plan.supplies)))
            reserved.Add(pos);
        var passages = Cells(plan.passages).ToHashSet();
        walls.UnionWith(doors);
        walls.UnionWith(passages);
        walls.ExceptWith(reserved);
        PrepareGround();

        // Both checkpoint shutters and interior doors use the garrison's access rules.
        var shutter = ThingDef.Named("DMS_RollingDoor_Single");
        foreach (var pos in walls)
        {
            if (doors.Contains(pos))
                Place(shutter, pos, rot: walls.Contains(pos + IntVec3.East) ? Rot4.South : Rot4.East);
            else if (passages.Contains(pos))
                Place(ThingDefOf.Door, pos, ThingDefOf.Steel);
            else
                Place(ThingDefOf.Wall, pos, ThingDefOf.Steel);
        }
        foreach (var pos in doors.Concat(passages))
            foreach (var d in GenAdj.CardinalDirections) clearance.Add(pos + d);
        foreach (var pos in Cells(plan.supplies).Concat(Cells(plan.archives)))
            foreach (var d in GenAdj.AdjacentCells) clearance.Add(pos + d);
        if (hasVault)
        {
            var gate = vault.CenterCell + new IntVec3(0,0,-5).RotatedBy(rotation);
            EWVault.Build(map, faction, vault, gate, terminals);
            foreach (var c in terminals)
                foreach (var d in GenAdj.CardinalDirections) reserved.Add(c+d);
        }
        RoofRooms();
        MarkLoadingBays();
        PlaceRealityAnchors(terminals);
        PlaceDefenses();
        ConnectPower();
        Supply(payload);
        Furnish();
        StockShelves();
        DressYards();
        SpawnGuards();
    }

    internal static void ClearDebris(Map map, IEnumerable<IntVec3> cells, HashSet<Thing> keep = null)
    {
        foreach (var c in cells)
        {
            var things = c.GetThingList(map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                var t = things[i];
                if (keep?.Contains(t) == true) continue;
                // The Ideology road debris and junk scatterers may ignore UsedRects.
                bool derelict = t is Building && t.Faction == null && t.def.destroyable &&
                    (t.def.defName.StartsWith("Ancient", StringComparison.Ordinal) ||
                     t.def == ThingDefOf.SteamGeyser || t.def.building.isNaturalRock);
                if (derelict || t is Plant or Filth || t.def.IsWithinCategory(ThingCategoryDefOf.Chunks))
                    t.Destroy(DestroyMode.Vanish);
            }
        }
    }

    private List<IntVec3> Flood(IEnumerable<IntVec3> seeds, HashSet<IntVec3> blocked)
    {
        var cells = new List<IntVec3>();
        void Visit(IntVec3 c)
        {
            if (area.Contains(c) && blocked.Add(c)) cells.Add(c);
        }
        foreach (var c in seeds) Visit(c);
        for (int i = 0; i < cells.Count; i++)
            foreach (var d in GenAdj.CardinalDirections) Visit(cells[i] + d);
        return cells;
    }

    private void PrepareGround()
    {
        // Close the open entrance lanes only for the paving mask. Preserve the
        // original landscape in the corners outside the irregular perimeter.
        var perimeter = new HashSet<IntVec3>();
        Trace(string.Join(" ", plan.walls.Take(plan.perimeterLines)) + " " + plan.walls[0].Split(' ')[0], perimeter);
        var outside = Flood(area.EdgeCells, perimeter).ToHashSet();
        ground.UnionWith(area.Where(c => !outside.Contains(c)));
        foreach (var apron in plan.aprons)
        {
            var corners = Cells(apron).ToArray();
            ground.UnionWith(CellRect.FromLimits(corners[0], corners[1]));
        }
        ground.UnionWith(walls);
        ground.UnionWith(streets);
        ground.UnionWith(reserved);
        // One slab across rooms, vault, courtyards and roads. Guard routes
        // are not paths to paint on the ground or reveal to the player.
        var pad = new HashSet<IntVec3>(ground);
        foreach (var c in ground)
            foreach (var d in GenAdj.AdjacentCells) pad.Add(c + d);
        MapGenerator.SetVar(GenStep_EWInstallation.Footprint, pad);
        MapGenerator.SetVar(GenStep_EWInstallation.Slab, ground);
        ClearDebris(map, pad);
        foreach (var c in pad)
        {
            if (c.Roofed(map)) map.roofGrid.SetRoof(c, null);
            var edifice = c.GetEdifice(map);
            if (edifice?.def.building is { isResourceRock: true })
                edifice.Destroy(DestroyMode.Vanish);
            var terrain = c.GetTerrain(map);
            if (terrain.IsWater || !terrain.affordances.Contains(TerrainAffordanceDefOf.Heavy))
                map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
            if (ground.Contains(c))
                map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
        }
    }

    private void RoofRooms()
    {
        // Trace actual compartments, including the new partitions. Their spans
        // are checked against vanilla's 6.9-cell roof limit in the plan tests.
        var seen = new HashSet<IntVec3>(walls);
        if (hasVault) seen.UnionWith(vault);
        Flood(area.EdgeCells, seen);
        foreach (var c in area)
        {
            if (seen.Contains(c)) continue;
            var room = Flood(new[] { c }, seen);
            rooms.Add(room);
            indoor.UnionWith(room);
            foreach (var v in room)
                map.roofGrid.SetRoof(v, RoofDefOf.RoofConstructed);
        }
        foreach (var c in walls)
            if (GenAdj.AdjacentCells.Any(d => indoor.Contains(c + d)))
                map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
    }

    // Assign ownership before SpawnSetup registers doors, power and storage with the map.
    internal static Thing MakeBuilding(ThingDef def, Faction faction, ThingDef stuff = null)
    {
        var thing = ThingMaker.MakeThing(def, stuff);
        if (def.CanHaveFaction) thing.SetFactionDirect(faction);
        return thing;
    }

    private Thing Place(ThingDef def, IntVec3 pos, ThingDef stuff = null, Rot4? rot = null)
    {
        var thing = MakeBuilding(def, faction, stuff);
        var placed = GenSpawn.Spawn(thing, pos, map, rot ?? Rot4.North, WipeMode.VanishOrMoveAside);
        if (placed?.def.defName.StartsWith("Ancient", StringComparison.Ordinal) == true)
            fixtures.Add(placed);
        return placed;
    }

    private bool Free(IntVec3 c) => area.Contains(c) && !reserved.Contains(c)
        && c.GetEdifice(map) == null && c.Standable(map) && c.GetFirstPawn(map) == null;

    private IntVec3 Nearby(IntVec3 anchor, float radius, Predicate<IntVec3> accept)
    {
        foreach (var c in GenRadial.RadialCellsAround(anchor, radius, true))
            if (area.Contains(c) && accept(c)) return c;
        return IntVec3.Invalid;
    }

    private void MarkLoadingBays()
    {
        var paint = DefDatabase<ColorDef>.GetNamed("Structure_OrangePastel");
        foreach (var center in Cells(plan.loadingBays))
        {
            // A continuous U-shaped loading line, open towards the apron.
            for (int x = -4; x <= 4; x++)
                for (int z = -2; z <= 2; z++)
                {
                    if (Math.Abs(x) != 4 && z != 2) continue;
                    var c = center + new IntVec3(x, 0, z).RotatedBy(rotation);
                    if (ground.Contains(c) && !c.Roofed(map))
                        map.terrainGrid.SetTerrainColor(c, paint);
                }
        }
    }

    private int Zone(IntVec3 c)
    {
        if (siteKey == "array") return 0;
        if (sensors.Count == 0)
            return (c.x < area.CenterCell.x ? 0 : 1) + (c.z < area.CenterCell.z ? 0 : 2);
        int best = 0;
        for (int i=1; i<sensors.Count; i++)
            if (c.DistanceToSquared(sensors[i]) < c.DistanceToSquared(sensors[best])) best = i;
        return best;
    }

    // Preserve each kind's share of the base budget when CE or another patch
    // changes combatPower (notably the 950-point Tarbosaurus). Fill rounding
    // gaps with the cheapest *eligible* patroller, never introduce new kinds.
    private int[] AdjustRoster(PawnKindDef[] kinds)
    {
        var counts = plan.Counts;
        float allocated = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] == 0) continue;
            float cost = Math.Max(1f, kinds[i].combatPower);
            int n = Math.Max(1, (int)Math.Round(counts[i] * EWLayoutDef.Kinds[i].power / cost));
            counts[i] = i < 3 ? Math.Min(counts[i], n) : n;
            allocated += cost * counts[i];
        }
        var patrol = Enumerable.Range(3, counts.Length - 3).Where(i => counts[i] > 0)
            .OrderBy(i => kinds[i].combatPower).ToList();
        foreach (int i in patrol)
        {
            float cost = Math.Max(1f,kinds[i].combatPower);
            int excess = Math.Min(counts[i] - 1, (int)Math.Floor((allocated - plan.points) / cost));
            if (excess <= 0) continue;
            counts[i] -= excess;
            allocated -= excess * cost;
        }
        if (allocated < plan.points)
        {
            int i = patrol[0];
            counts[i] += (int)Math.Ceiling((plan.points-allocated)/Math.Max(1f,kinds[i].combatPower));
        }
        return counts;
    }

    private void SpawnGuards()
    {
        var priorities = plan.Priorities;
        var routes = plan.patrols.Select((line, i) => PatrolPath(line, priorities[i]))
            .Where(r => r.points.Count >= 2).ToList();
        var kindsByRole = EWLayoutDef.Kinds.Select(k => PawnKindDef.Named("DMS_Mech_" + k.name)).ToArray();
        var counts = AdjustRoster(kindsByRole);
        List<PawnKindDef> Roster(int start, int end)
        {
            var kinds = new List<PawnKindDef>();
            for (var i = start; i < end; i++)
                if (counts[i]>0)
                    kinds.AddRange(Enumerable.Repeat(kindsByRole[i],counts[i]));
            kinds.Shuffle();
            return kinds;
        }
        var heavy = Roster(0,3);
        var posts = Cells(plan.posts).ToList();
        if (posts.Count > heavy.Count) posts.Shuffle();
        int actual = 0;
        Pawn Spawn(PawnKindDef kind, IntVec3 anchor, bool patrol = false)
        {
            // Keep a newly arrived team in the same room as its first waypoint.
            // Never put two members on one tile, even in a narrow passage.
            bool InSight(IntVec3 c) => Free(c) && ground.Contains(c) && indoor.Contains(c) == indoor.Contains(anchor) &&
                GenSight.LineOfSight(anchor, c, map, skipFirstCell: true);
            var pos = patrol ? Nearby(anchor, 5, c => InSight(c) &&
                GenAdj.AdjacentCells.All(d => (c + d).GetFirstPawn(map) == null)) : IntVec3.Invalid;
            if (!pos.IsValid) pos = Nearby(anchor, 6, InSight);
            if (!pos.IsValid) pos = Nearby(anchor, 25, Free);
            if (!pos.IsValid) throw new InvalidOperationException("EW: blocked deployment at "+anchor);
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer,
                map.Tile, forceGenerateNewPawn: true, canGeneratePawnRelations: false, worldPawnFactionDoesntMatter: true));
            GenSpawn.Spawn(pawn, pos, map, Rot4.South, WipeMode.VanishOrMoveAside);
            actual += (int)kind.combatPower;
            return pawn;
        }
        for (int i=0;i<heavy.Count;i++)
        {
            var guard = Spawn(heavy[i],posts[i]);
            EWGuardAI.Assign(map,faction,new List<Pawn> {guard},null,true,Zone(guard.Position));
        }
        EWPatrolPlan.Distribute(routes, Roster(3, 6), Roster(6, 7));
        foreach (var route in routes)
        {
            for (int i = 0; i < route.teams.Count; i++)
            {
                var path = route.StaggeredPath(i);
                var members = route.teams[i].Select(kind => Spawn(kind, path[0], patrol: true)).ToList();
                EWGuardAI.Assign(map, faction, members, path, false, Zone(path[0]), route.checkpoints);
            }
        }
        ElectronicWarfareMod.Log($"Built {siteKey}: {actual}/{plan.points} points, {heavy.Count} posts, {counts.Skip(3).Sum()} patrols.");
    }

    // Long lanes need intermediate points to stagger squads. Follow an open
    // path back through its bends instead of taking a shortcut to its start.
    private EWPatrolPlan PatrolPath(string path, int priority)
    {
        var marks = Cells(path).ToList();
        var circuit = new EWPatrolPlan(priority);
        var result = circuit.points;
        void AddPoint(IntVec3 c, bool checkpoint = false)
        {
            var point = Nearby(c, 6, Free);
            if (!point.IsValid) return;
            if (checkpoint) circuit.checkpoints.Add(point);
            if (result.Count == 0 || result[^1] != point) result.Add(point);
        }
        AddPoint(marks[0], true);
        for (int i = 1; i < marks.Count; i++)
        {
            var a = marks[i-1];
            var b = marks[i];
            int steps = Math.Max(Math.Abs(a.x-b.x), Math.Abs(a.z-b.z));
            for (int t = 10; t < steps - 2; t += 10)
                AddPoint(new IntVec3(a.x + (b.x-a.x)*t/steps, 0, a.z + (b.z-a.z)*t/steps));
            AddPoint(b, true);
        }
        if (marks[0] == marks[^1] && result.Count > 1)
            result.RemoveAt(result.Count-1);
        else
            for (int i = result.Count-2; i > 0; i--) result.Add(result[i]);
        return circuit;
    }
}
