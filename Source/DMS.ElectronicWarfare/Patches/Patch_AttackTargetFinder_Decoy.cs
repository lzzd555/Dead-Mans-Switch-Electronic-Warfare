using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 诱饵无人机嘲讽补丁（参考 VPE Decoy 机制）：
/// 当有存活的 EWDecoyBeacon 位于搜索者所在诱饵光环内、且通过资格判定
/// （2026-12-08 起出厂即只认敌方，有机敌军仍需脑机科技）时，
/// 强制将其作为最优先攻击目标，并阻止 JobGiver_AIFightEnemy 因阵营为 null 而丢失目标。
/// </summary>
[HarmonyPatch]
public static class Patch_AttackTargetFinder_Decoy
{
    private static EWDecoyBeacon FindPriorityDecoy(IAttackTargetSearcher searcher, bool shootFromCurrentPosOnly)
    {
        if (CompEWDroneBeacon.ActiveDecoys.Count == 0)
        {
            return null;
        }
        if (searcher?.Thing is not Pawn pawn || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.Map == null)
        {
            return null;
        }
        if (pawn.Drafted)
        {
            return null;
        }

        var map = pawn.Map;
        EWDecoyBeacon best = null;
        float bestDistSq = float.MaxValue;

        var decoys = CompEWDroneBeacon.ActiveDecoys;
        for (int i = 0; i < decoys.Count; i++)
        {
            var decoy = decoys[i];
            if (decoy == null || !decoy.Spawned || decoy.Destroyed || decoy.Map != map)
            {
                continue;
            }
            var beacon = decoy.BeaconComp;
            if (beacon == null || !beacon.Props.isDecoy)
            {
                continue;
            }
            if (!decoy.Position.InHorDistOf(pawn.Position, beacon.Props.radius))
            {
                continue;
            }
            if (!beacon.IsEligible(pawn))
            {
                continue;
            }

            var verb = searcher.CurrentEffectiveVerb;
            bool canShoot = verb != null && !verb.IsMeleeAttack && verb.CanHitTarget(decoy);
            bool valid = shootFromCurrentPosOnly
                ? canShoot
                : (canShoot || pawn.CanReach(decoy, PathEndMode.Touch, Danger.Deadly));
            if (!valid)
            {
                continue;
            }

            float distSq = decoy.Position.DistanceToSquared(pawn.Position);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = decoy;
            }
        }

        return best;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AttackTargetFinder), nameof(AttackTargetFinder.BestAttackTarget))]
    public static void BestAttackTarget_Postfix(IAttackTargetSearcher searcher, ref IAttackTarget __result)
    {
        var decoy = FindPriorityDecoy(searcher, shootFromCurrentPosOnly: false);
        if (decoy != null)
        {
            __result = decoy;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AttackTargetFinder), nameof(AttackTargetFinder.BestShootTargetFromCurrentPosition))]
    public static void BestShootTarget_Postfix(IAttackTargetSearcher searcher, ref IAttackTarget __result)
    {
        var decoy = FindPriorityDecoy(searcher, shootFromCurrentPosOnly: true);
        if (decoy != null)
        {
            __result = decoy;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "ShouldLoseTarget")]
    public static void ShouldLoseTarget_Postfix(Pawn pawn, ref bool __result)
    {
        if (!__result || pawn?.mindState?.enemyTarget is not EWDecoyBeacon decoy)
        {
            return;
        }
        if (!decoy.Spawned || decoy.Destroyed || decoy.Map != pawn.Map)
        {
            return;
        }
        var beacon = decoy.BeaconComp;
        if (beacon != null
            && decoy.Position.InHorDistOf(pawn.Position, beacon.Props.radius)
            && beacon.IsEligible(pawn))
        {
            __result = false;
        }
    }
}
