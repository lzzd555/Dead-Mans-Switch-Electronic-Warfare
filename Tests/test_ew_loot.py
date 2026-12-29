"""Contracts for pre-rolled supplies, rare artifacts and the ten EW inventories."""
from pathlib import Path
import re
import unittest
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Source/DMS.ElectronicWarfare/Installations"
CORE = (SOURCE / "EWInstallationLoot.cs").read_text()
STOCK = (SOURCE / "EWSupplyLoot.cs").read_text()
LAYOUTS = {
    p.findtext("defName").removeprefix("DMS_EW_Plan_"): p
    for p in ET.parse(ROOT / "Defs/Installations/EW_Layouts.xml").getroot()
}
RESERVES = {
    "refit": (2, 4, 150, 250, 200, 300),
    "array": (5, 8, 200, 350, 80, 150),
    "range": (4, 6, 300, 500, 120, 200),
    "compute": (10, 14, 450, 700, 150, 250),
    "blueprint": (6, 10, 600, 900, 200, 300),
    "vault": (8, 12, 800, 1200, 300, 450),
}


def case(key):
    return CORE.split(f'case "{key}":', 1)[1].split("break;", 1)[0]


class LootTests(unittest.TestCase):
    def test_all_new_cabinets_and_weapon_actions_are_translated(self):
        def language(relative):
            return {e.tag: e.text for e in ET.parse(ROOT / "Languages" / relative).getroot()}

        labels = language("ChineseSimplified/DefInjected/ThingDef/EW_Stock.xml")
        for cabinet in ET.parse(ROOT / "Defs/Installations/EW_Stock.xml").findall("./ThingDef[defName]"):
            for field in ("label", "description"):
                self.assertTrue(cabinet.findtext(field))
                self.assertTrue(labels[cabinet.findtext("defName") + "." + field])
        actions = language("English/Keyed/EW_Stock.xml")
        chinese = language("ChineseSimplified/Keyed/EW_Stock.xml")
        self.assertEqual(actions.keys(), chinese.keys())
        for key in ("DMS.EW.Cache.Equip", "DMS.EW.Cache.Pack"):
            self.assertEqual(actions[key].count("{0}"), 1)
            self.assertEqual(chinese[key].count("{0}"), 1)

    def test_every_plan_has_a_matching_budget_and_legal_roles(self):
        budgets = {
            key: (int(low), int(high))
            for key, low, high in re.findall(r'\["(\w+)"\] = new\((\d+), (\d+)\)', STOCK)
        }
        self.assertEqual(set(budgets), set(LAYOUTS))
        for key, plan in LAYOUTS.items():
            with self.subTest(site=key):
                low, high = budgets[key]
                self.assertLess(low, high)
                roles = plan.findtext("supplyRoles").split()
                weapons = plan.findtext("armaments").split()
                self.assertEqual(len(roles), len(plan.findtext("supplies").split()))
                self.assertTrue(set(roles) <= {"crew", "power", "control", "workshop", "data", "store"})
                self.assertTrue(set(weapons) <= {"armory", "gear", "heavy", "weapon"})
                self.assertIn("weapon", weapons)
                if int(plan.findtext("points")) <= 4000:
                    self.assertNotIn("heavy", weapons)
        self.assertEqual(budgets["vault"], (18000, 25000))
        self.assertNotIn("DMS_ArchiveCasket", STOCK)
        self.assertNotIn("DMS_DataCache_Occulted", STOCK)

    def test_stacks_do_not_masquerade_as_variety(self):
        # A package of 16 meals can be two stacks of one item type.
        self.assertIn("Math.Min(lot.Max, def.stackLimit)", STOCK)
        self.assertIn("box.Select(t => t.def).Distinct().Count() >= 3", STOCK)
        self.assertIn("remaining -= Value(result[i])", STOCK)

    def test_world_loot_split_and_additive_reserves(self):
        self.assertIn("if (loot.Count != 0) return;", CORE)
        self.assertIn("count -= item.stackCount", CORE)
        for item in ("ComponentTransmitter", "Gold", "Neutroamine"):
            self.assertIn(f'Add(loot, "{item}",', CORE)
        self.assertEqual({key for key, plan in LAYOUTS.items() if plan.findtext("vault")}, set(RESERVES))
        self.assertEqual(CORE.count("AddReserves(loot,"), len(RESERVES))
        for key, expected in RESERVES.items():
            with self.subTest(site=key):
                row = case(key).split("AddReserves(loot,", 1)[1].split(";", 1)[0]
                self.assertEqual(tuple(map(int, re.findall(r"\d+", row))), expected)

    def test_strategic_vault_has_all_six_prizes_and_one_archive(self):
        vault = case("vault")
        self.assertIn('if (CanOfferVault) Add(loot, "DMS_ArchiveCasket");', vault)
        self.assertEqual(CORE.count('Add(loot, "DMS_ArchiveCasket"'), 1)
        self.assertIn("else if (!preview) return;", vault)
        self.assertIn("AddOcculted(loot, 3)", vault)
        self.assertIn('Add(loot, "AIPersonaCore");', vault)
        for item, count in (("ComponentControlChip", 6), ("ComponentFireControl", 2), ("Neurocomputer", 2)):
            self.assertIn(f'Add(loot, "{item}", {count});', vault)
