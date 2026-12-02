using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 「救援」技能的持有者标记。ability：补发用的技能；缺省不补发。
/// </summary>
public class CompProperties_EWRescue : CompProperties
{
    public AbilityDef ability;

    public CompProperties_EWRescue()
    {
        compClass = typeof(CompEWRescue);
    }
}

/// <summary>
/// 与 CompEWLockpick 同理：PawnKindDef 的 abilities 只在生成时发放，旧存档里的 Ghost 拿不到后加的技能，
/// 由本 comp 在登场（含读档）时补发，已持有则不动（GainAbility 随 pawn 存档）。
/// </summary>
public class CompEWRescue : ThingComp
{
    public CompProperties_EWRescue Props => (CompProperties_EWRescue)props;

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        EnsureAbility();
    }

    private void EnsureAbility()
    {
        var pawn = parent as Pawn;
        var ability = Props.ability;
        if (pawn?.abilities == null || ability == null || pawn.abilities.GetAbility(ability) != null)
        {
            return;
        }
        pawn.abilities.GainAbility(ability);
        ElectronicWarfareMod.Log($"rescue: {pawn.LabelShort} gained {ability.defName}");
    }
}
