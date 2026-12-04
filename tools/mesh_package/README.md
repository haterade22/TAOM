# tools/mesh_package

The code behind `tools/tpac_write_mesh.py` (#1676): a mesh package and its cache file from an FBX, with no Modding
Kit import. The tool, its gate and the measurements are in
[kitless-mesh-export.md](../../docs/features/kitless-mesh-export.md).

## vendor/: the add-on's own two files, unchanged

| File | What it is |
|---|---|
| `vendor/bannerlord_blender_mesh.py` | A Blender mesh object to submesh arrays: positions, split normals, two UV sets, vertex colour, four skin weights by bone index, morph frames |
| `vendor/bannerlord_mesh_writer.py` | Submesh arrays to a metamesh package (edit data, records, import settings) and its `RuntimeDataCache` vertex streams |

Both are from **Bannerlord Bridge** (`kvilcins/bannerlord-bridge`, commit `a0be1bf2`, 2026-11-29), MIT License,
Copyright (c) 2026 GuglagEnabler, katdou (`vendor/LICENSE-bannerlord-bridge.txt`). They build on the
**Bannerlord Editor-Free SDK** (`theartur2000/bannerlord-editor-free-sdk`), MIT License, Copyright (c) 2026
theartur2000 (`vendor/LICENSE-editor-free-sdk.txt`).

They are byte for byte the add-on's files: `tools/tests/test_tpac_write_mesh.py` holds each against its git blob id.
Do not edit them. A change TAOM needs goes in `arrays.py`, before or after the call, and a fix to the files
themselves goes to the add-on's authors.

## support/: the nine names the two files import

The add-on runs the two files beside three more modules, an older copy of the SDK's package code (1,400 lines of
texture, material, clip and animation writers). The two files call nine names of it. `support/` gives those nine
under the module names the files import, from `xxhash`, `lz4` and `tools/tpac_rdc.py`, plus the add-on's reader and
packer of the FBX import settings segment, moved here with its notice. A test holds a package written through
`support/` against the content the add-on's own modules wrote for the same input.

## arrays.py: TAOM's part

The frame, the rig check, the weld, the Kit's submesh names, the material binding and the byte order of the vertex
colours (the converter has red and blue the other way round). Pure numpy, tested without
Blender.

## What is not here

The add-on's panel, its weight, morph and LOD operators, its item XML and its texture and material writers. Its
recipe for an armour piece is recorded in
[armour-piece-skinning.md](../../docs/reference/armour-piece-skinning.md).
