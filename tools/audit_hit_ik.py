#!/usr/bin/env python3
"""Find skeleton bones where a blow can hang the game: the v1.5.7 hit-IK loop with no exit (#1682).

A blow on a humanoid agent starts an IK chain on the struck bone (with or without a hit reaction; only a
knock-back does not). Each frame the solver at RVA 0x756B00 of the v1.5.7 client walks parents from the last
jointed bone below each depth until it meets the bone at that depth. When the start bone has no joint and an
ancestor within the chain has one, the walk begins at bone -1, whose parent is -1, and never ends: the game
freezes with no crash report. The read of the code, with addresses, is in
docs/reference/hit-ik-hang.md.

  python tools/audit_hit_ik.py [--module <module folder> ...] [--all]

For each skeleton item in the modules' packages it reports every bone that meets the condition:
  struck bone  a bone with a hit capsule (collision radius above 0)
  start bone   the struck bone, walked up past bones whose body part is none, a shoulder or an arm
               (BoneBodyPartType -1 and 4 to 7, as the code that starts the chain skips them)
  the hang     the start bone is bone1 of no constraint, and an ancestor at depth 1 to 7 is bone1 of one
               (the chain holds 8 bones)
Only an agent whose monster is IsHumanoid reaches the IK from a blow (the blow handler returns before it
otherwise), so a skeleton is judged when a humanoid monster's action set uses it. Monster and action set rows
are read from every module's ModuleData, following base_monster and base_set; a later --module wins an id.

  HANG     a skeleton a humanoid monster uses has such a bone (exit 1)
  UNREAD   a skeleton a humanoid monster uses was not found in any package, or uses a body part name the
           engine enum does not have, so its walk cannot be modelled (exit 1)
  info     a skeleton no humanoid monster uses has such a bone (listed with --all; the horse's hooves are)

Exit 1 also when no skeleton was read (a check that read nothing has not passed). Read only.

Wider than the engine on one point, on purpose: the solver's chain also stops before the bone its caller names
(0 or -1); this audit counts every ancestor, so a root bone with a joint can be reported that the engine skips.
"""
import argparse
import sys
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_rdc as rdc  # noqa: E402
import tpac_skeleton_dump as tsd  # noqa: E402

GAME_MODULES = Path(r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules")
DEFAULT_MODULES = ("Native", "SandBoxCore", "SandBox", "LOTRLOME_Armory", "TAOM_Map", "TAOM")
CHAIN = 8  # bones in the chain, start bone included (the node constructor at 0x7518D0 is called with 8)
WALKED_PAST = {"none", "shoulder_left", "shoulder_right", "arm_left", "arm_right"}
KNOWN_BODY_PARTS = WALKED_PAST | {"head", "neck", "chest", "abdomen", "legs"}


@dataclass(frozen=True)
class HangBone:
    struck: str
    start: str
    ancestor: str
    depth: int

    def __str__(self):
        via = "" if self.struck == self.start else f" (struck {self.struck})"
        return f"{self.start}{via}: no joint, ancestor {self.ancestor} at depth {self.depth} has one"


def hang_bones(names, parents, jointed, bodies):
    """The bones where a blow hangs the solver.

    names: bone names in skeleton order. parents: parent index per bone (-1 for none). jointed: names that are
    bone1 of any constraint. bodies: bone name -> (body part name, hit radius); a bone with no body counts as
    body part none."""
    found = []
    for struck, (_, radius) in bodies.items():
        if radius <= 0 or struck not in names:
            continue
        start = names.index(struck)
        while start >= 0 and (bodies.get(names[start], ("none", 0))[0] or "none") in WALKED_PAST:
            start = parents[start]
        if start < 0 or names[start] in jointed:
            continue
        ancestor, depth = parents[start], 1
        while ancestor >= 0 and depth < CHAIN:
            if names[ancestor] in jointed:
                found.append(HangBone(struck, names[start], names[ancestor], depth))
                break
            ancestor, depth = parents[ancestor], depth + 1
    return found


def unknown_body_parts(bodies):
    return sorted({part for part, _ in bodies.values() if (part or "none") not in KNOWN_BODY_PARTS})


def skeleton_tables(item):
    """(names, parents, jointed, bodies) of a skeleton item, or None when it has no definition or user data."""
    segs = {rdc.segment_type(item, s): s for s in item.segments}
    definition, userdata = segs.get(tsd.SKELDEF_TYPE_GUID), segs.get(tsd.SKELUSR_TYPE_GUID)
    if definition is None or userdata is None:
        return None
    bones = tsd.parse_skeleton_definition(tcm.segment_payload(item, definition))["bones"]
    ud = tsd.parse_skeleton_userdata(tcm.segment_payload(item, userdata))
    return ([b["name"] for b in bones], [b["parent_idx"] for b in bones], {c["bone1"] for c in ud["constraints"]},
            {b["bone_name"]: (b["body_type"], b["collision_radius"]) for b in ud["bodies"]})


def package_hang_bones(raw: bytes, skeleton: str):
    """The hang bones of the named skeleton in a package's bytes, read as the audit reads an installed one: for a
    tool that writes hit capsules or joints, run on the bytes it is about to write."""
    items = [it for it in tcm.parse(raw).items if it.type_guid == tsd.SKELETON_TYPE_GUID and it.name == skeleton]
    if len(items) != 1:
        raise ValueError(f"expected one skeleton item named {skeleton!r}, found {len(items)}")
    tables = skeleton_tables(items[0])
    if tables is None:
        raise ValueError(f"skeleton {skeleton!r} has no definition or user data segment")
    return hang_bones(*tables)


def read_skeletons(module: Path, problems: list):
    """Yield (skeleton name, package path, names, parents, jointed, bodies) for every skeleton item."""
    for sub in ("Assets", "AssetPackages"):
        root = module / sub
        if not root.is_dir():
            continue
        for path in sorted(root.rglob("*.tpac")):
            try:  # the table of contents first: a package with no skeleton item is not read whole
                if not any(it.type_guid == tsd.SKELETON_TYPE_GUID for it in rdc.read_toc(path).items):
                    continue
                pkg = tcm.parse(path.read_bytes())
            except OSError as exc:
                problems.append(f"{path}: not read ({exc.strerror})")
                continue
            except Exception as exc:  # a package the container reader refuses: name it, do not stop the sweep
                problems.append(f"{path}: not parsed ({type(exc).__name__})")
                continue
            for item in pkg.items:
                if item.type_guid != tsd.SKELETON_TYPE_GUID:
                    continue
                try:
                    tables = skeleton_tables(item)
                except Exception as exc:
                    problems.append(f"{path} {item.name}: skeleton not parsed ({type(exc).__name__})")
                    continue
                if tables is not None:
                    yield (item.name, path, *tables)


def humanoid_skeletons(modules, problems):
    """Skeleton name -> humanoid monster ids whose action set (or female action set) uses it."""
    monsters, sets = {}, {}
    for module in modules:
        data_dir = module / "ModuleData"
        if not data_dir.is_dir():
            continue
        for path in sorted(data_dir.rglob("*.xml")):
            try:
                text = path.read_bytes().decode("utf-8-sig", errors="replace")
            except OSError:
                continue
            if "<Monster" not in text and "<action_set" not in text:
                continue
            try:
                root = ET.fromstring(text)
            except ET.ParseError as exc:
                problems.append(f"{path}: XML not parsed ({exc})")
                continue
            for m in root.iter("Monster"):
                flags = m.find("Flags")
                monsters[m.get("id")] = {
                    "base": m.get("base_monster"),
                    "sets": [m.get(k) for k in ("action_set", "female_action_set") if m.get(k)],
                    "humanoid": None if flags is None else flags.get("IsHumanoid"),
                }
            for s in root.iter("action_set"):
                sets[s.get("id")] = (s.get("skeleton"), s.get("base_set"))

    def inherited(mid, field, seen=()):
        row = monsters.get(mid)
        if row is None or mid in seen:
            return None
        if row[field]:
            return row[field]
        return inherited(row["base"], field, seen + (mid,)) if row["base"] else None

    def skeleton(aset, seen=()):
        row = sets.get(aset)
        if row is None or aset in seen:
            return None
        return row[0] or (skeleton(row[1], seen + (aset,)) if row[1] else None)

    out = {}
    for mid in monsters:
        if (inherited(mid, "humanoid") or "").lower() != "true":
            continue
        for aset in inherited(mid, "sets") or []:
            name = skeleton(aset)
            if name:
                out.setdefault(name, set()).add(mid)
    return out


def audit(modules, show_all=False, out=print):
    problems = []
    humanoid = humanoid_skeletons(modules, problems)
    seen, failed = set(), False
    for module in modules:
        for name, path, names, parents, jointed, bodies in read_skeletons(module, problems):
            seen.add(name)
            users = humanoid.get(name)
            label = f"{module.name}/{path.relative_to(module).as_posix()} {name}"
            unknown = unknown_body_parts(bodies)
            if users and unknown:
                failed = True
                out(f"UNREAD {label}: body part names the engine enum does not have: {', '.join(unknown)}")
                continue
            hangs = hang_bones(names, parents, jointed, bodies)
            if not hangs:
                continue
            if users:
                failed = True
                out(f"HANG   {label}, used by {len(users)} humanoid monsters ({', '.join(sorted(users)[:5])})")
            elif show_all:
                out(f"info   {label}, used by no humanoid monster")
            else:
                continue
            for h in hangs:
                out(f"         {h}")
    for name in sorted(set(humanoid) - seen):
        failed = True
        out(f"UNREAD {name}: a humanoid monster uses it, and no package in these modules holds it")
    for p in problems:
        out(f"note   {p}")
    if not seen:
        out("FAIL: no skeleton was read")
        return 1
    out(f"{len(seen)} skeletons read, {len(humanoid)} used by humanoid monsters")
    return 1 if failed else 0


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    p.add_argument("--module", action="append", type=Path,
                   help="module folder (repeatable; later wins an id); default: the six game modules TAOM loads")
    p.add_argument("--all", action="store_true", help="also list skeletons no humanoid monster uses")
    a = p.parse_args(argv)
    modules = a.module or [GAME_MODULES / m for m in DEFAULT_MODULES]
    missing = [m for m in modules if not m.is_dir()]
    if missing:
        print("ERROR: no module folder: " + ", ".join(str(m) for m in missing))
        return 1
    return audit(modules, a.all)


if __name__ == "__main__":
    sys.exit(main())
