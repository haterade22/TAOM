#!/usr/bin/env python3
"""
Offline Bannerlord .sav metadata inspector — stdlib only, no game required.

Format (verified against the decompiled v1.4.6 engine):
  MetaData.Serialize (TaleWorlds.SaveSystem/MetaData.cs:46-52): [int32 LE length N]
  [N bytes UTF-8 JSON] with the key/value dict under a "List" property (line 11).
  FileDriver.Save (FileDriver.cs:32-39) then appends a RAW deflate stream
  (System.IO.Compression.DeflateStream, RFC1951 — no zlib header) wrapping
  GameData.Write (GameData.cs:106-135), little-endian BinaryWriter, in order:
    Header(len+bytes), ObjectData(count, then len+bytes each),
    ContainerData(count, then len+bytes each), Strings(len+bytes).
  Pre-v1.1.0 saves use a legacy uncompressed layout (FileDriver.Load) — unsupported here.

--types prints what fills the save: for each saved type the count, the megabytes (1 MB = 1,000,000 bytes) and the share of the object and
container bytes. The header holds one entry for each object and container, in the order of the data blocks (SaveContext.WriteHeaders,
v1.5.7). The table is checked against the file's own totals: the counts in the header, the sizes the engine wrote into the metadata
(SavePredictedSizes) and the end of the data. Type names come from tools/data/save_type_names.json (engine) and from the
SaveableTypeDefiner classes under Main/Features (TAOM); an unknown id prints as its number.

Usage:
  python tools/inspect_sav.py <path.sav> [--verify] [--types] [--rows N]
  python tools/inspect_sav.py --write-names <out.json> <decompiled *TypeDefiner.cs> ...   (writes the engine names after a game update)
Exit codes: 0 ok, 1 unreadable metadata or a type table that differs from the file's own totals, 2 data-region verification failed.
"""
import argparse, collections, datetime, json, re, struct, sys, zlib
from pathlib import Path

TAOM_MARKERS = ("TAOM", "LOTRLOME")
ROOT = Path(__file__).resolve().parent.parent
ENGINE_NAMES = ROOT / "tools" / "data" / "save_type_names.json"
PINNED_VERSION = ROOT / ".claude" / "pinned-game-version.txt"
CONTAINER_KINDS = {1: "List", 2: "Dictionary", 3: "Array", 4: "Queue", 5: "MBList", 6: "MBReadOnlyList"}  # TaleWorlds.SaveSystem.ContainerType
OBJECT_ENTRY, CONTAINER_ENTRY, CONFIG_ENTRY = 8, 9, 7  # SaveEntryExtension

TypeRow = collections.namedtuple("TypeRow", "type_id count elements size")
TypeTable = collections.namedtuple("TypeTable", "objects containers sizes problems")


def fmt_creation_time(val):  # DateTime string OR .NET ticks (Core/MetaDataExtensions.cs:14-21)
    try:
        ticks = int(val)
        return (datetime.datetime(1, 1, 1) + datetime.timedelta(microseconds=ticks / 10)).strftime("%Y-%m-%d %H:%M:%S")
    except (ValueError, OverflowError):
        return val


def read_metadata(data):
    (n,) = struct.unpack_from("<i", data, 0)
    if n <= 0 or 4 + n > len(data):
        raise ValueError(f"metadata length {n} out of range (file is {len(data)} bytes)")
    meta = json.loads(data[4:4 + n].decode("utf-8"))
    return meta.get("List", meta), 4 + n


def verify_gamedata(data, off, app_version):
    m = re.match(r"[a-z]?(\d+)\.(\d+)", app_version)  # e.g. "v1.2.10.55531" / "e1.0.x"
    if m and (int(m.group(1)), int(m.group(2))) < (1, 1):
        return f"legacy pre-v1.1.0 save — data region present ({len(data) - off} bytes), integrity check unsupported", 0
    d = zlib.decompressobj(-15)
    try:
        raw = d.decompress(data[off:])
    except zlib.error as e:
        return f"CORRUPT: deflate error in data region starting at file offset {off}: {e}", 2
    if not d.eof:
        return f"TRUNCATED: deflate stream incomplete ({len(data) - off} compressed bytes from offset {off})", 2
    pos, sizes = 0, []
    try:
        for section, counted in (("Header", False), ("ObjectData", True), ("ContainerData", True), ("Strings", False)):
            count = 1
            if counted:
                (count,) = struct.unpack_from("<i", raw, pos)
                pos += 4
                if count < 0:
                    return f"CORRUPT: {section} block count {count} at decompressed offset {pos - 4} is negative", 2
            total = 0
            for i in range(count):
                (n,) = struct.unpack_from("<i", raw, pos)
                pos += 4
                if n < 0 or pos + n > len(raw):
                    return f"CORRUPT: {section}[{i}] length {n} at decompressed offset {pos - 4} exceeds region ({len(raw)} bytes)", 2
                pos += n
                total += n
            sizes.append(f"{section}={total}b" + (f"({count} blocks)" if counted else ""))
    except struct.error:
        return f"CORRUPT: unexpected end of decompressed data at offset {pos} ({len(raw)} bytes total)", 2
    trailing = (len(raw) - pos) + len(d.unused_data)
    tail = f", {trailing} unexpected trailing byte(s)" if trailing else ""
    return f"OK: {len(data) - off} compressed -> {len(raw)} bytes; " + ", ".join(sizes) + tail, 2 if trailing else 0


def definer_names(source):
    """{save id: type name} of one SaveableTypeDefiner class, from its C# source: the base id plus each local id."""
    source = re.sub(r"//[^\n]*", "", source)
    base = re.search(r":\s*base\(\s*(\w+)\s*\)", source)
    if base is None:
        return {}
    number = base.group(1)
    if not number[0].isdigit():
        constant = re.search(r"\b" + number + r"\s*=\s*([\d_]+)", source)
        if constant is None:
            return {}
        number = constant.group(1)
    found = re.findall(r"\bAdd\w*Definition\w*\(\s*typeof\(([^)]+)\)\s*,\s*(\d+)", source)
    return {int(number.replace("_", "")) + int(local): re.sub(r"<[\s,]*>", "", name) for name, local in found}


def engine_type_names():
    return {int(k): v for k, v in json.loads(ENGINE_NAMES.read_text(encoding="utf-8"))["types"].items()}


def taom_type_names():
    names = {}
    for path in (ROOT / "Main" / "Features").rglob("*Definer.cs"):
        names.update(definer_names(path.read_text(encoding="utf-8-sig")))
    return names


def read_save_id(data, pos):
    """One SaveId at pos as text ("330188", "10040<10039>", "Dictionary<30009,30001>"), and the position after it."""
    kind = data[pos]
    pos += 1
    if kind == 0:
        return str(struct.unpack_from("<i", data, pos)[0]), pos + 4
    if kind == 1:
        name, pos = read_save_id(data, pos)
        count = data[pos]
    elif kind == 2:
        name = CONTAINER_KINDS.get(data[pos], f"Container{data[pos]}")
        count = 2 if data[pos] == 2 else 1
    else:
        raise ValueError(f"unknown save id kind {kind}")
    pos += 1
    arguments = []
    for _ in range(count):
        argument, pos = read_save_id(data, pos)
        arguments.append(argument)
    return f"{name}<{','.join(arguments)}>", pos


def read_types(raw):
    """The objects and containers of a decompressed save, grouped by type. Raises struct.error, IndexError or ValueError on a broken file."""
    pos = 0

    def number():
        nonlocal pos
        (value,) = struct.unpack_from("<i", raw, pos)
        pos += 4
        return value

    def block():
        nonlocal pos
        size = number()
        if size < 0 or pos + size > len(raw):
            raise ValueError(f"a block of {size} bytes at {pos} is outside the data ({len(raw)} bytes)")
        pos += size
        return size

    def section(name):
        count = number()
        if count < 0:
            raise ValueError(f"{name} section count {count} is negative")
        return [block() for _ in range(count)]

    header_size = block()
    header = raw[pos - header_size:pos]
    object_sizes = section("ObjectData")
    container_sizes = section("ContainerData")
    sizes = {"h": header_size, "obj": sum(object_sizes), "ctr": sum(container_sizes), "str": block()}
    problems = [] if pos == len(raw) else [f"{len(raw) - pos} byte(s) after the last section"]

    (folders,) = struct.unpack_from("<i", header, 0)
    if folders < 0:
        raise ValueError(f"header folder count {folders} is negative")
    at = 8 + 10 * folders  # past the folder table (10 bytes each) and the entry count
    groups = {OBJECT_ENTRY: {}, CONTAINER_ENTRY: {}}
    for index, size in enumerate(object_sizes + container_sizes):
        wanted = OBJECT_ENTRY if index < len(object_sizes) else CONTAINER_ENTRY
        if header[at + 6] != wanted:
            raise ValueError(f"header entry {index} is of kind {header[at + 6]}, not {wanted}")
        (entry_len,) = struct.unpack_from("<h", header, at + 7)
        if entry_len < 0:
            raise ValueError(f"header entry {index} length {entry_len} is negative")
        if at + 9 + entry_len > len(header):
            raise ValueError(f"header entry {index} length {entry_len} exceeds header ({len(header)} bytes)")
        name, id_end = read_save_id(header, at + 9)
        if id_end > at + 9 + entry_len:
            raise ValueError(f"header entry {index} length {entry_len} is shorter than its save id")
        at += 9 + entry_len
        row = groups[wanted].setdefault(name, [0, 0, 0])
        row[0] += 1
        row[2] += size
        if wanted == CONTAINER_ENTRY:
            if entry_len < 4:
                raise ValueError(f"container header entry {index} length {entry_len} is too short")
            row[1] += struct.unpack_from("<i", header, at - 4)[0]
    if header[at + 6] != CONFIG_ENTRY:
        raise ValueError(f"the last header entry is of kind {header[at + 6]}, not {CONFIG_ENTRY}")
    (config_len,) = struct.unpack_from("<h", header, at + 7)
    if config_len < 0:
        raise ValueError(f"config header entry length {config_len} is negative")
    said_objects, _, said_containers = struct.unpack_from("<iii", header, at + 9)

    tables = []
    for label, kind, said, key in (("objects", OBJECT_ENTRY, said_objects, "obj"), ("containers", CONTAINER_ENTRY, said_containers, "ctr")):
        rows = [TypeRow(name, *values) for name, values in sorted(groups[kind].items(), key=lambda item: -item[1][2])]
        tables.append(rows)
        if sum(row.count for row in rows) != said:
            problems.append(f"the table has {sum(row.count for row in rows)} {label}, the header says {said} {label}")
        if sum(row.size for row in rows) != sizes[key]:
            problems.append(f"the table has {sum(row.size for row in rows)} bytes of {label}, the file has {sizes[key]}")
    return TypeTable(tables[0], tables[1], sizes, problems)


def print_types(data, off, meta, limit):
    """Prints the type table. 0 when it agrees with every total the file holds, else 1."""
    inflate = zlib.decompressobj(-15)
    try:
        raw = inflate.decompress(data[off:])
        if not inflate.eof:
            raise ValueError("the compressed data ends too early")
        if inflate.unused_data:
            raise ValueError(f"{len(inflate.unused_data)} byte(s) after the compressed stream")
        table = read_types(raw)
    except (zlib.error, struct.error, IndexError, ValueError) as error:
        print(f"\nCheck: FAILED: {error}")
        return 1

    recorded = dict(re.findall(r"(\w+)=(\d+)", meta.get("SavePredictedSizes", "")))
    problems = table.problems + [f"the engine recorded {key}={recorded[key]}, the file has {key}={size}"
                                 for key, size in table.sizes.items() if key in recorded and int(recorded[key]) != size]
    names = {**engine_type_names(), **taom_type_names()}
    share = max(1, table.sizes["obj"] + table.sizes["ctr"]) / 100

    def line(count, elements, size, label):
        print(f"{count:>9}{elements}{size / 1e6:>10.2f}{size / share:>7.1f}%  {label}")

    print(f"\nData: {len(raw) / 1e6:.2f} MB (header {table.sizes['h'] / 1e6:.2f}, objects {table.sizes['obj'] / 1e6:.2f}, "
          f"containers {table.sizes['ctr'] / 1e6:.2f}, strings {table.sizes['str'] / 1e6:.2f})")
    for title, rows in (("objects", table.objects), ("containers", table.containers)):
        def elements(group):
            return f"{sum(row.elements for row in group):>12}" if title == "containers" else ""

        print(f"\n{sum(row.count for row in rows)} {title}, {len(rows)} types")
        print(f"{'count':>9}{'elements' if title == 'containers' else '':>{12 if title == 'containers' else 0}}{'MB':>10}{'share':>8}  type")
        for row in rows[:limit]:
            line(row.count, elements([row]), row.size, re.sub(r"\d+", lambda m: names.get(int(m.group()), m.group()), row.type_id))
        rest = rows[limit:]
        if rest:
            line(sum(row.count for row in rest), elements(rest), sum(row.size for row in rest), f"({len(rest)} smaller types)")
    against = "header counts, end of the data" + (", sizes the engine recorded" if recorded else "")
    print("\nCheck: " + ("FAILED: " + "; ".join(problems) if problems else f"OK: the sums equal the file's own totals ({against})"))
    return 1 if problems else 0


def write_names(out_path, paths):
    names = {}
    for path in paths:
        names.update(definer_names(Path(path).read_text(encoding="utf-8-sig")))
    if not names:
        print("ERROR: found no saveable type names in the given file(s)")
        return 1
    version = PINNED_VERSION.read_text(encoding="utf-8-sig").strip()
    if not version:
        print(f"ERROR: {PINNED_VERSION} is empty")
        return 1
    out = Path(out_path)
    text = json.dumps({"source": f"python tools/inspect_sav.py --write-names, over SaveableTypeDefiner classes that taom-src decompiled ({version})",
                       "types": {str(k): names[k] for k in sorted(names)}}, indent=1)
    out.write_bytes((text + "\n").encode("utf-8"))
    print(f"{len(names)} names -> {out}")
    return 0


def main(argv=None):
    p = argparse.ArgumentParser(description="Inspect Bannerlord .sav metadata offline")
    p.add_argument("paths", nargs="*", metavar="PATH")
    p.add_argument("--verify", action="store_true", help="walk the deflated GameData region")
    p.add_argument("--types", action="store_true", help="what fills the save: count, MB and share of each saved type")
    p.add_argument("--rows", type=int, default=25, help="rows of each --types table (default 25)")
    p.add_argument("--write-names", metavar="OUT", help="write the engine type names from decompiled definers into OUT")
    args = p.parse_args(argv)
    if args.rows < 1:
        p.error("--rows must be at least 1")
    if args.write_names:
        if not args.paths:
            p.error("at least one definer .cs file is needed with --write-names")
        return write_names(args.write_names, args.paths)
    if len(args.paths) != 1:
        p.error("the path of one .sav file is needed")
    data = Path(args.paths[0]).read_bytes()
    try:
        meta, data_off = read_metadata(data)
    except Exception as e:
        print(f"ERROR: unreadable metadata: {e}")
        return 1
    for key in ("ApplicationVersion", "CharacterName", "MainHeroLevel", "DayLong", "TAOM_Build", "TAOM_WarState"):
        if key in meta:
            print(f"{key:20} {meta[key]}")
    if "CreationTime" in meta:
        print(f"{'CreationTime':20} {fmt_creation_time(meta['CreationTime'])}")
    modules = meta.get("Modules", "")
    print(f"\nModules ({len(modules.split(';')) if modules else 0}):")
    for mod in filter(None, modules.split(";")):
        mark = "*" if any(t in mod.upper() for t in TAOM_MARKERS) else " "
        print(f"  {mark} {mod:40} {meta.get('Module_' + mod, '?')}")
    if args.verify:
        verdict, code = verify_gamedata(data, data_off, meta.get("ApplicationVersion", ""))
        print(f"\nData region: {verdict}")
        if code:
            return code
    return print_types(data, data_off, meta, args.rows) if args.types else 0


if __name__ == "__main__":
    sys.exit(main())
