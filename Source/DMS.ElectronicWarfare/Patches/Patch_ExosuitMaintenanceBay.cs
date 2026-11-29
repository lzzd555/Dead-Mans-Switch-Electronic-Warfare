using System;
using System.Reflection;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 龙骑兵维护台的资格放行（2026-11-30 重做：自有兼容层，不再依赖 AssemblyMaster）。
/// Exosuit.Building_MaintenanceBay.AcceptablePawnKind 要求 RaceProps.Humanlike——DMS 全系
/// 人形机兵（intelligence=ToolUser）恒不满足；CanAcceptPawn 与右键「进入」选项都经过它。
/// 本 postfix 对种族 Def 挂有 ExosuitPilotMarker（canPilot=true）的单位在判定失败时翻回
/// 通过——与 AssemblyMaster 自家补丁（按它的扩展识别）同款手法，双方并存互不冲突。
/// 软依赖：类型经 AccessTools.TypeByName 解析，未装 Exosuit 框架时 Prepare 返回 false。
/// </summary>
[HarmonyPatch]
public static class Patch_ExosuitMaintenanceBay
{
    private static bool Prepare()
    {
        return TargetMethod() != null;
    }

    private static MethodBase TargetMethod()
    {
        var bay = AccessTools.TypeByName("Exosuit.Building_MaintenanceBay");
        return bay?.GetMethod("AcceptablePawnKind", new[] { typeof(Pawn) });
    }

    public static void Postfix(Pawn pawn, ref AcceptanceReport __result)
    {
        if (__result.Accepted || pawn?.def?.GetModExtension<ExosuitPilotMarker>()?.canPilot != true)
        {
            return;
        }
        __result = AcceptanceReport.WasAccepted;
    }
}
