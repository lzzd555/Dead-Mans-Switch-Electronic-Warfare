using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 社交互动门控放行：原版随机社交（闲聊/深谈/辱骂/搭讪）的两道种族门都在 SocialInteractionUtility——
/// CanInitiateRandomInteraction（发起方）与 CanReceiveRandomInteraction（接收方）硬编码 RaceProps.Humanlike，
/// 幽灵两侧都进不去。放行后互动由 Pawn.InteractionsTracker 的常规 tick 驱动（说话容量/距离/敌对等条件原样生效），
/// 各 InteractionWorker（闲聊/深谈/恋爱/求婚）本身在 1.7 无种族门，无需逐个补丁。
/// </summary>
public static class Patch_EWSocialGates
{
    /// <summary>
    /// 发起资格：结果为 false 且仅因种族门被拦时放行（其余条件——倒地/激怒/互动冷却/派系/生命阶段——逐一复核）。
    /// </summary>
    [HarmonyPatch(typeof(SocialInteractionUtility), "CanInitiateRandomInteraction")]
    public static class Patch_CanInitiateRandomInteraction
    {
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (!__result
                && GameComponent_EWColonistParity.IsParityPawn(p)
                && SocialInteractionUtility.CanInitiateInteraction(p)
                && ColonistParityUtility.PassesRandomInteractionConditions(p))
            {
                __result = true;
            }
        }
    }

    /// <summary>接收资格：殖民者挑互动对象时幽灵可被选中。</summary>
    [HarmonyPatch(typeof(SocialInteractionUtility), "CanReceiveRandomInteraction")]
    public static class Patch_CanReceiveRandomInteraction
    {
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (!__result
                && GameComponent_EWColonistParity.IsParityPawn(p)
                && SocialInteractionUtility.CanReceiveInteraction(p)
                && !p.Downed
                && !p.InAggroMentalState)
            {
                __result = true;
            }
        }
    }

    /// <summary>
    /// 社交卡"关系人"名单：PawnsForSocialInfo 只列 Humanlike 单位，殖民者的社交卡看不到幽灵。
    /// Postfix 把满足显示条件的幽灵补进结果。
    /// </summary>
    [HarmonyPatch(typeof(SocialCardUtility), "PawnsForSocialInfo")]
    public static class Patch_PawnsForSocialInfo
    {
        public static void Postfix(Pawn pawn, ref List<Pawn> __result)
        {
            if (__result == null)
            {
                return;
            }
            Map mapHeld = pawn.MapHeld;
            if (mapHeld == null)
            {
                return;
            }
            IReadOnlyList<Pawn> parityPawns = GameComponent_EWColonistParity.ParityPawns;
            for (int i = 0; i < parityPawns.Count; i++)
            {
                Pawn other = parityPawns[i];
                if (other == pawn || other.Dead || other.MapHeld != mapHeld || __result.Contains(other))
                {
                    continue;
                }
                // 原版行门槛里与看法相关的部分：双方看法非零才显示（OpinionOf 补丁后幽灵看法可非零）。
                if (other.relations.OpinionOf(pawn) != 0 || pawn.relations.OpinionOf(other) != 0)
                {
                    __result.Add(other);
                }
            }
        }
    }

    /// <summary>
    /// 社交卡看法数字列：DrawMyOpinion/DrawHisOpinion 内部双重 Humanlike 检查，任一方是幽灵就不画数字。
    /// Transpiler 把相邻的 get_RaceProps+get_Humanlike 序列替换为 HasOpinionData（期望各方法恰 1 处）。
    /// </summary>
    [HarmonyPatch(typeof(SocialCardUtility), "DrawMyOpinion")]
    public static class Patch_DrawMyOpinion
    {
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            return OpinionDrawTranspiler.Apply(instructions, __originalMethod, "DrawMyOpinion");
        }
    }

    [HarmonyPatch(typeof(SocialCardUtility), "DrawHisOpinion")]
    public static class Patch_DrawHisOpinion
    {
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            return OpinionDrawTranspiler.Apply(instructions, __originalMethod, "DrawHisOpinion");
        }
    }

    internal static class OpinionDrawTranspiler
    {
        internal static IEnumerable<CodeInstruction> Apply(IEnumerable<CodeInstruction> instructions, MethodBase original, string methodName)
        {
            int errorKey = methodName == "DrawMyOpinion" ? 87910010 : 87910011;
            return RacePropertyGateTranspiler.Replace(instructions, original,
                Patch_EWOpinionOf.HumanlikeGetter, Patch_EWOpinionOf.HasOpinionData,
                expected: 2, what: $"社交卡 {methodName}", errorKey: errorKey);
        }
    }
}
