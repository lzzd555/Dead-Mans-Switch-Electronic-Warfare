using System.Collections.Generic;
using System.Linq;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵的御械 tracker 兜底补挂（2026-12-07 用户定稿：统一真 Pawn_MechanitorTracker 路线）。
/// 主通道是 Patch_EWMechanitorGate 放行 ShouldBeMechanitor 后由原版自己创建并保留 tracker；
/// 本补丁降级为兜底——万一原版创建路径未触发（加载时序边角），读档/生成的
/// AddAndRemoveDynamicComponents 后置仍会为玩家阵营幽灵补挂，带宽/控制组读幽灵自身 statBases（20/1）。
/// 口径须与 Patch_EWMechanitorGate 一致：仅处理玩家阵营幽灵，且未登场/未命名时不提前调
/// Notify_PawnSpawned(true)，避免在 GenerateNecessaryName 之前触发第三方
/// TotalAvailableControlGroups 补丁（如 RM2 的 GestaltEngine.dll）因 pawn.Name 为空而 NRE。
/// def 的 thingClass 已回退基类 HumanlikeMech，不再用 Fortified.HumanlikeOverseerMech +
/// CompOverseer 的 dummy 体系（2026-12-04 方案废弃）。若个别存档残留 HumanlikeOverseerMech
/// 类幽灵（def 已无 CompOverseer 挂点、类级 GetGizmos 会空引用），属废弃中间态，重新生成即可。
/// 注意：真 tracker 会带出原版「召唤 Boss 袭击」gizmo（Pawn_MechanitorTracker.GetGizmos 无条件
/// 返回），属原版机械师同款行为，不滤。
/// </summary>
[HarmonyPatch(typeof(PawnComponentsUtility), nameof(PawnComponentsUtility.AddAndRemoveDynamicComponents))]
[HarmonyPatchCategory("DMS.EW.LegacyGhostOverseer")]
public static class Patch_LegacyGhostOverseerMechanitor
{
    public static void Postfix(Pawn pawn)
    {
        if (pawn == null || !ModsConfig.BiotechActive || pawn.def.defName != "DMS_Mech_Ghost")
        {
            return;
        }
        // 与 Patch_EWMechanitorGate 口径一致：仅玩家阵营幽灵是御械师；无派系（如封存舱幽灵、
        // 第三方工具扫描用临时幽灵）不挂 tracker，待 SetFaction(OfPlayer) 时由主通道创建。
        if (pawn.Faction == null || !pawn.Faction.IsPlayer)
        {
            return;
        }
        // 只处理基类幽灵（现行 def 与既有存档皆是）；已是 HumanlikeOverseerMech 的废弃中间态
        // 存档不碰（无 CompOverseer 挂点，类级 GetGizmos 会空引用），重新生成即可。
        if (pawn.GetType() != typeof(HumanlikeMech))
        {
            return;
        }
        pawn.relations ??= new Pawn_RelationsTracker(pawn);
        if (pawn.mechanitor != null)
        {
            return;
        }
        pawn.mechanitor = new Pawn_MechanitorTracker(pawn);
        // 仅在已登场且已命名时通知控制组刷新；生成期/转阵营期 Name 仍可能为 null，
        // 交由原版 SpawnSetup 调用 Notify_PawnSpawned，避免第三方补丁解引用 pawn.Name 报错。
        if (pawn.Spawned && pawn.Name != null)
        {
            pawn.mechanitor.Notify_PawnSpawned(true);
        }
    }
}
