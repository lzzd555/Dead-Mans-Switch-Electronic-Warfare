using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Verbs;

/// <summary>
/// 战术无人机发射腰带的释放动词：在选定位置部署一枚悬浮无人机信标，消耗 1 次充能。
/// 腰带本体只需原版 CompApparelReloadable + 本动词；Verb 通过 direct owner 找到穿戴物。
/// </summary>
public class Verb_LaunchEWBeacon : Verb
{
    private CompEWDroneBelt BeltComp =>
        ReloadableCompSource?.parent.GetComp<CompEWDroneBelt>();

    public override bool Available()
    {
        var comp = BeltComp;
        if (comp == null || comp.BeaconDef == null)
        {
            return false;
        }
        return base.Available();
    }

    public override void OrderForceTarget(LocalTargetInfo target)
    {
        var pawn = CasterPawn;
        if (pawn == null)
        {
            return;
        }

        var job = JobMaker.MakeJob(
            DefDatabase<JobDef>.GetNamed("DMS_EW_DeployDrone"),
            pawn
        );
        job.targetB = target.Cell;
        job.verbToUse = this;
        job.playerForced = true;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    public override float HighlightFieldRadiusAroundTarget(out bool needLOSToCenter)
    {
        needLOSToCenter = false;
        return BeltComp?.BeaconDef?.GetCompProperties<CompProperties_EWDroneBeacon>()?.radius ?? 0f;
    }

    protected override bool TryCastShot()
    {
        var comp = BeltComp;
        if (comp == null || comp.BeaconDef == null)
        {
            return false;
        }

        var reloadable = ReloadableCompSource;
        if (reloadable == null || !reloadable.CanBeUsed(out _))
        {
            return false;
        }

        var map = caster.Map;
        var cell = CurrentDestination.Cell;
        if (map == null || !cell.IsValid || !cell.InBounds(map))
        {
            return false;
        }

        var beacon = ThingMaker.MakeThing(comp.BeaconDef) as ThingWithComps;
        if (beacon == null)
        {
            return false;
        }

        // 信标记住投放者的阵营，供 IFF 敌我识别使用（Thing.Faction 在 1.7 为只读，存于 comp）。
        var beaconComp = beacon.GetComp<CompEWDroneBeacon>();
        beaconComp?.SetCasterFaction(CasterPawn?.Faction);
        GenSpawn.Spawn(beacon, cell, map);

        reloadable.UsedOnce();
        ElectronicWarfareMod.Log($"deployed {comp.BeaconDef.defName} at {cell}");
        return true;
    }
}
