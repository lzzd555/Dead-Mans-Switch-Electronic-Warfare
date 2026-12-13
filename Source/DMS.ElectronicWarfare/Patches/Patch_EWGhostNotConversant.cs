using System.Reflection;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵不参与「亲密/攀谈」社交系统（2026-12-13：用户报告「交谈的时候报错」）。
/// 取证（22:14 会话 Player.log）：RecreationalSexWithEuterpe（3630896210）的
/// SocialUtilities.FindConversationPartner 扫描 mapPawns.FreeColonistsSpawned——幽灵经我们的
/// 殖民者平权在列——人类殖民者（御械师欧米伽）把幽灵选为谈话对象，其 JobDriver_StartConversation
/// 第二个 toil 的 pawn.interactions.TryInteractWith(幽灵, SEX_StartConversation) 在机械体身上
/// NRE，驱动推进到 curToilIndex=2（只有 2 个 toil）逐帧刷错，JobGiver_GetIntimacy 再三重派。
/// 修复：CanConverseWith 后缀——任一方是幽灵即 false。选人（FindConversationPartner）、
/// 资格门（IntimacyGiver.CanBeGivenTo）与作业的 FailOn 守卫都读它，一处拦截全覆盖；
/// 幽灵自身没有 Need_Intimacy（存档实证），永远不会发起侧，无需另拦。
/// 软依赖：RecreationalSexWithEuterpe 未加载时 TargetMethod 解析为 null，本补丁自动不生效。
/// </summary>
[HarmonyPatch]
public static class Patch_EWGhostNotConversant
{
    private static bool Prepare()
    {
        return TargetMethod() != null;
    }

    private static MethodBase TargetMethod()
    {
        var utilities = AccessTools.TypeByName("RecreationalSexWithEuterpe.SocialUtilities");
        return utilities?.GetMethod("CanConverseWith", new[] { typeof(Pawn), typeof(Pawn) });
    }

    public static void Postfix(Pawn initiator, Pawn recipient, ref bool __result)
    {
        if (!__result)
        {
            return;
        }
        if (IsGhost(initiator) || IsGhost(recipient))
        {
            // 机械体不参与该模组的攀谈/亲密互动：既不是谈话对象（人类发起者会因此 NRE 刷错），
            // 也不作发起者（双保险，虽然幽灵没有 Need_Intimacy 本就不会发起）。
            __result = false;
        }
    }

    private static bool IsGhost(Pawn pawn)
    {
        return pawn?.def?.defName == CompEWStealthCloak.GhostDefName;
    }
}
