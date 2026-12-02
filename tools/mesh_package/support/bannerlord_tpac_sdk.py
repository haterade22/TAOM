"""TAOM's stand-in for the names the vendored mesh writer imports as `bannerlord_tpac_sdk`.

The add-on carries a 1,381-line package module (an older copy of the Editor-Free SDK's tpac.py:
texture, material, clip and animation writers). The two vendored files call nine names of it:
`_S`, `xxh64`, `lz4_compress`, `lz4_decompress`, `DATA_KIND`, `IMPORT_TYPE`, `ANIM_SETTINGS`,
`pack_rdc` and `rdc_path`. This module gives those nine from the libraries TAOM's tpac tools
already use and from `tools/tpac_rdc.py`, whose packer re-packs every Armory cache file byte for
byte. `_str` is here for the settings reader in the sibling `bannerlord_tw_formats.py`.

`tools/tests/test_tpac_write_mesh.py` holds this module against what the add-on's own module
produced for the same input (the stored digests in that test).

lz4 and xxhash are imported inside the functions: the Blender step imports the vendored writer
for its tangent function and its weight record, and Blender's Python has neither library.

The constants are the add-on's (bannerlord_tpac_sdk.py lines 1091 to 1094 at a0be1bf2; MIT,
Copyright (c) 2026 theartur2000, vendor/LICENSE-editor-free-sdk.txt).
"""
import os
import struct
import sys

IMPORT_TYPE = bytes.fromhex("7936ba3ebdde7a4c8634f121f6325e33")    # the import source item (<name>.fbx)
ANIM_SETTINGS = bytes.fromhex("f83d7de95742db409f421436e339d581")  # its FBX import settings segment
VERTEX_STREAM = bytes.fromhex("97f81dbb4f587047abf2663fe449f247")
# The data version written after each segment's hash. The vendored writer adds its two mesh
# types (both 0) to this table when it is imported.
DATA_KIND = {ANIM_SETTINGS: 4}
# The data version of a cache row, by type. Only the type this writer cooks is listed: a row of
# another type has a version nobody measured here, so pack_rdc refuses it.
RDC_VERSION = {VERTEX_STREAM: 1}


def _S(s):
    s = s.encode() if isinstance(s, str) else s
    return struct.pack("<i", len(s)) + s


def _str(b, o):
    n = struct.unpack_from("<i", b, o)[0]
    if not 0 <= n < 512:
        raise ValueError("string length %d at %d" % (n, o))
    return bytes(b[o + 4:o + 4 + n]), o + 4 + n


def xxh64(data, seed=0):
    import xxhash
    return xxhash.xxh64(bytes(data), seed=seed).intdigest()


def lz4_compress(src):
    import lz4.block
    return lz4.block.compress(bytes(src), store_size=False)


def lz4_decompress(src, raw_size):
    import lz4.block
    return lz4.block.decompress(bytes(src), uncompressed_size=raw_size)


def _tpac_rdc():
    tools = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    if tools not in sys.path:
        sys.path.insert(0, tools)
    import tpac_rdc
    return tpac_rdc


def rdc_path(package, rdc_dir=None):
    if not rdc_dir:
        raise ValueError("rdc_path needs the cache folder: this stand-in has no module default")
    return os.path.join(rdc_dir, _tpac_rdc().rdc_name(package))


def pack_rdc(entries, comp=0, flag=0):
    """entries = [(owner, data id, type, raw blob, h1, h2)]; `flag` is unused, as in the add-on."""
    rdc = _tpac_rdc()
    out = []
    for owner, data_id, type_guid, blob, h1, h2 in entries:
        if bytes(type_guid) not in RDC_VERSION:
            raise ValueError("no measured cache version for data type %s" % bytes(type_guid).hex())
        stored = lz4_compress(blob) if comp else blob
        packed = bool(comp) and len(stored) < len(blob)
        if not packed:
            stored = bytes(blob)
        out.append(rdc.Entry(bytes(owner), bytes(data_id), bytes(type_guid), len(blob), stored,
                             RDC_VERSION[bytes(type_guid)], (bytes(h1) + bytes(h2)).ljust(64, b"\0"), packed))
    return rdc.pack(out)
