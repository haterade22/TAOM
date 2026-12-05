"""Board Is Set top band runtime sprites (#1751).

Run:  python -m unittest tools.tests.test_make_board_band_sprites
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

import make_board_band_sprites as generator  # noqa: E402

SHIPPED = REPO / "Main/_Module/GUI/FactionUI/RuntimeSprites"


class BoardBandSpriteTests(unittest.TestCase):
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
                f"{name}.png differs from make_board_band_sprites.py: re-run it with --out",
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

    def test_every_sprite_is_white_with_alpha_only(self):
        for name, img in self.sprites.items():
            self.assertEqual("RGBA", img.mode, f"{name} must be RGBA")
            data = list(img.getdata())
            self.assertTrue(any(a > 0 for _, _, _, a in data), f"{name} has no visible pixels")
            non_white = [(r, g, b, a) for r, g, b, a in data if (r, g, b) != (255, 255, 255)]
            self.assertEqual([], non_white[:1], f"{name} has non-white RGB pixels")

    def test_stone_halves_leave_a_two_pixel_seam(self):
        src = Image.open(generator.STONE_SOURCE).convert("RGBA")
        left = self.sprites["bd_stone_left"]
        right = self.sprites["bd_stone_right"]
        self.assertEqual(src.size, left.size)
        self.assertEqual(src.size, right.size)
        seam_start = src.width // 2 - generator.STONE_SEAM // 2
        seam_cols = range(seam_start, seam_start + generator.STONE_SEAM)
        for x in seam_cols:
            for y in range(src.height):
                self.assertEqual(0, left.getpixel((x, y))[3], f"bd_stone_left leaks into seam at ({x},{y})")
                self.assertEqual(0, right.getpixel((x, y))[3], f"bd_stone_right leaks into seam at ({x},{y})")

    def test_plate_and_edge_are_symmetric(self):
        for name in ("bd_band_plate", "bd_band_edge", "bd_band_mid_plate", "bd_band_mid_edge"):
            alpha = self.sprites[name].split()[3]
            diff = ImageChops.difference(alpha, alpha.transpose(Image.FLIP_LEFT_RIGHT))
            self.assertIsNone(diff.getbbox(), f"{name} is not horizontally symmetric")

    def _alpha_row(self, name):
        img = self.sprites[name]
        alpha = img.split()[3]
        rows = [[alpha.getpixel((x, y)) for x in range(img.width)] for y in range(img.height)]
        for row in rows[1:]:
            self.assertEqual(rows[0], row, f"{name} must be the same in every row")
        return rows[0]

    def test_side_fill_rises_from_clear_to_full_by_62_percent(self):
        row = self._alpha_row("bd_band_fill")
        self.assertEqual(100, len(row))
        self.assertLess(row[0], 10)
        self.assertEqual([255] * 39, row[61:])
        self.assertEqual(sorted(row), row, "the fill must never fall toward the middle")

    def test_side_glow_is_clear_to_62_percent_then_rises_to_full(self):
        row = self._alpha_row("bd_band_glow")
        self.assertEqual(100, len(row))
        self.assertEqual([0] * 62, row[:62])
        self.assertEqual(255, row[99])
        self.assertEqual(sorted(row), row, "the glow must never fall toward the middle")


if __name__ == "__main__":
    unittest.main()
