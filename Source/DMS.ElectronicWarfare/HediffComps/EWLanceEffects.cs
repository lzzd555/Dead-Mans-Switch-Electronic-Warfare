using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.HediffComps;

/// <summary>一次性电子战配件效果的公共基类：由释放动词在施加时写入目标与时长。</summary>
public abstract class HediffComp_EWLanceEffect : HediffComp
{
    public abstract void Configure(Pawn target, int durationTicks);
}

/// <summary>渐进瘫痪（伺服降频病毒）：severity 随 tick 线性增长，配合 XML 阶梯阶段把 Moving 逐步压至 10%。</summary>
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
        if (durationTicks > 0)
        {
            this.durationTicks = durationTicks;
        }
    }

    public override void CompExposeData()
    {
        base.CompExposeData();
        Scribe_Values.Look(ref durationTicks, "durationTicks", 3600);
    }

    public override void CompPostTick(ref float severityAdjustmentPerDay)
    {
        base.CompPostTick(ref severityAdjustmentPerDay);
        parent.Severity += 1f / durationTicks;
        if (parent.Severity > 1f)
        {
            parent.Severity = 1f;
        }
    }
}

/// <summary>
/// 协议覆写（阵营剥离 + 无差别狂暴）：目标 Faction 置空并强制 Berserk；
/// durationTicks &gt; 0（超重型）到期后恢复原阵营、解除狂暴并移除本 Hediff；== 0 为永久。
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
    private Faction originalFaction;
    private int remainingTicks;
    private bool expired;

    public override void Configure(Pawn target, int durationTicks)
    {
        remainingTicks = durationTicks;
        originalFaction = target.Faction;
        TakeOver(target);
    }

    public override void CompExposeData()
    {
        base.CompExposeData();
        Scribe_References.Look(ref originalFaction, "originalFaction");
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

        // 狂暴状态可能自然恢复，周期性强制维持。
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
        if (pawn.Faction != null)
        {
            pawn.SetFaction(null);
        }
        pawn.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk, forced: true);
    }

    private void Recover(Pawn pawn)
    {
        pawn.mindState?.mentalStateHandler?.Reset();
        if (originalFaction != null && !pawn.Dead)
        {
            pawn.SetFaction(originalFaction);
        }
        pawn.health?.RemoveHediff(parent);
    }
}
