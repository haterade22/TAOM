"""Write the shipped site list for TaleWorlds.Native.dll: Main/_Module/ModuleData/agent_capacity/native_agent_sites.json.

  python emit_resource.py [--dll PATH] [--project-dir DIR] [--out FILE] [--check] [--golden-dir DIR]

The resource holds, per DLL build (keyed by SHA-256), the layout numbers, the patched functions' .pdata ranges and
one row per site: where it is, the whole instruction (or data row) bytes, the old field value and an `op` that says
how the new value follows from the capacity N. The C# plan (Main/Features/AgentCapacity) evaluates the ops, so one
resource serves every N. This script evaluates them too and refuses to write unless that matches the generator's
own rows at every capacity the setting offers (CHECK_CAPACITIES; the vanilla one is the identity). `--check` writes
nothing and exits 1 when the file on disk differs from what would be written. `--golden-dir DIR` also writes the golden files the C# plan tests compare
with (`generator-sites-<N>.txt` for each capacity checked: a header line, then `rva off new_bytes` per site, LF); point
it at TAOM.Tests/Features/AgentCapacity/Golden after an engine update.

Ops (new value for capacity n, D = n - vanilla):
  alloc            the new Mission size
  remap            frame ("mission", "pool", "cont", "recs"), scale: new offset of old*scale, divided by scale
  count            scale * n + delta (scale 1, 2, 4 or 8; absent means 1)
  div              n / k
  compMax          (1 << bits') + min - 1, bits' = max(bits, bit length of n - 1 - min)
  compBits         bits'
"""
import argparse
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import mission_layout as ML  # noqa: E402
import mission_sites as MS  # noqa: E402
from natlib import DEFAULT_DLL  # noqa: E402

FORMAT = 1
CHECK_CAPACITIES = (2040, 4080, 6120, 8160, 12240, 16320, 20400)
DEFAULT_OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Main", "_Module", "ModuleData", "agent_capacity",
                                            "native_agent_sites.json"))


def site_op(row):
    """The op, with its parameters, that reproduces row["new"] for any capacity."""
    g = row["group"]
    if g == "allocation size":
        return {"op": "alloc"}
    if g in ("field displacement", "field displacement (add imm)"):
        return {"op": "remap", "frame": "mission", "scale": 1}
    if g.startswith("sub-object tail"):
        return {"op": "remap", "frame": row["frame"], "scale": 1}
    m = re.match(r"field offset folded into a x(\d+) index$", g)
    if m:
        return {"op": "remap", "frame": "mission", "scale": int(m.group(1))}
    if g in ("capacity count", "GetMaximumNumberOfAgents"):
        return {"op": "count", "delta": 0}
    if g == "terminal link (C+1)":
        return {"op": "count", "delta": 1}
    if g == "last index (C-1)":
        return {"op": "count", "delta": -1}
    m = re.match(r"agent buffer size \(x(\d+)\)$", g)
    if m:
        return {"op": "count", "delta": 0, "scale": int(m.group(1))}
    m = re.match(r"unrolled loop count \(x(\d+)\)$", g)
    if m:
        return {"op": "div", "k": int(m.group(1))}
    if g == "agent id compression":
        raw = bytes.fromhex(row["bytes"])
        mn = int.from_bytes(raw[0:4], "little", signed=True)
        bits = int.from_bytes(raw[8:12], "little")
        return {"op": "compMax" if row["field_off"] == 4 else "compBits", "min": mn, "bits": bits}
    raise ValueError(f"no op for group {g!r} at {row['rva']:#x}")


def evaluate(site, L, n):
    """New field value of one resource site for capacity n (the Python twin of the C# plan)."""
    op = site["op"]
    if op == "alloc":
        return ML.segments(L, n)[1]["mission_size"]
    if op == "remap":
        scale = site.get("scale", 1)
        nv, name = ML.remap(L, n, site["frame"], site["old"] * scale)
        if nv is None or nv % scale:
            raise ValueError(f"site {site['rva']:#x}: {site['old']:#x} does not remap")
        return nv // scale
    if op == "count":
        return site.get("scale", 1) * n + site["delta"]
    if op == "div":
        if n % site["k"]:
            raise ValueError(f"capacity {n} is not a multiple of {site['k']}")
        return n // site["k"]
    if op in ("compMax", "compBits"):
        bits = max(site["bits"], (n - 1 - site["min"]).bit_length())
        return bits if op == "compBits" else (1 << bits) + site["min"] - 1
    raise ValueError(f"unknown op {op!r}")


def resource_sites(rows):
    out = []
    for r in rows:
        s = {"rva": r["rva"], "off": r["field_off"], "w": r["field_size"], "b": r["bytes"], "old": r["old"]}
        s.update(site_op(r))
        if r["kind"] == "disp":
            s["sg"] = 1
        out.append(s)
    return out


def build_entry(g):
    img, L, rows = g["img"], g["L"], g["rows"]
    p, c, r = L["pool"], L["cont"], L["rec"]
    return {
        "sha256": img.sha256, "size": len(img.d), "peTimestamp": img.timestamp, "sizeOfImage": img.size_of_image,
        "vanillaCapacity": L["capacity"], "missionSize": L["mission_size"], "poolA": L["pool_a"],
        "poolB": L["pool_b"], "tail": L["tail"],
        "pool": {k: p[k] for k in ("stride", "table", "counter", "size")},
        "rec": {k: r[k] for k in ("base", "stride", "table", "counter")},
        "cont": {k: c[k] for k in ("stride", "table", "counter", "size", "c1", "c2")},
        "functionRanges": [list(x) for x in MS.patched_ranges(img, rows)],
        "sites": resource_sites(rows),
    }


def verify_entry(entry, L, generated):
    """Raise unless the ops reproduce the generator's value for every site at every capacity checked."""
    for n, rows in generated.items():
        by = {(r["rva"], r["field_off"]): r for r in rows}
        if len(by) != len(entry["sites"]):
            raise SystemExit(f"capacity {n}: {len(by)} generator sites, {len(entry['sites'])} in the resource")
        for s in entry["sites"]:
            r = by.get((s["rva"], s["off"]))
            if r is None or r["bytes"] != s["b"] or r["old"] != s["old"]:
                raise SystemExit(f"site {s['rva']:#x}+{s['off']} differs from the generator at capacity {n}")
            v = evaluate(s, L, n)
            if v != r["new"]:
                raise SystemExit(f"site {s['rva']:#x}+{s['off']}: op gives {v:#x}, generator {r['new']:#x} at {n}")
            if n == L["capacity"] and v != s["old"]:
                raise SystemExit(f"site {s['rva']:#x}+{s['off']}: not identity at the vanilla capacity")


def write_goldens(directory, img, generated):
    """One file per capacity: the generator's own rows, the independent oracle of the C# plan tests."""
    os.makedirs(directory, exist_ok=True)
    for n, rows in generated.items():
        lines = [f"# rva off new_field_bytes: tools/native_agent_capacity/mission_sites.py output, "
                 f"TaleWorlds.Native.dll {img.sha256[:16]}, capacity {n}"]
        lines += [f"{r['rva']} {r['field_off']} {r['new_bytes']}" for r in rows]
        with open(os.path.join(directory, f"generator-sites-{n}.txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(lines) + "\n")


def render(builds):
    """Stable text: one site per line, so a regenerated list diffs by site."""
    lines = ['{', f' "format": {FORMAT},', ' "builds": [']
    for bi, e in enumerate(builds):
        head = {k: v for k, v in e.items() if k not in ("sites", "functionRanges")}
        lines.append("  {")
        for k, v in head.items():
            lines.append(f'   "{k}": {json.dumps(v, separators=(",", ":"))},')
        lines.append('   "functionRanges": ' + json.dumps(e["functionRanges"], separators=(",", ":")) + ",")
        lines.append('   "sites": [')
        sites = [json.dumps(s, separators=(",", ":")) for s in e["sites"]]
        lines.append(",\n".join("    " + s for s in sites))
        lines.append("   ]")
        lines.append("  }" + ("," if bi + 1 < len(builds) else ""))
    lines += [" ]", "}", ""]
    return "\n".join(lines)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dll", default=DEFAULT_DLL)
    ap.add_argument("--project-dir", default=None)
    ap.add_argument("--decisions", default=os.path.join(HERE, "decisions.json"))
    ap.add_argument("--out", default=DEFAULT_OUT)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--golden-dir", default=None, help="also write generator-sites-<N>.txt for each capacity here")
    a = ap.parse_args()
    generated, first = {}, None
    for n in CHECK_CAPACITIES:
        g = MS.generate(a.dll, n, a.decisions, a.project_dir)
        if g["undecided"]:
            raise SystemExit(f"capacity {n}: {len(g['undecided'])} undecided review items; no resource written")
        generated[n] = g["rows"]
        first = first or g
    entry = build_entry(first)
    verify_entry(entry, first["L"], generated)
    if a.golden_dir and not a.check:
        write_goldens(a.golden_dir, first["img"], generated)
    builds = []
    if os.path.exists(a.out):
        with open(a.out, encoding="utf-8") as f:
            builds = [b for b in json.load(f)["builds"] if b["sha256"] != entry["sha256"]]
    builds = sorted(builds + [entry], key=lambda b: b["sha256"])
    text = render(builds)
    if a.check and not os.path.exists(a.out):
        print(f"no resource at {a.out}")
        sys.exit(1)
    if a.check:
        with open(a.out, encoding="utf-8", newline="") as f:
            same = f.read().replace("\r\n", "\n") == text
        print("resource is current" if same else "resource differs from the generator")
        sys.exit(0 if same else 1)
    os.makedirs(os.path.dirname(a.out), exist_ok=True)
    with open(a.out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"wrote {a.out}: {len(entry['sites'])} sites, {len(entry['functionRanges'])} function ranges, "
          f"build {entry['sha256'][:16]}")


if __name__ == "__main__":
    main()
