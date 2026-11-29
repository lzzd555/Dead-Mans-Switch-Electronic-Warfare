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

        // 补丁应用验证（2026-11-30）：实机曾出现「补丁类在程序集里、目标方法上却不见踪影」的
        // 情况（渲染 NRE 堆栈缺我方 postfix）。启动时实证关键目标是否已由本实例打上补丁。
        int patchedCount = 0;
        foreach (var method in harmony.GetPatchedMethods())
        {
            patchedCount++;
        }
        var renderTreeType = typeof(Verse.PawnRenderTree);
        bool setupPatched = false;
        bool shouldAddPatched = false;
        foreach (var method in harmony.GetPatchedMethods())
        {
            var declaring = method.DeclaringType;
            if (declaring != renderTreeType)
            {
                continue;
            }
            if (method.Name == "SetupDynamicNodes")
            {
                setupPatched = true;
            }
            if (method.Name == "ShouldAddNodeToTree")
            {
                shouldAddPatched = true;
            }
        }
        Log($"loaded, Harmony {typeof(Harmony).Assembly.GetName().Version}; patched methods={patchedCount}; "
            + $"render SetupDynamicNodes={setupPatched}, ShouldAddNodeToTree={shouldAddPatched}");

        // MG-KM "Ghost" 的警戒圈缩至 4 格由 CompEWStealthCloak.AlertRadius 按 defName 内联处理。

    }

    public static void Log(string message) => Verse.Log.Message($"[DMS-EW] {message}");
}
