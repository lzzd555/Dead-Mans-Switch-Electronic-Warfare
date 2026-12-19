using System;
using DMS.ElectronicWarfare.UpdateNotes;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>主菜单加载完成后检查版本变化，并按设置自动弹出一次更新说明窗口。</summary>
[HarmonyPatch(typeof(UIRoot_Entry), nameof(UIRoot_Entry.Init))]
public static class Patch_EWUpdateNotesOnEntry
{
    [HarmonyPostfix]
    public static void Postfix()
    {
        try
        {
            EWUpdateNotesUtility.TryShowOnEntry();
        }
        catch (Exception ex)
        {
            Verse.Log.Warning($"[DMS-EW] update notes entry popup failed: {ex.Message}");
        }
    }
}
