using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Translation keys double as an allowlist. Reading a letter never consumes a variant.</summary>
public sealed class GhostReports : GameComponent
{
    private HashSet<string> nextB = new();
    private HashSet<int> reportedCamps = new();
    private const string Signature = "MG-KM";
    public GhostReports(Game game) { }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref nextB, "ewNextGhostLineB", LookMode.Value);
        Scribe_Collections.Look(ref reportedCamps, "ewReportedCamps", LookMode.Value);
        nextB ??= new();
        reportedCamps ??= new();
    }

    private static bool Active => Current.Game != null &&
        Find.Storyteller?.def?.defName == EWSiteSchedule.StorytellerName;

    private static string SiteKey(WorldObject location)
    {
        if (location?.def?.defName == "DMSAC_Garrison") return "DMSAC_GarrisonSite";
        if (location is EWInstallationSite ewSite && ewSite.MainSitePartDef is { } ewDef
            && ewDef.defName.StartsWith(EWSiteSchedule.SitePrefix, StringComparison.Ordinal))
        {
            string ewKey = ewDef.defName.Substring(EWSiteSchedule.SitePrefix.Length);
            if (("DMS.EW.Report." + ewKey + ".A").CanTranslate()) return ewKey;
        }
        if (location is not Site { sitePartsKnown: true } site) return null;
        foreach (var part in site.parts)
        {
            if (part.hidden || part.def == null) continue;
            string key = part.def.defName;
            string owner = part.def.modContentPack?.PackageIdPlayerFacing;
            if ((string.Equals(owner, "Aoba.DeadManSwitch.Core", StringComparison.OrdinalIgnoreCase)
                || string.Equals(owner, "Aoba.DeadManSwitch.AncientCorps", StringComparison.OrdinalIgnoreCase))
                && ("DMS.EW.Report." + key + ".A").CanTranslate()) return key;
        }
        return null;
    }

    public static TaggedString Annotate(TaggedString body, string key)
    {
        if (key == null || !Active) return body;
        var reports = Current.Game.GetComponent<GhostReports>();
        string stem = "DMS.EW.Report." + key;
        if (reports == null || !(stem + ".A").CanTranslate()) return body;
        string variant = reports.nextB.Remove(key) ? ".B" : ".A";
        if (variant == ".A") reports.nextB.Add(key);
        return body + "\n\n" + "DMS.EW.Report.Signature".Translate() + "\n" + (stem + variant).Translate();
    }

    private static bool IsDiscoveryLetter(ChoiceLetter note, Quest quest)
    {
        if (note is NewQuestLetter) return true;
        // EW uses NeutralEvent (StandardLetter) for both discovery and expiry.
        // SendLetterQuestAvailable sets the discovery letter's title to the quest name.
        return quest.root?.defName == EWSiteSchedule.QuestScriptName &&
            note.def == quest.root.questAvailableLetterDef && note.title == quest.name;
    }

    internal static void AnnotateDiscovery(Letter letter)
    {
        if (!Active || letter is not ChoiceLetter note) return;
        if (note.quest is { hidden: false } quest && IsDiscoveryLetter(note, quest))
        {
            var root = quest.root?.defName;
            if (root == null || !(root.StartsWith("DMS_", StringComparison.Ordinal) ||
                root.StartsWith("DMSAC_", StringComparison.Ordinal))) return;
            // Look targets include pending QuestPart_SpawnWorldObject instances. A
            // single quest root can roll multiple sites, so don't match on its title.
            string key = quest.QuestLookTargets.Select(t => SiteKey(t.WorldObject))
                .FirstOrDefault(k => k != null);
            if (key == null) return;
            var stamp = "\n\n" + Signature;
            if (note.Text.RawText?.Contains(stamp) != true)
                note.Text = Annotate(note.Text, key);
            return;
        }

        // The corps camp can be announced without a Quest or a Site instance.
        var camp = letter.lookTargets?.PrimaryTarget.WorldObject;
        if (camp is { ID: >= 0 } && camp is not MapParent { HasMap: true } && camp.def?.defName == "DMSAC_Garrison" &&
            letter.def != LetterDefOf.NegativeEvent && letter.def != LetterDefOf.ThreatBig &&
            letter.def != LetterDefOf.ThreatSmall &&
            Current.Game.GetComponent<GhostReports>().reportedCamps.Add(camp.ID))
            note.Text = Annotate(note.Text, "DMSAC_GarrisonSite");
    }
}

[HarmonyPatch(typeof(LetterStack), nameof(LetterStack.ReceiveLetter),
    new[] { typeof(Letter), typeof(string), typeof(int), typeof(bool) })]
internal static class Patch_EWDiscoveryLetter
{
    private static void Prefix(Letter __0)
    {
        // At this point vanilla has finished appending its expiry and warnings.
        // Never suppress an upstream letter if an optional mod supplied a bad target.
        try { GhostReports.AnnotateDiscovery(__0); }
        catch (Exception e) { Log.WarningOnce("[DMS-EW] Could not annotate discovery: " + e, 0x45570D1); }
    }
}
