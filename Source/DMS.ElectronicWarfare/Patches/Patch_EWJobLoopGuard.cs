using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 作业「收尾-再入」同步循环断路器（2026-12-13 四起 StackOverflow 闪退 + 21:48 错误风暴的对症防护）。
/// 机理（21:48 会话 Player.log 托管栈完整取证，最终定稿）：**原版** JobDriver_RepairMech 的 toil
/// finish action（反编译中的 MakeNewToils 闭包）会在维修结束时「打断被维修机兵的作业」——
/// `if (Mech.jobs?.curJob != null) Mech.jobs.EndCurrentJob(InterruptForced)`。御械师修**别的**
/// 机兵时这是正常唤醒逻辑；但幽灵自修时 Mech == pawn：finish action 在 EndCurrentJob 的清理链
/// **内部**对同一 tracker 再次 EndCurrentJob → 再清理 → 再触发 finish action……同步自递归
/// （21:48 日志：`b__10_3() → EndCurrentJob → CleanupCurrentJob → JobDriver.Cleanup → Toil.Cleanup
/// → b__10_3() → …`，深处 job 已被置 null 导致 finish action NRE ×~200）。
/// 修复分两层：
/// ① **再入闩锁（根治）**——同一 tracker 已在一次 EndCurrentJob 内部时，任何再入调用
///    （无论来自原版 finish action 还是任何模组）都是对「本就在结束中」的作业的重复结束指令，
///    直接跳过。正常游玩不存在同 tracker 的同步嵌套 EndCurrentJob（换作业全部走 StartJob），
///    零误伤；Finalizer 保证闩锁在原方法返回或抛异常后必定释放（__state 区分「本次是登记方
///    还是被拦方」，被拦的嵌套调用不触碰闩锁）。
/// ② 计数断路（兜底）——CleanupCurrentJob 计数 + StartJob 阈值短路仍保留，覆盖不经再入、
///    经 StartJob 的「派发-瞬败」循环形态。
/// 另见 Patch_EWGhostNotSidearmCarrier（幽灵不是副武器携带者，SimpleSidearms 侧的静默层）。
/// </summary>
[HarmonyPatch(typeof(Pawn_JobTracker), "EndCurrentJob")]
[HarmonyPatchCategory("DMS.EW.JobLoopGuard")]
public static class Patch_EWJobLoopGuard_End
{
    [ThreadStatic]
    private static Dictionary<Pawn_JobTracker, byte> endingTrackers;

    /// <summary>每个 tracker 只记一次「拦下再入结束」的日志（诊断用，不刷屏）。</summary>
    [ThreadStatic]
    private static HashSet<Pawn_JobTracker> loggedOnce;

    /// <summary>
    /// 再入闩锁：tracker 已在 EndCurrentJob 内部（字典有标记）→ 返回 false 跳过本次调用；
    /// 否则登记标记、放行。__state 记录本次调用是否为登记方（只有登记方的 Finalizer 负责释放）。
    /// </summary>
    public static bool Prefix(Pawn_JobTracker __instance, ref bool __state)
    {
        var ending = endingTrackers ??= new Dictionary<Pawn_JobTracker, byte>();
        if (ending.ContainsKey(__instance))
        {
            __state = false;
            var logged = loggedOnce ??= new HashSet<Pawn_JobTracker>();
            if (logged.Add(__instance))
            {
                var pawn = EWJobLoopGuardUtility.PawnOf(__instance);
                ElectronicWarfareMod.Log(
                    $"job loop guard: blocked a re-entrant EndCurrentJob on {pawn?.LabelShort ?? __instance.ToString()} "
                    + "(its current job was already ending - vanilla RepairMech self-repair finish action shape)");
            }
            return false;
        }
        ending[__instance] = 1;
        __state = true;
        return true;
    }

    /// <summary>原方法返回或抛异常后释放闩锁（Harmony finalizer 即 finally 语义）。</summary>
    public static void Finalizer(Pawn_JobTracker __instance, bool __state)
    {
        if (__state)
        {
            endingTrackers?.Remove(__instance);
        }
    }
}

[HarmonyPatch(typeof(Pawn_JobTracker), "CleanupCurrentJob")]
[HarmonyPatchCategory("DMS.EW.JobLoopGuard")]
public static class Patch_EWJobLoopGuard_Cleanup
{
    public static void Prefix(Pawn_JobTracker __instance)
    {
        var pawn = EWJobLoopGuardUtility.PawnOf(__instance);
        if (pawn == null)
        {
            return;
        }
        var state = EWJobLoopGuardUtility.StateOf(pawn);
        int tick = Find.TickManager.TicksGame;
        if (state.tick != tick)
        {
            state.tick = tick;
            state.count = 0;
        }
        // 循环里反复清理的基本是同一个作业；第 CaptureAt 次时抓个名字。
        if (++state.count == EWJobLoopGuardUtility.CaptureAt)
        {
            state.culpritDef = __instance.curJob?.def?.defName;
            state.culpritDriver = __instance.curDriver?.GetType().Name;
        }
    }
}

[HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
[HarmonyPatchCategory("DMS.EW.JobLoopGuard")]
public static class Patch_EWJobLoopGuard_Start
{
    /// <summary>返回 false 跳过本次作业启动（Harmony 前缀短路），打断同步递归。</summary>
    public static bool Prefix(Pawn_JobTracker __instance, Job newJob)
    {
        var pawn = EWJobLoopGuardUtility.PawnOf(__instance);
        if (pawn == null)
        {
            return true;
        }
        var state = EWJobLoopGuardUtility.StateOf(pawn);
        if (state.tick != Find.TickManager.TicksGame || state.count < EWJobLoopGuardUtility.Threshold)
        {
            return true;
        }
        EWJobLoopGuardUtility.LogBreak(pawn, state,
            $"blocked start={newJob?.def?.defName ?? "<null>"}");
        return false;
    }
}

internal static class EWJobLoopGuardUtility
{
    /// <summary>同一 pawn 同一 tick 内作业清理次数的告警阈值（正常 ≤2~3，留足余量）。</summary>
    public const int Threshold = 40;

    /// <summary>第几次清理时捕获作业名（早于 Threshold，确保日志拿得到肇事者）。</summary>
    public const int CaptureAt = 30;

    private static readonly Dictionary<Pawn, GuardState> States = new Dictionary<Pawn, GuardState>();

    private static readonly AccessTools.FieldRef<Pawn_JobTracker, Pawn> PawnRef =
        AccessTools.FieldRefAccess<Pawn_JobTracker, Pawn>("pawn");

    public static Pawn PawnOf(Pawn_JobTracker tracker)
    {
        try
        {
            return PawnRef(tracker);
        }
        catch
        {
            return null;
        }
    }

    public static GuardState StateOf(Pawn pawn)
    {
        if (!States.TryGetValue(pawn, out var state))
        {
            state = new GuardState();
            States[pawn] = state;
            if (States.Count > 500)
            {
                // 粗粒度防泄漏：超量时清掉非本 tick 的陈旧条目（pawns 会被 GC/销毁）。
                int tick = Find.TickManager.TicksGame;
                List<Pawn> stale = null;
                foreach (var kv in States)
                {
                    if (kv.Value.tick != tick)
                    {
                        (stale ??= new List<Pawn>()).Add(kv.Key);
                    }
                }
                if (stale != null)
                {
                    foreach (var key in stale)
                    {
                        States.Remove(key);
                    }
                }
            }
        }
        return state;
    }

    internal sealed class GuardState
    {
        public int tick = -1;
        public int count;
        public string culpritDef;
        public string culpritDriver;
        public int lastLogTick = -999999;
    }

    /// <summary>节流（250 tick 一条）的断路日志，两个断点共用，点名计数与肇事作业。</summary>
    public static void LogBreak(Pawn pawn, GuardState state, string what)
    {
        if (Find.TickManager.TicksGame - state.lastLogTick < 250)
        {
            return;
        }
        state.lastLogTick = Find.TickManager.TicksGame;
        ElectronicWarfareMod.Log(
            $"job loop guard: {pawn.LabelShort} broke a job cycle this tick "
            + $"(cleanups={state.count}, last job={state.culpritDef ?? "<null>"} via {state.culpritDriver ?? "<null>"}, {what})");
    }
}
