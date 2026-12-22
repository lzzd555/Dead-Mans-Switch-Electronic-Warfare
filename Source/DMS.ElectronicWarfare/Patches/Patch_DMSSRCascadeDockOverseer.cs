using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// Synthriada（DMSSR）级联坞的幽灵软兼容补丁。
/// DMSSR.Hediffs.HediffComp_SchizophreniaEmitter.GetHackOverseer() 只处理两类机体：
/// 1) Fortified.IOverseer（取 CompOverseer.dummyPawn）；
/// 2) 普通受控机兵（取 MechanitorUtility.GetOverseer(this.Pawn)）。
/// 幽灵使用原版真 Pawn_MechanitorTracker（thingClass 为 Fortified.HumanlikeMech，非 IOverseer）
/// 且独立不受监管，两支均不命中导致 GetHackOverseer() 恒返回 null、级联骇入静默跳过。
/// DMSSR 侧的 Capture() 在 OverseerUtility.GetOverseerComp(overseer) == null 时已自带
/// 原生御械师分支（直接 SetFaction + AddDirectRelation(Overseer)），故仅需在本方法返回 null
/// 时对玩家阵营且具备真御械师资格的幽灵返回其自身。
/// 软依赖：目标类型与方法经反射解析，未安装 Synthriada 时 Prepare 返回 false、不打补丁。
/// </summary>
[HarmonyPatch]
public static class Patch_DMSSRCascadeDockOverseer
{
    private const string EmitterTypeName = "DMSSR.Hediffs.HediffComp_SchizophreniaEmitter";
    private const string TargetMethodName = "GetHackOverseer";
    private const string GhostDefName = "DMS_Mech_Ghost";

    private static bool Prepare()
    {
        return TargetMethod() != null;
    }

    private static MethodBase TargetMethod()
    {
        Type emitterType = AccessTools.TypeByName(EmitterTypeName);
        if (emitterType == null)
        {
            return null;
        }
        // GetHackOverseer 为 internal 无参实例方法，须使用包含 NonPublic | Instance 的 AccessTools.Method。
        MethodInfo method = AccessTools.Method(emitterType, TargetMethodName, Type.EmptyTypes);
        return method != null && method.ReturnType == typeof(Pawn) ? method : null;
    }

    public static void Postfix(HediffComp __instance, ref Pawn __result)
    {
        if (__result != null || !ModsConfig.BiotechActive)
        {
            return;
        }
        Pawn pawn = __instance?.Pawn;
        if (pawn == null
            || pawn.Dead
            || !pawn.Spawned
            || pawn.Faction == null
            || pawn.relations == null
            || pawn.mechanitor == null)
        {
            return;
        }
        if (pawn.def?.defName != GhostDefName)
        {
            return;
        }
        if (MechanitorUtility.IsMechanitor(pawn))
        {
            __result = pawn;
        }
    }
}
