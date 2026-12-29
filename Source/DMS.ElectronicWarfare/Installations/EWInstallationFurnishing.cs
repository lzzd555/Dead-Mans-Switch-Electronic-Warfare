using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private void Furnish()
    {
        clearance.UnionWith(Cells(plan.posts));
        clearance.UnionWith(streets);
        var terminals = Cells(plan.terminals).ToHashSet();
        foreach (var c in terminals)
            foreach (var d in GenAdj.AdjacentCells) clearance.Add(c + d);

        // The main aisle and the floor around the loot pedestals stay clear.
        if (hasVault)
        {
            void Trim(string name, int x, int z, int turn)
            {
                var pos = vault.CenterCell + new IntVec3(x, 0, z).RotatedBy(rotation);
                var facing = new Rot4(rotation.AsInt + turn);
                var def = ThingDef.Named(name);
                foreach (var v in GenAdj.OccupiedRect(pos, facing, def.size))
                    if (!vault.Contains(v) || v.GetEdifice(map) != null || clearance.Contains(v)) return;
                Place(def, pos, rot: facing);
            }
            foreach (int side in new[] { -1, 1 })
            {
                int turn = side < 0 ? 1 : 3;
                Trim(Rack, side * 4, -3, turn);
                Trim(siteKey == "compute" ? "AncientDisplayBank" : Lockers, side * 4, 0, turn);
                Trim(Rack, side * 4, 3, turn);
                Trim(Screen, side * 2, 4, 2);
            }
        }

        // The index of the room in its authored list survives rotation and
        // serves as a repeatable variant, independent of reward RNG.
        var markers = new Dictionary<IntVec3, (WorkArea role, int index)>();
        void Assign(string line, WorkArea role)
        {
            int n = 0;
            foreach (var c in Cells(line)) markers.Add(c, (role, n++));
        }
        Assign(plan.controlRooms, WorkArea.Control);
        Assign(plan.dataRooms, WorkArea.Records);
        Assign(plan.workshops, WorkArea.Workshop);
        Assign(plan.stores, WorkArea.Stores);
        Assign(plan.crewRooms, WorkArea.Crew);
        Assign(plan.powerRooms, WorkArea.Power);
        var aisles = new HashSet<IntVec3>();
        foreach (var door in Cells(plan.doors).Concat(Cells(plan.passages)))
            foreach (var delta in GenAdj.CardinalDirections)
                if (indoor.Contains(door + delta)) aisles.Add(door + delta);
        foreach (var room in rooms)
        {
            var marker = room.Find(markers.ContainsKey);
            if (!markers.TryGetValue(marker, out var info)) continue;
            var exits = room.Where(aisles.Contains).ToList();
            bool transit = exits.Count > 2 || room.Any(streets.Contains);
            var layout = Design(info.role, info.index, transit, room.Any(terminals.Contains));
            DressRoom(room, marker, info.role, layout, info.index, exits, transit);
        }
    }

    private Program Design(WorkArea role, int n, bool transit, bool terminal)
    {
        Program Cycle(params Program[] options) => options[n % options.Length];
        if (role == WorkArea.Control)
        {
            if (siteKey is "relay" or "array") return Cycle(Signals, Watch, Signals, Intelligence);
            if (siteKey is "transfer" or "dispatch") return Cycle(Logistics, Watch, Briefing);
            return transit ? Cycle(Watch, Signals, Logistics) : Cycle(Briefing, Signals, Watch);
        }
        if (role == WorkArea.Records)
        {
            if (siteKey == "compute") return Cycle(Processing, Intelligence, Processing, Records);
            if (siteKey == "archives") return Cycle(Records, Intelligence, Records);
            if (siteKey is "relay" or "array") return Cycle(Signals, Processing, Intelligence);
            if (terminal) return Cycle(Intelligence, Processing);
            return siteKey == "blueprint" ? Cycle(PrintRoom, Records, Intelligence) : Cycle(Records, Processing, Intelligence);
        }
        if (role == WorkArea.Workshop)
        {
            return siteKey switch
            {
                "refit" => Cycle(MechRepair, TissueLab, Ward, Calibration),
                "blueprint" => Cycle(PrintRoom, Fabrication, Calibration),
                "range" => Cycle(Calibration, MechRepair, Fabrication),
                "compute" or "array" => Cycle(Cooling, Calibration, Fabrication),
                _ => Cycle(Fabrication, MechRepair, Calibration)
            };
        }
        if (role == WorkArea.Stores)
        {
            if (siteKey is "range" or "vault") return Cycle(Armoury, Warehouse, Armoury, TransitDepot);
            if (siteKey == "archives") return Cycle(Records, TransitDepot);
            return Cycle(TransitDepot, Warehouse, Armoury);
        }
        if (role == WorkArea.Crew)
        {
            if (siteKey == "refit") return Cycle(Ward, Changing, Mess);
            return transit ? Cycle(Changing, Mess) : Cycle(Bunks, Mess, Ward, Changing);
        }
        return siteKey == "compute" ? Cycle(Cooling, Substation, Cooling) : Cycle(Substation, Charging, Cooling);
    }

    private void KeepAisles(HashSet<IntVec3> room, List<IntVec3> exits)
    {
        // Connect entrances, real cabinet service positions and reward
        // approaches before testing any decorative island or wall block.
        foreach (var c in room)
            if (clearance.Contains(c) && c.GetEdifice(map) == null && !streets.Contains(c) && !exits.Contains(c))
                exits.Add(c);
        if (exits.Count < 2) return;
        var queue = new Queue<IntVec3>();
        var previous = new Dictionary<IntVec3, IntVec3> { [exits[0]] = exits[0] };
        queue.Enqueue(exits[0]);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var dir in GenAdj.CardinalDirections)
            {
                var next = c + dir;
                if (room.Contains(next) && !previous.ContainsKey(next) && next.GetEdifice(map) == null)
                {
                    previous.Add(next, c);
                    queue.Enqueue(next);
                }
            }
        }
        foreach (var exit in exits)
            for (var c = exit; c != exits[0] && previous.ContainsKey(c); c = previous[c])
                clearance.Add(c);
    }

    private void DressRoom(List<IntVec3> cells, IntVec3 marker, WorkArea role, Program layout, int variant,
        List<IntVec3> exits, bool transit)
    {
        var room = cells.ToHashSet();
        KeepAisles(room, exits);
        var open = cells.Where(c => c.Standable(map) && c.GetEdifice(map) == null).ToHashSet();
        var available = open.Where(c => !clearance.Contains(c) && !reserved.Contains(c)).ToHashSet();
        var edges = new List<(IntVec3 origin, Rot4 front)>();
        var islands = new List<(IntVec3 origin, Rot4 front)>();
        foreach (var c in cells)
        {
            if (!available.Contains(c)) continue;
            for (int i = 0; i < 4; i++)
            {
                var face = new Rot4(rotation.AsInt + variant + i);
                if (walls.Contains(c - face.FacingCell)) edges.Add((c, face));
                else islands.Add((c, face));
            }
        }
        int occupied = cells.Count - open.Count;
        int density = role switch
        {
            WorkArea.Stores => 48,
            WorkArea.Records => Math.Max(42, layout.Density),
            _ => layout.Density
        };
        int target = cells.Count * (density - (transit ? 4 : 0)) / 100;
        var fitted = new List<IntVec3>();
        bool Install(Suite suite, bool island = false)
        {
            var origin = IntVec3.Invalid;
            var front = Rot4.North;
            int best = int.MinValue;
            foreach (var (at, face) in island ? islands : edges)
            {
                if (!available.Contains(at)) continue;
                var right = new Rot4(face.AsInt + 1).FacingCell;
                var inward = face.FacingCell;
                bool fits = true;
                for (int x = 0; fits && x < suite.Width; ++x)
                {
                    var start = at + right * x;
                    if ((!island && !walls.Contains(start - inward)) ||
                        (island && !open.Contains(start - inward)) ||
                        !open.Contains(start + inward * suite.Depth))
                    {
                        fits = false;
                        break;
                    }
                    for (int z = 0; z < suite.Depth; ++z)
                        if (!available.Contains(start + inward * z)) { fits = false; break; }
                }
                if (!fits) continue;
                if (island)
                {
                    // Every free-standing bank has a service lane on all sides.
                    for (int z = 0; z < suite.Depth; ++z)
                        if (!open.Contains(at - right + inward * z) ||
                            !open.Contains(at + right * suite.Width + inward * z)) { fits = false; break; }
                    if (!fits) continue;
                }
                var middle = at + right * (suite.Width / 2) + inward * (suite.Depth / 2);
                int score = -middle.DistanceToSquared(marker);
                if (fitted.Count > 0 && !island)
                {
                    score = int.MaxValue;
                    foreach (var prior in fitted) score = Math.Min(score, middle.DistanceToSquared(prior));
                }
                if (score <= best) continue;
                best = score;
                origin = at;
                front = face;
            }
            if (!origin.IsValid) return false;
            fitted.Add(origin);
            foreach (var piece in suite.Pieces)
            {
                var def = ThingDef.Named(piece.DefName);
                var shift = GenAdj.OccupiedRect(IntVec3.Zero, new Rot4(piece.Turn), def.size).Min;
                var pos = origin + (new IntVec3(piece.X, 0, piece.Z) - shift).RotatedBy(front);
                var facing = def.rotatable ? new Rot4(front.AsInt + piece.Turn) : Rot4.North;
                Place(def, pos, def.MadeFromStuff ? ThingDefOf.Steel : null, rot: facing);
                occupied += def.size.x * def.size.z;
            }
            var along = new Rot4(front.AsInt + 1).FacingCell;
            for (int x = island ? -1 : 0; x < suite.Width + (island ? 1 : 0); ++x)
                for (int z = island ? -1 : 0; z <= suite.Depth; ++z)
                {
                    var c = origin + along * x + front.FacingCell * z;
                    available.Remove(c);
                    if (x >= 0 && z >= 0 && x < suite.Width && z < suite.Depth) open.Remove(c);
                }
            return true;
        }

        bool primary = Install(layout.Wall);
        var flanks = layout.Flanks;
        // Repeat coordinated banks in a hall, not a single small suite in an
        // oversized room. If the large island cannot fit, try a slimmer row.
        int groups = (cells.Count + 25) / 48;
        for (int i = 0; i < groups && occupied < target; i++)
        {
            if (Install(layout.Island, true)) continue;
            if (!Install(flanks[i % flanks.Length], true) && !Install(flanks[^1], true)) break;
        }
        for (int i = 0, failures = 0; failures < flanks.Length && occupied < target; i++)
        {
            var suite = flanks[(i + variant) % flanks.Length];
            if (Install(suite)) failures = 0;
            else failures++;
        }
        // A narrow recess can still house a pair of filing units or stock
        // crates even when a full workbench would encroach on an exit.
        var compact = role switch
        {
            WorkArea.Stores => variant % 2 == 0 ? CompactShelf : CasePair,
            WorkArea.Records => CompactRack,
            WorkArea.Crew => variant % 2 == 0 ? StaffLockers : BenchRow,
            WorkArea.Control => DutyDesk,
            _ => TransformerBay
        };
        for (int i = 0; occupied < target && i < cells.Count / 15; i++)
            if (!Install(compact) && !Install(compact, true)) break;
        if (!primary && fitted.Count == 0 && occupied == 0)
            if (!Install(KitLockers)) Install(BenchRow);

        if (cells.Count < 30 || fitted.Count == 0) return;
        int lights = cells.Count >= 120 ? 2 : 1;
        IntVec3 previous = IntVec3.Invalid;
        for (int i = 0; i < lights; i++)
        {
            var light = IntVec3.Invalid;
            int best = int.MinValue;
            foreach (var (c, _) in edges)
            {
                if (!available.Contains(c)) continue;
                int score = previous.IsValid ? previous.DistanceToSquared(c) : -marker.DistanceToSquared(c);
                if (score <= best) continue;
                best = score;
                light = c;
            }
            if (!light.IsValid) break;
            Place(ThingDef.Named("AncientLamp"), light);
            available.Remove(light);
            previous = light;
        }
    }
}
