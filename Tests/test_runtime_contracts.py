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

    def test_stealth_cloak_persists_cooldown_and_cleans_up_on_unequip(self):
        source = (
            ROOT
            / "Source"
            / "DMS.ElectronicWarfare"
            / "Comps"
            / "CompEWStealthCloak.cs"
        ).read_text()
        self.assertIn("override void PostExposeData()", source)
        self.assertIn('Scribe_Values.Look(ref reconstitutionRemaining', source)
        self.assertIn("override void Notify_Unequipped(Pawn pawn)", source)
        self.assertIn("Props.alertRadius", source)


if __name__ == "__main__":
    unittest.main()
