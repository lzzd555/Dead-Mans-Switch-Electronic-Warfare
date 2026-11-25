using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Jobs;

/// <summary>
/// 光学弱点标记枪的远程施放作业：移动至有效射程（50 格）且有视线的位置后以 job.verbToUse 施放。
/// </summary>
public class JobDriver_EWUseOpticMarker : JobDriver_CastVerbOnce
{
    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return true;
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOn(() => TargetThingA is not Pawn victim || victim.Dead || victim.Destroyed || victim.IsPsychologicallyInvisible());
        yield return Toils_Combat.GotoCastPosition(TargetIndex.A, TargetIndex.None, closeIfDowned: false, maxRangeFactor: 0.95f);
        yield return Toils_Combat.CastVerb(TargetIndex.A, canHitNonTargetPawns: false);
    }
}
