using System.Collections.Generic;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 运输舱「还有人能装货吗」的补判（2026-12-02，「弃子」开局实机前发现的误报）。
/// 原版 CompTransporter.AnyPawnCanLoadAnythingNow 只对 IsColonist 的单位检查「能不能接装运输舱作业」；
/// 幽灵不是殖民者，于是当佣兵已经进了穿梭机、只剩未征召的幽灵在两趟搬运之间时，原版判定为
/// 「没人能再装货」，弹出一次「无法继续把 X 装进运输舱」的提示——而幽灵的下一趟马上就会开始。
/// 本后置补丁在原版返回 false 时，对带独立作战组件的单位补做同一判定
/// （LoadTransportersJobUtility.HasJobOnTransporter，装运输舱作业本身没有单位种类门槛）。
/// </summary>
[HarmonyPatch(typeof(CompTransporter), nameof(CompTransporter.AnyPawnCanLoadAnythingNow), MethodType.Getter)]
public static class Patch_TransporterGhostLoader
{
    public static void Postfix(CompTransporter __instance, ref bool __result)
    {
        // 原版已为真、或原版因「没有待装货 / 不在场上」提前返回 false 的情况都不用补判。
        if (__result || !__instance.parent.Spawned || !__instance.AnythingLeftToLoad)
        {
            return;
        }

        var map = __instance.parent.Map;
        foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (pawn.GetComp<CompEWIndependentAgent>() == null || pawn.Dead || pawn.Downed)
            {
                continue;
            }

            List<CompTransporter> group = __instance.TransportersInGroup(map);
            if (group == null)
            {
                continue;
            }

            foreach (CompTransporter transporter in group)
            {
                if (transporter != null && LoadTransportersJobUtility.HasJobOnTransporter(pawn, transporter))
                {
                    __result = true;
                    return;
                }
            }
        }
    }
}
