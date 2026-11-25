using Verse;

namespace DMS.ElectronicWarfare.HediffComps;

/// <summary>
/// 光环 Hediff 的自清理配置：指明是哪一种信标 Def 与作用半径。
/// 写在 HediffDef XML 中，与信标 CompProperties_EWDroneBeacon 的数值保持一致。
/// </summary>
public class HediffCompProperties_EWAuraTracker : HediffCompProperties
{
    public ThingDef beaconDef;
    public float radius = 12f;
    public int checkIntervalTicks = 60;

    public HediffCompProperties_EWAuraTracker()
    {
        compClass = typeof(HediffComp_EWAuraTracker);
    }
}

/// <summary>
/// 挂在光环 Hediff 上：周期性检查佩戴者是否仍在任一同类信标的覆盖范围内，
/// 离开范围或信标全部消亡时自动移除光环（覆盖多信标重叠场景，避免误删）。
/// </summary>
public class HediffComp_EWAuraTracker : HediffComp
{
    public HediffCompProperties_EWAuraTracker Props => (HediffCompProperties_EWAuraTracker)props;

    public override void CompPostTick(ref float severityAdjustmentPerDay)
    {
        base.CompPostTick(ref severityAdjustmentPerDay);

        var pawn = parent.pawn;
        if (pawn == null || !pawn.Spawned || !pawn.IsHashIntervalTick(Props.checkIntervalTicks))
        {
            return;
        }

        if (!Comps.CompEWDroneBeacon.IsCoveredBy(Props.beaconDef, pawn))
        {
            pawn.health.RemoveHediff(parent);
        }
    }
}
