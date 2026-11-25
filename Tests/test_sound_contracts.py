from pathlib import Path
import unittest
import wave
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]


class SoundContractTests(unittest.TestCase):
    def setUp(self):
        path = ROOT / "Defs/SoundDefs/EW_Sounds.xml"
        self.assertTrue(path.is_file(), "The mod has no SoundDefs for its combat audio")
        self.defs = ET.parse(path).getroot()

    def clip(self, event, *, loop=False):
        sound = self.defs.find(f"SoundDef[defName='DMS_EW_{event}']")
        self.assertIsNotNone(sound, event)
        self.assertEqual("MapOnly", sound.findtext("context"))
        self.assertEqual(loop, sound.findtext("sustain") == "true")
        sub = sound.find("subSounds/li")
        self.assertEqual("false", sub.findtext("onCamera"))
        if loop:
            self.assertEqual("true", sub.findtext("sustainLoop"))
        grain = sub.find("grains/li[@Class='AudioGrain_Clip']")
        path = ROOT / "Sounds" / (grain.findtext("clipPath") + ".wav")
        with wave.open(str(path), "rb") as audio:
            self.assertEqual(1, audio.getnchannels(), path)
            self.assertEqual(2, audio.getsampwidth(), path)
            self.assertTrue(any(audio.readframes(audio.getnframes())), path)
            return audio.getnframes() / audio.getframerate()

    def test_drone_clips_fit_the_animated_flight_phases(self):
        self.assertAlmostEqual(1.0, self.clip("DroneTakeoff"))
        self.assertGreater(self.clip("DroneCruise", loop=True), 0.1)
        self.assertAlmostEqual(0.25, self.clip("DroneDescent"))

    def test_armor_impact_is_a_positional_one_shot(self):
        self.assertAlmostEqual(0.60, self.clip("LanceImpact"))

    def test_optic_marker_has_charging_aim_and_lock_clips(self):
        aim_sound = self.defs.find("SoundDef[defName='DMS_EW_OpticMarkerAim']")
        self.assertIsNotNone(aim_sound)
        self.assertEqual("true", aim_sound.findtext("sustain"))
        aim_path = ROOT / "Sounds" / (aim_sound.findtext("subSounds/li/grains/li/clipPath") + ".wav")
        with wave.open(str(aim_path), "rb") as audio:
            self.assertEqual(1, audio.getnchannels())
            self.assertEqual(2, audio.getsampwidth())
            self.assertAlmostEqual(0.55, audio.getnframes() / audio.getframerate())
        self.assertAlmostEqual(0.60, self.clip("OpticMarkerLock"))
