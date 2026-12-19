using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Verse;

namespace DMS.ElectronicWarfare.UpdateNotes;

/// <summary>版本更新说明的读取、状态持久化、弹窗与工坊链接工具。</summary>
public static class EWUpdateNotesUtility
{
    public const string DefaultWorkshopFileId = "3845115353";

    private static bool checkedThisSession;

    public static string GetCurrentVersion()
    {
        string metaVersion = ElectronicWarfareMod.Instance?.Content?.ModMetaData?.ModVersion?.Trim();
        if (!metaVersion.NullOrEmpty())
        {
            return metaVersion;
        }

        var ordered = GetAllNotesOrdered();
        if (ordered.Count > 0 && !ordered[0].version.NullOrEmpty())
        {
            return ordered[0].version.Trim();
        }

        return "1.1.0";
    }

    public static bool IsWorkshopInstall()
    {
        return ElectronicWarfareMod.Instance?.Content?.ModMetaData?.OnSteamWorkshop == true;
    }

    public static string GetPublishedFileId()
    {
        string rootDir = ElectronicWarfareMod.Instance?.Content?.RootDir;
        if (!rootDir.NullOrEmpty())
        {
            string pfidPath = Path.Combine(rootDir, "About", "PublishedFileId.txt");
            try
            {
                if (File.Exists(pfidPath))
                {
                    string raw = File.ReadAllText(pfidPath).Trim();
                    if (raw.Length > 0 && raw.All(IsAsciiDigit))
                    {
                        return raw;
                    }
                }
            }
            catch (Exception ex)
            {
                Verse.Log.Warning($"[DMS-EW] failed to read PublishedFileId.txt: {ex.Message}");
            }
        }

        return DefaultWorkshopFileId;
    }

    public static string GetWorkshopUrl()
    {
        return "https://steamcommunity.com/sharedfiles/filedetails/?id=" + GetPublishedFileId();
    }

    public static List<EWUpdateNoteDef> GetAllNotesOrdered()
    {
        return DefDatabase<EWUpdateNoteDef>.AllDefsListForReading
            .Where(d => d != null)
            .OrderByDescending(d => d.order)
            .ThenByDescending(d => d.version ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.defName ?? string.Empty, StringComparer.Ordinal)
            .ToList();
    }

    public static EWUpdateNoteDef GetNoteForCurrentVersion(out bool exactMatch)
    {
        var ordered = GetAllNotesOrdered();
        string current = GetCurrentVersion();
        var match = ordered.FirstOrDefault(
            d => string.Equals(d.version?.Trim(), current, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            exactMatch = true;
            return match;
        }

        exactMatch = false;
        return ordered.Count > 0 ? ordered[0] : null;
    }

    public static bool ShouldAutoShow()
    {
        var settings = ElectronicWarfareMod.Settings;
        if (settings == null || !settings.showUpdateNotesOnNewVersion)
        {
            return false;
        }
        if (DefDatabase<EWUpdateNoteDef>.DefCount <= 0)
        {
            return false;
        }
        string current = GetCurrentVersion();
        return !current.NullOrEmpty()
            && !string.Equals(settings.lastSeenUpdateVersion?.Trim(), current, StringComparison.OrdinalIgnoreCase);
    }

    public static void MarkCurrentVersionSeen()
    {
        var settings = ElectronicWarfareMod.Settings;
        if (settings == null)
        {
            return;
        }
        settings.lastSeenUpdateVersion = GetCurrentVersion();
        ElectronicWarfareMod.Instance?.WriteSettings();
    }

    public static void ResetSeenVersion()
    {
        var settings = ElectronicWarfareMod.Settings;
        if (settings == null)
        {
            return;
        }
        settings.lastSeenUpdateVersion = string.Empty;
        ElectronicWarfareMod.Instance?.WriteSettings();
    }

    public static void OpenDialog(bool openedAutomatically = false)
    {
        if (Find.WindowStack == null)
        {
            return;
        }
        if (Find.WindowStack.IsOpen<Dialog_EWUpdateNotes>())
        {
            return;
        }
        Find.WindowStack.Add(new Dialog_EWUpdateNotes(openedAutomatically));
    }

    public static void TryShowOnEntry()
    {
        if (checkedThisSession)
        {
            return;
        }
        checkedThisSession = true;

        if (GenCommandLine.CommandLineArgPassed("quicktest") || Find.WindowStack == null)
        {
            return;
        }
        if (!ShouldAutoShow())
        {
            return;
        }

        // 先落盘再弹窗，确保即便玩家异常退出也不会在同一版本重复打扰。
        MarkCurrentVersionSeen();
        OpenDialog(openedAutomatically: true);
        ElectronicWarfareMod.Log($"update notes shown on entry for version {GetCurrentVersion()}");
    }

    private static bool IsAsciiDigit(char c) => c >= '0' && c <= '9';
}
