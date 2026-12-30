using System.Collections.Generic;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Wraps a pre-built <see cref="EWInstallationSite"/> in an auto-accepted quest so players can review site mechanics in the Quests tab.</summary>
public sealed class QuestNode_Root_EWInstallation : QuestNode
{
    protected override bool TestRunInt(Slate slate)
    {
        return slate.Exists("site") && slate.Exists("timeoutTicks");
    }

    protected override void RunInt()
    {
        Quest quest = QuestGen.quest;
        Slate slate = QuestGen.slate;
        var site = slate.Get<EWInstallationSite>("site");
        var faction = slate.Get<Faction>("siteFaction");
        int timeoutTicks = slate.Get<int>("timeoutTicks");
        int challengeRating = slate.Get("challengeRating", 1);
        string expiredLabel = slate.Get<string>("expiredLabel");
        string expiredText = slate.Get<string>("expiredText");

        quest.challengeRating = challengeRating;
        if (faction != null)
        {
            // 1.7.5041 AddInvolvedFaction calls First() on the new quest's
            // empty parts list. Register the initial faction part directly.
            quest.AddPart(new QuestPart_InvolvedFactions { factions = { faction } });
        }

        string siteTag = QuestGen.GenerateNewTargetQuestTag("ewSite");
        QuestUtility.AddQuestTag(site, siteTag);
        string mapGeneratedSignal = siteTag + ".MapGenerated";
        string timeoutSignal = QuestGen.GenerateNewSignal("SiteTimeout");
        string noSiteSignal = QuestGen.GenerateNewSignal("SiteGone");

        QuestGen_Sites.SpawnWorldObject(quest, site);

        QuestGen_Delay.WorldObjectTimeout(
            quest,
            site,
            timeoutTicks,
            inSignalEnable: quest.InitiateSignal,
            inSignalDisable: mapGeneratedSignal,
            outSignalsCompleted: new List<string> { timeoutSignal },
            isQuestTimeout: true);

        if (!expiredLabel.NullOrEmpty() && !expiredText.NullOrEmpty())
        {
            QuestGen_Misc.Letter(
                quest,
                LetterDefOf.NeutralEvent,
                inSignal: timeoutSignal,
                label: expiredLabel,
                text: expiredText);
        }

        QuestGen_End.End(quest, QuestEndOutcome.Fail, inSignal: timeoutSignal, sendStandardLetter: false);

        var noSite = new QuestPart_NoWorldObject
        {
            inSignalEnable = quest.InitiateSignal,
            worldObject = site
        };
        noSite.outSignalsCompleted.Add(noSiteSignal);
        quest.AddPart(noSite);
        QuestGen_End.End(quest, QuestEndOutcome.Unknown, inSignal: noSiteSignal, sendStandardLetter: false);
    }
}
