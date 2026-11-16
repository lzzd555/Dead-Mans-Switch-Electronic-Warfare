using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>主动光学隐身技能配置：施加的隐身 Hediff（自带 900 ticks 自动消退）。</summary>
public class CompProperties_AbilityEWCamouflage : CompProperties_AbilityEffect
{
    public HediffDef hediffDef;

    public CompProperties_AbilityEWCamouflage()
    {
        compClass = typeof(CompAbilityEffect_EWCamouflage);
    }
}

/// <summary>MG-KM "Ghost" 的主动光学隐身：向自身施加限时隐形 Hediff。</summary>
public class CompAbilityEffect_EWCamouflage : CompAbilityEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        base.Apply(target, dest);
        var props = (CompProperties_AbilityEWCamouflage)this.props;
        if (props.hediffDef != null && parent.pawn?.health != null)
        {
            parent.pawn.health.AddHediff(props.hediffDef);
        }
    }
}
