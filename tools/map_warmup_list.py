#!/usr/bin/env python3
"""Makes Main/_Module/ModuleData/map_warmup.txt, the list of methods the map warm-up compiles (#1714).

The .NET runtime compiles a method at its first call. On the campaign map that cost 1,023 ms on the main thread
between the first map frame and 0.6 s after the first daily tick of a recorded run, in frames of up to 172 ms.
Client/Features/MapWarmup calls RuntimeHelpers.PrepareMethod for each line of this list behind the loading window.
The feature page, docs/features/map-warmup.md, has the design; this file makes the list.

A line is `assembly<TAB>type<TAB>method<TAB>ms`, largest first. `ms` is the compile time of the first recording.

    extract RUN_DIR OUT.pickle PID      events.etl of a recorded run (Windows only, 4 GB takes minutes) to a pickle
    make --recording A.pickle RUN_A --recording B.pickle RUN_B --out FILE
                                        the list from two recordings, each a pickle and its run folder (rgl_log_*.txt)
    refilter --out FILE                 the list through the IL filter again, with no recording: after an engine or
                                        TAOM change this drops the names that no longer qualify

A name is kept when ALL of these hold (each is a function below with a test in tools/tests/test_map_warmup_list.py):
  it was compiled on the main thread on the map in both recordings;
  it is a plain method: not Harmony's dynamicClass, not a generic instantiation, not a static constructor;
  it is not a mission type (TaleWorlds.MountAndBlade.*, which the map does not use; the GauntletUI and View types stay);
  the IL filter (tools/map_warmup_il_scan.cs) finds it in an assembly, not generic, with no unallowed hit on its own
  type (explicit static constructor everywhere, any initialiser in TAOM.dll or TAOM.Client.dll) or on any static field
  accessed directly or through a <= 32-byte callee one level deep (constructed generics checked by generic definition;
  compiler closure classes are exempt), because PrepareMethod can run that initialiser before the game is ready for it
  (docs/reviews/lessons/harmony-il.md). Audited safe types may be listed in `map_warmup_allow.txt` beside the list
  (`type<TAB>reason` per line).

Exit: 0 written, 2 bad input or the filter failed.
"""
import argparse
import bisect
import collections
import datetime
import os
import pickle
import re
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _gamedir import ensure_exists, game_dir  # noqa: E402

REPO = Path(__file__).resolve().parent.parent
DEFAULT_GAME = r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord"
DEFAULT_TAOM_DIR = REPO / "TAOM.Tests" / "bin" / "Debug" / "net472"
SCAN_SCRIPT = Path(__file__).resolve().parent / "map_warmup_il_scan.ps1"
ALLOW_FILE = "map_warmup_allow.txt"
TAOM_ASSEMBLIES = frozenset({"taom", "taom.client"})

# The first map frame is not in the recordings; the first daily tick is, and the map's first frames come about
# this long before it (the debate that chose this design measured it: E:/TAOM_Simulations/map-2026-12-03/verdict.json).
LEAD_SECONDS = 12.0

HEADER = (
    "# Methods the map warm-up compiles behind the loading window, largest first (#1714).\n"
    "# assembly<TAB>type<TAB>method<TAB>ms. Made by tools/map_warmup_list.py; an empty file turns the warm-up off.\n"
)


def split_name(full):
    """'Ns.Type+Nested.Method' to ('Ns.Type+Nested', 'Method'); a lambda's name '<M>b__2' and '.ctor' keep their dot."""
    if full.endswith("..ctor"):
        return full[:-6], ".ctor"
    i = full.rfind(".")
    lt = full.rfind(".<")
    if lt > 0 and full.find("b__", lt) > 0:
        i = lt
    return full[:i], full[i + 1:]


def is_plain(full):
    """Not a method Harmony generated and not a generic instantiation (those need type arguments to prepare)."""
    return not full.startswith("dynamicClass") and "`" not in full and "[" not in full


def is_map_code(full):
    """Not a static constructor, not a lambda inside one (`<.cctor>b__85_0`), and not mission code: PrepareMethod runs a
    static constructor, and such a lambda is called only from one."""
    type_name, method = split_name(full)
    if "cctor" in method:
        return False
    if type_name.startswith("TaleWorlds.MountAndBlade.") and "GauntletUI" not in type_name and "View" not in type_name:
        return False
    return True


def hh_mm_ss(text):
    return [(int(m[0]), int(m[1]), int(m[2]), int(m[3])) for m in re.findall(r"\[(\d\d):(\d\d):(\d\d)\.(\d\d\d)\] Before Daily", text)]


def compile_ms(recording, log_text, lead=LEAD_SECONDS):
    """{method name: ms compiled on the main thread} from `lead` seconds before the first daily tick to the last one.

    A compile is the span from MethodJittingStarted to MethodLoadVerbose of one method id on one thread; the main
    thread is the one with the most compiles. The daily ticks come from the game's rgl log ("Before Daily"), whose
    clock is local time and has no date, so the first one takes the date of the first Present of the recording.
    """
    marks = hh_mm_ss(log_text)
    if not marks:
        raise ValueError("no 'Before Daily' line in the rgl log: the run did not reach a daily tick")
    if not recording["jit"]:
        raise ValueError("recording has no JIT compile events")
    if not recording["present"]:
        raise ValueError("recording has no Present events")
    started = collections.defaultdict(list)
    for t, tid, method_id, _il in recording["jitstart"]:
        started[(tid, method_id)].append(t)
    main = collections.Counter(x[1] for x in recording["jit"]).most_common(1)[0][0]
    start = datetime.datetime.fromtimestamp(recording["present"][0][0])
    day = start.replace(hour=0, minute=0, second=0, microsecond=0)
    first = day + datetime.timedelta(hours=marks[0][0], minutes=marks[0][1], seconds=marks[0][2], milliseconds=marks[0][3])
    if first < start:
        first += datetime.timedelta(days=1)
    last = first.replace(hour=0, minute=0, second=0, microsecond=0) + datetime.timedelta(
        hours=marks[-1][0], minutes=marks[-1][1], seconds=marks[-1][2], milliseconds=marks[-1][3]
    )
    if last < first:
        last += datetime.timedelta(days=1)
    lo, hi = first.timestamp() - lead, last.timestamp()
    out = {}
    for (t, tid, _start, _size, name), method_id in zip(recording["jit"], recording["mid"]):
        if tid != main or not lo < t < hi:
            continue
        starts = started.get((tid, method_id))
        if not starts:
            continue
        i = bisect.bisect_right(starts, t) - 1
        if i >= 0:
            out[name] = out.get(name, 0.0) + (t - starts[i]) * 1000
    return out


def candidates(first, second):
    """[(ms, name)] largest first: names compiled in both recordings that pass is_plain and is_map_code, with the first one's ms."""
    rows = [(ms, n) for n, ms in first.items() if n in second and is_plain(n) and is_map_code(n)]
    rows.sort(key=lambda r: (-r[0], r[1]))
    return rows


def allow_path(list_path):
    """The allow list sits beside the warm-up list."""
    return Path(list_path).parent / ALLOW_FILE


def read_allow_list(path):
    """Set of type names from `map_warmup_allow.txt`: `type<TAB>reason` per line; missing file means empty."""
    p = Path(path)
    if not p.exists():
        return set()
    allowed = set()
    for lineno, raw in enumerate(p.read_text(encoding="utf-8").splitlines(), 1):
        if not raw.strip() or raw.startswith("#"):
            continue
        parts = raw.split("\t", 1)
        if len(parts) < 2 or not parts[0].strip() or not parts[1].strip():
            raise ValueError(f"{p}:{lineno}: expected '<type><TAB><reason>', got {raw!r}")
        allowed.add(parts[0].strip())
    return allowed


def _is_compiler_generated(type_name):
    return "<>c" in type_name or "<>O" in type_name or "<PrivateImpl" in type_name


def _row_hits(type_name, hits_str, own_cctor, assembly_name):
    hits = []
    seen = set()
    for item in hits_str.split(","):
        if not item:
            continue
        hit_type, _, kind_str = item.rpartition(":")
        kind = int(kind_str) if kind_str.lstrip("-").isdigit() else -1
        if hit_type not in seen:
            seen.add(hit_type)
            hits.append((hit_type, kind))
    if not _is_compiler_generated(type_name) and type_name not in seen:
        if own_cctor == "2" or (own_cctor == "1" and assembly_name.lower() in TAOM_ASSEMBLIES):
            hits.append((type_name, int(own_cctor)))
    return hits


def _unallowed_hits(hits, allowed):
    return [hit_type for hit_type, kind in hits if kind == -1 or hit_type not in allowed]


def keep_scanned(scan_lines, allowed=()):
    """[(assembly, type, method, ms)] from the filter's output lines, largest first: the rows the filter found and cleared."""
    allowed_set = set(allowed)
    kept = []
    for line in scan_lines:
        c = line.rstrip("\r\n").split("\t")
        if len(c) < 7:
            continue
        type_name, method, status, hits, ms, own_cctor, assembly = c[:7]
        if not status.startswith("OK"):
            continue
        asm_name = assembly[:-4] if assembly.lower().endswith(".dll") else assembly
        if not _unallowed_hits(_row_hits(type_name, hits, own_cctor, asm_name), allowed_set):
            kept.append((asm_name, type_name, method, float(ms)))
    kept.sort(key=lambda r: (-r[3], r[1], r[2]))
    return kept


def dropped_types(scan_lines, allowed=()):
    """[(type_name, method_count, total_ms)] for types that dropped OK rows, largest ms first."""
    allowed_set = set(allowed)
    counts = collections.Counter()
    totals = collections.defaultdict(float)
    for line in scan_lines:
        c = line.rstrip("\r\n").split("\t")
        if len(c) < 7:
            continue
        type_name, _method, status, hits, ms, own_cctor, assembly = c[:7]
        if not status.startswith("OK"):
            continue
        asm_name = assembly[:-4] if assembly.lower().endswith(".dll") else assembly
        bad = _unallowed_hits(_row_hits(type_name, hits, own_cctor, asm_name), allowed_set)
        ms_val = float(ms)
        for hit_type in bad:
            counts[hit_type] += 1
            totals[hit_type] += ms_val
    rows = [(t, counts[t], totals[t]) for t in counts]
    rows.sort(key=lambda r: (-r[2], -r[1], r[0]))
    return rows


def format_list(rows):
    return HEADER + "".join(f"{a}\t{t}\t{m}\t{ms:.2f}\n" for a, t, m, ms in rows)


def read_list(path):
    """[(assembly, type, method, ms)] of an existing list; blank lines and '#' lines are skipped."""
    p = Path(path)
    rows = []
    for lineno, line in enumerate(p.read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip() or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 4:
            raise ValueError(f"{p}:{lineno}: expected 4 tab-separated fields, got {len(parts)}")
        a, t, m, ms = parts
        try:
            ms_val = float(ms)
        except ValueError as exc:
            raise ValueError(f"{p}:{lineno}: invalid ms value {ms!r}") from exc
        rows.append((a, t, m, ms_val))
    return rows


def run_scan(rows, game, taom_dir, scratch):
    """Writes the candidate file, runs the PowerShell filter, returns its output lines."""
    cand, out = Path(scratch) / "candidates.tsv", Path(scratch) / "scan.tsv"
    with open(cand, "w", encoding="utf-8", newline="\n") as f:
        for t, m, ms in rows:
            f.write(f"{t}\t{m}\t{ms:.4f}\n")
    cmd = ["pwsh", "-NoProfile", "-File", str(SCAN_SCRIPT), "-List", str(cand), "-Out", str(out), "-GameDir", game, "-TaomDir", str(taom_dir)]
    done = subprocess.run(cmd, capture_output=True, text=True)
    if done.returncode != 0 or not out.exists():
        raise RuntimeError("the IL filter failed (exit %s): %s" % (done.returncode, (done.stderr or done.stdout).strip()[-600:]))
    return out.read_text(encoding="utf-8").splitlines()


def load_recording(pickle_path, run_dir):
    with open(pickle_path, "rb") as f:
        recording = pickle.load(f)
    logs = sorted(Path(run_dir).glob("rgl_log_*.txt"))
    if not logs:
        raise FileNotFoundError(f"no rgl_log_*.txt in {run_dir}")
    return compile_ms(recording, logs[0].read_text(encoding="utf-8", errors="replace"))


def read_utf16z(data, offset):
    """Reads a NUL-terminated UTF-16LE string from `data` at `offset`, returning (text, next_offset).

    Raises ValueError if the payload ends before the NUL terminator.
    """
    end = offset
    limit = len(data) - 1
    while end < limit:
        if data[end] == 0 and data[end + 1] == 0:
            return data[offset:end].decode("utf-16le", "replace"), end + 2
        end += 2
    raise ValueError(f"unterminated UTF-16 string at offset {offset} in {len(data)}-byte payload")


def parse_method_load(data):
    """(method_id, start, size, full_name) from a MethodLoadVerbose user-data payload; raises ValueError if broken."""
    if len(data) < 36:
        raise ValueError(f"MethodLoadVerbose payload too short ({len(data)} bytes)")
    method_id = struct.unpack_from("<Q", data, 0)[0]
    start, size = struct.unpack_from("<QI", data, 16)
    ns, offset = read_utf16z(data, 36)
    me, _ = read_utf16z(data, offset)
    return method_id, start, size, ns + "." + me


def extract_recording(run_dir, out_path, pid):
    """events.etl of a run to the pickle `make` reads, for one process. Reads advapi32 OpenTrace and ProcessTrace through
    ctypes in one thread; keeps the DXGI Present times and the CLR compile events (MethodJittingStarted 145,
    MethodLoadVerbose 143). Ported from the debate's etl_extract.py without its allocation and GC events. Not run against a
    real trace since the port: the 4 GB recordings were read once, by the original, and `make` reads that pickle's shape."""
    import ctypes
    import time
    import uuid

    advapi = ctypes.WinDLL("advapi32", use_last_error=True)
    clr = uuid.UUID("e13c0d23-ccbc-4e12-931b-d9cc2eee27e4").bytes_le
    dxgi = uuid.UUID("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9").bytes_le
    buf = ctypes.create_string_buffer(448)
    name = ctypes.create_unicode_buffer(os.path.join(run_dir, "events.etl"))
    struct.pack_into("<Q", buf, 0, ctypes.addressof(name))
    struct.pack_into("<I", buf, 28, 0x10000000)  # PROCESS_TRACE_MODE_EVENT_RECORD
    present, jit, jitstart, mid = [], [], [], []
    broken = []
    string_at = ctypes.string_at
    unpack = struct.Struct("<HHHHIIq16sHBBBBHQ").unpack

    def on_event(p):
        _, _, _, _, tid, event_pid, ts, prov, eid, ver, _, _, op, _, _ = unpack(string_at(p, 56))
        if event_pid != pid:
            return
        t = ts / 1e7 - 11644473600
        if prov == clr:
            if eid == 145:
                (ud,) = struct.unpack("<Q", string_at(p + 96, 8))
                jitstart.append((t, tid, struct.unpack("<Q", string_at(ud, 8))[0], struct.unpack("<I", string_at(ud + 20, 4))[0]))
            elif eid == 143:
                (ln,) = struct.unpack("<H", string_at(p + 86, 2))
                (ud,) = struct.unpack("<Q", string_at(p + 96, 8))
                try:
                    method_id, start, size, full_name = parse_method_load(string_at(ud, ln))
                except ValueError as exc:
                    broken.append(str(exc))
                    return
                jit.append((t, tid, start, size, full_name))
                mid.append(method_id)
        elif prov == dxgi and eid == 42 and op == 1:
            present.append((t, tid))

    callback = ctypes.WINFUNCTYPE(None, ctypes.c_void_p)(on_event)
    struct.pack_into("<Q", buf, 424, ctypes.cast(callback, ctypes.c_void_p).value)
    advapi.OpenTraceW.restype = ctypes.c_uint64
    advapi.OpenTraceW.argtypes = [ctypes.c_void_p]
    advapi.ProcessTrace.restype = ctypes.c_uint32
    advapi.ProcessTrace.argtypes = [ctypes.POINTER(ctypes.c_uint64), ctypes.c_uint32, ctypes.c_void_p, ctypes.c_void_p]
    advapi.CloseTrace.argtypes = [ctypes.c_uint64]
    handle = advapi.OpenTraceW(buf)
    if handle in (0xFFFFFFFFFFFFFFFF, 0xFFFFFFFF):
        raise OSError(f"OpenTrace failed {ctypes.get_last_error()}")
    started = time.time()
    try:
        result = advapi.ProcessTrace(ctypes.byref(ctypes.c_uint64(handle)), 1, None, None)
    finally:
        advapi.CloseTrace(handle)
    if broken:
        print(f"warning: skipped {len(broken)} broken event(s) (first: {broken[0]})", file=sys.stderr)
    if result != 0:
        raise OSError(f"ProcessTrace failed with code {result}")
    print(f"ProcessTrace {result} in {time.time() - started:.0f} s: present {len(present)}, compiles {len(jit)}")
    with open(out_path, "wb") as f:
        pickle.dump(dict(present=present, jit=jit, jitstart=jitstart, mid=mid), f, protocol=4)


def build_parser():
    p = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    sub = p.add_subparsers(dest="cmd", required=True)
    e = sub.add_parser("extract", help="events.etl of a run to a pickle")
    e.add_argument("run_dir")
    e.add_argument("out")
    e.add_argument("pid", type=int)
    for name in ("make", "refilter"):
        s = sub.add_parser(name)
        s.add_argument("--out", required=True, help="the list file to write (explicit, never a default path)")
        s.add_argument("--taom-dir", default=str(DEFAULT_TAOM_DIR), help="folder holding the built TAOM.dll and TAOM.Client.dll")
        s.add_argument("--game-dir", default=None, help="the Bannerlord install (default BANNERLORD_GAME_DIR)")
        if name == "make":
            s.add_argument("--recording", nargs=2, action="append", metavar=("PICKLE", "RUN_DIR"), required=True)
        else:
            s.add_argument("--list", default=None, help="the list to read (default: --out)")
    return p


def _one_line(exc):
    text = str(exc).strip()
    return text.splitlines()[0] if text else type(exc).__name__


def main(argv=None):
    args = build_parser().parse_args(argv)
    if args.cmd == "extract":
        try:
            extract_recording(args.run_dir, args.out, args.pid)
        except OSError as exc:
            print(_one_line(exc), file=sys.stderr)
            return 2
        return 0
    game = game_dir(DEFAULT_GAME) if args.game_dir is None else args.game_dir
    ensure_exists(Path(game), "the Bannerlord install")
    if args.cmd == "make":
        if len(args.recording) != 2:
            print("make needs exactly two --recording PICKLE RUN_DIR", file=sys.stderr)
            return 2
        try:
            first, second = (load_recording(p, d) for p, d in args.recording)
        except (OSError, ValueError, KeyError, IndexError, TypeError, EOFError, AttributeError, pickle.UnpicklingError) as exc:
            print(f"invalid recording input: {_one_line(exc)}", file=sys.stderr)
            return 2
        rows = candidates(first, second)
        pairs = [(*split_name(n), ms) for ms, n in rows]
        print(f"{len(first)} and {len(second)} compiled methods; {len(rows)} in both and plain")
    else:
        try:
            pairs = [(t, m, ms) for _a, t, m, ms in read_list(args.list or args.out)]
        except (OSError, ValueError, UnicodeDecodeError) as exc:
            print(f"invalid list input: {_one_line(exc)}", file=sys.stderr)
            return 2
        print(f"{len(pairs)} names in the list to filter again")
    allow_file = allow_path(args.out if args.cmd == "make" else (args.list or args.out))
    try:
        allowed = read_allow_list(allow_file)
    except (ValueError, OSError, UnicodeDecodeError) as exc:
        print(_one_line(exc), file=sys.stderr)
        return 2
    with tempfile.TemporaryDirectory() as scratch:
        try:
            scan_lines = run_scan(pairs, game, args.taom_dir, scratch)
        except (RuntimeError, OSError) as exc:
            print(_one_line(exc), file=sys.stderr)
            return 2
    kept = keep_scanned(scan_lines, allowed)
    if args.cmd == "refilter":
        dropped = dropped_types(scan_lines, allowed)
        if dropped:
            print(f"dropped by static initialiser ({len(dropped)} types):")
            for hit_type, count, total_ms in dropped:
                print(f"  {hit_type}\t{count} methods\t{total_ms:.2f} ms")
    if not kept:
        print("the filter cleared no name: an empty list switches the warm-up off, so it is not written", file=sys.stderr)
        return 2
    Path(args.out).write_text(format_list(kept), encoding="utf-8", newline="\n")
    print(f"wrote {len(kept)} names, {sum(r[3] for r in kept):.0f} ms, to {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
