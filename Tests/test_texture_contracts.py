from pathlib import Path
import unittest
import xml.etree.ElementTree as ET

from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
TEXTURES = ROOT / "Textures"


class TextureContractTests(unittest.TestCase):
    def test_apparel_assets_have_real_transparency(self):
        paths = []
        for directory in (
            "Things/Apparel/DroneBelt_EW",
            "Things/Apparel/EW_Lance",
            "Things/Apparel/StealthCloak",
        ):
            paths.extend(
                path
                for path in (TEXTURES / directory).glob("apparel_*.png")
                if path.is_file()
            )

        self.assertEqual(24, len(paths))
        for path in paths:
            with Image.open(path) as image:
                self.assertEqual("RGBA", image.mode, path)
                alpha = image.getchannel("A")
                corners = (
                    alpha.getpixel((0, 0)),
                    alpha.getpixel((image.width - 1, 0)),
                    alpha.getpixel((0, image.height - 1)),
                    alpha.getpixel((image.width - 1, image.height - 1)),
                )
                self.assertIsNotNone(alpha.getbbox(), path)
                self.assertEqual((0, 0, 0, 0), corners, path)

    def test_worn_belt_keeps_horizontal_proportions(self):
        expected_ratios = {
            "south": (2.4, 3.3),
            "north": (2.8, 3.8),
        }
        for direction, (minimum, maximum) in expected_ratios.items():
            path = (
                TEXTURES
                / "Things"
                / "Apparel"
                / "DroneBelt_EW"
                / f"apparel_{direction}.png"
            )
            with Image.open(path) as image:
                left, top, right, bottom = image.getchannel("A").getbbox()
                ratio = (right - left) / (bottom - top)
                self.assertGreaterEqual(ratio, minimum, path)
                self.assertLessEqual(ratio, maximum, path)

    def test_worn_belt_uses_binary_pack_alpha(self):
        for direction in ("south", "north", "east"):
            path = (
                TEXTURES
                / "Things"
                / "Apparel"
                / "DroneBelt_EW"
                / f"apparel_{direction}.png"
            )
            with Image.open(path) as image:
                alpha = image.getchannel("A")
                histogram = alpha.histogram()
                visible = sum(histogram[1:])
                partial = sum(histogram[1:255])
                self.assertLessEqual(partial / visible, 0.05, path)

    def test_worn_belt_spans_the_vanilla_adult_waist_without_turning_jumps(self):
        # Waist slices from the vanilla Male torso, normalized to 256px.
        waist = {"south": (88, 166), "north": (88, 168), "east": (90, 154)}
        observed_centers = []
        for direction, (waist_left, waist_right) in waist.items():
            path = TEXTURES / f"Things/Apparel/DroneBelt_EW/apparel_{direction}.png"
            with Image.open(path) as image:
                self.assertEqual((256, 256), image.size, path)
                alpha = image.getchannel("A")
                left, top, right, bottom = alpha.getbbox()
                self.assertAlmostEqual(left, waist_left, delta=6, msg=path)
                self.assertAlmostEqual(right, waist_right, delta=6, msg=path)
                self.assertLessEqual(bottom - top, 42, path)
                waist_row = alpha.crop((left, 177, right, 178))
                self.assertGreater(sum(waist_row.histogram()[128:]), (right - left) * .8, path)
                observed_centers.append((top + bottom) / 2)
        self.assertLessEqual(max(observed_centers) - min(observed_centers), 8)

    def test_side_belt_pouches_stay_connected(self):
        path = TEXTURES / "Things/Apparel/DroneBelt_EW/apparel_east.png"
        with Image.open(path) as image:
            solid = image.getchannel("A").point(lambda alpha: 255 if alpha >= 128 else 0)
            start = solid.tobytes().find(b"\xff")
            self.assertGreaterEqual(start, 0, path)
            ImageDraw.floodfill(solid, (start % solid.width, start // solid.width), 128)
            self.assertEqual(
                0, solid.histogram()[255], "The side belt silhouette is disconnected"
            )

    def test_lance_shared_directional_sprites_use_the_normal_belt_layer(self):
        root = ET.parse(ROOT / "Defs/ThingDefs_Apparel/EW_Lances.xml")
        apparel = root.find(".//ThingDef[@Name='DMS_EW_LanceBase']/apparel")
        path = TEXTURES / apparel.findtext("wornGraphicPath")
        self.assertEqual("Belt", apparel.findtext("layers/li"))
        self.assertEqual("true", apparel.findtext("wornGraphicData/renderUtilityAsPack"))
        draw_data = apparel.find("drawData")
        self.assertIsNotNone(draw_data, "Otherwise Pack mode draws south behind the pawn")
        self.assertIsNone(draw_data.find(".//layer"))
        for direction in ("south", "east", "north"):
            self.assertTrue(path.with_name(f"{path.name}_{direction}.png").is_file())

    def test_lance_straps_share_the_vanilla_waist_anchor(self):
        directory = TEXTURES / "Things/Apparel/EW_Lance"
        holster_heights = []
        for direction, waist_center in (("south", 127), ("east", 122), ("north", 128)):
            path = directory / f"apparel_{direction}.png"
            with self.subTest(direction=direction), Image.open(path) as image:
                self.assertEqual((256, 256), image.size)
                alpha = image.getchannel("A")
                left, top, right, bottom = alpha.getbbox()
                self.assertAlmostEqual((left + right) / 2, waist_center, delta=4)
                strap = alpha.crop((left, 177, right, 178))
                self.assertGreater(strap.histogram()[255], (right - left) * .85)
                self.assertEqual(0, sum(alpha.histogram()[1:255]))
                if direction != "north":  # The rear shows the clasp, not the full holster.
                    holster_heights.append(bottom - top)
                    self.assertLessEqual(bottom - top, 76)
        self.assertEqual(2, len(holster_heights))
        self.assertAlmostEqual(*holster_heights, delta=6)

    def test_lance_rear_clasp_has_comparable_visible_area_to_the_holster(self):
        directory = TEXTURES / "Things/Apparel/EW_Lance"
        areas = {}
        for direction in ("south", "east", "north"):
            with Image.open(directory / f"apparel_{direction}.png") as image:
                areas[direction] = image.getchannel("A").histogram()[255]
        self.assertGreaterEqual(areas["north"], .8 * min(areas["south"], areas["east"]))
        self.assertLessEqual(areas["north"], max(areas["south"], areas["east"]))

    def test_cloak_icon_uses_the_same_front_view_as_south_overlay(self):
        icon = TEXTURES / "Things/Apparel/StealthCloak/icon.png"
        south = (
            TEXTURES
            / "Things/Apparel/StealthCloak/apparel_Female_south.png"
        )
        self.assertEqual(south.read_bytes(), icon.read_bytes())


if __name__ == "__main__":
    unittest.main()
