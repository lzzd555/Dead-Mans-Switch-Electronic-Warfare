using Fortified;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare;

// Keep Fortified's visibility, smoke, EMP, rearm and hit checks. A registered
// EW tower or camera calls local patrols instead of broadcasting the facility-wide
// signal that wakes unrelated defenders or other mods' reinforcements.
[HarmonyPatch(typeof(CompAlertScanner), "FireSignal")]
internal static class Patch_EWWatchtower
{
    private static bool Prefix(CompAlertScanner __instance, ref int ___rearmTicksLeft, ref bool ___countingDown)
    {
        var thing = __instance.parent;
        if (thing.Map?.Parent is not EWInstallationSite || thing.Faction == null || thing.Faction.IsPlayer ||
            thing.def.defName is not ("DMS_Building_Scanner_Large" or "DMS_Building_Scanner_Small" or "DMS_Building_Camera"))
            return true;
        if (!thing.Map.GetComponent<MapComponent_EWGuardSearch>().SignalAlarm(__instance))
            return true;
        var props = __instance.Props;
        ___rearmTicksLeft = props.rearmInterval;
        ___countingDown = false;
        props.triggerEffector?.SpawnMaintained(thing, thing.Map);
        return false;
    }
}
