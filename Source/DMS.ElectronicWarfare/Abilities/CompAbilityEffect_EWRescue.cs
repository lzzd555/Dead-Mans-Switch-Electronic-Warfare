using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>「救援」技能配置（完成音等沿用 CompProperties_AbilityEffect）。</summary>
public class CompProperties_AbilityEWRescue : CompProperties_AbilityEffect
{
    public CompProperties_AbilityEWRescue()
    {
        compClass = typeof(CompAbilityEffect_EWRescue);
    }
}

/// <summary>
/// MG-KM "Ghost" 的「救援」：走到目标身旁把它背起来——倒地与否均可，体型不大于 1 的友方单位即可。
/// 走位与前摇走原版贴身施放驱动（JobDriver_CastAbilityMelee），拾取在这里完成：原版「搬运单位」的
/// 右键入口只收倒地者，而搬运槽本身不检查被携带者的状态。作业名 DMS_EW_Rescue 在斗篷的静默施放列表里，
/// 整段作业不清零隐身进度；背起之后被携带者只要随穿戴者走动或待命，隐身照常保持。
/// 原版会在选目标、排队、走路与前摇每 tick 重复校验，目标失效则自动中断。
/// </summary>
public class CompAbilityEffect_EWRescue : CompAbilityEffect
{
    public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
    {
        if (!base.Valid(target, throwMessages))
        {
            return false;
        }
        if (EWRescueUtility.CanCarry(parent.pawn, target.Thing, out var reason))
        {
            return true;
        }
        if (throwMessages && target.HasThing && !reason.NullOrEmpty())
        {
            Messages.Message(reason, target.Thing, MessageTypeDefOf.RejectInput, false);
        }
        return false;
    }

    public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
    {
        return base.CanApplyOn(target, dest) && EWRescueUtility.CanCarry(parent.pawn, target.Thing, out _);
    }

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        base.Apply(target, dest); // 完成音等

        var carrier = parent.pawn;
        var carried = target.Thing as Pawn;
        if (!EWRescueUtility.CanCarry(carrier, carried, out var reason))
        {
            if (!reason.NullOrEmpty())
            {
                Messages.Message(reason, carrier, MessageTypeDefOf.RejectInput, false);
            }
            return;
        }

        // 2026-12-03 实机教训：必须走整数重载（原版搬运作业 Toils_Haul.StartCarryThing 同款）——
        // 它内部的 SplitOff 会把还「在场」的目标先下架再入容器；布尔重载直接 TryAdd，对一切仍在场上的
        // 东西都会被地图容器拦下（日志实证：「already in another container … Map-0-PlayerHome」），
        // 表现为只能背起倒地后被放下的单位、背不起还在场上的单位。
        if (carrier.carryTracker.TryStartCarry(carried, 1, reserve: false) == 0)
        {
            ElectronicWarfareMod.Log($"rescue: {carrier.LabelShort} could not start carrying {carried.LabelShort}");
            return;
        }

        ElectronicWarfareMod.Log($"rescue: {carrier.LabelShort} is carrying {carried.LabelShort} (downed={carried.Downed})");
        Messages.Message("DMS.EW.RescuePickup".Translate(carried.LabelShort, carrier.LabelShort), carrier, MessageTypeDefOf.PositiveEvent, false);
    }
}
