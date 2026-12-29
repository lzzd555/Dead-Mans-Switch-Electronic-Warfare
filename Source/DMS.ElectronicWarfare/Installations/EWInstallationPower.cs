using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private readonly record struct CabinetSlot(IntVec3 Cell, Rot4 Facing, CellRect Footprint, IntVec3 Access);
    private readonly record struct Feed(IntVec3 Previous, int Source, int Cost);

    // Lay the complete network once at generation. Vanilla owns the cables,
    // power outages, reconnections and saved connector references from then on.
    private void ConnectPower()
    {
        if (devices.Count == 0) return;

        var cabinet = ThingDef.Named("DMS_SubstationCabinet");
        var buried = ThingDef.Named("HiddenConduit");
        var roomMarks = Cells(plan.powerRooms).ToHashSet();
        var slots = new List<List<CabinetSlot>>();
        var avoid = Cells(plan.posts).Concat(streets).Concat(clearance).ToHashSet();
        foreach (var room in rooms)
        {
            var mark = room.Find(roomMarks.Contains);
            if (!roomMarks.Contains(mark)) continue;
            var choices = CabinetSlots(cabinet, room, mark, avoid);
            if (choices.Count != 0) slots.Add(choices);
        }
        if (slots.Count == 0)
            throw new InvalidOperationException($"[DMS-EW] {siteKey}: no usable indoor power room.");

        var cable = new HashSet<IntVec3>();
        var plants = new List<CompPowerPlant>();
        var shared = devices.Where(d => d.parent.TryGetComp<CompRealityAnchor>() == null).ToList();
        var isolated = WireAnchors(cabinet, slots, shared, cable, plants);

        // The remaining defenses share room feeders. Only build branches with a load.
        var feeds = FeedRoutes(slots.Select(room => room[0].Cell), isolated);
        var loads = new float[slots.Count];
        foreach (var consumer in shared)
        {
            var end = consumer.parent.Position;
            if (!feeds.TryGetValue(end, out var feed))
                throw new InvalidOperationException($"[DMS-EW] {siteKey}: no shared power route to {end}.");
            int room = feed.Source;
            // Sentries can draw extra power when recharging their on-board battery.
            loads[room] += Math.Max(100f, consumer.Props.PowerConsumption);
            Wire(end, feeds, cable);
        }

        for (int i = 0; i < slots.Count; i++)
        {
            float remaining = loads[i];
            if (remaining <= 0f) continue;
            foreach (var slot in slots[i])
            {
                if (!feeds.TryGetValue(slot.Cell, out var feed) || feed.Source != i) continue;
                // Additional cabinets share their room's feeder, within hacking reach
                // of a protected work cell. Never place a panel across a doorway.
                var plant = PlaceCabinet(cabinet, slot);
                plants.Add(plant);
                Wire(slot.Cell, feeds, cable);
                remaining += plant.Props.PowerConsumption;
                if (remaining <= 0f) break;
            }
            if (remaining > 0f)
                throw new InvalidOperationException($"[DMS-EW] {siteKey}: insufficient space for {remaining} W in power room {i}.");
        }

        foreach (var c in cable)
        {
            // Multi-cell DMS cabinets already transmit on both of their tiles.
            if (c.GetTransmitter(map) != null) continue;
            Place(buried, c);
        }

        map.powerNetManager.UpdatePowerNetsAndConnections_First();
        foreach (var plant in plants) plant.UpdateDesiredPowerOutput();
        bool blackout = map.gameConditionManager.ElectricityDisabled(map);
        foreach (var consumer in devices)
        {
            // Vanilla can auto-bind to the first network within six cells. Use the
            // actual terminal of this branch, not a passing line in the next room.
            var end = consumer.parent.Position.GetTransmitter(map).PowerComp;
            if (consumer.connectParent != end)
            {
                PowerConnectionMaker.DisconnectFromPowerNet(consumer);
                consumer.ConnectToTransmitter(end);
            }
            if (!blackout && consumer.PowerNet?.HasActivePowerSource == true)
                consumer.PowerOn = true;
        }
    }

    private CompPowerPlant PlaceCabinet(ThingDef def, CabinetSlot slot)
    {
        var thing = Place(def, slot.Cell, rot: slot.Facing);
        clearance.UnionWith(slot.Footprint);
        clearance.Add(slot.Access);
        return thing.TryGetComp<CompPowerPlant>();
    }

    private static void Wire(IntVec3 cell, Dictionary<IntVec3, Feed> feeds, HashSet<IntVec3> cable)
    {
        while (cable.Add(cell))
        {
            var parent = feeds[cell].Previous;
            if (parent == cell) break;
            cell = parent;
        }
    }

    private HashSet<IntVec3> WireAnchors(ThingDef cabinet, List<List<CabinetSlot>> slots,
        List<CompPowerTrader> shared, HashSet<IntVec3> cable, List<CompPowerPlant> plants)
    {
        var isolated = new HashSet<IntVec3>();
        if (realityAnchors.Count == 0) return isolated;

        // PowerNetMaker merges transmitters touching along any edge, including
        // either tile of a cabinet. Keep one empty cell between separate circuits.
        static void Exclude(HashSet<IntVec3> cells, IntVec3 pos)
        {
            cells.Add(pos);
            foreach (var d in GenAdj.CardinalDirections) cells.Add(pos + d);
        }

        var blocked = new HashSet<IntVec3>();
        foreach (var device in shared) Exclude(blocked, device.parent.Position);
        // An earlier generation step may already have laid a line through the site.
        foreach (var thing in map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial))
            if (thing.def.EverTransmitsPower)
                foreach (var c in thing.OccupiedRect()) Exclude(blocked, c);

        foreach (var anchor in realityAnchors)
        {
            var end = anchor.parent.Position;
            var candidates = slots.SelectMany(room => room)
                .Where(slot => !slot.Footprint.Any(blocked.Contains)).ToList();
            var routes = FeedRoutes(candidates.Select(s => s.Cell), blocked, end);
            if (!routes.TryGetValue(end, out var route))
                throw new InvalidOperationException($"[DMS-EW] {siteKey}: no isolated circuit to anchor at {end}.");

            var slot = candidates[route.Source];
            plants.Add(PlaceCabinet(cabinet, slot));
            var branch = new HashSet<IntVec3>();
            Wire(end, routes, branch);
            cable.UnionWith(branch);
            foreach (var c in branch.Concat(slot.Footprint)) Exclude(isolated, c);
            blocked.UnionWith(isolated);
        }

        foreach (var room in slots) room.RemoveAll(slot => slot.Footprint.Any(isolated.Contains));
        slots.RemoveAll(room => room.Count == 0);
        return isolated;
    }

    private List<CabinetSlot> CabinetSlots(ThingDef def, List<IntVec3> room, IntVec3 mark, HashSet<IntVec3> avoid)
    {
        // Both cabinet tiles and the operator's cell must be outside every field,
        // including fields that will only switch on once the grid is connected.
        var free = room.Where(c => Free(c) && !avoid.Contains(c) && c.Roofed(map)
            && !realityAnchors.Any(anchor => anchor.Covers(c))).ToHashSet();
        var slots = new List<CabinetSlot>();
        // Fill the edge before the middle, with the work space facing into the room.
        foreach (var cell in free.OrderBy(c => c.DistanceToSquared(mark)).ToList())
        {
            foreach (var facing in Rot4.AllRotations)
            {
                var area = GenAdj.OccupiedRect(cell, facing, def.size);
                var access = ThingUtility.InteractionCellWhenAt(def, cell, facing, map);
                if (!free.Contains(access) || !area.All(free.Contains)) continue;
                slots.Add(new CabinetSlot(cell, facing, area, access));
            }
        }
        var selected = new List<CabinetSlot>();
        foreach (var choice in slots.OrderByDescending(s => walls.Contains(s.Cell + (s.Cell - s.Access))))
        {
            if (!free.Contains(choice.Access) || !choice.Footprint.All(free.Contains)) continue;
            free.ExceptWith(choice.Footprint);
            free.Remove(choice.Access);
            selected.Add(choice);
        }
        return selected;
    }

    private Dictionary<IntVec3, Feed> FeedRoutes(IEnumerable<IntVec3> starts, HashSet<IntVec3> blocked,
        IntVec3? destination = null)
    {
        var routes = new Dictionary<IntVec3, Feed>();
        var queue = new PriorityQueue<IntVec3, int>();
        int index = 0;
        foreach (var start in starts)
        {
            routes.Add(start, new Feed(start, index++, 0));
            queue.Enqueue(start, 0);
        }
        // Buried cables use cardinal connections and favor routes under walls.
        while (queue.TryDequeue(out var cell, out int cost))
        {
            var head = routes[cell];
            if (head.Cost != cost) continue;
            if (cell == destination) break;
            foreach (var delta in GenAdj.CardinalDirections)
            {
                var next = cell + delta;
                if (!ground.Contains(next) || blocked.Contains(next) || (hasVault && vault.Contains(next))) continue;
                int step = walls.Contains(next) ? 4 : indoor.Contains(next) ? 7 : 10;
                int total = cost + step;
                if (routes.TryGetValue(next, out var old) && old.Cost <= total) continue;
                routes[next] = new Feed(cell, head.Source, total);
                queue.Enqueue(next, total);
            }
        }
        return routes;
    }
}
