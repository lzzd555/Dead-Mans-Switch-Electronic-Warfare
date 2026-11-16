using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 一次性电子战配件配置：施加的 Hediff 与常规/超重型（PawnKindDef.mechWeightClass == UltraHeavy）
/// 两种作用时长；0 = 永久。
/// </summary>
public class CompProperties_EWLance : CompProperties
{
    public HediffDef effectDef;
    public int normalDurationTicks;
    public int ultraheavyDurationTicks;

    public CompProperties_EWLance()
    {
        compClass = typeof(CompEWLance);
    }
}

public class CompEWLance : ThingComp
{
    public CompProperties_EWLance Props => (CompProperties_EWLance)props;
}
