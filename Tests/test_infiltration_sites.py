"""Contracts shared by the storyteller, map blueprints and encounter rewards."""
import importlib.util
from pathlib import Path
import re
import struct
import unittest
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Source" / "DMS.ElectronicWarfare"
MODEL = ROOT / "Tools" / "SimulateGhostStoryteller.py"
SPEC = importlib.util.spec_from_file_location("ghost_frequency", MODEL)
FREQUENCY = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(FREQUENCY)
SITES = ET.parse(ROOT / "Defs/WorldOps/EW_Installations.xml")
LAYOUTS = ET.parse(ROOT / "Defs/Installations/EW_Layouts.xml")
# Point targets, stations, light / heavy guns, sensors, caches.
BUDGET = {
    "relay": (2000, 0, 2, 0, 0, 3),
    "transfer": (2000, 0, 3, 0, 0, 4),
    "archives": (2000, 0, 2, 0, 0, 3),
    "dispatch": (4000, 0, 4, 0, 1, 5),
    "refit": (7000, 2, 6, 0, 1, 7),
    "array": (11000, 2, 12, 4, 2, 8),
    "range": (15000, 3, 16, 6, 3, 10),
    "compute": (20000, 3, 22, 8, 3, 10),
    "blueprint": (20000, 3, 20, 12, 3, 12),
    "vault": (20000, 3, 24, 10, 3, 10),
}


def cells(s):
    return [tuple(map(int, token.split(","))) for token in s.split()]


def trace_lines(lines):
    result = set()
    for line in lines:
        (x, y), *rest = cells(line)
        result.add((x, y))
        for tx, ty in rest:
            while (x, y) != (tx, ty):
                x += (tx > x) - (tx < x)
                y += (ty > y) - (ty < y)
                result.add((x, y))
    return result


def components(free):
    while free:
        region = [free.pop()]
        for x, y in region:
            for c in ((x-1, y), (x+1, y), (x, y-1), (x, y+1)):
                if c in free:
                    region.append(c)
                    free.remove(c)
        yield set(region)


class InstallationContracts(unittest.TestCase):
    def test_all_installations_build_for_the_hostile_garrison(self):
        steps = SITES.findall("./GenStepDef/genStep[@Class='DMS.ElectronicWarfare.GenStep_EWInstallation']")
        self.assertCountEqual([s.findtext("key") for s in steps], BUDGET)
        schedule = (SOURCE / "WorldOps/EWSiteSchedule.cs").read_text()
        self.assertIn("!faction.HostileTo(Faction.OfPlayer)", schedule)
        self.assertIn("SiteMaker.MakeSite(def, tile, faction,", schedule)

        builder = (SOURCE / "Installations/GenStep_EWInstallation.cs").read_text()
        self.assertIn("new EWInstallationBuilder(map, site.Faction, plan)", builder)
        self.assertIn("site.buildingsAssigned = true", builder)
        self.assertIn("Place(shutter, pos,", builder)
        self.assertIn("Place(ThingDefOf.Door, pos, ThingDefOf.Steel)", builder)
        self.assertIn("Place(ThingDefOf.Wall, pos, ThingDefOf.Steel)", builder)
        self.assertIn("if (def.CanHaveFaction) thing.SetFactionDirect(faction)", builder)
        place = builder.split("private Thing Place(", 1)[1].split("private bool Free(", 1)[0]
        self.assertNotIn("Faction owner", place)
        self.assertLess(place.index("MakeBuilding(def, faction, stuff)"), place.index("GenSpawn.Spawn(thing"))

        stock = (SOURCE / "Installations/EWInstallationStock.cs").read_text()
        self.assertIn("(Building_Casket)MakeBuilding(ThingDef.Named(name), faction)", stock)
        vault = (SOURCE / "InfiltrationGear/EWVault.cs").read_text()
        self.assertIn("MakeBuilding(isGate ? gateDef : wallDef, faction)", vault)
        self.assertIn("MakeBuilding(terminalDef, faction)", vault)

    def test_legacy_ownership_repair_preserves_captured_buildings(self):
        site = (SOURCE / "WorldOps/EWInstallationSite.cs").read_text()
        self.assertIn('Scribe_Values.Look(ref buildingsAssigned, "ewBuildingsAssigned")', site)
        repair = site.split("override void FinalizeLoading()", 1)[1].split("override bool ShouldRemoveMapNow", 1)[0]
        self.assertIn("if (buildingsAssigned ||", repair)
        self.assertIn("!Faction.HostileTo(Faction.OfPlayer)", repair)
        self.assertIn("ThingRequestGroup.BuildingArtificial", repair)
        self.assertIn("b.Faction == Faction || b is Fortified.Building_RollingDoor", repair)
        self.assertIn("TopTerrainAt(cell) == TerrainDefOf.Concrete", repair)
        self.assertIn(".Where(Paved)", repair)
        self.assertIn("b.Faction == null && slab.Contains(b.Position)", repair)
        self.assertLess(repair.index("building.SetFaction(Faction)"), repair.index("buildingsAssigned = true"))
        self.assertNotIn("SetFactionDirect", repair)

    def test_floors_are_independent_of_patrol_routes_and_room_assignment(self):
        builder = (SOURCE / "Installations/GenStep_EWInstallation.cs").read_text()
        decor = (SOURCE / "Installations/EWInstallationFurnishing.cs").read_text()
        self.assertIn("SetTerrain(c, TerrainDefOf.Concrete)", builder)
        self.assertIn("SetVar(GenStep_EWInstallation.Slab, ground)", builder)
        cleanup = builder.split("override void PostMapInitialized", 1)[1].split("internal sealed", 1)[0]
        self.assertIn("GetVar<HashSet<IntVec3>>(Slab)", cleanup)
        self.assertIn("SetTerrain(c, TerrainDefOf.Concrete)", cleanup)
        self.assertNotIn("SetTerrain(", decor)
        for floor in ("PavedTile", "AncientTile", "AncientConcrete", "MetalTile"):
            self.assertNotIn("TerrainDefOf." + floor, builder)
        self.assertIn("KeepAisles(room, exits)", decor)
        self.assertIn("plan.loadingBays", builder.split("private void MarkLoadingBays()", 1)[1])
        self.assertIn("keep?.Contains(t)", builder)

    def test_turrets_use_open_sightlines_before_short_range_sites(self):
        builder = (SOURCE / "Installations/GenStep_EWInstallation.cs").read_text()
        guns = (SOURCE / "Installations/EWInstallationDefenses.cs").read_text()
        self.assertLess(builder.index("RoofRooms();"), builder.index("PlaceDefenses();"))
        self.assertIn("GenSight.LineOfSight", guns)
        self.assertIn("GenAdj.OccupiedRect(c, Rot4.North, cannon.size)", guns)
        self.assertNotIn("heavyMarks.Concat(Cells(plan.sentries))", guns)
        self.assertIn("nearest < separation * separation", guns)
        self.assertLess(guns.index("PlaceDevice(cannon,"), guns.index("PlaceDevice(sentry,"))
        for p in LAYOUTS.getroot():
            heavy = cells(p.findtext("cannons", ""))
            anchors = heavy + cells(p.findtext("sentries"))
            self.assertEqual(len(anchors), len(set(anchors)), p.findtext("defName"))
            if not heavy:
                continue
            mid_x, mid_y = int(p.findtext("width")) // 2, int(p.findtext("height")) // 2
            quadrants = [0] * 4
            for i, (x, y) in enumerate(heavy):
                quadrants[(x >= mid_x) + 2 * (y >= mid_y)] += 1
                for u, v in heavy[:i]:
                    self.assertGreaterEqual((x-u)**2 + (y-v)**2, 28**2)
            self.assertGreater(min(quadrants), 0)
            self.assertLessEqual(max(quadrants) - min(quadrants), 1)

    def test_debug_markers_use_discovery_without_jumping_or_advancing_schedule(self):
        schedule = (SOURCE / "WorldOps/EWSiteSchedule.cs").read_text()
        site = (SOURCE / "WorldOps/EWInstallationSite.cs").read_text()
        self.assertIn("TryDiscover(null)", schedule)
        self.assertIn("TryDiscover(key, debugPlacement: true)", schedule)
        self.assertNotIn("CameraJumper.TryJumpAndSelect", schedule)
        self.assertNotIn("if (debugPlacement) return true;", schedule)
        self.assertIn("installation.debugPlaced = debugPlacement", schedule)
        self.assertIn("EWInstallationSite { debugPlaced: false }", schedule)
        discovery = schedule.split("var body = DiscoveryReport(", 1)[1].split("return true;", 1)[0]
        automatic, fallback = discovery.split("else", 1)
        for branch, send in ((automatic, "QuestUtility.SendLetterQuestAvailable(quest)"),
                             (fallback, "ReceiveLetter(label, body, LetterDefOf.NeutralEvent, installation)")):
            self.assertLess(branch.index("if (forced == null)"), branch.index("discoveries++"))
            self.assertLess(branch.index("nextTick = now + Interval();"), branch.index(send))
            self.assertEqual(branch.count(send), 1)
        self.assertIn("Find.WorldObjects.Add(installation);", fallback)
        self.assertIn("GhostReports.Annotate(body, key)", fallback)
        self.assertIn('Scribe_Values.Look(ref debugPlaced, "ewDebugPreview")', site)
        for text in (schedule, site):
            self.assertNotIn("GetOrGenerateMap", text)
            self.assertNotIn("ClearAllFog", text)
        self.assertNotIn("Prefs.DevMode", site.split("ShouldRemoveMapNow", 1)[1])
        for language in ("English", "ChineseSimplified"):
            strings = ET.parse(ROOT / "Languages" / language / "Keyed/EW_WorldOps.xml")
            label = strings.findtext("DMS.EW.Site.Place")
            self.assertIn("{0}", label)
            self.assertIn("{1}", label)

    def test_ghost_comment_is_only_on_the_discovery_letter(self):
        quest = SITES.find("QuestScriptDef[defName='DMS_EW_InstallationQuest']")
        self.assertEqual(quest.findtext("questAvailableLetterDef"), "NeutralEvent")
        self.assertEqual(quest.findtext("questAvailableLetterTextIsDescription"), "true")
        schedule = (SOURCE / "WorldOps/EWSiteSchedule.cs").read_text()
        automatic = schedule.split("var body = DiscoveryReport(", 1)[1].split("QuestUtility.SendLetterQuestAvailable(quest)", 1)[0]
        self.assertIn("quest.description = body;", automatic)
        self.assertNotIn("GhostReports.Annotate", automatic)
        reports = (SOURCE / "Installations/GhostReports.cs").read_text()
        self.assertIn("note is NewQuestLetter", reports)
        self.assertIn("quest.root?.defName == EWSiteSchedule.QuestScriptName", reports)
        self.assertIn("note.def == quest.root.questAvailableLetterDef", reports)
        self.assertIn("note.title == quest.name", reports)
        self.assertIn("note.Text = Annotate(note.Text, key)", reports)
        self.assertNotIn("quest.description =", reports)

    def test_discovery_selects_vault_instructions_by_terminals_and_anchors(self):
        schedule = (SOURCE / "WorldOps/EWSiteSchedule.cs").read_text()
        report = schedule.split("private static TaggedString DiscoveryReport", 1)[1].split("\n    }", 1)[0]
        self.assertIn('"DMS.EW.Site.Report".Translate(origin, distance, days, plan.points)', report)
        self.assertIn("terminals = EWLayoutDef.Parse(plan.terminals).Count()", report)
        # The proving ground also has three terminals, but no reality anchors.
        vault = re.search(r"if\s*\(terminals\s*>\s*0\)\s*\{([^}]+)\}", report)
        self.assertIsNotNone(vault, "Vault instructions require at least one terminal")
        self.assertRegex(vault[1], r'!plan\.realityAnchors\.NullOrEmpty\(\)\s*'
                         r'\?\s*"DMS\.EW\.Site\.LockAnchored"\s*:\s*"DMS\.EW\.Site\.Lock"')
        self.assertIn(".Translate(terminals)", vault[1])
        for language, lock_terms, anchor_terms in (
            ("ChineseSimplified", ("授权终端", "永久锁闭"), ("现实稳定锚", "反隐", "配电柜", "断电")),
            ("English", ("authorization terminals", "permanently"),
             ("reality anchor", "anti-stealth", "substation cabinet", "power it down")),
        ):
            strings = ET.parse(ROOT / "Languages" / language / "Keyed/EW_WorldOps.xml")
            for key, args in (("Report", 4), ("Lock", 1), ("LockAnchored", 1)):
                with self.subTest(language=language, key=key):
                    line = strings.findtext("DMS.EW.Site." + key)
                    self.assertTrue(line)
                    self.assertEqual(sorted(re.findall(r"\{(\d+)\}", line)), list(map(str, range(args))))
                    if key != "Report":
                        for term in lock_terms:
                            self.assertIn(term, line)
                    for term in anchor_terms:
                        self.assertEqual(term in line, key == "LockAnchored", term)

    def test_crates_preserve_original_rewards_and_skip_random_rolls(self):
        supply = (SOURCE / "Installations/EWInstallationStock.cs").read_text()
        self.assertIn('StockVault(payload)', supply)
        self.assertIn('StockCrate(targets[i], "DMS_CrateSmall_Parts"', supply)
        self.assertIn("StockCrate(marks[n++], name, batch.items", supply)
        self.assertIn("payload.Clear()", supply)
        self.assertIn("site.supplies.Clear()", supply)
        self.assertIn("stack.SplitOff", supply)
        self.assertIn('Scribe_Collections.Look(ref supplies, "ewSupplies", LookMode.Deep)',
                      (SOURCE / "WorldOps/EWInstallationSite.cs").read_text())
        self.assertNotIn("GenSpawn.Spawn(item", supply.split("private void StockShelves()", 1)[0])
        self.assertNotIn("GenSpawn.Spawn(payload", supply)
        spawn = supply.index("GenSpawn.Spawn(crate")
        self.assertLess(supply.index("surplus.initialized = true"), spawn)
        self.assertLess(supply.index("holder.TryAddOrTransfer(item, canMergeWithExistingStacks: false)"), spawn)

    def test_basic_patrols_have_outdoor_stops_and_pass_through_doors(self):
        for key in ("relay", "transfer", "archives"):
            plan = LAYOUTS.find(f"*[defName='DMS_EW_Plan_{key}']")
            area = {(x, y) for x in range(int(plan.findtext("width")))
                    for y in range(int(plan.findtext("height")))}
            walls = trace_lines(v.text for tag in ("walls", "frames") for v in plan.findall(f"{tag}/li"))
            doors = set(cells(plan.findtext("doors")) + cells(plan.findtext("passages")))
            outside = next(c for c in components(area - walls) if (0, 0) in c)
            obstacles = {c for tag in ("archives", "supplies", "sentries") for c in cells(plan.findtext(tag))}
            for i, line in enumerate(plan.findall("patrols/li"), 1):
                with self.subTest(site=key, route=i):
                    stops = set(cells(line.text))
                    path = trace_lines([line.text])
                    self.assertFalse(path & ((walls - doors) | obstacles))
                    self.assertFalse(stops & walls)
                    # Only explicit stops cause a squad to pause. Count distinct
                    # outdoor stops, not door tiles or the repeated loop origin.
                    self.assertGreaterEqual(len(stops & outside), 2)

    def test_roof_spans_room_access_and_compound_footprint(self):
        for p in LAYOUTS.getroot():
            with self.subTest(site=p.findtext("defName")):
                at = lambda name: set(cells(p.findtext(name, "")))
                area = {(x, y) for x in range(int(p.findtext("width")))
                        for y in range(int(p.findtext("height")))}
                lines = [v.text for v in p.findall("walls/li")]
                ring = lines[:int(p.findtext("perimeterLines"))]
                boundary = trace_lines([" ".join(ring) + " " + ring[0].split()[0]])
                footprint = area - next(c for c in components(area - boundary) if (0, 0) in c)
                for apron in p.findall("aprons/li"):
                    (x, y), (u, v) = cells(apron.text)
                    footprint.update((i, j) for i in range(x, u+1) for j in range(y, v+1))
                reserve = lambda r: {(i, j) for x, y in at("vault") for i in range(x-r, x+r+1)
                                     for j in range(y-r, y+r+1)}
                walls = trace_lines(lines + [v.text for v in p.findall("frames/li")]) - reserve(6)
                objectives = at("terminals") | at("archives") | at("supplies")
                self.assertFalse(walls & objectives)
                self.assertFalse((objectives | walls | at("posts")) - footprint)
                doors = at("doors") | at("passages")
                self.assertFalse(doors - walls)
                walkable = area - walls - reserve(5)
                self.assertEqual(len(list(components(walkable | doors))), 1)
                rooms = [c for c in components(walkable) if (0, 0) not in c]
                self.assertGreaterEqual(len(rooms), 6)
                self.assertLessEqual(max(map(len, rooms)), 225)
                # Room uses and docks are authored per site, never rolled per
                # empty cell. The supplies in the side wings need roof cover too.
                purposes = {"controlRooms": "control", "dataRooms": "data", "workshops": "workshop",
                            "stores": "store", "crewRooms": "crew", "powerRooms": "power"}
                assignments = [cell for tag in purposes for cell in cells(p.findtext(tag, ""))]
                self.assertEqual(len(assignments), len(rooms))
                self.assertTrue(all(len(room.intersection(assignments)) == 1 for room in rooms))
                inside = set.union(*rooms)
                self.assertTrue((at("supplies") | at("archives")) <= inside)
                # An in-bounds position is insufficient if the ordered role list
                # now puts the medical supplies in the power room, for example.
                roles = [next(role for tag, role in purposes.items() if at(tag) & room)
                         for point in cells(p.findtext("supplies")) for room in rooms if point in room]
                self.assertEqual(roles, p.findtext("supplyRoles").split())
                self.assertTrue(p.findall("serviceRoads/li"))
                path = trace_lines([v.text for v in p.findall("patrols/li")])
                exterior = footprint - inside - walls - path - reserve(6)
                # The DMS camera occupies the floor and faces its backing
                # wall. Scan offset 2 looks back down the lane for 21 cells.
                cameras = set()
                for mount in p.findall("cameras/li"):
                    (x, y), (a, b) = cells(mount.text)
                    dx, dy = x - a, y - b
                    self.assertIn((a, b), walls - doors)
                    self.assertEqual(abs(dx) + abs(dy), 1)
                    self.assertTrue(any((x + n*dy, y - n*dx) in walls - doors for n in (-2, -1, 1, 2)))
                    self.assertNotIn((x, y), path | objectives | at("posts") | reserve(6))
                    self.assertTrue(all((x-u)**2 + (y-v)**2 >= 14**2 for u, v in cameras))
                    cameras.add((x, y))
                    ray = {(x + n*dx, y + n*dy) for n in range(8)}
                    self.assertTrue(ray <= footprint - walls - reserve(5), (mount.text, ray - walkable))
                if int(p.findtext("points")) == 2000:
                    self.assertFalse(cameras)
                else:
                    self.assertTrue(cameras & inside)
                    self.assertTrue(cameras & exterior)
                for tag, dx, dy in (("loadingBays", 4, 2), ("largeTowers", 1, 1), ("smallTowers", 0, 0)):
                    for x, y in at(tag):
                        plot = {(i, j) for i in range(x-dx, x+dx+1) for j in range(y-dy, y+dy+1)}
                        self.assertFalse(plot - exterior, (tag, x, y))
                        self.assertFalse(plot & (at("sentries") | at("cannons") | at("posts")))
                        exterior -= plot
                # Each assigned sector has at least its planned 3x3 fallback
                # even if the terrain outside the perimeter blocks long shots.
                roads = trace_lines(v.text for v in p.findall("serviceRoads/li"))
                protected = at("posts") | doors | objectives | at("scanners")
                for x, y in at("cannons"):
                    pad = {(x+dx, y+dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)}
                    self.assertFalse(pad - (exterior - roads - protected), (x, y))
                # Vanilla RoofMaxSupportDistance is 6.9 cells. Restrict to
                # cardinally connected rooms and count only structural supports.
                supported = {(x+i, y+j) for x, y in walls | reserve(5)
                             for i in range(-6, 7) for j in range(-6, 7) if i*i+j*j <= 47}
                self.assertFalse(inside - supported)

    def test_all_world_sites_have_one_linked_generator_and_layout(self):
        keys = {k for group in FREQUENCY.GROUPS for k in group} | {FREQUENCY.VAULT}
        self.assertEqual(keys, set(BUDGET))
        self.assertEqual(len(LAYOUTS.getroot()), len(keys))
        self.assertEqual(len(SITES.findall("GenStepDef")), len(keys))
        for k in keys:
            with self.subTest(key=k):
                name = "DMS_EW_Site_" + k
                self.assertEqual(len(SITES.findall(f"SitePartDef[defName='{name}']")), 1)
                gen = SITES.find(f"GenStepDef[linkWithSite='{name}']/genStep")
                self.assertEqual(gen.get("Class"), "DMS.ElectronicWarfare.GenStep_EWInstallation")
                self.assertEqual(gen.findtext("key"), k)
                self.assertIsNotNone(LAYOUTS.find(f"./*[defName='DMS_EW_Plan_{k}']"))

    def test_footprints_vault_contents_and_guard_budgets(self):
        for plan in LAYOUTS.getroot():
            k = plan.findtext("defName").removeprefix("DMS_EW_Plan_")
            with self.subTest(key=k):
                at = lambda tag: cells(plan.findtext(tag, ""))
                n, gates, sentry, heavy, scan, supplies = BUDGET[k]
                counts = list(map(int, plan.findtext("roster").split()))
                self.assertEqual(len(counts), 7)
                self.assertEqual(n, int(plan.findtext("points")))
                self.assertEqual(sum(v*w for v,w in zip(counts, (500,400,300,100,40,20,20))), n)
                self.assertEqual(sum(counts[:3]), len(at("posts")))
                if n <= 4000:
                    self.assertEqual(counts[:3], [0, 0, 0])
                if n == 2000:
                    self.assertTrue(all(counts[3:6]))  # Dogge, Soldat, Hyrax
                    self.assertEqual(counts[6], 0)  # no Falcons
                else:
                    self.assertEqual(counts[5], 0)
                    self.assertGreater(counts[6], 0)
                points = ("terminals", "sentries", "cannons", "scanners", "supplies")
                self.assertEqual(tuple(len(at(t)) for t in points), (gates, sentry, heavy, scan, supplies))
                self.assertEqual(len(at("vault")), int(gates > 0))
                self.assertEqual(len(at("archives")), 0 if gates else 2 if k in ("transfer","dispatch") else 1)
                self.assertEqual(len(at("doors")), len(plan.findall("frames/li")))
                size = (int(plan.findtext("width")), int(plan.findtext("height")))
                self.assertLessEqual(max(size), 200)
                routes = plan.findall("patrols/li")
                self.assertTrue(routes)
                for route in routes:
                    self.assertGreaterEqual(len(set(cells(route.text))), 2)
                priorities = list(map(int, plan.findtext("patrolPriority").split()))
                self.assertEqual(len(priorities), len(routes))
                self.assertTrue(all(weight > 0 for weight in priorities))
                self.assertIsNone(plan.find("patrolMix"))
                for node in plan.iter():
                    if not node.text or "," not in node.text:
                        continue
                    for x, z in cells(node.text):
                        self.assertTrue(0 <= x < size[0] and 0 <= z < size[1])
                if gates:
                    vx, vz = at("vault")[0]
                    for x, z in at("terminals") + at("supplies") + at("doors"):
                        self.assertGreater(max(abs(vx-x),abs(vz-z)), 5)

    def test_patrol_stops_belong_to_squads_and_yield_to_search(self):
        movement = (SOURCE / "Guards/EWGuardState.cs").read_text()
        patrol = (SOURCE / "Guards/EWPatrol.cs").read_text()
        guards = (SOURCE / "Guards/EWGuardAI.cs").read_text()
        search = (SOURCE / "Guards/MapComponent_EWGuardSearch.cs").read_text()
        self.assertLess(movement.index("search.TryGetArea"), movement.index("squad.PatrolTarget"))
        self.assertIn("Move(dest, LocomotionUrgency.Walk)", movement)
        self.assertIn("Move(searchSpot, LocomotionUrgency.Jog)", movement)
        self.assertIn("job.def == JobDefOf.Wait", guards)
        self.assertIn("EWGuardAI.InterruptMovement(candidates[i].pawn)", search)
        self.assertIn("route[previous] == route[next]", patrol)
        self.assertIn("stops.Contains(route[waypoint])", patrol)
        for field in ("stops", "waypoint", "departAt", "regroupUntil", "lastProgress"):
            self.assertIn(f"Look(ref {field},", patrol)

    def test_runtime_curve_matches_model(self):
        source = (SOURCE / "WorldOps/EWSiteSchedule.cs").read_text()
        points = re.search(r"Breakpoints = \{([^}]+)", source).group(1)
        self.assertEqual(tuple(map(int,points.split(','))), FREQUENCY.KNOTS)
        rows = source.split("int[,] Curve =",1)[1].split("};",1)[0]
        values = [tuple(map(int, row.split(','))) for row in re.findall(r"\{([\d ,]+)\}",rows)]
        self.assertEqual(values, list(FREQUENCY.CURVE.values()))
        self.assertEqual(FREQUENCY.probabilities(7000)[-2:], (18.5,1.5))
        self.assertIn("StorytellerUtility.DefaultThreatPointsNow(home)", source)

    def test_reports_and_art(self):
        doc = (ROOT/"docs/design/ghost-site-dialogue.md").read_text()
        lines = re.findall(r"^\| (\d\d) \| .+? \| (「[^」]+」) \| (「[^」]+」) \|$",doc,re.M)
        ids = dict(re.findall(r"^\| (\d\d) \| `(\w+)` \|",doc,re.M))
        ids.update({str(i):k for i,k in enumerate(("relay","archives","transfer","dispatch",
            "refit","array","range","compute","blueprint","vault"),20)})
        self.assertEqual(len(ids),29)
        self.assertEqual(len(lines),29)
        for lang in ("ChineseSimplified","English"):
            data = ET.parse(ROOT/"Languages"/lang/"Keyed/EW_GhostReports.xml").getroot()
            self.assertEqual(len(data),59)
            for i,a,b in lines:
                for suffix,txt in (("A",a),("B",b)):
                    line = data.findtext("DMS.EW.Report."+ids[i]+"."+suffix)
                    self.assertTrue(line)
                    if lang == "ChineseSimplified":
                        self.assertEqual(line,txt)
        story = ET.parse(ROOT/"Defs/WorldOps/EW_GhostStoryteller.xml").find("StorytellerDef")
        for name,size in (("portraitLarge",(580,620)),("portraitTiny",(116,124))):
            png = (ROOT/"Textures"/(story.findtext(name)+".png")).read_bytes()
            self.assertEqual(struct.unpack(">II",png[16:24]),size)
