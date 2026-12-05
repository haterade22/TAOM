"""Build the Board Is Set top band runtime sprites and nine-patch files (#1751).

Every generated sprite is RGBA white (255, 255, 255) with alpha only so Gauntlet widgets tint it by Color.
The stone halves split bd_stone.png from the repo with a 2 px centred seam.

Usage: python tools/make_board_band_sprites.py --out Main/_Module/GUI/FactionUI/RuntimeSprites
"""

import argparse
import math
from pathlib import Path

from PIL import Image, ImageDraw

SPRITE_DIR = Path(__file__).resolve().parent.parent / "Main/_Module/GUI/FactionUI/RuntimeSprites"
STONE_SOURCE = SPRITE_DIR / "bd_stone.png"

SUPERSAMPLE = 4
RESAMPLE_BOX = getattr(Image, "Resampling", Image).BOX
STONE_SEAM = 2

NINE_PATCHES = {
    "bd_band_plate": "12 12 2 12",
    "bd_band_edge": "12 12 2 12",
    "bd_band_mid_plate": "20 20 2 14",
    "bd_band_mid_edge": "20 20 2 14",
}


def white_from_mask(mask: Image.Image) -> Image.Image:
    """Turn an L-mode alpha mask into an RGBA sprite whose RGB channels are pure white everywhere."""
    white = Image.new("L", mask.size, 255)
    return Image.merge("RGBA", (white, white, white, mask))


def draw_plate(width: int, height: int, chamfer_x: int, chamfer_y: int) -> Image.Image:
    """Solid plate with chamfered lower-left and lower-right corners."""
    s = SUPERSAMPLE
    w, h = width * s, height * s
    cx, cy = chamfer_x * s, chamfer_y * s
    mask = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(mask)
    draw.polygon(
        [(0, 0), (w - 1, 0), (w - 1, h - 1 - cy), (w - 1 - cx, h - 1), (cx, h - 1), (0, h - 1 - cy)],
        fill=255,
    )
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_edge(width: int, height: int, chamfer_x: int, chamfer_y: int, thickness: int = 2) -> Image.Image:
    """Lower chamfered edge stroke of constant perpendicular thickness inside the plate silhouette."""
    s = SUPERSAMPLE
    w, h = width * s, height * s
    cx, cy = chamfer_x * s, chamfer_y * s
    t = thickness * s
    hyp = math.hypot(cx, cy)
    dy = t * hyp / cx
    x_corner = (cx * (cy - t) + t * hyp) / cy

    outer = [(0, h - 1 - cy), (cx, h - 1), (w - 1 - cx, h - 1), (w - 1, h - 1 - cy)]
    inner = [
        (w - 1, round(h - 1 - cy - dy)),
        (round(w - 1 - x_corner), h - 1 - t),
        (round(x_corner), h - 1 - t),
        (0, round(h - 1 - cy - dy)),
    ]
    mask = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(mask)
    draw.polygon(outer + inner, fill=255)
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_shoulder_hatch() -> Image.Image:
    """Three parallel linocut hatch marks for the left keystone shoulder; right uses HorizontalFlip."""
    width, height = 28, 26
    s = SUPERSAMPLE
    mask = Image.new("L", (width * s, height * s), 0)
    draw = ImageDraw.Draw(mask)
    stroke = round(1.6 * s)
    lines = [
        ((2, 14), (14, 2)),
        ((6, 20), (22, 4)),
        ((12, 24), (26, 10)),
    ]
    for (x0, y0), (x1, y1) in lines:
        draw.line([(x0 * s, y0 * s), (x1 * s, y1 * s)], fill=255, width=stroke)
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_diagonal_hatch(width: int, height: int, stripe: int = 6, period: int = 12) -> Image.Image:
    """-45 degree diagonal stripes (rising left-to-right), anti-aliased via supersampling."""
    s = SUPERSAMPLE
    w, h = width * s, height * s
    st, p = stripe * s, period * s
    data = bytes(255 if ((x + y) % p) < st else 0 for y in range(h) for x in range(w))
    mask = Image.frombytes("L", (w, h), data)
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_side_ramp(rise_from: int, rise_to: int, width: int = 100, height: int = 4) -> Image.Image:
    """A horizontal alpha ramp: clear up to rise_from, full from rise_to, linear between (columns in percent of 100)."""
    span = rise_to - rise_from
    row = bytes(0 if x < rise_from else min(255, round(255 * (x + 1 - rise_from) / span)) for x in range(width))
    mask = Image.frombytes("L", (width, height), row * height)
    return white_from_mask(mask)


def draw_stone_halves(stone_path: Path = STONE_SOURCE) -> tuple:
    """Split bd_stone.png into left and right white-with-alpha halves separated by STONE_SEAM px."""
    src = Image.open(stone_path).convert("RGBA")
    w, h = src.size
    alpha = src.split()[3]
    left_end = w // 2 - STONE_SEAM // 2
    right_start = left_end + STONE_SEAM

    left_mask = Image.new("L", (w, h), 0)
    left_mask.paste(alpha.crop((0, 0, left_end, h)), (0, 0))

    right_mask = Image.new("L", (w, h), 0)
    right_mask.paste(alpha.crop((right_start, 0, w, h)), (right_start, 0))

    return white_from_mask(left_mask), white_from_mask(right_mask)


def build(stone_path: Path = STONE_SOURCE) -> tuple:
    """Return (sprites_by_name, nine_patches_by_name)."""
    stone_left, stone_right = draw_stone_halves(stone_path)
    sprites = {
        "bd_band_plate": draw_plate(48, 48, chamfer_x=8, chamfer_y=8),
        "bd_band_edge": draw_edge(48, 48, chamfer_x=8, chamfer_y=8),
        "bd_band_mid_plate": draw_plate(64, 48, chamfer_x=16, chamfer_y=10),
        "bd_band_mid_edge": draw_edge(64, 48, chamfer_x=16, chamfer_y=10),
        "bd_band_shoulder_hatch": draw_shoulder_hatch(),
        "bd_band_pip_hatch": draw_diagonal_hatch(24, 12),
        "bd_band_break_hatch": draw_diagonal_hatch(52, 12),
        "bd_band_fill": draw_side_ramp(0, 62),
        "bd_band_glow": draw_side_ramp(62, 100),
        "bd_stone_left": stone_left,
        "bd_stone_right": stone_right,
    }
    return sprites, dict(NINE_PATCHES)


def write_all(out_dir: Path, stone_path: Path = STONE_SOURCE) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    sprites, nines = build(stone_path)
    for name, img in sprites.items():
        img.save(out_dir / f"{name}.png")
    for name, text in nines.items():
        (out_dir / f"{name}.nine").write_bytes(text.encode("ascii"))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    write_all(args.out)
    print(f"wrote board band sprites to {args.out}")


if __name__ == "__main__":
    main()
