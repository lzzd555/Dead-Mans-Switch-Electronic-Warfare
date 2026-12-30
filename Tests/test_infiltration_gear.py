"""Contracts for the EW archive, two installation paths, cloak and vault."""

import re
import struct
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Source/DMS.ElectronicWarfare"
GEAR = SOURCE / "InfiltrationGear"
LANG = ROOT / "Languages"
FILE = "EW_InfiltrationGear.xml"
DEFS = ET.parse(ROOT / "Defs/InfiltrationGear" / FILE)
MODULE = "DMS_EW_InterferenceModule"
IMPLANT = "DMS_EW_InterferenceImplant"
ARCHIVE_PROJECT = "DMS_EW_GhostProject"
INTERFERENCE_PROJECT = "DMS_EW_BioSignal"
RESEARCH = ET.parse(ROOT / "Defs/ResearchProjectDefs/EW_Research.xml")


def definition(kind, name):
    rows = DEFS.findall(f"./{kind}[defName='{name}']")
    if len(rows) != 1:
        raise AssertionError(f"Expected exactly one {kind} named {name}")
    return rows[0]


class InfiltrationGearTests(unittest.TestCase):
    def test_interlock_sprites_and_terminal_states(self):
        gate = definition("ThingDef", "DMS_EW_VaultGate")
        terminal = definition("ThingDef", "DMS_EW_VaultTerminal")
        housing = gate.find("graphicData")
        pending = terminal.find("graphicData")
        signed = terminal.find("comps/li[@Class='CompProperties_Hackable']/hackedGraphicData")

        def sprite(graphic, direction, size):
            self.assertEqual(graphic.findtext("graphicClass"), "Graphic_Multi")
            self.assertEqual(graphic.findtext("drawRotated"), "false")
            path = ROOT / "Textures" / (graphic.findtext("texPath") + "_" + direction + ".png")
            data = path.read_bytes()
            self.assertEqual(data[:8], b"\x89PNG\r\n\x1a\n")
            self.assertEqual(struct.unpack(">IIBB", data[16:26]), (*size, 8, 6), path)
            return data

        self.assertEqual(gate.findtext("rotatable"), "true")
        self.assertEqual(housing.findtext("linkFlags/li"), "Wall")
        self.assertEqual(housing.findtext("graphicClass"), "Graphic_Multi")
        self.assertEqual(housing.findtext("drawSize"), "(3,1)")
        self.assertEqual(housing.findtext("texPath"), "Things/Building/Door/DMS_SealedRollingDoorTriple")
        self.assertEqual(gate.findtext("uiIconPath"), housing.findtext("texPath") + "_north")
        self.assertEqual(pending.findtext("drawSize"), "(2,2)")
        self.assertEqual(pending.findtext("drawOffset"), "(0,0,0.15)")
        for field in ("drawSize", "drawOffset"):
            self.assertEqual(pending.findtext(field), signed.findtext(field))
        for direction in ("north", "south", "east", "west"):
            self.assertNotEqual(sprite(pending, direction, (256, 256)),
                                sprite(signed, direction, (256, 256)))

    def test_infiltration_debug_tool_is_separate_and_starts_silent(self):
        actions = (SOURCE / "DebugActions_EW.cs").read_text()
        self.assertIn("void SpawnPlayerGhost()", actions)
        self.assertRegex(actions, r'生成潜入幽灵[^\n]+DebugActionType\.ToolMap,')
        spawn = actions.split("void SpawnInfiltrationGhostAt(", 1)[1].split("\n    }", 1)[0]
        self.assertIn("EWLeftBehindUtility.MakeSealedGhost(map)", spawn)
        self.assertIn("ModificationInstallValidator.TryFindInstallPart", spawn)
        self.assertIn("EWInterference.DMS_EW_InterferenceModule", spawn)
        self.assertIn("pawn.health.AddHediff(module, brain)", spawn)
        # Drafting resets fire-at-will, so the order matters.
        self.assertLess(spawn.index("Drafted = true"), spawn.index("FireAtWill = false"))
        self.assertNotIn("DMS_EW_H_StealthCloaked", spawn)
        for language in ("English", "ChineseSimplified"):
            messages = ET.parse(LANG / language / "Keyed/DMS-EW.xml")
            for key in re.findall(r'"(DMS\.EW\.DevGhost\w+)"\.Translate\(', spawn):
                self.assertTrue(messages.findtext(key), key)

    def test_two_installation_and_recovery_paths(self):
        project = RESEARCH.find(f"./ResearchProjectDef[defName='{INTERFERENCE_PROJECT}']")
        self.assertIsNotNone(project)
        self.assertIn(ARCHIVE_PROJECT, [p.text for p in project.findall("prerequisites/li")])
        unlocks = {link.text for link in project.findall("descriptionHyperlinks/ThingDef")}
        for name in (MODULE, IMPLANT):
            item = definition("ThingDef", name)
            self.assertEqual(item.findtext("recipeMaker/researchPrerequisite"), INTERFERENCE_PROJECT, name)
            self.assertIn(name, unlocks)
            self.assertEqual(definition("HediffDef", name).findtext("spawnThingOnRemoved"), name)
            self.assertIn("Neurocomputer", [cost.tag for cost in item.find("costList")])
        module = definition("ThingDef", MODULE)
        self.assertEqual(module.get("ParentName"), "BaseModificationItem")
        install = module.find("comps/li[@Class='Fortified.CompProperties_AddHediffOnTarget']")
        self.assertEqual(install.findtext("hediffDef"), MODULE)
        self.assertEqual({x.text for x in install.findall("targetBodyPartDefs/li")},
                         {"Brain", "ArtificialBrain", "DMS_ChestBrain"})
        self.assertEqual(definition("HediffDef", MODULE).findtext("comps/li/applyJob"),
                         "FFF_ModificationRemove")
        surgery = definition("RecipeDef", "Install" + IMPLANT)
        self.assertEqual(surgery.findtext("addsHediff"), IMPLANT)
        self.assertEqual(surgery.findtext("appliedOnFixedBodyParts/li"), "Brain")
        self.assertEqual(surgery.findtext("ingredients/li/filter/thingDefs/li"), IMPLANT)
        self.assertEqual(surgery.findtext("fixedIngredientFilter/thingDefs/li"), IMPLANT)
        self.assertEqual(definition("RecipeDef", "Remove" + IMPLANT).findtext("removesHediff"),
                         IMPLANT)

    def test_inventory_exception_only_for_enhanced_cloak(self):
        cloak = (SOURCE / "Comps/CompEWStealthCloak.cs").read_text()
        progress = (SOURCE / "HediffComps/HediffComp_EWReconstitution.cs").read_text()
        # Never whitelist the action in the firing hook, or skip nearby enemies.
        self.assertIn("HostileInAlertRadius(wearer) || WearerActionBlocked(wearer)", cloak)
        self.assertIn("jobDef == JobDefOf.TakeInventory && EWInterference.Installed(wearer)",
                      cloak.split("private bool WearerActionBlocked", 1)[1])
        self.assertNotIn("TakeInventory", cloak.split("private bool WearerActionBlocked", 1)[0])
        self.assertIn("jobDef == JobDefOf.Open && wearer.Map?.Parent is EWInstallationSite", cloak)
        self.assertIn("(job.targetA.Thing is Fortified.Building_SurplusContainer or Building_EWCache) && EWInterference.Installed(wearer)", cloak)
        self.assertNotIn("JobDefOf.Open", cloak.split("private bool WearerActionBlocked", 1)[0])
        self.assertIn("GhostDefName ? 3f : 5f", cloak)
        self.assertRegex(progress, r"EWInterference\.Installed\(Pawn\)\s*\? 360\b")

    def test_archive_amounts_and_research_target(self):
        project = RESEARCH.find(f"./ResearchProjectDef[defName='{ARCHIVE_PROJECT}']")
        self.assertIsNotNone(project)
        for amount in (100, 250):
            item = definition("ThingDef", "DMS_EW_ArchiveMain" if amount == 250 else "DMS_EW_ArchiveCopy")
            effect = item.find("comps/li[@Class='DMS.ElectronicWarfare.CompProperties_EWArchive']")
            self.assertEqual(int(effect.findtext("points")), amount)
            self.assertEqual(effect.findtext("project"), project.findtext("defName"))
            self.assertEqual(effect.findtext("replacement"), "DMS_DataCache_Restricted")
            if amount == 250:
                self.assertEqual(3 * amount, int(project.findtext("knowledgeCost")))
        # Archive consumption is conditional on success, not a blanket second use effect.
        self.assertIsNone(DEFS.find(".//li[@Class='CompProperties_UseEffectDestroySelf']"))
        code = (GEAR / "CompUseEffect_EWArchive.cs").read_text()
        self.assertIn("PrerequisitesCompleted", code)
        self.assertIn("ResearchDiscoveryUtility.ForceDiscover", code)
        self.assertLess(code.index("KnowledgeUtility.AddProgressTo"), code.index("parent.SplitOff(1)"))

    def test_gate_is_opaque_and_terminal_is_the_only_hack_target(self):
        gate = definition("ThingDef", "DMS_EW_VaultGate")
        self.assertEqual(gate.findtext("passability"), "Impassable")
        self.assertEqual(gate.findtext("fillPercent"), "1")
        for key in ("useHitPoints", "destroyable", "building/claimable", "building/deconstructible"):
            self.assertEqual(gate.findtext(key), "false")
        self.assertIsNone(gate.find("comps/li[@Class='CompProperties_Hackable']"))
        terminal = definition("ThingDef", "DMS_EW_VaultTerminal")
        self.assertIsNotNone(terminal.find("comps/li[@Class='CompProperties_Hackable']"))
        code = (GEAR / "EWVault.cs").read_text()
        self.assertRegex(code, r"class Building_EWVaultGate\s*:\s*Building\s*\{")
        self.assertIn("RoofDefOf.RoofRockThick", code)
        self.assertIn("nameof(JumpUtility.ValidJumpTarget)", code)
        self.assertIn("authorized == (1 << terminals.Count) - 1", code)
        for field in ("gate", "bounds", "terminals", "authorized", "failed", "opened"):
            self.assertIn(f'Look(ref {field}, "{field}"', code)

    def test_language_coverage_and_substitutions(self):
        for kind in ("ThingDef", "HediffDef", "RecipeDef"):
            zh = ET.parse(LANG / "ChineseSimplified/DefInjected" / kind / FILE)
            for obj in DEFS.findall(kind):
                if obj.get("Abstract") == "True":
                    continue
                for child in ("label", "description", "jobString"):
                    if obj.find(child) is not None:
                        tag = obj.findtext("defName") + "." + child
                        self.assertTrue(zh.findtext(tag), tag)
        payloads = []
        for language in ("English", "ChineseSimplified"):
            language_data = ET.parse(LANG / language / "Keyed" / FILE).getroot()
            keys = {node.tag: sorted(re.findall(r"\{\d+\}", node.text)) for node in language_data}
            self.assertEqual(len(keys), len(language_data))
            payloads.append(keys)
        self.assertEqual(payloads[0], payloads[1])
        codes = "".join(file.read_text() for file in GEAR.glob("*.cs"))
        self.assertEqual(set(payloads[0]), set(re.findall(r'"(DMS\.EW\.[^"]+)"\.Translate\(', codes)))
