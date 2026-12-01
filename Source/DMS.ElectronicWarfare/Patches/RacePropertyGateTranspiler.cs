using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// "RaceProps.X" 两连调用（get_RaceProps 紧跟 get_Humanlike / get_IsMechanoid）的 Transpiler 公共逻辑。
/// 用法：数出目标方法里该模式的出现次数，恰为 expected 处时把第二条调用替换成 replacement(Pawn)，首条置 Nop。
///
/// 与其它模组共存（2026-12-01 实机）：Harmony Transpiler 按 Mod 加载顺序串联，后打的看到的是前一个已改写的 IL。
/// 若 [MAP]机械族机械师 先打了同一个方法，这里的原版锚点就一处不剩；反之亦然（本次实机即 MAP 后加载而报锚点 0 处）。
/// 所以锚点为 0 时不能直接判定失败——方法体里若已存在「吃 Pawn 出 bool」的第三方替换调用
/// （MAP 的 HasOpinionData / IsDisallowedMechanoid / CountsAsColonistForCaravanBar，或本模组自己的），说明这道门
/// 已被同语义地改过，视为已生效并静默返回；只有既无锚点又无替换痕迹时才报错。
/// </summary>
internal static class RacePropertyGateTranspiler
{
    /// <summary>其它模组（按类型全名前缀）对同类门做过的替换——出现即视为该门已改。</summary>
    private static readonly string[] KnownThirdPartyReplacers =
    {
        "MAP_MechanoidMechanitor.",
    };

    public static IEnumerable<CodeInstruction> Replace(
        IEnumerable<CodeInstruction> instructions,
        MethodBase original,
        MethodInfo secondGetter,
        MethodInfo replacement,
        int expected,
        string what,
        int errorKey)
    {
        List<CodeInstruction> codes = new(instructions);
        MethodInfo racePropsGetter = AccessTools.PropertyGetter(typeof(Pawn), "RaceProps");
        if (racePropsGetter == null || secondGetter == null || replacement == null)
        {
            Log.ErrorOnce($"[DMS-EW] {what} 补丁无法解析目标方法，补丁未应用。", errorKey);
            return codes;
        }

        var matches = new List<int>();
        for (int i = 0; i < codes.Count - 1; i++)
        {
            if (codes[i].Calls(racePropsGetter) && codes[i + 1].Calls(secondGetter))
            {
                matches.Add(i);
            }
        }

        if (matches.Count == 0)
        {
            // 锚点已不剩：看是否已被别的模组（或本模组上一轮）同语义改写过。
            if (AlreadyReplaced(codes, replacement))
            {
                Log.Message($"[DMS-EW] {what}: 目标方法已被其它模组改写同类判定，本补丁按已生效处理（无需重复替换）。");
                return codes;
            }
            Log.ErrorOnce($"[DMS-EW] {what}: 原版 Humanlike/IsMechanoid 判定锚点 0 处且无其它模组替换痕迹，补丁未应用。", errorKey + 1);
            return codes;
        }
        if (matches.Count != expected)
        {
            Log.ErrorOnce($"[DMS-EW] {what}: 判定锚点预期 {expected} 处，实际 {matches.Count} 处，补丁未应用。", errorKey + 2);
            return codes;
        }

        foreach (int index in matches)
        {
            // Pawn 已在栈上（前一条加载）：首条置 Nop，第二条整跳换成 replacement(Pawn)，栈形不变。
            codes[index].opcode = OpCodes.Nop;
            codes[index].operand = null;
            codes[index + 1].opcode = OpCodes.Call;
            codes[index + 1].operand = replacement;
        }
        return codes;
    }

    private static bool AlreadyReplaced(List<CodeInstruction> codes, MethodInfo ownReplacement)
    {
        foreach (var code in codes)
        {
            if (code.operand is MethodInfo mi && mi.ReturnType == typeof(bool))
            {
                ParameterInfo[] ps = mi.GetParameters();
                bool takesPawn = ps.Length == 1 && ps[0].ParameterType == typeof(Pawn);
                if (!takesPawn)
                {
                    continue;
                }
                if (mi == ownReplacement)
                {
                    return true;
                }
                string decl = mi.DeclaringType?.FullName;
                if (decl != null && KnownThirdPartyReplacers.Any(p => decl.StartsWith(p, System.StringComparison.Ordinal)))
                {
                    return true;
                }
            }
        }
        return false;
    }
}
