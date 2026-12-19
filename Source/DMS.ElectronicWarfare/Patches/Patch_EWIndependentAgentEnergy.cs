using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 独立作战单元（无监管幽灵）的充电阈值与工作模式查询补丁：
/// 原版 JobGiver_GetEnergy 在 GetMechControlGroup() == null 时直接返回 100% 电量，
/// 导致无监管幽灵电量刚掉一点就会优先跑去充电。这里在无控制组时接入
/// CompEWIndependentAgent 的自身阈值（默认 5% ~ 100%）与 SelfWorkMode.ignoreGroupChargeLimits。
/// </summary>
[HarmonyPatch(typeof(JobGiver_GetEnergy), nameof(JobGiver_GetEnergy.GetMinAutorechargeThreshold))]
public static class Patch_EWIndependentAgent_MinRechargeThreshold
{
    public static bool Prefix(Pawn pawn, ref int __result)
    {
        if (pawn == null || pawn.Faction != Faction.OfPlayer || pawn.GetMechControlGroup() != null)
        {
            return true;
        }
        var agent = pawn.GetComp<CompEWIndependentAgent>();
        if (agent == null)
        {
            return true;
        }
        int maxEnergy = pawn.RaceProps.maxMechEnergy;
        __result = agent.SelfWorkMode.ignoreGroupChargeLimits
            ? maxEnergy
            : Mathf.RoundToInt(maxEnergy * agent.RechargeThresholds.min);
        return false;
    }
}

[HarmonyPatch(typeof(JobGiver_GetEnergy), nameof(JobGiver_GetEnergy.GetMaxRechargeLimit))]
public static class Patch_EWIndependentAgent_MaxRechargeLimit
{
    public static bool Prefix(Pawn pawn, ref float __result)
    {
        if (pawn == null || pawn.Faction != Faction.OfPlayer || pawn.GetMechControlGroup() != null)
        {
            return true;
        }
        var agent = pawn.GetComp<CompEWIndependentAgent>();
        if (agent == null)
        {
            return true;
        }
        int maxEnergy = pawn.RaceProps.maxMechEnergy;
        __result = agent.SelfWorkMode.ignoreGroupChargeLimits
            ? maxEnergy
            : Mathf.RoundToInt(maxEnergy * agent.RechargeThresholds.max);
        return false;
    }
}

[HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.GetMechWorkMode))]
public static class Patch_EWIndependentAgent_GetMechWorkMode
{
    public static void Postfix(Pawn pawn, ref MechWorkModeDef __result)
    {
        if (__result != null || pawn == null || pawn.Faction != Faction.OfPlayer)
        {
            return;
        }
        var agent = pawn.GetComp<CompEWIndependentAgent>();
        if (agent != null)
        {
            __result = agent.SelfWorkMode;
        }
    }
}
