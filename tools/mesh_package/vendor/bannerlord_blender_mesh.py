# Derived from Bannerlord Editor-Free SDK (MIT), Copyright (c) 2026 theartur2000.
# Upstream: https://github.com/theartur2000/bannerlord-editor-free-sdk
# Full license: LICENSES/Bannerlord-Editor-Free-SDK-MIT.txt
"""Blender geometry bridge for the offline Bannerlord mesh writer.

Coordinates are world-space metres, Z-up. Armature pose is never baked into
clothing: weights address the Native human skeleton, not Blender bone order.
"""
import os
import re
import struct
import json
import numpy as np
import bpy


def native_bone_names(game_root):
    import bannerlord_tpac_sdk as tpac
    path = os.path.join(game_root, 'Modules', 'Native', 'EmAssetPackages', 'human', 'human.tpac')
    skeleton = bytes.fromhex('d5a335c6bbeadd45883eaa57e4196113')
    definition = bytes.fromhex('377dd01120e76b40ab67c846f96a8771')
    with open(path, 'rb') as f:
        h = f.read(36)
        meta = h + f.read(struct.unpack_from('<I', h, 28)[0])
        marker = skeleton
        pos = meta.find(marker)
        while pos >= 0:
            n = struct.unpack_from('<I', meta, pos + 36)[0]
            name = meta[pos + 40:pos + 40 + n].decode('utf8')
            if name == 'human_skeleton':
                r = pos + 40 + n
                end = r + 8 + struct.unpack_from('<I', meta, r)[0]
                count = struct.unpack_from('<I', meta, end + 8)[0]
                for i in range(count):
                    q = end + 12 + 69 * i
                    if meta[q + 40:q + 56] != definition:
                        continue
                    offset, raw, stored = struct.unpack_from('<QQQ', meta, q)
                    f.seek(offset)
                    data = f.read(stored)
                    if stored < raw:
                        data = tpac.lz4_decompress(data, raw)
                    o = 4 + struct.unpack_from('<I', data)[0]
                    nb = struct.unpack_from('<I', data, o)[0]
                    o += 4
                    names = []
                    for _ in range(nb):
                        length = struct.unpack_from('<I', data, o)[0]
                        names.append(data[o + 4:o + 4 + length].decode('utf8'))
                        o += 4 + length + 68
                    return names
            pos = meta.find(marker, pos + 16)
    raise RuntimeError('Native human_skeleton definition not found: ' + path)


def bone_indices(obj, names):
    def norm(s):
        return re.sub('[^a-z0-9]', '', s.lower())
    lookup = {norm(n): i for i, n in enumerate(names)}
    result = {}
    for vg in obj.vertex_groups:
        idx = lookup.get(norm(vg.name))
        # TpacTool rigs explicitly encode the runtime skeleton index.
        m = re.fullmatch(r'bip01_.+_(\d+)', vg.name, re.I)
        if idx is None and m:
            idx = int(m.group(1))
        if idx is not None and 0 <= idx < len(names):
            result[vg.index] = idx
    return result


def export_corner_normals(mesh, normal_matrix, object_name):
    """Keep valid split normals; repair undefined normals on export copies only."""
    raw = np.asarray([n.vector[:] for n in mesh.corner_normals], dtype=float)
    lengths = np.linalg.norm(raw, axis=1)
    bad = ~np.isfinite(raw).all(axis=1) | (lengths < 1e-12)
    if bad.any():
        # Area-weighted adjacent faces supply a meaningful direction even when
        # a decimated face itself has collapsed to a line or a point.
        points = np.asarray([v.co[:] for v in mesh.vertices], dtype=float)
        adjacent = np.zeros_like(points)
        face_normals = np.zeros_like(raw)
        for tri in mesh.loop_triangles:
            ids = list(tri.vertices)
            p = points[ids]
            n = np.cross(p[1] - p[0], p[2] - p[0])
            for vi in ids:
                adjacent[vi] += n
            for li in tri.loops:
                face_normals[li] += n
        for li in np.flatnonzero(bad):
            vi = mesh.loops[int(li)].vertex_index
            candidates = (face_normals[li], adjacent[vi], np.asarray(mesh.vertices[vi].normal[:]), np.array([0., 0., 1.]))
            raw[li] = next(n for n in candidates if np.isfinite(n).all() and np.linalg.norm(n) > 1e-12)
        print('[BannerlordBridge] %s: repaired %d undefined corner normals on export copy' % (object_name, int(bad.sum())))
    result = raw @ normal_matrix.T
    lengths = np.linalg.norm(result, axis=1, keepdims=True)
    if not np.isfinite(lengths).all() or (lengths < 1e-30).any():
        raise ValueError(object_name + ': invalid normal transform; check object scale')
    return result / lengths


def object_submeshes(obj, names, scale=1.0, armature=None):
    """One submesh per material, splitting large meshes before u16 overflow."""
    import bannerlord_mesh_writer as writer
    morphs = obj.data.shape_keys
    has_morphs = morphs is not None and len(morphs.key_blocks) > 1
    saved_mods = [(m, m.show_viewport) for m in obj.modifiers]
    evaluated = None
    try:
        # Shape-key meshes follow the user's no-modifier hand preset. Ordinary
        # clothing gets geometry modifiers but not current armature deformation.
        for m, _ in saved_mods:
            if m.type == 'ARMATURE' or has_morphs:
                m.show_viewport = False
        bpy.context.view_layer.update()
        evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
        mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=bpy.context.evaluated_depsgraph_get()) if not has_morphs else obj.data.copy()
        try:
            if has_morphs:
                for v, p in zip(mesh.vertices, morphs.key_blocks[0].data):
                    v.co = p.co
            mesh.update()
            mesh.calc_loop_triangles()
            world = np.asarray(obj.matrix_world, dtype=float)
            if armature is not None:
                # Skinned vertices live in the skeleton's space: the game applies
                # bone rest matrices, not the armature object's own transform.
                # Baking matrix_world here rotated the mesh by the armature object
                # rotation (180 degrees with the usual human rig).
                world = np.asarray(armature.matrix_world.inverted(), dtype=float) @ world
            linear = world[:3, :3] * scale
            normal_matrix = np.linalg.inv(linear).T
            def positions(coords):
                return np.asarray(coords, dtype=float) @ linear.T + world[:3, 3] * scale
            P = positions([v.co[:] for v in mesh.vertices])
            if not np.isfinite(P).all():
                raise ValueError(obj.name + ': non-finite vertex coordinates')
            normals = export_corner_normals(mesh, normal_matrix, obj.name)
            uv = [np.asarray([x.uv[:] for x in layer.data], dtype=np.float32) for layer in list(mesh.uv_layers)[:2]]
            while len(uv) < 2:
                uv.append(np.zeros((len(mesh.loops), 2), np.float32))
            color = np.full(len(mesh.loops), 0xffffffff, np.uint32)
            ca = mesh.color_attributes.active_color
            if ca and ca.domain in {'CORNER', 'POINT'}:
                for loop in mesh.loops:
                    c = ca.data[loop.index if ca.domain == 'CORNER' else loop.vertex_index].color_srgb
                    rgba = np.rint(np.clip(c, 0, 1) * 255).astype(np.uint32)
                    color[loop.index] = sum(int(rgba[i]) << (8 * i) for i in range(4))
            mapping = bone_indices(obj, names)
            weighted = bool(mapping)
            W = np.zeros(len(mesh.vertices), writer.WEIGHT) if weighted else None
            if obj.vertex_groups and not weighted:
                used = any(g.weight > 0 for v in mesh.vertices for g in v.groups)
                if used:
                    raise ValueError(obj.name + ': vertex groups do not match Native human skeleton')
            if weighted:
                for v in mesh.vertices:
                    influences = sorted([(mapping[g.group], g.weight) for g in v.groups if g.group in mapping and g.weight > 0], key=lambda x: -x[1])[:4]
                    total = sum(w for _, w in influences)
                    if total <= 1e-12:
                        raise ValueError('%s: vertex %d has no valid skin weight' % (obj.name, v.index))
                    for j, (bone, w) in enumerate(influences):
                        W[v.index]['b'][j] = bone
                        W[v.index]['w'][j] = w / total
            frame_data = []
            if has_morphs:
                keys = list(morphs.key_blocks)
                targets = keys[1:]
                if morphs.use_relative:
                    for key in targets:
                        if key.relative_key != keys[0]:
                            raise ValueError(obj.name + ': shape keys relative to a non-Basis key are unsupported; convert them to Basis-relative keys first')
                numbered = [re.fullmatch(r'Morph_(\d+)', k.name, re.I) for k in targets]
                if all(numbered):
                    targets.sort(key=lambda k: int(k.name.split('_')[-1]))
                for time, key in enumerate([keys[0]] + targets):
                    for v, point in zip(mesh.vertices, key.data):
                        v.co = point.co
                    mesh.update()
                    fn = export_corner_normals(mesh, normal_matrix, obj.name + ':' + key.name)
                    frame_data.append((float(time), positions([p.co[:] for p in key.data]), fn))
            subs = []
            for slot in sorted({t.material_index for t in mesh.loop_triangles}):
                if slot >= len(obj.material_slots) or obj.material_slots[slot].material is None:
                    raise ValueError(obj.name + ': every face needs a material')
                material = obj.material_slots[slot].material.name
                triangles = [tuple(t.loops) for t in mesh.loop_triangles if t.material_index == slot]
                # At most 60000 distinct corners; reserve room for seams.
                for batch_index, start in enumerate(range(0, len(triangles), 20000)):
                    batch = triangles[start:start + 20000]
                    corner_map, corners, faces = {}, [], []
                    for triangle in batch:
                        face = []
                        for li in triangle:
                            vi = mesh.loops[li].vertex_index
                            # Include the loop id for morphs: distinct animated split
                            # normals must not be merged on the basis alone.
                            key = (vi, normals[li].astype('<f4').tobytes(), uv[0][li].tobytes(), uv[1][li].tobytes(), int(color[li]), li if has_morphs else None)
                            if key not in corner_map:
                                corner_map[key] = len(corners)
                                corners.append(li)
                            face.append(corner_map[key])
                        faces.append(face[::-1] if np.linalg.det(linear) < 0 else face)
                    corners = np.asarray(corners, dtype=int)
                    used = sorted({mesh.loops[int(li)].vertex_index for li in corners})
                    local = {v: i for i, v in enumerate(used)}
                    pi = np.asarray([local[mesh.loops[int(li)].vertex_index] for li in corners], np.uint32)
                    F = np.asarray(faces, np.uint32)
                    N = normals[corners]
                    T, B = writer.tangents(P[used], pi, N, uv[0][corners], F)
                    suffix = '' if len({t.material_index for t in mesh.loop_triangles}) == 1 and batch_index == 0 else '_mat%d_part%d' % (slot, batch_index)
                    sub = dict(name=obj.name + suffix, material=material, P=P[used], pi=pi, N=N, T=T, B=B, uv0=uv[0][corners], uv1=uv[1][corners], c0=color[corners], F=F, W=W[used] if W is not None else None, nbones=len(names))
                    sub['frames'] = [dict(time=time, P=np.c_[fp[used], np.ones(len(used))].astype('<f4'), N=np.c_[fn[corners], np.ones(len(corners))].astype('<f4')) for time, fp, fn in frame_data]
                    subs.append(sub)
            return subs
        finally:
            if has_morphs:
                bpy.data.meshes.remove(mesh)
            else:
                evaluated.to_mesh_clear()
    finally:
        for modifier, visible in saved_mods:
            modifier.show_viewport = visible
        bpy.context.view_layer.update()


def export_groups(cfg, objects, collect_groups):
    import bannerlord_mesh_writer as writer
    root = bpy.path.abspath(cfg.mod_root)
    project = cfg.project or 'project'
    names = native_bone_names(os.path.dirname(os.path.dirname(root)))
    assets = os.path.join(root, 'Assets', project)
    source = os.path.join(root, 'AssetSources', project)
    results = []
    for base, group in sorted(collect_groups(objects).items()):
        if not any(not re.search(r'(?:[._]lod)([1-9]\d*)(?:[._]|$)', obj.name, re.I) for obj in group['objects']):
            raise ValueError(base + ': missing LOD0/base mesh')
        subs = []
        for obj in group['objects']:
            match = re.search(r'(?:[._]lod)(\d+)(?:[._]|$)', obj.name, re.I)
            lod = int(match.group(1)) if match else 0
            piece_armature = None
            for modifier in obj.modifiers:
                if modifier.type == 'ARMATURE' and modifier.object is not None:
                    piece_armature = modifier.object
                    break
            if piece_armature is None:
                piece_armature = getattr(cfg, 'armature', None)
            for sub in object_submeshes(obj, names, bpy.context.scene.unit_settings.scale_length,
                                        armature=piece_armature):
                sub['lod'] = lod
                subs.append(sub)
        for sub in subs:
            material_path = os.path.join(assets, sub['material'] + '.tpac')
            with open(material_path, 'rb') as handle:
                header = handle.read(68)
            if len(header) != 68:
                raise ValueError('Invalid material package: ' + material_path)
            sub['material_guid'] = header[52:68]
        mode = 'as_morph_anim' if '_glove' in base.lower() else 'as_vertex_anim'
        fbx_path = os.path.join(source, base + '.fbx')
        with open(fbx_path, 'rb') as handle:
            source_bytes = handle.read()
        portable_path = '$BASE/Modules/%s/AssetSources/%s/%s.fbx' % (os.path.basename(root), project, base)
        results.append(writer.write_package(base, subs, portable_path, assets, os.path.join(root, 'RuntimeDataCache'), namespace=os.path.basename(root) + '/' + project, blend_shape_mode=mode, source_bytes=source_bytes))
    return results
