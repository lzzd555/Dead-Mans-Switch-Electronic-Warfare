using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>模组持久化设置（保存在 Config/Mod_&lt;folder&gt;_ElectronicWarfareMod.xml）。</summary>
public class ElectronicWarfareSettings : ModSettings
{
    public bool showUpdateNotesOnNewVersion = true;
    public string lastSeenUpdateVersion = string.Empty;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref showUpdateNotesOnNewVersion, "showUpdateNotesOnNewVersion", true);
        Scribe_Values.Look(ref lastSeenUpdateVersion, "lastSeenUpdateVersion", string.Empty);
    }
}
