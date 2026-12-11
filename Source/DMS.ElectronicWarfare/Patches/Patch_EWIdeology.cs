using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI.Group;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 文化（Ideology）兼容：仪式角色（RitualRoleColonist 是绝大多数仪式的普通参与者/新人角色类）、
/// 仪式观众（RitualRoleAssignments.PawnNotAssignableReason 的 role==null 分支）、
/// 婚礼宾客（LordJob_Joinable_MarriageCeremony.IsGuest）、传教互动（ConvertIdeoAttempt）的种族门放行。
/// 婚礼仪式本身（Tick_CheckDevelopBondRelation → TryStartMarriageCeremony → WeddingSucceeded/Married）
/// 经 1.7 反编译确认无种族门且 mood 全判空，无需补丁。
/// </summary>
public static class Patch_EWIdeology
{
    /// <summary>
    /// 仪式普通参与者角色：RitualRoleColonist.AppliesToPawn 的种族门放行。
    /// 复核该门之后的其余条件（工作类型/技能/派系/囚犯），保持"能参加仪式"与"能干活"同一口径。
    /// </summary>
    [HarmonyPatch(typeof(RitualRoleColonist), "AppliesToPawn")]
    public static class Patch_RitualRoleColonist_AppliesToPawn
    {
        public static void Postfix(RitualRoleColonist __instance, Pawn p, ref bool __result)
        {
            if (__result || !GameComponent_EWColonistParity.IsParityPawn(p))
            {
                return;
            }
            // 复刻原方法 Humanlike 门之后的检查（1.7）。
            if (__instance.requiredWorkType != null && p.WorkTypeIsDisabled(__instance.requiredWorkType))
            {
                return;
            }
            if (__instance.usedSkill != null && p.skills != null && p.skills.GetSkill(__instance.usedSkill).TotallyDisabled)
            {
                return;
            }
            if (!p.Faction.IsPlayerSafe() || p.GuestStatus == GuestStatus.Prisoner)
            {
                return;
            }
            __result = true;
        }
    }

    /// <summary>
    /// 仪式观众资格：PawnNotAssignableReason 里 role==null（观众）分支要求 Humanlike。
    /// 目标必须是含该门的 public static 六参数重载——同名实例重载 (Pawn, RitualRole, out bool) 只是转发壳，
    /// 体内没有这道门。2026-12-01 实机教训：首版把补丁标到了不存在的签名上，Harmony 抛
    /// 「Undefined target method」并中断了整个 PatchAll，本模组全部补丁一个都没打上。
    /// 现以 TargetMethod() 做签名漂移保险，Transpiler 把该处 RaceProps.Humanlike 换成 HasOpinionData（全方法恰 1 处，不符放弃）。
    /// </summary>
    [HarmonyPatch]
    public static class Patch_PawnNotAssignableReason_Spectator
    {
        private static MethodBase TargetMethod()
        {
            // 显式解析而不是只靠特性：解析失败返回 null 时 Harmony 只跳过本类。
            // 不用 AccessTools.Method(类型, 名字, 参数类型数组)：out 参数的 ParameterType 是 Boolean&（ByRef），
            // 传 typeof(bool) 匹配不上（2026-12-01 验证工具实测返回 null）；按 名字 + static + 参数个数 定位更稳。
            return AccessTools.GetDeclaredMethods(typeof(RitualRoleAssignments))
                .FirstOrDefault(m => m.Name == "PawnNotAssignableReason" && m.IsStatic && m.GetParameters().Length == 6);
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            return RacePropertyGateTranspiler.Replace(instructions, __originalMethod,
                Patch_EWOpinionOf.HumanlikeGetter, Patch_EWOpinionOf.HasOpinionData,
                expected: 1, what: "仪式观众 PawnNotAssignableReason", errorKey: 87910040);
        }
    }

    /// <summary>
    /// 仪式观众资格第二道门：RitualRoleAssignments.CanEverSpectate 末尾对非 Humanlike 直接 return false
    /// （2026-12-11 实机：举办文化活动时幽灵进不了观众名单，PawnNotAssignableReason 补丁只开了指派门、
    /// 没开这道终审门）。候选池无碍——Dialog_BeginRitual 用 FreeColonistsAndPrisonersSpawned，
    /// 其内部基于已注入幽灵的 FreeColonistsSpawned。Transpiler 把该处 RaceProps.Humanlike 换成
    /// HasOpinionData（全方法恰 1 处，不符放弃），放行后自然落入 ShouldPawnKeepAttendingRitual
    /// 的倒地/流血检查（该链无种族门）。
    /// </summary>
    [HarmonyPatch]
    public static class Patch_CanEverSpectate_Parity
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(RitualRoleAssignments), "CanEverSpectate");
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            return RacePropertyGateTranspiler.Replace(instructions, __originalMethod,
                Patch_EWOpinionOf.HumanlikeGetter, Patch_EWOpinionOf.HasOpinionData,
                expected: 1, what: "仪式观众 CanEverSpectate", errorKey: 87910041);
        }
    }

    /// <summary>
    /// 婚礼宾客：LordJob_Joinable_MarriageCeremony.IsGuest（私有方法）的种族门。
    /// 放行后幽灵可观礼；WeddingSucceeded 的 AttendedWedding 心情有判空，无 mood 的幽灵自动跳过。
    /// </summary>
    [HarmonyPatch(typeof(LordJob_Joinable_MarriageCeremony), "IsGuest")]
    public static class Patch_MarriageCeremony_IsGuest
    {
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (!__result && GameComponent_EWColonistParity.IsParityPawn(p))
            {
                __result = true;
            }
        }
    }

    /// <summary>
    /// 传教互动：ConvertIdeoAttempt.RandomSelectionWeight 的 recipient.Humanlike 门——
    /// 幽灵可被传教（分配信仰后 ideo 非空、非婴儿、发起方有信仰等其余条件复核）；幽灵作为发起方天然通过。
    /// 原方法在种族门处提前返回 0，无法复用后续系数，给保守基础权重（原版基础 0.04 的一半）。
    /// </summary>
    [HarmonyPatch(typeof(InteractionWorker_ConvertIdeoAttempt), "RandomSelectionWeight")]
    public static class Patch_ConvertIdeoAttempt_RandomSelectionWeight
    {
        public static void Postfix(Pawn initiator, Pawn recipient, ref float __result)
        {
            if (__result > 0f || !GameComponent_EWColonistParity.IsParityPawn(recipient))
            {
                return;
            }
            if (initiator.Ideo == null || initiator.Ideo == recipient.Ideo || recipient.Downed || recipient.ideo == null)
            {
                return;
            }
            if (initiator.skills != null && initiator.skills.GetSkill(SkillDefOf.Social).TotallyDisabled)
            {
                return;
            }
            __result = 0.02f;
        }
    }
}
