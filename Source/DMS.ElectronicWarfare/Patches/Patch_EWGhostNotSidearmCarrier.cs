using System.Reflection;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵不是 SimpleSidearms 的副武器携带者（2026-12-13 四起 StackOverflow 闪退的根治点，
/// 20:31 minidump 栈序取证：循环体 ×1078 完全不经过 StartJob，爆栈叶正是本判定的
/// RaceProps.Humanlike）。SimpleSidearms 给全游戏每个 Toil 的构造器与 ToilMaker.MakeToil
/// 挂 CheckForTools 钩子——pre-init 的「按工作速度换最优工具」（换装机械）与 finish 的
/// 记忆簿记都以 IsValidSidearmsCarrier 放行，而它对「Humanlike」一律放行。幽灵的
/// Humanlike 只是殖民者平权（Patch_EWFreeColonists）所需：机械体的武器是内置的，
/// 副武器自动切换对它没有意义，只会把换装/再入作业收尾的同步递归引进来。
/// 前缀短路（return false + __result=false）：判定当场为否，原方法不执行，
/// SimpleSidearms 在幽灵身上的整套钩子（含爆栈处的 Humanlike 读取）全部静默。
/// 软依赖：SimpleSidearms 未加载时 TargetMethod 解析为 null，本补丁自动不生效。
/// </summary>
[HarmonyPatch]
public static class Patch_EWGhostNotSidearmCarrier
{
    private static bool Prepare()
    {
        return TargetMethod() != null;
    }

    private static MethodBase TargetMethod()
    {
        var extensions = AccessTools.TypeByName("PeteTimesSix.SimpleSidearms.Extensions");
        return extensions?.GetMethod("IsValidSidearmsCarrier", new[] { typeof(Pawn) });
    }

    public static bool Prefix(Pawn pawn, ref bool __result)
    {
        if (pawn == null || pawn.def.defName != CompEWStealthCloak.GhostDefName)
        {
            return true;
        }
        // 幽灵（DMS_Mech_Ghost）不参与副武器系统：IsValidSidearmsCarrierRightNow 等
        // 上游判定随之短路为否，toil 钩子对幽灵即刻退出，不再深入任何换装逻辑。
        __result = false;
        return false;
    }
}
