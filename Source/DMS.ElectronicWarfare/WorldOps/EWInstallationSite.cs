using System.Collections.Generic;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Only EW sites hold pre-rolled physical loot. The map consumes it once.</summary>
public sealed class EWInstallationSite : Site
{
    public List<Thing> coreLoot = new();
    public List<EWStock> supplies = new();
    internal bool debugPlaced;

    public override void ExposeData()
    {
        base.ExposeData();
        // Keep the original save key for existing developer sites.
        Scribe_Values.Look(ref debugPlaced, "ewDebugPreview");
        Scribe_Collections.Look(ref coreLoot, "coreLoot", LookMode.Deep);
        Scribe_Collections.Look(ref supplies, "ewSupplies", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
            coreLoot ??= new List<Thing>();
    }

    public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
    {
        if (!base.ShouldRemoveMapNow(out alsoRemoveWorldObject))
            return false;

        // Vanilla overlooks unoverseen mechs. Keep the map alive during a solo
        // Ghost sortie, including a Ghost inside a shuttle or being carried.
        foreach (var pawn in Map.mapPawns.AllPawns)
        {
            if (pawn.SpawnedOrAnyParentSpawned && EWSiteSchedule.IsPlayerGhost(pawn))
            {
                alsoRemoveWorldObject = false;
                return false;
            }
        }
        return true;
    }
}
