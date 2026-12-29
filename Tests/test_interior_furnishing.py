"""Geometry test for hand-authored indoor groups in the RimWorld 1.7 site generator."""

from pathlib import Path
import re
import unittest

SRC = Path(__file__).resolve().parents[1] / "Source/DMS.ElectronicWarfare/Installations"
SUITES = (SRC / "EWInteriorSuites.cs").read_text()
FURNISH = (SRC / "EWInstallationFurnishing.cs").read_text()
ALIASES = dict(re.findall(r'const string (\w+) = "([^"]+)";', SUITES))

# Occupied footprint at Rot4.North from Core and DMS 1.7, excluding draw-size overhangs.
FOOTPRINTS = {
    (1, 1): "AncientCrate AncientKitchenSink AncientMilitaryCrate AncientOven AncientRefrigerator "
            "AncientStove DMS_Airpurifier DMS_ConsoleSingle_Neutral DMS_Personallocker DMS_Waterdispenser Stool",
    (2, 1): "AncientStorageCylinder DMS_Benches DMS_ConsoleDouble_Nara DMS_FacilityDataRack "
            "DMS_MachineCabinetDestroyed Shelf",
    (1, 2): "AncientBed AncientOperatingTable Table1x2c",
    (3, 1): "AncientBasicRecharger AncientDisplayBank AncientLockerBank DMS_Building_Eletric_Medium "
            "DMS_Building_Machine_Medium DMS_Personallocker_Large DMS_TableArtifuscleDestroyed",
    (1, 3): "AncientSystemRack",
    (2, 2): "DMS_LabReactorDestroyed",
    (3, 2): "AncientMechGestator DMS_TableMachinePrinterDestroyed",
    (4, 2): "AncientEquipmentBlocks",
    (5, 3): "AncientMachine",
}
SIZES = {name: size for size, names in FOOTPRINTS.items() for name in names.split()}


def rotate(x, z, rot):
    return ((x, z), (z, -x), (-x, -z), (-z, x))[rot % 4]


def rectangle(name, rot):
    # RimWorld moves the effective center of an even-width or even-height footprint.
    w, h = SIZES[name]
    if rot % 2:
        w, h = h, w
    x = -((w - 1 + int(rot in (2, 3))) // 2)
    z = -((h - 1 + int(rot in (1, 2))) // 2)
    return x, z, w, h


class FurnishingTests(unittest.TestCase):
    def test_suites_fit_in_all_four_orientations(self):
        suites = re.findall(r'static readonly Suite (\w+) = new\((\d+), (\d+),([\s\S]*?)\);', SUITES)
        self.assertGreaterEqual(len(suites), 40)
        for name, width, depth, pieces in suites:
            with self.subTest(suite=name):
                occupied = set()
                entries = re.findall(r'new(?: Piece)?\(("?\w+"?), (\d+), (\d+)(?:, (\d+))?\)', pieces)
                self.assertEqual(len(entries), pieces.count("new"))
                for key, x, z, turn in entries:
                    kind = ALIASES.get(key, key.strip('"'))
                    x, z, turn = int(x), int(z), int(turn or 0)
                    ox, oz, w, h = rectangle(kind, turn)
                    self.assertLessEqual(x+w, int(width))
                    self.assertLessEqual(z+h, int(depth))
                    tiles = {(x+i, z+j) for i in range(w) for j in range(h)}
                    self.assertFalse(occupied & tiles)
                    occupied |= tiles
                    for facing in range(4):
                        a, b = rotate(x-ox, z-oz, facing)
                        u, v, w2, h2 = rectangle(kind, (turn+facing) % 4)
                        actual = {(a+u+i, b+v+j) for i in range(w2) for j in range(h2)}
                        self.assertEqual(actual, {rotate(i, j, facing) for i, j in tiles})

    def test_indoor_designs_link_wall_and_island_groups(self):
        suites = set(re.findall(r'static readonly Suite (\w+) =', SUITES))
        designs = re.findall(r'(\w+) = new\((\d+), (\w+), (\w+), ([\w, ]+)\)[,;]', SUITES)
        self.assertGreaterEqual(len(designs), 20)
        for name, density, wall, island, sides in designs:
            self.assertIn(name, FURNISH)
            self.assertNotEqual(wall, island)
            self.assertTrue({wall, island, *sides.split(", ")} <= suites)
            self.assertTrue(25 <= int(density) <= 55)
        self.assertIn("KeepAisles(room, exits)", FURNISH)
        self.assertIn("Install(layout.Island, true)", FURNISH)
        self.assertNotIn("ThingSetMaker", FURNISH)
