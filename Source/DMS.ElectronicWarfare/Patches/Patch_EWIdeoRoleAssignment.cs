using RimWorld;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵任职文化职位（2026-12-03 用户实测「大多数都可以做到，但幽灵仍然无法任职」）。
/// 复盘结论：职位链路上的三处 `IsFreeNonSlaveColonist` 硬闸（社交卡「选择职位」按钮
/// `SocialCardUtility.DrawPawnRoleSelection`、职位变更仪式就任者 `RitualRoleIdeoRoleChanger.AppliesToPawn`、
/// 持有者后台校验 `Precept_Role.ValidatePawn`）**已由 2026-12-01 的调用上下文放行覆盖**
/// （Patch_EWColonistContext 把这三个方法标为入口、上下文内翻 IsColonist），不需要再补。
/// 真正的堵点在别处：读档后游戏暂停时 GameComponentTick 冻结，基建队列（timetable / 信仰）迟迟不执行——
/// 这段死窗里社交卡整个职位区块因 `pawn.Ideo == null` 不画（用户看到的「无法任职」），警报系统还每帧
/// 读空 timetable 报 NRE（Alert_NeedMeditationSpot，日志实证 ×3）。修法是队列改在每帧的
/// GameComponentUpdate 里排空（暂停也跑），见 GameComponent_EWColonistParity。
/// 本文件只留链路末端唯一真正的缺口：`Precept_RoleSingle.Assign` 在「换下旧持有者」时无条件解引用
/// `ChosenPawnValue.needs.mood.thoughts.memories`——旧持有者是机械体（没有心情）时直接 NRE
/// （幽灵任职后被换下 / 撤职 / 改革重算都走这里）。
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
