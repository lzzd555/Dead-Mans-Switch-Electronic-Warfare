using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

// SynFA 1.0.2 shares Synthetic_BrowNormal between races, including old aliases.
// Use Ghost's graphic only while FA builds its nodes. Never edit the shared
// def, the face pool, or the face name serialized by the pawn's controller.
[HarmonyPatch]
internal static class Patch_EWGhostBrows
{
    private static Type browController;
    private static PropertyInfo faceType;
    private static MethodInfo initialize;

    private static bool Prepare()
    {
        if (AccessTools.TypeByName("DMS_SynFA_Compat.SynFaFacePoolRegistry") == null) return false;
        browController = AccessTools.TypeByName("FacialAnimation.BrowControllerComp");
        faceType = browController?.GetProperty("FaceType");
        initialize = browController?.GetMethod("InitializeIfNeed", Type.EmptyTypes);
        return faceType is { CanRead: true, CanWrite: true } && initialize != null && TargetMethod() != null;
    }

    private static MethodBase TargetMethod() =>
        AccessTools.TypeByName("FacialAnimation.DrawFaceGraphicsComp")?.GetMethod(nameof(ThingComp.CompRenderNodes));

    private static void Prefix(ThingComp __instance, out (ThingComp controller, Def original) __state)
    {
        __state = default;
        if (__instance.parent is not Pawn pawn || pawn.def.defName != "DMS_Mech_Ghost") return;
        var custom = GenDefDatabase.GetDefSilentFail(faceType.PropertyType, "DMS_EW_Ghost_BrowNormal");
        if (custom == null) return;
        foreach (ThingComp comp in pawn.AllComps)
        {
            if (!browController.IsInstanceOfType(comp)) continue;
            initialize.Invoke(comp, null);
            if (faceType.GetValue(comp) is Def { defName: "Synthetic_BrowNormal" } original)
            {
                __state = (comp, original);
                faceType.SetValue(comp, custom);
            }
            return;
        }
    }

    private static void Finalizer((ThingComp controller, Def original) __state)
    {
        if (__state.controller != null) faceType.SetValue(__state.controller, __state.original);
    }
}
