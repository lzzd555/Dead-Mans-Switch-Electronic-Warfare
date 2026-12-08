using System;
using System.Collections.Generic;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>
/// MG-KM "Ghost" 的「骇入/开锁」（设计文档 §3.3）：对密封门与非己方阵营的门（敌对、中立、友方）
/// 绕过门禁直接开锁——敌对与中立门接管归属并保持敞开，友方门只开门不接管归属。
/// 判定与开锁集中在这里，供技能效果组件、斗篷豁免与右键骇入共用。
/// </summary>
public static class EWHackUtility
{
    /// <summary>
    /// 原版「保持敞开」开关是 Building_Door 的 protected 字段 holdOpenInt，没有公开写入口
    /// （原版 gizmo 直接改字段）。按名取引用；取不到时只开门不保持，不抛异常。
    /// </summary>
    private static AccessTools.FieldRef<Building_Door, bool> holdOpenRef;

    /// <summary>能否对 target 开锁；reason 为不可开锁时的提示（可开锁或目标不是门时为空）。</summary>
    public static bool CanPick(Thing target, out TaggedString reason)
    {
        reason = TaggedString.Empty;
        if (target is not Building_Door door || !door.Spawned)
        {
            return false;
        }

        // 密封门（Fortified.Building_RollingDoor_AccessLink）：激活即永久敞开，不看阵营。
        if (door is Building_RollingDoor_AccessLink link)
        {
            if (link.activated)
            {
                reason = "DMS.EW.LockpickUnlocked".Translate(door.LabelCap);
                return false;
            }
            return true;
        }

        // 卡死门撬不开；带骇入组件的门（古代防爆门等）走原版骇入——都不是本技能的对象。
        if (door is Building_JammedDoor || door.TryGetComp<CompHackable>() != null)
        {
            reason = "DMS.EW.LockpickImmune".Translate(door.LabelCap);
            return false;
        }

        // 2026-12-03 用户要求：中立、友方的门也可以开（无派系门同样），只有自己家的门没有开的必要。
        // 开了以后对非友方门会顺手接管归属（见 Unlock）。
        if (door.Faction == Faction.OfPlayer)
        {
            reason = "DMS.EW.LockpickUnlocked".Translate(door.LabelCap);
            return false;
        }
        return true;
    }

    /// <summary>
    /// 开锁：密封门复刻 Fortified.Notify_AccessKeyUsed 的放行路径（激活 → 归属 → 开门），
    /// AlwaysOpen 自此为真，永不自动关闭。归属处理（2026-12-03 用户要求放开阵营限制后细分）：
    /// 敌对与无派系（中立）的门接管为我方并「保持敞开」——中立门本来就是可认领的；**友方的门只
    /// 帮忙打开，不窃取归属**。
    /// </summary>
    public static bool Unlock(Thing target, Pawn picker)
    {
        if (picker?.Faction == null)
        {
            return false;
        }

        if (target is Building_RollingDoor_AccessLink link)
        {
            link.activated = true;
            if (link.Faction == null || link.Faction.HostileTo(picker.Faction))
            {
                link.SetFaction(picker.Faction);
            }

            link.StartManualOpenBy(picker);
            ElectronicWarfareMod.Log($"lockpick: sealed door {link.LabelCap} activated by {picker.LabelShort}");
            return true;
        }

        if (target is Building_Door door)
        {
            var was = door.Faction;
            var claimed = false;
            if (door.Faction == null || door.Faction.HostileTo(picker.Faction))
            {
                door.SetFaction(picker.Faction);
                HoldOpen(door);
                claimed = true;
            }

            door.StartManualOpenBy(picker);
            ElectronicWarfareMod.Log(
                $"lockpick: door {door.LabelCap} (faction {was?.ToStringSafe() ?? "none"}{(claimed ? $" → {door.Faction?.ToStringSafe() ?? "none"}" : ", kept")} ) opened by {picker.LabelShort}");
            return true;
        }

        return false;
    }

    private static void HoldOpen(Building_Door door)
    {
        if (holdOpenRef == null)
        {
            try
            {
                holdOpenRef = AccessTools.FieldRefAccess<Building_Door, bool>("holdOpenInt");
            }
            catch (Exception ex)
            {
                Log.Error($"[DMS-EW] cannot reach Building_Door.holdOpenInt; {door.LabelCap} opens but will not be held open: {ex.Message}");
                return;
            }
        }
        holdOpenRef(door) = true;
    }

    /// <summary>本技能（骇入/开锁）的作业。</summary>
    public static bool IsLockpickJob(Job job)
    {
        return job?.ability?.CompOfType<CompAbilityEffect_EWLockpick>() != null;
    }

    /// <summary>
    /// 静默骇入作业——斗篷穿戴者做这些作业时全程不破隐：原版骇入作业（JobDriver_Hack 及其子类，
    /// 所有 CompHackable 目标都走它）、本技能的作业，以及 extraQuietJobs 里的作业
    /// （Fortified 自带的机械舱 / 停机机械体骇入与封锁覆盖）。
    /// </summary>
    public static bool IsQuietHackJob(Job job, ICollection<JobDef> extraQuietJobs)
    {
        if (job?.def == null)
        {
            return false;
        }
        if (typeof(JobDriver_Hack).IsAssignableFrom(job.def.driverClass) || IsLockpickJob(job))
        {
            return true;
        }
        return extraQuietJobs != null && extraQuietJobs.Contains(job.def);
    }
}
