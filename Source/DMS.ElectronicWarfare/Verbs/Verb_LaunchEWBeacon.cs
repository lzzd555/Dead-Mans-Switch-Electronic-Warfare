using DMS.ElectronicWarfare.Comps;
using DMS.ElectronicWarfare.Flight;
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

    public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
    {
        return base.CanHitTargetFrom(root, targ)
            && CompEWDroneBeacon.IsValidTargetingCell(caster?.Map, targ.Cell);
    }

    public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
    {
        if (!base.ValidateTarget(target, showMessages))
        {
            return false;
        }

        var map = caster?.Map;
        if (map == null || !target.IsValid)
        {
            return false;
        }

        if (!CompEWDroneBeacon.IsValidTargetingCell(map, target.Cell))
        {
            if (showMessages && target.Cell.InBounds(map))
            {
                Messages.Message(
                    "DMS.EW.DroneCellImpassable".Translate(),
                    new TargetInfo(target.Cell, map),
                    MessageTypeDefOf.RejectInput,
                    historical: false);
            }
            return false;
        }

        return true;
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
        if (map == null || !cell.IsValid || !cell.InBounds(map) || CasterPawn == null
            || !CompEWDroneBeacon.IsValidTargetingCell(map, cell))
        {
            return false;
        }

        // 发射瞬态飞行实体：升空→巡航动画，到达后生成真无人机（阵营由飞行物携带传递）。
        var flyer = ThingMaker.MakeThing(ThingDef.Named("DMS_EW_DroneInFlight")) as EWDroneFlyer;
        if (flyer == null)
        {
            return false;
        }
        GenSpawn.Spawn(flyer, CasterPawn.Position, map);
        flyer.Launch(comp.BeaconDef, CasterPawn.Faction, cell);

        reloadable.UsedOnce();
        ElectronicWarfareMod.Log($"launched {comp.BeaconDef.defName} -> {cell}");
        return true;
    }
}
