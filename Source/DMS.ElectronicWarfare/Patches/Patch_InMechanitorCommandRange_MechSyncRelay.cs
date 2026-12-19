using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 机械指挥同步手环的指令范围扩展：在原版 MechanitorUtility.InMechanitorCommandRange
/// （及 Fortified 补丁）返回 false 后，检查同图任一己方穿戴者是否佩戴了 CompEWMechSyncRelay
/// 且覆盖目标格。要求机械体属于玩家派系且存在有效御械师（手环只扩范围、不替代御械师）。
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
        if (mech.Faction != Faction.OfPlayer || mech.GetOverseer() == null)
        {
            return;
        }
        var map = mech.MapHeld;
        if (map == null)
        {
            return;
        }
        if (CompEWMechSyncRelay.IsCoveredByAnyWearer(map, target.Cell))
        {
            __result = true;
        }
    }
}
