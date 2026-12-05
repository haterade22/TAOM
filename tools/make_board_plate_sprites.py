"""Build the Board Is Set squad plate runtime sprites and nine-patch files (#1762).

Every generated sprite is RGBA white (255, 255, 255) with alpha only so Gauntlet widgets tint it by Color.

Usage: python tools/make_board_plate_sprites.py --out Main/_Module/GUI/FactionUI/RuntimeSprites
"""

import argparse
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

SUPERSAMPLE = 4
RESAMPLE_BOX = getattr(Image, "Resampling", Image).BOX

NINE_PATCHES = {
    "bd_plate_body": "6 6 6 6",
    "bd_plate_border": "6 6 6 6",
    "bd_plate_chosen_ring": "16 16 16 16",
    "bd_plate_chosen_collar": "16 16 16 16",
}


def white_from_mask(mask: Image.Image) -> Image.Image:
    """Turn an L-mode alpha mask into an RGBA sprite whose RGB channels are pure white everywhere."""
    white = Image.new("L", mask.size, 255)
    return Image.merge("RGBA", (white, white, white, mask))


def _symmetrize_hv(mask: Image.Image) -> Image.Image:
    h = ImageChops.lighter(mask, mask.transpose(Image.FLIP_LEFT_RIGHT))
    return ImageChops.lighter(h, h.transpose(Image.FLIP_TOP_BOTTOM))


def _octagon(w: int, h: int, inset: int, chamfer: int) -> list:
    x0, y0 = inset, inset
    x1, y1 = w - 1 - inset, h - 1 - inset
    return [
        (x0, y0 + chamfer),
        (x0 + chamfer, y0),
        (x1 - chamfer, y0),
        (x1, y0 + chamfer),
        (x1, y1 - chamfer),
        (x1 - chamfer, y1),
        (x0 + chamfer, y1),
        (x0, y1 - chamfer),
    ]


def _scale_pts(pts: list) -> list:
    return [(round(x * SUPERSAMPLE), round(y * SUPERSAMPLE)) for x, y in pts]


def draw_plate_body() -> Image.Image:
    """Solid plate silhouette with 4 px chamfers on all four corners."""
    width, height = 24, 24
    s = SUPERSAMPLE
    w, h = width * s, height * s
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(_octagon(w, h, inset=0, chamfer=4 * s), fill=255)
    mask = _symmetrize_hv(mask)
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_plate_border() -> Image.Image:
    """1 px chamfered inset border matching the plate body silhouette."""
    width, height = 24, 24
    s = SUPERSAMPLE
    w, h = width * s, height * s
    outer = Image.new("L", (w, h), 0)
    ImageDraw.Draw(outer).polygon(_octagon(w, h, inset=0, chamfer=4 * s), fill=255)
    inner = Image.new("L", (w, h), 0)
    ImageDraw.Draw(inner).polygon(_octagon(w, h, inset=s, chamfer=14), fill=255)
    mask = ImageChops.subtract(_symmetrize_hv(outer), _symmetrize_hv(inner))
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_chosen_ring() -> Image.Image:
    """Outer chamfered ink ring for the chosen squad collar."""
    width, height = 40, 40
    s = SUPERSAMPLE
    w, h = width * s, height * s
    outer = Image.new("L", (w, h), 0)
    ImageDraw.Draw(outer).polygon(_octagon(w, h, inset=0, chamfer=19), fill=255)
    inner = Image.new("L", (w, h), 0)
    ImageDraw.Draw(inner).polygon(_octagon(w, h, inset=13, chamfer=19), fill=255)
    mask = ImageChops.subtract(_symmetrize_hv(outer), _symmetrize_hv(inner))
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_chosen_collar() -> Image.Image:
    """Inner cream collar with thicker top-left and bottom-right corner accents."""
    width, height = 40, 40
    s = SUPERSAMPLE
    w, h = width * s, height * s
    outer = Image.new("L", (w, h), 0)
    ImageDraw.Draw(outer).polygon(_octagon(w, h, inset=4, chamfer=24), fill=255)
    inner = Image.new("L", (w, h), 0)
    ImageDraw.Draw(inner).polygon(_octagon(w, h, inset=12, chamfer=20), fill=255)
    ring = ImageChops.subtract(_symmetrize_hv(outer), _symmetrize_hv(inner))

    corner = Image.new("L", (w, h), 0)
    ImageDraw.Draw(corner).polygon(
        [(2, 56), (2, 27), (27, 2), (56, 2), (56, 14), (33, 14), (14, 33), (14, 56)],
        fill=255,
    )
    rotated = corner.transpose(Image.FLIP_LEFT_RIGHT).transpose(Image.FLIP_TOP_BOTTOM)
    mask = ImageChops.lighter(ring, ImageChops.lighter(corner, rotated))
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_shaken_edge() -> Image.Image:
    """Jagged cracked edge strip for the left side of a shaken plate."""
    width, height = 5, 40
    s = SUPERSAMPLE
    w, h = width * s, height * s
    sy = (h - 1) / 45.0
    pts = [
        (0, 0),
        (round(4.5 * s), 0),
        (round(2.6 * s), round(11 * sy)),
        (round(4.8 * s), round(22 * sy)),
        (round(2.4 * s), round(34 * sy)),
        (round(4.5 * s), h - 1),
        (0, h - 1),
    ]
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_ready() -> Image.Image:
    """12 x 12 ready diamond layered in ink and side colour at the lower right."""
    width, height = 12, 12
    s = SUPERSAMPLE
    w, h = width * s, height * s
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(
        [(23, 2), (24, 2), (45, 23), (45, 24), (24, 45), (23, 45), (2, 24), (2, 23)],
        fill=255,
    )
    mask = _symmetrize_hv(mask)
    return white_from_mask(mask.resize((width, height), RESAMPLE_BOX))


def draw_guard() -> Image.Image:
    """20 x 20 guarding shield with cut-out cross."""
    s = SUPERSAMPLE
    mask = Image.new("L", (20 * s, 20 * s), 0)
    draw = ImageDraw.Draw(mask)
    draw.polygon(_scale_pts([(3, 2.5), (17, 2.5), (16.2, 10.5), (10, 18), (3.8, 10.5)]), fill=255)
    cut = round(1.8 * s)
    draw.line(_scale_pts([(10, 4.5), (10, 15.2)]), fill=0, width=cut)
    draw.line(_scale_pts([(5.8, 7.6), (14.2, 7.6)]), fill=0, width=cut)
    return white_from_mask(mask.resize((20, 20), RESAMPLE_BOX))


def draw_watch() -> Image.Image:
    """20 x 20 watching eye with diamond iris cut-out and round pupil."""
    s = SUPERSAMPLE
    mask = Image.new("L", (20 * s, 20 * s), 0)
    draw = ImageDraw.Draw(mask)
    draw.polygon(_scale_pts([(1.5, 10), (6, 4.5), (14, 4.5), (18.5, 10), (14, 15.5), (6, 15.5)]), fill=255)
    draw.polygon(_scale_pts([(10, 5.8), (12.6, 10), (10, 14.2), (7.4, 10)]), fill=0)
    cx, cy, r = 10 * s, 10 * s, round(1.4 * s)
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=255)
    return white_from_mask(mask.resize((20, 20), RESAMPLE_BOX))


def draw_shield_lost() -> Image.Image:
    """20 x 20 split shield with diagonal slash cut-out."""
    s = SUPERSAMPLE
    mask = Image.new("L", (20 * s, 20 * s), 0)
    draw = ImageDraw.Draw(mask)
    draw.polygon(_scale_pts([(2.5, 3), (11.4, 3), (7.5, 9.5), (10, 12), (8.2, 17.5), (3.5, 11)]), fill=255)
    draw.polygon(_scale_pts([(13.8, 3), (17.5, 3), (16.5, 11), (11.5, 17.5), (13, 11.8), (10.2, 9.2)]), fill=255)
    draw.line(_scale_pts([(3, 17), (17, 3)]), fill=0, width=round(2.2 * s))
    return white_from_mask(mask.resize((20, 20), RESAMPLE_BOX))


def draw_call_spent() -> Image.Image:
    """20 x 20 muted warhorn struck through with a haloed diagonal slash."""
    s = SUPERSAMPLE
    mask = Image.new("L", (20 * s, 20 * s), 0)
    draw = ImageDraw.Draw(mask)
    draw.polygon(_scale_pts([(3, 7.5), (7.5, 6.5), (15.5, 3.5), (16.5, 12.5), (8, 11), (4, 12)]), fill=255)
    draw.line(_scale_pts([(2.5, 16.5), (17.5, 3.5)]), fill=0, width=round(3.2 * s))
    draw.line(_scale_pts([(2.5, 16.5), (17.5, 3.5)]), fill=255, width=round(1.6 * s))
    return white_from_mask(mask.resize((20, 20), RESAMPLE_BOX))


def draw_shaken() -> Image.Image:
    """20 x 20 cracked nerve emblem."""
    s = SUPERSAMPLE
    mask = Image.new("L", (20 * s, 20 * s), 0)
    draw = ImageDraw.Draw(mask)
    draw.polygon(_scale_pts([(3, 3), (9.4, 3), (7.5, 9.4), (10, 11.4), (8, 17.5), (3, 13.5)]), fill=255)
    draw.polygon(_scale_pts([(11.8, 3), (17, 3), (17, 13.5), (11.2, 17.5), (13.2, 11.4), (10.2, 9.2)]), fill=255)
    return white_from_mask(mask.resize((20, 20), RESAMPLE_BOX))


def build() -> tuple:
    """Return (sprites_by_name, nine_patches_by_name)."""
    sprites = {
        "bd_plate_body": draw_plate_body(),
        "bd_plate_border": draw_plate_border(),
        "bd_plate_chosen_ring": draw_chosen_ring(),
        "bd_plate_chosen_collar": draw_chosen_collar(),
        "bd_plate_shaken_edge": draw_shaken_edge(),
        "bd_plate_ready": draw_ready(),
        "bd_plate_guard": draw_guard(),
        "bd_plate_watch": draw_watch(),
        "bd_plate_shield_lost": draw_shield_lost(),
        "bd_plate_call_spent": draw_call_spent(),
        "bd_plate_shaken": draw_shaken(),
    }
    return sprites, dict(NINE_PATCHES)


def write_all(out_dir: Path) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    sprites, nines = build()
    for name, img in sprites.items():
        img.save(out_dir / f"{name}.png")
    for name, text in nines.items():
        (out_dir / f"{name}.nine").write_bytes(text.encode("ascii"))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    write_all(args.out)
    print(f"wrote board plate sprites to {args.out}")


if __name__ == "__main__":
    main()
