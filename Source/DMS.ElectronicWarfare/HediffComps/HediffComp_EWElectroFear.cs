using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.HediffComps;

/// <summary>
/// 电子惊惧脉冲效果：在 Hediff 存续期间（默认 10 秒 / 600 ticks）强制目标进入
/// DMS_EW_ElectroFear（虚空之拥同款恐惧逃散）精神状态，到期移除时立即解除。
/// </summary>
public class HediffCompProperties_EWElectroFear : HediffCompProperties
{
    public MentalStateDef mentalStateDef;

    public HediffCompProperties_EWElectroFear()
    {
        compClass = typeof(HediffComp_EWElectroFear);
    }
}

public class HediffComp_EWElectroFear : HediffComp
{
    public HediffCompProperties_EWElectroFear Props => (HediffCompProperties_EWElectroFear)props;

    private MentalStateDef FearStateDef =>
        Props.mentalStateDef ?? DefDatabase<MentalStateDef>.GetNamedSilentFail("DMS_EW_ElectroFear");

    public override void CompPostPostAdd(DamageInfo? dinfo)
    {
        base.CompPostPostAdd(dinfo);
        TriggerFear(Pawn);
    }

    public void TriggerFear(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned)
        {
            return;
        }
        var stateDef = FearStateDef;
        if (stateDef == null)
        {
            return;
        }

        if (pawn.MentalStateDef != stateDef)
        {
            pawn.jobs?.StopAll(ifLayingKeepLaying: false, canReturnToPool: true);
            pawn.mindState?.mentalStateHandler?.TryStartMentalState(
                stateDef,
                reason: null,
                forced: true,
                forceWake: true,
                causedByMood: false,
                otherPawn: null,
                transitionSilently: true,
                causedByDamage: false,
                causedByPsycast: false);
        }
    }

    public override void CompPostTick(ref float severityAdjustment)
    {
        base.CompPostTick(ref severityAdjustment);
        var pawn = Pawn;
        if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned)
        {
            return;
        }

        if (pawn.IsHashIntervalTick(30))
        {
            var stateDef = FearStateDef;
            if (stateDef != null && pawn.MentalStateDef != stateDef)
            {
                TriggerFear(pawn);
            }
        }
    }

    public override void CompPostPostRemoved()
    {
        base.CompPostPostRemoved();
        var pawn = Pawn;
        var stateDef = FearStateDef;
        if (pawn != null && !pawn.Dead && stateDef != null && pawn.MentalStateDef == stateDef)
        {
            pawn.mindState?.mentalStateHandler?.Reset();
        }
    }
}
