using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare;

// Uses vanilla casket ownership, opening, save and drop rules. No second
// Fortified loot roll; only a separate equipment safe needs a local hack.
public sealed class Building_EWCache : Building_Casket, IHackable
{
    public bool WeaponSlot => def.defName == "DMS_EW_WeaponSlot";
    public override bool CanOpen => HasAnyContents && GetComp<CompHackable>()?.IsHacked != false;
    public override int OpenTicks => WeaponSlot ? 90 : 180;

    public override Graphic Graphic => WeaponSlot && !HasAnyContents
        ? GraphicDatabase.Get<Graphic_Multi>("Things/Building/LauncherCase/building_empty",
            ShaderDatabase.Cutout, def.graphicData.drawSize, Color.white)
        : base.Graphic;

    public void OnHacked(Pawn hacker) { }
    public void OnLockedOut(Pawn hacker) { }

    public override void Open()
    {
        if (CanOpen) base.Open();
    }

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
    {
        foreach (var option in base.GetFloatMenuOptions(selPawn)) yield return option;
        if (!WeaponSlot || !CanOpen || !selPawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
            || !selPawn.CanReach(this, PathEndMode.InteractionCell, Danger.Deadly)) yield break;
        var gun = ContainedThing;
        if (!gun.def.IsWeapon) yield break;
        if (selPawn.inventory != null && PawnUtility.CanPickUp(selPawn, gun.def) &&
            PawnUtility.GetMaxAllowedToPickUp(selPawn, gun.def) > 0 &&
            !MassUtility.WillBeOverEncumberedAfterPickingUp(selPawn, gun, 1))
            yield return Order(selPawn, gun, false);
        if (selPawn.equipment != null && !selPawn.WorkTagIsDisabled(WorkTags.Violent)
            && !selPawn.WorkTagIsDisabled(WorkTags.Shooting) && EquipmentUtility.CanEquip(gun, selPawn, out _)
            && (selPawn.equipment.Primary == null || !EquipmentUtility.AlreadyBondedToWeapon(selPawn.equipment.Primary, selPawn)))
            yield return Order(selPawn, gun, true);
    }

    private FloatMenuOption Order(Pawn pawn, Thing gun, bool equip)
    {
        string key = equip ? "DMS.EW.Cache.Equip" : "DMS.EW.Cache.Pack";
        return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(key.Translate(gun.Label), () =>
        {
            if (!CanOpen || gun != ContainedThing) return;
            var job = JobMaker.MakeJob(JobDefOf.Open, this);
            job.ignoreDesignations = true;
            if (!pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc)) return;
            // Only queue a normal job on the actual item. A failed pickup
            // leaves it at the opened case, including under carry-limit mods.
            var take = JobMaker.MakeJob(equip ? JobDefOf.Equip : JobDefOf.TakeInventory, gun);
            take.playerForced = true;
            take.count = 1;
            take.checkEncumbrance = !equip;
            if (!equip) take.takeInventoryDelay = 120;
            pawn.jobs.jobQueue.EnqueueFirst(take, JobTag.Misc);
        }, MenuOptionPriority.High), pawn, this);
    }
}
