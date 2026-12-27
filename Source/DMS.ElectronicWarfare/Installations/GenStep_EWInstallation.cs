using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Grid plans use x,y from the top left of the sheet, before rotation.</summary>
public sealed class EWLayoutDef : Def
{
    public int width, height, points;
    [NoTranslate] public string roster, patrolMix;
    [NoTranslate] public List<string> walls = new(), frames = new(), patrols = new();
    [NoTranslate] public string doors, vault, terminals, archives, supplies, scanners;
    [NoTranslate] public string sentries, cannons, posts, containers, equipment, racks;

    internal static readonly string[] Kinds = { "Tarbosaurus", "Gravekeeper", "Iguana", "Dogge", "Soldat", "Falcon" };
    internal int[] Counts => roster.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
    internal int[][] Mix => patrolMix?.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(token => token.Split(',').Select(int.Parse).ToArray()).ToArray();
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
        var mix = Mix;
        if (mix != null && (mix.Length != patrols.Count || mix.Any(r => r.Length != 3) ||
            Enumerable.Range(0,3).Any(k => mix.Sum(r => r[k]) != Counts[k + 3])))
            yield return "EW patrol mix does not match roster";
        if (Parse(vault).Any() != (Parse(terminals).Count() is 2 or 3)) yield return "Invalid vault configuration";
        var strings = new[] { doors, vault, terminals, archives, supplies, scanners,
            sentries, cannons, posts, containers, equipment, racks };
        foreach (var p in walls.Concat(frames).Concat(patrols).Concat(strings).SelectMany(Parse))
            if (p.x < 0 || p.z < 0 || p.x >= width || p.z >= height) yield return "Out-of-bounds cell: " + p;
    }
}

public sealed class GenStep_EWInstallation : GenStep
{
    [NoTranslate] public string key;
    public override int SeedPart => 87176503;

    public override void Generate(Map map, GenStepParams parms)
    {
        if (map.Parent is not EWInstallationSite site || site.coreLoot.NullOrEmpty()) return;
        var plan = DefDatabase<EWLayoutDef>.GetNamed("DMS_EW_Plan_" + key);
        new EWInstallationBuilder(map, site.Faction, plan).Build(key, site.coreLoot);
    }
}

/// <summary>All generation state is scoped to a single map, never cached on a shared GenStep.</summary>
internal sealed class EWInstallationBuilder
{
    private readonly Map map;
    private readonly Faction faction;
    private readonly EWLayoutDef plan;
    private readonly Rot4 rotation;
    private readonly CellRect area;
    private readonly HashSet<IntVec3> walls = new(), reserved = new(), streets = new();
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
        PrepareGround();
        var steel = ThingDefOf.Steel;
        foreach (var pos in walls.Union(doors))
        {
            if (reserved.Contains(pos)) continue;
            bool isDoor = doors.Contains(pos);
            Place(isDoor ? ThingDefOf.Door : ThingDefOf.Wall, pos, steel, isDoor ? faction : null);
        }
        if (hasVault)
        {
            var gate = vault.CenterCell + new IntVec3(0,0,-5).RotatedBy(rotation);
            EWVault.Build(map, faction, vault, gate, terminals);
            foreach (var cell in vault) map.terrainGrid.SetTerrain(cell, TerrainDef.Named("MetalTile"));
            foreach (var c in terminals)
                foreach (var d in GenAdj.CardinalDirections) reserved.Add(c+d);
        }
        foreach (var cell in Cells(plan.cannons)) Powered("DMS_Turret_GateKeeper", cell);
        foreach (var cell in Cells(plan.sentries)) Powered("DMS_Turret_Sentry", cell);
        foreach (var cell in Cells(plan.scanners)) Powered("DMS_PerimeterScanner", cell);
        // An installation is already operating when the caravan arrives. Vanilla
        // otherwise waits up to 200 ticks to switch each new connector on.
        map.powerNetManager.UpdatePowerNetsAndConnections_First();
        foreach (var comp in devices)
        {
            if (comp is CompPowerPlant plant) plant.UpdateDesiredPowerOutput();
            else if (comp.PowerNet != null && !map.gameConditionManager.ElectricityDisabled(map))
                comp.PowerOn = true;
        }
        Furnish(plan.containers, "AncientCrate");
        Furnish(plan.equipment, "AncientMachine");
        Furnish(plan.racks, "AncientDisplayBank");
        RoofRooms(doors);
        Supply(payload);
        SpawnGuards();
    }

    private void PrepareGround()
    {
        var paved = TerrainDef.Named("PavedTile");
        var concrete = TerrainDef.Named("Concrete");
        foreach (var c in area.ExpandedBy(1))
        {
            var edifice = c.GetEdifice(map);
            if (edifice?.def.building is { isNaturalRock: true } or { isResourceRock: true }) edifice.Destroy();
            if (c.Roofed(map)) map.roofGrid.SetRoof(c, null);
            var plant = c.GetPlant(map);
            if (plant != null && plant.def.plant.IsTree) plant.Destroy();
            var terrain = c.GetTerrain(map);
            if (terrain.IsWater || !terrain.affordances.Contains(TerrainAffordanceDefOf.Heavy))
                map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
            if (walls.Contains(c) || reserved.Contains(c)) map.terrainGrid.SetTerrain(c, concrete);
            else if (streets.Contains(c)) map.terrainGrid.SetTerrain(c, paved);
        }
    }

    // Find enclosed rooms from the walls themselves. Only roof cells supported
    // by a nearby wall; leave the open parade ground and firing lanes uncovered.
    private void RoofRooms(HashSet<IntVec3> doors)
    {
        var outside = new HashSet<IntVec3>();
        var queue = new Queue<IntVec3>();
        void Visit(IntVec3 c)
        {
            if (!area.Contains(c) || walls.Contains(c) || doors.Contains(c) ||
                (hasVault && vault.Contains(c)) || !outside.Add(c)) return;
            queue.Enqueue(c);
        }
        foreach (var c in area.EdgeCells) Visit(c);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var d in GenAdj.CardinalDirections) Visit(current + d);
        }
        var floor = TerrainDef.Named("Concrete");
        foreach (var c in area)
        {
            if (outside.Contains(c) || (hasVault && vault.Contains(c))) continue;
            map.terrainGrid.SetTerrain(c, floor);
            if (GenRadial.RadialCellsAround(c, 5f, true).Any(w => walls.Contains(w) &&
                w.GetEdifice(map)?.def == ThingDefOf.Wall))
                map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
        }
    }

    private Thing Place(ThingDef def, IntVec3 pos, ThingDef stuff = null, Faction owner = null, Rot4? rot = null)
    {
        var thing = ThingMaker.MakeThing(def, stuff);
        if (def.CanHaveFaction && owner != null) thing.SetFactionDirect(owner);
        return GenSpawn.Spawn(thing, pos, map, rot ?? Rot4.North, WipeMode.VanishOrMoveAside);
    }

    private bool Free(IntVec3 c) => area.Contains(c) && !reserved.Contains(c)
        && c.GetEdifice(map) == null && c.Standable(map) && c.GetFirstPawn(map) == null;

    private IntVec3 Nearby(IntVec3 anchor, float radius, Predicate<IntVec3> accept)
    {
        foreach (var c in GenRadial.RadialCellsAround(anchor, radius, true))
            if (area.Contains(c) && accept(c)) return c;
        return IntVec3.Invalid;
    }

    private void Furnish(string line, string name)
    {
        var def = Def(name);
        if (def == null) return;
        foreach (var mark in Cells(line))
        {
            var pos = Nearby(mark, 2.8f, c => GenAdj.OccupiedRect(c,rotation,def.size).All(v => Free(v) && !streets.Contains(v)));
            if (pos.IsValid) Place(def, pos, null, null, rotation);
        }
    }

    private void Powered(string name, IntVec3 mark)
    {
        var def = Def(name);
        if (def == null) return; // DMS scanners only load with Royalty or Anomaly.
        var pos = Nearby(mark, 8, c => GenAdj.OccupiedRect(c,Rot4.North,def.size).All(Free));
        if (!pos.IsValid) throw new InvalidOperationException("EW: no space for " + name);
        Thing thing = Place(def, pos, null, faction);
        // An independent local power tap gives each emplacement a destructible supply.
        var tap = Nearby(pos, 5, c => Free(c) && !streets.Contains(c));
        if (!tap.IsValid) tap = Nearby(pos, 5, Free);
        if (!tap.IsValid) throw new InvalidOperationException("No free power junction next to " + name);
        var box = Place(Def("DMS_EW_Substation"), tap, null, faction);
        devices.Add(box.TryGetComp<CompPowerPlant>());
        if (thing.TryGetComp<CompPowerTrader>() is { } consumer) devices.Add(consumer);
        if (name == "DMS_PerimeterScanner")
        {
            sensors.Add(pos);
            EWGuardAI.RegisterScanner(thing, siteKey == "array" ? 0 : sensors.Count - 1);
        }
    }

    private void Supply(List<Thing> payload)
    {
        var targets = Cells(plan.archives).ToList();
        for (var i = 0; i < payload.Count; i++)
        {
            var pos = hasVault ? vault.CenterCell + new IntVec3(i % 3 - 1,0,i / 3) : targets[i];
            GenSpawn.Spawn(payload[i], pos, map, WipeMode.VanishOrMoveAside);
        }
        payload.Clear();
        var goods = new[] { "DMS_EW_BeaconDrone", "MedicineIndustrial", "ComponentIndustrial",
            "ComponentStamped", "ComponentSpacer", "Artifuscle", "Plasfiber", "MealSurvivalPack" };
        int index = 0;
        foreach (var cell in Cells(plan.supplies))
        {
            string choice = index++ == 0 ? goods[0] : goods.RandomElement();
            var def = Def(choice) ?? ThingDefOf.Steel;
            var item = ThingMaker.MakeThing(def);
            item.stackCount = Math.Min(def.stackLimit, choice == "ComponentSpacer" ? 1 : Rand.RangeInclusive(2,5));
            GenSpawn.Spawn(item,cell,map,WipeMode.VanishOrMoveAside);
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
        int[] vanilla = { 500, 400, 300, 100, 40, 20 };
        float allocated = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] == 0) continue;
            float cost = Math.Max(1f, kinds[i].combatPower);
            int n = Math.Max(1, (int)Math.Round(counts[i] * vanilla[i] / cost));
            counts[i] = i < 3 ? Math.Min(counts[i], n) : n;
            allocated += cost * counts[i];
        }
        var patrol = Enumerable.Range(3,3).Where(i => counts[i] > 0)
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
        var routes = plan.patrols.Select(PatrolPath).ToList();
        var fallback = routes.First(r => r.Count >= 2);
        var kindsByRole = EWLayoutDef.Kinds.Select(k => PawnKindDef.Named("DMS_Mech_" + k)).ToArray();
        var counts = AdjustRoster(kindsByRole);
        List<PawnKindDef> Roster(int start,int end)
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
        Pawn Spawn(PawnKindDef kind, IntVec3 anchor)
        {
            var pos = Nearby(anchor, 25, Free);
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
        var byRoute = routes.Select(_ => new List<PawnKindDef>()).ToArray();
        if (plan.Mix is { } mix)
        {
            // Scale the planned squads cumulatively so rounding never loses a guard.
            var baseline = plan.Counts;
            for (int role = 3; role < counts.Length; role++)
            {
                if (counts[role] == 0) continue;
                int total = 0, deployed = 0;
                for (int j = 0; j < routes.Count; j++)
                {
                    total += mix[j][role - 3];
                    int target = (int)Math.Round((double)total * counts[role] / baseline[role]);
                    byRoute[j].AddRange(Enumerable.Repeat(kindsByRole[role], target - deployed));
                    deployed = target;
                }
            }
        }
        else
        {
            int i = 0;
            foreach (var kind in Roster(3, 6)) byRoute[i++ % routes.Count].Add(kind);
        }
        for (int j = 0; j < routes.Count; j++)
        {
            var route = routes[j].Count >= 2 ? routes[j] : fallback;
            var team = byRoute[j];
            int groups = (team.Count + 3) / 4;
            for (int k = 0; k < groups; k++)
            {
                int offset = route.Count * k / groups;
                var path = route.Skip(offset).Concat(route.Take(offset)).ToList();
                var members = new List<Pawn>();
                for (int i = k * team.Count / groups; i < (k + 1) * team.Count / groups; i++)
                    members.Add(Spawn(team[i], path[0]));
                EWGuardAI.Assign(map, faction, members, path, false, Zone(path[0]));
            }
        }
        ElectronicWarfareMod.Log($"Built {siteKey}: {actual}/{plan.points} points, {heavy.Count} posts, {byRoute.Sum(r => r.Count)} patrols.");
    }

    // Long lanes need intermediate points to stagger squads. Follow an open
    // path back through its bends instead of taking a shortcut to its start.
    private List<IntVec3> PatrolPath(string path)
    {
        var marks = Cells(path).ToList();
        var result = new List<IntVec3>();
        void AddPoint(IntVec3 c)
        {
            var point = Nearby(c, 6, Free);
            if (point.IsValid && (result.Count == 0 || result[^1] != point))
                result.Add(point);
        }
        AddPoint(marks[0]);
        for (int i = 1; i < marks.Count; i++)
        {
            var a = marks[i-1];
            var b = marks[i];
            int steps = Math.Max(Math.Abs(a.x-b.x), Math.Abs(a.z-b.z));
            for (int t = 10; t < steps - 2; t += 10)
                AddPoint(new IntVec3(a.x + (b.x-a.x)*t/steps, 0, a.z + (b.z-a.z)*t/steps));
            AddPoint(b);
        }
        if (marks[0] == marks[^1] && result.Count > 1)
            result.RemoveAt(result.Count-1);
        else
            for (int i = result.Count-2; i > 0; i--) result.Add(result[i]);
        return result;
    }
}
