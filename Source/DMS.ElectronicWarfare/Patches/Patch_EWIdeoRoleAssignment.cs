using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DMS.ElectronicWarfare.Colonist;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵任职文化职位。完整故事（2026-12-03 用户报告「无法任职」→ 12-04 复现「专家职位读档丢失」）：
/// 职位链路上的三处 `IsFreeNonSlaveColonist` 硬闸——
///   ① 社交卡「选择职位」按钮（`SocialCardUtility.DrawPawnRoleSelection`）；
///   ② 任命仪式就任者（`RitualRoleIdeoRoleChanger.AppliesToPawn`）；
///   ③ 持有者校验（`Precept_Role.ValidatePawn`，读档 PostLoadInit 与活动重算都会跑）。
/// ①②在 UI 时机执行，彼时注册表已就绪，由 12-01 的调用上下文放行（`Patch_EWColonistContext`）覆盖。
/// ③**在读档期间执行**：世界段（含职位校验）先于地图段（幽灵的殖民者化注册在 PostSpawnSetup /
/// Tick 里）完成初始化——2026-12-04 诊断日志实证「校验瞬间 parityActive=False、派系/信仰/需求全过，
/// 唯独 freeNonSlave=False → 无声撤职」。故 ③ 不能走注册表，改为**无状态**替换：comp 在手 +
/// 玩家阵营 + 非囚犯（囚犯有宿主阵营）+ 非奴隶即放行（其余 RequirementsMet 照常判定）。
/// 配套：读档后暂停期基建队列冻结（信仰迟迟不建、职位区块不画 + 警报 NRE）已由
/// `GameComponent_EWColonistParity` 的 Update 双入口排空修复。
/// 另有链路末端一处真 NRE：`Precept_RoleSingle.Assign` 换下旧持有者时无条件解引用
/// `ChosenPawnValue.needs.mood.thoughts.memories`——机械体没有心情，见文件末尾的前缀守卫。
/// </summary>
internal static class EWIdeoRoleGate
{
    /// <summary>
    /// 签名与 IsFreeNonSlaveColonist getter 一致：吃 Pawn 出 bool。
    /// 刻意**不查** GameComponent_EWColonistParity 注册表——读档时校验先于注册（见类注释）。
    /// </summary>
    public static bool CanHoldIdeoRole(Pawn pawn)
    {
        if (pawn.IsFreeNonSlaveColonist)
        {
            return true;
        }

        return pawn.Faction != null && pawn.Faction.IsPlayer
            && pawn.HostFaction == null && !pawn.IsSlave
            && pawn.GetComp<CompEWColonistParity>() != null;
    }

    /// <summary>
    /// 单调用闸门替换（RacePropertyGateTranspiler 认的是 `RaceProps.X` 两连调用，这里只有裸的属性调用，
    /// 故单独实现）：把对 getter 的调用整条换成 replacement(Pawn)，接收者已在栈上、栈形不变。
    /// 共存语义与 RacePropertyGateTranspiler 相同——锚点为 0 且方法体里已有本替换（Harmony 重放 / 同语义
    /// 的第三方改写）时按已生效静默返回；锚点数不符才报错（ErrorOnce）。
    /// </summary>
    public static IEnumerable<CodeInstruction> Replace(
        IEnumerable<CodeInstruction> instructions,
        MethodInfo getter,
        MethodInfo replacement,
        int expected,
        string what,
        int errorKey)
    {
        var codes = new List<CodeInstruction>(instructions);
        var matches = new List<int>();
        for (var i = 0; i < codes.Count; i++)
        {
            if (codes[i].Calls(getter))
            {
                matches.Add(i);
            }
        }

        if (matches.Count == 0)
        {
            foreach (var code in codes)
            {
                if (code.Calls(replacement))
                {
                    Log.Message($"[DMS-EW] {what}: 目标方法已含同类替换，本补丁按已生效处理（无需重复替换）。");
                    return codes;
                }
            }
            Verse.Log.ErrorOnce($"[DMS-EW] {what}: IsFreeNonSlaveColonist 判定锚点 0 处且无替换痕迹，补丁未应用。", errorKey);
            return codes;
        }
        if (matches.Count != expected)
        {
            Verse.Log.ErrorOnce($"[DMS-EW] {what}: 判定锚点预期 {expected} 处，实际 {matches.Count} 处，补丁未应用。", errorKey + 1);
            return codes;
        }

        foreach (var index in matches)
        {
            codes[index].opcode = OpCodes.Call;
            codes[index].operand = replacement;
        }
        return codes;
    }
}

/// <summary>③ 持有者校验：读档 PostLoadInit 与 RecacheActivity 的撤职判定（protected 方法，用字符串名）。</summary>
[HarmonyPatch(typeof(Precept_Role), "ValidatePawn")]
public static class Patch_EWRoleValidatePawn
{
    private static readonly MethodInfo GateGetter = AccessTools.PropertyGetter(typeof(Pawn), "IsFreeNonSlaveColonist");

    private static readonly MethodInfo Replacement = AccessTools.Method(typeof(EWIdeoRoleGate), "CanHoldIdeoRole");

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return EWIdeoRoleGate.Replace(instructions, GateGetter, Replacement,
            expected: 1, what: "职位持有者校验", errorKey: 87910080);
    }
}

/// <summary>
/// 无心情持有者的空引用防护：`Precept_RoleSingle.Assign` 在换人时无条件执行
/// `ChosenPawnValue.needs.mood.thoughts.memories.TryGainMemory(IdeoRoleLost)`——旧持有者是机械体
/// （没有心情）时直接 NRE（幽灵当领袖后被换下 / 改革撤职都走这里）。前缀里把这种情况的 addThoughts
/// 压回 false：唯一被跳过的是旧持有者的「失去职位」思想记忆（它没有心情，本就无处安放）；
/// 职位失去信件（p 非空时）照原版文案补发，UX 不变。
/// </summary>
[HarmonyPatch(typeof(Precept_RoleSingle), nameof(Precept_RoleSingle.Assign))]
public static class Patch_EWRoleAssignMoodlessHolder
{
    [HarmonyPrefix]
    public static void Prefix(Precept_RoleSingle __instance, Pawn p, ref bool addThoughts)
    {
        var old = __instance.ChosenPawnValue;
        if (!addThoughts || old == null || old == p || old.needs?.mood != null)
        {
            return;
        }

        if (p != null)
        {
            Find.LetterStack.ReceiveLetter(
                "LetterLabelRoleLost".Translate(old.Named("PAWN"), __instance.Named("ROLE")),
                "LetterRoleLostDesc".Translate(old.Named("PAWN"), __instance.Named("ROLE")) + " "
                + "LetterRoleLostReasonUnassignedDesc".Translate(old.Named("PAWN")).CapitalizeFirst(),
                LetterDefOf.NeutralEvent, old);
        }
        addThoughts = false;
    }
}
