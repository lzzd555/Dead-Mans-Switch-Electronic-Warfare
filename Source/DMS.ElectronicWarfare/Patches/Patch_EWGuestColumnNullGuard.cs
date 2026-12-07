using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 访客列空引用守卫（2026-12-07 实机：工作页整页打不开）。工作/指派等 PawnTable 含 Guest 列
/// （Ideology 启用时），表内单位列表来自 MapPawns.FreeColonists——殖民者化注入的幽灵也在其中；
/// PawnColumnWorker_Guest.GetIconFor 直接读 pawn.guest.GetIcon()，而机械体没有 guest 追踪器
/// （PawnComponentsUtility 只给类人单位创建），整表 RecacheRowHeights 即 NRE。此处前置拦截：
/// guest 为空的单位图标/提示一律返回 null（原版对「无状态」本就画空图标，语义不变）。
/// </summary>
[HarmonyPatch(typeof(PawnColumnWorker_Guest))]
public static class Patch_EWGuestColumnNullGuard
{
    [HarmonyPrefix]
    [HarmonyPatch("GetIconFor")] // protected override，用字符串指定（nameof 对保护级成员不可及）
    public static bool GetIconFor(Pawn pawn, ref Texture2D __result)
    {
        if (pawn?.guest == null)
        {
            __result = null;
            return false;
        }
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch("GetIconTip")]
    public static bool GetIconTip(Pawn pawn, ref string __result)
    {
        if (pawn?.guest == null)
        {
            __result = null;
            return false;
        }
        return true;
    }
}
