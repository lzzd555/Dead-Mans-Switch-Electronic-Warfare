using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace DMS.ElectronicWarfare;

/// <summary>只为本模组地图生成器显式登记的机兵和扫描器启用。</summary>
public static class EWGuardAI
{
    public static void Assign(Map map, Faction faction, List<Pawn> pawns, List<IntVec3> route, bool stationary, int zone)
        => Assign(map, faction, pawns, route, stationary, zone, route);

    internal static void Assign(Map map, Faction faction, List<Pawn> pawns, List<IntVec3> route, bool stationary,
        int zone, List<IntVec3> checkpoints)
    {
        if (map == null || faction == null || faction.IsPlayer || pawns == null) return;
        var members = new List<Pawn>();
        foreach (var pawn in pawns)
        {
            if (pawn?.Map == map && pawn.Spawned && !pawn.Dead && pawn.Faction == faction
                && pawn.GetLord() == null && !members.Contains(pawn))
                members.Add(pawn);
        }
        if (members.Count == 0) return;
        var points = new List<IntVec3>();
        if (!stationary && route != null)
        {
            foreach (var c in route)
                if (c.InBounds(map) && (points.Count == 0 || points[points.Count - 1] != c))
                    points.Add(c);
        }
        LordMaker.MakeNewLord(faction, new LordJob_EWGuard(points, stationary, zone, checkpoints), map, members);
    }

    // Goto from the same think node otherwise continues to the old target.
    // Never interrupt an unrelated job or the higher-priority combat node.
    internal static void InterruptMovement(Pawn pawn)
    {
        var job = pawn.CurJob;
        if (job?.jobGiver is JobGiver_EWGuardMove && (job.def == JobDefOf.Goto || job.def == JobDefOf.Wait))
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
    }

    public static void RegisterScanner(Thing scanner, int zone)
    {
        if (scanner?.Spawned == true && scanner.Faction != null && !scanner.Faction.IsPlayer)
            scanner.Map.GetComponent<MapComponent_EWGuardSearch>().Register(scanner, zone);
    }
}

/// <summary>一支小队共用巡逻进度与停留时间。哨位、战斗和调查状态仍属于个体。</summary>
public sealed partial class LordJob_EWGuard : LordJob
{
    internal List<IntVec3> route = new();
    internal bool stationary;
    internal int zone;
    private List<EWGuardState> members = new();

    public LordJob_EWGuard() { }

    internal LordJob_EWGuard(List<IntVec3> route, bool stationary, int zone, List<IntVec3> checkpoints)
    {
        this.route = route;
        if (!stationary)
        {
            stops = new List<IntVec3>(checkpoints ?? route);
            // Teams spawn at the first point. Start moving instead of waiting at spawn.
            waypoint = route.Count > 1 ? 1 : 0;
        }
        this.stationary = stationary;
        this.zone = zone;
    }

    public override bool AddFleeToil => false;
    public override bool CanAutoAddPawns => false;

    public override StateGraph CreateGraph() => new() { StartingToil = new LordToil_EWGuard() };

    internal EWGuardState StateFor(Pawn pawn)
    {
        foreach (var state in members)
            if (state.id == pawn.thingIDNumber) return state;
        var added = new EWGuardState { id = pawn.thingIDNumber, post = pawn.Position };
        members.Add(added);
        return added;
    }

    public override void Notify_PawnLost(Pawn pawn, PawnLostCondition condition)
    {
        EWAlarmEvents.Lost(pawn, condition);
        members.RemoveAll(s => s.id == pawn.thingIDNumber);
        plannedAt = -1;
    }

    public override void LordJobTick()
    {
        int now = GenTicks.TicksGame;
        if ((now + lord.loadID) % 15 != 0) return;
        for (int i = lord.ownedPawns.Count - 1; i >= 0; i--)
        {
            Pawn pawn = lord.ownedPawns[i];
            if (!pawn.Spawned || pawn.Downed || pawn.InMentalState || pawn.Faction != lord.faction) continue;
            var state = StateFor(pawn);
            state.CheckEngagement(pawn, this, now);
        }
        if (!stationary && route.Count > 1) TickPatrol(now);
    }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref route, "ewRoute", LookMode.Value);
        Scribe_Collections.Look(ref members, "ewGuards", LookMode.Deep);
        Scribe_Values.Look(ref stationary, "ewStationary");
        Scribe_Values.Look(ref zone, "ewZone");
        if (!stationary) ExposePatrol();
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            route ??= new();
            members ??= new();
            members.RemoveAll(s => s == null);
        }
    }
}

public sealed class LordToil_EWGuard : LordToil
{
    public override void UpdateAllDuties()
    {
        var duty = DefDatabase<DutyDef>.GetNamed("DMS_EW_Guard");
        var squad = (LordJob_EWGuard)lord.LordJob;
        foreach (var pawn in lord.ownedPawns)
        {
            if (pawn.mindState == null) continue;
            var state = squad.StateFor(pawn);
            pawn.mindState.duty = new PawnDuty(duty, state.post, squad.stationary ? state.Leash(pawn) : 38f);
        }
    }
}
