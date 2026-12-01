using System.Collections.Generic;
using HarmonyLib;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 殖民者名单注入：MapPawns.FreeColonists / FreeColonistsSpawned 只收 RaceProps.Humanlike，
/// 幽灵（机械体）天然不在列——殖民者栏、工作/日程/指派页、游戏结束判定、警报等以这两个口子为数据源，
/// 这里追加后全部自动级联，无需逐个补丁（避免碰 Pawn.IsColonist 本体，那会波及数百个系统）。
/// 原版 getter 返回内部复用缓冲（每次调用 Clear+重填），故这里必须返回新 List，绝不改写原列表。
/// </summary>
[HarmonyPatch(typeof(MapPawns), "FreeColonists", MethodType.Getter)]
public static class Patch_EWFreeColonists
{
    private static bool loggedFirstInjection;

    public static void Postfix(MapPawns __instance, ref List<Pawn> __result)
    {
        if (__result == null)
        {
            return;
        }
        List<Pawn> extra = ColonistParityUtility.CollectPawnsForMap(mapPawns: __instance, requireSpawned: false, alreadyPresent: __result);
        if (extra == null)
        {
            return;
        }
        // 一次性诊断：首次成功把幽灵并入名单时记一条，实机排查"栏为什么空"时可直接判定补丁是否产出。
        if (!loggedFirstInjection)
        {
            loggedFirstInjection = true;
            ElectronicWarfareMod.Log($"colonist parity: FreeColonists now yields {extra.Count} parity pawn(s) (first injection).");
        }
        var merged = new List<Pawn>(__result.Count + extra.Count);
        merged.AddRange(__result);
        merged.AddRange(extra);
        __result = merged;
    }
}

[HarmonyPatch(typeof(MapPawns), "FreeColonistsSpawned", MethodType.Getter)]
public static class Patch_EWFreeColonistsSpawned
{
    public static void Postfix(MapPawns __instance, ref List<Pawn> __result)
    {
        if (__result == null)
        {
            return;
        }
        List<Pawn> extra = ColonistParityUtility.CollectPawnsForMap(mapPawns: __instance, requireSpawned: true, alreadyPresent: __result);
        if (extra == null)
        {
            return;
        }
        var merged = new List<Pawn>(__result.Count + extra.Count);
        merged.AddRange(__result);
        merged.AddRange(extra);
        __result = merged;
    }
}
