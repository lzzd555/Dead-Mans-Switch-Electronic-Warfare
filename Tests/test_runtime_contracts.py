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

    def test_drone_belt_accepts_a_location_target(self):
        root = ET.parse(ROOT / "Defs" / "ThingDefs_Apparel" / "EW_DroneBelts.xml")
        verb = root.find(".//ThingDef[@Name='DMS_EW_BeltBase']/verbs/li")
        self.assertEqual("true", verb.findtext("targetable"))

    def test_apparel_verbs_resolve_their_equipment_source(self):
        verb_paths = (
            "Verbs/Verb_LaunchEWBeacon.cs",
            "Verbs/Verb_UseEWLance.cs",
        )
        source_root = ROOT / "Source" / "DMS.ElectronicWarfare"
        for relative_path in verb_paths:
            source = (source_root / relative_path).read_text()
            self.assertIn("EquipmentSource", source, relative_path)
            self.assertNotIn("caster as ThingWithComps", source, relative_path)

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
