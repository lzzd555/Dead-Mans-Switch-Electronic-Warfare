using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private const string Rack = "DMS_FacilityDataRack";
    private const string Screen = "DMS_ConsoleDouble_Nara";
    private const string Desk = "DMS_ConsoleSingle_Neutral";
    private const string Machine = "DMS_Building_Machine_Medium";
    private const string Transformer = "DMS_Building_Eletric_Medium";
    private const string Lockers = "DMS_Personallocker_Large";
    private const string Locker = "DMS_Personallocker";
    private const string Bench = "DMS_Benches";
    private const string Water = "DMS_Waterdispenser";
    private const string Air = "DMS_Airpurifier";
    // The logistic wreck can roll a working supply container during generation.
    // The Nara shell has no replacement roll or stock of its own.
    private const string Cargo = "DMS_ContainerNaraDestroyed";

    private enum WorkArea { Control, Records, Workshop, Stores, Crew, Power }

    // Local footprints start at the left end of a wall. Z increases into the
    // room. Each piece specifies its lower-left occupied tile and facing (NESW).
    // The last row immediately in front of a suite stays open for access.
    private readonly record struct Piece(string DefName, int X, int Z, int Turn = 0);
    private sealed record Suite(int Width, int Depth, params Piece[] Pieces);

    // The paired console seats and facing table seats follow DMS_VaultStation.
    // No actual host, key reader or hackable console is introduced by a suite.
    private static readonly Suite DispatchDesk = new(5, 2,
        new(Screen, 0, 0), new(Desk, 2, 0), new(Rack, 4, 0, 3),
        new("Stool", 0, 1, 2), new("Stool", 2, 1, 2));
    private static readonly Suite DutyDesk = new(2, 2,
        new(Screen, 0, 0), new("Stool", 0, 1, 2));
    private static readonly Suite FileBank = new(4, 4,
        new(Rack, 0, 0, 1), new(Rack, 0, 2, 1), new(Rack, 3, 0, 3), new(Rack, 3, 2, 3));
    private static readonly Suite FilePair = new(4, 1, new(Rack, 0, 0), new(Rack, 2, 0));
    private static readonly Suite IndexDesk = new(3, 2,
        new(Rack, 0, 0), new(Desk, 2, 0), new("Stool", 2, 1, 2));

    // Garage-style service line, inspection position and tool lockers. Passive
    // machine scenery only; no production benches, fuel or weapon caches.
    private static readonly Suite TestBench = new(5, 2,
        new(Machine, 0, 0), new(Desk, 3, 0), new("Stool", 3, 1, 2), new(Locker, 4, 0));
    private static readonly Suite RepairBay = new(5, 3,
        new(Machine, 0, 0, 1), new(Lockers, 4, 0, 3), new(Screen, 1, 0));
    private static readonly Suite MotorBay = new(4, 1, new(Machine, 0, 0), new(Locker, 3, 0));
    private static readonly Suite Switchgear = new(6, 1,
        new(Transformer, 0, 0), new(Machine, 3, 0));
    private static readonly Suite TransformerBay = new(3, 1, new Piece(Transformer, 0, 0));

    // AncientCorps garage and depot layouts pair wall cabinets and shelving
    // across a service aisle. Keep the shelves empty; Supply owns all rewards.
    private static readonly Suite PartsAisle = new(6, 2,
        new("Shelf", 0, 0, 1), new("Shelf", 5, 0, 3), new(Lockers, 1, 0));
    private static readonly Suite StockCounter = new(4, 1,
        new("Shelf", 0, 0), new(Desk, 2, 0), new(Locker, 3, 0));
    private static readonly Suite KitLockers = new(3, 1, new Piece(Lockers, 0, 0));
    private static readonly Suite BreakTable = new(4, 4,
        new("Table1x2c", 1, 2, 1), new(Bench, 1, 1), new(Bench, 1, 3, 2));
    private static readonly Suite WaitingArea = new(4, 1, new(Bench, 0, 0), new(Water, 3, 0));
    private static readonly Suite ChangingRoom = new(4, 1, new(Lockers, 0, 0), new(Air, 3, 0));

    private void Furnish()
    {
        clearance.UnionWith(Cells(plan.posts));
        clearance.UnionWith(streets);
        var terminals = Cells(plan.terminals).ToHashSet();
        foreach (var c in terminals)
            foreach (var d in GenAdj.AdjacentCells) clearance.Add(c + d);

        // Only the central crate is usable. Leave its approach and gate clear.
        if (hasVault)
        {
            foreach (int side in new[] { -1, 1 })
            {
                for (int z = -3; z <= 3; z += 3)
                    Place(ThingDef.Named(Rack), vault.CenterCell + new IntVec3(side * 4, 0, z).RotatedBy(rotation),
                        rot: new Rot4(rotation.AsInt + (side < 0 ? 1 : 3)));
                Place(ThingDef.Named(Screen), vault.CenterCell + new IntVec3(side * 2, 0, 4).RotatedBy(rotation),
                    rot: rotation.Opposite);
            }
        }

        var markers = new Dictionary<IntVec3, WorkArea>();
        void Assign(string line, WorkArea role)
        {
            foreach (var c in Cells(line)) markers.Add(c, role);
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
        var stock = Cells(plan.supplies).Concat(Cells(plan.archives)).ToHashSet();
        foreach (var room in rooms)
        {
            var marker = room.Find(markers.ContainsKey);
            if (markers.TryGetValue(marker, out var role))
                DressRoom(room, marker, role, room.Where(aisles.Contains).ToList(),
                    room.Any(terminals.Contains), room.Any(stock.Contains));
        }

        foreach (var pos in Cells(plan.radars))
            Fit("DMS_Building_RadarDestoryed", pos, Rot4.North, outdoors: true);
        foreach (var pos in Cells(plan.vents))
            Fit("DMS_Building_VentLarge", pos, rotation.Opposite, outdoors: true);
        foreach (var pos in Cells(plan.loadingBays)) LoadingBay(pos);
    }

    private bool Fit(string name, IntVec3 pos, Rot4 facing, bool outdoors = false)
    {
        var def = ThingDef.Named(name);
        if (!def.rotatable) facing = Rot4.North;
        var rect = GenAdj.OccupiedRect(pos, facing, def.size);
        foreach (var c in rect)
        {
            if (!ground.Contains(c) || clearance.Contains(c) || !Free(c)) return false;
            if (outdoors ? c.Roofed(map) : !indoor.Contains(c)) return false;
        }
        Place(def, pos, rot: facing);
        clearance.UnionWith(rect);
        return true;
    }

    private void KeepAisles(HashSet<IntVec3> room, List<IntVec3> exits)
    {
        // Keep a connected route between the doors, including bends in an
        // L-shaped room. Existing walls, cabinets and crates are never moved.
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

    private void DressRoom(List<IntVec3> cells, IntVec3 marker, WorkArea role, List<IntVec3> exits,
        bool hasTerminal, bool hasStock)
    {
        var room = cells.ToHashSet();
        KeepAisles(room, exits);
        bool transit = exits.Count > 2 || cells.Any(streets.Contains);
        // Only uninterrupted sections of the actual room walls are candidates.
        // A window or alcove in the bounding box cannot leak into the next room.
        var edges = new List<(IntVec3 origin, Rot4 front)>();
        foreach (var c in cells)
        {
            if (clearance.Contains(c) || !Free(c)) continue;
            for (int i = 0; i < 4; ++i)
            {
                var face = new Rot4(rotation.AsInt + i);
                if (walls.Contains(c - face.FacingCell)) edges.Add((c, face));
            }
        }
        var used = new List<IntVec3>();
        bool PlaceSuite(Suite suite)
        {
            int best = int.MinValue;
            var origin = IntVec3.Invalid;
            var front = Rot4.North;
            foreach (var (at, face) in edges)
            {
                var right = new Rot4(face.AsInt + 1).FacingCell;
                var inward = face.FacingCell;
                bool fits = true;
                for (int x = 0; fits && x < suite.Width; ++x)
                {
                    var start = at + right * x;
                    if (!walls.Contains(start - inward)) { fits = false; break; }
                    for (int z = 0; z <= suite.Depth; ++z)
                    {
                        var c = start + inward * z;
                        if (!room.Contains(c) || !c.Standable(map) || c.GetEdifice(map) != null ||
                            (z < suite.Depth && (clearance.Contains(c) || reserved.Contains(c))))
                        {
                            fits = false;
                            break;
                        }
                    }
                }
                if (!fits) continue;
                var middle = at + right * (suite.Width - 1) / 2;
                int score = -middle.DistanceToSquared(marker);
                if (used.Count > 0) score = used.Min(c => c.DistanceToSquared(middle));
                if (score <= best) continue;
                best = score;
                origin = at;
                front = face;
            }
            if (!origin.IsValid) return false;
            // The local anchor for an even footprint depends on the object's
            // rotation. Compute it before rotating the entire assembly.
            foreach (var piece in suite.Pieces)
            {
                var def = ThingDef.Named(piece.DefName);
                var shift = GenAdj.OccupiedRect(IntVec3.Zero, new Rot4(piece.Turn), def.size).Min;
                var pos = origin + (new IntVec3(piece.X, 0, piece.Z) - shift).RotatedBy(front);
                Place(def, pos, def.MadeFromStuff ? ThingDefOf.Steel : null,
                    rot: new Rot4(front.AsInt + piece.Turn));
                used.Add(pos);
            }
            for (int x = 0; x < suite.Width; x++)
                for (int z = 0; z <= suite.Depth; z++)
                    clearance.Add(origin + new IntVec3(x, 0, z).RotatedBy(front));
            return true;
        }

        // A pass-through room gets a staffed wall and unobstructed circulation.
        // Larger work bays and archive stacks belong in quiet compartments.
        switch (role)
        {
            case WorkArea.Control:
                var operators = hasStock ? IndexDesk : DispatchDesk;
                if (!PlaceSuite(operators)) PlaceSuite(DutyDesk);
                if (cells.Count >= 55) PlaceSuite(transit ? WaitingArea : FilePair);
                if (!transit && cells.Count >= 100) PlaceSuite(WaitingArea);
                break;
            case WorkArea.Records:
                if (hasTerminal) PlaceSuite(DutyDesk);
                if (transit || cells.Count < 72 || !PlaceSuite(FileBank))
                {
                    if (!PlaceSuite(FilePair)) PlaceSuite(IndexDesk);
                }
                if (!hasTerminal && cells.Count >= 48)
                    PlaceSuite(hasStock ? StockCounter : IndexDesk);
                if (!transit && cells.Count >= 130) PlaceSuite(FilePair);
                break;
            case WorkArea.Workshop:
                bool repair = !transit && siteKey is "refit" or "range" or "blueprint";
                if (!PlaceSuite(repair ? RepairBay : TestBench)) PlaceSuite(MotorBay);
                if (cells.Count >= 72) PlaceSuite(hasStock ? StockCounter : Switchgear);
                if (!transit && cells.Count >= 120) PlaceSuite(repair ? DutyDesk : KitLockers);
                break;
            case WorkArea.Stores:
                if (transit || cells.Count < 70 || !PlaceSuite(PartsAisle))
                {
                    if (!PlaceSuite(StockCounter)) PlaceSuite(KitLockers);
                }
                if (cells.Count >= 60) PlaceSuite(hasStock ? DutyDesk : KitLockers);
                if (!transit && cells.Count >= 115) PlaceSuite(StockCounter);
                break;
            case WorkArea.Crew:
                bool dining = !transit && cells.Count >= 42 && PlaceSuite(BreakTable);
                if (!dining) PlaceSuite(WaitingArea);
                if (cells.Count >= 32) PlaceSuite(ChangingRoom);
                if (dining && cells.Count >= 80) PlaceSuite(WaitingArea);
                break;
            case WorkArea.Power:
                if (hasStock || !PlaceSuite(Switchgear)) PlaceSuite(TransformerBay);
                if (cells.Count >= 70) PlaceSuite(hasStock ? KitLockers : DutyDesk);
                break;
        }

        // Self-powered, inert Core lamps stay beside the equipment. Small
        // closets need no light, large occupied rooms get a second work light.
        if (used.Count == 0 || cells.Count < 30) return;
        int lights = cells.Count >= 120 && role != WorkArea.Stores ? 2 : 1;
        IntVec3 previous = IntVec3.Invalid;
        for (int i = 0; i < lights; i++)
        {
            foreach (var edge in edges.OrderBy(c => previous.IsValid
                         ? -previous.DistanceToSquared(c.origin)
                         : used.Min(t => t.DistanceToSquared(c.origin))))
            {
                if (previous.IsValid && previous.DistanceToSquared(edge.origin) < 64) break;
                if (!Fit("AncientLamp", edge.origin, Rot4.North)) continue;
                previous = edge.origin;
                break;
            }
        }
    }

    // Only the marked docks get scenery. Paving is handled with the roads.
    private void LoadingBay(IntVec3 center)
    {
        IntVec3 Offset(int x, int z) => center + new IntVec3(x, 0, z).RotatedBy(rotation);
        Fit(Cargo, Offset(-2, 0), rotation, outdoors: true);
        if (siteKey is "transfer" or "dispatch")
            Fit(Cargo, Offset(2, 0), rotation.Opposite, outdoors: true);
    }
}
