using System;
using System.Collections.Generic;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>
/// MG-KM "Ghost" 的「骇入/开锁」（设计文档 §3.3）：对无法骇入的门——密封门与敌方阵营的门——
/// 绕过门禁直接开锁并保持敞开。判定与开锁集中在这里，供技能效果组件、斗篷豁免与右键骇入共用。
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

        // 敌方阵营的门。
        if (door.Faction == null || !door.Faction.HostileTo(Faction.OfPlayer))
        {
            reason = "DMS.EW.LockpickImmune".Translate(door.LabelCap);
            return false;
        }
        return true;
    }

    /// <summary>
    /// 开锁：密封门复刻 Fortified.Notify_AccessKeyUsed 的放行路径（激活 → 归属 → 开门），
    /// AlwaysOpen 自此为真，永不自动关闭；敌方门归我方所有并打开「保持敞开」。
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
            link.SetFaction(picker.Faction);
            link.StartManualOpenBy(picker);
            ElectronicWarfareMod.Log($"lockpick: sealed door {link.LabelCap} activated by {picker.LabelShort}");
            return true;
        }

        if (target is Building_Door door)
        {
            var was = door.Faction;
            door.SetFaction(picker.Faction);
            HoldOpen(door);
            door.StartManualOpenBy(picker);
            ElectronicWarfareMod.Log($"lockpick: door {door.LabelCap} (faction {was?.ToStringSafe() ?? "none"} → {door.Faction?.ToStringSafe() ?? "none"}) opened and held by {picker.LabelShort}");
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
