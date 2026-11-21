using System.Collections.Generic;
using Verse.AI;

namespace DMS.ElectronicWarfare.Jobs;

public class JobDriver_EWDeployDrone : JobDriver_CastVerbOnce
{
    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        yield return Toils_General.StopDead();
        // The native warmup faces the cast target, not the separate destination.
        yield return Toils_Combat.CastVerb(TargetIndex.B, TargetIndex.B);
    }
}
