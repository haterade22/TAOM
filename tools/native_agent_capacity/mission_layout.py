"""Derive the native Mission object layout of TaleWorlds.Native.dll from the engine code itself.

Read-only. Every value is read from the binary and cross-checked against the arithmetic it must satisfy; any
mismatch raises LayoutError, and the site generator then refuses to emit a list.

  python mission_layout.py [--dll PATH] [--methods JSON]

Chain of evidence:
  1. capacity C: IMBAgent.GetMaximumNumberOfAgents is `mov eax, C; ret` (engine-method map gives its RVA)
  2. the slot-pool constructor: `mov edx, stride; mov r8d, C; call <vector ctor>`, then
     `lea rdi, [rbx + C*stride]; mov ecx, C; rep stosw` (16-bit link table) and one counter qword
  3. the Mission constructor: the one function that calls the pool constructor twice (`lea rcx, [rbx + X]`)
  4. the allocation: `mov edx, SIZE` before `call <allocator>; mov rcx, rax; call <Mission ctor>`
  5. the inline per-slot record array, its link table and counter, then the two per-slot containers,
     read from the constructor body in order
"""
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from natlib import Image, DEFAULT_DLL  # noqa: E402

# The engine-method map `tools/native_decompile.py` caches beside its Ghidra project (same default folder).
DEFAULT_PROJECT_DIR = r"E:\ghidra\TAOM"


def methods_path(key, project_dir=None):
    """Path of the cached engine-method map for a DLL key (sha256[:16]); TAOM_ENGINE_METHODS overrides."""
    env = os.environ.get("TAOM_ENGINE_METHODS")
    if env:
        return env
    return os.path.join(project_dir or DEFAULT_PROJECT_DIR, f"Win64_Shipping_Client-{key}.engine-methods.json")


class LayoutError(Exception):
    pass


def _imm(op):
    m = re.search(r", (0x[0-9a-f]+|\d+)$", op)
    return int(m.group(1), 0) if m else None


def _disp(op):
    m = re.search(r"\[(\w+) \+ (0x[0-9a-f]+)\]", op)
    return (m.group(1), int(m.group(2), 16)) if m else (None, None)


def _target(op):
    try:
        return int(op, 16)
    except ValueError:
        return None


def align(v, a):
    return (v + a - 1) & ~(a - 1)


def capacity_from_methods(img, methods_path):
    with open(methods_path, encoding="utf-8") as f:
        data = json.load(f)
    rows = [r for r in data["methods"] if r[2] == "IMBAgent" and r[3] == "GetMaximumNumberOfAgents"]
    if len(rows) != 1:
        raise LayoutError("GetMaximumNumberOfAgents not in the engine-method map")
    rva = rows[0][5]
    b = img.read(rva, 6)
    if b[0] != 0xB8 or b[5] != 0xC3:
        raise LayoutError(f"GetMaximumNumberOfAgents at {rva:#x} is not 'mov eax, imm32; ret': {b.hex()}")
    return rva, int.from_bytes(b[1:5], "little")


def func_insns(img, start):
    f = img.pdata_of(start)
    if not f:
        raise LayoutError(f"no pdata at {start:#x}")
    return img.dis(f[0], f[1])


def callers(img, target):
    out = []
    t0, ts = img.secs[".text"][0], img.secs[".text"][1]
    o = img.off(t0)
    d = img.d
    i = d.find(b"\xe8", o, o + ts)
    while i != -1:
        rel = int.from_bytes(d[i + 1:i + 5], "little", signed=True)
        src = t0 + i - o
        if src + 5 + rel == target:
            out.append(src)
        i = d.find(b"\xe8", i + 1, o + ts)
    return out


def find_pool_ctor(img, cap):
    hits = []
    needle = b"\x41\xb8" + cap.to_bytes(4, "little")
    for s, e, u in img.funcs:
        o = img.off(s)
        if needle not in img.d[o:o + (e - s)]:
            continue
        ins = img.dis(s, e)
        for i in range(len(ins) - 2):
            a, sz, m, op = ins[i]
            if m == "mov" and op.startswith("edx, ") and ins[i + 1][2:] == ("mov", f"r8d, {cap:#x}") \
                    and ins[i + 2][2] == "call":
                stride = _imm(op)
                tbl = [d for (_, _, mm, oo) in ins for (r, d) in [_disp(oo)]
                       if mm == "lea" and oo.startswith("rdi, [rbx +") and d == cap * stride]
                if tbl and any(x[2] == "rep stosw" for x in ins):
                    hits.append((s, stride))
    if len(hits) != 1:
        raise LayoutError(f"pool constructor: expected 1 candidate, found {len(hits)}")
    s, stride = hits[0]
    ins = func_insns(img, s)
    cnt = [d for (_, _, m, op) in ins for (r, d) in [_disp(op)]
           if m == "mov" and r == "rbx" and d and d > cap * stride]
    if len(cnt) != 1 or cnt[0] != cap * stride + 2 * cap:
        raise LayoutError(f"pool counter offset {cnt} != C*stride + 2C")
    return {"ctor": s, "stride": stride, "table": cap * stride, "counter": cnt[0],
            "size": align(cnt[0] + 8, 16)}


def derive(dll=DEFAULT_DLL, methods=None, project_dir=None):
    img = Image(dll)
    methods = methods or methods_path(img.sha256[:16], project_dir)
    if not os.path.exists(methods):
        raise LayoutError(f"engine-method map missing: {methods} (run tools/native_decompile.py --engine-method IMBAgent.GetMaximumNumberOfAgents once)")
    cap_rva, cap = capacity_from_methods(img, methods)
    pool = find_pool_ctor(img, cap)

    by_func = {}
    for c in callers(img, pool["ctor"]):
        by_func.setdefault(img.primary_start(c), []).append(c)
    two = [f for f, cs in by_func.items() if len(cs) == 2]
    if len(two) != 1:
        raise LayoutError(f"Mission ctor: {len(two)} functions call the pool ctor twice")
    mctor = two[0]
    ins = func_insns(img, mctor)
    idx = {a: i for i, (a, _, _, _) in enumerate(ins)}
    pools = []
    for c in by_func[mctor]:
        a, sz, m, op = ins[idx[c] - 1]
        if m != "lea" or not op.startswith("rcx, [rbx +"):
            raise LayoutError(f"pool ctor call at {c:#x} not preceded by lea rcx, [rbx + X]")
        pools.append(_disp(op)[1])
    pool_a, pool_b = sorted(pools)
    if pool_b != pool_a + pool["size"]:
        raise LayoutError("second pool does not follow the first")

    alloc = None
    for c in callers(img, mctor):
        f = img.pdata_of(c)
        seq = img.dis(f[0], f[1])
        k = [i for i, x in enumerate(seq) if x[0] == c][0]
        if seq[k - 1][2:] == ("mov", "rcx, rax") and seq[k - 2][2] == "call":
            for j in range(k - 3, max(k - 10, 0), -1):
                if seq[j][2] == "mov" and seq[j][3].startswith("edx, "):
                    alloc = (seq[j][0], _imm(seq[j][3]), _target(seq[k - 2][3]))
                    break
    if not alloc:
        raise LayoutError("allocation site not found")
    alloc_rva, msize, allocator = alloc

    after = [x for x in ins if x[0] > by_func[mctor][-1]]
    lea_rdi = [_disp(op)[1] for (a, _, m, op) in after if m == "lea" and op.startswith("rdi, [rbx +")]
    rec_base, rec_tbl = lea_rdi[0], lea_rdi[1]
    rec_stride = next(_imm(op) for (a, _, m, op) in after if m == "add" and op.startswith("rdi, ") and _imm(op))
    if rec_base != pool_b + pool["size"] or rec_tbl != rec_base + cap * rec_stride:
        raise LayoutError("inline record array does not match C*stride arithmetic")
    rec_cnt = rec_tbl + 2 * cap
    cont = []
    for i, x in enumerate(after):
        if x[2] == "call" and after[i - 1][2] == "lea" and after[i - 1][3].startswith("rcx, [rbx +"):
            cont.append((_disp(after[i - 1][3])[1], _target(x[3])))
    g = [c for c in cont if sum(1 for cc in cont if cc[1] == c[1]) == 2]
    if len(g) != 2:
        raise LayoutError("per-slot containers not found")
    cctor = g[0][1]
    cins = func_insns(img, cctor)
    c_stride = next(_imm(op) for (a, _, m, op) in cins if m == "add" and op.startswith("rbx, "))
    c_tbl = next(_disp(op)[1] for (a, _, m, op) in cins if m == "lea" and op.startswith("rdi, [rsi +"))
    c_cnt = next(_disp(op)[1] for (a, _, m, op) in cins if m == "mov" and op.startswith("qword ptr [rsi +"))
    if c_tbl != cap * c_stride or c_cnt != c_tbl + 2 * cap:
        raise LayoutError("container layout does not match C*stride arithmetic")
    c_size = c_cnt + 8
    c1, c2 = sorted(c[0] for c in g)
    if c1 != rec_cnt + 8 or c2 != c1 + c_size:
        raise LayoutError("containers are not contiguous after the record array")
    return img, {
        "dll": dll, "sha256": img.sha256, "size": len(img.d), "timestamp": img.timestamp,
        "capacity": cap, "capacity_rva": cap_rva, "alloc_rva": alloc_rva, "allocator": allocator,
        "mission_size": msize, "mission_ctor": mctor, "pool": pool, "pool_a": pool_a, "pool_b": pool_b,
        "rec": {"base": rec_base, "stride": rec_stride, "table": rec_tbl, "counter": rec_cnt},
        "cont": {"ctor": cctor, "stride": c_stride, "table": c_tbl, "counter": c_cnt, "size": c_size,
                 "c1": c1, "c2": c2},
        "tail": c2 + c_size,
    }


def segments(L, n):
    """Moved regions as (old_start, old_end, new_start, name) for capacity n, per frame.

    Frame "mission": offsets from the Mission base. Frames "pool", "cont", "recs": offsets from the start of one
    slot pool, one container, or the inline record array (functions that get that sub-object as `this`).
    n must be a multiple of 8: every moved field then keeps its 16-byte alignment.
    """
    if n % 8:
        raise ValueError("capacity must be a multiple of 8")
    C = L["capacity"]
    p, c, r = L["pool"], L["cont"], L["rec"]
    psz = align(n * p["stride"] + 2 * n + 8, 16)
    A = L["pool_a"]
    B = A + psz
    R = B + psz
    csz = n * c["stride"] + 2 * n + 8
    C1 = R + n * r["stride"] + 2 * n + 8
    C2 = C1 + csz
    T = C2 + csz

    def three(name, old, new, stride, tbl, cnt, size):
        return [(old, old + tbl, new, name + ".slots"),
                (old + tbl, old + cnt, new + n * stride, name + ".table"),
                (old + cnt, old + size, new + n * stride + 2 * n, name + ".counter")]

    m = []
    m += three("poolA", A, A, p["stride"], p["table"], p["counter"], p["size"])
    m += three("poolB", L["pool_b"], B, p["stride"], p["table"], p["counter"], p["size"])
    m += three("rec", r["base"], R, r["stride"], r["table"] - r["base"], r["counter"] - r["base"],
               r["counter"] - r["base"] + 8)
    m += three("c1", c["c1"], C1, c["stride"], c["table"], c["counter"], c["size"])
    m += three("c2", c["c2"], C2, c["stride"], c["table"], c["counter"], c["size"])
    m += [(L["tail"], L["mission_size"] + 1, T, "tail")]
    fr = {"mission": m,
          "pool": three("pool", 0, 0, p["stride"], p["table"], p["counter"], p["size"] + 1),
          "cont": three("cont", 0, 0, c["stride"], c["table"], c["counter"], c["size"] + 1),
          "recs": three("recs", 0, 0, r["stride"], r["table"] - r["base"], r["counter"] - r["base"],
                        r["counter"] - r["base"] + 9)}
    new = {"pool_size": psz, "pool_b": B, "rec": R, "c1": C1, "c2": C2, "tail": T,
           "mission_size": T + (L["mission_size"] - L["tail"])}
    return fr, new


def remap(L, n, frame, off):
    """New offset for old `off` in `frame`, with the segment name; (None, None) if off is not in a moved region."""
    fr, _ = segments(L, n)
    for a, b, nb, name in fr[frame]:
        if a <= off < b:
            if name.endswith(".slots") and frame == "mission" and name != "poolA.slots":
                return nb + (off - a), name
            if name == "poolA.slots":
                return off, name  # the first pool never moves
            return nb + (off - a), name
    return None, None


def main():
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("--dll", default=DEFAULT_DLL)
    ap.add_argument("--methods")
    ap.add_argument("--project-dir", default=None, help=f"folder of the cached engine-method map (default {DEFAULT_PROJECT_DIR})")
    ap.add_argument("--capacity", type=int, default=8160)
    a = ap.parse_args()
    img, L = derive(a.dll, a.methods, a.project_dir)
    print(json.dumps(L, indent=1))
    fr, new = segments(L, a.capacity)
    C = L["capacity"]
    print(f"\nsegments for capacity {a.capacity} (slope = bytes moved per added slot):")
    for o, e, nb, name in fr["mission"]:
        print(f"  {name:14} old {o:#10x}..{e:#10x}  new {nb:#10x}  slope {(nb - o) / (a.capacity - C):g}")
    print("  new sizes:", {k: hex(v) for k, v in new.items()})


if __name__ == "__main__":
    main()
