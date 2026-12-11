using System.Reflection;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using Verse.Sound;

namespace DMS.ElectronicWarfare.Verbs;

/// <summary>
/// 炮塔接管发射器的释放动词：45 格内有视线时，经 4 秒静默前摇将敌方非手动操作炮塔
/// 永久转为施放者阵营，随后配件自动销毁。
/// </summary>
public class Verb_UseEWTurretHijack : Verb
{
    private static readonly MethodInfo ResetCurrentTargetMethod =
        AccessTools.Method(typeof(Building_TurretGun), "ResetCurrentTarget");

    public override bool Available()
    {
        var reloadable = ReloadableCompSource ?? EquipmentSource?.GetComp<CompApparelReloadable>();
        return reloadable != null && reloadable.CanBeUsed(out _) && base.Available();
    }

    public override bool IsUsableOn(Thing target)
    {
        return base.IsUsableOn(target) && IsValidTurretTarget(target, caster?.Faction, out _);
    }

    public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
    {
        if (!base.ValidateTarget(target, showMessages))
        {
            return false;
        }
        if (!IsValidTurretTarget(target.Thing, caster?.Faction, out var reason))
        {
            if (showMessages && !reason.NullOrEmpty())
            {
                Messages.Message(reason, target.Thing, MessageTypeDefOf.RejectInput, historical: false);
            }
            return false;
        }
        return true;
    }

    public override void OrderForceTarget(LocalTargetInfo target)
    {
        var pawn = CasterPawn;
        if (pawn == null)
        {
            return;
        }

        var job = JobMaker.MakeJob(
            DefDatabase<JobDef>.GetNamed("DMS_EW_UseTurretHijack"),
            target.Thing
        );
        job.verbToUse = this;
        job.playerForced = true;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    /// <summary>
    /// 目标必须为已生成、未处于迷雾中、具威胁性（排除泡沫灭火塔等）、非手动操纵且敌对的炮塔。
    /// </summary>
    public static bool IsValidTurretTarget(Thing target, Faction casterFaction, out string rejectReason)
    {
        if (target is not Building_Turret turret || !turret.Spawned || turret.Destroyed || !turret.def.CanHaveFaction)
        {
            rejectReason = "DMS.EW.TurretHijackInvalid".Translate();
            return false;
        }
        if (turret.Map == null || turret.Position.Fogged(turret.Map) || !turret.IsEverThreat)
        {
            rejectReason = "DMS.EW.TurretHijackInvalid".Translate();
            return false;
        }
        if (turret.GetComp<CompMannable>() != null || turret is IPawnCapacity)
        {
            rejectReason = "DMS.EW.TurretHijackManual".Translate(turret.LabelShort);
            return false;
        }
        if (turret.Faction == null || casterFaction == null || !turret.Faction.HostileTo(casterFaction))
        {
            rejectReason = "DMS.EW.TurretHijackNotHostile".Translate(turret.LabelShort);
            return false;
        }

        rejectReason = null;
        return true;
    }

    protected override bool TryCastShot()
    {
        var reloadable = ReloadableCompSource ?? EquipmentSource?.GetComp<CompApparelReloadable>();
        var holder = reloadable?.parent ?? EquipmentSource;
        if (reloadable == null || !reloadable.CanBeUsed(out _))
        {
            return false;
        }

        if (currentTarget.Thing is not Building_Turret turret)
        {
            return false;
        }

        var casterFaction = CasterPawn?.Faction ?? caster?.Faction ?? Faction.OfPlayer;
        if (!IsValidTurretTarget(turret, casterFaction, out _) || !CanHitTarget(turret))
        {
            return false;
        }

        // 1. 先从敌方集群脱离，再切换阵营，避免转阵营后仍留在敌方 Lord 名下或唤醒整组机械集群。
        turret.GetLord()?.Notify_BuildingLost(turret);
        turret.SetFaction(casterFaction);

        // 2. 休眠炮塔在脱离敌方 Lord 后独立唤醒并即时激活。
        var dormant = turret.GetComp<CompCanBeDormant>();
        if (dormant != null && !dormant.Awake)
        {
            dormant.WakeUp();
        }
        var initiatable = turret.GetComp<CompInitiatable>();
        if (initiatable != null && !initiatable.Initiated)
        {
            initiatable.initiationDelayTicksOverride = 1;
        }

        // 3. 清除旧的锁定/连射状态，防止转阵营瞬间仍将当前轮射击打向友军。
        if (turret is Building_TurretGun turretGun)
        {
            turretGun.OrderAttack(LocalTargetInfo.Invalid);
            ResetCurrentTargetMethod?.Invoke(turretGun, null);
            turretGun.AttackVerb?.Reset();
            if (turretGun.Active)
            {
                turretGun.TryStartShootSomething(canBeginBurstImmediately: false);
            }
        }

        // 4. 视觉、音效与消息反馈。
        if (CasterPawn != null && CasterPawn.Spawned && turret.Spawned && CasterPawn.Map == turret.Map)
        {
            FleckMaker.ConnectingLine(CasterPawn.DrawPos, turret.DrawPos, FleckDefOf.LineEMP, CasterPawn.Map);
        }
        var impactDef = DefDatabase<EffecterDef>.GetNamedSilentFail("DMS_EW_Effecter_SystemCrashImpact");
        if (impactDef != null && turret.Spawned)
        {
            var fx = impactDef.Spawn();
            fx.Trigger(turret, turret);
            fx.Cleanup();
        }
        if (turret.Spawned)
        {
            EWSoundDefOf.DMS_EW_LanceImpact.PlayOneShot(SoundInfo.InMap(new TargetInfo(turret.Position, turret.Map)));
        }
        Messages.Message(
            "DMS.EW.TurretHijacked".Translate(turret.LabelCap),
            new LookTargets(turret),
            MessageTypeDefOf.PositiveEvent
        );

        reloadable.UsedOnce();
        if (holder != null && !holder.Destroyed)
        {
            holder.Destroy(DestroyMode.Vanish);
        }

        ElectronicWarfareMod.Log($"turret hijacked: {turret.LabelShort} -> {casterFaction?.Name}");
        return true;
    }
}
