using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare;

// Alert_Custom is excluded from the vanilla 24-frame polling cycle. Add the
// row before LetterStack measures AlertsHeight, including on paused map changes.
[HarmonyPatch(typeof(AlertsReadout), nameof(AlertsReadout.AlertsReadoutUpdate))]
internal static class Patch_EWAlarmReadout
{
    internal static MapComponent_EWAlarm Visible =>
        Find.CurrentMap is Map map && WorldRendererUtility.DrawingMap &&
        MapComponent_EWAlarm.For(map) is { Level: > 0 } alarm ? alarm : null;

    private static void Postfix(List<Alert> ___activeAlerts)
    {
        var alarm = Visible;
        var alerts = ___activeAlerts;
        int index = alerts.FindIndex(a => a is Alert_EWInstallation);
        if (alarm == null)
        {
            if (index >= 0) alerts.RemoveAt(index);
            return;
        }

        var row = index >= 0 ? (Alert_EWInstallation)alerts[index] : new Alert_EWInstallation();
        row.Refresh(alarm);
        if (index == 0) return;
        if (index > 0) alerts.RemoveAt(index);
        alerts.Insert(0, row);
    }
}

internal sealed class Alert_EWInstallation : Alert_Custom
{
    // AlertsReadout groups rows by priority first, then by list order.
    public override AlertPriority Priority => AlertPriority.Critical;

    private int displayedLevel;
    private int displayedSeconds;

    private static bool Scanning(MapComponent_EWAlarm alarm) => alarm.Level == 1 && alarm.ScannerActive;

    internal void Refresh(MapComponent_EWAlarm alarm)
    {
        int seconds = alarm.InCombat ? -1 : Scanning(alarm) ? -2 :
            Math.Max(1, (alarm.RemainingTicks + GenTicks.TicksPerRealSecond - 1) / GenTicks.TicksPerRealSecond);
        if (displayedLevel == alarm.Level && displayedSeconds == seconds) return;
        displayedLevel = alarm.Level;
        displayedSeconds = seconds;
        var level = ("DMS.EW.Alarm.Level" + alarm.Level).Translate();
        label = seconds switch
        {
            -1 => "DMS.EW.Alarm.Fighting".Translate(level),
            -2 => "DMS.EW.Alarm.Scanning".Translate(level),
            _ => "DMS.EW.Alarm.Countdown".Translate(level, seconds)
        };
        report = AlertReport.Active;
        Recalculate();
    }

    public override TaggedString GetExplanation()
    {
        var alarm = Patch_EWAlarmReadout.Visible;
        if (alarm == null) return TaggedString.Empty;
        var condition = alarm.InCombat ? "Combat" : Scanning(alarm) ? "Scanner" : "Decay";
        return ("DMS.EW.Alarm.Reason." + alarm.Reason).Translate() + "\n\n" +
            ("DMS.EW.Alarm.Response" + alarm.Level).Translate() + "\n\n" +
            ("DMS.EW.Alarm.End." + condition).Translate();
    }

    public override Rect DrawAt(float topY, bool minimized)
    {
        var alarm = Patch_EWAlarmReadout.Visible;
        if (alarm == null) return Rect.zero;

        var row = new Rect(UI.screenWidth - Width, topY, Width, Height);
        var color = alarm.Level switch
        {
            1 => new Color(1f, 0.87f, 0.34f),
            2 => new Color(1f, 0.62f, 0.23f),
            _ => new Color(1f, 0.39f, 0.34f)
        };

        // Use the native six-pixel right inset, font and hover pane. Keep
        // the two-pixel rule inside Height so adjacent alerts never overlap.
        var anchor = Text.Anchor;
        var tint = GUI.color;
        Text.Anchor = TextAnchor.MiddleRight;
        GUI.color = color;
        Widgets.Label(new Rect(row.x, row.y - 1f, Width - 6f, row.height), Label);
        GUI.color = tint;
        Text.Anchor = anchor;

        float ratio = alarm.InCombat || Scanning(alarm) ? 1f :
            Mathf.Clamp01((float)alarm.RemainingTicks / Math.Max(1, alarm.DurationTicks));
        var line = new Rect(row.xMax - 126f, row.yMax - 2f, 120f, 2f);
        Widgets.DrawBoxSolid(line, new Color(0f, 0f, 0f, 0.55f));
        line.width *= ratio;
        Widgets.DrawBoxSolid(line, color);
        return row;
    }
}
