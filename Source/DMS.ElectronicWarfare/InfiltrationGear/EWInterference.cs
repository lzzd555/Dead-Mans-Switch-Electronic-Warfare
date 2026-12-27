using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

[DefOf]
public static class EWInterference
{
    public static HediffDef DMS_EW_InterferenceModule;
    public static HediffDef DMS_EW_InterferenceImplant;

    static EWInterference()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(EWInterference));
    }

    public static bool Installed(Pawn pawn)
    {
        var health = pawn?.health?.hediffSet;
        return health != null && health.HasHediff(pawn.RaceProps.IsMechanoid
            ? DMS_EW_InterferenceModule : DMS_EW_InterferenceImplant);
    }
}

// The vanilla recipe excludes replacement brains. Allow only our synthetic brain
// as an exception, keeping the original compatibility checks for other implants.
public sealed class Recipe_InstallEWInterference : Recipe_InstallImplant
{
    public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
    {
        if (!pawn.RaceProps.Humanlike || pawn.RaceProps.IsMechanoid || EWInterference.Installed(pawn))
        {
            yield break;
        }
        foreach (var part in base.GetPartsToApplyOn(pawn, recipe))
        {
            yield return part;
            yield break;
        }
        var set = pawn.health.hediffSet;
        var brain = set.GetBrain();
        if (brain == null || brain.def.defName != "Brain" || set.PartIsMissing(brain))
        {
            yield break;
        }
        bool synthetic = false;
        foreach (var h in set.hediffs)
        {
            if (h.Part != brain) continue;
            if (h.def.defName == "DMS_EW_BiosyntheticBrain") synthetic = true;
            else if (!recipe.CompatibleWithHediff(h.def)) yield break;
        }
        if (synthetic) yield return brain;
    }
}
