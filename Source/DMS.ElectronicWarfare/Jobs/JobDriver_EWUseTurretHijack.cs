using System.Collections.Generic;
using DMS.ElectronicWarfare.Verbs;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Jobs;

/// <summary>
/// 炮塔接管发射器的远程施放作业：移动至 45 格射程且有视线的位置后以 job.verbToUse 施放。
/// </summary>
public class JobDriver_EWUseTurretHijack : JobDriver_CastVerbOnce
{
    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return true;
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOn(() => !Verb_UseEWTurretHijack.IsValidTurretTarget(TargetThingA, pawn.Faction, out _));
        yield return Toils_Combat.GotoCastPosition(TargetIndex.A, TargetIndex.None, closeIfDowned: false, maxRangeFactor: 0.95f);
        yield return Toils_Combat.CastVerb(TargetIndex.A, canHitNonTargetPawns: false);
    }
}
