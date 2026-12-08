using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>「骇入/开锁」技能配置（完成音、特效等沿用 CompProperties_AbilityEffect）。</summary>
public class CompProperties_AbilityEWLockpick : CompProperties_AbilityEffect
{
    public CompProperties_AbilityEWLockpick()
    {
        compClass = typeof(CompAbilityEffect_EWLockpick);
    }
}

/// <summary>
/// MG-KM "Ghost" 的「骇入/开锁」：对密封门与非己方阵营的门（敌对、中立、友方）开锁。
/// 走到门边后的 3 秒是原版 warmup（随瞄准时间系数缩短——协同越满开锁越快），
/// 到点后由本组件执行开锁。原版会在选目标、排队、走路与前摇每 tick 重复校验，门失效则自动中断。
/// </summary>
public class CompAbilityEffect_EWLockpick : CompAbilityEffect
{
    public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
    {
        if (!base.Valid(target, throwMessages))
        {
            return false;
        }
        if (EWHackUtility.CanPick(target.Thing, out var reason))
        {
            return true;
        }
        if (throwMessages && target.HasThing)
        {
            Messages.Message(reason, target.Thing, MessageTypeDefOf.RejectInput, false);
        }
        return false;
    }

    public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
    {
        return base.CanApplyOn(target, dest) && EWHackUtility.CanPick(target.Thing, out _);
    }

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        base.Apply(target, dest); // 完成音等
        if (EWHackUtility.CanPick(target.Thing, out _) && EWHackUtility.Unlock(target.Thing, parent.pawn))
        {
            Messages.Message("DMS.EW.LockpickDone".Translate(target.Thing.LabelCap), target.Thing, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
    {
        // 悬停在不可开锁的门上时说明原因（原版对无效目标只画禁止图标）。
        if (target.HasThing && !EWHackUtility.CanPick(target.Thing, out var reason))
        {
            return reason;
        }
        return null;
    }

    public override string ExtraTooltipPart()
    {
        // 技能面板只显示 warmupTime 原值；这里补上按当前瞄准时间系数折算后的实际用时。
        var verb = parent.def.verbProperties;
        if (parent.pawn == null || verb == null || verb.warmupTime <= 0f)
        {
            return null;
        }
        float seconds = verb.warmupTime * parent.pawn.GetStatValue(StatDefOf.AimingDelayFactor);
        return "DMS.EW.LockpickScaling".Translate(seconds.ToString("F1"));
    }
}
