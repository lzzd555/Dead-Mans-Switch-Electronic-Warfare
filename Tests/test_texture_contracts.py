from colorsys import rgb_to_hsv
from pathlib import Path
from hashlib import sha256
from statistics import median
from struct import iter_unpack
import unittest
import xml.etree.ElementTree as ET

from PIL import Image, ImageChops, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
TEXTURES = ROOT / "Textures"
DIRECTIONS = ("south", "east", "north")
UPSCALED_APPAREL_SIZE = (512, 512)


def waist_variants(def_file, base_name):
    defs = ET.parse(ROOT / "Defs/ThingDefs_Apparel" / def_file)
    base = defs.find(f"ThingDef[@Name='{base_name}']/apparel")
    base_worn = base.findtext("wornGraphicPath") if base is not None else None
    for item in defs.findall(f"ThingDef[@ParentName='{base_name}']"):
        worn = item.findtext("apparel/wornGraphicPath", base_worn)
        if worn:
            yield TEXTURES / worn, TEXTURES / (item.findtext("graphicData/texPath") + ".png")


def belt_variants():
    return waist_variants("EW_DroneBelts.xml", "DMS_EW_BeltBase")


def worn_path(prefix, direction):
    return prefix.with_name(f"{prefix.name}_{direction}.png")


def light_hues(image):
    hues = []
    for red, green, blue, alpha in iter_unpack("4B", image.convert("RGBA").tobytes()):
        if alpha >= 224 and max(red, green, blue) >= 135 and max(red, green, blue) - min(red, green, blue) >= 65:
            hues.append(rgb_to_hsv(red, green, blue)[0])
    return hues


class TextureContractTests(unittest.TestCase):
    def test_ghost_tiny_portrait_is_a_transparent_close_up(self):
        story = ET.parse(ROOT / "Defs/WorldOps/EW_GhostStoryteller.xml").find("StorytellerDef")
        with Image.open(TEXTURES / (story.findtext("portraitTiny") + ".png")) as icon:
            self.assertEqual(icon.mode, "RGBA")
            self.assertEqual(icon.size, (116, 124))
            alpha = icon.getchannel("A").histogram()
            self.assertGreater(alpha[0], 0)
            # The original scaled-down bust occupied only 56% of the canvas.
            self.assertGreater(sum(alpha[240:]), icon.width * icon.height * 0.8)

    def test_nartex_compat_is_optional_and_only_repoints_ghost_head_graphics(self):
        patch_path = ROOT / "Patches/EW_GhostNARTexCompat.xml"
        self.assertTrue(patch_path.is_file(), patch_path)
        patch = ET.parse(patch_path).getroot()
        find_mod = patch.find("Operation[@Class='PatchOperationFindMod']")
        self.assertIsNotNone(find_mod)
        # PatchOperationFindMod matches About.xml display names (Verse.ModLister.
        # HasActiveModByName-style exact compare), never packageIds - a packageId
        # here silently no-ops the whole patch (2026-12-11 in-game finding).
        self.assertEqual(
            "The Dead Man's Switch - Synthetic - [NL]FA Retexture",
            find_mod.findtext("mods/li"),
        )
        expected_path = "Things/Synthroid/Ghost/NARTex/head"
        replacements = find_mod.findall(
            "match/operations/li[@Class='PatchOperationReplace']"
        )
        self.assertEqual(3, len(replacements))
        replacements_by_xpath = {
            operation.findtext("xpath"): operation.find("value")[0].text
            for operation in replacements
        }
        self.assertEqual(
            "Things/Synthroid/Ghost/NARTex/icon",
            replacements_by_xpath["Defs/ThingDef[defName='DMS_Mech_Ghost']/uiIconPath"],
        )
        for xpath, value in replacements_by_xpath.items():
            if xpath.endswith("texPath"):
                self.assertEqual(expected_path, value)
                self.assertIn("DMS_Mech_Ghost", xpath)

    def test_nartex_ghost_has_four_rgba_head_textures(self):
        head = TEXTURES / "Things/Synthroid/Ghost/NARTex"
        for direction in ("south", "east", "west", "north"):
            path = head / f"head_{direction}.png"
            self.assertTrue(path.is_file(), path)
            with Image.open(path) as image:
                self.assertEqual("RGBA", image.mode, path)
                self.assertEqual((512, 512), image.size, path)
                self.assertIsNotNone(image.getchannel("A").getbbox(), path)
                self.assertEqual((0, 0, 0, 0), image.getpixel((0, 0)), path)
        with Image.open(head / "icon.png") as icon:
            self.assertEqual("RGBA", icon.mode)
            self.assertEqual((256, 256), icon.size)
            self.assertIsNotNone(icon.getchannel("A").getbbox())
        self.assertEqual(
            "a262c64d31235c4ec0f5ececc646dfeba688ffbf1b5566ba44fc1aeb5016e323",
            sha256((head / "head_north.png").read_bytes()).hexdigest(),
        )

    def test_syn_fa_ghost_hair_layers_are_complete(self):
        hair = TEXTURES / "Things/Pawn/Ghost/Hair"
        for stem in ("Default", "hair-back", "hair-up"):
            for direction in ("south", "east", "west", "north"):
                path = hair / f"{stem}_{direction}.png"
                self.assertTrue(path.is_file(), path)
                with Image.open(path) as image:
                    self.assertEqual("RGBA", image.mode, path)
                    self.assertEqual((512, 512), image.size, path)
                    if not (stem == "hair-up" and direction == "south"):
                        self.assertIsNotNone(image.getchannel("A").getbbox(), path)
        with Image.open(hair / "Default_south.png") as south, \
                Image.open(hair / "Default_west.png") as west, \
                Image.open(hair / "Default_north.png") as north, \
                Image.open(TEXTURES / "Things/Synthroid/Ghost/head_north.png") as ghost_north:
            self.assertEqual((113, 113, 113, 255), south.getpixel((314, 232)))
            self.assertEqual((104, 104, 104, 255), west.getpixel((278, 245)))
            self.assertNotEqual(ghost_north.convert("RGBA").tobytes(), north.convert("RGBA").tobytes())
            self.assertEqual((113, 113, 113, 255), north.getpixel((340, 210)))
            north_pixels = north.convert("RGBA").load()
            self.assertGreater(
                sum(
                    north_pixels[x, y][3] > 15
                    and north_pixels[x, y][2] > north_pixels[x, y][0] + 30
                    for y in range(north.height)
                    for x in range(north.width)
                ),
                10000,
            )
        approved_defaults = {
            "Default_south.png": "1e9366b6877fd6f66f97a0d9ad3d9c30b47be966d7dde34ab5ef4f85e6f07682",
            "Default_east.png": "846355c1532bc0306b89cc303b31c9ee2888331be7dce6014840ce78af3c8353",
            "Default_west.png": "00b3c04feb1e48ed2761b26cb1c056fe271570e976654a8fba816bae11b8fd08",
            "Default_north.png": "a262c64d31235c4ec0f5ececc646dfeba688ffbf1b5566ba44fc1aeb5016e323",
        }
        for filename, expected in approved_defaults.items():
            self.assertEqual(expected, sha256((hair / filename).read_bytes()).hexdigest(), filename)
        for stem in ("hair-back", "hair-up"):
            with Image.open(hair / f"{stem}_east.png") as east, \
                    Image.open(hair / f"{stem}_west.png") as west:
                self.assertEqual(east.convert("RGBA").tobytes(), west.convert("RGBA").tobytes())
        original_hashes = {
            "hair-back_south.png": "c877477d6b524db903a83215ac4018f87a974663954fa5d48406fe1f1154abd3",
            "hair-back_east.png": "e3b6bb8cc3b57440fd58e5e4968b8ef8609ce3be63a2afabe39a49a014228da9",
            "hair-back_north.png": "c0af99349cc5afd58bb97e8f56c5a9b9a20b82d116b394c3905839643f8f5fda",
            "hair-up_south.png": "b262bd68d44f93637b9949caf7ff7ce0b6b6ed839c3a2468681952b215ec4d95",
            "hair-up_east.png": "5865d98537f5191c623c9d5c6fc9d91d3a6f880cbb045d2771d4e51303410e55",
            "hair-up_north.png": "36001d67df6adcef0be95c73378c9831282926bd0a82245dd0e51448a4d8751d",
        }
        for filename, expected in original_hashes.items():
            self.assertEqual(expected, sha256((hair / filename).read_bytes()).hexdigest(), filename)

    def test_syn_fa_ghost_brows_are_complete(self):
        brows = TEXTURES / "Things/Pawn/Ghost/Brows/Normal/Unisex"

        # The extracted brows become the FA BrowTypeDef art: three shapes the
        # Lady animation set requests (normal/flat/angled) for the two canvas
        # directions FA itself renders (west mirrors east, north shows no face).
        for shape in ("normal", "flat", "angled"):
            for direction in ("south", "east"):
                path = brows / f"{shape}_{direction}.png"
                self.assertTrue(path.is_file(), path)
                with Image.open(path) as image:
                    self.assertEqual("RGBA", image.mode, path)
                    self.assertEqual((512, 512), image.size, path)
                    bbox = image.getchannel("A").getbbox()
                    self.assertIsNotNone(bbox, path)
                    expected_boxes = {
                        "south": {
                            "normal": (205, 250, 306, 258),
                            "flat": (203, 250, 308, 258),
                            "angled": (207, 251, 305, 261),
                        },
                        "east": {
                            "normal": (287, 249, 314, 256),
                            "flat": (287, 248, 313, 253),
                            "angled": (286, 250, 313, 259),
                        },
                    }
                    self.assertEqual(expected_boxes[direction][shape], bbox, (path, bbox))
        for direction in ("south", "east"):
            shapes = {
                shape: Image.open(brows / f"{shape}_{direction}.png").convert("RGBA")
                for shape in ("normal", "flat", "angled")
            }
            for left, right in (
                ("normal", "flat"),
                ("flat", "angled"),
                ("normal", "angled"),
            ):
                self.assertIsNotNone(
                    ImageChops.difference(shapes[left], shapes[right]).getbbox(alpha_only=False),
                    f"{direction} {left}/{right} brows must be distinct dynamic shapes",
                )
        with Image.open(brows / "normal_south.png") as south:
            bbox = south.getchannel("A").getbbox()
            self.assertEqual((205, 250, 306, 258), bbox)
            self.assertGreater(
                sum(1 for p in south.convert("RGBA").get_flattened_data() if p[3] > 15), 60
            )
        with Image.open(brows / "normal_east.png") as east:
            bbox = east.getchannel("A").getbbox()
            self.assertEqual((287, 249, 314, 256), bbox)
        # The brows are baked in Ghost purple (the extracted Lady pixels were
        # un-dyed near-black); with colorMode pinned to whiteColor the purple
        # must live in the texture itself, so every solid pixel stays purple.
        for shape in ("normal", "flat", "angled"):
            for direction in ("south", "east"):
                with Image.open(brows / f"{shape}_{direction}.png") as image:
                    solid = [
                        p
                        for p in image.convert("RGBA").get_flattened_data()
                        if p[3] > 100
                    ]
                    self.assertTrue(solid, f"{shape}_{direction}.png has no solid pixels")
                    for r, g, b, _ in solid:
                        self.assertGreater(b, r + 25, f"{shape}_{direction}.png has un-dyed brow pixels")

    def test_ghost_clips_stay_on_one_side(self):
        head = TEXTURES / "Things/Synthroid/Ghost"
        west_path = head / "head_west.png"
        self.assertTrue(west_path.is_file(), "Ghost needs a dedicated west sprite for its asymmetric hair clips")
        with Image.open(head / "head_east.png") as east, Image.open(west_path) as west_texture:
            # The HumanlikeMech head mesh flips the west texture in game.
            west = west_texture.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            mirrored_east = east.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            self.assertEqual(east.size, west.size)
            self.assertEqual(mirrored_east.getchannel("A").tobytes(), west.getchannel("A").tobytes())
            side_lock = (211, 215, 244, 262)
            # The flipped Lady reference has about 235 solid pixels per clip and 23 px between their centers.
            def is_hair(point):
                red, green, blue, alpha = mirrored_east.getpixel(point)
                return alpha == 255 and blue > red + 8 and blue > green + 20

            for top, bottom, center in ((215, 239, (224, 227)), (239, 262, (229, 250))):
                with self.subTest(center=center):
                    core = [(x, y) for y in range(top, bottom) for x in range(side_lock[0], side_lock[2])
                            if west.getpixel((x, y)) == (113, 113, 113, 255)
                            and west.getpixel((x, y)) != mirrored_east.getpixel((x, y))]
                    self.assertTrue(200 <= len(core) <= 265, "Each clip should have the visual weight of Lady's clips")
                    for axis, expected in enumerate(center):
                        self.assertAlmostEqual(sum(point[axis] for point in core) / len(core), expected, delta=2)
                    self.assertTrue(any(not is_hair((x - 1, y)) for x, y in core),
                                    "The faceward end of each clip should meet the hairline without a gap")
            edited = ImageChops.difference(mirrored_east, west)
            for y in range(side_lock[1], side_lock[3]):
                for x in range(side_lock[0], side_lock[2]):
                    if edited.getpixel((x, y)) != (0, 0, 0, 0):
                        self.assertTrue(is_hair((x, y)), f"The clips should stay on purple hair at ({x}, {y})")
            edited.paste(0, side_lock)
            self.assertIsNone(edited.getbbox(alpha_only=False), "Pixels outside the side lock should remain unchanged")

    def test_apparel_assets_have_real_transparency(self):
        paths = [
            worn_path(prefix, direction)
            for prefix, _ in belt_variants()
            for direction in DIRECTIONS
        ]
        paths.extend(
            (
                TEXTURES / "Things/Apparel/EW_Lance/Lance_OpticMarker_Worn_east.png",
                TEXTURES / "Things/Apparel/EW_Lance/Lance_TurretHijacker_Worn_east.png",
            )
        )
        paths.extend((TEXTURES / "Things/Apparel/StealthCloak").glob("apparel_*.png"))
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

    def test_worn_belts_and_cloak_use_upscaled_canvases(self):
        paths = [
            worn_path(prefix, direction)
            for prefix, _ in belt_variants()
            for direction in DIRECTIONS
        ]
        paths.extend(
            (TEXTURES / "Things/Apparel/StealthCloak").glob("apparel_*.png")
        )
        self.assertEqual(33, len(paths))
        for path in paths:
            with self.subTest(path=path), Image.open(path) as image:
                self.assertEqual(UPSCALED_APPAREL_SIZE, image.size, path)
                self.assertEqual("RGBA", image.mode, path)

    def test_each_waist_item_has_its_own_three_worn_sprites(self):
        # 2026-11-29: optic-lock merged into fire-control and photonic-blind into
        # jamming (7 -> 5 belts), and the two RightHand one-shot lances dropped their
        # worn pawn sprites (only the 5 drone belts keep 3-direction worn sprites).
        items = list(belt_variants())
        self.assertEqual(5, len(items))
        self.assertEqual(5, len({prefix for prefix, _ in items}))
        for direction in DIRECTIONS:
            sprites = set()
            for prefix, _ in items:
                with Image.open(worn_path(prefix, direction)) as image:
                    sprites.add(image.tobytes())
            self.assertEqual(5, len(sprites), direction)

    def test_optic_and_turret_lances_use_side_only_worn_sprites(self):
        for stem in ("Lance_OpticMarker", "Lance_TurretHijacker"):
            icon = TEXTURES / f"Things/Apparel/EW_Lance/{stem}.png"
            east = TEXTURES / f"Things/Apparel/EW_Lance/{stem}_Worn_east.png"
            self.assertTrue(icon.is_file())
            self.assertTrue(east.is_file())
            with Image.open(icon) as icon_img, Image.open(east) as east_img:
                self.assertEqual("RGBA", east_img.mode)
                self.assertEqual((256, 256), east_img.size)
                self.assertEqual(0, sum(east_img.getchannel("A").histogram()[1:255]))
                delta = abs(median(light_hues(east_img)) - median(light_hues(icon_img)))
                self.assertLess(min(delta, 1 - delta), .02)
            for direction in ("south", "north"):
                self.assertFalse(
                    (TEXTURES / f"Things/Apparel/EW_Lance/{stem}_Worn_{direction}.png").exists()
                )
        with (
            Image.open(TEXTURES / "Things/Apparel/EW_Lance/Lance_OpticMarker_Worn_east.png") as optic_east,
            Image.open(TEXTURES / "Things/Apparel/EW_Lance/Lance_TurretHijacker_Worn_east.png") as turret_east,
        ):
            self.assertEqual(optic_east.getchannel("A").tobytes(), turret_east.getchannel("A").tobytes())
            self.assertNotEqual(optic_east.tobytes(), turret_east.tobytes())

    def test_worn_lights_match_each_items_preview(self):
        for prefix, preview in belt_variants():
            with Image.open(preview) as icon:
                reference = median(light_hues(icon))
            for direction in DIRECTIONS:
                path = worn_path(prefix, direction)
                with self.subTest(item=preview.stem, direction=direction), Image.open(path) as image:
                    hues = light_hues(image)
                    self.assertGreaterEqual(len(hues), 10, path)
                    delta = abs(median(hues) - reference)
                    self.assertLess(min(delta, 1 - delta), .02, path)

    def test_worn_belt_keeps_horizontal_proportions(self):
        expected_ratios = {
            "south": (2.4, 3.3),
            "north": (2.8, 3.8),
        }
        for prefix, _ in belt_variants():
            for direction, (minimum, maximum) in expected_ratios.items():
                path = worn_path(prefix, direction)
                with Image.open(path) as image:
                    left, top, right, bottom = (
                        image.getchannel("A")
                        .point(lambda value: 255 if value >= 128 else 0)
                        .getbbox()
                    )
                    ratio = (right - left) / (bottom - top)
                    self.assertGreaterEqual(ratio, minimum, path)
                    self.assertLessEqual(ratio, maximum, path)

    def test_worn_belt_uses_antialiased_pack_alpha(self):
        for prefix, _ in belt_variants():
            for direction in DIRECTIONS:
                path = worn_path(prefix, direction)
                with Image.open(path) as image:
                    alpha = image.getchannel("A")
                    histogram = alpha.histogram()
                    self.assertGreater(sum(histogram[1:255]), 500, path)
                    self.assertGreater(
                        len([level for level in histogram[1:255] if level]),
                        24,
                        path,
                    )

    def test_worn_belt_spans_the_vanilla_adult_waist_without_turning_jumps(self):
        # Waist slices from the vanilla Male torso, normalized to 512px.
        waist = {"south": (176, 332), "north": (176, 336), "east": (180, 308)}
        for prefix, _ in belt_variants():
            observed_centers = []
            for direction, (waist_left, waist_right) in waist.items():
                path = worn_path(prefix, direction)
                with Image.open(path) as image:
                    self.assertEqual(UPSCALED_APPAREL_SIZE, image.size, path)
                    alpha = image.getchannel("A").point(
                        lambda value: 255 if value >= 128 else 0
                    )
                    left, top, right, bottom = alpha.getbbox()
                    self.assertAlmostEqual(left, waist_left, delta=12, msg=path)
                    self.assertAlmostEqual(right, waist_right, delta=12, msg=path)
                    self.assertLessEqual(bottom - top, 84, path)
                    waist_row = alpha.crop((left, 354, right, 355))
                    self.assertGreater(sum(waist_row.histogram()[128:]), (right - left) * .8, path)
                    observed_centers.append((top + bottom) / 2)
            self.assertLessEqual(max(observed_centers) - min(observed_centers), 16, prefix)

    def test_side_belt_pouches_stay_connected(self):
        for prefix, _ in belt_variants():
            path = worn_path(prefix, "east")
            with Image.open(path) as image:
                solid = image.getchannel("A").point(
                    lambda value: 255 if value >= 128 else 0
                )
                start = solid.tobytes().index(255)
                ImageDraw.floodfill(solid, (start % solid.width, start // solid.width), 128)
                self.assertEqual(0, solid.histogram()[255], path)

    def test_lance_directional_sprites_use_the_normal_belt_layer(self):
        root = ET.parse(ROOT / "Defs/ThingDefs_Apparel/EW_Lances.xml")
        apparel = root.find(".//ThingDef[@Name='DMS_EW_LanceBase']/apparel")
        self.assertEqual("Belt", apparel.findtext("layers/li"))
        self.assertEqual("true", apparel.findtext("wornGraphicData/renderUtilityAsPack"))
        draw_data = apparel.find("drawData")
        self.assertIsNotNone(draw_data, "Otherwise Pack mode draws south behind the pawn")
        self.assertIsNone(draw_data.find(".//layer"))

    def test_right_hand_lances_have_no_worn_sprites(self):
        # The two melee one-shot lances stay on RightHand and are not rendered on
        # the pawn. Waist-hung ranged lances get their own side-only worn sprites.
        defs = ET.parse(ROOT / "Defs/ThingDefs_Apparel/EW_Lances.xml")
        for def_name, stem in (
            ("DMS_EW_Lance_ServoFuser", "Lance_ServoFuser"),
            ("DMS_EW_Lance_ProtocolOverrider", "Lance_ProtocolOverrider"),
        ):
            item = defs.find(f"ThingDef[defName='{def_name}']")
            self.assertIsNotNone(item, def_name)
            self.assertIsNone(item.find("apparel/wornGraphicPath"), def_name)
            for direction in DIRECTIONS:
                self.assertFalse(
                    (TEXTURES / f"Things/Apparel/EW_Lance/{stem}_Worn_{direction}.png").exists(),
                    f"{stem}_Worn_{direction}.png",
                )
            icon_path = TEXTURES / (item.findtext("graphicData/texPath") + ".png")
            self.assertTrue(icon_path.is_file(), icon_path)
            with Image.open(icon_path) as image:
                self.assertEqual("RGBA", image.mode, icon_path)
                self.assertEqual((256, 256), image.size, icon_path)
                alpha = image.getchannel("A")
                self.assertIsNotNone(alpha.getbbox(), icon_path)
                for corner in ((0, 0), (255, 0), (0, 255), (255, 255)):
                    self.assertEqual(0, alpha.getpixel(corner), (icon_path, corner))

    def test_cloak_generic_worn_sprites_match_female_variants(self):
        cloak = TEXTURES / "Things/Apparel/StealthCloak"
        for direction in DIRECTIONS:
            generic = cloak / f"apparel_{direction}.png"
            female = cloak / f"apparel_Female_{direction}.png"
            with self.subTest(direction=direction):
                self.assertEqual(female.read_bytes(), generic.read_bytes())

    def test_cloak_front_opening_is_clear_below_the_shaded_collar(self):
        cloak = TEXTURES / "Things/Apparel/StealthCloak"
        for body, collar_y in (
            ("Thin", 175), ("Female", 165), ("Male", 174), ("Fat", 153), ("Hulk", 122),
        ):
            path = cloak / f"apparel_{body}_south.png"
            with self.subTest(body=body), Image.open(path) as image:
                alpha = image.getchannel("A")
                # The folded collar now closes below the chin. The slit widens below it.
                self.assertIsNone(alpha.crop((255, 266, 257, 288)).getbbox())
                self.assertIsNone(alpha.crop((250, 288, 262, 365)).getbbox())
                red, green, blue, opacity = image.getpixel((256, collar_y))
                self.assertGreaterEqual(opacity, 224)
                self.assertLess(max(red, green, blue), 64)

    def test_cloak_clasps_sit_below_the_chin_and_match_in_profile(self):
        cloak = TEXTURES / "Things/Apparel/StealthCloak"

        def silver_pixels(filename):
            with Image.open(cloak / filename) as image:
                # Neutral metal on the upper panels, excluding the cyan traces and pouch.
                pixels = image.load()
                return [
                    (x, y)
                    for y in range(100, 300)
                    for x in range(image.width)
                    if min(pixels[x, y]) >= 130
                ]

        icon = silver_pixels("icon.png")
        self.assertEqual({True, False}, {x < 256 for x, y in icon})
        self.assertTrue(all(y > 210 for x, y in icon))

        for body in ("Thin", "Female", "Male", "Fat", "Hulk"):
            with self.subTest(body=body):
                front = silver_pixels(f"apparel_{body}_south.png")
                side = silver_pixels(f"apparel_{body}_east.png")
                self.assertFalse(silver_pixels(f"apparel_{body}_north.png"))
                self.assertTrue(side)
                # On the 512 canvas the adult average head ends at y=240.
                self.assertTrue(all(y > 240 for x, y in front + side))
                for left in (True, False):
                    tab = [y for x, y in front if (x < 256) == left]
                    self.assertTrue(tab)
                    self.assertAlmostEqual(median(tab), median(y for x, y in side), delta=4)

    def test_cloak_side_and_back_have_no_baked_body_shadow(self):
        cloak = TEXTURES / "Things/Apparel/StealthCloak"
        for body, direction, point in (
            ("Thin", "east", (186, 240)),
            ("Female", "east", (140, 220)),
            ("Female", "east", (335, 418)),
            ("Male", "east", (142, 220)),
            ("Fat", "east", (85, 245)),
            ("Hulk", "east", (103, 237)),
            ("Male", "north", (140, 246)),
            ("Fat", "north", (118, 219)),
            ("Hulk", "north", (423, 300)),
        ):
            path = cloak / f"apparel_{body}_{direction}.png"
            with self.subTest(body=body, direction=direction), Image.open(path) as image:
                self.assertEqual(0, image.getchannel("A").getpixel(point), (path, point))

    def test_cloak_side_covers_vanilla_shoulder_and_waist(self):
        cloak = TEXTURES / "Things/Apparel/StealthCloak"
        # Sample the original 1.7 Hulk/Fat/Male/Female body on the worn canvas.
        # These points used to show bare body through the east sprite.
        for body, points in (
            ("Female", ((192, 240), (165, 328), (300, 408), (285, 427))),
            ("Male", ((177, 219), (179, 248))),
            ("Fat", ((119, 245), (100, 313))),
            ("Hulk", ((144, 237), (137, 313))),
        ):
            path = cloak / f"apparel_{body}_east.png"
            with self.subTest(body=body), Image.open(path) as image:
                alpha = image.getchannel("A")
                for point in points:
                    self.assertGreaterEqual(alpha.getpixel(point), 224, (path, point))

    def test_cloak_supports_each_body_type_with_dms_fit_bounds(self):
        expected = {
            "Thin": {
                "south": (150, 146, 362, 472),
                "east": (104, 142, 356, 474),
                "north": (141, 148, 371, 488),
            },
            "Female": {
                "south": (101, 132, 406, 486),
                "east": (83, 132, 354, 486),
                "north": (106, 132, 406, 487),
            },
            "Male": {
                "south": (108, 150, 404, 478),
                "east": (90, 128, 380, 464),
                "north": (106, 150, 406, 474),
            },
            "Fat": {
                "south": (44, 126, 468, 469),
                "east": (30, 122, 426, 506),
                "north": (43, 134, 469, 500),
            },
            "Hulk": {
                "south": (76, 98, 436, 510),
                "east": (58, 102, 420, 512),
                "north": (78, 104, 434, 512),
            },
        }
        cloak = TEXTURES / "Things/Apparel/StealthCloak"
        for body, directions in expected.items():
            for direction, expected_box in directions.items():
                path = cloak / f"apparel_{body}_{direction}.png"
                with self.subTest(body=body, direction=direction), Image.open(path) as image:
                    visible = image.getchannel("A").point(
                        lambda value: 255 if value >= 128 else 0
                    )
                    actual_box = visible.getbbox()
                    for actual, target in zip(actual_box, expected_box):
                        self.assertAlmostEqual(actual, target, delta=20, msg=path)

    def test_cloak_retains_fabric_at_fit_anchors(self):
        anchors = {
            "Thin": {
                "south": [(228, 229), (280, 229), (228, 303), (281, 303), (229, 362), (282, 362)],
                "east": [(207, 240), (231, 234), (282, 234), (211, 306), (264, 306), (196, 362), (249, 362)],
                "north": [(229, 230), (281, 230), (229, 304), (282, 304), (231, 363), (283, 363)],
            },
            "Female": {
                "south": [(220, 221), (289, 221), (221, 304), (286, 304), (208, 370), (303, 370)],
                "east": [(220, 224), (281, 224), (209, 308), (285, 308), (183, 375), (259, 375)],
                "north": [(220, 221), (289, 221), (222, 304), (287, 304), (208, 370), (303, 370)],
            },
            "Male": {
                "south": [(155, 246), (201, 232), (304, 232), (203, 306), (303, 306), (213, 364), (296, 364)],
                "east": [(211, 225), (297, 225), (215, 298), (296, 298), (210, 356), (275, 356)],
                "north": [(155, 246), (201, 230), (305, 230), (203, 304), (303, 304), (213, 362), (296, 362)],
            },
            "Fat": {
                "south": [(192, 216), (323, 216), (176, 301), (336, 301), (177, 368), (337, 368)],
                "east": [(182, 220), (312, 220), (162, 308), (315, 308), (171, 376), (323, 376)],
                "north": [(134, 219), (190, 224), (320, 224), (173, 310), (333, 310), (174, 377), (334, 377)],
            },
            "Hulk": {
                "south": [(110, 245), (402, 245), (184, 205), (326, 205), (182, 312), (326, 312), (201, 396), (306, 396)],
                "east": [(225, 219), (314, 219), (192, 322), (312, 322), (164, 402), (263, 402)],
                "north": [(110, 245), (405, 300), (184, 212), (326, 212), (182, 318), (327, 318), (201, 402), (306, 402)],
            },
        }
        cloak = TEXTURES / "Things/Apparel/StealthCloak"
        for body, directions in anchors.items():
            for direction, points in directions.items():
                path = cloak / f"apparel_{body}_{direction}.png"
                with self.subTest(body=body, direction=direction), Image.open(path) as image:
                    alpha = image.getchannel("A")
                    for point in points:
                        self.assertGreaterEqual(alpha.getpixel(point), 128, (path, point))

    def test_hulk_back_matches_the_front_outer_silhouette(self):
        cloak = TEXTURES / "Things/Apparel/StealthCloak"
        with (
            Image.open(cloak / "apparel_Hulk_south.png") as front,
            Image.open(cloak / "apparel_Hulk_north.png") as back,
        ):
            front_outline = front.getchannel("A").transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            back_outline = back.getchannel("A")
            front_outline = front_outline.point(lambda value: 255 if value >= 128 else 0)
            back_outline = back_outline.point(lambda value: 255 if value >= 128 else 0)
            for y in (160, 185, 210, 250, 300, 360, 420, 450, 480, 500):
                with self.subTest(y=y):
                    front_edges = front_outline.crop((0, y, front.width, y + 1)).getbbox()
                    back_edges = back_outline.crop((0, y, back.width, y + 1)).getbbox()
                    self.assertIsNotNone(front_edges)
                    self.assertIsNotNone(back_edges)
                    self.assertAlmostEqual(front_edges[0], back_edges[0], delta=4)
                    self.assertAlmostEqual(front_edges[2], back_edges[2], delta=4)

    def test_hulk_back_outer_edge_has_no_waist_kink(self):
        path = TEXTURES / "Things/Apparel/StealthCloak/apparel_Hulk_north.png"
        with Image.open(path) as image:
            mask = image.getchannel("A").point(
                lambda value: 255 if value >= 128 else 0
            )
        # Sample the flare above the hem, where the edge is meant to stay smooth.
        rows = (240, 280, 320, 360, 400, 440)
        left = []
        right = []
        for y in rows:
            row_box = mask.crop((0, y, mask.width, y + 1)).getbbox()
            self.assertIsNotNone(row_box, (path, y))
            left.append(row_box[0])
            right.append(row_box[2])
        for edge in (left, right):
            slopes = [edge[index + 1] - edge[index] for index in range(len(edge) - 1)]
            bends = [
                abs(slopes[index + 1] - slopes[index])
                for index in range(len(slopes) - 1)
            ]
            self.assertLessEqual(max(bends), 6, (edge, slopes, bends))

    def test_cloak_shell_stays_behind_the_head(self):
        # Facing north the engine lifts Shell apparel to layer 88, above hair (62) and head (50).
        # The vanilla cape's switch keeps the cloak on the body apparel layer (20) instead.
        apparel = ET.parse(ROOT / "Defs/ThingDefs_Apparel" / "EW_StealthCloak.xml").find(
            ".//ThingDef/apparel"
        )
        self.assertEqual("Shell", apparel.findtext("layers/li"))
        self.assertEqual("true", apparel.findtext("shellRenderedBehindHead"))
        north_layer = apparel.findtext("drawData/north/layer")
        self.assertTrue(north_layer is None or float(north_layer) < 50, north_layer)

    def test_unlit_beacon_drone_matches_beacon_silhouette_without_indicator_lights(self):
        beacons_dir = TEXTURES / "Things/Building/DroneBeacon"
        unlit_path = beacons_dir / "Beacon_Unlit.png"
        self.assertTrue(unlit_path.is_file())
        with Image.open(beacons_dir / "Beacon_FireControl.png") as lit, Image.open(unlit_path) as unlit:
            self.assertEqual("RGBA", unlit.mode)
            self.assertEqual(lit.size, unlit.size)
            self.assertEqual(lit.getchannel("A").tobytes(), unlit.getchannel("A").tobytes())
            self.assertEqual([], light_hues(unlit))

    def test_belt_lights_match_corresponding_drone_beacons(self):
        belts = ET.parse(ROOT / "Defs/ThingDefs_Apparel/EW_DroneBelts.xml")
        beacons = {
            item.findtext("defName"): TEXTURES / (item.findtext("graphicData/texPath") + ".png")
            for item in ET.parse(ROOT / "Defs/ThingDefs_Misc/EW_DroneBeacons.xml").findall(
                "ThingDef[@ParentName='DMS_EW_BeaconBase']"
            )
        }
        for belt in belts.findall("ThingDef[@ParentName='DMS_EW_BeltBase']"):
            beacon_def = belt.findtext("comps/li[@Class='DMS.ElectronicWarfare.Comps.CompProperties_EWDroneBelt']/beaconDef")
            belt_icon = TEXTURES / (belt.findtext("graphicData/texPath") + ".png")
            with self.subTest(belt=belt.findtext("defName")), Image.open(belt_icon) as b_img, Image.open(beacons[beacon_def]) as d_img:
                delta = abs(median(light_hues(b_img)) - median(light_hues(d_img)))
                self.assertLess(min(delta, 1 - delta), .015, belt_icon)

    def test_optic_marker_effect_textures_are_valid_rgba_glow_masks(self):
        expected = {
            "EW_OpticMarkReticle.png": (256, 256),
            "EW_OpticMarkNode.png": (128, 128),
        }
        for filename, size in expected.items():
            path = TEXTURES / "Things/Mote" / filename
            self.assertTrue(path.is_file(), path)
            with Image.open(path) as image:
                self.assertEqual("RGBA", image.mode, path)
                self.assertEqual(size, image.size, path)
                alpha = image.getchannel("A")
                self.assertIsNotNone(alpha.getbbox(), path)
                corners = (
                    alpha.getpixel((0, 0)),
                    alpha.getpixel((image.width - 1, 0)),
                    alpha.getpixel((0, image.height - 1)),
                    alpha.getpixel((image.width - 1, image.height - 1)),
                )
                self.assertEqual((0, 0, 0, 0), corners, path)
                for red, green, blue, px_alpha in iter_unpack("4B", image.tobytes()):
                    if px_alpha > 0:
                        self.assertEqual((255, 255, 255), (red, green, blue), path)

    def test_system_crash_uses_gpu_instanced_white_particle_masks(self):
        effects_path = ROOT / "Defs/Effects/EW_SystemCrashEffects.xml"
        self.assertTrue(effects_path.is_file(), effects_path)
        effects = ET.parse(effects_path).getroot()
        flecks = effects.findall(f"FleckDef")
        self.assertEqual(2, len(flecks))
        for fleck in flecks:
            self.assertEqual("Graphic_Fleck", fleck.findtext("graphicData/graphicClass"))
            self.assertEqual("MoteGlow", fleck.findtext("graphicData/shaderType"))
            self.assertEqual("true", fleck.findtext("graphicData/renderInstanced"))
            self.assertEqual("true", fleck.findtext("useAttachLink"))
            texture_path = TEXTURES / (fleck.findtext("graphicData/texPath") + ".png")
            self.assertTrue(texture_path.is_file(), texture_path)
            with Image.open(texture_path) as image:
                self.assertEqual("RGBA", image.mode, texture_path)
                self.assertEqual((128, 128), image.size, texture_path)
                alpha = image.getchannel("A")
                self.assertIsNotNone(alpha.getbbox(), texture_path)
                corners = (
                    alpha.getpixel((0, 0)),
                    alpha.getpixel((image.width - 1, 0)),
                    alpha.getpixel((0, image.height - 1)),
                    alpha.getpixel((image.width - 1, image.height - 1)),
                )
                self.assertEqual((0, 0, 0, 0), corners, texture_path)
                for red, green, blue, px_alpha in iter_unpack("4B", image.tobytes()):
                    if px_alpha > 0:
                        self.assertEqual((255, 255, 255), (red, green, blue), texture_path)

        impact = effects.find("EffecterDef[defName='DMS_EW_Effecter_SystemCrashImpact']")
        persistent = effects.find("EffecterDef[defName='DMS_EW_Effecter_SystemCrashHacked']")
        self.assertIsNotNone(impact)
        self.assertIsNotNone(persistent)
        for child in impact.findall("children/li"):
            self.assertEqual("OnTarget", child.findtext("spawnLocType"))
            self.assertTrue(child.findtext("subEffecterClass").endswith("SprayerTriggered"))
        for child in persistent.findall("children/li"):
            self.assertEqual("OnTarget", child.findtext("spawnLocType"))
            self.assertTrue(child.findtext("subEffecterClass").endswith("SprayerContinuous"))

        hediff = ET.parse(ROOT / "Defs/HediffDefs/EW_SystemCrash.xml").find(
            "HediffDef[defName='DMS_EW_H_HackedImplant']"
        )
        state_effecter = hediff.find(
            "comps/li[@Class='HediffCompProperties_Effecter']/stateEffecter"
        )
        self.assertEqual("DMS_EW_Effecter_SystemCrashHacked", state_effecter.text if state_effecter is not None else None)

        ability = ET.parse(ROOT / "Defs/AbilityDefs/EW_GhostAbilities.xml").find(
            "AbilityDef[defName='DMS_EW_Ability_SystemCrash']"
        )
        impact_binding = ability.find(
            "comps/li[@Class='DMS.ElectronicWarfare.Abilities.CompProperties_AbilityEWSystemCrash']/impactEffecter"
        )
        self.assertEqual(
            "DMS_EW_Effecter_SystemCrashImpact",
            impact_binding.text if impact_binding is not None else None,
        )
        source = (
            ROOT / "Source/DMS.ElectronicWarfare/Abilities/CompAbilityEffect_EWSystemCrash.cs"
        ).read_text()
        self.assertIn("Props.impactEffecter.Spawn()", source)
        self.assertIn("impactEffecter.Trigger(", source)


if __name__ == "__main__":
    unittest.main()
