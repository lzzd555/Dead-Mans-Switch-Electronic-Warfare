using DMS.ElectronicWarfare.Comps;
using DMS.ElectronicWarfare.HediffComps;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Verbs;

/// <summary>
/// 一次性电子战配件的释放动词：贴身（射程 1.49 格）对单个机械体注入效果，随后配件自动销毁。
/// 超重型目标（PawnKindDef.mechWeightClass == UltraHeavy）使用延长/限时参数。
/// </summary>
public class Verb_UseEWLance : Verb
{
    private CompEWLance LanceComp => (caster as ThingWithComps)?.GetComp<CompEWLance>();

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

    private static bool IsValidMechTarget(Pawn pawn)
    {
        return pawn != null && !pawn.Dead && pawn.RaceProps.IsMechanoid;
    }

    protected override bool TryCastShot()
    {
        var comp = LanceComp;
        var holder = caster as ThingWithComps;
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

        var hediff = target.health.AddHediff(comp.Props.effectDef);
        if (hediff == null)
        {
            return false;
        }

        bool ultraheavy = target.RaceProps.mechWeightClass == MechWeightClassDefOf.UltraHeavy;
        int duration = ultraheavy ? comp.Props.ultraheavyDurationTicks : comp.Props.normalDurationTicks;
        hediff.TryGetComp<HediffComp_EWLanceEffect>()?.Configure(target, duration);

        reloadable.UsedOnce();
        // 一次性配件：用完即毁。
        caster.Destroy(DestroyMode.Vanish);
        return true;
    }
}
