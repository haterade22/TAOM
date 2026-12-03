#!/usr/bin/env python3
"""Contract tests for tools/scene_bin.py, the reader for a scene's navmesh.bin and terrain.bin.

Run:  python -m unittest tools.tests.test_scene_bin

The synthetic files are built here byte by byte from the layout in
docs/reference/scene-binary-formats.md, with expected values written as literals. One class reads
real scenes from the install and skips without it.
"""
import os
import struct
import sys
import unittest
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path

import lz4.block

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import scene_bin as sb  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir, game_modules  # noqa: E402


# ---------------------------------------------------------------- builders

def face(verts, edges, group=0, flags=-18, version=2, b=0, f120=0, d=0):
    n = len(verts)
    return (struct.pack("<I", n) + struct.pack(f"<{n}I", *verts) + struct.pack(f"<{n}I", *edges)
            + struct.pack("<5iB", version, b, group, f120, flags, d))


def navmesh_body(verts, edge_count, faces, tag=b"NMG9"):
    out = tag + struct.pack("<I", len(verts))
    for v in verts:
        out += struct.pack("<3f", *v)
    out += struct.pack("<I", edge_count) + struct.pack("<6i", -1, 0, 1, -1, -1, 0) * edge_count
    out += struct.pack("<I", len(faces)) + b"".join(faces)
    return out + struct.pack("<I", 32) + bytes(256)


def navmesh_file(body, magic=b"RNM1", unknown=bytes(16), **packing):
    packed = lz4.block.compress(body, store_size=False, **packing)
    size = 40 + len(packed)
    return magic + struct.pack("<I", size) + struct.pack("<3Q", 3, len(body), size) + unknown + packed


def kit_file(body, unknown=bytes(16)):
    """A file packed as the Modding Kit packs it."""
    return navmesh_file(body, unknown=unknown, mode="high_compression", compression=12)


def two_islands():
    """Two quads that share edge 0, and one triangle that shares nothing: islands of 2 faces and 1 face."""
    verts = [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1), (2, 0, 1), (2, 1, 1), (10, 10, 5), (11, 10, 5), (10, 11, 5)]
    faces = [face((0, 1, 2, 3), (0, 1, 2, 3), group=1),
             face((1, 4, 5, 2), (4, 5, 6, 0), group=100, flags=-34),
             face((6, 7, 8), (7, 8, 9), group=2)]
    return navmesh_file(navmesh_body(verts, 10, faces))


def png_gray(width, height, depth, values):
    """A non-interlaced greyscale PNG with filter 0 on every row."""
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))
    rows = b""
    for y in range(height):
        row = values[y * width:(y + 1) * width]
        rows += b"\x00" + (struct.pack(f">{width}H", *row) if depth == 16 else bytes(row))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, depth, 0, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))


def terrain_file(parts):
    """parts: {tag: list of per-node byte strings}. The 0x70 header, then per part: a u32 offset per node, a
    40-byte block header (3, raw size, block size, 0, 0) and one LZ4 block. The table's size field is the
    block size, without the node offsets; its first field is 1 in every file read so far."""
    order = [b"MIDX", b"HGHT", b"NRML", b"WGHT", b"PHYM"]
    head = b"ZGR6RTRN" + struct.pack("<I", 2)
    body = b""
    table = b""
    for tag in order:
        nodes = parts.get(tag, [])
        raw = b"".join(nodes)
        offs, pos = [], 0
        for n in nodes:
            offs.append(pos)
            pos += len(n)
        packed = lz4.block.compress(raw, store_size=False) if raw else b""
        block = struct.pack("<5Q", 3, len(raw), 40 + len(packed), 0, 0) + packed
        table += tag + struct.pack("<4I", 1, 0x70 + len(body), len(block), len(raw))
        body += struct.pack(f"<{len(offs)}I", *offs) + block
    return head + table + body


def sized(data):
    return struct.pack("<I", len(data)) + data


# ---------------------------------------------------------------- navmesh

class NavmeshTests(unittest.TestCase):
    def test_reads_vertices_faces_and_fields(self):
        nav = sb.read_navmesh(two_islands())
        self.assertEqual(len(nav.vertices), 9)
        self.assertEqual(nav.vertices[6], (10.0, 10.0, 5.0))
        self.assertEqual(nav.edge_count, 10)
        self.assertEqual([len(f.vertices) for f in nav.faces], [4, 4, 3])
        self.assertEqual(nav.faces[1].vertices, (1, 4, 5, 2))
        self.assertEqual(nav.faces[1].edges, (4, 5, 6, 0))
        self.assertEqual([f.group for f in nav.faces], [1, 100, 2])
        self.assertEqual(nav.faces[1].flags, -34)

    def test_islands_follow_shared_edges_largest_first(self):
        nav = sb.read_navmesh(two_islands())
        islands = sb.navmesh_islands(nav)
        self.assertEqual([i.faces for i in islands], [[0, 1], [2]])
        self.assertEqual(islands[0].groups, {1: 1, 100: 1})
        self.assertEqual(islands[1].groups, {2: 1})

    def test_island_centre_and_area(self):
        nav = sb.read_navmesh(two_islands())
        small = sb.navmesh_islands(nav)[1]
        self.assertAlmostEqual(small.area, 0.5)
        self.assertAlmostEqual(small.centre[0], 31 / 3)
        self.assertAlmostEqual(small.centre[1], 31 / 3)
        self.assertAlmostEqual(small.centre[2], 5.0)
        big = sb.navmesh_islands(nav)[0]
        self.assertAlmostEqual(big.area, 2.0)
        self.assertEqual(big.bounds, (0.0, 0.0, 2.0, 1.0))

    def test_shared_vertex_alone_does_not_join(self):
        verts = [(0, 0, 0), (1, 0, 0), (0, 1, 0), (-1, 0, 0), (0, -1, 0)]
        faces = [face((0, 1, 2), (0, 1, 2)), face((0, 3, 4), (3, 4, 5))]
        nav = sb.read_navmesh(navmesh_file(navmesh_body(verts, 6, faces)))
        self.assertEqual(len(sb.navmesh_islands(nav)), 2)

    def test_face_record_version_decides_the_fields(self):
        """The engine reads the byte field only at record version 2 and the group at version 1 or 2."""
        def rec(version, *ints):
            return (struct.pack("<I", 3) + struct.pack("<3I", 0, 1, 2) + struct.pack("<3I", 0, 1, 2)
                    + struct.pack(f"<{1 + len(ints)}i", version, *ints) + struct.pack("<iiB", 0, -18, 0))
        verts = [(0, 0, 0), (1, 0, 0), (0, 1, 0)]
        nav = sb.read_navmesh(navmesh_file(navmesh_body(verts, 3, [rec(1, 77), rec(0), rec(2, 5, 78)])))
        self.assertEqual([(f.group, f.b) for f in nav.faces], [(77, 0), (0, 0), (78, 5)])

    def test_wrong_container_is_named(self):
        with self.assertRaisesRegex(sb.SceneBinError, "RNM1"):
            sb.read_navmesh(navmesh_file(navmesh_body([], 0, []), magic=b"XXXX"))

    def test_older_uncompressed_file_is_refused_by_name(self):
        with self.assertRaisesRegex(sb.SceneBinError, "older"):
            sb.read_navmesh(struct.pack("<I", 100) + bytes(64))

    def test_wrong_body_tag_is_named(self):
        with self.assertRaisesRegex(sb.SceneBinError, "NMG7"):
            sb.read_navmesh(navmesh_file(navmesh_body([], 0, [], tag=b"NMG7")))

    def nmg8(self):
        """One triangle in the older body: an edge has 20 bytes, without the last field."""
        return (b"NMG8" + struct.pack("<I", 3) + struct.pack("<9f", 0, 0, 1, 1, 0, 2, 0, 1, 3) + struct.pack("<I", 3)
                + struct.pack("<5i", -1, 0, 1, -1, -1) * 3 + struct.pack("<I", 1) + face((0, 1, 2), (0, 1, 2), group=7)
                + struct.pack("<I", 32) + bytes(256))

    def test_regroup_changes_the_four_bytes_of_the_named_faces_only(self):
        unknown = bytes(range(16))
        faces = [face((0, 1, 2, 3), (0, 1, 2, 3), group=122, flags=-34, b=0x12345, f120=7, d=1),
                 struct.pack("<I6I", 3, 0, 1, 2, 0, 1, 2) + struct.pack("<4iB", 1, 122, 9, -18, 0)]      # a version 1 record has no byte field
        body = navmesh_body([(122, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)], 4, faces)
        data = kit_file(body, unknown)
        self.assertEqual(sb.regroup(data, {}), data)
        for index, at in ((0, body.index(faces[0]) + 4 + 32 + 8), (1, body.index(faces[1]) + 4 + 24 + 4)):
            with self.subTest(index):
                new = sb.regroup(data, {index: 251})
                expected = body[:at] + struct.pack("<i", 251) + body[at + 4:]
                self.assertEqual(new, kit_file(expected, unknown))
                self.assertEqual([f.group for f in sb.read_navmesh(new).faces], [251 if i == index else 122 for i in range(2)])

    def test_regroup_changes_the_level_mask_of_a_face(self):
        verts = [(0, 0, 1), (1, 0, 1), (1, 1, 1)]
        faces = lambda flags: [face((0, 1, 2), (0, 1, 2), group=5, flags=flags, f120=3), face((0, 1, 2), (0, 1, 2), group=6, flags=-34)]  # noqa: E731
        data = kit_file(navmesh_body(verts, 3, faces(-34)))
        self.assertEqual(sb.regroup(data, {}, {0: -50}), kit_file(navmesh_body(verts, 3, faces(-50))))

    def test_regroup_refuses_a_face_without_an_id_and_a_file_of_another_form(self):
        plain = struct.pack("<I6I", 3, 0, 1, 2, 0, 1, 2) + struct.pack("<3iB", 0, 0, -18, 0)              # version 0: no id
        body = navmesh_body([(0, 0, 1), (1, 0, 1), (1, 1, 1)], 3, [plain])
        good = kit_file(navmesh_body([(0, 0, 1), (1, 0, 1), (1, 1, 1)], 3, [face((0, 1, 2), (0, 1, 2), group=1)]))
        for text, data, new in [("face 0 of 1 has no group id", kit_file(body), {0: 5}), ("face 1 of 1", good, {1: 5}), ("face -1 of 1", good, {-1: 5}),
                                ("not packed as", navmesh_file(body), {}), ("not packed as", good + b"\0", {}),
                                ("not packed as", good[:4] + struct.pack("<I", len(good)) + good[8:], {})]:
            with self.subTest(text), self.assertRaisesRegex(sb.SceneBinError, text):
                sb.regroup(data, new)

    def test_installed_scene_files_come_back_byte_for_byte(self):
        modules = game_modules(DEFAULT_GAME_ROOT)
        files = [p for p in (modules / "SandBoxCore/SceneObj/empire_town_n/navmesh.bin", modules / "TAOM_Map/SceneObj/taom_rohan_castle_helms_deep_forceatmo/navmesh.bin",
                             modules / "TAOM_Map/SceneObj/taom_gondor_town_serelond_forceatmo/navmesh.bin") if p.is_file()]
        if not files:
            self.skipTest("no scene is installed")
        for path in files:
            with self.subTest(path.parent.name):
                data = path.read_bytes()
                self.assertEqual(sb.regroup(data, {}), data)

    def test_level_masks_come_from_the_list_and_not_from_the_place(self):
        root = ET.fromstring('<scene><levels><level name="base" mask="1"/><level name="siege" mask="64"/><level name="civilian" mask="128"/></levels></scene>')
        self.assertEqual(sb.level_masks(root), {"base": 1, "siege": 64, "civilian": 128})
        self.assertEqual(sb.level_masks(ET.fromstring('<scene><levels><level name="base"/><level name="siege"/></levels></scene>')), {"base": 1, "siege": 2})

    def test_older_body_has_shorter_edges(self):
        nav = sb.read_navmesh(navmesh_file(self.nmg8()))
        self.assertEqual((nav.vertices[2], nav.edge_count, nav.faces[0].group), ((0, 1, 3), 3, 7))

    def test_navmesh_prefab_is_the_body_behind_its_size(self):
        body = self.nmg8()
        self.assertEqual(sb.read_navmesh_prefab(struct.pack("<I", len(body)) + body).faces[0].group, 7)
        for data in (struct.pack("<I", len(body)) + body[:-1], struct.pack("<I", 0) + body, b"\x01"):
            with self.subTest(len(data)), self.assertRaises(sb.SceneBinError):
                sb.read_navmesh_prefab(data)
        with self.assertRaisesRegex(sb.SceneBinError, "navmesh prefab: body"):
            sb.read_navmesh_prefab(struct.pack("<I", 8) + b"XXXX" + bytes(4))

    def test_cut_file_is_an_error_not_a_short_mesh(self):
        data = two_islands()
        with self.assertRaises(sb.SceneBinError):
            sb.read_navmesh(data[:len(data) - 20])

    def test_edge_index_past_the_table_is_an_error(self):
        verts = [(0, 0, 0), (1, 0, 0), (0, 1, 0)]
        nav_bytes = navmesh_file(navmesh_body(verts, 2, [face((0, 1, 2), (0, 1, 9))]))
        with self.assertRaisesRegex(sb.SceneBinError, "edge"):
            sb.read_navmesh(nav_bytes)


# ---------------------------------------------------------------- terrain

class TerrainTests(unittest.TestCase):
    def setUp(self):
        self.h0 = png_gray(2, 2, 16, [0, 65535, 32768, 100])
        self.h1 = png_gray(2, 2, 16, [1, 2, 3, 4])
        w = png_gray(2, 2, 8, [255, 0, 10, 20])
        slots0 = struct.pack("<I", 1) + sized(w) + struct.pack("<I", 0) * 15
        slots1 = struct.pack("<I", 0) * 2 + struct.pack("<I", 1) + sized(w) + struct.pack("<I", 0) * 13
        self.data = terrain_file({b"HGHT": [sized(self.h0), sized(self.h1)], b"WGHT": [slots0, slots1]})

    def test_part_table(self):
        t = sb.read_terrain(self.data)
        self.assertEqual(sorted(t.parts), ["HGHT", "MIDX", "NRML", "PHYM", "WGHT"])
        self.assertEqual(t.parts["HGHT"].nodes, 2)
        self.assertEqual(t.parts["PHYM"].nodes, 0)

    def test_heights_scale_between_min_and_max(self):
        t = sb.read_terrain(self.data)
        grid = t.node_heights(0, min_height=10.0, max_height=20.0)
        self.assertEqual((grid.width, grid.height), (2, 2))
        self.assertAlmostEqual(grid.values[0], 10.0)
        self.assertAlmostEqual(grid.values[1], 20.0)
        self.assertAlmostEqual(grid.values[2], 10.0 + 32768 / 65535 * 10.0)
        self.assertAlmostEqual(t.node_heights(1, 0.0, 65535.0).values[3], 4.0)

    def test_weights_name_the_used_layer_slots(self):
        t = sb.read_terrain(self.data)
        w0, w1 = t.node_weights(0), t.node_weights(1)
        self.assertEqual(sorted(w0), [0])
        self.assertEqual(sorted(w1), [2])
        self.assertEqual(list(w0[0].values), [255, 0, 10, 20])

    def test_node_index_out_of_range(self):
        with self.assertRaises(sb.SceneBinError):
            sb.read_terrain(self.data).node_heights(2, 0.0, 1.0)

    def test_wrong_magic(self):
        with self.assertRaisesRegex(sb.SceneBinError, "ZGR6RTRN"):
            sb.read_terrain(b"NOPENOPE" + self.data[8:])

    def test_png_filters_are_undone(self):
        """Row filters 1 (sub), 2 (up), 3 (average) and 4 (Paeth) on an 8-bit image."""
        want = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150]
        w, h = 3, 5

        def filt(kind, y):
            row, prev = want[y * w:(y + 1) * w], (want[(y - 1) * w:y * w] if y else [0] * w)
            out = []
            for x in range(w):
                a, b, c = (row[x - 1] if x else 0), prev[x], (prev[x - 1] if x else 0)
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                paeth = a if pa <= pb and pa <= pc else b if pb <= pc else c
                pred = {0: 0, 1: a, 2: b, 3: (a + b) // 2, 4: paeth}[kind]
                out.append((row[x] - pred) & 0xFF)
            return bytes([kind]) + bytes(out)

        raw = b"".join(filt(k, y) for y, k in enumerate([0, 1, 2, 3, 4]))

        def chunk(tag, data):
            return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))
        png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 0, 0, 0, 0))
               + chunk(b"IDAT", zlib.compress(raw)[:7]) + chunk(b"IDAT", zlib.compress(raw)[7:]) + chunk(b"IEND", b""))
        grid = sb.decode_gray_png(png)
        self.assertEqual(list(grid.values), want)

    def test_colour_png_is_refused(self):
        def chunk(tag, data):
            return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))
        png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 1, 1, 8, 6, 0, 0, 0)) + chunk(b"IEND", b"")
        with self.assertRaises(sb.SceneBinError):
            sb.decode_gray_png(png)


# ---------------------------------------------------------------- the install

GAME = game_dir(DEFAULT_GAME_ROOT)
OPEN_FIELD = Path(GAME, "Modules", "TAOM_Map", "SceneObj", "taom_rohan_battle_001_forceatmo")


@unittest.skipUnless((OPEN_FIELD / "navmesh.bin").is_file() and (OPEN_FIELD / "terrain.bin").is_file(),
                     "TAOM_Map's taom_rohan_battle_001 scene is not installed")
class InstallTests(unittest.TestCase):
    def test_real_navmesh_parses_to_its_end(self):
        nav = sb.read_navmesh((OPEN_FIELD / "navmesh.bin").read_bytes())
        self.assertGreater(len(nav.faces), 1000)
        self.assertTrue(all(len(f.vertices) in (3, 4) for f in nav.faces))
        self.assertEqual(sum(len(i.faces) for i in sb.navmesh_islands(nav)), len(nav.faces))

    def test_real_terrain_heights_agree_with_the_navmesh(self):
        """On an open battle field the navmesh lies on the ground, so the two files check each other. A wrong
        node order, axis or height scale fails this. Measured 2026-11-28: median 0.065 m, 90 percent within
        0.21 m, 25,253 vertices."""
        gap = sb.navmesh_terrain_gap(OPEN_FIELD)
        self.assertLess(gap.median, 0.2, gap)
        self.assertLess(gap.p90, 1.0, gap)
        self.assertGreater(gap.samples, 5000)


if __name__ == "__main__":
    unittest.main()
