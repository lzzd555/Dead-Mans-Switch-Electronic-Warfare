using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private readonly record struct CabinetSlot(IntVec3 Cell, Rot4 Facing, CellRect Footprint, IntVec3 Access);
    private readonly record struct Feed(IntVec3 Previous, int Room, int Cost);

    // Lay the complete network once at generation. Vanilla owns the cables,
    // power outages, reconnections and saved connector references from then on.
    private void ConnectPower()
    {
        if (devices.Count == 0) return;

        var cabinet = ThingDef.Named("DMS_SubstationCabinet");
        var exposed = ThingDef.Named("PowerConduit");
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

        // One shortest-path forest, shared by all consumers. Trace only branches
        // which actually lead to a load, so empty rooms don't get dummy generators.
        var feeds = FeedRoutes(slots);
        var cable = new HashSet<IntVec3>();
        var visible = new HashSet<IntVec3>();
        var loads = new float[slots.Count];
        void Wire(IntVec3 cell)
        {
            while (cable.Add(cell))
            {
                var parent = feeds[cell].Previous;
                if (parent == cell) break;
                cell = parent;
            }
        }
        foreach (var consumer in devices)
        {
            var end = consumer.parent.Position;
            int room = feeds[end].Room;
            // Sentries can draw extra power when recharging their on-board battery.
            loads[room] += Math.Max(100f, consumer.Props.PowerConsumption);
            Wire(end);
            foreach (var c in GenRadial.RadialCellsAround(end, 3f, true)) visible.Add(c);
        }

        var plants = new List<CompPowerPlant>();
        for (int i = 0; i < slots.Count; i++)
        {
            float remaining = loads[i];
            if (remaining <= 0f) continue;
            foreach (var slot in slots[i])
            {
                if (feeds[slot.Cell].Room != i) continue;
                // Additional cabinets share their room's feeder, within hacking reach
                // of a protected work cell. Never place a panel across a doorway.
                var thing = Place(cabinet, slot.Cell, owner: faction, rot: slot.Facing);
                clearance.UnionWith(slot.Footprint);
                clearance.Add(slot.Access);
                foreach (var c in GenRadial.RadialCellsAround(slot.Cell, 3f, true)) visible.Add(c);
                var plant = thing.TryGetComp<CompPowerPlant>();
                plants.Add(plant);
                Wire(slot.Cell);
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
            Place(visible.Contains(c) || walls.Contains(c) ? exposed : buried, c, owner: faction);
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

    private List<CabinetSlot> CabinetSlots(ThingDef def, List<IntVec3> room, IntVec3 mark, HashSet<IntVec3> avoid)
    {
        var free = room.Where(c => Free(c) && !avoid.Contains(c) && c.Roofed(map)).ToHashSet();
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

    private Dictionary<IntVec3, Feed> FeedRoutes(List<List<CabinetSlot>> slots)
    {
        var routes = new Dictionary<IntVec3, Feed>();
        var queue = new PriorityQueue<IntVec3, int>();
        for (int i = 0; i < slots.Count; i++)
        {
            var start = slots[i][0].Cell;
            routes.Add(start, new Feed(start, i, 0));
            queue.Enqueue(start, 0);
        }
        // Only cardinal neighbours carry power. Route under walls first; use
        // buried trunk lines where an open courtyard has to be crossed.
        while (queue.TryDequeue(out var cell, out int cost))
        {
            var head = routes[cell];
            if (head.Cost != cost) continue;
            foreach (var delta in GenAdj.CardinalDirections)
            {
                var next = cell + delta;
                if (!ground.Contains(next) || (hasVault && vault.Contains(next))) continue;
                int step = walls.Contains(next) ? 4 : indoor.Contains(next) ? 7 : 10;
                int total = cost + step;
                if (routes.TryGetValue(next, out var old) && old.Cost <= total) continue;
                routes[next] = new Feed(cell, head.Room, total);
                queue.Enqueue(next, total);
            }
        }
        return routes;
    }
}
