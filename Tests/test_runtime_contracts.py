from pathlib import Path
import unittest
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]


class RuntimeContractTests(unittest.TestCase):
    def test_hediffs_with_custom_comps_use_hediff_with_comps(self):
        for path in (ROOT / "Defs" / "HediffDefs").glob("*.xml"):
            for hediff in ET.parse(path).getroot().iter("HediffDef"):
                comps = hediff.find("comps")
                if comps is not None and len(comps):
                    def_name = hediff.findtext("defName", path.name)
                    self.assertEqual(
                        "HediffWithComps",
                        hediff.findtext("hediffClass"),
                        f"{def_name} declares comps but cannot tick them",
                    )

    def test_drone_belt_uses_a_two_target_deployment_job(self):
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        verb = root.find(".//ThingDef[@Name='DMS_EW_BeltBase']/verbs/li")
        self.assertEqual("true", verb.findtext("targetable"))
        self.assertEqual("true", verb.findtext("targetParams/canTargetLocations"))
        source = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Verbs"
            / "Verb_LaunchEWBeacon.cs"
        ).read_text()
        self.assertIn("DMS_EW_DeployDrone", source)
        self.assertIn("targetB", source)
        self.assertIn("CurrentDestination", source)

        job = ET.parse(ROOT / "Defs" / "JobDefs" / "EW_Jobs.xml")
        self.assertEqual(
            "DMS.ElectronicWarfare.Jobs.JobDriver_EWDeployDrone",
            job.findtext(".//JobDef/driverClass"),
        )

    def test_drone_beacon_scans_immediately_after_spawn(self):
        source = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Comps"
            / "CompEWDroneBeacon.cs"
        ).read_text()
        self.assertIn("ScanAndApply();", source)
        self.assertIn("aura scan", source)

    def test_drone_deployment_has_half_second_warmup(self):
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        verb = root.find(".//ThingDef[@Name='DMS_EW_BeltBase']/verbs/li")
        self.assertEqual(0.5, float(verb.findtext("warmupTime")))

    def test_drone_beacon_is_selectable_and_damageable_without_blocking_cells(self):
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_DroneBeacons.xml")
        base = root.find(".//ThingDef[@Name='DMS_EW_BeaconBase']")
        self.assertEqual("true", base.findtext("selectable"))
        self.assertEqual("true", base.findtext("useHitPoints"))
        self.assertEqual("Standable", base.findtext("passability"))
        self.assertEqual("false", base.findtext("alwaysHaulable"))
        self.assertGreater(int(base.findtext("statBases/MaxHitPoints")), 0)
        self.assertEqual(0, float(base.findtext("statBases/Flammability")))

    def test_apparel_verbs_resolve_their_equipment_source(self):
        verb_paths = (
            "Verbs/Verb_LaunchEWBeacon.cs",
            "Verbs/Verb_UseEWLance.cs",
        )
        source_root = ROOT / "Source" / "DMS.ElectronicWarfare"
        for relative_path in verb_paths:
            source = (source_root / relative_path).read_text()
            self.assertTrue(
                "EquipmentSource" in source or "ReloadableCompSource" in source,
                relative_path,
            )
            self.assertNotIn("caster as ThingWithComps", source, relative_path)

    def test_drone_belt_uses_the_apparel_reloadable_owner_directly(self):
        source = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Verbs"
            / "Verb_LaunchEWBeacon.cs"
        ).read_text()
        self.assertIn("ReloadableCompSource", source)

    def test_drone_belt_uses_normal_waist_layer_with_shared_directional_sprites(self):
        root = ET.parse(
            ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml"
        )
        apparel = root.find(".//ThingDef[@Name='DMS_EW_BeltBase']/apparel")
        graphics = apparel.find("wornGraphicData")
        self.assertEqual("true", graphics.findtext("renderUtilityAsPack"))
        self.assertEqual("Belt", apparel.findtext("layers/li"))
        draw_data = apparel.find("drawData")
        # With no drawData, Pack mode draws South behind the pawn at layer -3.
        self.assertIsNotNone(draw_data)
        self.assertIsNone(draw_data.find(".//layer"))
        for direction in ("north", "south", "east", "west"):
            self.assertIsNone(graphics.find(f"{direction}/scale"), direction)
            self.assertIsNone(graphics.find(f"{direction}/offset"), direction)

    def test_stealth_cloak_keeps_progress_on_hediff_and_cleans_up_on_unequip(self):
        # Progress-bar model: the reconstitution progress is the severity of the
        # reconstitution hediff, which the engine saves with the pawn. The cloak comp
        # keeps no save state of its own and removes both hediffs on unequip.
        comp_root = ROOT / "Source" / "DMS.ElectronicWarfare"
        source = (comp_root / "Comps" / "CompEWStealthCloak.cs").read_text()
        self.assertNotIn("PostExposeData", source)
        self.assertNotIn("Scribe_", source)
        self.assertIn("reconstitution.Severity = 0f", source)
        self.assertIn("override void Notify_Unequipped(Pawn pawn)", source)
        self.assertIn("RemoveHediff(pawn, Props.cloakHediff)", source)
        self.assertIn("RemoveHediff(pawn, Props.reconstitutionHediff)", source)
        self.assertIn("Props.alertRadius", source)
        # Cloak breaks on any job outside the idle whitelist and while aiming or busy,
        # which covers auto-fire while holding position (it does not change the job).
        self.assertIn("jobDef != JobDefOf.Goto && jobDef != JobDefOf.Wait_Combat && jobDef != JobDefOf.Wait", source)
        self.assertIn("stance is Stance_Warmup || stance is Stance_Busy", source)

        progress = (comp_root / "HediffComps" / "HediffComp_EWReconstitution.cs").read_text()
        self.assertIn("parent.Severity = Mathf.Min(1f, parent.Severity + 1f / FullChargeTicks)", progress)
        self.assertNotIn("Scribe_", progress)

    def test_beacon_drone_item_reloads_and_crafts_drone_belts(self):
        beacons = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_DroneBeacons.xml")
        item = beacons.find(".//ThingDef[defName='DMS_EW_BeaconDrone']")
        self.assertIsNotNone(item)
        self.assertEqual("Things/Building/DroneBeacon/Beacon_Unlit", item.findtext("graphicData/texPath"))
        self.assertEqual("10", item.findtext("costList/Steel"))
        self.assertEqual("5", item.findtext("costList/Chemfuel"))
        self.assertEqual("1", item.findtext("costList/ComponentIndustrial"))
        self.assertEqual("TableMachining", item.findtext("recipeMaker/recipeUsers/li"))
        self.assertEqual("DMS_EW_Basis", item.findtext("recipeMaker/researchPrerequisite"))
        self.assertEqual("5000", item.findtext("statBases/WorkToMake"))

        belts = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        base = belts.find(".//ThingDef[@Name='DMS_EW_BeltBase']")
        self.assertEqual(
            {"Tungsteel": "40", "ComponentStamped": "2", "DMS_EW_BeaconDrone": "3", "ComponentSpacer": "2"},
            {child.tag: child.text for child in base.find("costList")},
        )
        self.assertEqual("15000", base.findtext("statBases/WorkToMake"))
        self.assertEqual("TableMachining", base.findtext("recipeMaker/recipeUsers/li"))
        reload_comp = base.find("comps/li[@Class='RimWorld.CompProperties_ApparelReloadable']")
        self.assertEqual("DMS_EW_BeaconDrone", reload_comp.findtext("ammoDef"))

    def test_research_tree_uses_mech_basis_and_dms_expeditional_tiers(self):
        research = ET.parse(ROOT / "Defs" / "ResearchProjectDefs" / "EW_Research.xml")
        projects = {rp.findtext("defName"): rp for rp in research.findall("ResearchProjectDef") if rp.findtext("defName")}
        self.assertEqual(
            {"DMS_EW_Basis", "DMS_EW_CooperativeIFF", "DMS_EW_BioSignal", "DMS_EW_GhostProject"},
            set(projects),
        )

        basis_prereqs = [li.text for li in projects["DMS_EW_Basis"].findall("prerequisites/li")]
        self.assertEqual(["DMS_MechBasis", "MicroelectronicsBasics"], basis_prereqs)

        for upgrade in ("DMS_EW_CooperativeIFF", "DMS_EW_BioSignal"):
            rp = projects[upgrade]
            self.assertEqual("DMS_ExpeditionalKnowledge", rp.findtext("tab"))
            self.assertEqual("DMS_Sealed", rp.findtext("knowledgeCategory"))
            self.assertEqual(["DMS_EW_Basis"], [li.text for li in rp.findall("prerequisites/li")])

        ghost = projects["DMS_EW_GhostProject"]
        self.assertEqual("DMS_ExpeditionalKnowledge", ghost.findtext("tab"))
        self.assertEqual("DMS_Restricted", ghost.findtext("knowledgeCategory"))
        self.assertEqual(["DMS_Hybrid"], [li.text for li in ghost.findall("prerequisites/li")])

        cloak = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_StealthCloak.xml")
        self.assertEqual("DMS_EW_GhostProject", cloak.findtext(".//recipeMaker/researchPrerequisite"))
        self.assertEqual(
            {"Polyester": "100", "Hyperweave": "50", "ComponentStamped": "2", "ComponentSpacer": "2"},
            {child.tag: child.text for child in cloak.find(".//ThingDef[defName='DMS_EW_Apparel_StealthCloak']/costList")},
        )
        ghost_recipe = ET.parse(ROOT / "Defs" / "RecipeDefs" / "EW_GhostRecipes.xml")
        self.assertEqual("DMS_EW_GhostProject", ghost_recipe.findtext(".//researchPrerequisite"))
        self.assertEqual(
            {
                "Artifuscle": "120",
                "Plasfiber": "80",
                "Tungsteel": "40",
                "ComponentStamped": "4",
                "ComponentSpacer": "4",
                "Neurocomputer": "1",
                "AIPersonaCore": "1",
            },
            {
                ingredient.findtext("filter/thingDefs/li"): ingredient.findtext("count")
                for ingredient in ghost_recipe.findall(".//RecipeDef[defName='DMS_Make_Ghost']/ingredients/li")
            },
        )

        patch = ET.parse(ROOT / "Patches" / "EW_OccultechCompat.xml")
        ops = {op.findtext("xpath"): [li.text for li in op.findall("value/li")] for op in patch.findall("Operation")}
        self.assertIn(
            "DMS_EW_GhostProject",
            ops['Defs/ThingDef[defName="DMS_DataCache_Restricted"]/comps/li[@Class="Fortified.CompProperties_UseEffect_DiscoverResearch"]/researchProjects'],
        )
        self.assertEqual(
            ["DMS_EW_CooperativeIFF", "DMS_EW_BioSignal"],
            ops['Defs/ThingDef[defName="DMS_DataCache_Sealed"]/comps/li[@Class="Fortified.CompProperties_UseEffect_DiscoverResearch"]/researchProjects'],
        )
        self.assertEqual(
            ["DMS_EW_GhostProject", "DMS_EW_CooperativeIFF", "DMS_EW_BioSignal"],
            ops['Defs/ThingDef[defName="DMS_ArchiveCasket"]/comps/li[@Class="DMS.CompProperties_UseEffect_UnsealArchive"]/researchProjects'],
        )

    def test_drone_beacons_use_12_cell_aura_and_relocation_contract(self):
        beacons = ET.parse(ROOT / "Defs" / "ThingDefs_Misc" / "EW_DroneBeacons.xml")
        for beacon in beacons.findall("ThingDef[@ParentName='DMS_EW_BeaconBase']"):
            comp = beacon.find("comps/li")
            self.assertEqual(12.0, float(comp.findtext("radius")))
            self.assertEqual(25.0, float(comp.findtext("relocateRange")))
            self.assertEqual(600, int(comp.findtext("relocateCooldownTicks")))

        auras = ET.parse(ROOT / "Defs" / "HediffDefs" / "EW_AuraEffects.xml")
        for hediff in auras.findall("HediffDef"):
            self.assertEqual(12.0, float(hediff.findtext("comps/li/radius")))

        beacon_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Comps" / "CompEWDroneBeacon.cs"
        ).read_text()
        self.assertIn("CompGetGizmosExtra()", beacon_src)
        self.assertIn("BeginRelocateTargeting", beacon_src)
        self.assertIn("LaunchRelocate", beacon_src)
        self.assertIn("relocateCooldownRemaining", beacon_src)

        flyer_src = (
            ROOT / "Source" / "DMS.ElectronicWarfare" / "Flight" / "EWDroneFlyer.cs"
        ).read_text()
        self.assertIn("carriedAgeTicks++", flyer_src)
        self.assertIn("RestoreRelocatedState", flyer_src)


if __name__ == "__main__":
    unittest.main()
