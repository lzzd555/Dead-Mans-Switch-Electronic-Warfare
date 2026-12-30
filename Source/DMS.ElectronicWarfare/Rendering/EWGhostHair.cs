using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using DMS.ElectronicWarfare.Comps;
using Fortified;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Rendering;

internal static class EWGhostHair
{
    internal const string Name = "DMS_Hair_Ghost_Universal";
    internal static readonly Color DefaultColor = new Color32(217, 182, 255, 255);

    internal static bool IsGhost(Pawn pawn) =>
        pawn?.def?.defName == CompEWStealthCloak.GhostDefName &&
        pawn.def.race.renderTree?.defName == "SynFA_DMS_Mech_GhostTree";

    internal static bool IsSynthroid(Pawn pawn) =>
        pawn is IHumanlikeMech && pawn.def.comps.Any(c => c.compClass?.FullName == "FacialAnimation.DrawFaceGraphicsComp");

    internal static bool IsUniversal(HairDef hair) =>
        hair.defName.StartsWith("DMS_Hair_", StringComparison.Ordinal) &&
        hair.defName.EndsWith("_Universal", StringComparison.Ordinal) &&
        hair.texPath.StartsWith("Things/SynthroidHair/", StringComparison.Ordinal);
}

// Change the result of the ideology lookup only inside the style picker. The
// age, gene, mutant and other checks run unchanged. Do not edit any ideology.
[HarmonyPatch(typeof(PawnStyleItemChooser), nameof(PawnStyleItemChooser.WantsToUseStyle))]
internal static class Patch_EWGhostHairChoice
{
    private static StyleItemFrequency FrequencyForPawn(StyleItemFrequency frequency, Pawn pawn, StyleItemDef item)
    {
        if (frequency != StyleItemFrequency.Never || item is not HairDef hair) return frequency;
        if ((hair.defName == EWGhostHair.Name && EWGhostHair.IsSynthroid(pawn)) ||
            (EWGhostHair.IsGhost(pawn) && EWGhostHair.IsUniversal(hair)))
            return StyleItemFrequency.Normal;
        return frequency;
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var getFrequency = AccessTools.Method(typeof(IdeoStyleTracker), nameof(IdeoStyleTracker.GetFrequency));
        var redirect = AccessTools.Method(typeof(Patch_EWGhostHairChoice), nameof(FrequencyForPawn));
        int matches = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(getFrequency)) continue;
            matches++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Call, redirect);
        }
        if (matches != 1) Log.Error($"[DMS-EW] Expected one styling frequency lookup, found {matches}.");
    }
}

// Styling and dyeing are separate vanilla jobs. Leave the original reachability,
// reservations, ingredient consumption and duration to JobGiver_DyeHair.
public sealed class JobGiver_EWGhostHairDye : JobGiver_DyeHair
{
    protected override Job TryGiveJob(Pawn pawn)
    {
        if (pawn.style?.nextHairColor == null || pawn.story == null ||
            (!EWGhostHair.IsGhost(pawn) && pawn.story.hairDef?.defName != EWGhostHair.Name))
            return null;
        return base.TryGiveJob(pawn);
    }
}
