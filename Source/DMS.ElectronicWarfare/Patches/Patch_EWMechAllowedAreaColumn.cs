using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 管制页（Schedule 主按钮，表格=Restrict）的活动区单元格修复（2026-12-07 实机：幽灵行没有活动区）。
/// PawnColumnWorker_AllowedArea.DoCell 对机械体统一要求 GetOverseer() != null——无监管者的机械体
/// 不显示活动区选择器（原版语义：待机/失控机械体不可管束）。幽灵是天生觉醒的独立机兵，刻意不挂
/// OverseerSubject（不受控定位），于是整格留白。此处前置拦截幽灵的绘制：玩家阵营且
/// playerSettings.SupportsAllowedAreas 时直接代画 AreaAllowedGUI.DoAllowedAreaSelectors。
/// 读写的是 playerSettings.AreaRestrictionInPawnCurrentMap，执行侧
/// EffectiveAreaRestrictionInPawnCurrentMap（RespectsAllowedArea）不区分机械体，画出来即真正生效。
/// 子类 PawnColumnWorker_AllowedAreaWide 未覆写 DoCell，同受本前置覆盖。
/// </summary>
[HarmonyPatch(typeof(PawnColumnWorker_AllowedArea))]
public static class Patch_EWMechAllowedAreaColumn
{
    [HarmonyPrefix]
    [HarmonyPatch(nameof(PawnColumnWorker_AllowedArea.DoCell))]
    public static bool DoCell(Rect rect, Pawn pawn, PawnTable table)
    {
        if (pawn?.def == null || pawn.def.defName != "DMS_Mech_Ghost")
        {
            return true;
        }

        if (pawn.Faction == Faction.OfPlayer && pawn.playerSettings?.SupportsAllowedAreas == true)
        {
            AreaAllowedGUI.DoAllowedAreaSelectors(rect, pawn);
        }
        // 幽灵走不到原版任何分支（机械体且无监管者，原版只会留白），拦截后无需回原方法。
        return false;
    }
}
