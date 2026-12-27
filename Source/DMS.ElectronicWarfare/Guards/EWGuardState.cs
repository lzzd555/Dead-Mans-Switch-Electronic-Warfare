using System;
using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace DMS.ElectronicWarfare;

/// <summary>
/// 战斗只记最近一次真实目视的格子；扫描器搜索另有中心，不给机兵传隐形 Pawn。
/// 路线、返回点和搜索目的地全部保存在存档里的 LordJob 内，ThinkNode 不保存个体状态。
/// </summary>
public sealed class EWGuardState : IExposable
{
    internal int id;
    internal IntVec3 post = IntVec3.Invalid;
    internal bool rejoin;
    private int index;
    private IntVec3 pursuitOrigin = IntVec3.Invalid;
    private IntVec3 lastSeen = IntVec3.Invalid;
    private int pursueUntil;
    private IntVec3 searchCenter = IntVec3.Invalid;
    private IntVec3 searchSpot = IntVec3.Invalid;
    private int nextSpotTick;
    private int stuckSince;
    private int bestDistance = int.MaxValue;

    private static bool Ultra(Pawn p) => p.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy;
    internal int Leash(Pawn p) => Ultra(p) ? 55 : 45;

    internal bool Engaged(int now) => lastSeen.IsValid && now < pursueUntil;

    internal bool CanSee(Pawn pawn, Thing target, LordJob_EWGuard squad, int now)
    {
        if (target == null || !target.Spawned || target.Map != pawn.Map || target.Destroyed) return false;
        if (target is Pawn victim && (victim.Dead || victim.Downed || victim.IsPsychologicallyInvisible())) return false;
        if (target is not EWDecoyBeacon && !pawn.HostileTo(target)) return false;
        var limit = squad.stationary ? Leash(pawn) : 38;
        var origin = squad.stationary ? post : Engaged(now) ? pursuitOrigin : pawn.Position;
        if (!pawn.Position.InHorDistOf(origin, limit)
            || !target.Position.InHorDistOf(origin, limit)
            || !pawn.Position.InHorDistOf(target.Position, Engaged(now) ? limit : limit - 10)) return false;
        return target is EWDecoyBeacon || GenSight.LineOfSight(pawn.Position, target.Position, pawn.Map, skipFirstCell: true);
    }

    internal void RecordContact(Pawn pawn, Thing target, LordJob_EWGuard squad, int now)
    {
        if (!Engaged(now)) pursuitOrigin = pawn.Position;
        lastSeen = target.Position;
        pursueUntil = now + (squad.stationary && Ultra(pawn) ? 900 : 600);
        searchCenter = IntVec3.Invalid;
        rejoin = true;
    }

    internal void CheckEngagement(Pawn pawn, LordJob_EWGuard squad, int now)
    {
        var target = pawn.mindState.enemyTarget;
        var job = pawn.CurJob;
        if (target == null && job?.def == JobDefOf.AttackMelee)
            target = job.GetTarget(TargetIndex.A).Thing;
        if (target == null) return;
        if (CanSee(pawn, target, squad, now))
        {
            RecordContact(pawn, target, squad, now);
            return;
        }
        pawn.mindState.enemyTarget = null;
        // 原版近战作业会直接跟踪 Thing。丢失视野后切换为只调查最后的可见格。
        if (job?.jobGiver is JobGiver_EWGuard
            && (job.def == JobDefOf.AttackMelee || job.def == JobDefOf.Goto || job.def == JobDefOf.Wait_Combat))
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
    }

    internal Job NextMove(Pawn pawn, LordJob_EWGuard squad, int now)
    {
        if (Engaged(now))
        {
            IntVec3 origin = squad.stationary ? post : pursuitOrigin;
            int limit = squad.stationary ? Leash(pawn) : 38;
            if (pawn.Position.InHorDistOf(origin, limit))
                return Search(pawn, lastSeen, 4, now, origin, limit);
        }
        lastSeen = IntVec3.Invalid;

        if (squad.stationary)
            return pawn.Position == post || !Reachable(pawn, post)
                ? Hold() : Move(post, LocomotionUrgency.Jog);

        var search = pawn.Map.GetComponent<MapComponent_EWGuardSearch>();
        if (search.TryGetArea(pawn, out var center, out int radius))
        {
            rejoin = true;
            return Search(pawn, center, radius, now, IntVec3.Invalid, 0);
        }
        return Patrol(pawn, squad, now);
    }

    private Job Patrol(Pawn pawn, LordJob_EWGuard squad, int now)
    {
        var route = squad.route;
        if (route.Count == 0) return Hold();
        if (rejoin || index < 0 || index >= route.Count)
        {
            index = 0;
            bestDistance = int.MaxValue;
            for (int i = 0; i < route.Count; i++)
            {
                int distance = pawn.Position.DistanceToSquared(route[i]);
                if (distance < bestDistance && Reachable(pawn, route[i]))
                {
                    index = i;
                    bestDistance = distance;
                }
            }
            rejoin = false;
            stuckSince = now;
        }
        // 只继续走事先给出的路点。靠近转角但隔墙时不能算到达。
        for (int i = 0; i < route.Count; i++)
        {
            IntVec3 dest = route[index];
            int distance = pawn.Position.DistanceToSquared(dest);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                stuckSince = now;
            }
            bool arrived = distance == 0 || (distance <= 2 && dest.InBounds(pawn.Map)
                && GenSight.LineOfSight(pawn.Position, dest, pawn.Map, skipFirstCell: true));
            if (!arrived && now - stuckSince < 600 && Reachable(pawn, dest))
                return Move(dest, LocomotionUrgency.Walk);
            index = (index + 1) % route.Count;
            bestDistance = int.MaxValue;
            stuckSince = now;
        }
        return Hold();
    }

    private Job Search(Pawn pawn, IntVec3 center, int radius, int now, IntVec3 origin, int leash)
    {
        bool fresh = center != searchCenter;
        if (fresh || now >= nextSpotTick || !searchSpot.IsValid || pawn.Position.InHorDistOf(searchSpot, 1f)
            || !Reachable(pawn, searchSpot))
        {
            searchCenter = center;
            searchSpot = IntVec3.Invalid;
            nextSpotTick = now + 360;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                IntVec3 c = fresh && attempt == 0 && origin.IsValid
                    ? center : center + new IntVec3(Rand.RangeInclusive(-radius, radius), 0, Rand.RangeInclusive(-radius, radius));
                if ((origin.IsValid && !c.InHorDistOf(origin, leash)) || pawn.Position.InHorDistOf(c, 1f)
                    || !Reachable(pawn, c) || !pawn.Map.pawnDestinationReservationManager.CanReserve(c, pawn, false))
                    continue;
                searchSpot = c;
                break;
            }
        }
        return searchSpot.IsValid ? Move(searchSpot, LocomotionUrgency.Jog) : Hold();
    }

    private static bool Reachable(Pawn pawn, IntVec3 target) =>
        target.InBounds(pawn.Map) && target.WalkableBy(pawn.Map, pawn)
        && pawn.CanReach(target, PathEndMode.OnCell, Danger.Deadly);

    private static Job Move(IntVec3 dest, LocomotionUrgency urgency)
    {
        var job = JobMaker.MakeJob(JobDefOf.Goto, dest);
        job.expiryInterval = 60;
        job.checkOverrideOnExpire = true;
        job.locomotionUrgency = urgency;
        return job;
    }

    private static Job Hold() => JobMaker.MakeJob(JobDefOf.Wait, 45, checkOverrideOnExpiry: true);

    public void ExposeData()
    {
        Scribe_Values.Look(ref id, "pawnID");
        Scribe_Values.Look(ref post, "post", IntVec3.Invalid);
        Scribe_Values.Look(ref index, "index");
        Scribe_Values.Look(ref rejoin, "rejoin");
        Scribe_Values.Look(ref pursuitOrigin, "pursuitOrigin", IntVec3.Invalid);
        Scribe_Values.Look(ref lastSeen, "lastSeen", IntVec3.Invalid);
        Scribe_Values.Look(ref pursueUntil, "pursueUntil");
        Scribe_Values.Look(ref searchCenter, "searchCenter", IntVec3.Invalid);
        Scribe_Values.Look(ref searchSpot, "searchSpot", IntVec3.Invalid);
        Scribe_Values.Look(ref nextSpotTick, "nextSpot");
        Scribe_Values.Look(ref stuckSince, "stuckSince");
        Scribe_Values.Look(ref bestDistance, "bestDistance", int.MaxValue);
    }
}

/// <summary>沿用原版武器与技能决策。能直接射击时重装机兵不会自主离开哨位找掩体。</summary>
public sealed class JobGiver_EWGuard : JobGiver_AIDefendPoint
{
    protected override bool ExtraTargetValidator(Pawn pawn, Thing target)
    {
        return base.ExtraTargetValidator(pawn, target) && pawn.GetLord()?.LordJob is LordJob_EWGuard squad
            && squad.StateFor(pawn).CanSee(pawn, target, squad, GenTicks.TicksGame);
    }

    protected override bool TryFindShootingPosition(Pawn pawn, out IntVec3 dest, Verb verbToUse = null)
    {
        if (pawn.GetLord()?.LordJob is LordJob_EWGuard { stationary: true }
            && pawn.mindState.enemyTarget is Thing target
            && (verbToUse ?? pawn.TryGetAttackVerb(target, true))?.CanHitTarget(target) == true)
        {
            dest = pawn.Position;
            return true;
        }
        return base.TryFindShootingPosition(pawn, out dest, verbToUse);
    }

    protected override Job TryGiveJob(Pawn pawn)
    {
        if (pawn.GetLord()?.LordJob is not LordJob_EWGuard squad || pawn.Faction != squad.lord.faction
            || pawn.Faction == null || pawn.Faction.IsPlayer || pawn.Downed || pawn.InMentalState) return null;
        var state = squad.StateFor(pawn);
        int now = GenTicks.TicksGame;
        pawn.mindState.duty.focus = squad.stationary ? state.post : pawn.Position;
        var job = base.TryGiveJob(pawn);
        var target = pawn.mindState.enemyTarget;
        if (job != null && state.CanSee(pawn, target, squad, now))
        {
            state.RecordContact(pawn, target, squad, now);
            if (job.def == JobDefOf.Goto || job.def == JobDefOf.Wait_Combat || job.def == JobDefOf.AttackMelee)
            {
                job.expiryInterval = Math.Min(90, job.expiryInterval);
                job.checkOverrideOnExpire = true;
                job.expireRequiresEnemiesNearby = false;
            }
            return job;
        }
        pawn.mindState.enemyTarget = null;
        return null;
    }
}

public sealed class JobGiver_EWGuardMove : ThinkNode_JobGiver
{
    protected override Job TryGiveJob(Pawn pawn)
    {
        if (pawn.GetLord()?.LordJob is not LordJob_EWGuard squad || pawn.Faction != squad.lord.faction
            || pawn.Faction == null || pawn.Faction.IsPlayer || pawn.Downed || pawn.InMentalState) return null;
        return squad.StateFor(pawn).NextMove(pawn, squad, GenTicks.TicksGame);
    }
}
