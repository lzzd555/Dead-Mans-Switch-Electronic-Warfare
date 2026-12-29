using System;
using System.Collections.Generic;
using System.Linq;
using Fortified;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private readonly List<Building_Casket> sideCrates = new();

    private void Supply(List<Thing> payload)
    {
        if (hasVault) StockVault(payload);
        else
        {
            // Main and supplementary archives occupy separate rooms. Divide any
            // additional materials between the same boxes without losing stacks.
            var targets = Cells(plan.archives).ToList();
            for (int i = 0; i < targets.Count; i++)
            {
                var lot = payload.Where((_, index) => index % targets.Count == i).ToList();
                if (lot.Count > 0) StockCrate(targets[i], "DMS_CrateSmall_Parts", lot, rotation);
            }
        }
        payload.Clear();

        var site = (EWInstallationSite)map.Parent;
        if (site.supplies.NullOrEmpty()) site.supplies = EWStock.Prepare(siteKey, plan);
        var marks = Cells(plan.supplies).ToList();
        int n = 0;
        foreach (var batch in site.supplies)
        {
            if (n < marks.Count)
            {
                string name = batch.role switch
                {
                    "crew" => "DMS_CrateSmall_Ration",
                    "control" or "data" or "power" => "DMS_CrateSmall_Parts",
                    "workshop" when siteKey == "refit" => "DMS_CrateSmall_Prosthetic",
                    _ => "DMS_CrateSmall_Material"
                };
                sideCrates.Add(StockCrate(marks[n++], name, batch.items, rotation));
            }
            else PlaceArmament(batch);
        }
        site.supplies.Clear();
    }

    // Opening the existing interlock suffices for every cabinet in the vault.
    // The central pedestal only holds a named archive when one was rolled.
    private void StockVault(List<Thing> payload)
    {
        // One overflow safe for the larger gold reserves. Preserve the original
        // stacks rather than splitting a named or non-stackable objective.
        var firstGold = payload.Find(t => t.def == ThingDefOf.Gold);
        var stores = payload.GroupBy(t => t.def.defName switch
        {
            "DMS_ArchiveCasket" => ("ArchiveStand", 0, 0),
            "Gold" => ("GoldSafe", -2, t == firstGold ? 2 : 0),
            "Neutroamine" => ("ChemicalSafe", -2, -2),
            "ComponentTransmitter" or "ComponentControlChip" or "PulsarEmitterUnit" => ("RadioSafe", 2, 2),
            "AIPersonaCore" => ("CoreSafe", 2, -2),
            "Neurocomputer" or "ComponentFireControl" or "DMS_SyntheticEye" or "DMS_SyntheticArm" => ("PartsSafe", 2, 0),
            _ => ("DataSafe", 0, 3)
        });
        foreach (var group in stores)
        {
            var (type, x, z) = group.Key;
            var cell = vault.CenterCell + new IntVec3(x, 0, z).RotatedBy(rotation);
            StockCrate(cell, "DMS_EW_" + type, group, rotation.Opposite);
        }
    }

    private readonly HashSet<List<IntVec3>> armedRooms = new();
    private IntVec3 lastSlot = IntVec3.Invalid;

    private void PlaceArmament(EWStock lot)
    {
        string name = lot.role switch
        {
            "weapon" => "WeaponSlot", "armory" => "Armory",
            "heavy" => "HeavyRack", "gear" => "GearSafe",
            _ => throw new ArgumentException("Invalid cache role " + lot.role)
        };
        var def = ThingDef.Named("DMS_EW_" + name);
        var preferred = Cells(lot.role switch
        {
            "weapon" => plan.controlRooms, "heavy" => plan.workshops, _ => plan.stores
        }).ToHashSet();
        var posts = Cells(plan.posts).ToHashSet();
        bool Usable(IntVec3 c) => Free(c) && !clearance.Contains(c) && !streets.Contains(c) && !posts.Contains(c);

        // Adjacent single slots form a ready rack. Larger lockers go to
        // different rooms, with the whole face and access strip checked.
        foreach (var room in rooms.OrderByDescending(r => lot.role == "weapon" && r.Contains(lastSlot))
            .ThenBy(r => armedRooms.Contains(r)).ThenByDescending(r => r.Any(preferred.Contains))
            .ThenByDescending(r => r.Count))
        {
            var cells = room.ToHashSet();
            IEnumerable<IntVec3> options = room;
            if (lot.role == "weapon" && lastSlot.IsValid)
                options = room.OrderBy(c => c.DistanceToSquared(lastSlot));
            foreach (var c in options)
            {
                if (!Usable(c)) continue;
                foreach (var face in Rot4.AllRotations)
                {
                    var behind = face.FacingCell;
                    // Wall cases use the DMS north-facing attachment convention.
                    var rot = def.rotatable ? face : Rot4.North;
                    if (def.hasInteractionCell && rot != face) continue;
                    var bounds = GenAdj.OccupiedRect(c, rot, def.size);
                    if (!bounds.All(v => cells.Contains(v) && Usable(v) &&
                        (bounds.Contains(v + behind) || (v + behind).GetEdifice(map)?.def == ThingDefOf.Wall))) continue;
                    var access = def.hasInteractionCell ? ThingUtility.InteractionCellWhenAt(def, c, rot, map) : c - behind;
                    if (!cells.Contains(access) || !Usable(access) || bounds.Contains(access)) continue;
                    StockCrate(c, def.defName, lot.items, rot);
                    clearance.Add(access);
                    if (lot.role == "weapon") lastSlot = c;
                    armedRooms.Add(room);
                    return;
                }
            }
        }
        // An external mod may have occupied every candidate. Keep its roll
        // inside a real crate rather than aborting generation before the guards.
        Log.Warning($"[DMS-EW] No wall for {name} at {siteKey}; transferring the lot to a supply crate.");
        foreach (var item in lot.items)
            if (!sideCrates[0].GetDirectlyHeldThings().TryAddOrTransfer(item, false))
                throw new InvalidOperationException($"EW: failed to store {item}");
    }

    private Building_Casket StockCrate(IntVec3 cell, string name, IEnumerable<Thing> contents, Rot4 facing)
    {
        var crate = (Building_Casket)MakeBuilding(ThingDef.Named(name), faction);
        if (crate is Building_SurplusContainer surplus) surplus.initialized = true;
        var holder = crate.GetDirectlyHeldThings();
        foreach (var item in contents)
            if (!holder.TryAddOrTransfer(item, canMergeWithExistingStacks: false))
                throw new InvalidOperationException($"Failed to store {item} at {cell}");
        GenSpawn.Spawn(crate, cell, map, facing, WipeMode.VanishOrMoveAside);
        reserved.UnionWith(crate.OccupiedRect());
        var access = crate.InteractionCell;
        if (access.IsValid) clearance.Add(access);
        return crate;
    }

    // Put part of each site's actual stock on the shelves, not an additional
    // independent reward roll. Keep every container's original assortment.
    private void StockShelves()
    {
        var shelves = map.listerThings.ThingsOfDef(ThingDef.Named("Shelf"))
            .Where(t => indoor.Contains(t.Position)).SelectMany(t => t.OccupiedRect())
            .Where(c => c.GetFirstItem(map) == null).ToHashSet();
        foreach (var crate in sideCrates)
        {
            if (shelves.Count == 0) break;
            var nearby = shelves.OrderBy(c => c.DistanceToSquared(crate.Position)).Take(3).ToList();
            foreach (var stack in crate.GetDirectlyHeldThings().Where(t => t.stackCount >= 4).Take(3).ToList())
            {
                if (nearby.Count == 0) break;
                var dest = nearby[0];
                nearby.RemoveAt(0);
                shelves.Remove(dest);
                var item = stack.SplitOff(stack.stackCount / 2);
                GenSpawn.Spawn(item, dest, map);
                item.SetForbidden(true, false);
            }
        }
    }
}
