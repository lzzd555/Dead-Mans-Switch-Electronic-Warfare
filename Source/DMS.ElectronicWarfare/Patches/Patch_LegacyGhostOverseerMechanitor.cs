using System.Collections.Generic;
using System.Linq;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 旧档幽灵的御械指派链路自愈（2026-12-07 实机：控制组看得到、机械体指派不上/划不了范围）。
/// 存档按保存的类名还原，旧幽灵运行时仍是基类 Fortified.HumanlikeMech——而原版全部指派入口
/// （右键「控制机械体」的 FloatMenuOptionProvider_Mechanitor、框选分配的 Designator_MechControlGroup）
/// 都键定 pawn.mechanitor != null，Fortified 自己的入口则键定 is IOverseer（类接口）：旧幽灵两头都不沾，
/// CompOverseer 的 dummy 体系只剩 UI 没有入口。照 FairyWing 领航员的做法给旧幽灵动态挂真
/// Pawn_MechanitorTracker（读档经 AddAndRemoveDynamicComponents 生命周期钩子自动补挂）：
/// Pawn.GetGizmos 自带 mechanitor 分支（完整控制 UI 自动出现），带宽/控制组读幽灵自身 statBases
/// （20/1），Overseer 关系挂幽灵本体、GetOverseer().mechanitor 链路闭合。
/// 新幽灵（HumanlikeOverseerMech）走 Fortified 原生接口体系，不进此分支。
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
        // 仅旧档：新培育的幽灵是 Fortified.HumanlikeOverseerMech（IOverseer 体系），不重复挂 tracker。
        if (pawn.GetType() != typeof(HumanlikeMech) || pawn.mechanitor != null)
        {
            return;
        }
        pawn.mechanitor = new Pawn_MechanitorTracker(pawn);
        pawn.relations ??= new Pawn_RelationsTracker(pawn);
        pawn.mechanitor.Notify_PawnSpawned(true);
    }
}
