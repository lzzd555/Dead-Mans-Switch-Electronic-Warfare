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
    internal IntVec3 slot = IntVec3.Invalid;
    internal bool inFormation;
    // Hash-interval decisions only; a passer-by already crossing the cell is
    // left alone. The short yield applies to patrol travel, never to combat.
    private int sharingSince = -1;
    private int yieldUntil;
    private IntVec3 watchCell = IntVec3.Invalid;
    private int watchUntil;
    private IntVec3 pursuitOrigin = IntVec3.Invalid;
    private IntVec3 lastSeen = IntVec3.Invalid;
    private int pursueUntil;
    private IntVec3 searchCenter = IntVec3.Invalid;
    private IntVec3 searchSpot = IntVec3.Invalid;
    private int nextSpotTick;

    private static bool Ultra(Pawn p) => p.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy;
    internal int Leash(Pawn p) => Ultra(p) ? 55 : 45;

    internal bool Engaged(int now) => lastSeen.IsValid && now < pursueUntil;

    private static bool SameDirection(Pawn pawn, Pawn ahead)
    {
        var a = pawn.pather.nextCell - pawn.Position;
        var b = ahead.pather.nextCell - ahead.Position;
        return a.x * b.x + a.z * b.z > 0;
    }

    private static bool Marching(Pawn p) =>
        p.Spawned && p.pather.Moving && p.CurJobDef == JobDefOf.Goto
        && p.CurJob.jobGiver is JobGiver_EWGuardMove && p.CurJob.locomotionUrgency == LocomotionUrgency.Walk
        && p.GetLord()?.LordJob is LordJob_EWGuard { stationary: false };

    private void Yield(Pawn pawn, int now, float delay)
    {
        sharingSince = -1;
        yieldUntil = now + Math.Clamp((int)Math.Ceiling(delay), 15, 75);
        EWGuardAI.InterruptMovement(pawn);
    }

    internal void SpaceOnMarch(Pawn pawn, int now)
    {
        // Allied mechs normally ignore path collisions away from enemies.
        // Do not hold opposite traffic nose-to-nose in a one-cell doorway.
        if (now >= yieldUntil && Marching(pawn))
        {
            IntVec3 next = pawn.pather.nextCell;
            if (next != pawn.Position && next.InBounds(pawn.Map))
            {
                float eta = pawn.pather.nextCellCostLeft;
                foreach (var thing in next.GetThingList(pawn.Map))
                {
                    if (thing is not Pawn ahead || ahead.Faction != pawn.Faction || !Marching(ahead)
                        || !SameDirection(pawn, ahead)) continue;
                    float delay = ahead.pather.nextCellCostLeft - eta;
                    if (delay < -10f) continue;
                    Yield(pawn, now, delay + 15f);
                    return;
                }
                // Two members converging on an empty cell: earlier arrival
                // has priority, with a stable tie-break for equal movers.
                foreach (var mate in pawn.GetLord().ownedPawns)
                {
                    if (mate == pawn || !Marching(mate) || mate.pather.nextCell != next) continue;
                    float otherEta = mate.pather.nextCellCostLeft;
                    if (otherEta > eta || (otherEta == eta && mate.thingIDNumber > id)) continue;
                    float delay = otherEta + mate.pather.nextCellCostTotal - eta;
                    if (delay < 0f) continue;
                    Yield(pawn, now, delay);
                    return;
                }
            }
            // Short crossings are harmless. Break a sustained overlap if
            // pathfinding or a high-speed step skipped the advance check.
            foreach (var thing in pawn.Position.GetThingList(pawn.Map))
            {
                if (thing is not Pawn ahead || ahead.thingIDNumber >= id || ahead.Faction != pawn.Faction
                    || !Marching(ahead)) continue;
                if (sharingSince < 0) sharingSince = now;
                if (now - sharingSince < 15) return;
                Yield(pawn, now, ahead.pather.nextCellCostTotal);
                return;
            }
        }
        sharingSince = -1;
    }

    internal bool HoldingPost(Pawn pawn, LordJob_EWGuard squad) =>
        squad.stationary && MapComponent_EWAlarm.For(pawn.Map)?.Assigned(pawn) != true;

    internal bool CanSee(Pawn pawn, Thing target, LordJob_EWGuard squad, int now)
    {
        if (target == null || !target.Spawned || target.Map != pawn.Map || target.Destroyed) return false;
        if (target is Pawn victim && (victim.Dead || victim.Downed || victim.IsPsychologicallyInvisible())) return false;
        if (target is not EWDecoyBeacon && !pawn.HostileTo(target)) return false;
        var limit = squad.stationary ? Leash(pawn) : 38;
        var origin = HoldingPost(pawn, squad) ? post : Engaged(now) ? pursuitOrigin : pawn.Position;
        if (!pawn.Position.InHorDistOf(origin, limit)
            || !target.Position.InHorDistOf(origin, limit)
            || !pawn.Position.InHorDistOf(target.Position, Engaged(now) ? limit : limit - 10)) return false;
        return target is EWDecoyBeacon || GenSight.LineOfSight(pawn.Position, target.Position, pawn.Map, skipFirstCell: true);
    }

    internal void RecordContact(Pawn pawn, Thing target, LordJob_EWGuard squad, int now)
    {
        if (!Engaged(now)) pursuitOrigin = pawn.Position;
        lastSeen = target.Position;
        if (target is Pawn or EWDecoyBeacon or Building_Turret)
            MapComponent_EWAlarm.For(pawn.Map)?.Sighting(lastSeen);
        pursueUntil = now + (squad.stationary && Ultra(pawn) ? 900 : 600);
        watchCell = IntVec3.Invalid;
        watchUntil = 0;
        sharingSince = -1;
        yieldUntil = 0;
        searchCenter = IntVec3.Invalid;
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
            IntVec3 origin = HoldingPost(pawn, squad) ? post : pursuitOrigin;
            int limit = squad.stationary ? Leash(pawn) : 38;
            if (pawn.Position.InHorDistOf(origin, limit))
                return Search(pawn, lastSeen, 4, now, origin, limit);
        }
        lastSeen = IntVec3.Invalid;

        var alarm = MapComponent_EWAlarm.For(pawn.Map);
        if (alarm != null && alarm.TryGetArea(pawn, out var incident, out int extent))
            return Search(pawn, incident, extent, now, IntVec3.Invalid, 0);

        if (squad.stationary)
            return WatchPost(pawn, now);

        var search = pawn.Map.GetComponent<MapComponent_EWGuardSearch>();
        if (search.TryGetArea(pawn, out var center, out int radius))
        {
            return Search(pawn, center, radius, now, IntVec3.Invalid, 0);
        }
        if (now < yieldUntil)
            return JobMaker.MakeJob(JobDefOf.Wait, 15, checkOverrideOnExpiry: true);
        var marker = squad.PatrolTarget(pawn, now);
        var dest = squad.FormationTarget(pawn, marker, now);
        if (!dest.IsValid || pawn.Position == dest || !Reachable(pawn, dest))
            return JobMaker.MakeJob(JobDefOf.Wait, 15, checkOverrideOnExpiry: true);
        return Move(dest, LocomotionUrgency.Walk);
    }

    // A sentry takes a few steps along a clear strip, pauses, and returns.
    // Both the idle walk and the combat leash are measured from the original post.
    private Job WatchPost(Pawn pawn, int now)
    {
        if (watchCell.IsValid)
        {
            if (now >= watchUntil || !ClearStrip(pawn, watchCell))
            {
                watchCell = IntVec3.Invalid;
                watchUntil = 0;
            }
            else return pawn.Position == watchCell ? Hold() : Move(watchCell, LocomotionUrgency.Walk);
        }
        if (pawn.Position != post)
            return Reachable(pawn, post) ? Move(post, LocomotionUrgency.Jog) : Hold();
        if (watchUntil == 0) watchUntil = now + Rand.RangeInclusive(300, 600);
        if (now < watchUntil) return Hold();

        watchUntil = now + Rand.RangeInclusive(210, 330);
        int first = Rand.Range(0, GenAdj.CardinalDirections.Length);
        for (int i = 0; i < GenAdj.CardinalDirections.Length; i++)
        {
            var offset = GenAdj.CardinalDirections[(first + i) % GenAdj.CardinalDirections.Length];
            for (int steps = 3; steps >= 1; steps--)
            {
                var dest = post + offset * steps;
                if (!ClearStrip(pawn, dest) || !pawn.Map.pawnDestinationReservationManager.CanReserve(dest, pawn, false))
                    continue;
                watchCell = dest;
                return Move(dest, LocomotionUrgency.Walk);
            }
        }
        return Hold();
    }

    private bool ClearStrip(Pawn pawn, IntVec3 dest)
    {
        var offset = dest - post;
        int cells = Math.Abs(offset.x) + Math.Abs(offset.z);
        if (cells > 3 || (offset.x != 0 && offset.z != 0)) return false;
        var step = new IntVec3(Math.Sign(offset.x), 0, Math.Sign(offset.z));
        for (int i = 1; i <= cells; i++)
        {
            var c = post + step * i;
            if (!c.InBounds(pawn.Map) || !c.Standable(pawn.Map) || c.GetDoor(pawn.Map) != null ||
                (c.GetFirstPawn(pawn.Map) is Pawn occupant && occupant != pawn && occupant.Faction == pawn.Faction)) return false;
        }
        return Reachable(pawn, dest);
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

    internal static bool Reachable(Pawn pawn, IntVec3 target) =>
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
        Scribe_Values.Look(ref slot, "formationSlot", IntVec3.Invalid);
        Scribe_Values.Look(ref inFormation, "inFormation");
        Scribe_Values.Look(ref yieldUntil, "ewYieldUntil");
        Scribe_Values.Look(ref watchCell, "watchCell", IntVec3.Invalid);
        Scribe_Values.Look(ref watchUntil, "watchUntil");
        Scribe_Values.Look(ref pursuitOrigin, "pursuitOrigin", IntVec3.Invalid);
        Scribe_Values.Look(ref lastSeen, "lastSeen", IntVec3.Invalid);
        Scribe_Values.Look(ref pursueUntil, "pursueUntil");
        Scribe_Values.Look(ref searchCenter, "searchCenter", IntVec3.Invalid);
        Scribe_Values.Look(ref searchSpot, "searchSpot", IntVec3.Invalid);
        Scribe_Values.Look(ref nextSpotTick, "nextSpot");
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
        pawn.mindState.duty.focus = state.HoldingPost(pawn, squad) ? state.post : pawn.Position;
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
