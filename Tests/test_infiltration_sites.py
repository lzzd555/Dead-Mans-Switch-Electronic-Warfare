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


class InstallationContracts(unittest.TestCase):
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
                self.assertEqual(len(counts), 6)
                self.assertEqual(n, int(plan.findtext("points")))
                self.assertEqual(sum(v*w for v,w in zip(counts, (500,400,300,100,40,20))), n)
                self.assertEqual(sum(counts[:3]), len(at("posts")))
                if n <= 4000:
                    self.assertEqual(counts[:3], [0, 0, 0])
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
                mix = at("patrolMix")
                if mix:
                    self.assertEqual(len(mix), len(routes))
                    self.assertEqual(list(map(sum, zip(*mix))), counts[3:])
                for node in plan.iter():
                    if node.tag == "patrolMix" or not node.text or "," not in node.text:
                        continue
                    for x, z in cells(node.text):
                        self.assertTrue(0 <= x < size[0] and 0 <= z < size[1])
                if gates:
                    vx, vz = at("vault")[0]
                    for x, z in at("terminals") + at("supplies") + at("doors"):
                        self.assertGreater(max(abs(vx-x),abs(vz-z)), 5)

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
