using Fortified;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare;

public sealed class CompProperties_EWArchive : CompProperties_UseEffect
{
    public int points;
    public ResearchProjectDef project;
    public ThingDef replacement;

    public CompProperties_EWArchive()
    {
        compClass = typeof(CompUseEffect_EWArchive);
    }
}

public sealed class CompUseEffect_EWArchive : CompUseEffect
{
    private CompProperties_EWArchive Archive => (CompProperties_EWArchive)props;
    private float Credit => Mathf.Clamp(Archive.project.Cost - Archive.project.ProgressReal, 0f, Archive.points);

    public override AcceptanceReport CanBeUsedBy(Pawn p)
    {
        if (!Archive.project.IsFinished && !Archive.project.PrerequisitesCompleted)
        {
            return "DMS.EW.ArchiveRequires".Translate(Archive.project.LabelCap);
        }
        return base.CanBeUsedBy(p);
    }

    public override string CompInspectStringExtra()
    {
        if (Archive.project.IsFinished)
        {
            return "DMS.EW.ArchiveExchange".Translate(Archive.replacement.LabelCap);
        }
        return "DMS.EW.ArchivePoints".Translate(Archive.project.LabelCap, Credit.ToString("0.##"));
    }

    public override TaggedString ConfirmMessage(Pawn p) => CompInspectStringExtra();

    public override void DoEffect(Pawn usedBy)
    {
        if (!usedBy.Spawned || parent.Destroyed || !CanBeUsedBy(usedBy)) return;
        var project = Archive.project;
        if (project.IsFinished)
        {
            Thing replacement = ThingMaker.MakeThing(Archive.replacement);
            if (!GenPlace.TryPlaceThing(replacement, usedBy.Position, usedBy.Map, ThingPlaceMode.Near))
            {
                Messages.Message("DMS.EW.ArchiveFailed".Translate(), usedBy, MessageTypeDefOf.RejectInput, false);
                return;
            }
        }
        else
        {
            float credit = Credit;
            if (ResearchDiscoveryUtility.IsUndiscovered(project))
            {
                ResearchDiscoveryUtility.ForceDiscover(project);
            }
            if (ResearchDiscoveryUtility.IsUndiscovered(project) || credit <= 0f
                || !KnowledgeUtility.AddProgressTo(project, credit, usedBy))
            {
                Messages.Message("DMS.EW.ArchiveFailed".Translate(), usedBy, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Messages.Message("DMS.EW.ArchiveApplied".Translate(project.LabelCap, credit.ToString("0.##")),
                usedBy, MessageTypeDefOf.PositiveEvent, false);
        }
        // Never use CompUseEffectDestroySelf: a failed prerequisite or grant keeps the file.
        parent.SplitOff(1).Destroy();
    }
}
