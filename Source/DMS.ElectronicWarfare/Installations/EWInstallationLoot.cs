using System;
using System.Collections.Generic;
using System.Linq;
using Fortified;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Roll once at disclosure, before the world object is added. Site owns the
/// actual items until the map generator moves them into the installation.</summary>
public static class EWInstallationLoot
{
    internal static ThingDef Item(string name) => DefDatabase<ThingDef>.GetNamedSilentFail(name);
    private static ResearchProjectDef Project(string name) =>
        DefDatabase<ResearchProjectDef>.GetNamedSilentFail(name);

    public static bool CanOfferVault
    {
        get
        {
            var props = Item("DMS_ArchiveCasket")?.GetCompProperties<CompProperties_UseEffect_UnsealArchive>();
            return props != null && ArchiveCasketUtility.EligibleProjects(props).Count > 0;
        }
    }

    private static void Add(List<Thing> loot, string defName, int count = 1)
    {
        var def = Item(defName) ?? throw new InvalidOperationException("Missing EW reward: " + defName);
        while (count > 0)
        {
            Thing item = ThingMaker.MakeThing(def);
            item.stackCount = Math.Min(count, Math.Max(1, def.stackLimit));
            loot.Add(item);
            count -= item.stackCount;
        }
    }

    private static bool CanResearchFrom(ThingDef cache)
    {
        var props = cache?.GetCompProperties<CompProperties_UseEffect_DiscoverResearch>();
        return props?.researchProjects?.Any(p => p != null && !p.IsFinished) == true;
    }

    private static void AddOcculted(List<Thing> loot, int count = 1)
    {
        var cache = Item("DMS_DataCache_Occulted");
        if (CanResearchFrom(cache))
            Add(loot, cache.defName, count);
        else if (Project("DMS_Occultech_ZeroPoint")?.IsFinished == true && Item("DMS_SolitaryZPM") != null)
            Add(loot, "DMS_SolitaryZPM", count);
        else
            Add(loot, "ComponentControlChip", count);
    }

    private static void AddPrints(List<Thing> loot, int slots)
    {
        // Choose from the actual implied ThingDefs so disabled techprints are never created.
        var candidates = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.defName.StartsWith("Techprint_", StringComparison.Ordinal))
            .Select(d => (def: d, project: d.GetCompProperties<CompProperties_Techprint>()?.project))
            .Where(x => x.project != null && !x.project.IsFinished &&
                x.project.TechprintCount > x.project.TechprintsApplied)
            .ToList();
        candidates.Shuffle();
        foreach (var c in candidates.OrderByDescending(x => x.project.TechprintsApplied > 0))
        {
            int amount = Math.Min(c.project.TechprintCount - c.project.TechprintsApplied, slots);
            Add(loot, c.def.defName, amount);
            slots -= amount;
            if (slots == 0) break;
        }
    }

    public static void Prepare(string key, List<Thing> loot, bool preview = false)
    {
        if (loot.Count != 0) return;
        switch (key)
        {
            case "relay":
            case "archives":
            case "transfer":
            case "dispatch":
                bool finished = Project("DMS_EW_GhostProject")?.IsFinished == true;
                Add(loot, finished ? "DMS_DataCache_Restricted" : "DMS_EW_ArchiveMain");
                if (key == "transfer")
                    Add(loot, finished ? "ComponentSpacer" : "DMS_EW_ArchiveCopy");
                if (key == "dispatch")
                    Add(loot, CanResearchFrom(Item("DMS_DataCache_Sealed")) ? "DMS_DataCache_Sealed" : "ComponentSpacer");
                break;
            case "refit":
                Add(loot, "AIPersonaCore");
                Add(loot, "Neurocomputer");
                break;
            case "array":
                Add(loot, "ComponentControlChip", 2);
                Add(loot, CanResearchFrom(Item("DMS_DataCache_Sealed")) ? "DMS_DataCache_Sealed" : "ComponentSpacer");
                break;
            case "range":
                Add(loot, "ComponentFireControl", 2);
                Add(loot, "Neurocomputer");
                Add(loot, "ComponentControlChip");
                AddPrints(loot, 1);
                break;
            case "compute":
                Add(loot, "Neurocomputer", 3);
                Add(loot, "ComponentControlChip", 3);
                AddOcculted(loot);
                Add(loot, "AIPersonaCore");
                break;
            case "blueprint":
                Add(loot, "ComponentFireControl", 3);
                Add(loot, "ComponentControlChip", 3);
                AddOcculted(loot);
                AddPrints(loot, 2);
                break;
            case "vault":
                // A completed research collection should not block a layout preview.
                if (CanOfferVault) Add(loot, "DMS_ArchiveCasket");
                else if (!preview) return;
                AddOcculted(loot, 2);
                Add(loot, "ComponentControlChip", 4);
                Add(loot, "ComponentFireControl", 2);
                Add(loot, "Neurocomputer", 2);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown EW site");
        }
    }
}
