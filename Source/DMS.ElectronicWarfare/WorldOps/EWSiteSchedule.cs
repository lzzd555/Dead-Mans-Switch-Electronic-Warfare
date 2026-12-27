using System;
using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Scenario;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>One world clock shared by all storytellers and all player homes.</summary>
public sealed class EWSiteSchedule : GameComponent
{
    public const string StorytellerName = "DMS_EW_GhostStoryteller";
    public const string SitePrefix = "DMS_EW_Site_";

    // Probabilities mirror Tools/SimulateGhostStoryteller.py; site troop strength
    // is fixed by the map generator and never fed back into this curve.
    private static readonly string[][] Groups =
    {
        new[] { "relay", "transfer", "archives" }, new[] { "dispatch" },
        new[] { "refit" }, new[] { "array" }, new[] { "range" },
        new[] { "compute", "blueprint" }, new[] { "vault" }
    };
    private static readonly int[] Points = { 2000, 4000, 7000, 11000, 15000, 20000, 20000 };
    private static readonly int[] Gates = { 0, 0, 2, 2, 3, 3, 3 };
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

    private bool TryDiscover(string forced) => TryPlaceSite(forced, false, out _);

    private bool TryPlaceSite(string forced, bool preview, out EWInstallationSite created)
    {
        created = null;
        var active = new HashSet<string>();
        int count = 0;
        foreach (var site in Find.WorldObjects.Sites)
        {
            if (site is EWInstallationSite { debugPreview: false } && !site.Destroyed && site.parts.Count > 0)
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
        if (preview && Find.CurrentMap is { } current && current.Tile.Valid &&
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
            float threat = preview ? 0f : StorytellerUtility.DefaultThreatPointsNow(home);
            string key = forced ?? Choose(threat, active);
            if (key == null)
                return false;
            var def = DefDatabase<SitePartDef>.GetNamedSilentFail(SitePrefix + key);
            var worldDef = DefDatabase<WorldObjectDef>.GetNamedSilentFail("DMS_EW_Installation");
            if (def == null || worldDef == null)
                return false;

            int tier = Array.FindIndex(Groups, keys => Array.IndexOf(keys, key) >= 0);
            var installation = (EWInstallationSite)SiteMaker.MakeSite(def, tile, faction,
                ifHostileThenMustRemainHostile: false, threatPoints: Points[tier], worldObjectDef: worldDef);

            EWInstallationLoot.Prepare(key, installation.coreLoot, preview);
            if (installation.coreLoot.Count == 0)
                return false;

            int days = GhostMode ? Rand.RangeInclusive(15, 25) : Rand.RangeInclusive(12, 20);
            installation.GetComponent<TimeoutComp>().StartTimeout(days * GenDate.TicksPerDay);
            installation.debugPreview = preview;
            Find.WorldObjects.Add(installation);
            created = installation;
            // Direct previews never consume a scheduled opportunity or a line of dialogue.
            if (preview) return true;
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
            TaggedString body = "DMS.EW.Site.Report".Translate(home.Parent.LabelCap, distance, days,
                Points[tier], Gates[tier], Manifest(installation.coreLoot));
            if (Gates[tier] > 0)
                body += "\n\n" + "DMS.EW.Site.Lock".Translate();
            if (GhostMode)
                body = GhostReports.Annotate(body, key);
            Find.LetterStack.ReceiveLetter(label, body, LetterDefOf.NeutralEvent, installation);
            if (Prefs.DevMode)
                Log.Message($"[DMS-EW] Site {key} near {home.uniqueID}, threat={threat}, distance={distance}, {days}d, forced={forced != null}");
            return true;
        }
        return false;
    }

    // Use the real roll, including substitutions, but hide the technology in a
    // named casket and the identity of individual research projects.
    private static string Manifest(IEnumerable<Thing> loot)
    {
        return loot.GroupBy(item => item.def.defName.StartsWith("Techprint_", StringComparison.Ordinal)
                ? "DMS.EW.Site.Techprint".Translate().Resolve()
                : item.def.label)
            .Select(group => group.Key + " × " + group.Sum(item => item.stackCount))
            .ToCommaList();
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
    private static IEnumerable<DebugActionNode> DebugOpenSites()
    {
        for (int i = 0; i < Groups.Length; i++)
        {
            int points = Points[i];
            foreach (string key in Groups[i])
            {
                var def = DefDatabase<SitePartDef>.GetNamedSilentFail(SitePrefix + key);
                if (def == null) continue;
                // Queue after the menu closes. A nonempty loading label waits for a
                // repaint, which never arrives in a headless developer session.
                yield return new DebugActionNode("EW open " + key, action: () =>
                    LongEventHandler.QueueLongEvent(() => OpenPreview(key), null, false, null))
                {
                    category = "DMS-EW",
                    labelGetter = () => "DMS.EW.Site.Open".Translate(def.LabelCap, points.ToString()),
                    visibilityGetter = () => Current.ProgramState == ProgramState.Playing,
                    displayPriority = 10 - i
                };
            }
        }
    }

    private static void OpenPreview(string key)
    {
        if (!Prefs.DevMode || Current.ProgramState != ProgramState.Playing) return;
        var site = Find.WorldObjects.Sites.OfType<EWInstallationSite>().FirstOrDefault(s =>
            s.debugPreview && s.HasMap && s.MainSitePartDef.defName == SitePrefix + key);
        if (site == null && !Current.Game.GetComponent<EWSiteSchedule>().TryPlaceSite(key, true, out site))
        {
            Messages.Message("DMS.EW.Site.NoLocation".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }

        var map = GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile, site.PreferredMapSize, site.def);
        map.fogGrid.ClearAllFog();
        CameraJumper.TryJump(new GlobalTargetInfo(map.Center, map), CameraJumper.MovementMode.Cut);
        Find.TickManager.Pause();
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
