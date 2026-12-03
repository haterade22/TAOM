#!/usr/bin/env python3
"""Write a mesh package and its cache file straight from an FBX, with no Modding Kit import (#1676).

The conversion and the writer are the Bannerlord Bridge add-on's own two files, vendored unchanged
in tools/mesh_package/vendor (MIT, GuglagEnabler and katdou; see its README.md). This tool is the
TAOM side: it runs the converter in headless Blender, puts the mesh in the engine's frame (the
Kit's: Blender world space turned half about the vertical axis), holds the file's bones against
the skeleton, welds equal corners, names the submeshes as the Kit does, binds each to the Kit-made
material of the same name, and has the writer stage the result. docs/features/kitless-mesh-export.md
has the measurements behind each step.

  python tools/tpac_write_mesh.py build --fbx <file.fbx> --module <module with the materials> --out <new staging folder>
        [--skeleton-tpac <package> --skeleton <name>] [--no-weld] [--rig-limit <metres>] [--name-suffix _x]
        [--arrays <arrays.npz from an earlier run>]
  python tools/tpac_write_mesh.py compare <built _geo.tpac, or the staged folder of them> <Kit-made _geo.tpac of the same FBX>

`build` writes only into `--out`, which must be new or empty and must not be inside a module; a
refused or failed run leaves the folder as it found it. It
stages `<out>/Assets/<fbx name>/<mesh>_geo.tpac`, one package for each mesh of the FBX, and
`<out>/RuntimeDataCache/<GUID>.rdc`, then reads both back: the package parses, its hashes hold and
`tpac_rdc` finds a current vertex stream for every edit segment. Moving the files into a live
module is a separate step, the maintainer's.

`compare` is the gate for the tool on TAOM's own assets: it pairs the submeshes of a built package
with those of the package the Kit made from the same FBX and exits 1 unless the submeshes pair
one to one and every pair has the same position, triangle and weight counts, positions (paired
both ways, one to one) and UVs within 1e-4, triangles that join the same positions, the same
bones with weights within 0.01, and at each position and UV the same vertex colours. A quad split along its other diagonal is named apart from any
other triangle difference, and both fail. It first checks that both packages
record the same source FBX hash; a Kit package made from another version of the file is not a
reference. Normals and vertex record counts are printed, not judged.

Exit 1 on a refusal or a failed gate, 2 when Blender did not finish.
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import struct
import subprocess
import sys
import time
import zipfile
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
PACKAGE = TOOLS / "mesh_package"
for folder in (TOOLS, PACKAGE, PACKAGE / "support", PACKAGE / "vendor"):
    if str(folder) not in sys.path:
        sys.path.insert(0, str(folder))

import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_rdc  # noqa: E402
import tpac_skeleton_dump as tsd  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

LAUNCHER = Path(os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\WindowsApps\blender-launcher.exe"))
BLENDER_STEP = TOOLS / "blender" / "mesh_to_arrays.py"
POSITION_LIMIT = 1e-4
WEIGHT_LIMIT = 0.01
# The median distance, in metres, allowed between the file's bones and the skeleton's. Measured 2026-12-01
# (kitless-mesh-export.md "The rig check"): 20.2 mm on four human rigs, 4.6 mm on a horse rig, and
# 218 mm for a dwarf rig held against the human skeleton.
RIG_LIMIT = 0.05


def _modules():
    """The numpy side, imported late so `--help` and the refusals need no numpy."""
    import arrays
    import bannerlord_mesh_writer as writer
    return arrays, writer


def run_blender(fbx: Path, bones_json: Path, work: Path, timeout: float, importer: str = "new", launcher: Path = LAUNCHER) -> dict:
    """Run the Blender step and return its report. The Store build detaches, so the report file is the signal."""
    report = work / "_report" / "DONE.txt"
    if report.exists():
        report.unlink()
    subprocess.Popen([str(launcher), "-b", "-P", str(BLENDER_STEP), "--", "--fbx", str(fbx), "--bones", str(bones_json),
                      "--out", str(work), "--importer", importer], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    end = time.time() + timeout
    while time.time() < end:
        if report.exists():
            time.sleep(0.5)                     # the file is written in one call; let it close
            return json.loads(report.read_text(encoding="utf-8"))
        time.sleep(1.0)
    return {"status": "timeout"}


def inside_a_module(path: Path) -> Path | None:
    for parent in [path, *path.parents]:
        if (parent / "SubModule.xml").is_file():
            return parent
    return None


def verify_outputs(tpac_path: Path, rdc_path: Path) -> list[str]:
    """What is wrong with a staged package and cache file, as TAOM's own readers see them."""
    import xxhash
    problems = []
    data = tpac_path.read_bytes()
    pkg = tcm.parse(data)
    if tcm.serialize(pkg.package_guid, pkg.items, pkg.version) != data:
        problems.append("the package does not re-serialise to itself")
    for it in pkg.items:
        if it.checksum != tcm.expected_checksum(it):
            problems.append(f"{it.name}: item checksum")
        for seg in it.segments:
            if xxhash.xxh64(tcm.segment_payload(it, seg), seed=0).intdigest() != tcm.segment_hash(it, seg):
                problems.append(f"{it.name}: segment hash")
    if not tpac_rdc.edit_segments(pkg):
        problems.append("no mesh edit data in the package")
    if rdc_path.name != tpac_rdc.rdc_name(pkg.package_guid):
        problems.append("the cache file is not named after the package GUID")
    entries = tpac_rdc.read(rdc_path.read_bytes())
    problems += [f"{p.kind} {p.item}" for p in tpac_rdc.check_package(pkg, entries)]
    for e in entries:
        if len(tpac_rdc.payload(e)) != e.raw_size:
            problems.append("a cache row does not unpack to its raw size")
    return problems


def build_packages(subs, meta, engine_bones, material_idx, out: Path, fbx: Path, *, weld: bool, rig_limit: float,
                   module_name: str, unread=None, name_suffix: str = "", log=print) -> list[dict]:
    """Arrays to staged packages. Returns one row per package. Raises MeshError on a refusal."""
    arrays, writer = _modules()
    for name, bones in meta.get("armatures", {}).items():
        check = arrays.check_rig(bones, engine_bones, rig_limit)
        log(f"  rig {name!r} against the skeleton: {check.bones} bones, median {check.median * 1000:.1f} mm, "
            f"worst {check.worst * 1000:.1f} mm ({check.worst_bone})")
    armature_of = {row["object"]: row["armature"] for row in meta["objects"]}
    moved = []
    for s in subs:
        if armature_of.get(s["object"]) is None:
            raise arrays.MeshError(f"{s['object']} has no armature: this tool checks the file against the skeleton")
        if s.get("W") is None:
            raise arrays.MeshError(f"{s['object']} has no skin weights on the skeleton's bones")
        moved.append(dict(arrays.apply_frame(s, arrays.ENGINE_FROM_BLENDER), object=arrays.with_suffix(s["object"], name_suffix)))
    before = sum(len(s["pi"]) for s in moved)
    if weld:
        moved = [arrays.weld(s, writer.tangents) for s in moved]
    after = sum(len(s["pi"]) for s in moved)
    log(f"  vertex records {before} -> {after}" + ("" if weld else " (weld off)"))
    named = arrays.bind_materials(arrays.kit_names(moved), material_idx, unread)
    groups = arrays.group_by_base(named)

    stem = fbx.stem
    assets = out / "Assets" / stem
    rdc_dir = out / "RuntimeDataCache"
    assets.mkdir(parents=True)
    rdc_dir.mkdir(parents=True, exist_ok=True)
    source_bytes = fbx.read_bytes()
    rows = []
    for base, group in sorted(groups.items()):
        mode = "as_morph_anim" if any(s.get("frames") for s in group) else "as_vertex_anim"
        tp, rp, details = writer.write_package(
            base, group, f"$BASE/Modules/{module_name}/AssetSources/{stem}/{fbx.name}", str(assets), str(rdc_dir),
            namespace=f"taom/{module_name}/{stem}", source_bytes=source_bytes, blend_shape_mode=mode)
        problems = verify_outputs(Path(tp), Path(rp))
        rows.append({"mesh": base, "tpac": tp, "rdc": rp, "submeshes": len(group), "lods": sorted({s["lod"] for s in group}),
                     "vertices": sum(len(s["pi"]) for s in group), "triangles": sum(len(s["F"]) for s in group),
                     "problems": problems})
        log(f"  {base}: {len(group)} submesh(es), LODs {rows[-1]['lods']}, {rows[-1]['vertices']} vertex records, "
            f"{rows[-1]['triangles']} triangles -> {Path(tp).name}" + ("" if not problems else "  PROBLEMS: " + "; ".join(problems)))
    return rows


def _cmd_build(a) -> int:
    fbx = Path(a.fbx)
    out = Path(a.out)
    if not fbx.is_file():
        print(f"refusing: no such FBX: {fbx}")
        return 1
    modules = [Path(m).resolve() for m in a.module]
    for m in modules:
        if not (m / "Assets").is_dir():
            print(f"refusing: {m} has no Assets folder")
            return 1
    target = out.resolve()
    module = inside_a_module(target) or next((m for m in modules if m == target or m in target.parents), None)
    if module is not None:
        print(f"refusing: {out} is inside the module {module.name}; this tool stages outside a module")
        return 1
    if out.exists() and (not out.is_dir() or any(out.iterdir())):
        print(f"refusing: {out} is not an empty folder; this tool never writes over a file")
        return 1
    skeleton_tpac = Path(a.skeleton_tpac) if a.skeleton_tpac else Path(game_dir(DEFAULT_GAME_ROOT)) / "Modules" / "Native" / "AssetPackages" / "core_game.tpac"
    arrays, writer = _modules()
    try:
        names, engine_bones = arrays.engine_skeleton(skeleton_tpac, a.skeleton, tcm, tsd)
    except (arrays.MeshError, OSError, tcm.CloneError, struct.error) as exc:
        print(f"refusing: {exc}")
        return 1

    existed = out.exists()

    def discard():
        """A refused or failed run leaves nothing: the stage holds only what this run made."""
        if existed:
            for child in out.iterdir():
                shutil.rmtree(child) if child.is_dir() else child.unlink()
        elif out.exists():
            shutil.rmtree(out)

    try:
        if a.arrays:
            arrays_path = Path(a.arrays)
        else:
            work = out / "_work"
            work.mkdir(parents=True, exist_ok=True)
            bones_json = work / "bones.json"
            bones_json.write_text(json.dumps({"names": names}), encoding="utf-8")
            report = run_blender(fbx, bones_json, work, a.timeout, a.importer)
            if report.get("status") != "ok":
                print(f"Blender step {report.get('status')}: {(report.get('trace') or '')[-1200:]}")
                discard()
                return 2
            arrays_path = work / "arrays.npz"
            print(f"  Blender {report.get('blender')}: {report.get('submeshes')} submesh(es) from {len(report.get('objects', []))} object(s)")
        unread: list = []
        subs, meta = arrays.load_arrays(arrays_path, writer.WEIGHT)
        index = arrays.material_index(modules, tcm, unread)
        rows = build_packages(subs, meta, engine_bones, index, out, fbx, weld=not a.no_weld, rig_limit=a.rig_limit,
                              module_name=modules[0].name, unread=unread, name_suffix=a.name_suffix)
    except (arrays.MeshError, ValueError, KeyError, OSError, zipfile.BadZipFile) as exc:
        print(f"refusing: {type(exc).__name__ if not str(exc) else exc}")
        discard()
        return 1
    (out / "report.json").write_text(json.dumps({"fbx": str(fbx), "skeleton": a.skeleton, "packages": rows}, indent=1), encoding="utf-8")
    bad = [r for r in rows if r["problems"]]
    print(f"staged {len(rows)} package(s) under {out}" + (f"; {len(bad)} with problems" if bad else "; all read back clean"))
    print("  not installed: copy Assets/* and RuntimeDataCache/* into the module only on the maintainer's word")
    return 1 if bad else 0


def _load_edits(path: Path, writer):
    """{submesh name: (parsed edit data, material name)} of every metamesh in a package, or in
    every `*_geo.tpac` of a folder (a build stages one package for each mesh of the FBX)."""
    if path.is_dir():
        out = {}
        packages = sorted(path.glob("*_geo.tpac"))
        if not packages:
            raise ValueError(f"no *_geo.tpac in {path}")
        for package in packages:
            out.update(_load_edits(package, writer))
        return out
    out = {}
    pkg = tcm.parse(path.read_bytes())
    for it in pkg.items:
        if not it.is_metamesh:
            continue
        binding = next((s for s in it.segments if s.is_binding), None)
        if binding is None:
            continue
        raw = tcm.segment_payload(it, binding)
        count = struct.unpack_from("<I", raw, 0)[0]
        o = 4
        names = []
        for _ in range(count):
            pair = []
            for _ in range(2):
                ln = struct.unpack_from("<i", raw, o)[0]
                pair.append(raw[o + 4:o + 4 + ln].decode("latin-1"))
                o += 4 + ln
            names.append(tuple(pair))
        material_of = {name.lower(): material.lower() for name, material in names}
        start, end = tcm._metadata_span(it)
        rec = bytes(it.toc[start:end])
        edits = [s for s in it.segments if tpac_rdc.segment_type(it, s) == tpac_rdc.EDIT_DATA_TYPE]
        for seg in edits:
            # The Kit can write the names segment in another order than the edit segments; the
            # metamesh record puts each segment's GUID right before its sized submesh name.
            at = rec.find(seg.guid)
            if at < 0 or rec.find(seg.guid, at + 16) >= 0:
                raise ValueError(f"{it.name}: edit segment {seg.guid.hex()} not found once in metamesh record")
            at += 16
            ln = struct.unpack_from("<i", rec, at)[0]
            if ln < 0 or at + 4 + ln > len(rec):
                raise ValueError(f"{it.name}: bad submesh name length {ln} in metamesh record")
            name = rec[at + 4:at + 4 + ln].decode("latin-1").lower()
            if name not in material_of:
                raise ValueError(f"{it.name}: submesh {name!r} has no material in the names segment")
            out[name] = (writer.parse_edit(tcm.segment_payload(it, seg)), material_of[name])
    return out


IMPORT_SOURCE_TYPE = bytes.fromhex("7936ba3ebdde7a4c8634f121f6325e33")


def source_hashes(path: Path) -> set:
    """The xxHash64 values of the source FBX that a package's import items record (a folder: of all its packages).
    Layout of the item's metadata, measured on seven Kit packages 2026-12-01: after the 8-byte
    length a u32, then the sized source path, then the hash of the FBX bytes (seed 0)."""
    paths = sorted(path.glob("*_geo.tpac")) if path.is_dir() else [path]
    out = set()
    for one in paths:
        for it in tcm.parse(one.read_bytes()).items:
            if it.type_guid != IMPORT_SOURCE_TYPE:
                continue
            start, end = tcm._metadata_span(it)
            n = struct.unpack_from("<i", it.toc, start + 12)[0]
            if 0 <= n and start + 16 + n + 8 <= end:
                out.add(bytes(it.toc[start + 16 + n:start + 24 + n]))
    return out


def nearest(a, b):
    """For each row of `a`: (index of the nearest row of `b`, its distance). In slices, so two large
    meshes do not need a table of every pair at once."""
    import numpy as np
    index = np.empty(len(a), np.int64)
    dist = np.empty(len(a), float)
    step = max(1, 2_000_000 // max(len(b), 1))
    for i in range(0, len(a), step):
        d = ((a[i:i + step, None, :] - b[None, :, :]) ** 2).sum(-1)
        index[i:i + step] = d.argmin(1)
        dist[i:i + step] = np.sqrt(d.min(1))
    return index, dist


def _quads(triangles: set) -> set:
    """The four-point sets that two of the triangles cover between them, sharing an edge."""
    by_edge: dict = {}
    for tri in triangles:
        for edge in ((tri[0], tri[1]), (tri[0], tri[2]), (tri[1], tri[2])):
            by_edge.setdefault(edge, []).append(tri)
    return {tuple(sorted(set(pair[0]) | set(pair[1]))) for pair in by_edge.values() if len(pair) == 2 and len(set(pair[0]) | set(pair[1])) == 4}


def _colour_misses(index, colours, other_places, other_colours) -> int:
    """How many records have a colour that no record of the other mesh has at the nearest position and UV.
    `index` is each record's nearest row of `other_places`; only records at the exact same position and UV
    (such as split vertices on a hard edge) share a colour set."""
    keys = [row.tobytes() for row in other_places + 0.0]                    # + 0.0 turns -0.0 into 0.0
    at: dict = {}
    for key, colour in zip(keys, other_colours.tolist()):
        at.setdefault(key, set()).add(colour)
    return sum(colour not in at[keys[k]] for k, colour in zip(index.tolist(), colours.tolist()))


def compare_submesh(eo, ek) -> tuple[list[str], dict]:
    """(what differs, the numbers) for one built submesh against the Kit's, positions paired both ways."""
    import numpy as np
    po, pk = np.asarray(eo["P"])[:, :3].astype(float), np.asarray(ek["P"])[:, :3].astype(float)
    j, forward = nearest(po, pk)
    back_index, back = nearest(pk, po)
    pos = float(max(forward.max(), back.max()))
    one_to_one = len(set(j.tolist())) == len(pk)
    verdict = []
    if pos > POSITION_LIMIT or not one_to_one:
        verdict.append(f"positions {pos:.2e} m" + ("" if one_to_one else ", not one to one"))

    wo, wk = eo["W"], ek["W"]
    wdiff, bones_differ = 0.0, 0
    for i, k in enumerate(j):
        x = {int(b): float(w) for b, w in zip(wo["b"][i], wo["w"][i]) if w > 0}
        y = {int(b): float(w) for b, w in zip(wk["b"][k], wk["w"][k]) if w > 0}
        bones_differ += int(set(x) != set(y))
        wdiff = max(wdiff, max((abs(x.get(b, 0.0) - y.get(b, 0.0)) for b in set(x) | set(y)), default=0.0))
    if bones_differ or wdiff > WEIGHT_LIMIT:
        verdict.append(f"weights ({bones_differ} bone sets, {wdiff:.3f})")

    vo, vk = eo["V"], ek["V"]
    ours_tris = sorted(tuple(sorted(int(j[p]) for p in vo["pi"][tri])) for tri in np.asarray(eo["F"]))
    kit_tris = sorted(tuple(sorted(int(p) for p in vk["pi"][tri])) for tri in np.asarray(ek["F"]))
    other_diagonal = unexplained = 0
    if one_to_one and ours_tris != kit_tris:
        only_ours, only_kit = set(ours_tris) - set(kit_tris), set(kit_tris) - set(ours_tris)
        same_quads = _quads(only_ours) & _quads(only_kit)
        other_diagonal = 2 * len(same_quads)
        unexplained = max(len(only_ours), len(only_kit)) - other_diagonal
        if unexplained > 0 or sorted(ours_tris) != sorted(kit_tris) and not other_diagonal:
            verdict.append(f"triangles join other positions ({max(unexplained, 1)} not explained by a quad diagonal)")
        else:
            verdict.append(f"quad diagonals ({other_diagonal} of {len(kit_tris)} triangles split their quad the other way)")

    a = np.c_[po[vo["pi"]], vo["uv0"]]
    b = np.c_[pk[vk["pi"]], vk["uv0"]]
    j2, d_forward = nearest(a, b)
    j3, d_back = nearest(b, a)
    uv = float(max(d_forward.max(), d_back.max()))
    if uv > POSITION_LIMIT:
        verdict.append(f"UVs {uv:.2e}")

    ours_miss, kit_miss = _colour_misses(j2, vo["c0"], b, vk["c0"]), _colour_misses(j3, vk["c0"], a, vo["c0"])
    if ours_miss or kit_miss:
        verdict.append(f"colours ({ours_miss} of {len(vo)} built records, {kit_miss} of {len(vk)} of the Kit's)")

    # Normals are not judged. A position with a hard edge has several records at one place, so each
    # built normal is held against the best of the Kit's normals at its position and UV.
    by_place: dict = {}
    for r, place in enumerate(np.round(b, 4)):
        by_place.setdefault(place.tobytes(), []).append(r)
    kn = vk["n"][:, :3].astype(float)
    on = vo["n"][:, :3].astype(float)
    best = np.array([max(float(on[r] @ kn[s]) for s in by_place.get(np.round(b[j2[r]], 4).tobytes(), [j2[r]])) for r in range(len(on))])
    return verdict, {"positions": len(po), "triangles": len(eo["F"]), "pos": pos, "uv": uv, "weight": wdiff,
                     "records": (len(vo), len(vk)), "normals": 100.0 * float((best > 0.999).mean())}


def compare_packages(ours_path: Path, kit_path: Path, log=print) -> bool:
    """True when every submesh of the two packages pairs and agrees on positions, triangles, UVs, colours and weights."""
    _, writer = _modules()
    ours, kit = _load_edits(ours_path, writer), _load_edits(kit_path, writer)
    built_from, kit_from = source_hashes(ours_path), source_hashes(kit_path)
    if not built_from or not kit_from or built_from != kit_from:
        log("  NOT COMPARABLE: the two were not made from the same FBX bytes "
            f"(source hashes {sorted(h.hex() for h in built_from)} and {sorted(h.hex() for h in kit_from)})")
        return False
    if not set(ours) & set(kit):
        log("  NOTHING COMPARED: no submesh name is in both packages")
        return False
    ok = True
    for name in sorted(set(ours) ^ set(kit)):
        log(f"  UNPAIRED  {name} (only in {'the built package' if name in ours else 'the Kit package'})")
        ok = False
    for name in sorted(set(ours) & set(kit)):
        (eo, mo), (ek, mk) = ours[name], kit[name]
        counts = [(len(eo["P"]), len(ek["P"])), (len(eo["F"]), len(ek["F"])), (len(eo["W"]), len(ek["W"]))]
        if any(x != y for x, y in counts):
            log(f"  FAIL     {name}: counts differ {counts}")
            ok = False
            continue
        if mo != mk:
            log(f"  FAIL     {name}: material differs {(mo, mk)}")
            ok = False
            continue
        verdict, n = compare_submesh(eo, ek)
        log("  %-8s %-46s positions %d triangles %d  pos %.1e uv %.1e weight %.1e  records %d/%d  normals within 2.6 deg %.0f%%"
            % ("PASS" if not verdict else "FAIL", name, n["positions"], n["triangles"], n["pos"], n["uv"], n["weight"],
               *n["records"], n["normals"]))
        if verdict:
            log(f"           {name}: " + ", ".join(verdict))
            ok = False
    return ok


def _cmd_compare(a) -> int:
    try:
        ok = compare_packages(Path(a.ours), Path(a.kit))
    except (OSError, tcm.CloneError, struct.error, ValueError, MemoryError) as exc:
        print(f"refusing: {type(exc).__name__ if not str(exc) else exc}")
        return 1
    print("compare: " + ("every submesh pairs and agrees on positions, triangles, UVs, colours and weights" if ok else "FAILED"))
    return 0 if ok else 1


def _name_suffix(text: str) -> str:
    """An argparse type: a bad suffix stops the command before Blender runs."""
    if not text:
        return text
    arrays = _modules()[0]
    try:
        arrays.with_suffix("mesh", text)
    except arrays.MeshError as e:
        raise argparse.ArgumentTypeError(str(e)) from None
    return text


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("build", help="stage a mesh package and its cache file from an FBX")
    p.add_argument("--fbx", required=True)
    p.add_argument("--out", required=True, help="a new or empty staging folder, outside any module")
    p.add_argument("--module", action="append", required=True,
                   help="module whose Assets hold the materials the mesh names; repeatable, the first names the source path")
    p.add_argument("--skeleton-tpac", default=None, help="package with the skeleton (default: Native core_game.tpac)")
    p.add_argument("--skeleton", default="human_skeleton")
    p.add_argument("--no-weld", action="store_true", help="keep the converter's vertex records as they are")
    p.add_argument("--name-suffix", default="", type=_name_suffix,
                   help="put this on every mesh name (before the LOD part), so the build can stand beside the Kit's package")
    p.add_argument("--rig-limit", type=float, default=RIG_LIMIT,
                   help="largest median distance in metres between the file's bones and the skeleton's before the file is refused")
    p.add_argument("--arrays", default=None, help="reuse an arrays.npz and skip Blender")
    p.add_argument("--timeout", type=float, default=600.0, help="seconds to wait for Blender")
    p.add_argument("--importer", choices=("new", "legacy"), default="new", help="which Blender FBX importer reads the file")
    p = sub.add_parser("compare", help="gate: a built package against the Kit's package of the same FBX")
    p.add_argument("ours")
    p.add_argument("kit")
    a = ap.parse_args(argv)
    return _cmd_build(a) if a.cmd == "build" else _cmd_compare(a)


if __name__ == "__main__":
    sys.exit(main())
