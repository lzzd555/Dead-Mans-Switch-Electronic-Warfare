using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>模组入口：注册 Harmony 补丁并写入启动日志。</summary>
public class ElectronicWarfareMod : Mod
{
    public const string PackageId = "LZZD.DMS.ElectronicWarfare";

    public ElectronicWarfareMod(ModContentPack content) : base(content)
    {
        var harmony = new Harmony(PackageId);
        harmony.PatchAll();

        // MG-KM "Ghost" 低热信号：隐身斗篷警戒圈 7→4 格。
        var ghostRace = DefDatabase<ThingDef>.GetNamedSilentFail("DMS_Mech_Ghost");
        if (ghostRace != null)
        {
            CompEWStealthCloak.AlertRadiusOverride = pawn =>
                pawn.kindDef?.race == ghostRace ? 4f : (float?)null;
        }

        Log($"loaded, Harmony {typeof(Harmony).Assembly.GetName().Version}");
    }

    public static void Log(string message) => Verse.Log.Message($"[DMS-EW] {message}");
}
