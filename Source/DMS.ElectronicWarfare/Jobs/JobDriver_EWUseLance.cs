using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Jobs;

/// <summary>
/// 一次性电子战配件的释放作业：走到目标身旁（射程 1.49），以 job.verbToUse
/// （Verb_UseEWLance）施放——不经过 JobDriver_AttackStatic 的自动选词逻辑。
/// </summary>
public class JobDriver_EWUseLance : JobDriver_CastVerbOnce
{
    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA.Thing, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOn(() => TargetThingA is not Pawn victim || victim.Dead || victim.Destroyed || victim.IsPsychologicallyInvisible());
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        yield return Toils_Combat.CastVerb(TargetIndex.A, TargetIndex.A);
    }
}
