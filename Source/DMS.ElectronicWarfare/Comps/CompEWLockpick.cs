using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 「骇入/开锁」技能的持有者标记（设计文档 §3.3）。
/// ability：补发用的技能；缺省不补发。
/// </summary>
public class CompProperties_EWLockpick : CompProperties
{
    public AbilityDef ability;

    public CompProperties_EWLockpick()
    {
        compClass = typeof(CompEWLockpick);
    }
}

/// <summary>
/// PawnKindDef 的 abilities 只在生成时发放，旧存档里的 Ghost 拿不到后加的技能：
/// 由本 comp 在登场（含读档）时补发，已持有则不动（GainAbility 随 pawn 存档）。
/// 右键骇入提供器（FloatMenuOptionProvider_EWGhostHack）也以本 comp 识别可用单位。
/// </summary>
public class CompEWLockpick : ThingComp
{
    public CompProperties_EWLockpick Props => (CompProperties_EWLockpick)props;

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
        ElectronicWarfareMod.Log($"lockpick: {pawn.LabelShort} gained {ability.defName}");
    }
}
