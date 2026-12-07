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
/// AddAndRemoveDynamicComponents 后置仍会补挂，带宽/控制组读幽灵自身 statBases（20/1）。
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
        // 只处理基类幽灵（现行 def 与既有存档皆是）；已是 HumanlikeOverseerMech 的废弃中间态
        // 存档不碰（无 CompOverseer 挂点，类级 GetGizmos 会空引用），重新生成即可。
        if (pawn.GetType() != typeof(HumanlikeMech) || pawn.mechanitor != null)
        {
            return;
        }
        pawn.mechanitor = new Pawn_MechanitorTracker(pawn);
        pawn.relations ??= new Pawn_RelationsTracker(pawn);
        pawn.mechanitor.Notify_PawnSpawned(true);
    }
}
