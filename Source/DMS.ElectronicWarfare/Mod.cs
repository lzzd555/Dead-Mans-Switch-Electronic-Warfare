using System;
using DMS.ElectronicWarfare.UpdateNotes;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>模组入口：注册 Harmony 补丁并写入启动日志。</summary>
public class ElectronicWarfareMod : Mod
{
    public const string PackageId = "LZZD.DMS.ElectronicWarfare";

    public static ElectronicWarfareMod Instance { get; private set; }
    public static ElectronicWarfareSettings Settings { get; private set; }

    public ElectronicWarfareMod(ModContentPack content) : base(content)
    {
        Instance = this;
        Settings = GetSettings<ElectronicWarfareSettings>();

        var harmony = new Harmony(PackageId);
        PatchAllSafely(harmony);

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
            + $"render SetupDynamicNodes={setupPatched}, ShouldAddNodeToTree={shouldAddPatched}; "
            + $"patch classes ok={patchClassesOk} failed={patchClassesFailed}");

        // MG-KM "Ghost" 的警戒圈缩至 4 格由 CompEWStealthCloak.AlertRadius 按 defName 内联处理。

    }

    private static int patchClassesOk;
    private static int patchClassesFailed;

    /// <summary>
    /// 逐个补丁类打补丁，单个类失败只跳过它自己。
    /// 2026-12-01 实机教训：整包 PatchAll 是原子的——一个补丁类的目标方法解析失败
    /// （HarmonyException: Undefined target method）会让 Mod 构造函数抛异常，
    /// 本模组**全部**补丁（含早已实机验证过的旧补丁）一个都打不上，而日志只有一条容易被淹没的 ERROR。
    /// 逐类打后，同类问题只损失出错的那个功能，其余照常生效，且失败类名在启动日志里一目了然。
    /// </summary>
    private static void PatchAllSafely(Harmony harmony)
    {
        patchClassesOk = 0;
        patchClassesFailed = 0;
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(ElectronicWarfareMod).Assembly))
        {
            // 不能用 !IsAbstract 过滤：本模组补丁类全是 static class，其 IsAbstract 恒为 true，会被整体跳过。
            if (!type.IsClass || !Attribute.IsDefined(type, typeof(HarmonyPatch)))
            {
                continue;
            }
            try
            {
                var processor = harmony.CreateClassProcessor(type);
                var patched = processor.Patch();
                // 目标模组未装的软依赖补丁（Exosuit / Vehicle Framework）正常返回空，不算失败也不算成功。
                if (patched != null && patched.Count > 0)
                {
                    patchClassesOk++;
                }
                else
                {
                    Log($"patch class inactive (soft dependency not installed): {type.Name}");
                }
            }
            catch (Exception ex)
            {
                patchClassesFailed++;
                // 只记内层异常：Harmony 会把真正的 ArgumentException 包成 TargetInvocationException。
                Exception root = ex;
                while (root.InnerException != null)
                {
                    root = root.InnerException;
                }
                // 本类有静态方法 Log(string)，裸写 Log.Warning 会被解析到它上面，故全限定。
                Verse.Log.Warning($"patch class skipped: {type.Name} — {root.GetType().Name}: {root.Message}");
            }
        }
    }

    public override string SettingsCategory() => "DMS.EW.SettingsCategory".Translate();

    public override void DoSettingsWindowContents(Rect inRect)
    {
        var settings = Settings ?? GetSettings<ElectronicWarfareSettings>();
        Settings = settings;

        string currentVersion = EWUpdateNotesUtility.GetCurrentVersion();
        string sourceLabel = (EWUpdateNotesUtility.IsWorkshopInstall()
            ? "DMS.EW.UpdateNotesSourceWorkshop"
            : "DMS.EW.UpdateNotesSourceLocal").Translate();
        string seenLabel = settings.lastSeenUpdateVersion.NullOrEmpty()
            ? "DMS.EW.SettingsNeverSeen".Translate()
            : settings.lastSeenUpdateVersion;

        float width = Mathf.Min(inRect.width, 620f);
        var listing = new Listing_Standard();
        listing.Begin(new Rect(inRect.x, inRect.y, width, inRect.height));
        try
        {
            listing.Label("DMS.EW.SettingsCurrentVersion".Translate(currentVersion, sourceLabel));
            listing.Label("DMS.EW.SettingsLastSeenVersion".Translate(seenLabel));
            listing.GapLine();

            listing.CheckboxLabeled(
                "DMS.EW.UpdateNotesAutoShowCheckbox".Translate(),
                ref settings.showUpdateNotesOnNewVersion,
                "DMS.EW.UpdateNotesAutoShowTooltip".Translate());

            listing.Gap(12f);

            var buttonRow = listing.GetRect(35f);
            float gap = 10f;
            float buttonWidth = (buttonRow.width - gap * 2f) / 3f;
            if (Widgets.ButtonText(
                new Rect(buttonRow.x, buttonRow.y, buttonWidth, buttonRow.height),
                "DMS.EW.SettingsViewUpdateNotes".Translate()))
            {
                EWUpdateNotesUtility.OpenDialog(openedAutomatically: false);
            }
            if (Widgets.ButtonText(
                new Rect(buttonRow.x + buttonWidth + gap, buttonRow.y, buttonWidth, buttonRow.height),
                "DMS.EW.SettingsResetSeenVersion".Translate()))
            {
                EWUpdateNotesUtility.ResetSeenVersion();
            }
            if (Widgets.ButtonText(
                new Rect(buttonRow.x + (buttonWidth + gap) * 2f, buttonRow.y, buttonWidth, buttonRow.height),
                "DMS.EW.SettingsOpenWorkshop".Translate()))
            {
                SteamUtility.OpenUrl(EWUpdateNotesUtility.GetWorkshopUrl());
            }
        }
        finally
        {
            listing.End();
        }
    }

    public static void Log(string message) => Verse.Log.Message($"[DMS-EW] {message}");
}
