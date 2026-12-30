using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

public sealed partial class LordJob_EWGuard
{
    private const int RegroupTicks = 150;
    private const int StuckTicks = 600;
    private List<IntVec3> stops;
    private int waypoint = -1;
    private int departAt;
    private int regroupUntil;
    private int bestDistance = int.MaxValue;
    private int lastProgress;

    internal IntVec3 PatrolTarget(Pawn pawn, int now)
    {
        if (route.Count < 2) return IntVec3.Invalid;
        if (waypoint >= 0 && waypoint < route.Count) return route[waypoint];

        // Old saves and squads returning from a search pick the nearest
        // reachable point. A partial detachment rejoins the remaining team.
        int best = int.MaxValue;
        for (int i = 0; i < route.Count; i++)
        {
            int distance = pawn.Position.DistanceToSquared(route[i]);
            if (distance >= best || !EWGuardState.Reachable(pawn, route[i])) continue;
            best = distance;
            waypoint = i;
        }
        lastProgress = now;
        return best == int.MaxValue ? IntVec3.Invalid : route[waypoint];
    }

    private bool OnPatrol(Pawn pawn, int now) =>
        pawn.Spawned && !pawn.Downed && !pawn.InMentalState && pawn.Faction == lord.faction &&
        !StateFor(pawn).Engaged(now) && MapComponent_EWAlarm.For(pawn.Map)?.Assigned(pawn) != true &&
        !pawn.Map.GetComponent<MapComponent_EWGuardSearch>().TryGetArea(pawn, out _, out _);

    private void TickPatrol(int now)
    {
        if (waypoint < 0 || waypoint >= route.Count)
        {
            foreach (var pawn in lord.ownedPawns)
                if (OnPatrol(pawn, now) && PatrolTarget(pawn, now).IsValid) break;
            if (waypoint < 0 || waypoint >= route.Count) return;
        }
        // Rebuild after a casualty, detachment or return. No target churn
        // while the same patrol advances along an unchanged segment.
        if (plannedAt == waypoint)
        {
            foreach (var pawn in lord.ownedPawns)
            {
                var state = StateFor(pawn);
                if (OnPatrol(pawn, now) != state.inFormation ||
                    (state.inFormation && pawn.Position == state.slot && YieldToOtherSquad(pawn)))
                {
                    plannedAt = -1;
                    break;
                }
            }
        }
        var target = route[waypoint];
        if (plannedAt != waypoint) PlanFormation(target, now);
        int nearest = int.MaxValue;
        bool together = true, anyone = false;
        foreach (var pawn in lord.ownedPawns)
        {
            var member = StateFor(pawn);
            if (!member.inFormation) continue;
            anyone = true;
            var slot = member.slot;
            // Native Goto ignores a different destination from the same giver.
            if (pawn.CurJobDef == JobDefOf.Goto && pawn.CurJob.targetA.Cell != slot)
                EWGuardAI.InterruptMovement(pawn);
            else member.SpaceOnMarch(pawn, now);
            if (pointCell.IsValid && slot == pointCell) nearest = pawn.Position.DistanceToSquared(pointCell);
            if (pawn.Position != slot) together = false;
        }
        if (!anyone)
        {
            ResetPatrol(-1);
            return;
        }
        if (nearest == int.MaxValue && departAt == 0)
        {
            // The marker itself is no longer usable; do not invent a stop.
            Advance(now);
            return;
        }
        if (nearest < bestDistance)
        {
            bestDistance = nearest;
            lastProgress = now;
        }
        if (departAt == 0 && nearest == 0)
        {
            int previous = (waypoint + route.Count - 1) % route.Count;
            int next = (waypoint + 1) % route.Count;
            bool turnBack = route[previous] == route[next];
            // Interpolated points are for spacing only. Waiting for a straggler
            // overlaps an observation stop, it never adds to that stop.
            int pause = turnBack ? Rand.RangeInclusive(20, 40) * 15
                : stops.Contains(route[waypoint]) ? Rand.RangeInclusive(12, 24) * 15 : 0;
            departAt = now + pause;
            regroupUntil = now + RegroupTicks;
        }
        if (departAt == 0)
        {
            if (now - lastProgress < StuckTicks) return;
        }
        else if (now < departAt || (!together && now < regroupUntil)) return;

        Advance(now);
    }

    private void Advance(int now)
    {
        ResetPatrol((waypoint + 1) % route.Count);
        foreach (var pawn in lord.ownedPawns)
            if (OnPatrol(pawn, now)) EWGuardAI.InterruptMovement(pawn);
    }

    private void ResetPatrol(int next)
    {
        plannedAt = -1;
        waypoint = next;
        departAt = regroupUntil = 0;
        bestDistance = int.MaxValue;
    }

    private void ExposePatrol()
    {
        Scribe_Collections.Look(ref stops, "ewPatrolStops", LookMode.Value);
        Scribe_Values.Look(ref waypoint, "ewWaypoint", -1);
        Scribe_Values.Look(ref plannedAt, "ewPlannedAt", -1);
        Scribe_Values.Look(ref pointCell, "ewPointCell", IntVec3.Invalid);
        Scribe_Values.Look(ref departAt, "ewDepartAt");
        Scribe_Values.Look(ref regroupUntil, "ewRegroupUntil");
        Scribe_Values.Look(ref bestDistance, "ewBestDistance", int.MaxValue);
        Scribe_Values.Look(ref lastProgress, "ewLastProgress");
        if (Scribe.mode == LoadSaveMode.PostLoadInit && stops == null)
        {
            // Legacy routes have no markers. Only pause on bends and reversals.
            stops = new List<IntVec3>();
            if (route == null) return;
            for (int i = 0; i < route.Count; i++)
            {
                var a = route[i] - route[(i + route.Count - 1) % route.Count];
                var b = route[(i + 1) % route.Count] - route[i];
                if (a.x * b.x + a.z * b.z <= 0) stops.Add(route[i]);
            }
        }
    }
}
