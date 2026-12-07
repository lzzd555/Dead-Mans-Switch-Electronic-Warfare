using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵的御械者身份闸门（2026-12-07 实机：控制封存机兵时 NRE 风暴的根治）。
/// 原版 ShouldBeMechanitor = 装有机械链路植入物——幽灵天生觉醒、不装机械链路，永远 false。
/// 这不只挡 UI：PawnComponentsUtility.AddAndRemoveDynamicComponents 的原版体在每次生命周期
/// （读档、SetFaction、年龄_tracker、囚禁状态等）都会把「不该是御械师却挂着」的 tracker
/// **摘除**（PawnComponentsUtility.cs:314）。此前靠补丁事后重挂，但新 tracker 是空的——
/// 控制组分配全部丢失，而机兵侧的 Overseer 关系还在：GetControlGroup(mech) 返回 null，
/// ThinkNode_ConditionalWorkMode.Satisfied 与 CanDraftMech 直接解引用 NRE。
/// 此处直接让原版承认幽灵「本该是御械师」：原版自己创建并**永不摘除** tracker（310 行创建、
/// 314 行不再命中），控制组分配跨生命周期稳定；IsMechanitor = ShouldBeMechanitor && mechanitor
/// != null 自动为真，三条链（带宽面板、右键指派、休眠机兵骇入）全通。
/// ShouldBeMechanitor 全游戏仅三个消费点（上述两处 + IsMechanitor），无其他副作用面。
/// Patch_LegacyGhostOverseerMechanitor 降级为兜底（原版已代为创建，正常不再触发）。
/// </summary>
[HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.ShouldBeMechanitor))]
[HarmonyPatchCategory("DMS.EW.MechanitorGate")]
public static class Patch_EWMechanitorGate
{
    public static void Postfix(Pawn pawn, ref bool __result)
    {
        if (pawn != null && pawn.def.defName == "DMS_Mech_Ghost" && pawn.Faction != null && pawn.Faction.IsPlayer)
        {
            // 幽灵=天生御械师：无机械链路，但有真 tracker（原版代建）与 20/1 带宽控制组。
            __result = true;
        }
    }
}
