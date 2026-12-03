"""TAOM's stand-in for the two names the vendored mesh writer imports as `bannerlord_tw_formats`:
the reader and the packer of an "Fbx import settings" segment (data version 4).

Both functions are the add-on's own, moved here with their field table (bannerlord_tw_formats.py
lines 70 to 101 at a0be1bf2; derived from the Bannerlord Editor-Free SDK, MIT, Copyright (c) 2026
theartur2000, vendor/LICENSE-editor-free-sdk.txt). The rest of that 540-line module (texture,
skeleton, clip cache and package readers) is not needed by the mesh writer and is not here.
"""
import struct

import bannerlord_tpac_sdk as tpac

FBX_BLEND_SHAPES = ["as_vertex_anim", "as_morph_anim", "as_separate_meshes", "ignore"]
FBX_UNITS = ["none", "mm", "dm", "cm", "m", "km", "Inch", "Foot", "Mile", "Yard"]
_FBX_FLAGS = ["import_meshes", "import_skeletons", "import_skeletal_animations", "import_morph_animations",
              "import_physics_shapes", "order_polygons_by_2nd_uv"]


def parse_fbx_import_settings(blob):
    d = {}
    s, o = tpac._str(blob, 0)
    d["blend_shapes_import_operation"] = s.decode()
    d["convert_to_z_up"], d["remove_shape_type_names"] = blob[o], blob[o + 1]
    o += 2
    s, o = tpac._str(blob, o)
    d["convert_to_unit"] = s.decode()
    d["tail_version"] = struct.unpack_from("<I", blob, o)[0]
    o += 4
    for i, k in enumerate(_FBX_FLAGS):
        d[k] = blob[o + i]
    o += 6
    n = struct.unpack_from("<i", blob, o)[0]
    o += 4
    d["meshes"] = []
    for _ in range(n):
        s, o = tpac._str(blob, o)
        m = {"name": s.decode(), "b": bytes(blob[o:o + 6])}
        o += 6
        s, o = tpac._str(blob, o)
        m["normals"] = s.decode()
        m["u"] = struct.unpack_from("<4I", blob, o)
        o += 16
        d["meshes"].append(m)
    n = struct.unpack_from("<i", blob, o)[0]
    o += 4
    d["takes"] = []
    for _ in range(n):
        s, o = tpac._str(blob, o)
        d["takes"].append((s.decode(), blob[o]))
        o += 1
    if o != len(blob):
        raise ValueError("fbx settings: %d bytes left" % (len(blob) - o))
    return d


def pack_fbx_import_settings(d):
    out = tpac._S(d["blend_shapes_import_operation"]) + bytes([d["convert_to_z_up"], d["remove_shape_type_names"]]) \
        + tpac._S(d["convert_to_unit"]) + struct.pack("<I", d["tail_version"]) + bytes(d[k] for k in _FBX_FLAGS) \
        + struct.pack("<i", len(d["meshes"]))
    for m in d["meshes"]:
        out += tpac._S(m["name"]) + m["b"] + tpac._S(m["normals"]) + struct.pack("<4I", *m["u"])
    out += struct.pack("<i", len(d["takes"]))
    for name, flag in d["takes"]:
        out += tpac._S(name) + bytes([flag])
    return out
