using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

[DefOf]
public static class EWSoundDefOf
{
    public static SoundDef DMS_EW_DroneTakeoff;
    public static SoundDef DMS_EW_DroneCruise;
    public static SoundDef DMS_EW_DroneDescent;
    public static SoundDef DMS_EW_LanceImpact;

    static EWSoundDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(EWSoundDefOf));
    }
}
