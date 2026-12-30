using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare;

public sealed partial class MapComponent_EWAlarm
{
    // A duty points to a search area, never an enemy. Rebuild rather than
    // serialize references to pawns that can die or change faction mid-fight.
    private readonly Dictionary<int, (IntVec3 center, int radius)> orders = new();
    private readonly List<IntVec3> objectives = new();
    private int nextDispatch;
    private int fullAt;

    internal bool Assigned(Pawn pawn) => Level > 0 && orders.ContainsKey(pawn.thingIDNumber);

    internal bool TryGetArea(Pawn pawn, out IntVec3 center, out int radius)
    {
        if (Level > 0 && orders.TryGetValue(pawn.thingIDNumber, out var order))
        {
            (center, radius) = order;
            return true;
        }
        center = IntVec3.Invalid;
        radius = 0;
        return false;
    }

    private bool Available(Pawn p) => p.Spawned && p.Map == map && p.Faction == map.Parent.Faction
        && !p.Dead && !p.Downed && !p.InMentalState;

    private void GatherObjectives()
    {
        objectives.Clear();
        objectives.AddRange(map.GetComponent<EWVault>().DefensePoints());
        // Spread reserves around the checkpoints too. Use actual doors so
        // the scheme works on rotated layouts and maps from older saves.
        var shutter = DefDatabase<ThingDef>.GetNamedSilentFail("DMS_RollingDoor_Single");
        if (shutter == null) return;
        foreach (var door in map.listerThings.ThingsOfDef(shutter))
        {
            if (door.Faction != map.Parent.Faction) continue;
            if (!objectives.Exists(c => c.InHorDistOf(door.Position, 22))) objectives.Add(door.Position);
            if (objectives.Count >= (state.High ? 10 : 6)) break;
        }
    }

    // Do not change a guard's destination just because two squads have
    // overtaken each other since the last distance sort.
    private IntVec3 DefensePoint(Pawn pawn, int index)
    {
        if (orders.TryGetValue(pawn.thingIDNumber, out var old) && old.radius <= 6
            && objectives.Contains(old.center)) return old.center;
        return objectives[index % objectives.Count];
    }

    private void Dispatch(int now)
    {
        nextDispatch = now + 180;
        if (Level == 3 && lastLevel != 3) fullAt = now;
        var guards = new List<(Pawn pawn, bool heavy, int distance)>();
        foreach (var lord in map.lordManager.lords)
        {
            if (lord.LordJob is not LordJob_EWGuard squad || lord.faction != map.Parent.Faction) continue;
            foreach (var pawn in lord.ownedPawns)
            {
                if (!Available(pawn)) continue;
                // Measure recall from the assigned post, not from the position
                // reached during a previous, higher level of mobilization.
                var cell = squad.stationary ? squad.StateFor(pawn).post : pawn.Position;
                guards.Add((pawn, squad.stationary, Level == 0 ? 0 : cell.DistanceToSquared(state.focus)));
            }
        }
        guards.Sort((a, b) => a.distance != b.distance ? a.distance.CompareTo(b.distance)
            : a.pawn.thingIDNumber.CompareTo(b.pawn.thingIDNumber));
        if (Level >= 2) GatherObjectives();
        int searchers = 0, reserves = 0;
        int localLimit = state.High ? 8 : 5;
        int supportRange = state.High ? 95 : 65;
        foreach (var (pawn, heavy, distance) in guards)
        {
            var center = IntVec3.Invalid;
            int radius = 0;
            if (Level == 1 && !heavy && distance <= 40 * 40 && searchers < localLimit &&
                pawn.CanReach(state.focus, PathEndMode.Touch, Danger.Deadly))
            {
                center = state.focus;
                radius = state.reason == "Scanner" ? 11 : 7;
                searchers++;
            }
            else if (Level == 2)
            {
                bool reinforce = heavy ? distance <= 45 * 45 :
                    distance <= supportRange * supportRange && (distance <= 32 * 32 || searchers < (state.High ? 22 : 12));
                if (reinforce)
                {
                    center = state.focus;
                    radius = 10;
                    if (!heavy) searchers++;
                }
                else if (!heavy && reserves < (state.High ? 10 : 4) && objectives.Count != 0)
                {
                    center = DefensePoint(pawn, reserves++);
                    radius = 5;
                }
            }
            else if (Level == 3)
            {
                // Three waves of heavy support, six seconds apart. Other
                // sentries cover the interlock and access routes immediately.
                int id = pawn.thingIDNumber;
                bool ready = !heavy || now - fullAt >= (id % 3) * 360;
                if (objectives.Count == 0 || (ready && (distance <= 30 * 30 || id % 5 < 2)))
                {
                    center = state.focus;
                    radius = 15;
                }
                else
                {
                    center = DefensePoint(pawn, reserves++);
                    radius = 6;
                }
            }

            bool hadOrder = orders.TryGetValue(pawn.thingIDNumber, out var old);
            if (center.IsValid) orders[pawn.thingIDNumber] = (center, radius);
            else orders.Remove(pawn.thingIDNumber);
            if (hadOrder != center.IsValid || (hadOrder && (old.radius != radius || !old.center.InHorDistOf(center, 5))))
                EWGuardAI.InterruptMovement(pawn);
        }
        if (Level == 0) orders.Clear();
    }
}
