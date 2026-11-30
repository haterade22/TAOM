#!/usr/bin/env python3
"""Draw one scene as a top-down map page, without the Modding Kit.

    python tools/scene_map.py <scene folder> --out <page.html> [--small 50] [--max-pixels 2048]
    python tools/scene_map.py --scenes <SceneObj folder> --out-dir <folder>     # every scene, plus index.html
    python tools/scene_map.py --all --out-dir <folder>                          # TAOM and TAOM_Map in the install

With `--out-dir` each scene gets `<scene>.html`, and `index.html` lists the scenes with their island and
script id counts, the ones with most to look at first.

The page is one self-contained HTML file (no network, nothing loaded from disk) that shows:

  * the terrain, coloured by its painted layers and shaded by its heights (`terrain.bin`);
  * the navmesh, coloured by island or by face group, with every small island ringed: red when no
    scene script names one of its face groups, amber when one does (`navmesh.bin`; the rules are
    those of tools/audit_scene_navmesh.py);
  * every entity of `scene.xscene` as a dot at its world position, by kind: spawn points, siege
    machines and walls, tactical points, barriers, usable points, lights, the rest. Hover a dot for
    its name, prefab, scripts, tags, upgrade levels and the navmesh ids its scripts hold;
  * a list of the small islands (click to go there) and of the script ids no face carries, and a
    search over entity names, prefabs, scripts and tags.

A child entity's position goes through its parents' position, rotation and scale. The rotation order
is the engine's (`Mat3.ApplyEulerAngles`, TaleWorlds.Library v1.5.7): about up (z), then about the
entity's own side (x), then about its own forward (y). That a scene file's `rotation_euler` uses
this order is taken from the engine using the same type for it, not measured on a tilted parent.

Ground colours are guessed from each layer's name and diffuse texture name; the real textures are
not read. The file layouts are in docs/reference/scene-binary-formats.md. Read-only. The idea of
such a page comes from Urien586/bannerlord-scene-viewer (MIT, #1643); this one is built by a script
so that a page can be made for every scene and kept next to a review.

Exit code: 0 every page was written, 2 NOT RUN in part or in full (a folder or its scene.xscene is missing
or does not parse; an `ERROR:` line says which, and the other scenes are still written), 3 the tool crashed. Needs `lz4`, `numpy` and `pillow`.
"""
from __future__ import annotations

import argparse
import base64
import io
import json
import math
import re
import sys
import traceback
import xml.etree.ElementTree as ET
from dataclasses import dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import audit_scene_navmesh as asn  # noqa: E402
import scene_bin as sb  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

DEFAULT_MAX_PIXELS = 2048
IDENTITY = ((1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0))
SIEGE_SCRIPTS = re.compile(r"Spawner$|^(WallSegment|CastleGate|DeploymentPoint|SiegeLadder|SiegeTower|BatteringRam)$")
USABLE_SCRIPTS = re.compile(r"^AnimationPoint$|UsePoint$|^StandingPoint")
LIGHT_NAMES = re.compile(r"torch|lantern|brazier|candle|lamp")
# first match wins, on "<layer name> <diffuse texture name>" in lower case
GROUND_COLOURS = (
    (re.compile(r"snow|ice|frost"), (228, 232, 236)),
    (re.compile(r"road|cobble|path|pave|street|tile"), (150, 138, 118)),
    (re.compile(r"mud|swamp|marsh"), (92, 74, 52)),
    (re.compile(r"cliff|rock|stone|gravel|pebble|mountain"), (128, 122, 112)),
    (re.compile(r"desert|sand|beach|dune"), (196, 170, 124)),
    (re.compile(r"ash|lava|burnt|scorch|mordor"), (72, 64, 60)),
    (re.compile(r"soil|dirt|earth|farm|field|ground"), (128, 100, 68)),
    (re.compile(r"grass|flora|forest|moss|meadow|green|leaf|steppe"), (92, 120, 58)),
)
GROUND_DEFAULT = (140, 130, 110)


# ---------------------------------------------------------------- entities

@dataclass
class Entity:
    name: str
    prefab: str
    position: tuple[float, float, float]
    kind: str = "other"
    scripts: list[str] = field(default_factory=list)
    tags: list[str] = field(default_factory=list)
    levels: list[str] = field(default_factory=list)
    nav_ids: dict[str, int] = field(default_factory=dict)


def _floats(text: str | None, default: tuple[float, float, float]) -> tuple[float, float, float]:
    if not text:
        return default
    parts = [float(p) for p in text.split(",")]
    return (parts[0], parts[1], parts[2]) if len(parts) >= 3 else default


def _matmul(a, b):
    return tuple(tuple(sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)) for i in range(3))


def _rotation(euler: tuple[float, float, float]):
    """Rz(z) * Rx(x) * Ry(y): Mat3.ApplyEulerAngles turns about up, then side, then forward, each in the
    entity's own frame. Side is +x, forward +y, up +z."""
    x, y, z = euler
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    rz = ((cz, -sz, 0.0), (sz, cz, 0.0), (0.0, 0.0, 1.0))
    rx = ((1.0, 0.0, 0.0), (0.0, cx, -sx), (0.0, sx, cx))
    ry = ((cy, 0.0, sy), (0.0, 1.0, 0.0), (-sy, 0.0, cy))
    return _matmul(_matmul(rz, rx), ry)


def _kind(name: str, prefab: str, scripts: list[str]) -> str:
    label = (prefab or name).lower()
    if any(SIEGE_SCRIPTS.search(s) for s in scripts) or "siege_deployment" in label:
        return "siege"
    if label.startswith(("sp_", "spawnpoint")) or any("SpawnPoint" in s for s in scripts):
        return "spawn"
    if label.startswith("strategic_") or any(s.startswith("Tactical") for s in scripts):
        return "tactical"
    if label.startswith("_barrier") or "barrier_builder" in scripts or "boundry" in label or "boundary" in label:
        return "barrier"
    if any(USABLE_SCRIPTS.search(s) for s in scripts):
        return "usable"
    if "LightCycle" in scripts or LIGHT_NAMES.search(label):
        return "light"
    return "other"


def read_entities(xscene: bytes) -> list[Entity]:
    """Every `game_entity` of a scene.xscene with its world position, parents first."""
    root = ET.fromstring(xscene)
    out: list[Entity] = []

    def visit(el, matrix, origin):
        t = el.find("transform")
        local = _floats(t.get("position") if t is not None else None, (0.0, 0.0, 0.0))
        euler = _floats(t.get("rotation_euler") if t is not None else None, (0.0, 0.0, 0.0))
        scale = _floats(t.get("scale") if t is not None else None, (1.0, 1.0, 1.0))
        world = tuple(origin[i] + sum(matrix[i][k] * local[k] for k in range(3)) for i in range(3))
        scripts, nav_ids = [], {}
        for s in el.findall("scripts/script"):
            scripts.append(s.get("name", ""))
            for v in s.iter("variable"):
                name, value = v.get("name", ""), v.get("value", "")
                if asn.NAVMESH_NAME.search(name) and re.fullmatch(r"\d+", value) and int(value) > 0:
                    nav_ids[name] = int(value)
        prefab = el.get("prefab", "") or el.get("old_prefab_name", "")
        name = el.get("name", "") or prefab
        out.append(Entity(name, prefab, world, _kind(el.get("name", ""), prefab, scripts), scripts,
                          [tag.get("name", "") for tag in el.findall("tags/tag")],
                          [lv.get("name", "") for lv in el.findall("levels/level")], nav_ids))
        children = el.find("children")
        if children is not None:
            rotation = _matmul(matrix, _rotation(euler))
            scaled = tuple(tuple(rotation[i][j] * scale[j] for j in range(3)) for i in range(3))
            for child in children.findall("game_entity"):
                visit(child, scaled, world)

    entities = root.find("entities")
    for el in (entities.findall("game_entity") if entities is not None else []):
        visit(el, IDENTITY, (0.0, 0.0, 0.0))
    return out


# ---------------------------------------------------------------- terrain

def terrain_layers(xscene: bytes) -> list[tuple[str, str]]:
    """(layer name, summer diffuse texture name) in `<layers>` order, which is the weight slot order."""
    block = re.search(rb"<terrain\s.*?</terrain>", xscene, re.DOTALL)
    if not block:
        return []
    layers = ET.fromstring(block.group(0)).find("layers")
    out = []
    for layer in (layers.findall("layer") if layers is not None else []):
        diffuse = layer.find("summer/textures/texture[@type='diffusemap']")
        if diffuse is None:
            diffuse = layer.find(".//texture[@type='diffusemap']")
        out.append((layer.get("name", ""), diffuse.get("name", "") if diffuse is not None else ""))
    return out


def ground_colour(layer: str, texture: str) -> tuple[int, int, int]:
    label = f"{layer} {texture}".lower()
    return next((c for rx, c in GROUND_COLOURS if rx.search(label)), GROUND_DEFAULT)


@dataclass
class TerrainImage:
    pixels: object          # uint8 array (rows, columns, 3); row 0 is the largest world y
    heights: object         # float32 array of the same rows and columns, metres
    world: tuple[float, float, float, float]   # min x, min y, max x, max y


def terrain_image(scene_dir: Path, max_pixels: int = DEFAULT_MAX_PIXELS) -> TerrainImage:
    """The terrain as a north-up picture: layer colours mixed by weight, shaded by the heights. Samples are
    thinned while the nodes are decoded, so the working arrays never exceed `max_pixels` a side."""
    import numpy as np
    from PIL import Image

    scene_dir = Path(scene_dir)
    xscene = (scene_dir / "scene.xscene").read_bytes()
    info = sb.terrain_info(scene_dir)
    terrain = sb.read_terrain((scene_dir / "terrain.bin").read_bytes())
    if terrain.parts["HGHT"].nodes != info.nodes_x * info.nodes_y:
        raise sb.SceneBinError(f"terrain.bin has {terrain.parts['HGHT'].nodes} height nodes, scene.xscene says "
                               f"{info.nodes_x}x{info.nodes_y}")

    def decode(png: bytes):
        return np.asarray(Image.open(io.BytesIO(png)))

    first = decode(terrain.height_png(0))
    steps = first.shape[0] - 1                       # sample intervals per node; neighbours share a border row
    stride = max(1, math.ceil(max(info.nodes_x, info.nodes_y) * steps / max_pixels))
    columns = (info.nodes_x * steps) // stride + 1
    rows = (info.nodes_y * steps) // stride + 1
    heights = np.zeros((rows, columns), np.float32)
    colour = np.zeros((rows, columns, 3), np.float32)
    weight = np.zeros((rows, columns), np.float32)
    palette = [ground_colour(*layer) for layer in terrain_layers(xscene)]
    span = info.max_height - info.min_height

    for iy in range(info.nodes_y):
        for ix in range(info.nodes_x):
            index = iy * info.nodes_x + ix
            gx = np.arange(ix * steps, (ix + 1) * steps + (1 if ix == info.nodes_x - 1 else 0))
            gy = np.arange(iy * steps, (iy + 1) * steps + (1 if iy == info.nodes_y - 1 else 0))
            gx, gy = gx[gx % stride == 0], gy[gy % stride == 0]
            if not len(gx) or not len(gy):
                continue
            pick = np.ix_(gy - iy * steps, gx - ix * steps)
            place = np.ix_(gy // stride, gx // stride)
            node = first if index == 0 else decode(terrain.height_png(index))
            heights[place] = info.min_height + node[pick].astype(np.float32) / 65535.0 * span
            for slot, png in terrain.weight_pngs(index).items():
                w = decode(png)[pick].astype(np.float32)
                rgb = palette[slot] if slot < len(palette) else GROUND_DEFAULT
                colour[place] += w[..., None] * np.asarray(rgb, np.float32)
                weight[place] += w

    painted = weight > 0
    colour[painted] /= weight[painted][..., None]
    colour[~painted] = GROUND_DEFAULT
    spacing = info.node_size / steps * stride
    dy, dx = np.gradient(heights, spacing) if min(heights.shape) > 1 else (np.zeros_like(heights), np.zeros_like(heights))
    normal_z = 1.0 / np.sqrt(dx * dx + dy * dy + 1.0)
    # light from the north-west, 45 degrees up; flat ground gets shade 1.0
    lit = (dx * normal_z * 0.5 - dy * normal_z * 0.5 + normal_z * 0.7071) / 0.7071
    shade = np.clip(0.35 + 0.65 * lit, 0.25, 1.3)[..., None]
    pixels = np.clip(colour * shade, 0, 255).astype(np.uint8)
    return TerrainImage(pixels[::-1].copy(), heights[::-1].copy(),
                        (0.0, 0.0, info.nodes_x * info.node_size, info.nodes_y * info.node_size))


def _png_data_uri(pixels) -> str:
    from PIL import Image
    buf = io.BytesIO()
    Image.fromarray(pixels, "RGB").save(buf, "PNG", optimize=True)
    return "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode("ascii")


# ---------------------------------------------------------------- the page

def page_data(scene_dir: Path, small: int = asn.DEFAULT_SMALL, max_pixels: int = DEFAULT_MAX_PIXELS) -> dict:
    scene_dir = Path(scene_dir)
    xscene = (scene_dir / "scene.xscene").read_bytes()
    notes: list[str] = []
    data: dict = {"scene": scene_dir.name, "small": small, "notes": notes, "vertices": [], "faces": [], "islands": [],
                  "terrain": None}
    scripted = asn.scripted_ids(xscene)
    data["scripted"] = {str(k): sorted(v) for k, v in sorted(scripted.items())}
    present: set[int] = set()

    if (scene_dir / "navmesh.bin").is_file():
        nav = sb.read_navmesh((scene_dir / "navmesh.bin").read_bytes())
        islands = sb.navmesh_islands(nav)
        island_of = {}
        for k, island in enumerate(islands):
            for f in island.faces:
                island_of[f] = k
        present = {f.group for f in nav.faces}
        data["vertices"] = [round(c, 2) for v in nav.vertices for c in v]
        data["faces"] = [{"v": list(f.vertices), "island": island_of[i], "group": f.group} for i, f in enumerate(nav.faces)]
        data["islands"] = [{"faces": len(i.faces), "area": round(i.area, 1), "centre": [round(c, 1) for c in i.centre],
                            "bounds": [round(c, 1) for c in i.bounds], "groups": {str(g): n for g, n in sorted(i.groups.items())},
                            "small": k > 0 and len(i.faces) < small, "scripted": bool(set(i.groups) & set(scripted))}
                           for k, i in enumerate(islands)]
    else:
        notes.append("no navmesh.bin")
    data["idsWithoutFaces"] = {k: v for k, v in data["scripted"].items() if int(k) not in present} if data["faces"] else {}

    if (scene_dir / "terrain.bin").is_file():
        try:
            image = terrain_image(scene_dir, max_pixels)
            data["terrain"] = {"png": _png_data_uri(image.pixels), "world": list(image.world),
                               "minHeight": round(float(image.heights.min()), 1), "maxHeight": round(float(image.heights.max()), 1)}
        except sb.SceneBinError as exc:
            notes.append(f"terrain not drawn: {exc}")
    else:
        notes.append("no terrain.bin")

    data["entities"] = [{"name": e.name, "prefab": e.prefab, "kind": e.kind, "p": [round(c, 2) for c in e.position],
                         "scripts": e.scripts, "tags": e.tags, "levels": e.levels, "nav": e.nav_ids}
                        for e in read_entities(xscene)]
    return data


def _escape(text: str) -> str:
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")


def _page_from(data: dict) -> str:
    payload = json.dumps(data, separators=(",", ":")).replace("</", "<\\/")
    return PAGE.replace("__TITLE__", _escape(data["scene"])).replace("__DATA__", payload)


def build_page(scene_dir: Path, small: int = asn.DEFAULT_SMALL, max_pixels: int = DEFAULT_MAX_PIXELS) -> str:
    return _page_from(page_data(scene_dir, small, max_pixels))


def index_row(data: dict) -> dict:
    """What index.html shows for one scene, taken from the page's own data."""
    little = [i for i in data["islands"] if i["small"]]
    return {"scene": data["scene"], "faces": len(data["faces"]), "islands": len(data["islands"]), "small": len(little),
            "unscripted": sum(not i["scripted"] for i in little), "ids": len(data["idsWithoutFaces"]),
            "entities": len(data["entities"]), "notes": list(data["notes"])}


def build_index(rows: list[dict], small: int) -> str:
    """One table, the scenes with most to look at first: script ids no face carries, then small islands no
    script names."""
    rows = sorted(rows, key=lambda r: (-r["ids"], -r["unscripted"], r["scene"].lower()))
    body = "".join(
        f'<tr><td><a href="{_escape(r["scene"])}.html">{_escape(r["scene"])}</a></td><td>{r["faces"]}</td><td>{r["islands"]}</td>'
        f'<td>{r["small"]}</td><td class="{"hot" if r["unscripted"] else ""}">{r["unscripted"]}</td>'
        f'<td class="{"hot" if r["ids"] else ""}">{r["ids"]}</td><td>{r["entities"]}</td>'
        f'<td class="dim">{_escape("; ".join(r["notes"]))}</td></tr>'
        for r in rows)
    return INDEX.replace("__SMALL__", str(small)).replace("__COUNT__", str(len(rows))).replace("__ROWS__", body)


def _write(path: Path, html: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(html, encoding="utf-8", newline="\n")


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("scene", nargs="?", help="a scene folder (the one that holds scene.xscene)")
    ap.add_argument("--out", help="the HTML page to write, for one scene")
    ap.add_argument("--scenes", help="a SceneObj folder: a page for every scene in it")
    ap.add_argument("--all", action="store_true", help="every scene of --modules in the install")
    ap.add_argument("--modules", nargs="+", default=list(asn.DEFAULT_MODULES))
    ap.add_argument("--game-dir", default=None, help="install root (default: BANNERLORD_GAME_DIR)")
    ap.add_argument("--out-dir", help="the folder for the pages and index.html, with --scenes or --all")
    ap.add_argument("--small", type=int, default=asn.DEFAULT_SMALL, help="ring islands under this many faces")
    ap.add_argument("--max-pixels", type=int, default=DEFAULT_MAX_PIXELS, help="longest side of the terrain picture")
    args = ap.parse_args(argv)
    batch = bool(args.scenes or args.all)
    if batch == bool(args.scene) or (batch and not args.out_dir) or (not batch and not args.out):
        ap.error("give one scene folder with --out, or --scenes/--all with --out-dir")
    try:
        if not batch:
            scenes = [Path(args.scene)]
        else:
            if args.scenes:
                roots = [Path(args.scenes)]
            else:
                game = Path(args.game_dir) if args.game_dir else Path(game_dir(DEFAULT_GAME_ROOT))
                roots = [game / "Modules" / m / "SceneObj" for m in args.modules]
            scenes = sorted(p.parent for root in roots for p in root.glob("*/scene.xscene"))
            if not scenes:
                print("ERROR: no scene.xscene under " + ", ".join(str(r) for r in roots), file=sys.stderr)
                return 2
        errors, rows = 0, []
        for scene in scenes:
            if not (scene / "scene.xscene").is_file():
                print(f"ERROR: no scene.xscene in {scene}", file=sys.stderr)
                errors += 1
                continue
            try:
                data = page_data(scene, args.small, args.max_pixels)
            except (sb.SceneBinError, ET.ParseError) as exc:
                print(f"ERROR: {scene.name}: {exc}", file=sys.stderr)
                errors += 1
                continue
            out = Path(args.out_dir, scene.name + ".html") if batch else Path(args.out)
            _write(out, _page_from(data))
            rows.append(index_row(data))
            print(f"wrote {out} ({out.stat().st_size / 1048576:.1f} MB)")
        if batch and rows:
            index = Path(args.out_dir, "index.html")
            _write(index, build_index(rows, args.small))
            print(f"wrote {index} ({len(rows)} scenes)")
        return 2 if errors else 0
    except Exception:
        traceback.print_exc()
        return 3


INDEX = r"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Scene maps</title>
<style>
  :root { color-scheme: dark; }
  body { margin: 0; padding: 28px 32px; background: #14161a; color: #d8dce3; font: 14px/1.5 system-ui, "Segoe UI", sans-serif; }
  h1 { font-size: 18px; margin: 0 0 4px; } p { color: #8b93a1; margin: 0 0 18px; max-width: 70ch; }
  table { border-collapse: collapse; font-variant-numeric: tabular-nums; }
  th, td { text-align: right; padding: 5px 14px; border-bottom: 1px solid #2c313a; }
  th { color: #8b93a1; font-weight: 500; font-size: 12px; }
  th:first-child, td:first-child, td:last-child, th:last-child { text-align: left; }
  a { color: #6cb6ff; text-decoration: none; } a:hover { text-decoration: underline; }
  .hot { color: #ff8f7a; font-weight: 600; } .dim { color: #8b93a1; }
</style></head><body>
<h1>Scene maps</h1>
<p>__COUNT__ scenes. A small island has under __SMALL__ navmesh faces and no path to the rest. The two marked columns are
the places to look first: small islands that no scene script names, and script navmesh ids that no face carries. Neither
is a fault by itself.</p>
<table><thead><tr><th>Scene</th><th>Faces</th><th>Islands</th><th>Small</th><th>Small, no script</th>
<th>Script ids, no face</th><th>Entities</th><th>Notes</th></tr></thead>
<tbody>__ROWS__</tbody></table>
</body></html>
"""


PAGE = r"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>__TITLE__ scene map</title>
<style>
  :root { color-scheme: dark; --bg:#14161a; --panel:#1c1f25; --line:#2c313a; --text:#d8dce3; --dim:#8b93a1; --accent:#6cb6ff; }
  * { box-sizing: border-box; }
  html, body { height: 100%; margin: 0; background: var(--bg); color: var(--text); font: 13px/1.45 system-ui, "Segoe UI", sans-serif; }
  #app { display: grid; grid-template-columns: 320px 1fr; height: 100%; }
  aside { background: var(--panel); border-right: 1px solid var(--line); overflow-y: auto; padding: 14px 14px 30px; }
  h1 { font-size: 15px; margin: 0 0 2px; word-break: break-all; }
  h2 { font-size: 11px; letter-spacing: .08em; text-transform: uppercase; color: var(--dim); margin: 18px 0 6px; }
  .sub, .note { color: var(--dim); } .note { margin-top: 4px; color: #e0b060; }
  label { display: flex; align-items: center; gap: 7px; padding: 2px 0; cursor: pointer; }
  label .n { margin-left: auto; color: var(--dim); font-variant-numeric: tabular-nums; }
  .sw { width: 10px; height: 10px; border-radius: 50%; flex: none; }
  input[type=search] { width: 100%; padding: 6px 8px; background: var(--bg); color: var(--text); border: 1px solid var(--line); border-radius: 5px; }
  .row { display: flex; gap: 8px; padding: 3px 6px; margin: 0 -6px; border-radius: 4px; cursor: pointer; font-variant-numeric: tabular-nums; }
  .row:hover { background: #262b33; } .row .n { margin-left: auto; color: var(--dim); }
  .ring { width: 10px; height: 10px; border-radius: 50%; border: 2px solid; flex: none; margin-top: 4px; }
  .ids div { padding: 2px 0; } .ids b { color: #ff8f7a; }
  main { position: relative; overflow: hidden; }
  canvas { display: block; width: 100%; height: 100%; cursor: grab; } canvas.drag { cursor: grabbing; }
  #tip { position: absolute; pointer-events: none; background: #0c0e11ee; border: 1px solid var(--line); border-radius: 6px;
         padding: 7px 9px; max-width: 360px; white-space: pre-wrap; display: none; z-index: 2; }
  #pos { position: absolute; right: 10px; bottom: 8px; color: var(--dim); background: #0c0e11aa; padding: 2px 7px; border-radius: 4px;
         font-variant-numeric: tabular-nums; }
  select { background: var(--bg); color: var(--text); border: 1px solid var(--line); border-radius: 5px; padding: 3px 6px; }
</style></head>
<body><div id="app">
<aside>
  <h1 id="title"></h1><div class="sub" id="summary"></div><div id="notes"></div>
  <h2>Layers</h2>
  <label><input type="checkbox" id="showTerrain" checked> Terrain</label>
  <label><input type="checkbox" id="showNav" checked> Navmesh <select id="navMode" style="margin-left:auto">
    <option value="island">by island</option><option value="group">by face group</option></select></label>
  <label><input type="checkbox" id="showRings" checked> Small island rings</label>
  <h2>Entities</h2><div id="kinds"></div>
  <input type="search" id="search" placeholder="Search name, prefab, script, tag" style="margin-top:8px">
  <div class="sub" id="matches"></div>
  <h2>Small islands <span id="smallCount"></span></h2><div id="islands"></div>
  <h2>Script ids no face carries</h2><div id="ids" class="ids"></div>
</aside>
<main><canvas id="c"></canvas><div id="tip"></div><div id="pos"></div></main>
</div>
<script id="scene-data" type="application/json">__DATA__</script>
<script>
'use strict';
const D = JSON.parse(document.getElementById('scene-data').textContent);
const $ = id => document.getElementById(id);
const KINDS = [['spawn', 'Spawn points', '#5fd38d'], ['siege', 'Siege machines and walls', '#ff8f5a'], ['tactical', 'Tactical points', '#c59bff'],
  ['barrier', 'Barriers', '#f2d15c'], ['usable', 'Usable points', '#6cb6ff'], ['light', 'Lights', '#ffe9a8'], ['other', 'Other', '#9aa3b2']];
const kindColour = Object.fromEntries(KINDS.map(k => [k[0], k[2]]));
const show = Object.fromEntries(KINDS.map(k => [k[0], k[0] !== 'other' && k[0] !== 'light']));
const V = D.vertices, F = D.faces, E = D.entities, I = D.islands;
const scripted = D.scripted, small = I.map((s, k) => k).filter(k => I[k].small);
const hue = k => (200 + k * 137.508) % 360;
const islandColour = k => k === 0 ? 'hsla(190,35%,55%,.38)' : `hsla(${hue(k)},80%,60%,.6)`;
const groupColour = g => g in scripted ? `hsla(${(g * 47) % 360},90%,62%,.75)` : `hsla(${(g * 47 + 150) % 360},30%,55%,.38)`;

// face bounds, for culling and hit tests
const fb = new Float32Array(F.length * 4);
F.forEach((f, i) => { let a = 1e9, b = 1e9, c = -1e9, d = -1e9;
  for (const v of f.v) { const x = V[v * 3], y = V[v * 3 + 1]; if (x < a) a = x; if (y < b) b = y; if (x > c) c = x; if (y > d) d = y; }
  fb.set([a, b, c, d], i * 4); });

function bounds() {
  if (D.terrain) return D.terrain.world;
  let a = 1e9, b = 1e9, c = -1e9, d = -1e9;
  const add = (x, y) => { if (x < a) a = x; if (y < b) b = y; if (x > c) c = x; if (y > d) d = y; };
  for (let i = 0; i < V.length; i += 3) add(V[i], V[i + 1]);
  if (!V.length) E.forEach(e => add(e.p[0], e.p[1]));
  return a > c ? [0, 0, 100, 100] : [a, b, c, d];
}
const cv = $('c'), ctx = cv.getContext('2d'), view = { x: 0, y: 0, s: 1 };
let W = 0, H = 0, matches = null, img = null, queued = false;
const sx = x => (x - view.x) * view.s + W / 2, sy = y => (view.y - y) * view.s + H / 2;
const wx = px => (px - W / 2) / view.s + view.x, wy = py => view.y - (py - H / 2) / view.s;
function fit(b, pad) { pad = pad || 0; view.x = (b[0] + b[2]) / 2; view.y = (b[1] + b[3]) / 2;
  view.s = Math.min(W / (b[2] - b[0] + 2 * pad), H / (b[3] - b[1] + 2 * pad)); redraw(); }
function resize() { const r = cv.getBoundingClientRect(), k = devicePixelRatio || 1; W = r.width; H = r.height;
  cv.width = W * k; cv.height = H * k; ctx.setTransform(k, 0, 0, k, 0, 0); redraw(); }
function redraw() { if (!queued) { queued = true; requestAnimationFrame(() => { queued = false; draw(); }); } }

function draw() {
  ctx.fillStyle = '#14161a'; ctx.fillRect(0, 0, W, H);
  if (img && $('showTerrain').checked) { const w = D.terrain.world; ctx.imageSmoothingEnabled = view.s < 2;
    ctx.drawImage(img, sx(w[0]), sy(w[3]), (w[2] - w[0]) * view.s, (w[3] - w[1]) * view.s); }
  const x0 = wx(0), x1 = wx(W), y0 = wy(H), y1 = wy(0);
  if ($('showNav').checked) {
    const byGroup = $('navMode').value === 'group'; let last = null;
    ctx.lineWidth = 1; ctx.strokeStyle = 'rgba(10,12,16,.35)';
    for (let i = 0; i < F.length; i++) {
      if (fb[i * 4] > x1 || fb[i * 4 + 2] < x0 || fb[i * 4 + 1] > y1 || fb[i * 4 + 3] < y0) continue;
      const f = F[i], col = byGroup ? groupColour(f.group) : islandColour(f.island);
      if (col !== last) { ctx.fillStyle = col; last = col; }
      ctx.beginPath();
      f.v.forEach((v, k) => k ? ctx.lineTo(sx(V[v * 3]), sy(V[v * 3 + 1])) : ctx.moveTo(sx(V[v * 3]), sy(V[v * 3 + 1])));
      ctx.closePath(); ctx.fill(); if (view.s > 3) ctx.stroke();
    }
  }
  if ($('showRings').checked) { ctx.lineWidth = 2;
    for (const k of small) { const s = I[k]; ctx.strokeStyle = s.scripted ? '#f2b84b' : '#ff5a4e';
      ctx.beginPath(); ctx.arc(sx(s.centre[0]), sy(s.centre[1]), Math.max(9, Math.sqrt(s.area) * view.s * .8), 0, 7); ctx.stroke(); } }
  for (const e of E) { const hit = matches && matches.has(e);
    if (!show[e.kind] && !hit) continue; const x = sx(e.p[0]), y = sy(e.p[1]);
    if (x < -5 || y < -5 || x > W + 5 || y > H + 5) continue;
    ctx.fillStyle = kindColour[e.kind]; ctx.beginPath(); ctx.arc(x, y, hit ? 5 : 3, 0, 7); ctx.fill();
    if (hit) { ctx.strokeStyle = '#fff'; ctx.lineWidth = 1.5; ctx.stroke(); } }
}

function inside(i, x, y) { const v = F[i].v; let c = false;
  for (let a = 0, b = v.length - 1; a < v.length; b = a++) { const xa = V[v[a] * 3], ya = V[v[a] * 3 + 1], xb = V[v[b] * 3], yb = V[v[b] * 3 + 1];
    if ((ya > y) !== (yb > y) && x < (xb - xa) * (y - ya) / (yb - ya) + xa) c = !c; } return c; }
function hover(px, py) {
  const x = wx(px), y = wy(py); let best = null, bd = 64;
  for (const e of E) { if (!show[e.kind] && !(matches && matches.has(e))) continue;
    const d = (sx(e.p[0]) - px) ** 2 + (sy(e.p[1]) - py) ** 2; if (d < bd) { bd = d; best = e; } }
  if (best) { const nav = Object.entries(best.nav).map(([k, v]) => `${k} = ${v}`).join('\n  ');
    return `${best.name}` + (best.prefab && best.prefab !== best.name ? `\nprefab ${best.prefab}` : '') + `\n${best.kind} at ${best.p.join(', ')}`
      + (best.scripts.length ? `\nscripts ${best.scripts.join(', ')}` : '') + (best.tags.length ? `\ntags ${best.tags.join(', ')}` : '')
      + (best.levels.length ? `\nlevels ${best.levels.join(', ')}` : '') + (nav ? `\nnavmesh ids\n  ${nav}` : ''); }
  if (!$('showNav').checked) return '';
  const out = [];
  for (let i = 0; i < F.length; i++) { if (fb[i * 4] > x || fb[i * 4 + 2] < x || fb[i * 4 + 1] > y || fb[i * 4 + 3] < y || !inside(i, x, y)) continue;
    const f = F[i], s = I[f.island], names = scripted[f.group];
    out.push(`face ${i}: group ${f.group}` + (names ? ` (${names.join(', ')})` : '') + `\nisland ${f.island + 1} of ${I.length}: ${s.faces} face${s.faces === 1 ? '' : 's'}, ${s.area} m2`
      + (s.small ? (s.scripted ? '\nsmall island, a script names one of its groups' : '\nsmall island, no script names its groups') : '')); }
  return out.join('\n\n');
}

cv.addEventListener('wheel', e => { e.preventDefault(); const r = cv.getBoundingClientRect(), px = e.clientX - r.left, py = e.clientY - r.top;
  const x = wx(px), y = wy(py); view.s *= Math.exp(-e.deltaY * .0015); view.x = x - (px - W / 2) / view.s; view.y = y + (py - H / 2) / view.s; redraw(); }, { passive: false });
let drag = null;
cv.addEventListener('pointerdown', e => { drag = [e.clientX, e.clientY]; cv.setPointerCapture(e.pointerId); cv.classList.add('drag'); });
cv.addEventListener('pointerup', () => { drag = null; cv.classList.remove('drag'); });
cv.addEventListener('pointermove', e => { const r = cv.getBoundingClientRect(), px = e.clientX - r.left, py = e.clientY - r.top, tip = $('tip');
  if (drag) { view.x -= (e.clientX - drag[0]) / view.s; view.y += (e.clientY - drag[1]) / view.s; drag = [e.clientX, e.clientY]; tip.style.display = 'none'; redraw(); return; }
  $('pos').textContent = `${wx(px).toFixed(1)}, ${wy(py).toFixed(1)}`;
  const text = hover(px, py); tip.style.display = text ? 'block' : 'none';
  if (text) { tip.textContent = text; tip.style.left = Math.min(px + 14, W - 370) + 'px'; tip.style.top = Math.min(py + 14, H - tip.offsetHeight - 6) + 'px'; } });
cv.addEventListener('pointerleave', () => { $('tip').style.display = 'none'; });

$('title').textContent = D.scene;
$('summary').textContent = `${F.length} faces, ${I.length} island${I.length === 1 ? '' : 's'}, ${E.length} entities`
  + (D.terrain ? `, heights ${D.terrain.minHeight} to ${D.terrain.maxHeight} m` : '');
$('notes').innerHTML = D.notes.map(n => `<div class="note"></div>`).join(''); [...$('notes').children].forEach((el, i) => el.textContent = D.notes[i]);
for (const [key, label, colour] of KINDS) { const n = E.filter(e => e.kind === key).length; if (!n) continue;
  const l = document.createElement('label'), box = document.createElement('input'); box.type = 'checkbox'; box.checked = show[key];
  box.onchange = () => { show[key] = box.checked; redraw(); };
  const sw = document.createElement('span'); sw.className = 'sw'; sw.style.background = colour;
  const num = document.createElement('span'); num.className = 'n'; num.textContent = n;
  l.append(box, sw, document.createTextNode(label), num); $('kinds').append(l); }
$('smallCount').textContent = `(${small.length}, under ${D.small} faces)`;
small.slice().sort((a, b) => (I[a].scripted - I[b].scripted) || (I[a].faces - I[b].faces)).forEach(k => { const s = I[k], r = document.createElement('div');
  r.className = 'row'; const ring = document.createElement('span'); ring.className = 'ring'; ring.style.borderColor = s.scripted ? '#f2b84b' : '#ff5a4e';
  const t = document.createElement('span'); t.textContent = `${s.faces} face${s.faces === 1 ? '' : 's'}, groups ${Object.keys(s.groups).join(' ')}`;
  const n = document.createElement('span'); n.className = 'n'; n.textContent = `${s.centre[0].toFixed(0)}, ${s.centre[1].toFixed(0)}`;
  r.append(ring, t, n); r.onclick = () => fit(s.bounds, 12); $('islands').append(r); });
if (!small.length) $('islands').innerHTML = '<div class="sub">None.</div>';
const ids = Object.entries(D.idsWithoutFaces);
if (!ids.length) $('ids').innerHTML = '<div class="sub">None.</div>';
ids.forEach(([id, names]) => { const d = document.createElement('div'), b = document.createElement('b'); b.textContent = id;
  d.append(b, document.createTextNode(' ' + names.join(', '))); d.className = 'row';
  d.onclick = () => { $('search').value = names[0]; search(); }; $('ids').append(d); });
function search() { const q = $('search').value.trim().toLowerCase();
  if (!q) { matches = null; $('matches').textContent = ''; redraw(); return; }
  matches = new Set(E.filter(e => [e.name, e.prefab, ...e.scripts, ...e.tags, ...Object.keys(e.nav), ...Object.values(e.nav).map(String)]
    .some(t => t.toLowerCase().includes(q))));
  $('matches').textContent = `${matches.size} match${matches.size === 1 ? '' : 'es'}`; redraw(); }
$('search').addEventListener('input', search);
for (const id of ['showTerrain', 'showNav', 'showRings', 'navMode']) $(id).addEventListener('change', redraw);
addEventListener('resize', resize);
if (D.terrain) { img = new Image(); img.onload = redraw; img.src = D.terrain.png; }
resize(); fit(bounds(), 5);
</script></body></html>
"""


if __name__ == "__main__":
    sys.exit(main())
