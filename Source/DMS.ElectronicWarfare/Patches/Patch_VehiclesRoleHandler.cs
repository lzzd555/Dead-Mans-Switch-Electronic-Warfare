using System;
using System.Reflection;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// Vehicle Framework 的岗位资格放行（2026-11-30）。
/// Vehicles.VehicleRoleHandler.CanOperateRole（静态版，实例版最终也调它）明确排除
/// pawn.IsColonyMech——玩家阵营机械体一律不合格，幽灵中招。此处按 AssemblyMaster
/// Patch_Vehicle_CanOperateRole_Reflection 的同款手法打 postfix：单位带
/// CompProperties_EWIndependentAgent.canBoardVehicles 且其余条件全部满足（工具使用者、
/// 未倒地 / 死亡 / 精神崩溃、非囚犯、有操作与意识能力——即唯一失败原因只能是 IsColonyMech）
/// 时翻回 true。与 DMSAM 自己的那份补丁互不冲突（双方都只在 false 时翻 true）。
/// 软依赖：类型经 AccessTools.TypeByName 解析，未装 Vehicle Framework 时 Prepare 返回
/// false、补丁不生效。炮塔岗位的「暴力工作禁用」条件未复检（幽灵可狩猎，未禁暴力；
/// 与 DMSAM 的放行条件一致）。
/// </summary>
[HarmonyPatch]
public static class Patch_VehiclesRoleHandler
{
    private static bool Prepare()
    {
        // 用 __argsType 之外的方式确认签名：静态 CanOperateRole(Pawn, HandlingType)。
        return TargetMethod() != null;
    }

    private static MethodBase TargetMethod()
    {
        var handler = AccessTools.TypeByName("Vehicles.VehicleRoleHandler");
        if (handler == null)
        {
            return null;
        }
        foreach (var method in handler.GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (method.Name != "CanOperateRole")
            {
                continue;
            }
            var parameters = method.GetParameters();
            if (parameters.Length == 2 && parameters[0].ParameterType == typeof(Pawn))
            {
                return method;
            }
        }
        return null;
    }

    public static void Postfix(Pawn pawn, ref bool __result)
    {
        if (__result
            || pawn?.GetComp<CompEWIndependentAgent>()?.Props.canBoardVehicles != true)
        {
            return;
        }

        bool othersHold = pawn.RaceProps.ToolUser
            && !pawn.Downed
            && !pawn.Dead
            && !pawn.InMentalState
            && !pawn.IsPrisoner
            && pawn.health?.capacities != null
            && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
            && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Consciousness);
        if (othersHold)
        {
            __result = true;
        }
    }
}
