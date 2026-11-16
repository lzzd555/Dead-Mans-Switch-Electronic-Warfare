using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>腰带配置：指向该腰带投放的悬浮信标 ThingDef。</summary>
public class CompProperties_EWDroneBelt : CompProperties
{
    public ThingDef beaconDef;

    public CompProperties_EWDroneBelt()
    {
        compClass = typeof(CompEWDroneBelt);
    }
}

public class CompEWDroneBelt : ThingComp
{
    public CompProperties_EWDroneBelt Props => (CompProperties_EWDroneBelt)props;

    /// <summary>该腰带投射出的信标实体 Def。</summary>
    public ThingDef BeaconDef => Props.beaconDef;
}
