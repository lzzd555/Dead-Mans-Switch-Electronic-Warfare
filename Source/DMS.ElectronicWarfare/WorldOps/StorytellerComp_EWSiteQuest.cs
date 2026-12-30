using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Fires only the site quest chosen by <see cref="StorytellerComp_EWSiteQuest"/>.</summary>
public sealed class IncidentWorker_EWSiteQuest : IncidentWorker_GiveQuest
{
    protected override bool CanFireNowSub(IncidentParms parms)
    {
        return parms.questScriptDef != null && base.CanFireNowSub(parms);
    }

    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        return parms.questScriptDef != null && base.TryExecuteWorker(parms);
    }
}

public sealed class StorytellerCompProperties_EWSiteQuest : StorytellerCompProperties_OnOffCycle
{
    [NoTranslate] public List<string> questDefNames = new();

    public StorytellerCompProperties_EWSiteQuest()
    {
        compClass = typeof(StorytellerComp_EWSiteQuest);
    }

    public override IEnumerable<string> ConfigErrors(StorytellerDef parentDef)
    {
        foreach (var error in base.ConfigErrors(parentDef))
            yield return error;
        if (questDefNames.NullOrEmpty())
            yield return "questDefNames must not be empty";
    }
}

/// <summary>Dedicated storyteller channel that boosts specific upstream site quests without touching raids or random pools.</summary>
public sealed class StorytellerComp_EWSiteQuest : StorytellerComp_OnOffCycle
{
    private StorytellerCompProperties_EWSiteQuest SiteProps => (StorytellerCompProperties_EWSiteQuest)props;

    public override IncidentParms GenerateParms(IncidentCategoryDef incCat, IIncidentTarget target)
    {
        IncidentParms parms = base.GenerateParms(incCat, target);
        parms.questScriptDef = ChooseSiteQuest(parms.points, target);
        return parms;
    }

    private QuestScriptDef ChooseSiteQuest(float points, IIncidentTarget target)
    {
        var candidates = new List<(QuestScriptDef quest, float weight)>();
        foreach (string name in SiteProps.questDefNames)
        {
            var quest = DefDatabase<QuestScriptDef>.GetNamedSilentFail(name);
            if (quest == null || !quest.CanRun(points, target))
                continue;
            float weight = NaturalRandomQuestChooser.GetNaturalRandomSelectionWeight(quest, points, target.StoryState);
            if (weight > 0f)
                candidates.Add((quest, weight));
        }
        return candidates.TryRandomElementByWeight(entry => entry.weight, out var chosen)
            ? chosen.quest
            : null;
    }
}
