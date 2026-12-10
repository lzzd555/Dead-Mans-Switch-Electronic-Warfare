using Fortified;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

[HarmonyPatch(typeof(HumanlikeMechUtility), nameof(HumanlikeMechUtility.GetHeadGraphic))]
public static class Patch_NARTexGhostHead
{
    private const string GhostDefName = "DMS_Mech_Ghost";
    private const string NARTexPackageId = "DanielLBY.DeadManSwitch.SynNARTex";
    private const string CompatHeadPath = "Things/Synthroid/Ghost/NARTex/head";
    private static Graphic compatGraphic;

    public static void Postfix(Pawn pawn, ref Graphic __result)
    {
        if (pawn?.def.defName != GhostDefName || !ModsConfig.IsActive(NARTexPackageId))
        {
            return;
        }

        __result = compatGraphic ??= GraphicDatabase.Get<Graphic_Multi>(
            CompatHeadPath,
            ShaderDatabase.Cutout,
            pawn.def.GetModExtension<HumanlikeMechExtension>()?.headGraphic.drawSize ?? Vector2.one,
            Color.white,
            Color.white,
            null);
    }
}
