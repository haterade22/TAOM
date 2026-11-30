"""Enumerate every instruction in TaleWorlds.Native.dll that depends on the native agent capacity.

Read-only on the game. Needs capstone and the engine-method map that tools/native_decompile.py caches
(see mission_layout.methods_path). Run:
  python mission_sites.py --out DIR [--dll PATH] [--capacity N] [--project-dir DIR]

Writes to --out:
  layout.json   the derived Mission layout (mission_layout.py)
  sites-N.json  one row per byte field to rewrite: rva, field offset and size, old value, new value for N,
                frame, segment, instruction text, original instruction bytes
  review.txt    every candidate the rules could not settle, with the rule that stopped it
  summary.txt   counts per group
Exit code 0 when the list is complete and every review item has a recorded decision (decisions.json), 3 otherwise.
"""
import argparse
import collections
import json
import os
import re
import struct
import sys

import capstone
from capstone import x86_const as X

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from natlib import DEFAULT_DLL  # noqa: E402
import mission_layout as ML  # noqa: E402

HEX = re.compile(r"0x[0-9a-f]+")
FLAG_MNEMONICS = ("test", "and", "or", "xor", "bt", "bts", "btr")  # 0x800 here is the 11-bit agent flag, never a size
RIPLEA = re.compile(r"^(\w+), \[rip ([+-]) (0x[0-9a-f]+)\]$")


def ranges(L):
    C = L["capacity"]
    p, c, r = L["pool"], L["cont"], L["rec"]
    return {
        "mission": (L["pool_a"] + C * p["stride"], L["mission_size"] + 1),
        "pool": (p["table"], p["size"] + 1),
        "cont": (c["table"], c["size"] + 1),
        "recs": (r["table"] - r["base"], r["counter"] - r["base"] + 9),
    }


def frame_of(R, v):
    for k, (a, b) in R.items():
        if a <= v < b:
            return k
    return None


def counts(L):
    C = L["capacity"]
    base = {C: "C", C - 1: "C-1", C + 1: "C+1"}
    unroll = {C // k: f"C/{k}" for k in range(2, 129) if C % k == 0 and C // k >= 8}
    p, c, r = L["pool"], L["cont"], L["rec"]
    sizes = {C * 2: "2C", C * 4: "4C", C * 8: "8C", C * p["stride"]: "C*pool.stride", p["size"]: "pool.size",
             C * r["stride"]: "C*rec.stride", C * c["stride"]: "C*cont.stride", c["size"]: "cont.size",
             2047: "2047", 2048: "2048", 2046: "2046"}
    return base, unroll, sizes


def sweep(img, L):
    """One pass over .text: candidate instructions and the registers each function loads with the image base."""
    R = ranges(L)
    base, unroll, sizes = counts(L)
    want_imm = set(base) | set(unroll) | set(sizes) | {L["mission_size"]}
    lo = min(a for a, b in R.values())
    hi = max(b for a, b in R.values())
    cand = []
    ripleas = []
    for a, sz, m, op in img.sweep():
        if m[0] == "j" or m == "call" or "0x" not in op:
            continue
        if m == "lea" and "rip" in op:
            mm = RIPLEA.match(op)
            if mm:
                d = int(mm.group(3), 16) * (1 if mm.group(2) == "+" else -1)
                if a + sz + d == 0:
                    ripleas.append((a, mm.group(1)))
            continue
        for h in HEX.findall(op):
            v = int(h, 16)
            if lo <= v < hi or v in want_imm:
                cand.append((a, sz))
                break
    ib = collections.defaultdict(set)
    for a, reg in ripleas:
        ib[img.func_key(a)].add(reg)
    return cand, ib


REG64 = {}
AUDIT = []


def reg64(insn, r):
    """Name of the 64-bit register that contains r (so 'ecx' and 'rcx' compare equal)."""
    if r == 0:
        return None
    n = insn.reg_name(r)
    m = {"e": "r", "r": "r"}
    if n.startswith("e") and len(n) == 3:
        return "r" + n[1:]
    if re.match(r"r\d+d$", n):
        return n[:-1]
    return n


def classify(img, L, n, cand, ib):
    del AUDIT[:]
    R = ranges(L)
    base, unroll, sizes = counts(L)
    image_size = max(va + vs for va, vs, ro, rs in img.secs.values())
    sites, review, dropped = [], [], collections.Counter()
    for a, sz in cand:
        insn = next(img.mdd.disasm(img.read(a, sz), a))
        func = img.func_key(a)
        text = f"{insn.mnemonic} {insn.op_str}"
        for op in insn.operands:
            if op.type == X.X86_OP_MEM:
                b, ix, disp = op.mem.base, op.mem.index, op.mem.disp
                if b in (X.X86_REG_RIP, X.X86_REG_RSP) or disp <= 0:
                    continue
                fr = frame_of(R, disp)
                if not fr:
                    continue
                regs = {reg64(insn, b), reg64(insn, ix)} - {None}
                if disp < image_size and regs & ib.get(func, set()):
                    dropped["image-relative " + fr] += 1
                    AUDIT.append((a, func, disp, text))
                    continue
                row = {"rva": a, "func": func, "text": text, "bytes": img.read(a, sz).hex(), "kind": "disp",
                       "field_off": insn.disp_offset, "field_size": insn.disp_size, "old": disp, "frame": fr,
                       "base": insn.reg_name(b) if b else None, "index": insn.reg_name(ix) if ix else None,
                       "scale": op.mem.scale}
                sites.append(row)
            elif op.type == X.X86_OP_IMM:
                v = op.imm & 0xFFFFFFFF
                row = {"rva": a, "func": func, "text": text, "bytes": img.read(a, sz).hex(), "kind": "imm",
                       "field_off": insn.imm_offset, "field_size": insn.imm_size, "old": v}
                if v == L["mission_size"]:
                    row["frame"] = "alloc"
                elif v in base:
                    row["frame"] = "count:" + base[v]
                elif v in unroll:
                    row["frame"] = "unroll?:" + unroll[v]
                elif v in sizes:
                    row["frame"] = "size?:" + sizes[v]
                elif frame_of(R, v) == "mission":
                    row["frame"] = "mission-imm"
                else:
                    continue
                sites.append(row)
    return sites, dropped



def func_bounds(img, key):
    """All pdata fragments whose primary start is `key` (or the gap range for code without pdata)."""
    frs = [(s, e) for s, e, u in img.funcs if s == key or img.primary_start(s) == key]
    if not frs:
        for s, e, inp in img.code_ranges():
            if s == key:
                return [(s, e)]
    return frs


def loop_counters(img, L, funcs):
    """Unrolled loops over a per-slot array: `mov r32, C/k` and later `sub r,1` / `dec r` / `add r,-1` + jne."""
    C = L["capacity"]
    out = []
    for f in funcs:
        for s, e in func_bounds(img, f):
            ins = img.dis(s, e)
            for i, (a, sz, m, op) in enumerate(ins):
                if m != "mov":
                    continue
                mm = re.match(r"^(e\w\w|r\d+d), (0x[0-9a-f]+)$", op)
                if not mm:
                    continue
                k_val = int(mm.group(2), 16)
                if k_val < 8 or k_val >= C or C % k_val:
                    continue
                reg = mm.group(1)
                r64 = ("r" + reg[1:]) if reg.startswith("e") else reg[:-1]
                for j in range(i + 1, min(i + 400, len(ins) - 1)):
                    b, bs, bm, bo = ins[j]
                    w = bo.split(",")[0].strip()
                    hit = (bm == "sub" and bo in (f"{reg}, 1", f"{r64}, 1")) or \
                          (bm == "dec" and bo in (reg, r64)) or (bm == "add" and bo in (f"{reg}, -1", f"{r64}, -1"))
                    if hit and ins[j + 1][2] in ("jne", "jnz") and int(ins[j + 1][3], 16) <= ins[j + 1][0]:
                        top = int(ins[j + 1][3], 16)
                        k = C // k_val
                        steps = {k * st for st in (L["pool"]["stride"], L["rec"]["stride"], L["cont"]["stride"])}
                        body = [x for x in ins if top <= x[0] <= b]
                        adv = any(x[2] in ("add", "lea") and any(x[3].endswith(f"{st:#x}") or
                                  x[3].endswith(f"{st:#x}]") for st in steps) for x in body)
                        if not adv or k > 32:
                            break
                        out.append({"rva": a, "func": f, "text": f"{m} {op}", "k": C // k_val, "old": k_val,
                                    "loop_end": b})
                        break
                    if w in (reg, r64) and bm not in ("cmp", "test"):
                        break
    return out


def scaled_index_sites(img, L, fr):
    """`add/sub/mov reg, K` where K*scale is a moved Mission field and the next instructions use reg*scale as an index:
    the compiler folded the field offset into the index (v1.5.7: `add rdi, 0x207f21; lea rdi, [r15 + rdi*8]`)."""
    lo, hi = L["pool_a"] + L["capacity"] * L["pool"]["stride"], L["mission_size"] + 1
    out = []
    for a, sz, m, op in img.sweep():
        if m not in ("add", "sub", "mov") or "0x" not in op:
            continue
        mm = re.match(r"^(\w+), (0x[0-9a-f]+)$", op)
        if not mm:
            continue
        v = int(mm.group(2), 16)
        for scale in (2, 4, 8):
            if not lo <= v * scale < hi:
                continue
            reg = mm.group(1)
            follow = img.dis(a, a + 0x30)[1:6]
            if any(re.search(r"[\[+ ]%s\*%d" % (reg, scale), bo) for b, bs, bm, bo in follow):
                nv, name = new_value(fr, "mission", v * scale)
                if nv is None or nv % scale:
                    raise SystemExit(f"scaled index site {a:#x}: new offset not divisible by {scale}")
                insn = next(img.mdd.disasm(img.read(a, sz), a))
                out.append({"rva": a, "func": img.func_key(a), "text": f"{m} {op}", "bytes": img.read(a, sz).hex(),
                            "kind": "imm", "field_off": insn.imm_offset, "field_size": 4, "old": v,
                            "group": f"field offset folded into a x{scale} index", "segment": name,
                            "new": nv // scale})
    return out


def compression_tables(img, L, rel_funcs):
    """.rdata rows {min, max, bits} with 2^bits = max - min + 1 and max just below the next power of two over C."""
    C = L["capacity"]
    va, vs, ro, rs = img.secs[".rdata"]
    rows = []
    for i in range(0, rs - 12, 4):
        mn, mx, bits = struct.unpack_from("<iii", img.d, ro + i)
        if mn in (-1, 0) and 8 <= bits <= 16 and (1 << bits) == mx - mn + 1 and C <= mx < 2 * C:
            rows.append({"rva": va + i, "min": mn, "max": mx, "bits": bits, "users": []})
    by = {r["rva"]: r for r in rows}
    for a, sz, m, op in img.sweep():
        if m == "lea" and "rip" in op:
            mm = RIPLEA.match(op)
            if mm:
                t = a + sz + int(mm.group(3), 16) * (1 if mm.group(2) == "+" else -1)
                if t in by:
                    by[t]["users"].append(img.func_key(a))
    for r in rows:
        r["mission_users"] = len(set(r["users"]) & rel_funcs)
        r["users"] = sorted(set(r["users"]))
    return rows


def load_decisions(decisions_path, key):
    """The manual decisions for the DLL whose SHA-256 starts with `key`, as {rva: "patch" | "keep"}. Any other value
    in the file is refused: a typo must not read as a decision."""
    doc = {}
    if decisions_path:
        if not os.path.exists(decisions_path):
            raise SystemExit(f"decisions file {decisions_path} is missing; without it every manual patch is lost")
        with open(decisions_path, encoding="utf-8") as f:
            doc = json.load(f)
    bad = [f"{block} {k}: {v!r}" for block, rows in doc.items() if isinstance(rows, dict)
           for k, v in rows.items() if k.startswith("0x") and v not in ("patch", "keep")]
    if bad:
        raise SystemExit("decisions must be patch or keep: " + "; ".join(bad))
    return {int(k, 16): v for k, v in doc.get(key, {}).items() if k.startswith("0x")}


def build(dll, n, decisions_path, project_dir=None):
    img, L = ML.derive(dll, project_dir=project_dir)
    dec = load_decisions(decisions_path, img.sha256[:16])
    with open(ML.methods_path(img.sha256[:16], project_dir), encoding="utf-8") as f:
        methods = json.load(f)["methods"]
    return analyse(img, L, n, dec, methods)


def analyse(img, L, n, dec, methods):
    """Every candidate site for capacity n, from an Image and its derived layout L. `dec` maps rva to
    "patch" or "keep"; `methods` are the engine-method rows (the IMBMission ones seed the confirmation)."""
    fr, new = ML.segments(L, n)
    cand, ib = sweep(img, L)
    raw_sites, dropped = classify(img, L, n, cand, ib)
    strides = {"poolA": L["pool"]["stride"], "poolB": L["pool"]["stride"], "rec": L["rec"]["stride"],
               "c1": L["cont"]["stride"], "c2": L["cont"]["stride"]}

    def seg(v):
        for a, b, nb, name in fr["mission"]:
            if a <= v < b:
                return a, nb, name
        return None, None, None

    review, out = [], []
    mem = [s for s in raw_sites if s["kind"] == "disp"]
    # R1: interior slot hits are other large objects, never Mission fields.
    keep = []
    for s in mem:
        if s["frame"] == "mission":
            a, nb, name = seg(s["old"])
            if name.endswith(".slots") and s["old"] - a >= strides[name.split(".")[0]]:
                dropped["interior slot (not a Mission field)"] += 1
                continue
        keep.append(s)
    # Confirmation: values reachable from the constructor, destructor, engine methods and pool-table users.
    mm_funcs = {r[5] for r in methods if r[2] == "IMBMission"}
    mis = [s for s in keep if s["frame"] == "mission"]
    seed = {L["mission_ctor"]} | {s["func"] for s in mis if seg(s["old"])[2].startswith("poolA.")} | \
           ({s["func"] for s in mis} & mm_funcs)
    fv, vf = collections.defaultdict(set), collections.defaultdict(set)
    for s in mis:
        fv[s["func"]].add(s["old"])
        vf[s["old"]].add(s["func"])
    conf_f, conf_v = set(seed), set()
    while True:
        nv = {v for f in conf_f for v in fv[f]} - conf_v
        conf_v |= nv
        nf = {f for v in conf_v for f in vf[v]} - conf_f
        conf_f |= nf
        if not nv and not nf:
            break
    sub_vals = {s["old"] for s in keep if s["frame"] in ("pool", "cont", "recs")}
    for a, f, v, t in AUDIT:  # image-relative drops whose value is a confirmed field: rescued
        fr0 = frame_of(ranges(L), v)
        if (fr0 == "mission" and v in conf_v) or (fr0 != "mission" and v in sub_vals):
            insn = next(img.mdd.disasm(img.read(a, 16), a))
            keep.append({"rva": a, "func": f, "text": t, "bytes": img.read(a, insn.size).hex(), "kind": "disp",
                         "field_off": insn.disp_offset, "field_size": insn.disp_size, "old": v, "frame": fr0,
                         "rescued": True})
            dropped["image-relative " + fr0] -= 1
    rel = {s["func"] for s in keep}
    for s in keep:
        if s["frame"] == "mission" and s["old"] not in conf_v and dec.get(s["rva"]) != "patch":
            review.append(("unconfirmed Mission field", s))
            continue
        out.append(s)
    return img, L, fr, new, raw_sites, dropped, dec, rel, conf_v, out, review


def new_value(fr, frame, v):
    for a, b, nb, name in fr[frame]:
        if a <= v < b:
            return (v if name == "poolA.slots" else nb + (v - a)), name
    return None, None


def finish(img, L, fr, new, raw_sites, dropped, dec, rel, conf_v, out, review, n):
    C = L["capacity"]
    rows = []
    for s in out:
        nv, name = new_value(fr, s["frame"], s["old"])
        grp = "field displacement" if s["frame"] == "mission" else f"sub-object tail ({s['frame']})"
        rows.append(dict(s, group=grp, segment=name, new=nv))
    strides = {L["pool"]["stride"], L["cont"]["stride"], L["rec"]["stride"]}
    strides_by_seg = {"poolA": L["pool"]["stride"], "poolB": L["pool"]["stride"], "rec": L["rec"]["stride"],
                      "c1": L["cont"]["stride"], "c2": L["cont"]["stride"], "tail": 1 << 40}
    for s in raw_sites:
        if s["kind"] != "imm":
            continue
        fr_ = s["frame"]
        d = dec.get(s["rva"])
        if fr_ == "alloc":
            rows.append(dict(s, group="allocation size", segment="mission", new=new["mission_size"]))
        elif fr_ == "mission-imm":
            m, ops = s["text"].split(" ", 1)
            dest = ops.split(",")[0]
            if m in ("add", "sub") and re.match(r"^r(\w\w|\d+)$", dest):
                nv, name = new_value(fr, "mission", s["old"])
                sa = next(x[0] for x in fr["mission"] if x[3] == name)
                interior = name.endswith(".slots") and s["old"] - sa >= strides_by_seg[name.split(".")[0]]
                near = any(abs(s["old"] - v) <= 0x40 for v in conf_v)
                if interior and d != "patch":
                    dropped["add imm into a slot interior (not a Mission field)"] += 1
                elif s["old"] in conf_v or d == "patch":
                    rows.append(dict(s, group="field displacement (add imm)", segment=name, new=nv))
                elif near and s["func"] in rel:
                    rows.append(dict(s, group="field displacement (add imm)", segment=name, new=nv,
                                     inferred="within 0x40 of a confirmed field, in a Mission function"))
                elif d != "keep":
                    review.append(("add/sub of a Mission-range constant not seen as a field", s))
            else:
                dropped["constant or mask in the Mission range"] += 1
        elif fr_.startswith("size?:"):
            k = fr_.split(":", 1)[1]
            fixed = k in ("2048", "2047", "2046")
            if fixed and d == "patch":
                raise SystemExit(f"{s['rva']:#x}: a 'patch' decision on {k} has no new value; decide keep")
            if s["func"] not in rel:
                if d == "patch":
                    raise SystemExit(f"{s['rva']:#x}: a 'patch' decision outside Mission code; decide keep")
                dropped["power-of-two flag or size outside Mission code"] += 1
            elif fixed and s["text"].split(" ", 1)[0] in FLAG_MNEMONICS:
                dropped["flag test or mask in Mission code"] += 1
            elif d == "patch" and k in ("8C", "2C"):
                sc = int(k[0])
                rows.append(dict(s, group=f"agent buffer size (x{sc})", segment="count", new=sc * n))
            elif d == "patch":
                raise SystemExit(f"{s['rva']:#x}: a 'patch' decision on size?:{k} has no rule for its new value")
            elif d != "keep":
                review.append(("size constant in a Mission function (decide patch or keep)", s))
        elif fr_.startswith("count:"):
            prev = [x for x in raw_sites if 0 < s["rva"] - x["rva"] < 24 and x["kind"] == "disp"]
            fins = [x for fs, fe in func_bounds(img, s["func"]) for x in img.dis(fs, fe)]
            k = next((i for i, x in enumerate(fins) if x[0] == s["rva"]), None)
            ins3 = fins[max(k - 3, 0):k + 3] if k is not None else []
            inline = any(f"+ {8 * C + 0x20:#x}]" in op for a, sz, m, op in ins3 if a < s["rva"])
            near_stride = any(op.endswith(f", {st:#x}") for a, sz, m, op in ins3 for st in strides)
            delta = {"count:C": 0, "count:C-1": -1, "count:C+1": 1}[fr_]
            if inline or d == "keep":
                review.append(("KEEP (inline list spill threshold or decision)", s))
            elif s["func"] in rel or near_stride or d == "patch":
                g = "capacity count" if delta == 0 else ("terminal link (C+1)" if delta == 1 else "last index (C-1)")
                rows.append(dict(s, group=g, segment="count", new=n + delta))
            elif d != "keep":
                review.append(("capacity-like constant in an unrelated function", s))
    loops = loop_counters(img, L, rel)
    matched = {lc["rva"] for lc in loops}
    for s in raw_sites:  # `mov r32, C/k` candidates that no stride-stepping loop claims are not patched: count them
        if s["kind"] == "imm" and s["frame"].startswith("unroll?") and s["rva"] not in matched:
            dropped["unrolled-count candidate not matched as a loop counter"] += 1
    for lc in loops:
        if n % lc["k"]:
            raise SystemExit(f"capacity {n} is not a multiple of {lc['k']} (unrolled loop at {lc['rva']:#x})")
        insn = next(img.mdd.disasm(img.read(lc["rva"], 16), lc["rva"]))
        rows.append({"rva": lc["rva"], "func": lc["func"], "text": lc["text"], "bytes": img.read(lc["rva"], insn.size).hex(),
                     "kind": "imm", "field_off": insn.imm_offset, "field_size": insn.imm_size, "old": lc["old"],
                     "group": f"unrolled loop count (x{lc['k']})", "segment": "count", "new": n // lc["k"]})
    for sc in scaled_index_sites(img, L, fr):
        rows.append(sc)
    gm = L["capacity_rva"]
    rows.append({"rva": gm, "func": gm, "text": f"mov eax, {C:#x}; ret", "bytes": img.read(gm, 6).hex(), "kind": "imm",
                 "field_off": 1, "field_size": 4, "old": C, "group": "GetMaximumNumberOfAgents", "segment": "count",
                 "new": n})
    tabs = compression_tables(img, L, rel)
    best = choose_compression_table(tabs, dec)
    for t in tabs:
        if t is best:
            bits = max(t["bits"], (n - 1 - t["min"]).bit_length())
            mx = (1 << bits) + t["min"] - 1
            rows.append({"rva": t["rva"], "func": 0, "text": f"agent id compression max ({t['min']},{t['max']},{t['bits']})",
                         "bytes": img.read(t["rva"], 12).hex(), "kind": "data", "field_off": 4, "field_size": 4,
                         "old": t["max"], "group": "agent id compression", "segment": "rdata", "new": mx,
                         "users": t["users"]})
            rows.append({"rva": t["rva"], "func": 0, "text": "agent id compression bits", "bytes": img.read(t["rva"], 12).hex(),
                         "kind": "data", "field_off": 8, "field_size": 4, "old": t["bits"], "group": "agent id compression",
                         "segment": "rdata", "new": bits, "users": t["users"]})
        elif dec.get(t["rva"]) != "keep":
            review.append(("compression table with the same shape, not the Mission one",
                           {"rva": t["rva"], "func": 0, "text": f"{t['min']},{t['max']},{t['bits']} users {len(t['users'])} "
                            f"mission users {t['mission_users']}: " + " ".join(hex(u) for u in t["users"][:6]), "old": t["max"]}))
    return rows, tabs


def choose_compression_table(tabs, dec):
    """The one compression table the Mission uses. A table decided `keep` is out of the contest; one decided `patch` wins.
    Otherwise the table with the most Mission users must be unique and have at least one: anything else is refused,
    because patching the wrong table changes the wire format of something else."""
    if not tabs:
        raise SystemExit("no agent id compression table found; the layout or the search shape changed")
    live = [t for t in tabs if dec.get(t["rva"]) != "keep"]
    forced = [t for t in live if dec.get(t["rva"]) == "patch"]
    if forced:
        if len(forced) > 1:
            raise SystemExit("more than one compression table is decided patch: " + ", ".join(hex(t["rva"]) for t in forced))
        return forced[0]
    if not live:
        raise SystemExit("every compression table is decided keep; none is left for the Mission")
    top = max(t["mission_users"] for t in live)
    if top == 0:
        raise SystemExit("no compression table has a Mission user; decide one with patch in decisions.json")
    tied = [t for t in live if t["mission_users"] == top]
    if len(tied) > 1:
        raise SystemExit(f"{len(tied)} compression tables tie on {top} Mission users ("
                         + ", ".join(hex(t["rva"]) for t in tied) + "); decide one patch and the rest keep")
    return tied[0]


def finalize(rows):
    """One row per (rva, field offset), the field width re-derived from the bytes, every new value checked to
    fit, and the old and new field bytes added. Raises SystemExit on a row that does not hold."""
    seen, uniq = set(), []
    for r in sorted(rows, key=lambda r: (r["rva"], r["field_off"])):
        k = (r["rva"], r["field_off"])
        if k in seen:
            continue
        seen.add(k)
        uniq.append(r)
    rows = uniq
    for r in rows:  # capstone misreports the field width under a 0x66 prefix: read it from the bytes
        raw_b = bytes.fromhex(r["bytes"])
        for w in (4, 2, 1):
            if r["field_off"] + w <= len(raw_b) and                     int.from_bytes(raw_b[r["field_off"]:r["field_off"] + w], "little") == r["old"]:
                r["field_size"] = w
                break
        else:
            raise SystemExit(f"field bytes do not hold the old value at {r['rva']:#x}: {r}")
    for r in rows:
        lim = 1 << (8 * r["field_size"] - (1 if r["kind"] == "disp" else 0))
        if r["new"] is None or not (0 <= r["new"] < lim):
            raise SystemExit(f"new value does not fit at {r['rva']:#x}: {r}")
        r["new_bytes"] = r["new"].to_bytes(r["field_size"], "little").hex()
        r["old_bytes"] = r["old"].to_bytes(r["field_size"], "little").hex()
    return rows


def generate(dll, n, decisions_path, project_dir=None):
    """The whole run for capacity n: the final site rows, the review items and which of them are undecided."""
    img, L, fr, new, raw_sites, dropped, dec, rel, conf_v, out, review = build(dll, n, decisions_path, project_dir)
    rows, _ = finish(img, L, fr, new, raw_sites, dropped, dec, rel, conf_v, out, review, n)
    patched = {r["rva"] for r in rows}
    review = [(why, s) for why, s in review if s["rva"] not in patched]
    rows = finalize(rows)
    undecided = [s for w, s in review if not w.startswith("KEEP") and s["rva"] not in dec]
    return {"img": img, "L": L, "fr": fr, "new": new, "rows": rows, "review": review, "dropped": dropped,
            "undecided": undecided}


def patched_ranges(img, rows):
    """The .pdata fragments of every patched function, and of every function that takes the address of a patched
    .rdata row, as sorted (start, end) pairs: no thread may run or return into them while the patch is written. A
    function that reads the row through a pointer it was passed is not found here."""
    out = set()
    keys = {r["func"] for r in rows if r["func"]} | {u for r in rows for u in r.get("users", ()) if u}
    for key in keys:
        out.update(func_bounds(img, key))
    for r in rows:  # a leaf function has no .pdata entry: its own bytes are the range
        if r["kind"] != "data" and not any(s <= r["rva"] < e for s, e in out):
            out.add((r["rva"], r["rva"] + len(r["bytes"]) // 2))
    return sorted(out)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dll", default=DEFAULT_DLL)
    ap.add_argument("--capacity", type=int, default=8160)
    ap.add_argument("--out", required=True, help="folder for layout.json, sites-N.json, review.txt, summary.txt")
    ap.add_argument("--project-dir", default=None, help="folder of the cached engine-method map")
    ap.add_argument("--decisions", default=os.path.join(HERE, "decisions.json"))
    a = ap.parse_args()
    n = a.capacity
    if n % 8 or n > 32760:
        raise SystemExit("capacity must be a multiple of 8 and at most 32,760 (16-bit link tables)")
    g = generate(a.dll, n, a.decisions, a.project_dir)
    img, L, new, rows, review, dropped, undecided = (g[k] for k in (
        "img", "L", "new", "rows", "review", "dropped", "undecided"))
    os.makedirs(a.out, exist_ok=True)
    with open(os.path.join(a.out, "layout.json"), "w", encoding="utf-8") as f:
        json.dump(L, f, indent=1)
    with open(os.path.join(a.out, f"sites-{n}.json"), "w", encoding="utf-8") as f:
        json.dump({"dll_sha256": img.sha256, "dll_size": len(img.d), "pe_timestamp": img.timestamp, "capacity": n,
                   "vanilla_capacity": L["capacity"], "new_layout": new, "sites": rows}, f, indent=0)
    with open(os.path.join(a.out, "review.txt"), "w", encoding="utf-8") as f:
        f.write(f"# review items for {img.sha256[:16]}, capacity {n}\n")
        for why, s in sorted(review, key=lambda x: (x[0], x[1]["rva"])):
            f.write(f"{why}\t{s['rva']:#x}\tfunc {s.get('func', 0):#x}\t{s['text']}\n")
    g = collections.Counter(r["group"] for r in rows)
    fn = collections.Counter(r["group"] for r in rows)
    lines = [f"DLL {img.sha256[:16]} size {len(img.d)} timestamp {img.timestamp:#x}",
             f"capacity {L['capacity']} -> {n}; Mission size {L['mission_size']:#x} -> {new['mission_size']:#x}",
             f"sites (byte fields to rewrite): {len(rows)} in {len({r['rva'] for r in rows})} instructions or data rows,"
             f" {len({r['func'] for r in rows if r['func']})} functions"]
    lines += [f"  {k:40} {v}" for k, v in sorted(g.items())]
    lines += ["distinct old displacements (Mission frame): " +
              str(len({r['old'] for r in rows if r['group'].startswith('field displacement')}))]
    lines += ["excluded by rule:"] + [f"  {k:40} {v}" for k, v in sorted(dropped.items())]
    rc = collections.Counter(w for w, s in review)
    lines += ["review items:"] + [f"  {k:60} {v}" for k, v in sorted(rc.items())]
    with open(os.path.join(a.out, "summary.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print("\n".join(lines))
    sys.exit(0 if not undecided else 3)


if __name__ == "__main__":
    main()
