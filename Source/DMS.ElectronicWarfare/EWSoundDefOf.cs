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
    public static SoundDef DMS_EW_OpticMarkerAim;
    public static SoundDef DMS_EW_OpticMarkerLock;

    static EWSoundDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(EWSoundDefOf));
    }
}
