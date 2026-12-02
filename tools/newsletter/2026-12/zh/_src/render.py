"""Render each _src/*.html graphic to images/<name>.png.

Each page draws its graphic inside #card on a magenta sentinel page colour.
Chrome takes a tall screenshot; Pillow crops to the card's pixels.
Usage: python render.py [name ...]   (no names: render all)
"""
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageChops

SRC = Path(__file__).resolve().parent
OUT = SRC.parent / "images"
CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
SENTINEL = (255, 0, 255)


def width_of(html: Path) -> int:
    text = html.read_text(encoding="utf-8")
    marker = 'name="width" content="'
    i = text.find(marker)
    return int(text[i + len(marker):].split('"')[0]) if i >= 0 else 1600


def render(html: Path) -> Path:
    OUT.mkdir(exist_ok=True)
    raw = SRC / "_raw" / (html.stem + ".png")
    raw.parent.mkdir(exist_ok=True)
    w = width_of(html)
    subprocess.run(
        [CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars",
         "--force-device-scale-factor=1", f"--window-size={w},6000",
         "--virtual-time-budget=8000", f"--screenshot={raw}", html.as_uri()],
        check=True, capture_output=True, timeout=120)
    img = Image.open(raw).convert("RGB")
    bg = Image.new("RGB", img.size, SENTINEL)
    box = ImageChops.difference(img, bg).getbbox()
    out = OUT / (html.stem + ".png")
    img.crop(box).save(out, optimize=True)
    return out


if __name__ == "__main__":
    names = sys.argv[1:]
    pages = [SRC / f"{n}.html" for n in names] if names else sorted(SRC.glob("[!_]*.html"))
    for p in pages:
        out = render(p)
        print(out, Image.open(out).size)
