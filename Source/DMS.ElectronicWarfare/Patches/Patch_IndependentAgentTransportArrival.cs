using System.Collections.Generic;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 独立作战单元乘穿梭机 / 运输舱前往据点、进攻定居点、前往轨道（设计文档 §3.3）。
/// 原版这三类到达选项（TransportersArrivalAction_VisitSite / _AttackSettlement / _VisitSpace）都先过
/// TransportersArrivalActionUtility.AnyNonDownedColonist，它只认机上的 IsColonist（人类殖民者）；
/// 机上只有机械体时选项全部消失，CompLaunchable.ChoseWorldTarget 便不带到达动作直接起飞，到了只能退化成就地组队。
/// 这里补认配置了开关、未倒地的单位；其余选项（定居点访问、贸易、落地已有地图）沿用原版各自的判定。
/// </summary>
[HarmonyPatch(typeof(TransportersArrivalActionUtility), nameof(TransportersArrivalActionUtility.AnyNonDownedColonist))]
public static class Patch_IndependentAgentTransportArrival
{
    // 参数按位置注入（__0 = pods），不依赖原版形参名；类型与原版形参一致。
    public static void Postfix(IEnumerable<IThingHolder> __0, ref bool __result)
    {
        if (__result || __0 == null)
        {
            return;
        }

        foreach (IThingHolder pod in __0)
        {
            ThingOwner directlyHeldThings = pod.GetDirectlyHeldThings();
            for (int i = 0; i < directlyHeldThings.Count; i++)
            {
                if (directlyHeldThings[i] is Pawn pawn && CanAssault(pawn))
                {
                    __result = true;
                    return;
                }
            }
        }
    }

    private static bool CanAssault(Pawn pawn)
    {
        return !pawn.Downed && pawn.GetComp<CompEWIndependentAgent>()?.Props.canAssaultByTransporter == true;
    }
}
