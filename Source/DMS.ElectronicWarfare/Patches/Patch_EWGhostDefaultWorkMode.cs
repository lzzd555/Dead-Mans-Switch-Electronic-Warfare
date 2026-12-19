using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 独立幽灵的默认工作模式（2026-12-13：用户疑问「为什么幽灵不会自动修理机械体」的排障结论；
/// 同日 23:25 会话补强：用户「控制幽灵」后原版裸解引用 NRE）。
/// 自动修机械体 = 原版 WorkGiver_RepairMech（workType=Smithing；ShouldSkip 只放行御械师——
/// 幽灵经 Patch_EWMechanitorGate 是御械师 ✓，Smithing 也已在种族 def 的 mechEnabledWorkTypes 表内 ✓）。
/// 但它由 JobGiver_Work 派发，而幽灵思维树 DMS_HumanlikeMech（DMS 核心）里 JobGiver_Work 位于
/// ThinkNode_ConditionalWorkMode(Work) 之下，其 Satisfied 第三关是 **GetOverseer() != null**——
/// 幽灵按设计是无监管独立单元，该关恒 false，整支 Work 子树被跳过：未征召的幽灵任何自动工作
/// 都不做（mechEnabledWorkTypes「工作全能」表形同虚设），只走兜底的 WanderColony 闲逛。
/// 本补丁对幽灵完全接管该节点的判定（永不放行原方法）：
///   无监管（独立单元）→ 默认 Work 模式（其它模式 false，与原版语义一致）；
///   有监管 → 按御械师控制组的显式工作模式判定（Recharge/Escort 等仍被尊重）；
///   有监管但不在任何控制组（关系/控制组失同步——原版 overseer.mechanitor.GetControlGroup(pawn)
///   返回 null 后直接 .WorkMode 解引用，23:25 会话解除征召瞬间 NRE ×30 即此）→ 按 Work 兜底，
///   绝不让原版的裸解引用执行。
/// 放行后同一子树内的 JobGiver_GetEnergy_Charger 也恢复正常（独立幽灵从此会自己找充电桩）。
/// 只圈 DMS_Mech_Ghost（CompEWStealthCloak.GhostDefName），不波及 DMS/Fortified 其它机兵。
/// </summary>
[HarmonyPatch(typeof(ThinkNode_ConditionalWorkMode), "Satisfied")]
[HarmonyPatchCategory("DMS.EW.GhostDefaultWorkMode")]
public static class Patch_EWGhostDefaultWorkMode
{
    public static bool Prefix(Pawn pawn, MechWorkModeDef ___workMode, ref bool __result)
    {
        if (pawn?.def?.defName != CompEWStealthCloak.GhostDefName)
        {
            return true;
        }
        var overseer = pawn.GetOverseer();
        var group = overseer?.mechanitor?.GetControlGroup(pawn);
        if (group != null)
        {
            // 正常被监管：按控制组显式工作模式判定。
            __result = group.WorkMode == ___workMode;
        }
        else
        {
            // 无监管的独立幽灵，或关系/控制组失同步：读取独立单元自身工作模式（默认 Work）。
            var selfMode = pawn.GetComp<CompEWIndependentAgent>()?.SelfWorkMode ?? MechWorkModeDefOf.Work;
            __result = ___workMode == selfMode;
        }
        return false;
    }
}
