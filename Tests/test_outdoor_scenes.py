"""Check the hand-authored service and wreck sites and optional Ancient Corps berths."""

import re
import unittest

if __package__:
    from .test_infiltration_sites import LAYOUTS, SOURCE, cells, components, trace_lines
else:
    from test_infiltration_sites import LAYOUTS, SOURCE, cells, components, trace_lines


YARDS = (SOURCE / "Installations/EWInstallationYards.cs").read_text()
BERTHS = ("lightBerths", "mediumBerths", "heavyBerths")


class OutdoorScenes(unittest.TestCase):
    def test_tower_counts_and_retired_vent_marks(self):
        expected = {"relay": (1, 0), "archives": (0, 0), "transfer": (0, 0), "dispatch": (1, 0),
                    "refit": (1, 0), "array": (1, 2), "range": (1, 1), "compute": (1, 1),
                    "blueprint": (2, 0), "vault": (1, 2)}
        for plan in LAYOUTS.getroot():
            key = plan.findtext("defName").removeprefix("DMS_EW_Plan_")
            counts = tuple(len(cells(plan.findtext(tag, ""))) for tag in ("smallTowers", "largeTowers"))
            self.assertEqual(expected[key], counts, key)
            self.assertIsNone(plan.find("vents"))
            self.assertIsNone(plan.find("radars"))
        self.assertNotIn("DMS_Building_VentLarge", YARDS)

    def test_each_mark_has_one_scene(self):
        for tag, method in (("wreckSites", "WreckSite"), ("yards", "ServiceYard")):
            block = YARDS.split(f"private void {method}(", 1)[1].split("\n    }", 1)[0]
            actual = re.findall(r'case \("(\w+)", (\d+)\):', block)
            expected = [(p.findtext("defName").removeprefix("DMS_EW_Plan_"), str(i))
                        for p in LAYOUTS.getroot() for i, _ in enumerate(cells(p.findtext(tag, "")))]
            self.assertCountEqual(expected, actual)

    def test_berths_and_yards_are_outside_the_buildings(self):
        counts = [0, 0, 0]
        for plan in LAYOUTS.getroot():
            with self.subTest(site=plan.findtext("defName")):
                at = lambda tag: cells(plan.findtext(tag, ""))
                area = {(x, y) for x in range(int(plan.findtext("width")))
                        for y in range(int(plan.findtext("height")))}
                walls = trace_lines([v.text for v in plan.findall("walls/li") + plan.findall("frames/li")])
                vault = {(x+dx, y+dy) for x, y in at("vault") for dx in range(-6, 7) for dy in range(-6, 7)}
                outside = next(r for r in components(area - walls - vault) if (0, 0) in r)
                self.assertFalse(set(at("yards") + at("wreckSites")) - outside)
                free = outside - trace_lines(v.text for v in plan.findall("patrols/li")) - set(at("posts"))
                for j, tag in enumerate(BERTHS):
                    counts[j] += len(at(tag))
                    for x, y in at(tag):
                        # Repeated coordinates mean paired slots around a shared anchor.
                        candidates = {(a, b) for a in range(x-4, x+5) for b in range(y-4, y+5)
                                      if (x-a)**2 + (y-b)**2 <= 16}
                        valid = [c for c in candidates if all((c[0]+i, c[1]+k) in free
                                 for i in range(j+1) for k in range(j+1))]
                        self.assertTrue(valid, (tag, x, y))
                        a, b = min(valid, key=lambda c: ((c[0]-x)**2 + (c[1]-y)**2, c))
                        free -= {(a+i, b+k) for i in range(j+1) for k in range(j+1)}
        self.assertEqual(counts, [7, 5, 1])

    def test_native_spawn_or_inert_fallback(self):
        self.assertIn('Def(name)', YARDS)
        self.assertIn('placed == null || !placed.Spawned', YARDS)
        self.assertIn('DMSAC_Building_Inactivated', YARDS)
        self.assertIn('DMSAC_Building_DerelictMech_', YARDS)
        self.assertIn('DMS_Wreckage_Ronin', YARDS)
        for unsafe in ('DMS_Wreckage_SentryGun', 'DMS_LogisticContainerDestroyed', 'DMS_MechCapsule',
                       'DMS_Building_LauncherCase', 'DMS_Turret_', 'DMSAC_Crate', 'DMS_PerimeterScanner"'):
            self.assertNotIn(unsafe, YARDS)
