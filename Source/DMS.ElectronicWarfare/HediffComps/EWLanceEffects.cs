using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.HediffComps;

/// <summary>一次性电子战配件效果的公共基类：由释放动词在施加时写入目标与时长。</summary>
public abstract class HediffComp_EWLanceEffect : HediffComp
{
    /// <summary>注入瞬间的电机锁死时长（60 ticks = 1 秒）：强制打断当前作业并清空队列。</summary>
    public const int InitialHaltTicks = 60;

    public abstract void Configure(Pawn target, int durationTicks);

    /// <summary>
    /// 协议注入瞬间强制目标停机：眩晕打断当前动作，清空排队的作业
    /// （眩晕姿态会令进行中的 JobDriver 以中断收尾）。
    /// </summary>
    protected static void Halt(Pawn target)
    {
        target.stances?.stunner?.StunFor(InitialHaltTicks, null, addBattleLog: false);
        target.jobs?.jobQueue.Clear(target, canReturnToPool: true);
    }
}

/// <summary>
/// 渐进瘫痪（伺服降频病毒）：单一累积型 Hediff——severity 以 (1 − 初始严重度)/时长 的速率线性增长
/// （initialSeverity=0.3 注入瞬间即生效：移动与视觉立刻压至 73%），
/// 常规 3600 / 超重型 10800 ticks 恰好压满时长到顶（10%）；到顶时意识同被压至 10%，
/// 低于原版 30% 清醒阈值即强制倒地；重复注入会继续叠加严重度。
/// </summary>
public class HediffCompProperties_EWServoFuse : HediffCompProperties
{
    public HediffCompProperties_EWServoFuse()
    {
        compClass = typeof(HediffComp_EWServoFuse);
    }
}

public class HediffComp_EWServoFuse : HediffComp_EWLanceEffect
{
    private int durationTicks = 3600;

    public override void Configure(Pawn target, int durationTicks)
    {
        Halt(target);
        if (durationTicks > 0)
        {
            this.durationTicks = durationTicks;
        }
        ElectronicWarfareMod.Log(
            $"servo fuse on {target.LabelShort}: severity {parent.Severity:F2}, ramp {durationTicks} ticks");
    }

    public override void CompExposeData()
    {
        base.CompExposeData();
        Scribe_Values.Look(ref durationTicks, "durationTicks", 3600);
    }

    public override void CompPostTick(ref float severityAdjustmentPerDay)
    {
        base.CompPostTick(ref severityAdjustmentPerDay);
        // 增速按 (1 − 初始严重度)/时长 折算：注入瞬间生效的 initialSeverity 已占掉前置进度，
        // 剩余 0.7 恰好压满整个时长（常规 60s / 超重型 180s 到顶），与描述的「1 分钟 / 3 分钟」一致。
        parent.Severity += (1f - parent.def.initialSeverity) / durationTicks;
        if (parent.Severity > 1f)
        {
            parent.Severity = 1f;
        }
    }
}

/// <summary>
/// 协议覆写（仅狂暴，不剥离阵营）：目标保留原阵营，被强制进入无差别 Berserk；
/// durationTicks &gt; 0（超重型）到期后解除狂暴并移除本 Hediff；== 0 为永久维持。
/// </summary>
public class HediffCompProperties_EWProtocolOverride : HediffCompProperties
{
    public HediffCompProperties_EWProtocolOverride()
    {
        compClass = typeof(HediffComp_EWProtocolOverride);
    }
}

public class HediffComp_EWProtocolOverride : HediffComp_EWLanceEffect
{
    private int remainingTicks;
    private bool expired;

    public override void Configure(Pawn target, int durationTicks)
    {
        Halt(target);
        remainingTicks = durationTicks;
        TakeOver(target);
    }

    public override void CompExposeData()
    {
        base.CompExposeData();
        Scribe_Values.Look(ref remainingTicks, "remainingTicks");
        Scribe_Values.Look(ref expired, "expired", false);
    }

    public override void CompPostTick(ref float severityAdjustmentPerDay)
    {
        base.CompPostTick(ref severityAdjustmentPerDay);
        var pawn = parent.pawn;
        if (pawn == null || pawn.Dead || expired)
        {
            return;
        }

        // 狂暴状态可能自然恢复（目标丢失等），周期性强制维持；阵营保持不变。
        if (pawn.IsHashIntervalTick(120) && pawn.MentalStateDef != MentalStateDefOf.Berserk)
        {
            TakeOver(pawn);
        }

        if (remainingTicks <= 0)
        {
            return; // 常规机械体：永久生效
        }

        remainingTicks--;
        if (remainingTicks <= 0)
        {
            expired = true;
            Recover(pawn);
        }
    }

    private void TakeOver(Pawn pawn)
    {
        pawn.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk, forced: true);
    }

    private void Recover(Pawn pawn)
    {
        pawn.mindState?.mentalStateHandler?.Reset();
        pawn.health?.RemoveHediff(parent);
    }
}
