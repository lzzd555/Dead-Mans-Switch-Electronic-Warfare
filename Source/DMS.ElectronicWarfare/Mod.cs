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
        harmony.PatchAll(typeof(ElectronicWarfareMod).Assembly);

        // MG-KM "Ghost" 的警戒圈缩至 4 格由 CompEWStealthCloak.AlertRadius 按 defName 内联处理。

        Log($"loaded, Harmony {typeof(Harmony).Assembly.GetName().Version}");
    }

    public static void Log(string message) => Verse.Log.Message($"[DMS-EW] {message}");
}
