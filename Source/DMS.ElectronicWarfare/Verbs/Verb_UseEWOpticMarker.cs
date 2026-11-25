using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace DMS.ElectronicWarfare.Verbs;

/// <summary>
/// 光学弱点标记枪的释放动词：射程 50、需要视线、可对任意活体单位（人类/机械体/动物/实体）
/// 施加 60 秒光学弱点标记（承伤 +50%、被命中概率 +50%）。
/// </summary>
public class Verb_UseEWOpticMarker : Verb
{
    private CompEWLance MarkerComp =>
        (ReloadableCompSource?.parent ?? EquipmentSource)?.GetComp<CompEWLance>();

    public override bool Available()
    {
        var comp = MarkerComp;
        if (comp == null || comp.Props.effectDef == null)
        {
            return false;
        }
        return base.Available();
    }

    public override bool IsUsableOn(Thing target)
    {
        return base.IsUsableOn(target) && IsValidTarget(target as Pawn);
    }

    public override void OrderForceTarget(LocalTargetInfo target)
    {
        var pawn = CasterPawn;
        if (pawn == null)
        {
            return;
        }

        var job = JobMaker.MakeJob(
            DefDatabase<JobDef>.GetNamed("DMS_EW_UseOpticMarker"),
            target.Thing
        );
        job.verbToUse = this;
        job.playerForced = true;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    private static bool IsValidTarget(Pawn pawn)
    {
        return pawn != null && !pawn.Dead && pawn.health != null;
    }

    protected override bool TryCastShot()
    {
        var comp = MarkerComp;
        var reloadable = ReloadableCompSource ?? EquipmentSource?.GetComp<CompApparelReloadable>();
        if (comp == null || comp.Props.effectDef == null || reloadable == null || !reloadable.CanBeUsed(out _))
        {
            return false;
        }

        var target = currentTarget.Pawn;
        if (!IsValidTarget(target) || !CanHitTarget(target))
        {
            return false;
        }

        var hediff = target.health.hediffSet.GetFirstHediffOfDef(comp.Props.effectDef)
            ?? target.health.AddHediff(comp.Props.effectDef);
        if (hediff == null)
        {
            return false;
        }

        int duration = comp.Props.normalDurationTicks > 0 ? comp.Props.normalDurationTicks : 3600;
        var disappears = hediff.TryGetComp<HediffComp_Disappears>();
        if (disappears != null)
        {
            disappears.ticksToDisappear = duration;
        }

        if (CasterPawn != null && CasterPawn.Spawned && target.Spawned && CasterPawn.Map == target.Map)
        {
            FleckMaker.ConnectingLine(CasterPawn.DrawPos, target.DrawPos, FleckDefOf.LineEMP, CasterPawn.Map);
        }
        if (target.Spawned)
        {
            EWSoundDefOf.DMS_EW_OpticMarkerLock.PlayOneShot(SoundInfo.InMap(new TargetInfo(target.Position, target.Map)));
        }

        reloadable.UsedOnce();
        ElectronicWarfareMod.Log($"optic weakness marked {target.LabelShort} for {duration} ticks");
        return true;
    }
}
