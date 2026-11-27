using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 独立作战单元可作为穿梭机驾驶员（设计文档 §3.3）。原版 CompShuttle.HasPilot 只认「自由殖民者」
/// （人类），这里补认配置了开关的单位；其余条件（驾驶能力未禁用且不低于 10%）与原版一致。
/// 登机本身不受限：玩家的穿梭机对任何东西开放（CompShuttle.IsAllowed 对 playerShuttle 直接放行）。
/// </summary>
[HarmonyPatch(typeof(CompShuttle), nameof(CompShuttle.HasPilot), MethodType.Getter)]
public static class Patch_IndependentAgentShuttlePilot
{
    private const float MinPilotingAbility = 0.1f; // 与原版 CompShuttle.HasPilot 一致

    public static void Postfix(CompShuttle __instance, ref bool __result)
    {
        if (__result || !ModsConfig.OdysseyActive)
        {
            return;
        }

        ThingOwner innerContainer = __instance.Transporter.innerContainer;
        for (int i = 0; i < innerContainer.Count; i++)
        {
            if (innerContainer[i] is Pawn pawn && CanPilot(pawn))
            {
                __result = true;
                return;
            }
        }
    }

    private static bool CanPilot(Pawn pawn)
    {
        var agent = pawn.GetComp<CompEWIndependentAgent>();
        // StatWorker.IsDisabledFor 会读 story 与 skills，机械体未必齐全，先挡掉。
        if (agent == null || !agent.Props.canPilotShuttle || pawn.skills == null)
        {
            return false;
        }

        return !StatDefOf.PilotingAbility.Worker.IsDisabledFor(pawn)
               && pawn.GetStatValue(StatDefOf.PilotingAbility) > MinPilotingAbility;
    }
}
