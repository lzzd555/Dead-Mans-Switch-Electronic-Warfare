using System;
using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Scenario;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>One world clock shared by all storytellers and all player homes.</summary>
public sealed class EWSiteSchedule : GameComponent
{
    public const string StorytellerName = "DMS_EW_GhostStoryteller";
    public const string SitePrefix = "DMS_EW_Site_";
    public const string QuestScriptName = "DMS_EW_InstallationQuest";

    // Probabilities mirror Tools/SimulateGhostStoryteller.py; site troop strength
    // is fixed by the map generator and never fed back into this curve.
    private static readonly string[][] Groups =
    {
        new[] { "relay", "transfer", "archives" }, new[] { "dispatch" },
        new[] { "refit" }, new[] { "array" }, new[] { "range" },
        new[] { "compute", "blueprint" }, new[] { "vault" }
    };
    private static int Tier(string key) => Array.FindIndex(Groups, keys => Array.IndexOf(keys, key) >= 0);
    internal static int ChallengeRating(string key) => Rating(Tier(key));
    private static int Rating(int tier) => tier <= 1 ? 1 : tier <= 4 ? 2 : 3;


    private static readonly int[] Points = { 2000, 4000, 7000, 11000, 15000, 20000, 20000 };
    private static readonly int[] Breakpoints = { 500, 1500, 3000, 4500, 6000, 8000, 10000 };
    private static readonly int[,] Curve =
    {
        { 80, 20,  0,  0,  0,  0, 0 },
        { 45, 25, 30,  0,  0,  0, 0 },
        { 30, 20, 30, 20,  0,  0, 0 },
        { 20, 15, 25, 25, 15,  0, 0 },
        { 15, 15, 20, 20, 15, 15, 0 },
        { 10, 10, 15, 20, 20, 22, 3 },
        { 10, 10, 15, 15, 15, 30, 5 }
    };

    private int nextTick = -1;
    private int lastHome = -1;
    private int discoveries;
    private string previous;
    private int withoutArchive;
    private bool hadGhost;
    private bool offeredRefit;
    private int vaultAfter;

    public EWSiteSchedule(Game game) { }

    private static bool GhostMode => Find.Storyteller?.def?.defName == StorytellerName;

    private static int Interval() => (GhostMode ? Rand.RangeInclusive(5, 8) : Rand.RangeInclusive(12, 18)) * GenDate.TicksPerDay;

    public override void StartedNewGame()
    {
        // Day 1 starts at tick zero. The temporary Left Behind base is excluded
        // separately, so the clock can run while the expedition is on the road.
        nextTick = (GhostMode ? 4 : 9) * GenDate.TicksPerDay;
    }

    public override void LoadedGame()
    {
        if (nextTick < 0)
            nextTick = Find.TickManager.TicksGame + Interval();
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref nextTick, "nextTick", -1);
        Scribe_Values.Look(ref lastHome, "lastHome", -1);
        Scribe_Values.Look(ref discoveries, "discoveries");
        Scribe_Values.Look(ref previous, "previous");
        Scribe_Values.Look(ref withoutArchive, "withoutArchive");
        Scribe_Values.Look(ref hadGhost, "hadGhost");
        Scribe_Values.Look(ref offeredRefit, "offeredRefit");
        Scribe_Values.Look(ref vaultAfter, "vaultAfter");
    }

    internal static bool IsPlayerGhost(Pawn pawn)
    {
        return pawn?.def.defName == EWLeftBehindUtility.GhostKindDefName
            && !pawn.Dead && pawn.Faction == Faction.OfPlayer;
    }

    public override void GameComponentTick()
    {
        int now = Find.TickManager.TicksGame;
        if (now % 2500 != 0 || Find.Storyteller == null || Find.Storyteller.def.tutorialMode)
            return;
        if (!hadGhost)
            hadGhost = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.Any(IsPlayerGhost);
        if (nextTick < 0)
            nextTick = now + Interval();
        CheckOpportunity(now);
    }

    private void CheckOpportunity(int now)
    {
        if (now < nextTick)
            return;
        // Exactly one pending opportunity. Never catch up in a burst.
        nextTick = now + GenDate.TicksPerDay;
        TryDiscover(null);
    }

    private static bool IsEligibleHome(Map home)
    {
        return home.IsPlayerHome && home.Parent is not Site && home.Tile.Valid && home.Tile.LayerDef == PlanetLayerDefOf.Surface
            && home.generatorDef?.defName != "DMS_EW_MapGenerator_LeftBehind";
    }

    private static bool CanPlace(PlanetTile tile)
    {
        return !Find.WorldObjects.AnyWorldObjectAt(tile)
            && (!ModsConfig.OdysseyActive || Find.World.landmarks[tile] == null)
            && !Find.WorldGrid[tile].WaterCovered && TileFinder.IsValidTileForNewSettlement(tile);
    }

    private bool TryDiscover(string forced, bool debugPlacement = false)
    {
        var active = new HashSet<string>();
        int count = 0;
        foreach (var site in Find.WorldObjects.Sites)
        {
            if (site is EWInstallationSite { debugPlaced: false } && !site.Destroyed && site.parts.Count > 0)
            {
                count++;
                string name = site.MainSitePartDef.defName;
                if (name.StartsWith(SitePrefix, StringComparison.Ordinal))
                    active.Add(name.Substring(SitePrefix.Length));
            }
        }
        if (forced == null && count >= (GhostMode ? 4 : 2))
            return false;

        var legacy = DefDatabase<FactionDef>.GetNamedSilentFail(EWLeftBehindUtility.LegacyFactionDefName);
        var faction = legacy == null ? null : Find.FactionManager.FirstFactionOfDef(legacy);
        if (faction == null || faction.defeated || !faction.HostileTo(Faction.OfPlayer))
            return false;

        // Rotate by stable map ID. Never pick an arbitrary caravan, orbit map or
        // an impassable fallback tile on the other side of a mountain range.
        IEnumerable<Map> origins = Find.Maps.Where(IsEligibleHome)
            .OrderBy(m => m.uniqueID <= lastHome).ThenBy(m => m.uniqueID);
        if (debugPlacement && Find.CurrentMap is { } current && current.Tile.Valid &&
            current.Tile.LayerDef == PlanetLayerDefOf.Surface && !IsEligibleHome(current))
            origins = origins.Append(current);
        foreach (Map home in origins)
        {
            if (!TileFinder.TryFindPassableTileWithTraversalDistance(home.Tile, 3, 15, out var tile,
                    CanPlace, tileFinderMode: TileFinderMode.Near))
                continue;

            int distance = Find.WorldGrid.TraversalDistanceBetween(home.Tile, tile, passImpassable: false, maxDist: 15);
            if (distance < 3 || distance > 15)
                continue;
            float threat = debugPlacement ? 0f : StorytellerUtility.DefaultThreatPointsNow(home);
            string key = forced ?? Choose(threat, active);
            if (key == null)
                return false;
            var def = DefDatabase<SitePartDef>.GetNamedSilentFail(SitePrefix + key);
            var worldDef = DefDatabase<WorldObjectDef>.GetNamedSilentFail("DMS_EW_Installation");
            if (def == null || worldDef == null)
                return false;

            int tier = Tier(key);
            var installation = (EWInstallationSite)SiteMaker.MakeSite(def, tile, faction,
                ifHostileThenMustRemainHostile: false, threatPoints: Points[tier], worldObjectDef: worldDef);

            EWInstallationLoot.Prepare(key, installation.coreLoot, debugPlacement);
            if (installation.coreLoot.Count == 0)
                return false;
            var plan = DefDatabase<EWLayoutDef>.GetNamed("DMS_EW_Plan_" + key);
            installation.supplies = EWStock.Prepare(key, plan);

            int days = GhostMode ? Rand.RangeInclusive(15, 25) : Rand.RangeInclusive(12, 20);
            installation.debugPlaced = debugPlacement;
            var body = DiscoveryReport(def, plan, home.Parent.LabelCap, distance, days);
            var questDef = DefDatabase<QuestScriptDef>.GetNamedSilentFail(QuestScriptName);
            if (questDef != null)
            {
                var slate = new Slate();
                slate.Set("points", (float)Points[tier]);
                slate.Set("site", installation);
                slate.Set("siteFaction", faction);
                slate.Set("timeoutTicks", days * GenDate.TicksPerDay);
                slate.Set("challengeRating", Rating(tier));
                slate.Set("expiredLabel", (string)"DMS.EW.Site.ExpiredLabel".Translate(def.LabelCap));
                slate.Set("expiredText", (string)"DMS.EW.Site.ExpiredText".Translate(def.LabelCap));
                Quest quest = QuestGen.Generate(questDef, slate);
                quest.name = "DMS.EW.Site.QuestName".Translate(def.LabelCap);
                quest.description = body;
                Find.QuestManager.Add(quest);
                // Forced discoveries send the same letter without advancing the natural schedule.
                if (forced == null)
                {
                    int now = Find.TickManager.TicksGame;
                    if (key == "vault")
                        vaultAfter = now + 90 * GenDate.TicksPerDay;
                    if (key == "refit")
                        offeredRefit = true;
                    lastHome = home.uniqueID;
                    discoveries++;
                    previous = key;
                    withoutArchive = tier <= 1 ? 0 : withoutArchive + 1;
                    nextTick = now + Interval();
                }
                QuestUtility.SendLetterQuestAvailable(quest);
            }
            else
            {
                if (GhostMode)
                    body = GhostReports.Annotate(body, key);
                installation.GetComponent<TimeoutComp>().StartTimeout(days * GenDate.TicksPerDay);
                Find.WorldObjects.Add(installation);
                // Forced discoveries send the same letter without advancing the natural schedule.
                if (forced == null)
                {
                    int now = Find.TickManager.TicksGame;
                    if (key == "vault")
                        vaultAfter = now + 90 * GenDate.TicksPerDay;
                    if (key == "refit")
                        offeredRefit = true;
                    lastHome = home.uniqueID;
                    discoveries++;
                    previous = key;
                    withoutArchive = tier <= 1 ? 0 : withoutArchive + 1;
                    nextTick = now + Interval();
                }
                TaggedString label = "DMS.EW.Site.Discovered".Translate(def.LabelCap);
                Find.LetterStack.ReceiveLetter(label, body, LetterDefOf.NeutralEvent, installation);
            }
            if (Prefs.DevMode)
                Log.Message($"[DMS-EW] Site {key} near {home.uniqueID}, threat={threat}, distance={distance}, {days}d, forced={forced != null}");
            return true;
        }
        return false;
    }

    private static TaggedString DiscoveryReport(SitePartDef def, EWLayoutDef plan, TaggedString origin, int distance, int days)
    {
        var sections = new List<string>();
        if (!def.description.NullOrEmpty())
            sections.Add(def.description);
        sections.Add("DMS.EW.Site.Report".Translate(origin, distance, days, plan.points));
        var rules = new List<string>
        {
            "DMS.EW.Site.RulesHeader".Translate(),
            "- " + "DMS.EW.Site.RulesBase".Translate()
        };
        if (ChallengeRating(def.defName.Substring(SitePrefix.Length)) >= 2)
            rules.Add("- " + "DMS.EW.Site.RulesAlarm".Translate());
        if (!plan.scanners.NullOrEmpty())
            rules.Add("- " + "DMS.EW.Site.RulesScanner".Translate());
        int terminals = EWLayoutDef.Parse(plan.terminals).Count();
        if (terminals > 0)
        {
            string key = !plan.realityAnchors.NullOrEmpty() ? "DMS.EW.Site.LockAnchored" : "DMS.EW.Site.Lock";
            rules.Add("- " + key.Translate(terminals));
        }
        sections.Add(string.Join("\n", rules));
        return string.Join("\n\n", sections);
    }

    private static bool IsTop(string key) => key == "compute" || key == "blueprint" || key == "vault";

    private static float Weight(float points, int column)
    {
        int i = 1;
        while (i < Breakpoints.Length - 1 && points > Breakpoints[i])
            i++;
        float t = Math.Clamp((points - Breakpoints[i - 1]) / (Breakpoints[i] - Breakpoints[i - 1]), 0f, 1f);
        return Curve[i - 1, column] + t * (Curve[i, column] - Curve[i - 1, column]);
    }

    private string Choose(float threat, HashSet<string> active)
    {
        bool ready = hadGhost || DefDatabase<ResearchProjectDef>.GetNamedSilentFail("DMS_EW_GhostProject")?.IsFinished == true;
        if (!ready && (discoveries < 3 || withoutArchive >= 2))
            threat = 0;
        bool Available(string k) => k != previous && !active.Contains(k)
            && DefDatabase<SitePartDef>.GetNamedSilentFail(SitePrefix + k) != null;
        if (ready && !hadGhost && !offeredRefit && Available("refit"))
            return "refit";

        bool allowTop = !IsTop(previous);
        float rare = Weight(threat, 6);
        if (allowTop && rare > 0f && Find.TickManager.TicksGame >= vaultAfter && Available("vault")
            && EWInstallationLoot.CanOfferVault && Rand.Value < rare / 100f)
            return "vault";

        var candidates = new List<(string[] sites, float weight)>();
        for (int i = 0; i < Groups.Length - 1; i++)
        {
            if (i == 5 && !allowTop)
                continue;
            float weight = !ready && discoveries == 0 ? (i == 0 ? 100f : 0f) : Weight(threat, i);
            if (weight <= 0f)
                continue;
            string[] valid = Groups[i].Where(Available).ToArray();
            if (valid.Length > 0)
                candidates.Add((valid, weight));
        }
        return candidates.Count > 0 ? candidates.RandomElementByWeight(entry => entry.weight).sites.RandomElement() : null;
    }

    [DebugAction("DMS-EW", "EW installations / 生成渗透据点", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> DebugInstallations()
    {
        var actions = new List<DebugActionNode>();
        foreach (string key in Groups.SelectMany(x => x))
        {
            SitePartDef def = DefDatabase<SitePartDef>.GetNamedSilentFail(SitePrefix + key);
            if (def == null)
                continue;
            actions.Add(new DebugActionNode(def.LabelCap, action: () =>
            {
                if (!Current.Game.GetComponent<EWSiteSchedule>().TryDiscover(key))
                    Messages.Message("DMS.EW.Site.NoLocation".Translate(), MessageTypeDefOf.RejectInput, false);
            }));
        }
        return actions;
    }

    // Top-level actions so the dev menu can filter by the localized site name or point budget.
    [DebugActionYielder]
    private static IEnumerable<DebugActionNode> DebugSiteMarkers()
    {
        for (int i = 0; i < Groups.Length; i++)
        {
            int points = Points[i];
            foreach (string key in Groups[i])
            {
                var def = DefDatabase<SitePartDef>.GetNamedSilentFail(SitePrefix + key);
                if (def == null) continue;
                yield return new DebugActionNode("EW place site " + key, action: () => DiscoverDebugSite(key))
                {
                    category = "DMS-EW",
                    labelGetter = () => "DMS.EW.Site.Place".Translate(def.LabelCap, points.ToString()),
                    visibilityGetter = () => Current.ProgramState == ProgramState.Playing,
                    displayPriority = 10 - i
                };
            }
        }
    }

    private static void DiscoverDebugSite(string key)
    {
        if (!Prefs.DevMode || Current.ProgramState != ProgramState.Playing) return;
        if (!Current.Game.GetComponent<EWSiteSchedule>().TryDiscover(key, debugPlacement: true))
            Messages.Message("DMS.EW.Site.NoLocation".Translate(), MessageTypeDefOf.RejectInput, false);
    }

    [DebugAction("DMS-EW", "EW return home / 返回家园", allowedGameStates = AllowedGameStates.Playing)]
    private static void DebugReturnHome()
    {
        var home = Find.AnyPlayerHomeMap;
        if (home == null)
        {
            Messages.Message("DMS.EW.Site.NoHome".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }
        CameraJumper.TryJump(new GlobalTargetInfo(home.Center, home), CameraJumper.MovementMode.Cut);
    }
}
