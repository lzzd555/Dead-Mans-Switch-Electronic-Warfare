using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private const string YardCargo = "DMS_ContainerNaraDestroyed";
    private const string YardRonin = "DMS_Wreckage_Ronin";
    private const string YardScrap = "DMS_Wreckage_Chunk";
    private const string YardBarrier = "AncientConcreteBarrier";
    private const string YardRadar = "DMS_Building_RadarDestoryed";

    // Exterior marks are independent from the patrol lanes. No alive turret,
    // full-height obstacle or second reward roll is used as scenery.
    private void DressYards()
    {
        clearance.UnionWith(streets);
        clearance.UnionWith(Cells(plan.posts));
        foreach (var center in Cells(plan.loadingBays))
        {
            YardItem(YardCargo, center + new IntVec3(-2, 0, 0).RotatedBy(rotation), radius: 0);
            if (siteKey is "transfer" or "dispatch")
                YardItem(YardCargo, center + new IntVec3(2, 0, 0).RotatedBy(rotation), 2, 0);
        }
        YardBerths(plan.heavyBerths, "Large");
        YardBerths(plan.mediumBerths, "Medium");
        YardBerths(plan.lightBerths, "Small");
        int index = 0;
        foreach (var center in Cells(plan.wreckSites)) WreckSite(center, index++);
        index = 0;
        foreach (var center in Cells(plan.yards)) ServiceYard(center, index++);
        SalvageRows();
    }

    // Choose a single legal footprint before making the thing. A failed
    // Fortified spawn is a missed roll, not a reason to try the next cell.
    private bool YardItem(string name, IntVec3 mark, int turn = 0, float radius = 2f, bool mothballed = false)
    {
        var def = Def(name);
        if (def == null || def.Fillage == FillCategory.Full) return false;
        var facing = def.rotatable ? new Rot4(rotation.AsInt + turn) : Rot4.North;
        bool Available(IntVec3 c) => ground.Contains(c) && !clearance.Contains(c) && !c.Roofed(map)
            && Free(c) && c.GetFirstItem(map) == null;

        foreach (var pos in GenRadial.RadialCellsAround(mark, radius, true))
        {
            var bounds = GenAdj.OccupiedRect(pos, facing, def.size);
            bool fits = true;
            foreach (var c in bounds)
                if (!Available(c)) { fits = false; break; }
            if (!fits) continue;
            // Odyssey forklifts and industrial trucks are low but impassable.
            // Keep a continuous bypass. Use the walkable Core model if tight.
            if (def.passability == Traversability.Impassable)
            {
                foreach (var c in bounds.ExpandedBy(1).EdgeCells)
                    if (!ground.Contains(c) || !c.Walkable(map) || c.GetDoor(map) != null)
                    {
                        fits = false;
                        break;
                    }
                if (!fits) continue;
            }

            // Keep one side accessible for the mechanitor's hacking job.
            var access = IntVec3.Invalid;
            if (mothballed)
            {
                foreach (var c in bounds.ExpandedBy(1).EdgeCellsNoCorners)
                    if (Available(c)) { access = c; break; }
                if (!access.IsValid) continue;
            }
            var placed = Place(def, pos, owner: mothballed ? faction : null, rot: facing);
            if (placed == null || !placed.Spawned || placed.Destroyed) return false;
            clearance.UnionWith(bounds);
            if (access.IsValid) clearance.Add(access);
            return true;
        }
        return false;
    }

    private void YardBerths(string line, string size)
    {
        // Inactivated is a real, recoverable AC pawn holder. DerelictMech is a
        // passive wreck. Never reroll a vacant berth or activate a mech capsule.
        foreach (var mark in Cells(line))
            if (!YardItem("DMSAC_Building_Inactivated" + size + "Mech", mark, 2, 4, mothballed: true))
                YardWreck(mark, size);
    }

    private int wrecks;

    private void YardWreck(IntVec3 mark, string size)
    {
        if (YardItem("DMSAC_Building_DerelictMech_" + size, mark, 2, 3) ||
            (size == "Large" && YardItem("AncientMiniWarwalkerRemains", mark, radius: 3)) ||
            (size != "Small" && YardItem(YardScrap, mark, radius: 3)) ||
            YardItem(YardRonin, mark, radius: 3)) wrecks++;
    }

    // Park stripped chassis in pairs along the recovery lane. On the proving
    // ground the same marks define rows of targets facing the firing line.
    private void SalvageRows()
    {
        var (min, max) = siteKey switch
        {
            "relay" => (1, 3), "transfer" => (2, 4), "archives" => (1, 2),
            "dispatch" => (3, 6), "refit" => (15, 25), "array" => (4, 8),
            "range" => (12, 20), "compute" => (3, 6), "blueprint" => (8, 15),
            "vault" => (10, 18), _ => (0, 0)
        };
        int goal = Rand.RangeInclusive(min, max);
        var centers = new System.Collections.Generic.List<IntVec3>(Cells(plan.wreckSites));
        if (centers.Count == 0) return;
        for (int i = 0; i < 18 * centers.Count && wrecks < goal; i++)
        {
            var center = centers[i % centers.Count];
            int slot = i / centers.Count;
            int lane = slot / 2;
            int x = (lane % 2 == 0 ? 1 : -1) * ((lane + 1) / 2) * 3;
            int z = slot % 2 == 0 ? 3 : -3;
            var size = (siteKey is "range" or "refit" or "vault" && i % 6 == 0)
                ? "Large" : i % 3 == 0 ? "Medium" : "Small";
            YardWreck(center + new IntVec3(x, 0, z).RotatedBy(rotation), size);
        }
    }

    // The order within each site is the order of its wreckSites in EW_Layouts.
    private void WreckSite(IntVec3 center, int index)
    {
        IntVec3 At(int x, int z) => center + new IntVec3(x, 0, z).RotatedBy(rotation);
        switch (siteKey, index)
        {
            case ("relay", 0):
            case ("compute", 0):
            case ("array", 1):
                YardItem(YardRadar, center);
                YardItem("AncientLamppost", At(-2, 1));
                YardItem("AncientPipelineSection", At(2, -1));
                break;
            case ("array", 0):
                YardItem("DMS_Building_Scanner_LargeDestoryed", center);
                YardItem("DMS_PerimeterScannerDestroyed", At(2, 1));
                break;
            case ("transfer", 0):
                YardItem("AncientRustedTruck", center, 1);
                YardWreck(At(-3, 1), "Small");
                break;
            case ("archives", 0):
                YardItem(YardCargo, center);
                YardWreck(At(-2, -1), "Small");
                break;
            case ("dispatch", 0):
                YardItem("AncientPodCar", center);
                YardWreck(At(2, 1), "Small");
                break;
            case ("refit", 0):
            case ("blueprint", 0):
                YardWreck(center, "Medium");
                YardItem("DMS_MachineCabinetDestroyed", At(-2, 1));
                YardItem("DMS_TrashBinBaseDestroyed", At(2, -1));
                break;
            case ("refit", 1):
                YardWreck(center, "Medium");
                YardItem("AncientRustedEngineBlock", At(-2, -1));
                YardItem("AncientWarwalkerClaw", At(2, 1));
                break;
            case ("range", 0):
                YardWreck(center, "Medium");
                for (int x = -1; x <= 1; x++) YardItem(YardBarrier, At(x, 2), radius: 1);
                break;
            case ("range", 1):
                YardItem(YardRadar, center);
                YardItem("CraterSmall", At(-2, -1));
                break;
            case ("range", 2):
            case ("vault", 1):
                YardItem("DMS_Building_GatekeeperDestoryed", center);
                YardItem("AncientTankTrap", At(-2, 1));
                break;
            case ("vault", 0):
                YardWreck(center, "Large");
                YardItem("CraterSmall", At(2, 2));
                YardWreck(At(-2, -1), "Small");
                break;
        }
    }

    private void ServiceYard(IntVec3 center, int index)
    {
        IntVec3 At(int x, int z) => center + new IntVec3(x, 0, z).RotatedBy(rotation);
        // Odyssey supplies specialized vehicles. Core supplies the alternatives.
        void Truck(int turn = 1)
        {
            if (!YardItem("AncientIndustrialTruck", center, turn, 3))
                YardItem("AncientRustedTruck", center, turn, 3);
        }
        void Forklift(IntVec3 c)
        {
            if (!YardItem("AncientForklift", c, 1, 3))
                YardItem("AncientRustedCarFrame", c, 1, 3);
        }
        void Pallet(IntVec3 c)
        {
            if (!YardItem("AncientCratePallet", c)) YardItem("AncientLongCrate", c);
        }
        switch (siteKey, index)
        {
            case ("transfer", 0):
            case ("vault", 0):
                for (int x = -1; x <= 1; x++) YardItem(YardBarrier, At(x, 0), radius: 1);
                YardItem("DMSAC_Building_BarrierGate", At(0, 2), radius: 2);
                YardItem("DMSAC_Building_RoadBlock", At(3, -1));
                YardItem("AncientShipBeacon", At(-2, 0));
                if (siteKey == "vault") YardItem("AncientTankTrap", At(2, 1));
                break;
            case ("transfer", 1):
                Truck();
                Forklift(At(2, 2));
                break;
            case ("archives", 0):
            case ("dispatch", 1):
                Pallet(center);
                YardItem("AncientShoppingCart", At(-2, 0));
                if (siteKey == "dispatch") YardItem("AncientShoppingCart", At(-2, 1));
                break;
            case ("archives", 1):
            case ("blueprint", 2):
            case ("vault", 1):
                Truck();
                YardItem(YardBarrier, At(3, 0));
                YardItem("AncientShipBeacon", At(3, 1));
                break;
            case ("dispatch", 0):
            case ("refit", 0):
            case ("array", 0):
            case ("compute", 2):
                Truck();
                Pallet(At(2, 2));
                break;
            case ("relay", 0):
            case ("array", 1):
                Truck();
                YardItem("AncientPipelineSection", At(-2, 2));
                YardItem("AncientPipes", At(2, 0));
                break;
            case ("range", 0):
                Forklift(center);
                YardItem("AncientMegaCannonBarrel", At(2, 1));
                break;
            case ("compute", 0):
                Truck();
                for (int x = -2; x <= 2; x++) YardItem("AncientFence", At(x, 2), radius: 0);
                break;
            case ("compute", 1):
                YardItem("AncientAirConditioner", center);
                YardItem("AncientAirConditioner", At(1, 0));
                YardItem("AncientPipelineSection", At(-1, 1));
                break;
            case ("blueprint", 0):
                Forklift(center);
                Pallet(At(2, -1));
                break;
            case ("blueprint", 1):
                Pallet(center);
                YardItem("AncientLargeCrate", At(-2, 0));
                break;
        }
    }
}
