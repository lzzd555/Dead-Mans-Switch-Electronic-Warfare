from pathlib import Path
import unittest

from PIL import Image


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
        for direction in ("south", "north"):
            path = (
                TEXTURES
                / "Things"
                / "Apparel"
                / "DroneBelt_EW"
                / f"apparel_{direction}.png"
            )
            with Image.open(path) as image:
                left, top, right, bottom = image.getchannel("A").getbbox()
                self.assertGreater((right - left) / (bottom - top), 2.5, path)

    def test_cloak_icon_uses_the_same_front_view_as_south_overlay(self):
        icon = TEXTURES / "Things/Apparel/StealthCloak/icon.png"
        south = (
            TEXTURES
            / "Things/Apparel/StealthCloak/apparel_Female_south.png"
        )
        self.assertEqual(south.read_bytes(), icon.read_bytes())


if __name__ == "__main__":
    unittest.main()
