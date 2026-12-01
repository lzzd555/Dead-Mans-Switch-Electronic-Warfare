using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 看法数据门：Pawn_RelationsTracker.OpinionOf / OpinionExplanation 两处硬编码 RaceProps.Humanlike——
/// 目标侧（!other.Humanlike → 一律 0 看法/空解释）挡住了"殖民者对幽灵的看法"，恋爱（双向看法≥5）也被它拦死；
/// 自身侧（pawn.Humanlike → 汇总社交心情）对无 mood 的机械体无意义、恒 false，一并换成统一谓词保持语义一致。
/// 替换为 HasOpinionData（Humanlike 或殖民者化单位）。1.7 反编译确认两方法各恰 2 处相邻
/// get_RaceProps+get_Humanlike 调用。与其它模组抢同一方法时的共存规则见 RacePropertyGateTranspiler。
/// 恋爱/求婚/婚礼链路（RomanceEligiblePair、RomanceAttempt、MarriageProposal、MarriageCeremonyUtility）
/// 在 1.7 均无种族门，本补丁 + 性别设定 + story.traits 基建即可全线打通，无需逐个放行。
/// </summary>
[HarmonyPatch(typeof(Pawn_RelationsTracker), "OpinionOf")]
public static class Patch_EWOpinionOf
{
    internal static readonly MethodInfo HumanlikeGetter = AccessTools.PropertyGetter(typeof(RaceProperties), "Humanlike");

    internal static readonly MethodInfo HasOpinionData = AccessTools.Method(typeof(ColonistParityUtility), "HasOpinionData");

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        return RacePropertyGateTranspiler.Replace(instructions, __originalMethod, HumanlikeGetter, HasOpinionData,
            expected: 2, what: "看法 OpinionOf", errorKey: 87910030);
    }
}

[HarmonyPatch(typeof(Pawn_RelationsTracker), "OpinionExplanation")]
public static class Patch_EWOpinionExplanation
{
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        return RacePropertyGateTranspiler.Replace(instructions, __originalMethod, Patch_EWOpinionOf.HumanlikeGetter, Patch_EWOpinionOf.HasOpinionData,
            expected: 2, what: "看法 OpinionExplanation", errorKey: 87910031);
    }
}
