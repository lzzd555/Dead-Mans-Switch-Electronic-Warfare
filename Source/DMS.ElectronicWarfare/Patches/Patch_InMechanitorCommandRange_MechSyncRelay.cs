using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 觉醒幽灵由 Fortified 放行指挥距离，只校验目标和带宽。其它机兵沿用手环的同图中继。
/// </summary>
[HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.InMechanitorCommandRange))]
public static class Patch_InMechanitorCommandRange_MechSyncRelay
{
    [HarmonyAfter("Fortified")]
    public static void Postfix(Pawn mech, LocalTargetInfo target, ref bool __result)
    {
        if (CompEWIndependentAgent.IsPlayerGhost(mech))
        {
            // 御械师可以在另一地图或远行队中，指令目标必须在幽灵当前地图上。
            var map = mech.MapHeld;
            __result = __result && map != null && target.IsValid
                && (!target.HasThing || target.Thing.MapHeld == map)
                && target.Cell.InBounds(map)
                && !Patch_EWGhostAwakening.HasInsufficientBandwidth(mech);
            return;
        }

        if (__result || mech == null || !target.IsValid || mech.Faction != Faction.OfPlayer
            || mech.GetOverseer() == null || mech.MapHeld == null)
        {
            return;
        }
        if (CompEWMechSyncRelay.IsCoveredByAnyWearer(mech.MapHeld, target.Cell))
        {
            __result = true;
        }
    }
}
