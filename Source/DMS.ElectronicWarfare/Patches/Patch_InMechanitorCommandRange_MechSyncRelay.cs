using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 为受控幽灵和机械指挥同步手环扩展指令范围。只放宽目标距离，不修改觉醒或监管关系。
/// </summary>
[HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.InMechanitorCommandRange))]
public static class Patch_InMechanitorCommandRange_MechSyncRelay
{
    public static void Postfix(Pawn mech, LocalTargetInfo target, ref bool __result)
    {
        if (__result || mech == null || !target.IsValid)
        {
            return;
        }
        if (mech.Faction != Faction.OfPlayer)
        {
            return;
        }
        var overseer = mech.GetOverseer();
        var map = mech.MapHeld;
        if (overseer == null || map == null)
        {
            return;
        }

        // 被接管后仍可全图指挥幽灵本身。下属不继承此能力，带宽不足时也不授予豁免。
        if (mech.def.defName == CompEWStealthCloak.GhostDefName
            && overseer.MapHeld == map && overseer.mechanitor != null
            && overseer.mechanitor.ControlledPawns.Contains(mech)
            && (!target.HasThing || target.Thing.MapHeld == map)
            && target.Cell.InBounds(map))
        {
            __result = true;
            return;
        }

        if (CompEWMechSyncRelay.IsCoveredByAnyWearer(map, target.Cell))
        {
            __result = true;
        }
    }
}
