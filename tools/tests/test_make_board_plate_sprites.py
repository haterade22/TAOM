"""Board Is Set squad plate runtime sprites (#1762).

Run:  python -m unittest tools.tests.test_make_board_plate_sprites
"""
import re
import sys
import unittest
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ImportError:  # Pillow is a tool dependency, not a test-runner one
    raise unittest.SkipTest("Pillow is not installed")

REPO = Path(__file__).resolve().parent.parent.parent
TOOLS = REPO / "tools"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import make_board_plate_sprites as generator  # noqa: E402

SHIPPED = REPO / "Main/_Module/GUI/FactionUI/RuntimeSprites"


class BoardPlateSpriteTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.sprites, cls.nines = generator.build()

    def test_shipped_files_match_generator_pixel_for_pixel(self):
        for name, built in self.sprites.items():
            path = SHIPPED / f"{name}.png"
            self.assertTrue(path.is_file(), f"missing shipped sprite {path}")
            shipped = Image.open(path).convert("RGBA")
            self.assertEqual(built.size, shipped.size, f"{name}.png size differs")
            self.assertEqual(
                built.tobytes(),
                shipped.tobytes(),
                f"{name}.png differs from make_board_plate_sprites.py: re-run it with --out",
            )
        for name, expected in self.nines.items():
            path = SHIPPED / f"{name}.nine"
            self.assertTrue(path.is_file(), f"missing shipped nine-patch {path}")
            self.assertEqual(expected.strip(), path.read_text(encoding="utf-8").strip(), f"{name}.nine differs")

    def test_every_nine_patch_parses_to_four_integers_that_fit_its_png(self):
        self.assertTrue(self.nines)
        for name, text in self.nines.items():
            parts = [p for p in re.split(r"[\s,]+", text.strip()) if p]
            self.assertEqual(4, len(parts), f"{name}.nine must hold four integers: {text!r}")
            left, right, top, bottom = (int(p) for p in parts)
            for value in (left, right, top, bottom):
                self.assertGreaterEqual(value, 0, f"{name}.nine has negative border")
            img = self.sprites[name]
            self.assertLess(left + right, img.width, f"{name}.nine horizontal borders exceed width {img.width}")
            self.assertLess(top + bottom, img.height, f"{name}.nine vertical borders exceed height {img.height}")

    def test_every_nine_patch_stretches_only_uniform_rows_and_columns(self):
        for name, text in self.nines.items():
            left, right, top, bottom = (int(p) for p in re.split(r"[\s,]+", text.strip()) if p)
            alpha = self.sprites[name].split()[3]
            w, h = alpha.size
            columns = {tuple(alpha.getpixel((x, y)) for y in range(h)) for x in range(left, w - right)}
            rows = {tuple(alpha.getpixel((x, y)) for x in range(w)) for y in range(top, h - bottom)}
            self.assertEqual(1, len(columns), f"{name}.nine stretches columns that differ: a border is smaller than the drawn corner")
            self.assertEqual(1, len(rows), f"{name}.nine stretches rows that differ: a border is smaller than the drawn corner")

    def test_shipped_folder_holds_no_plate_sprite_the_tool_no_longer_draws(self):
        self.assertEqual(set(self.sprites), {p.stem for p in SHIPPED.glob("bd_plate_*.png")})
        self.assertEqual(set(self.nines), {p.stem for p in SHIPPED.glob("bd_plate_*.nine")})

    def test_every_sprite_is_white_with_alpha_only(self):
        for name, img in self.sprites.items():
            self.assertEqual("RGBA", img.mode, f"{name} must be RGBA")
            data = list(img.getdata())
            self.assertTrue(any(a > 0 for _, _, _, a in data), f"{name} has no visible pixels")
            non_white = [(r, g, b, a) for r, g, b, a in data if (r, g, b) != (255, 255, 255)]
            self.assertEqual([], non_white[:1], f"{name} has non-white RGB pixels")

    def test_expected_dimensions_and_hollow_frames(self):
        expected_sizes = {
            "bd_plate_body": (24, 24),
            "bd_plate_border": (24, 24),
            "bd_plate_chosen_ring": (40, 40),
            "bd_plate_chosen_collar": (40, 40),
            "bd_plate_shaken_edge": (5, 40),
            "bd_plate_ready": (12, 12),
        }
        for name, size in expected_sizes.items():
            self.assertEqual(size, self.sprites[name].size, f"{name} size mismatch")

        body = self.sprites["bd_plate_body"]
        self.assertEqual(0, body.getpixel((0, 0))[3], "bd_plate_body corner must be chamfered transparent")
        self.assertEqual(255, body.getpixel((12, 12))[3], "bd_plate_body center must be opaque")

        for name in ("bd_plate_border", "bd_plate_chosen_ring", "bd_plate_chosen_collar"):
            img = self.sprites[name]
            self.assertEqual(0, img.getpixel((img.width // 2, img.height // 2))[3], f"{name} must be hollow in the middle")

    def test_symmetric_sprites_match_their_reflections(self):
        for name in ("bd_plate_body", "bd_plate_border", "bd_plate_chosen_ring", "bd_plate_ready"):
            alpha = self.sprites[name].split()[3]
            self.assertIsNone(ImageChops.difference(alpha, alpha.transpose(Image.FLIP_LEFT_RIGHT)).getbbox(), f"{name} is not horizontally symmetric")
            self.assertIsNone(ImageChops.difference(alpha, alpha.transpose(Image.FLIP_TOP_BOTTOM)).getbbox(), f"{name} is not vertically symmetric")

        collar = self.sprites["bd_plate_chosen_collar"].split()[3]
        rotated = collar.transpose(Image.FLIP_LEFT_RIGHT).transpose(Image.FLIP_TOP_BOTTOM)
        self.assertIsNone(ImageChops.difference(collar, rotated).getbbox(), "bd_plate_chosen_collar is not 180-degree symmetric")

    def test_rail_marks_are_distinct_20x20_icons(self):
        marks = ("bd_plate_guard", "bd_plate_watch", "bd_plate_shield_lost", "bd_plate_call_spent", "bd_plate_shaken")
        raw = []
        for name in marks:
            img = self.sprites[name]
            self.assertEqual((20, 20), img.size, f"{name} must be 20x20")
            raw.append(img.tobytes())
        self.assertEqual(len(marks), len(set(raw)), "every rail mark must have a distinct silhouette")


if __name__ == "__main__":
    unittest.main()
