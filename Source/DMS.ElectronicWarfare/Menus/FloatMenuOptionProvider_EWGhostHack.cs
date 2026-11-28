using System.Collections.Generic;
using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Menus;

/// <summary>
/// 幽灵的右键骇入入口（设计文档 §3.3）。原版把右键「骇入」对全部机械体隐藏——转发建筑自带选项的
/// FloatMenuOptionProvider_FromThing 与产出「优先骇入」的 FloatMenuOptionProvider_WorkGivers 都是
/// MechanoidCanDo = false——目标建筑上的「骇入」按钮又只认人类殖民者，征召态的 Ghost 因此接不到原版
/// 骇入作业，斗篷的静默骇入豁免也就无从生效。本提供器把原版选项补给持有「骇入/开锁」的单位；
/// 资格判定（锁定、技能、路径）与后续任务全部沿用原版（CompHackable.CanHackNow + JobDriver_Hack）。
/// 提供器由 FloatMenuMakerMap 按子类自动实例化，无需注册。
/// </summary>
public class FloatMenuOptionProvider_EWGhostHack : FloatMenuOptionProvider
{
    protected override bool Drafted => true;

    protected override bool Undrafted => true;

    protected override bool Multiselect => false;

    protected override bool MechanoidCanDo => true;

    // 原版 Hack WorkGiver 同样要求 Manipulation。
    protected override bool RequiresManipulation => true;

    protected override bool AppliesInt(FloatMenuContext context)
    {
        // 1.7 的骇入属于 Core（CompHackable、Hack 作业与 HackingSpeed 都不在 DLC 后面），不需要按 DLC 守卫。
        return context.FirstSelectedPawn?.GetComp<CompEWLockpick>() != null;
    }

    public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing, FloatMenuContext context)
    {
        var pawn = context.FirstSelectedPawn;
        if (pawn == null || !clickedThing.TryGetComp(out CompHackable hackable) || hackable.Props.onlyRemotelyHackable)
        {
            yield break;
        }

        AcceptanceReport report = hackable.CanHackNow(pawn);
        if (report.Accepted)
        {
            yield return new FloatMenuOption("Hack".Translate(clickedThing.Label), () =>
            {
                ElectronicWarfareMod.Log($"lockpick: {pawn.LabelShort} ordered to hack {clickedThing.LabelCap}");
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Hack, clickedThing), JobTag.Misc);
            });
            yield break;
        }

        // 已骇入的目标不再打扰；其余给出禁用项说明原因（锁定中、无法到达等），与原版一致。
        if (hackable.IsHacked)
        {
            yield break;
        }
        yield return new FloatMenuOption("CannotHack".Translate(clickedThing.Label) + ": " + report.Reason.CapitalizeFirst(), null);
    }
}
