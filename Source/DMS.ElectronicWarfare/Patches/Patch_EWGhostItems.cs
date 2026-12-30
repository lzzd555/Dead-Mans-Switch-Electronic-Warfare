using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DMS.ElectronicWarfare.Colonist;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Patches;

// Keep vanilla's PickUpItem provider, slider, drug policy, path and mass checks.
// At home an item without an orderedTakeGroup fails both eligibility and count.
[HarmonyPatch(typeof(PawnUtility))]
internal static class Patch_EWGhostHomePickup
{
    private static bool CanTake(Pawn pawn, ThingDef item) =>
        item is { category: ThingCategory.Item, orderedTakeGroup: null } && item.EverHaulable &&
        CompEWIndependentAgent.IsPlayerGhost(pawn) && GameComponent_EWColonistParity.IsParityPawn(pawn) &&
        pawn.inventory != null && pawn.Map?.IsPlayerHome == true &&
        ModLister.GetActiveModWithIdentifier("ceteam.combatextended", ignorePostfix: true) == null;

    [HarmonyPostfix]
    [HarmonyPatch(nameof(PawnUtility.CanPickUp), new[] { typeof(Pawn), typeof(ThingDef) })]
    private static void AllowAtHome(Pawn __0, ThingDef __1, ref bool __result)
    {
        if (!__result && CanTake(__0, __1)) __result = true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(PawnUtility.GetMaxAllowedToPickUp), new[] { typeof(Pawn), typeof(ThingDef) })]
    private static void AllowStack(Pawn __0, ThingDef __1, ref int __result)
    {
        if (__result == 0 && CanTake(__0, __1)) __result = int.MaxValue;
    }
}

// JobDriver_UseItem rechecks this method while working and at completion.
// Extend only the organic-user test. Returning true from CanBeUsedBy itself
// would also skip reachability, reservations and every item's own conditions.
[HarmonyPatch(typeof(CompUsable), nameof(CompUsable.CanBeUsedBy),
    new[] { typeof(Pawn), typeof(bool), typeof(bool) })]
internal static class Patch_EWGhostItemUse
{
    private static bool AllowItemUser(bool allowed, CompUsable comp, Pawn pawn) =>
        allowed || (comp.parent?.def?.category == ThingCategory.Item &&
            CompEWIndependentAgent.IsPlayerGhost(pawn) && GameComponent_EWColonistParity.IsParityPawn(pawn));

    [HarmonyAfter("Fortified")]
    [HarmonyPriority(Priority.Last)]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var flesh = AccessTools.PropertyGetter(typeof(RaceProperties), nameof(RaceProperties.IsFlesh));
        var fortified = typeof(Fortified.CompMinifyToInventory).Assembly
            .GetType("Fortified.Patch_CompUsable_CanBeUsedBy")?
            .GetMethod("IsFleshOrDeployableUser", BindingFlags.NonPublic | BindingFlags.Static,
                new[] { typeof(RaceProperties), typeof(CompUsable), typeof(Pawn) });
        var allow = AccessTools.Method(typeof(Patch_EWGhostItemUse), nameof(AllowItemUser));
        bool found = false;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            // Fortified replaces the getter with a predicate for deployables.
            // Leave its result on the stack so both paths keep their original permissions.
            if (found || (!instruction.Calls(flesh) && !(fortified != null && instruction.Calls(fortified))))
                continue;
            found = true;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Call, allow);
        }
        if (!found) Log.Error("[DMS-EW] CompUsable.CanBeUsedBy: no vanilla or Fortified user check found.");
    }
}

// Fortified supports self-installation but still asks vanilla to force the
// recipient to wait. For a self-target the installer only needs to stop moving.
[HarmonyPatch(typeof(Fortified.JobDriver_ApplyModification), "MakeNewToils")]
internal static class Patch_EWGhostSelfInstall
{
    private static void Postfix(Fortified.JobDriver_ApplyModification __instance, ref IEnumerable<Toil> __result)
    {
        var pawn = __instance.pawn;
        if (CompEWIndependentAgent.IsPlayerGhost(pawn) && __instance.job.targetA.Thing == pawn)
            __result = SelfInstall(__result, pawn);
    }

    private static IEnumerable<Toil> SelfInstall(IEnumerable<Toil> steps, Pawn pawn)
    {
        foreach (var step in steps)
        {
            // Keep the original duration, effect, progress bar and failure checks.
            if (step.debugName == nameof(Toils_General.WaitWith) &&
                step.initAction?.Method.DeclaringType?.DeclaringType == typeof(Toils_General))
                step.initAction = pawn.pather.StopDead;
            yield return step;
        }
    }
}
