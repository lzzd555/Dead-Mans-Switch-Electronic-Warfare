using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵的信念度年龄系数守卫（2026-12-08 实机：日志两条红字）。
/// 殖民者化让幽灵持有意识形态，其 ideo 追踪器周期结算时会调
/// Pawn_IdeoTracker.CertaintyChangeFactor（私有 getter）——Biotech 启用时按年龄建曲线，
/// 去单位种族的生命阶段表里找 HumanlikeChild/HumanlikeAdult；幽灵是机兵种族
/// （只有 MechanoidFullyFormed），两次查找落空各 Log.Error 一次。
/// 原版假定「有理念者=类人种族」，机械体殖民者是殖民者化造出的未设想组合。
/// 此处前置拦截：幽灵直接返回 1f（机兵没有童年/成年之分，不该有年龄信念权重）——
/// 与退化曲线的既有行为一致（两查皆 0 时求值恒为 1），仅消除红字。
/// </summary>
[HarmonyPatch(typeof(Pawn_IdeoTracker), "get_CertaintyChangeFactor")]
[HarmonyPatchCategory("DMS.EW.GhostIdeoCertainty")]
public static class Patch_EWGhostIdeoCertainty
{
    private static readonly FieldInfo PawnField = AccessTools.Field(typeof(Pawn_IdeoTracker), "pawn");

    public static bool Prefix(Pawn_IdeoTracker __instance, ref float __result)
    {
        Pawn pawn = (Pawn)PawnField?.GetValue(__instance);
        if (pawn == null || pawn.def.defName != "DMS_Mech_Ghost")
        {
            return true;
        }

        __result = 1f;
        return false;
    }
}
