using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Hediffs;

/// <summary>「装上即授予技能」配置：abilityDef 为要授予的 AbilityDef。</summary>
public class HediffCompProperties_EWAbilityGranter : HediffCompProperties
{
    public AbilityDef abilityDef;

    public HediffCompProperties_EWAbilityGranter()
    {
        compClass = typeof(HediffComp_EWAbilityGranter);
    }
}

/// <summary>
/// 装上义体即授予技能（幂等，GetAbility 判重），摘除义体即收回。授予关系由 Pawn_AbilityTracker
/// 自行存档，本组件无状态。原版没有「hediff → 技能」的现成挂点（基因系统有，hediff 没有），这是最小自实现。
/// CompPostPostAdd/CompPostPostRemoved 只覆盖运行时装/摘——旧存档已装者的读档对账由
/// GameComponent_EWSystemCrashSync.FinalizeInit 负责（tick 惰性补授在暂停状态下永远不触发，已弃）。
/// </summary>
public class HediffComp_EWAbilityGranter : HediffComp
{
    private HediffCompProperties_EWAbilityGranter Props => (HediffCompProperties_EWAbilityGranter)props;

    public override void CompPostPostAdd(DamageInfo? dinfo)
    {
        GrantIfMissing();
    }

    public override void CompPostPostRemoved()
    {
        var tracker = Pawn?.abilities;
        if (tracker != null && Props.abilityDef != null)
        {
            tracker.RemoveAbility(Props.abilityDef);
        }
    }

    private void GrantIfMissing()
    {
        var tracker = Pawn?.abilities;
        if (tracker == null || Props.abilityDef == null)
        {
            return;
        }
        if (tracker.GetAbility(Props.abilityDef) == null)
        {
            tracker.GainAbility(Props.abilityDef);
            ElectronicWarfareMod.Log($"ability granter: granted {Props.abilityDef.defName} to {Pawn.LabelShort}");
        }
    }
}
