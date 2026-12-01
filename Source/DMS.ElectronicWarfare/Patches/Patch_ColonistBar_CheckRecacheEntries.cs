using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 殖民者栏远行队条目：ColonistBar.CheckRecacheEntries 的远行队循环用 pawn.IsColonist 过滤成员，
/// 机械体幽灵恒为 false。这里用 Transpiler 把该调用替换为 CountsAsColonistForBar（IsColonist 或殖民者化单位）。
/// 锚点双特征：get_IsColonist 调用后 8 条指令内出现 get_IsColonySubhumanPlayerControlled（该循环独有），
/// 且全方法恰好 1 处——数量不符说明原版结构变化，放弃补丁并报错，绝不盲改。
/// </summary>
[HarmonyPatch(typeof(ColonistBar), "CheckRecacheEntries")]
public static class Patch_ColonistBar_CheckRecacheEntries
{
    private const string LogPrefix = "[DMS-EW]";

    private const int MaxInstructionsAfterIsColonist = 8;

    private const int ErrorKeyResolveFailed = 87910001;

    private const int ErrorKeyMatchCount = 87910002;

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> codes = new(instructions);
        MethodInfo isColonistGetter = AccessTools.PropertyGetter(typeof(Pawn), "IsColonist");
        MethodInfo subhumanGetter = AccessTools.PropertyGetter(typeof(Pawn), "IsColonySubhumanPlayerControlled");
        MethodInfo replacement = AccessTools.Method(typeof(ColonistParityUtility), "CountsAsColonistForBar");
        if (isColonistGetter == null || subhumanGetter == null || replacement == null)
        {
            Log.ErrorOnce($"{LogPrefix} ColonistBar 远行队补丁无法解析目标方法，补丁未应用。", ErrorKeyResolveFailed);
            return codes;
        }

        List<int> matches = new();
        for (int i = 0; i < codes.Count; i++)
        {
            if (codes[i].Calls(isColonistGetter) && HasSubhumanCheckWithin(codes, i, subhumanGetter))
            {
                matches.Add(i);
            }
        }
        if (matches.Count != 1)
        {
            // 与 [MAP]机械族机械师 抢同一方法：谁后加载谁看到的是已改写的 IL（它的替换函数同为 吃 Pawn 出 bool，
            // 紧跟 IsColonySubhumanPlayerControlled）。锚点落空但已有这类调用，说明这道门已改，按已生效处理。
            if (matches.Count == 0 && AlreadyReplacedByOtherMod(codes, subhumanGetter, replacement))
            {
                Log.Message($"{LogPrefix} ColonistBar 远行队判定已被其它模组改写，本补丁按已生效处理（无需重复替换）。");
                return codes;
            }
            Log.ErrorOnce($"{LogPrefix} ColonistBar 远行队 IsColonist 检查预期 1 处，实际 {matches.Count} 处，补丁未应用。", ErrorKeyMatchCount);
            return codes;
        }

        // ldloc + call get_IsColonist → call CountsAsColonistForBar（签名一致，栈形不变）。
        codes[matches[0]].opcode = OpCodes.Call;
        codes[matches[0]].operand = replacement;
        return codes;
    }

    /// <summary>方法体里是否已存在「吃 Pawn 出 bool、且其后 8 条指令内仍跟着 Subhuman 检查」的替换调用。</summary>
    private static bool AlreadyReplacedByOtherMod(List<CodeInstruction> codes, MethodInfo subhumanGetter, MethodInfo ownReplacement)
    {
        for (int i = 0; i < codes.Count; i++)
        {
            if (codes[i].operand is MethodInfo mi && mi.ReturnType == typeof(bool)
                && mi.GetParameters().Length == 1 && mi.GetParameters()[0].ParameterType == typeof(Pawn)
                && mi.DeclaringType != typeof(ColonistParityUtility)
                && HasSubhumanCheckWithin(codes, i, subhumanGetter))
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasSubhumanCheckWithin(List<CodeInstruction> codes, int isColonistIndex, MethodInfo subhumanGetter)
    {
        int end = isColonistIndex + 1 + MaxInstructionsAfterIsColonist;
        if (end > codes.Count)
        {
            end = codes.Count;
        }
        for (int i = isColonistIndex + 1; i < end; i++)
        {
            if (codes[i].Calls(subhumanGetter))
            {
                return true;
            }
        }
        return false;
    }
}
