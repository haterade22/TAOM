"""Low-level Bannerlord mesh TPAC/RDC writer, independent of Blender and FBX readers.

Adapted from Bannerlord Editor-Free SDK sdk/sdk_mesh.py (MIT).
Copyright (c) 2026 theartur2000.
Upstream: https://github.com/theartur2000/bannerlord-editor-free-sdk
Full license: LICENSES/Bannerlord-Editor-Free-SDK-MIT.txt

All coordinates/normals are already in engine space; no unit/axis conversion is
performed here. Native hands establish that morph keys are stored in edit data;
the runtime vertex stream contains the basis. LOD numbers and morph frame counts
are encoded in Native-compatible metadata; in-game validation remains required.
"""
import math
import os
import struct
import tempfile
import re
import uuid
import numpy as np
import bannerlord_tpac_sdk as tpac
from bannerlord_tw_formats import parse_fbx_import_settings, pack_fbx_import_settings

META_TYPE = bytes.fromhex("978b8fa07c19ea4bb95b53846cae834e")
EDIT_DATA = bytes.fromhex("5f98413dd224c14f82e46a6e0da3f4e2")    # "Mesh edit data"
VERTEX_STREAM = bytes.fromhex("97f81dbb4f587047abf2663fe449f247")  # "Mesh vertex stream"
SUBMESH_NAMES = bytes.fromhex("f6304064428a864cb9359b9daa9391c2")
tpac.DATA_KIND.update({EDIT_DATA: 0, SUBMESH_NAMES: 0})
MESH_SETTINGS_HEAD = bytes.fromhex("0e00000061735f7665727465785f616e696d0101040000006e6f6e650300000001000000000101000000")
MESH_SETTINGS_TAIL = bytes.fromhex("0000000000010700000064656661756c740000000000000000000000000000000000000000")
SUB_HEAD = bytes.fromhex("00020000") + bytes(16)
SUB_PARAMS = bytes.fromhex("00000000" "0000803f" "00000000" "0000803f" "0000803f" "0000803f" "0000803f" "3333733f"
                           "0000803f" "0000003f" "0000003f" "0000803f" "78000000" "0000" "000080bf" "0000803f")
VERT = np.dtype([("pi", "<u4"), ("n", "<f4", 4), ("t", "<f4", 4), ("b", "<f4", 4), ("n2", "<f4", 4), ("uv0", "<f4", 2),
                 ("uv1", "<f4", 2), ("c0", "<u4"), ("c1", "<u4")])
WEIGHT = np.dtype([("w", "<f4", 4), ("b", "u1", 4)])


# ---- tangents (MikkTSpace-style: angle-weighted, per-corner projected; matches the editor within float noise) ----
def tangents(P, pi, N, uv, F):
    nr = len(pi); T = np.zeros((nr, 3)); B = np.zeros((nr, 3)); uvf = np.c_[uv[:, 0], 1 - uv[:, 1]]
    for tri in F:
        p = P[pi[tri]]; t_ = uvf[tri]
        e1, e2 = p[1] - p[0], p[2] - p[0]; d1, d2 = t_[1] - t_[0], t_[2] - t_[0]
        r = d1[0] * d2[1] - d2[0] * d1[1]
        if abs(r) < 1e-20: continue
        t = (e1 * d2[1] - e2 * d1[1]) / r; bb = (e2 * d1[0] - e1 * d2[0]) / r
        for j in range(3):
            k = tri[j]; n = N[k]
            u, v = p[(j + 1) % 3] - p[j], p[(j + 2) % 3] - p[j]
            u = u - n * (n @ u); v = v - n * (n @ v)
            w = math.acos(max(-1.0, min(1.0, (u @ v) / max(np.linalg.norm(u) * np.linalg.norm(v), 1e-20))))
            tt = t - n * (n @ t); bt = bb - n * (n @ bb)
            T[k] += w * tt / max(np.linalg.norm(tt), 1e-20); B[k] += w * bt / max(np.linalg.norm(bt), 1e-20)
    T = T - N * np.sum(N * T, 1, keepdims=True); ln = np.linalg.norm(T, axis=1, keepdims=True)
    T = np.where(ln > 1e-12, T / np.maximum(ln, 1e-20), [1.0, 0.0, 0.0])   # no UV area: the editor writes (1, 0, 0)
    c = np.cross(N.astype(np.float32), T.astype(np.float32))   # the editor's bitangent is exactly +-cross(n, t)
    return T, c * np.where((np.sum(B * c, 1, keepdims=True) < 0) & (ln > 1e-12), -1.0, 1.0)


# ---- edit data ----
def edit_blob(s):
    n = len(s["P"]); P = np.c_[s["P"], np.ones(n)].astype("<f4")
    V = np.zeros(len(s["pi"]), VERT); one = np.ones((len(V), 1))
    V["pi"] = s["pi"]; V["n"] = np.c_[s["N"], one]; V["t"] = np.c_[s["T"], one]; V["b"] = np.c_[s["B"], one]; V["n2"] = V["n"]
    V["uv0"] = s["uv0"]; V["uv1"] = s["uv1"]; V["c0"] = s["c0"]; V["c1"] = 0xffffffff
    W = s["W"] if s["W"] is not None else np.zeros(0, WEIGHT)
    return pack_edit(dict(P=P, V=V, F=np.asarray(s["F"], "<u4"), W=W, frames=s.get("frames") or []))

def pack_edit(E):
    """Re-pack parsed edit data (parse_edit) as is, morph frames included."""
    fr = E.get("frames") or []; U = E.get("U"); masks = E.get("masks")
    out = struct.pack("<I", len(E["P"])) + np.asarray(E["P"], "<f4").tobytes() + struct.pack("<I", 0 if U is None else len(U)) + (b"" if U is None else np.asarray(U, "<f4").tobytes())
    out += struct.pack("<I", len(E["V"])) + E["V"].tobytes() + struct.pack("<I", len(E["F"])) + np.asarray(E["F"], "<u4").tobytes() + struct.pack("<I", len(fr))
    out += b"".join(struct.pack("<f", f["time"]) for f in fr)
    for f in fr: out += struct.pack("<I", len(f["P"])) + np.asarray(f["P"], "<f4").tobytes() + struct.pack("<I", len(f["N"])) + np.asarray(f["N"], "<f4").tobytes()
    out += struct.pack("<I", len(E["W"])) + E["W"].tobytes()
    return out + struct.pack("<I", 0 if masks is None else len(masks)) + (b"" if masks is None else np.asarray(masks, "<i4").tobytes())

def parse_edit(d):
    """Edit data: positions P (n, 4), unused vec4 list U (empty in every game mesh), vertices V, triangles F, morph frames (a list of
    dict(time (float: the key time, 0 for the basis, 1.0 for the first morph target ...), P (absolute positions, 4), N (normals, 4)): the keys of a face, one per morph target, or the single vertex key of a cloth mesh),
    skin weights W, face smoothing masks (empty in every game mesh). Raises when the bytes do not fit the layout."""
    n = struct.unpack_from("<I", d, 0)[0]; P = np.frombuffer(d, "<f4", 4 * n, 4).reshape(n, 4); o = 4 + 16 * n
    nu, = struct.unpack_from("<I", d, o); o += 4; U = np.frombuffer(d, "<f4", 4 * nu, o).reshape(nu, 4); o += 16 * nu
    m, = struct.unpack_from("<I", d, o); o += 4
    V = np.frombuffer(d, VERT, m, o); o += VERT.itemsize * m
    k = struct.unpack_from("<I", d, o)[0]; F = np.frombuffer(d, "<u4", 3 * k, o + 4).reshape(k, 3); o += 4 + 12 * k
    nf, = struct.unpack_from("<I", d, o); o += 4; times = struct.unpack_from("<%df" % nf, d, o); o += 4 * nf; frames = []
    for t in times:
        a, = struct.unpack_from("<I", d, o); fp = np.frombuffer(d, "<f4", 4 * a, o + 4).reshape(a, 4); o += 4 + 16 * a
        b, = struct.unpack_from("<I", d, o); fn = np.frombuffer(d, "<f4", 4 * b, o + 4).reshape(b, 4); o += 4 + 16 * b
        frames.append(dict(time=t, P=fp, N=fn))
    w, = struct.unpack_from("<I", d, o); o += 4
    W = np.frombuffer(d, WEIGHT, w, o); o += WEIGHT.itemsize * w
    z2 = struct.unpack_from("<I", d, o)[0]; o += 4; masks = np.frombuffer(d, "<i4", z2, o); o += 4 * z2
    if o != len(d): raise ValueError("edit data layout differs")
    return dict(P=P, V=V, F=F, W=W, U=U, frames=frames, masks=masks)

# ---- vertex stream ----
def forsyth(F, nv, cache=32):
    """Triangle order for the vertex cache (Forsyth: cache 32, decay 1.5, last 0.75, valence 2 x n^-0.5, float32,
    swap-remove; equals the editor's order on most meshes, differs only in some dead-end picks)."""
    T = [tuple(int(x) for x in t) for t in F]; nt = len(T); f = np.float32
    vt = [[] for _ in range(nv)]
    for i, t in enumerate(T):
        for v in t: vt[v].append(i)
    rem = [len(x) for x in vt]; pos = [-1] * nv; added = [False] * nt
    def vs_(v):
        if rem[v] == 0: return f(-1.0)
        s = f(0.0); p = pos[v]
        if p >= 0: s = f(0.75) if p < 3 else f((1.0 - (p - 3) / (cache - 3)) ** 1.5)
        return f(s + f(2.0) * f(rem[v] ** -0.5))
    vs = [vs_(v) for v in range(nv)]
    ts = [f(vs[a] + vs[b] + vs[c]) for a, b, c in T]
    best, bs = -1, None
    for i in range(nt):
        if bs is None or ts[i] > bs: best, bs = i, ts[i]
    cachel, out = [], []
    while len(out) < nt:
        if best < 0:
            bs = None
            for i in range(nt):
                if not added[i] and (bs is None or ts[i] > bs): best, bs = i, ts[i]
        t = T[best]; added[best] = True; out.append(t)
        for v in t:
            L = vt[v]; j = L.index(best); L[j] = L[-1]; L.pop(); rem[v] -= 1
        cachel = list(t) + [v for v in cachel if v not in t]
        ev = cachel[cache:]; cachel = cachel[:cache]
        for i, v in enumerate(cachel): pos[v] = i
        for v in ev: pos[v] = -1
        for v in cachel + ev: vs[v] = vs_(v)
        best, bs = -1, None
        for v in cachel:
            for ti in vt[v]:
                a, b, c = T[ti]; ts[ti] = f(vs[a] + vs[b] + vs[c])
                if bs is None or ts[ti] > bs: best, bs = ti, ts[ti]
        for v in ev:
            for ti in vt[v]: a, b, c = T[ti]; ts[ti] = f(vs[a] + vs[b] + vs[c])
    return np.array(out, np.uint32).reshape(-1, 3)

def _pack_n(v, xbits, sign=None):
    v = np.asarray(v, np.float32); h = np.float32(.5)
    x = np.floor((v[:, 0] * h + h) * np.float32((1 << xbits) - 1)).astype(np.uint32)
    y = np.floor((v[:, 1] * h + h) * np.float32(2047)).astype(np.uint32); z = np.floor((v[:, 2] * h + h) * np.float32(1023)).astype(np.uint32)
    out = (x << 21) | (y << 10) | z
    if sign is not None: out |= (sign.astype(np.uint32) << 31)
    return out.astype("<u4")

def _qtangent(n, t, b, hand):
    out = np.zeros((len(n), 4), np.float32); f = np.float32
    for i in range(len(n)):
        m = np.stack([n[i], t[i], b[i] * f(hand[i])], 1).astype(np.float32)
        tr = m[0, 0] + m[1, 1] + m[2, 2]
        if tr > 0:
            s = np.sqrt(tr + f(1)) * f(2); q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / f(4)]
        else:
            k = int(np.argmax([m[0, 0], m[1, 1], m[2, 2]]))
            if k == 0: s = np.sqrt(f(1) + m[0, 0] - m[1, 1] - m[2, 2]) * f(2); q = [s / f(4), (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s, (m[2, 1] - m[1, 2]) / s]
            elif k == 1: s = np.sqrt(f(1) + m[1, 1] - m[0, 0] - m[2, 2]) * f(2); q = [(m[0, 1] + m[1, 0]) / s, s / f(4), (m[1, 2] + m[2, 1]) / s, (m[0, 2] - m[2, 0]) / s]
            else: s = np.sqrt(f(1) + m[2, 2] - m[0, 0] - m[1, 1]) * f(2); q = [(m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, s / f(4), (m[1, 0] - m[0, 1]) / s]
        q = np.array(q, np.float32); q /= np.sqrt(np.dot(q, q))
        if q[3] < 0: q = -q
        if q[3] < f(1 / 32767): q[3] = f(1 / 32767)
        out[i] = -q if hand[i] > 0 else q
    return np.trunc(out * np.float32(32767)).astype("<i2")

def stream_blob(E, tris=None):
    """Vertex stream from edit data: u32 index count, u16 indices, then 14 attribute streams behind a table of
    (offset, size) pairs (offsets from the table start, table = 28 u64): 0 colour, 1 second colour, 2 uv0 (u, 1-v),
    3 uv1, 4 and 5 position f32x3, 6 normal f32x3, 7 tangent f32x3 + handedness, 8 weights u8x3 + 0, 9 bones u8x4,
    10 normal 11:11:10, 11 position half4, 12 tangent 10:11:10 + handedness bit, 13 QTangent i16x4."""
    V = E["V"]; P = E["P"]; nv = len(V)
    if tris is None: tris = forsyth(E["F"], nv)
    n, t, b = V["n"][:, :3], V["t"][:, :3], V["b"][:, :3]
    d = np.einsum("ij,ij->i", np.cross(n.astype(np.float64), t), b)
    hand = np.where(d > 0, 1.0, -1.0); neg = d < 0
    W = np.zeros((nv, 4), np.uint8); Bn = np.zeros((nv, 4), np.uint8)
    if len(E["W"]):
        w = E["W"]["w"][V["pi"]].astype(np.float32); W = np.trunc(w * np.float32(255)).astype(np.uint8); W[:, 3] = 0
        Bn = E["W"]["b"][V["pi"]]
    pos = P[V["pi"]]
    S = [V["c0"].astype("<u4").tobytes(), V["c1"].astype("<u4").tobytes(),
         np.c_[V["uv0"][:, 0], 1 - V["uv0"][:, 1]].astype("<f4").tobytes(), np.c_[V["uv1"][:, 0], 1 - V["uv1"][:, 1]].astype("<f4").tobytes(),
         pos[:, :3].astype("<f4").tobytes(), pos[:, :3].astype("<f4").tobytes(), n.astype("<f4").tobytes(),
         np.c_[t, hand].astype("<f4").tobytes(), W.tobytes(), np.ascontiguousarray(Bn).tobytes(), _pack_n(n, 11),
         pos[:, :4].astype("<f2").tobytes(), _pack_n(t, 10, neg), _qtangent(n, t, b, np.where(d < 0, -1, 1)).tobytes()]
    S = [s if isinstance(s, bytes) else s.tobytes() for s in S]
    idx = np.asarray(tris, "<u2").reshape(-1)
    table = []; off = 0xe0
    for s in S: table += [off, len(s)]; off += len(s)
    return struct.pack("<I", len(idx)) + idx.tobytes() + struct.pack("<28Q", *table) + b"".join(S)

def parse_stream(v):
    nidx = struct.unpack_from("<I", v, 0)[0]; o = 4 + 2 * nidx; t = struct.unpack_from("<28Q", v, o)
    return np.frombuffer(v, "<u2", nidx, 4).reshape(-1, 3), [v[o + t[2 * i]:o + t[2 * i] + t[2 * i + 1]] for i in range(14)]

# ---- records ----
def meta_record(src_guid, subs):
    out = bytearray(4) + struct.pack("<II", 0, 1) + src_guid + struct.pack("<f", 3.4028234663852886e38) + bytes(28) \
        + struct.pack("<I", len(subs))
    for i, s in enumerate(subs):
        P = s["P"]; mn, mx = P.min(0).astype(np.float32), P.max(0).astype(np.float32)
        c = (mn + mx) * np.float32(0.5); r = np.sqrt(np.sum((mx - c) ** 2, dtype=np.float32), dtype=np.float32)   # float32 as the editor
        flags = s.get("flags") or []          # "uses_cloth_simulation" on a submesh simulated in place (a flag, a banner)
        out += b'\x01' + struct.pack('<II', int(s.get('lod', 0)), 2) + s.get('lod_group', bytes(16)) + struct.pack('<I', 2) + s["guid"] + tpac._S(s["name"]) + struct.pack("<II", 0, len(flags)) \
            + b"".join(tpac._S(f) for f in flags) + s["material_guid"] \
            + struct.pack("<8f", *[1.0] * 8) + struct.pack('<9I', 0, 0, 0, 0, 0, 0, 0, 0, len(s.get('frames') or [])) \
            + struct.pack("<5I", len(P), len(s["F"]), len(s["pi"]), len(s["W"]) if s["W"] is not None else 0, 0) \
            + struct.pack("<4f", *mn, 1) + struct.pack("<4f", *mx, 1) + struct.pack("<4f", *c, 1) + struct.pack("<f", r) \
            + struct.pack("<I", s.get("nbones", 28) if s["W"] is not None else 0) \
            + (bytes(4) + s["clothing"] if s.get("clothing") else SUB_PARAMS + b"\0")
    out += bytes(20) + b'\x01\x01'
    struct.pack_into("<I", out, 0, len(out) - 8)
    return bytes(out)

def names_blob(subs):
    return struct.pack("<I", len(subs)) + b"".join(tpac._S(s["name"]) + tpac._S(s["material"]) for s in subs)


def pack_mesh_package(package, resources):
    """Like tpac.pack_resources, but each data entry carries its own owner guid (edit data: the submesh)."""
    resources = sorted(resources, key=lambda r: r[1])
    meta = 0x24 + sum(40 + len(n.encode()) + len(rec) + 8 + 4 + 69 * len(ents) + 4 for _, _, _, n, rec, ents in resources)
    head = b"TPAC" + struct.pack("<I", 2) + package + struct.pack("<II", len(resources), meta - 0x24) + bytes(4)
    body = b""; data = b""
    for ty, g, fl, name, rec, ents in resources:
        body += ty + g + struct.pack("<I", fl) + tpac._S(name) + rec + struct.pack("<Q", tpac.xxh64(rec)) + struct.pack("<I", len(ents))
        for dt, blob, owner in ents:
            c = tpac.lz4_compress(blob); c = c if len(c) < len(blob) else blob
            body += struct.pack("<QQQ", meta + len(data), len(blob), len(c)) + owner + dt + struct.pack("<Q", tpac.xxh64(blob)) \
                + struct.pack("<IB", tpac.DATA_KIND.get(dt, 0), 1)
            data += c
        body += bytes(4)
    return head + body + data


def _guid(value):
    """UUID objects/text use Windows little-endian storage; bytes are already stored bytes."""
    if isinstance(value, uuid.UUID):
        return value.bytes_le
    if isinstance(value, str):
        # 32-character strings are stored-byte hex as returned in details.
        if len(value) == 32:
            return bytes.fromhex(value)
        return uuid.UUID(value).bytes_le
    value = bytes(value)
    if len(value) != 16:
        raise ValueError('GUID must contain 16 bytes')
    return value


def _array(value, shape, dtype, label):
    a = np.asarray(value, dtype=dtype)
    if a.shape != shape or not np.isfinite(a).all():
        raise ValueError('%s must be finite with shape %r, got %r' % (label, shape, a.shape))
    return a


def _prepare_submesh(original, namespace):
    s = dict(original)
    name = s['name']
    if not isinstance(name, str) or not name:
        raise ValueError('submesh name must be nonempty text')
    if not s.get('material') or 'material_guid' not in s:
        raise ValueError('%s: explicit material and material_guid required' % name)
    s['material_guid'] = _guid(s['material_guid'])
    s['guid'] = _guid(s.get('guid') or uuid.uuid5(namespace, 'sub:' + name))
    match = re.search(r'(?:[._]lod)(\d+)(?:[._]|$)', name, re.IGNORECASE)
    s['lod'] = int(s.get('lod', int(match.group(1)) if match else 0))
    if not 0 <= s['lod'] <= 255:
        raise ValueError('LOD must be in range 0..255')
    s['lod_group'] = _guid(s.get('lod_group', bytes(16)))
    p = np.asarray(s['P'], dtype=np.float32)
    if p.ndim != 2 or p.shape[1] != 3 or not len(p) or not np.isfinite(p).all():
        raise ValueError('%s: P must be nonempty finite (n,3)' % name)
    s['P'] = p
    pi = np.asarray(s['pi'])
    if pi.ndim != 1 or not len(pi) or len(pi) > 65536 or not np.issubdtype(pi.dtype, np.integer):
        raise ValueError('%s: pi must be 1..65536 integer vertex indices' % name)
    if pi.min() < 0 or pi.max() >= len(p):
        raise ValueError('%s: position index out of range' % name)
    s['pi'] = pi.astype(np.uint32)
    nv = len(pi)
    f = np.asarray(s['F'])
    if f.ndim != 2 or f.shape[1] != 3 or not len(f) or not np.issubdtype(f.dtype, np.integer):
        raise ValueError('%s: F must be nonempty integer triangles' % name)
    if f.min() < 0 or f.max() >= nv:
        raise ValueError('%s: triangle index out of range' % name)
    s['F'] = f.astype(np.uint32)
    s['N'] = _array(s['N'], (nv, 3), np.float32, 'N')
    lengths = np.linalg.norm(s['N'], axis=1)
    if not np.allclose(lengths, 1, atol=1e-3):
        raise ValueError('%s: unit normals required' % name)
    s['uv0'] = _array(s['uv0'], (nv, 2), np.float32, 'uv0')
    s['uv1'] = _array(s.get('uv1', np.zeros((nv, 2))), (nv, 2), np.float32, 'uv1')
    s['c0'] = _array(s.get('c0', np.full(nv, 0xffffffff, np.uint32)), (nv,), np.uint32, 'c0')
    if s.get('T') is None or s.get('B') is None:
        s['T'], s['B'] = tangents(p, s['pi'], s['N'], s['uv0'], s['F'])
    for k in ('T', 'B'):
        s[k] = _array(s[k], (nv, 3), np.float32, k)
    w = s.get('W')
    if w is not None:
        w = np.asarray(w, dtype=WEIGHT)
        if w.shape != (len(p),) or not np.isfinite(w['w']).all() or np.any(w['w'] < 0):
            raise ValueError('%s: W must be WEIGHT per position with finite nonnegative weights' % name)
        if not np.allclose(w['w'].sum(axis=1), 1, atol=1e-4):
            raise ValueError('%s: weights must sum to one' % name)
        nb = int(s.get('nbones', int(w['b'].max()) + 1))
        if not 1 <= nb <= 256:
            raise ValueError('%s: nbones out of range' % name)
        s['nbones'] = nb
    s['W'] = w
    frames = []
    for frame in s.get('frames') or []:
        q = dict(frame)
        q['time'] = float(q['time'])
        if not math.isfinite(q['time']):
            raise ValueError('frame time must be finite')
        for key, count in (('P', len(p)), ('N', nv)):
            a = np.asarray(q[key], dtype=np.float32)
            if a.shape == (count, 3):
                a = np.c_[a, np.ones(count, dtype=np.float32)]
            q[key] = _array(a, (count, 4), np.float32, 'frame ' + key)
        frames.append(q)
    s['frames'] = frames
    if s.get('clothing') or 'uses_cloth_simulation' in (s.get('flags') or []):
        raise ValueError('cloth cooking is not implemented by this writer')
    return s


def import_settings(base, blend_shape_mode):
    """Generate the engine version-4 FBX settings, not a scan sidecar."""
    if blend_shape_mode not in ('as_vertex_anim', 'as_morph_anim'):
        raise ValueError('blend_shape_mode must be as_vertex_anim or as_morph_anim')
    d = parse_fbx_import_settings(MESH_SETTINGS_HEAD + tpac._S(base) + MESH_SETTINGS_TAIL)
    d['blend_shapes_import_operation'] = blend_shape_mode
    d['convert_to_unit'] = 'm'
    return pack_fbx_import_settings(d)


def _atomic_stage(path, data):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    fd, temporary = tempfile.mkstemp(prefix='.' + os.path.basename(path) + '.', suffix='.tmp', dir=os.path.dirname(os.path.abspath(path)))
    try:
        with os.fdopen(fd, 'wb') as handle:
            handle.write(data)
            handle.flush()
            os.fsync(handle.fileno())
    except BaseException:
        if os.path.exists(temporary):
            os.unlink(temporary)
        raise
    return temporary


def write_package(base, subs, source_path, out_dir, rdc_dir, namespace, *,
                  source_bytes=b'', blend_shape_mode='as_vertex_anim', ids=None,
                  extra_rdc_entries=(), extra_meta_entries=(), allow_unverified_frames=False):
    """Write prepared submeshes; return (tpac_path, rdc_path, details).

    Required submesh fields: name, material, material_guid, P(n,3), pi(v),
    N(v,3), uv0(v,2), F(t,3). Optional: uv1, T/B, c0(uint32), W(WEIGHT
    structured array per position), nbones, guid, frames[{time,P(n,3|4),N(v,3|4)}].
    Caller performs axis/unit conversion and maps skeleton bone indices.

    namespace is a UUID/string (arbitrary strings become UUID5 URL namespaces). UUID5 keys are package:<base>, source:<base>,
    meta:<base>, sub:<name>. ids may override package/source/meta and subs{name:id}.
    GUID bytes/32-character hex use TPAC order; UUID/hyphenated text use bytes_le.
    source_path is recorded literally and source_bytes is hashed (never read).
    extra_meta_entries are (type,blob,owner); extra_rdc_entries are
    (owner,id,type,blob,h1,h2), for caller-supplied runtime extensions.

    Morph frames follow Native hands: edit data frames plus u9[8] frame count,
    basis-only runtime vertex stream. allow_unverified_frames is retained for
    compatibility and has no effect. LOD uses explicit lod or .lodN/_lodN names.
    Native format verified, not tested in-game. Each output is atomic, not a
    two-file atomic transaction.
    """
    if not isinstance(base, str) or not base or base in ('.', '..') or any(c in base for c in '/\\:'):
        raise ValueError('base must be a filename stem')
    if isinstance(namespace, uuid.UUID):
        ns = namespace
    else:
        try:
            ns = uuid.UUID(str(namespace))
        except ValueError:
            ns = uuid.uuid5(uuid.NAMESPACE_URL, str(namespace))
    ids = dict(ids or {})
    package = _guid(ids.get('package') or uuid.uuid5(ns, 'package:' + base))
    src_guid = _guid(ids.get('source') or uuid.uuid5(ns, 'source:' + base))
    meta_guid = _guid(ids.get('meta') or uuid.uuid5(ns, 'meta:' + base))
    prepared = []
    for original in subs:
        s = dict(original)
        if s['name'] in ids.get('subs', {}):
            s['guid'] = ids['subs'][s['name']]
        prepared.append(_prepare_submesh(s, ns))
    if not prepared or len({s['name'] for s in prepared}) != len(prepared):
        raise ValueError('nonempty, uniquely named submeshes required')
    all_ids = [package, src_guid, meta_guid] + [s['guid'] for s in prepared]
    if len(set(all_ids)) != len(all_ids):
        raise ValueError('package/source/meta/submesh GUIDs must be distinct')
    # Native hands store all morph keys in edit data; vertex RDC is basis only.
    has_frames = any(s['frames'] for s in prepared)
    if not isinstance(source_bytes, (bytes, bytearray, memoryview)):
        raise TypeError('source_bytes must be bytes-like')
    source_path = os.fsdecode(os.fspath(source_path))
    source_name = os.path.basename(source_path.replace('\\', '/')) or base + '.fbx'
    settings = import_settings(base, blend_shape_mode)
    edits = [edit_blob(s) for s in prepared]
    rec = bytearray(4) + struct.pack('<II', 0, 1) + tpac._S(source_path) + struct.pack('<Q', tpac.xxh64(bytes(source_bytes))) + struct.pack('<I', 1) + META_TYPE + meta_guid + bytes(4)
    struct.pack_into('<I', rec, 0, len(rec) - 8)
    meta_entries = [(EDIT_DATA, e, s['guid']) for s, e in zip(prepared, edits)]
    meta_entries += list(extra_meta_entries) + [(SUBMESH_NAMES, names_blob(prepared), meta_guid)]
    data = pack_mesh_package(package, [
        (tpac.IMPORT_TYPE, src_guid, 0, source_name, bytes(rec), [(tpac.ANIM_SETTINGS, settings, src_guid)]),
        (META_TYPE, meta_guid, 1, base, meta_record(src_guid, prepared), meta_entries)])
    entries = [(meta_guid, s['guid'], VERTEX_STREAM, stream_blob(parse_edit(e)), struct.pack('<Q', tpac.xxh64(e)), bytes(8)) for s, e in zip(prepared, edits)]
    entries += list(extra_rdc_entries)
    rdc = tpac.pack_rdc(entries, comp=1, flag=1)
    out = os.path.join(os.fspath(out_dir), base + '_geo.tpac')
    rp = tpac.rdc_path(package, os.fspath(rdc_dir))
    staged = []
    try:
        staged.append((_atomic_stage(rp, rdc), rp))
        staged.append((_atomic_stage(out, data), out))
        for temporary, target in staged:
            os.replace(temporary, target)
    finally:
        for temporary, _ in staged:
            if os.path.exists(temporary):
                os.unlink(temporary)
    details = dict(package=package.hex(), source=src_guid.hex(), meta=meta_guid.hex(),
                   subs={s['name']: s['guid'].hex() for s in prepared},
                   blend_shape_mode=blend_shape_mode, has_frames=has_frames,
                   morph_runtime_supported=True, lod_runtime_verified=False,
                   warnings=['Native-compatible morph/LOD layout; not validated in-game'],
                   summaries=[dict(name=s['name'], material=s['material'], positions=len(s['P']), vertices=len(s['pi']), triangles=len(s['F']), frames=len(s['frames']), skinned=s['W'] is not None) for s in prepared])
    return out, rp, details



def walk(b):
    q = 0x24; res = []
    for _ in range(struct.unpack_from("<I", b, 0x18)[0]):
        ty, g, fl = b[q:q + 16], b[q + 16:q + 32], struct.unpack_from("<I", b, q + 32)[0]
        n = struct.unpack_from("<i", b, q + 36)[0]; name = b[q + 40:q + 40 + n].decode(); R = q + 40 + n
        L = struct.unpack_from("<I", b, R)[0]; E = R + 8 + L; ne = struct.unpack_from("<I", b, E + 8)[0]; q2 = E + 12; ents = []
        for _ in range(ne):
            off, raw, st = struct.unpack_from("<QQQ", b, q2)
            blob = tpac.lz4_decompress(b[off:off + st], raw) if st < raw else bytes(b[off:off + st])
            ents.append(dict(owner=b[q2 + 24:q2 + 40], type=b[q2 + 40:q2 + 56], hash=b[q2 + 56:q2 + 64], blob=blob)); q2 += 69
        res.append(dict(type=ty, guid=g, flag=fl, name=name, rec=b[R:E], ents=ents)); q = q2 + 4
    return res
