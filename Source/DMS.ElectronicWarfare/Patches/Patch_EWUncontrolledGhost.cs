using System.Collections.Generic;
using System.Reflection;
using DMS.ElectronicWarfare.Comps;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵的「不受监管」语义守卫（2026-12-07 实机：选中幽灵即 CanDraftMech NRE；
/// 2026-12-13 23:25 会话补强：控制幽灵后原版 Satisfied 对失同步关系 NRE）。
/// 御械师与机兵间的 Overseer 关系是**双向存储**的：机兵侧（mech.relations→御械师，
/// GetOverseer 读这边）与御械师侧（mechanitor.relations→机兵，OverseenPawns 读这边）。
/// 原版人类御械师两侧都有但无害——人类不是机械体，征召/工作模式等代码不会对他们执行
/// GetOverseer 链。幽灵是机械体御械师：选中它出征召按钮时 CanDraftMech(幽灵) →
/// GetOverseer(幽灵) 读到御械师侧关系、把**它监管的机兵**当成它的监管者——机兵没有
/// mechanitor，`overseer.mechanitor.CanControlMechs` 当场 NRE。
///
/// 语义是**过滤而非全灭**：监管者按定义必须是御械师（IsMechanitor）——御械师侧关系
/// （伙伴是它监管的普通机兵）被滤掉，真御械师伙伴（另一台幽灵御械师接管本幽灵）照常
/// 返回，控制 / 断开链完整（关系与控制组由原版 PawnRelationWorker_Overseer 在建/断
/// 关系时自动维护）；未被接管时解析为 null，CanDraftMech 修复不受影响。
/// 补强：判定「真御械师」还要求**它的控制组里确实装着本幽灵**（GetControlGroup != null）——
/// 当天反复控制/断开测试会留下失同步的陈旧关系（关系在、控制组没装人），把它当监管者返回
/// 会让原版 ThinkNode_ConditionalWorkMode.Satisfied 的 `GetControlGroup(pawn).WorkMode`
/// 裸解引用 NRE；过滤后这类残迹解析为 null（独立幽灵走默认 Work 模式），真实监管者不漏。
/// 注：幽灵作为被控机兵时思维树偶发「作业派发-失败」同步循环——那是作业系统层的
/// 缺陷，由 Patch_EWJobLoopGuard 断路，不在本补丁扩大封锁面。
/// </summary>
[HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.GetOverseer))]
[HarmonyPatchCategory("DMS.EW.UncontrolledGhost")]
public static class Patch_EWUncontrolledGhost
{
    public static void Postfix(Pawn pawn, ref Pawn __result)
    {
        if (pawn == null || pawn.def.defName != "DMS_Mech_Ghost")
        {
            return;
        }
        __result = ResolveOverseer(pawn, __result);
    }

    // 原版 State 每 tick 多次查询。直接遍历，避免在这里为每次查询分配捕获 pawn 的委托。
    internal static Pawn ResolveOverseer(Pawn pawn, Pawn first)
    {
        if (HoldsGhostInControlGroup(first, pawn))
        {
            return first;
        }
        var relations = pawn.relations?.DirectRelations;
        if (relations == null)
        {
            return null;
        }
        foreach (var relation in relations)
        {
            if (relation.def == PawnRelationDefOf.Overseer && relation.otherPawn != first
                && HoldsGhostInControlGroup(relation.otherPawn, pawn))
            {
                return relation.otherPawn;
            }
        }
        return null;
    }

    /// <summary>候选者是否为「控制组里装着该幽灵的御械师」——监管者的完整语义。</summary>
    private static bool HoldsGhostInControlGroup(Pawn candidate, Pawn ghost)
    {
        return candidate?.mechanitor != null
            && MechanitorUtility.IsMechanitor(candidate)
            && candidate.mechanitor.GetControlGroup(ghost) != null;
    }
}

/// <summary>
/// 这两个组件都直接读第一条双向关系，绕过 GetOverseer。让 Fortified 的周期检查和
/// 原版的监管状态读到同一位真实监管者，保留正常的带宽判断和断开功能。
/// </summary>
[HarmonyPatch]
public static class Patch_EWGhostComponentOverseer
{
    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.PropertyGetter(typeof(CompDeadManSwitch), nameof(CompDeadManSwitch.Overseer));
        yield return AccessTools.PropertyGetter(typeof(CompOverseerSubject), "Overseer");
    }

    public static void Postfix(ThingComp __instance, ref Pawn __result)
    {
        if (__result != null && __instance.parent is Pawn pawn
            && pawn.def.defName == CompEWStealthCloak.GhostDefName && pawn.Faction == Faction.OfPlayer)
        {
            __result = Patch_EWUncontrolledGhost.ResolveOverseer(pawn, __result);
        }
    }
}

/// <summary>
/// 关系 worker 在双向关系写入前、删除中执行。等两端关系和控制组都更新完再同步，
/// 兼容任一方发起的断开、转交，以及两台幽灵互为关系端点的情况。
/// </summary>
[HarmonyPatch]
public static class Patch_EWGhostControlChanged
{
    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Pawn_RelationsTracker), nameof(Pawn_RelationsTracker.AddDirectRelation));
        yield return AccessTools.Method(typeof(Pawn_RelationsTracker), nameof(Pawn_RelationsTracker.TryRemoveDirectRelation));
    }

    public static void Postfix(Pawn ___pawn, PawnRelationDef def, Pawn otherPawn)
    {
        if (def != PawnRelationDefOf.Overseer)
        {
            return;
        }
        ___pawn.GetComp<CompEWIndependentAgent>()?.SyncAwakening();
        otherPawn.GetComp<CompEWIndependentAgent>()?.SyncAwakening();
    }
}
