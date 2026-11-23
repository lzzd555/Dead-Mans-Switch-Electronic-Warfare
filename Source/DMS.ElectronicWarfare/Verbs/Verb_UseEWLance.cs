using DMS.ElectronicWarfare.Comps;
using DMS.ElectronicWarfare.HediffComps;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace DMS.ElectronicWarfare.Verbs;

/// <summary>
/// 一次性电子战配件的释放动词：贴身（射程 1.49 格）对单个机械体注入效果，随后配件自动销毁。
/// 超重型目标（PawnKindDef.mechWeightClass == UltraHeavy）使用延长/限时参数。
/// </summary>
public class Verb_UseEWLance : Verb
{
    private CompEWLance LanceComp => EquipmentSource?.GetComp<CompEWLance>();

    public override bool Available()
    {
        var comp = LanceComp;
        if (comp == null || comp.Props.effectDef == null)
        {
            return false;
        }
        return base.Available();
    }

    public override bool IsUsableOn(Thing target)
    {
        return base.IsUsableOn(target) && IsValidMechTarget(target as Pawn);
    }

    /// <summary>
    /// 走专用 Job（DMS_EW_UseLance）而非默认 AttackStatic：1.7 的 JobDriver_AttackStatic
    /// 忽略 verbToUse、以 TryGetAttackVerb 自选攻击动词，onlyManualCast 的本动词会被
    /// 过滤掉而回退为徒手近战——这是"用配件却去平A"的根因。
    /// </summary>
    public override void OrderForceTarget(LocalTargetInfo target)
    {
        var pawn = CasterPawn;
        if (pawn == null)
        {
            return;
        }

        var job = JobMaker.MakeJob(
            DefDatabase<JobDef>.GetNamed("DMS_EW_UseLance"),
            target.Thing
        );
        job.verbToUse = this;
        job.playerForced = true;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    private static bool IsValidMechTarget(Pawn pawn)
    {
        return pawn != null && !pawn.Dead && pawn.RaceProps.IsMechanoid;
    }

    protected override bool TryCastShot()
    {
        var comp = LanceComp;
        var holder = EquipmentSource;
        var reloadable = holder?.GetComp<CompApparelReloadable>();
        if (comp == null || comp.Props.effectDef == null || reloadable == null || !reloadable.CanBeUsed(out _))
        {
            return false;
        }

        var target = currentTarget.Pawn;
        if (!IsValidMechTarget(target))
        {
            return false;
        }

        // 累积注入：已有同 Def 实例则叠加严重度（额外推进半程），否则新增；
        // Configure 会同步执行注入瞬间的强制停机。
        bool preExisting = target.health.hediffSet.GetFirstHediffOfDef(comp.Props.effectDef) != null;
        var hediff = preExisting
            ? target.health.hediffSet.GetFirstHediffOfDef(comp.Props.effectDef)
            : target.health.AddHediff(comp.Props.effectDef);
        if (hediff == null)
        {
            return false;
        }
        if (preExisting)
        {
            hediff.Severity += 0.5f;
        }

        bool ultraheavy = target.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy;
        int duration = ultraheavy ? comp.Props.ultraheavyDurationTicks : comp.Props.normalDurationTicks;
        hediff.TryGetComp<HediffComp_EWLanceEffect>()?.Configure(target, duration);
        if (target.Spawned)
        {
            EWSoundDefOf.DMS_EW_LanceImpact.PlayOneShot(SoundInfo.InMap(new TargetInfo(target.Position, target.Map)));
        }

        reloadable.UsedOnce();
        // 一次性配件：用完即毁。
        holder.Destroy(DestroyMode.Vanish);
        return true;
    }
}
