using System;
using Fortified;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

[StaticConstructorOnStartup]
[HarmonyPatch(typeof(HumanlikeMechUtility), nameof(HumanlikeMechUtility.GetHeadGraphic))]
public static class Patch_NARTexGhostHead
{
    private const string GhostDefName = "DMS_Mech_Ghost";
    private const string NARTexPackageId = "DanielLBY.DeadManSwitch.SynNARTex";
    private const string SynFAPackageId = "DanielLBY.DeadManSwitch.Syn.FA";
    private const string SynFAMarkerDefName = "SynFA_Alias_DMS_Mech_Ghost";
    private const string SynFARenderTreeDefName = "SynFA_DMS_Mech_GhostTree";
    private const string EmptyHeadPath = "Things/Pawn/Synthroid/HeadEmpty/Empty";
    private const string LegacyEmptyHeadPath = "Things/Pawn/Maiden/HeadEmpty/Empty";
    private const string CompatHeadPath = "Things/Synthroid/Ghost/NARTex/head";
    private static Type synFaMarkerType;
    private static Graphic transparentGraphic;
    private static Graphic compatGraphic;

    public static void Postfix(Pawn pawn, ref Graphic __result)
    {
        if (pawn?.def.defName != GhostDefName)
        {
            return;
        }

        var drawSize = pawn.def.GetModExtension<HumanlikeMechExtension>()?.headGraphic.drawSize
            ?? Vector2.one;
        if (ModsConfig.IsActive(SynFAPackageId) && SynFAAliasReady(pawn))
        {
            __result = transparentGraphic ??= GraphicDatabase.Get<Graphic_Multi>(
                ContentFinder<Texture2D>.Get(EmptyHeadPath + "_south", false) != null
                    ? EmptyHeadPath : LegacyEmptyHeadPath,
                ShaderDatabase.Cutout,
                drawSize,
                Color.white,
                Color.white,
                null);
            return;
        }
        if (!ModsConfig.IsActive(NARTexPackageId))
        {
            return;
        }

        __result = compatGraphic ??= GraphicDatabase.Get<Graphic_Multi>(
            CompatHeadPath,
            ShaderDatabase.Cutout,
            drawSize,
            Color.white,
            Color.white,
            null);
    }

    private static bool SynFAAliasReady(Pawn pawn)
    {
        synFaMarkerType ??= AccessTools.TypeByName("DMS_SynFA_Compat.SynFaDetectedRaceDef");
        return synFaMarkerType != null
            && GenDefDatabase.GetDefSilentFail(synFaMarkerType, SynFAMarkerDefName) != null
            && pawn.def.race.renderTree?.defName == SynFARenderTreeDefName;
    }
}
