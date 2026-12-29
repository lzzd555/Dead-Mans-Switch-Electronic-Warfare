using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Only EW sites hold pre-rolled physical loot. The map consumes it once.</summary>
public sealed class EWInstallationSite : Site
{
    public List<Thing> coreLoot = new();
    public List<EWStock> supplies = new();
    internal bool debugPlaced;
    internal bool buildingsAssigned;

    public override void ExposeData()
    {
        base.ExposeData();
        // Keep the original save key for existing developer sites.
        Scribe_Values.Look(ref debugPlaced, "ewDebugPreview");
        Scribe_Values.Look(ref buildingsAssigned, "ewBuildingsAssigned");
        Scribe_Collections.Look(ref coreLoot, "coreLoot", LookMode.Deep);
        Scribe_Collections.Look(ref supplies, "ewSupplies", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
            coreLoot ??= new List<Thing>();
    }

    public override void FinalizeLoading()
    {
        base.FinalizeLoading();
        if (buildingsAssigned || Map is not { } map || Faction == null || !Faction.HostileTo(Faction.OfPlayer)) return;

        // Old saves lack the generator's footprint. Trace the concrete slab from
        // garrison fixtures or recognizable checkpoints even if all owners were lost.
        var buildings = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
        bool Paved(IntVec3 cell) => map.terrainGrid.TopTerrainAt(cell) == TerrainDefOf.Concrete;
        var roots = buildings.Where(b => b.Faction == Faction || b is Fortified.Building_RollingDoor
                or Building_EWCache or Building_EWVaultGate or Building_EWVaultTerminal)
            .Select(b => b.Position).Where(Paved).Distinct().ToList();
        var slab = new HashSet<IntVec3>();
        map.floodFiller.FloodFill(IntVec3.Invalid, Paved, c => { slab.Add(c); }, extraRoots: roots);

        // Already spawned doors need SetFaction to invalidate reachability. Never reclaim
        // a picked door or any other building the player has taken over.
        var unowned = buildings.OfType<Building>().Where(b => b.Faction == null && slab.Contains(b.Position));
        foreach (var building in unowned.ToList())
            building.SetFaction(Faction);
        buildingsAssigned = true;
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
