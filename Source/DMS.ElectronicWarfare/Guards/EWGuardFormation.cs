using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace DMS.ElectronicWarfare;

public sealed partial class LordJob_EWGuard
{
    // One point advances the entire squad. Only its point guard walks onto
    // the actual marker. Offsets are (lateral, rearward) in the incoming lane.
    private static readonly (int side, int back)[] Offsets =
    {
        (0, 0), (-2, 1), (2, 1), (0, 2),
        (-1, 2), (1, 2), (0, 4), (0, 6), (0, 3),
        (-2, 0), (2, 0), (-1, 0), (1, 0), (0, 1), (0, 5)
    };

    private readonly List<Pawn> unassigned = new();
    private readonly List<IntVec3> claimed = new();
    private int plannedAt = -1;
    private IntVec3 pointCell = IntVec3.Invalid;

    private bool AvailableSlot(IntVec3 cell)
    {
        if (!cell.InBounds(Map) || !cell.Standable(Map) || cell.GetDoor(Map) != null) return false;
        var reserved = Map.pawnDestinationReservationManager.FirstReserverOf(cell, lord.faction);
        if (reserved != null && reserved.GetLord() != lord) return false;
        foreach (var thing in cell.GetThingList(Map))
            if (thing is Pawn p && p.Faction == lord.faction && p.GetLord() != lord && !p.pather.Moving)
                return false;
        return true;
    }

    // Two squads can select the same cell in the tick before Goto reserves it.
    // Let just one of them yield if they actually stop together.
    private bool YieldToOtherSquad(Pawn pawn)
    {
        foreach (var thing in pawn.Position.GetThingList(Map))
        {
            if (thing is not Pawn other || other.Faction != lord.faction || other.pather.Moving) continue;
            var otherLord = other.GetLord();
            if (otherLord == lord || otherLord?.LordJob is not LordJob_EWGuard squad) continue;
            if (squad.stationary || otherLord.loadID < lord.loadID) return true;
        }
        return false;
    }

    private void PlanFormation(IntVec3 marker, int now)
    {
        plannedAt = waypoint;
        pointCell = IntVec3.Invalid;
        unassigned.Clear();
        claimed.Clear();
        foreach (var p in lord.ownedPawns)
        {
            var member = StateFor(p);
            member.slot = IntVec3.Invalid;
            member.inFormation = OnPatrol(p, now);
            if (member.inFormation) unassigned.Add(p);
        }
        // If another squad is holding the marker (or it is a doorway), form up
        // alongside it. A blocked marker must never send us across a wall.
        if (!marker.InBounds(Map) || !marker.Walkable(Map) || unassigned.Count == 0) return;
        if (AvailableSlot(marker)) pointCell = marker;
        else
        {
            foreach (var delta in GenAdj.AdjacentCells)
            {
                var adjacent = marker + delta;
                if (AvailableSlot(adjacent) && GenSight.LineOfSight(marker, adjacent, Map, skipFirstCell: true))
                {
                    pointCell = adjacent;
                    break;
                }
            }
            if (!pointCell.IsValid) return;
        }
        var approach = marker - route[(waypoint + route.Count - 1) % route.Count];
        var forward = Math.Abs(approach.x) >= Math.Abs(approach.z)
            ? new IntVec3(Math.Sign(approach.x), 0, 0)
            : new IntVec3(0, 0, Math.Sign(approach.z));
        var right = new IntVec3(forward.z, 0, -forward.x);
        // Wide lanes get a wedge, narrow lanes a file. Only close ranks if
        // there aren't enough cells with two-cell spacing. Never fan through
        // walls or camp on a door. A blocked member waits rather than stacking.
        for (int gap = 2; gap >= 1 && unassigned.Count > 0; gap--)
        {
            foreach (var (side, back) in Offsets)
            {
                var cell = pointCell + right * side - forward * back;
                bool free = true;
                foreach (var slot in claimed)
                    if (slot.DistanceToSquared(cell) < gap * gap) { free = false; break; }
                if (!free || !AvailableSlot(cell)) continue;
                if (cell != pointCell && !GenSight.LineOfSight(pointCell, cell, Map, skipFirstCell: true)) continue;

                // Nearest-first preserves lane order on the return leg: the
                // rear guard can take point without walking through the team.
                int best = -1, nearest = int.MaxValue;
                for (int i = 0; i < unassigned.Count; i++)
                {
                    Pawn candidate = unassigned[i];
                    int distance = candidate.Position.DistanceToSquared(cell);
                    if (distance >= nearest || !EWGuardState.Reachable(candidate, cell)) continue;
                    best = i;
                    nearest = distance;
                }
                if (best < 0) continue;
                StateFor(unassigned[best]).slot = cell;
                claimed.Add(cell);
                unassigned.RemoveAt(best);
                if (unassigned.Count == 0) break;
            }
        }
        unassigned.Clear();
    }

    internal IntVec3 FormationTarget(Pawn pawn, IntVec3 marker, int now)
    {
        if (!marker.IsValid) return IntVec3.Invalid;
        if (plannedAt != waypoint) PlanFormation(marker, now);
        return StateFor(pawn).slot;
    }
}
