using System;
using System.Collections.Generic;
using System.Linq;
using Fortified;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Roll once at disclosure, before the world object is added. Site owns the
/// actual items until the map generator moves them into the installation.</summary>
public static partial class EWInstallationLoot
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
            Thing item = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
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

    private static void AddCache(List<Thing> loot, string name)
    {
        if (CanResearchFrom(Item(name)))
            Add(loot, name);
        else if (name == "DMS_DataCache_Sealed")
            Add(loot, "ComponentSpacer", 5);
        else
            Add(loot, "ComponentSpacer", 2);
    }

    private static void AddOcculted(List<Thing> loot, int count)
    {
        var cache = Item("DMS_DataCache_Occulted");
        if (CanResearchFrom(cache))
            Add(loot, cache.defName, count);
        else if (Project("DMS_Occultech_ZeroPoint")?.IsFinished == true && Item("DMS_SolitaryZPM") != null)
            Add(loot, "DMS_SolitaryZPM", count);
        else
            Add(loot, "ComponentControlChip", count);
    }

    private static void AddReserves(List<Thing> loot, IntRange radio, IntRange gold, IntRange chemicals)
    {
        // These are additional stocks. Never use them to replace or pay for a core prize.
        Add(loot, "ComponentTransmitter", radio.RandomInRange);
        Add(loot, "Gold", gold.RandomInRange);
        Add(loot, "Neutroamine", chemicals.RandomInRange);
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
        // Keep the blueprint wing useful when all available prints are already applied.
        if (slots > 0) Add(loot, "ComponentControlChip", slots);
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
                // First entries match the one or two distinct archive markers in EW_Layouts.
                bool finished = Project("DMS_EW_GhostProject")?.IsFinished == true;
                if (finished) AddCache(loot, "DMS_DataCache_Restricted");
                else Add(loot, "DMS_EW_ArchiveMain");
                if (key == "transfer")
                    Add(loot, finished ? "ComponentSpacer" : "DMS_EW_ArchiveCopy");
                if (key == "dispatch" || key == "archives")
                    AddCache(loot, "DMS_DataCache_Sealed");
                if (key == "relay" || key == "archives")
                    Add(loot, "DMS_EW_BeaconDrone", key == "relay" ? 4 : 3);
                else
                    Add(loot, "PulsarEmitterUnit", key == "transfer" ? 1 : 2);
                break;
            case "refit":
                Add(loot, "AIPersonaCore");
                Add(loot, "Neurocomputer", 2);
                Add(loot, "ComponentControlChip");
                Add(loot, "DMS_SyntheticEye");
                Add(loot, "DMS_SyntheticArm");
                AddReserves(loot, new(2, 4), new(150, 250), new(200, 300));
                break;
            case "array":
                Add(loot, "ComponentControlChip", 4);
                AddCache(loot, "DMS_DataCache_Sealed");
                AddOcculted(loot, 1);
                Add(loot, "PulsarEmitterUnit");
                AddReserves(loot, new(5, 8), new(200, 350), new(80, 150));
                break;
            case "range":
                Add(loot, "ComponentFireControl", 4);
                Add(loot, "Neurocomputer", 2);
                Add(loot, "ComponentControlChip", 2);
                AddOcculted(loot, 1);
                AddPrints(loot, 1);
                AddReserves(loot, new(4, 6), new(300, 500), new(120, 200));
                break;
            case "compute":
                Add(loot, "Neurocomputer", 3);
                Add(loot, "ComponentControlChip", 5);
                AddOcculted(loot, 2);
                Add(loot, "AIPersonaCore", 2);
                AddReserves(loot, new(10, 14), new(450, 700), new(150, 250));
                break;
            case "blueprint":
                Add(loot, "ComponentFireControl", 5);
                Add(loot, "ComponentControlChip", 4);
                AddOcculted(loot, 2);
                AddPrints(loot, 3);
                AddReserves(loot, new(6, 10), new(600, 900), new(200, 300));
                break;
            case "vault":
                // A completed research collection should not block a developer visit.
                if (CanOfferVault) Add(loot, "DMS_ArchiveCasket");
                else if (!preview) return;
                AddOcculted(loot, 3);
                Add(loot, "ComponentControlChip", 6);
                Add(loot, "ComponentFireControl", 2);
                Add(loot, "Neurocomputer", 2);
                Add(loot, "AIPersonaCore");
                AddReserves(loot, new(8, 12), new(800, 1200), new(300, 450));
                break;
            default: throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown EW site");
        }
    }
}
