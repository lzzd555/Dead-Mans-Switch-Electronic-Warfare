using System.Collections.Generic;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Only EW sites hold pre-rolled physical loot. The map consumes it once.</summary>
public sealed class EWInstallationSite : Site
{
    public List<Thing> coreLoot = new();
    internal bool debugPreview;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref debugPreview, "ewDebugPreview");
        Scribe_Collections.Look(ref coreLoot, "coreLoot", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
            coreLoot ??= new List<Thing>();
    }

    public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
    {
        // An empty site normally unloads immediately. Only keep a developer
        // preview alive while it's being viewed, then return to vanilla cleanup.
        if (debugPreview && Prefs.DevMode && HasMap && Map == Find.CurrentMap)
        {
            alsoRemoveWorldObject = false;
            return false;
        }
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
