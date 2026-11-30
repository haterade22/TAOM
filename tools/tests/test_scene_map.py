#!/usr/bin/env python3
"""Contract tests for tools/scene_map.py: entity positions, entity kinds, the terrain image, the page data,
and the page's own script (run in Node against a stub page; skipped without Node).

Run:  python -m unittest tools.tests.test_scene_map
"""
import io
import json
import math
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import scene_map as sm  # noqa: E402
from tools.tests.test_audit_scene_navmesh import navmesh  # noqa: E402
from tools.tests.test_scene_bin import png_gray, sized, terrain_file  # noqa: E402

HALF_PI = math.pi / 2


def scene_xml(entities, terrain=""):
    return f"<scene>{terrain}<entities>{entities}</entities></scene>".encode()


def entity(name="", prefab="", pos="0, 0, 0", rot=None, scale=None, scripts="", tags="", children="", levels=""):
    attrs = (f' name="{name}"' if name else "") + (f' prefab="{prefab}"' if prefab else "")
    t = f'<transform position="{pos}"' + (f' rotation_euler="{rot}"' if rot else "") + (f' scale="{scale}"' if scale else "") + "/>"
    return (f"<game_entity{attrs}>{t}"
            + (f"<tags>{tags}</tags>" if tags else "") + (f"<scripts>{scripts}</scripts>" if scripts else "")
            + (f"<levels>{levels}</levels>" if levels else "")
            + (f"<children>{children}</children>" if children else "") + "</game_entity>")


def script(name, **variables):
    rows = "".join(f'<variable name="{k}" value="{v}"/>' for k, v in variables.items())
    return f'<script name="{name}"><variables>{rows}</variables></script>'


def positions(xml):
    return {e.name: tuple(round(c, 4) for c in e.position) for e in sm.read_entities(xml)}


class TransformTests(unittest.TestCase):
    """Mat3.ApplyEulerAngles (TaleWorlds.Library, v1.5.7): about up (z), then side (x), then forward (y),
    each about the entity's own axis. Side is +x, forward +y, up +z."""

    def test_child_offset_adds_to_the_parent(self):
        got = positions(scene_xml(entity("p", pos="10, 20, 3", children=entity("c", pos="1, 2, 0.5"))))
        self.assertEqual(got, {"p": (10.0, 20.0, 3.0), "c": (11.0, 22.0, 3.5)})

    def test_parent_turn_about_up_turns_the_child_offset(self):
        got = positions(scene_xml(entity("p", pos="10, 20, 0", rot=f"0, 0, {HALF_PI}", children=entity("c", pos="1, 0, 0"))))
        self.assertEqual(got["c"], (10.0, 21.0, 0.0))

    def test_parent_scale_stretches_the_child_offset(self):
        got = positions(scene_xml(entity("p", pos="10, 20, 0", rot=f"0, 0, {HALF_PI}", scale="2, 2, 2",
                                         children=entity("c", pos="1, 0, 0"))))
        self.assertEqual(got["c"], (10.0, 22.0, 0.0))

    def test_tilt_about_side_lifts_forward(self):
        got = positions(scene_xml(entity("p", rot=f"{HALF_PI}, 0, 0", children=entity("c", pos="0, 1, 0"))))
        self.assertEqual(got["c"], (0.0, 0.0, 1.0))

    def test_roll_about_forward_drops_side(self):
        got = positions(scene_xml(entity("p", rot=f"0, {HALF_PI}, 0", children=entity("c", pos="1, 0, 0"))))
        self.assertEqual(got["c"], (0.0, 0.0, -1.0))

    def test_up_is_applied_before_side(self):
        """Turn 90 degrees about up, then tilt 90 about the entity's own side: forward ends pointing up, and the
        entity's side axis, which the first turn moved to world +y, stays there."""
        got = positions(scene_xml(entity("p", rot=f"{HALF_PI}, 0, {HALF_PI}",
                                         children=entity("f", pos="0, 1, 0") + entity("s", pos="1, 0, 0"))))
        self.assertEqual(got["f"], (0.0, 0.0, 1.0))
        self.assertEqual(got["s"], (0.0, 1.0, 0.0))

    def test_grandchild_goes_through_both_parents(self):
        got = positions(scene_xml(entity("a", pos="5, 5, 0", rot=f"0, 0, {HALF_PI}", children=entity(
            "b", pos="1, 0, 0", rot=f"0, 0, {HALF_PI}", children=entity("c", pos="1, 0, 0")))))
        self.assertEqual(got["b"], (5.0, 6.0, 0.0))
        self.assertEqual(got["c"], (4.0, 6.0, 0.0))


class EntityTests(unittest.TestCase):
    def test_name_falls_back_to_the_prefab(self):
        ents = sm.read_entities(scene_xml(entity(prefab="sp_npc") + entity(name="torch_a", prefab="torch")))
        self.assertEqual([(e.name, e.prefab) for e in ents], [("sp_npc", "sp_npc"), ("torch_a", "torch")])

    def test_scripts_tags_levels_and_navmesh_ids(self):
        e = sm.read_entities(scene_xml(entity(
            prefab="siege_ladder_a_spawner", tags='<tag name="ladder_r"/>', levels='<level name="siege"/>',
            scripts=script("SiegeLadderSpawner", OnWallNavMeshId=555, SideTag="right", Unset=-1))))[0]
        self.assertEqual(e.scripts, ["SiegeLadderSpawner"])
        self.assertEqual(e.tags, ["ladder_r"])
        self.assertEqual(e.levels, ["siege"])
        self.assertEqual(e.nav_ids, {"OnWallNavMeshId": 555})

    def test_kinds(self):
        cases = [
            (entity(prefab="sp_npc"), "spawn"),
            (entity(name="spawnpoint_player"), "spawn"),
            (entity(prefab="x", scripts=script("SiegeLadderSpawner")), "siege"),
            (entity(prefab="x", scripts=script("WallSegment")), "siege"),
            (entity(prefab="x", scripts=script("CastleGate")), "siege"),
            (entity(prefab="x", scripts=script("DeploymentPoint")), "siege"),
            (entity(prefab="strategic_archer_point"), "tactical"),
            (entity(prefab="x", scripts=script("TacticalPosition")), "tactical"),
            (entity(prefab="_barrier_4x4m"), "barrier"),
            (entity(prefab="x", scripts=script("AnimationPoint")), "usable"),
            (entity(prefab="x", scripts=script("ChairUsePoint")), "usable"),
            (entity(name="torch_wall_a", scripts=script("LightCycle")), "light"),
            (entity(prefab="bd_barrel_a"), "other"),
        ]
        for xml, want in cases:
            with self.subTest(xml=xml[:60]):
                self.assertEqual(sm.read_entities(scene_xml(xml))[0].kind, want)

    def test_siege_wins_over_spawn_in_a_name(self):
        e = sm.read_entities(scene_xml(entity(prefab="sp_x", scripts=script("BatteringRamSpawner"))))[0]
        self.assertEqual(e.kind, "siege")


TERRAIN_TAG = ('<terrain enabled="true" node_dimension_x="2" node_dimension_y="1" node_size="10.000" '
               'min_height="0.000" max_height="10.000"><layers>'
               '<layer name="snowfield"><summer><textures><texture type="diffusemap" name="snow_a"/></textures></summer></layer>'
               '<layer name="l2"><summer><textures><texture type="diffusemap" name="grass_green_b"/></textures></summer></layer>'
               '</layers></terrain>')


def flat_terrain(height_value=0):
    """Two 3x3 nodes side by side: node 0 is all layer 0, node 1 is all layer 1."""
    h = sized(png_gray(3, 3, 16, [height_value] * 9))
    full = sized(png_gray(3, 3, 8, [255] * 9))
    none = struct.pack("<I", 0)
    w0 = struct.pack("<I", 1) + full + none * 15
    w1 = none + struct.pack("<I", 1) + full + none * 14
    return terrain_file({b"HGHT": [h, h], b"WGHT": [w0, w1]})


class TerrainImageTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name, "field")
        self.dir.mkdir()
        (self.dir / "scene.xscene").write_bytes(scene_xml("", TERRAIN_TAG))
        (self.dir / "terrain.bin").write_bytes(flat_terrain())

    def tearDown(self):
        self.tmp.cleanup()

    def test_layers_are_read_with_their_diffuse_texture(self):
        layers = sm.terrain_layers((self.dir / "scene.xscene").read_bytes())
        self.assertEqual(layers, [("snowfield", "snow_a"), ("l2", "grass_green_b")])

    def test_image_spans_the_node_grid_and_takes_layer_colours(self):
        img = sm.terrain_image(self.dir, max_pixels=64)
        self.assertEqual(img.world, (0.0, 0.0, 20.0, 10.0))
        self.assertEqual(img.pixels.shape, (3, 5, 3))
        left, right = img.pixels[1, 0], img.pixels[1, 4]
        # flat ground: the shade is the same everywhere, so the two halves differ only by the layer colour
        self.assertGreater(int(left.min()), 150)                     # snow is light on all three channels
        self.assertGreater(int(right[1]), int(right[0]))             # grass is green
        self.assertGreater(int(right[1]), int(right[2]))

    def test_north_is_up(self):
        """Row 0 of the image is the largest world y."""
        h_south_low = sized(png_gray(3, 3, 16, [0, 0, 0, 30000, 30000, 30000, 65535, 65535, 65535]))
        full = struct.pack("<I", 1) + sized(png_gray(3, 3, 8, [255] * 9)) + struct.pack("<I", 0) * 15
        (self.dir / "terrain.bin").write_bytes(terrain_file({b"HGHT": [h_south_low, h_south_low], b"WGHT": [full, full]}))
        img = sm.terrain_image(self.dir, max_pixels=64)
        self.assertGreater(float(img.heights[0, 0]), float(img.heights[2, 0]))

    def test_large_terrain_is_thinned_to_the_pixel_limit(self):
        img = sm.terrain_image(self.dir, max_pixels=3)
        self.assertLessEqual(max(img.pixels.shape[:2]), 3)
        self.assertEqual(img.world, (0.0, 0.0, 20.0, 10.0))


class PageTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name, "castle")
        self.dir.mkdir()
        ents = (entity(prefab="siege_ladder_a_spawner", pos="1, 1, 1", scripts=script("SiegeLadderSpawner", OnWallNavMeshId=100))
                + entity(prefab="gate", pos="2, 2, 0", scripts=script("CastleGate", NavigationMeshId=333))
                + entity(prefab="sp_npc", pos="10.5, 10.2, 5"))
        (self.dir / "scene.xscene").write_bytes(scene_xml(ents, TERRAIN_TAG))
        (self.dir / "terrain.bin").write_bytes(flat_terrain())
        (self.dir / "navmesh.bin").write_bytes(navmesh())

    def tearDown(self):
        self.tmp.cleanup()

    def test_page_data(self):
        data = sm.page_data(self.dir, small=2, max_pixels=64)
        self.assertEqual(data["scene"], "castle")
        self.assertEqual(len(data["vertices"]), 9 * 3)
        self.assertEqual([f["island"] for f in data["faces"]], [0, 0, 1])
        self.assertEqual([f["group"] for f in data["faces"]], [1, 100, 2])
        self.assertEqual([(i["faces"], i["small"], i["scripted"]) for i in data["islands"]], [(2, False, True), (1, True, False)])
        self.assertEqual(data["scripted"], {"100": ["OnWallNavMeshId"], "333": ["NavigationMeshId"]})
        self.assertEqual(data["idsWithoutFaces"], {"333": ["NavigationMeshId"]})
        self.assertEqual([e["kind"] for e in data["entities"]], ["siege", "siege", "spawn"])
        self.assertEqual(data["entities"][0]["nav"], {"OnWallNavMeshId": 100})
        self.assertTrue(data["terrain"]["png"].startswith("data:image/png;base64,"))
        self.assertEqual(data["terrain"]["world"], [0.0, 0.0, 20.0, 10.0])

    def test_scene_without_terrain_or_navmesh_still_makes_a_page(self):
        (self.dir / "terrain.bin").unlink()
        (self.dir / "navmesh.bin").unlink()
        data = sm.page_data(self.dir, small=2, max_pixels=64)
        self.assertIsNone(data["terrain"])
        self.assertEqual(data["faces"], [])
        self.assertEqual(len(data["entities"]), 3)
        self.assertEqual(sorted(data["notes"]), ["no navmesh.bin", "no terrain.bin"])

    def test_html_embeds_the_data_as_json_that_cannot_close_the_script(self):
        (self.dir / "scene.xscene").write_bytes(scene_xml(entity(name="evil&lt;/script&gt;&lt;b&gt;", pos="1, 1, 1"), TERRAIN_TAG))
        html = sm.build_page(self.dir, small=2, max_pixels=64)
        self.assertEqual(html.count("</script>"), html.count("<script"))
        start = html.index('<script id="scene-data" type="application/json">') + len('<script id="scene-data" type="application/json">')
        data = json.loads(html[start:html.index("</script>", start)])
        self.assertEqual(data["entities"][0]["name"], "evil</script><b>")

    def run_main(self, *argv):
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = sm.main(list(argv))
        return code, out.getvalue(), err.getvalue()

    def test_cli_writes_the_page(self):
        out = Path(self.tmp.name, "pages", "castle.html")
        code, text, _ = self.run_main(str(self.dir), "--out", str(out))
        self.assertEqual(code, 0)
        self.assertIn("<title>castle", out.read_text(encoding="utf-8"))
        self.assertIn(str(out), text)

    def test_cli_needs_an_out(self):
        with self.assertRaises(SystemExit):
            self.run_main(str(self.dir))

    def test_cli_batch_writes_a_page_per_scene_and_an_index(self):
        root = Path(self.tmp.name)
        other = root / "field"
        other.mkdir()
        (other / "scene.xscene").write_bytes(scene_xml(entity(prefab="sp_npc"), TERRAIN_TAG))
        (root / "broken").mkdir()
        (root / "broken" / "scene.xscene").write_bytes(b"<scene><entities>")
        out = root / "pages"
        code, _, err = self.run_main("--scenes", str(root), "--out-dir", str(out), "--small", "2")
        self.assertEqual(code, 2)                                    # the broken scene is NOT RUN, the rest are written
        self.assertIn("broken", err)
        self.assertTrue((out / "castle.html").is_file())
        self.assertTrue((out / "field.html").is_file())
        self.assertFalse((out / "broken.html").exists())
        index = (out / "index.html").read_text(encoding="utf-8")
        self.assertIn('<a href="castle.html">castle</a>', index)
        self.assertLess(index.index("castle.html"), index.index("field.html"))   # castle has a script id no face carries
        self.assertIn("no navmesh.bin", index)

    def test_index_row_counts(self):
        row = sm.index_row(sm.page_data(self.dir, small=2, max_pixels=64))
        self.assertEqual((row["faces"], row["islands"], row["small"], row["unscripted"], row["ids"], row["entities"]),
                         (3, 2, 1, 1, 1, 3))

    def test_cli_missing_scene_is_not_run(self):
        code, _, err = self.run_main(str(Path(self.tmp.name, "nope")), "--out", str(Path(self.tmp.name, "x.html")))
        self.assertEqual(code, 2)
        self.assertIn("ERROR", err)


STUB_PAGE = r"""
const made = {};
function el(id) {
  const e = { id, children: [], style: {}, classList: { add() {}, remove() {} }, handlers: {}, textContent: '', value: '',
    checked: true, offsetHeight: 20,
    append(...items) { this.children.push(...items); }, addEventListener(t, f) { this.handlers[t] = f; },
    getContext() { return new Proxy({}, { get: () => () => {}, set: () => true }); },
    getBoundingClientRect() { return { left: 0, top: 0, width: 1000, height: 800 }; }, setPointerCapture() {} };
  Object.defineProperty(e, 'innerHTML', { set(v) { this.children = []; this.html = v; }, get() { return this.html || ''; } });
  return e;
}
globalThis.document = { getElementById(id) { return made[id] || (made[id] = el(id)); }, createElement: t => el(t),
  createTextNode: text => ({ textContent: text }) };
made['scene-data'] = el('scene-data'); made['scene-data'].textContent = DATA;
made['navMode'] = el('navMode'); made['navMode'].value = 'island';
globalThis.devicePixelRatio = 1; globalThis.requestAnimationFrame = f => f(); globalThis.addEventListener = () => {};
globalThis.Image = class { set src(v) { if (this.onload) this.onload(); } };
"""

PROBE = r"""
const out = {};
const ladder = E.find(e => e.nav.OnWallNavMeshId);
out.entityTip = hover(sx(ladder.p[0]), sy(ladder.p[1]));
show.spawn = false;
out.faceTip = hover(sx(10.3), sy(10.3));
$('search').value = 'onwallnav'; search();
out.matches = matches.size; out.matchText = $('matches').textContent;
out.islandRows = $('islands').children.length;
$('islands').children[0].onclick();
out.viewAfterClick = [view.x, view.y];
out.idRows = $('ids').children.map(r => r.children.map(c => c.textContent).join(''));
out.kinds = $('kinds').children.length;
out.title = $('title').textContent; out.summary = $('summary').textContent;
console.log(JSON.stringify(out));
"""


@unittest.skipUnless(shutil.which("node"), "Node is not installed")
class PageScriptTests(unittest.TestCase):
    """The page's script, as shipped, run against a stub page: what hover says, what search matches, where an
    island row takes the view."""

    @classmethod
    def setUpClass(cls):
        with tempfile.TemporaryDirectory() as tmp:
            d = Path(tmp, "castle")
            d.mkdir()
            ents = (entity(prefab="siege_ladder_a_spawner", pos="1, 1, 1", scripts=script("SiegeLadderSpawner", OnWallNavMeshId=100))
                    + entity(prefab="gate", pos="2, 2, 0", scripts=script("CastleGate", NavigationMeshId=333))
                    + entity(prefab="sp_npc", pos="10.5, 10.2, 5"))
            (d / "scene.xscene").write_bytes(scene_xml(ents, TERRAIN_TAG))
            (d / "terrain.bin").write_bytes(flat_terrain())
            (d / "navmesh.bin").write_bytes(navmesh())
            html = sm.build_page(d, small=2, max_pixels=64)
            marker = '<script id="scene-data" type="application/json">'
            start = html.index(marker) + len(marker)
            end = html.index("</script>", start)
            code = html[html.index("<script>", end) + len("<script>"):html.rindex("</script>")]
            js = Path(tmp, "probe.js")
            js.write_text("const DATA = " + json.dumps(html[start:end]) + ";\n" + STUB_PAGE + code + PROBE, encoding="utf-8")
            run = subprocess.run(["node", str(js)], capture_output=True, text=True, timeout=60)
        if run.returncode != 0:
            raise AssertionError("the page script threw:\n" + run.stderr[-2000:])
        cls.out = json.loads(run.stdout.strip().splitlines()[-1])

    def test_header(self):
        self.assertEqual(self.out["title"], "castle")
        self.assertIn("3 faces, 2 islands, 3 entities", self.out["summary"])
        self.assertEqual(self.out["kinds"], 2)                       # siege and spawn; kinds with no entity get no row

    def test_hover_on_an_entity_names_its_scripts_and_navmesh_ids(self):
        tip = self.out["entityTip"]
        self.assertIn("siege_ladder_a_spawner", tip)
        self.assertIn("siege at 1, 1, 1", tip)
        self.assertIn("scripts SiegeLadderSpawner", tip)
        self.assertIn("OnWallNavMeshId = 100", tip)

    def test_hover_on_a_face_names_group_and_island(self):
        tip = self.out["faceTip"]
        self.assertIn("group 2", tip)
        self.assertIn("island 2 of 2: 1 face,", tip)
        self.assertIn("small island, no script names its groups", tip)

    def test_search_matches_script_variable_names(self):
        self.assertEqual(self.out["matches"], 1)
        self.assertEqual(self.out["matchText"], "1 match")

    def test_island_row_moves_the_view_to_the_island(self):
        self.assertEqual(self.out["islandRows"], 1)
        self.assertEqual(self.out["viewAfterClick"], [10.5, 10.5])

    def test_script_ids_without_faces_are_listed(self):
        self.assertEqual(self.out["idRows"], ["333 NavigationMeshId"])


if __name__ == "__main__":
    unittest.main()
