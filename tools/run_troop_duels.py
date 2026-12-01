#!/usr/bin/env python
"""Run a list of troop duels through the command trial, one game per battle, and keep every result line in a JSONL file (#1670).

Usage:  python tools/run_troop_duels.py --pairs <file.json|file.csv> [--count N] [--repeats N] [--out results.jsonl]
                                        [--runs-root DIR] [--scene ID] [--live-limit S] [--require-idle-minutes N]
                                        [--max-battles N] [--dry-run]

The pair file is a JSON list of {"a", "b"} rows, or an object {"count", "repeats", "pairs": [...]}, or a CSV file with the header
a,b and the optional columns count_a, count_b and repeats (lines that start with # are skipped). A row without a count or repeats
takes the file's or the flag's default. Each pair runs repeats times: troop A stands on the player's side on the odd repeats and on
the enemy's on the even ones, so the side does not decide the result. The first repeat of every pair runs first.

Each battle is one run of tools/run_command_trial.py --steps roles_duel. Before each launch the runner asks the wrapper's own
preflight (run_fords_autorun.preflight): no start while Bannerlord.exe or the Modding Kit's Watchdog.exe runs, or before the idle
gate. The wrapper asks it again. The runner never builds or deploys: run it on a build that is already in the game.

Each result is appended to the --out file as soon as its battle ends: the key, the ids, counts, repeat and side, the status (ok: the
step wrote its PASS line and the wrapper's judge passed the run; refused: the game refused the duel, for example an unknown troop id,
and the log's [BuildStamp] is this checkout (the judge stops at reason=start_refused before its build check, so the runner checks the
stamp itself, against the checkout it reads once before the first launch); judged: the step wrote its line but the judge failed the
run, or the refusal came from another build, so the facts are kept as evidence only;
failed: no line), the run folder, the build label, the checkout's HEAD, the scene and the live limit, every key=value of the result
line, and what the roles data says of both troops. A second run with the same --out skips the battles that are ok or refused and runs
the judged and failed ones again. It refuses to start (exit 1, nothing launched) when a done record in the file names another HEAD,
another uncommitted state (tree: a short hash of every uncommitted watched path with its edit time, empty for a clean tree), scene or
live limit than this run, or names none: give another --out then. So a dirty build made again after an edit never shares a file with
the old one. It takes the build label of the file's last done record as the night's build, so a rebuild of the same tree still stops
the night after its first battle. A partial last line is skipped, and the next record starts on a new line.

The night stops at a crash, when the judge or the runner's own stamp check says the game ran a build that is not this checkout or
cannot judge the build, at a CrashReport block in the log (the runner looks for one itself, also behind a FAIL line or a refusal), at
two judged or failed battles in a row, when the build label changes between battles, when the wrapper runs past its timeout (the game
may still run then), or at a preflight refusal. Exit 0 when the run ended without a stop: every planned battle ran, or --max-battles
was reached with battles still unrun. Exit 1 when the night stopped early, a resume was refused or the dry run's preflight refused;
2 for a bad pair file. Doc: docs/reference/unattended-game-runs.md, "The duel step and the duel runner".
"""
import argparse
import csv
import hashlib
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import autorun_build  # noqa: E402
import run_command_trial as trial  # noqa: E402
import run_fords_autorun as runner  # noqa: E402
import troop_duel_roles as roles_port  # noqa: E402

REPO = Path(__file__).resolve().parents[1]
WRAPPER = REPO / "tools" / "run_command_trial.py"
MODULEDATA = REPO / "Main" / "_Module" / "ModuleData"
OUT = r"E:\Temp\troop-duels\results.jsonl"
RUNS_ROOT = r"E:\Temp\troop-duels\runs"
STEP = "roles_duel"
MAX_COUNT = trial.MAX_DUEL_COUNT
TROOP_ID = trial.DUEL_ID
DEFAULT_COUNT = 30
DEFAULT_REPEATS = 3
WRAPPER_TIMEOUT_SECONDS = 3900
DONE_STATUSES = ("ok", "refused")
# judged (a line, but the judge failed the run) counts as a failure for the two-in-a-row stop.
FAILED_STATUSES = ("failed", "judged")
# The judge's reasons (run_command_trial.judge) that say the log is not this checkout's build or the run crashed: the night stops at once.
UNTRUSTED_REASONS = ("is not this checkout", "cannot be judged", "CrashReport block:")
RESULT_LINE = re.compile(r"\[SeatTrial\] step=" + STEP + r" result=(PASS|FAIL)(.*)$")
BUILD_LINE = re.compile(r"\[BuildStamp\] TAOM=\S+ build\.(\S+)")
NUMBER = re.compile(r"-?[0-9]+(\.[0-9]+)?")


@dataclass(frozen=True)
class Battle:
    a: str
    count_a: int
    b: str
    count_b: int
    repeat: int

    @property
    def a_side(self):
        return "player" if self.repeat % 2 == 1 else "enemy"

    @property
    def key(self):
        return f"{self.a}|{self.count_a}|{self.b}|{self.count_b}|r{self.repeat}"

    @property
    def folder_name(self):
        return f"{self.a}_{self.count_a}_{self.b}_{self.count_b}_r{self.repeat}"


def _whole(value, name, where, low, high):
    text = str(value).strip()
    if not re.fullmatch(r"[0-9]+", text) or not low <= int(text) <= high:
        raise ValueError(f"{where}: {name} is a whole number from {low} to {high}, not {value!r}")
    return int(text)


def _pair(row, where, count, repeats):
    out = {}
    for name in ("a", "b"):
        value = str(row.get(name) or "").strip()
        if not TROOP_ID.fullmatch(value):
            raise ValueError(f"{where}: {name} is not a troop id: {value!r}")
        out[name] = value
    for name, default in (("count_a", count), ("count_b", count)):
        value = row.get(name)
        out[name] = _whole(default if value in (None, "") else value, name, where, 1, MAX_COUNT)
    value = row.get("repeats")
    out["repeats"] = _whole(repeats if value in (None, "") else value, "repeats", where, 1, 1000)
    return {"a": out["a"], "b": out["b"], "count_a": out["count_a"], "count_b": out["count_b"], "repeats": out["repeats"]}


def read_pairs(path, count, repeats):
    """The pairs of a JSON or CSV file, each with both counts and its repeats. ValueError names the bad row."""
    path = Path(path)
    text = path.read_text(encoding="utf-8-sig")
    if path.suffix.lower() == ".csv":
        lines = [line for line in text.splitlines() if line.strip() and not line.lstrip().startswith("#")]
        reader = csv.DictReader(lines)
        if not reader.fieldnames or not {"a", "b"} <= {name.strip() for name in reader.fieldnames}:
            raise ValueError(f"{path}: the CSV header needs the columns a and b")
        rows = [({k.strip(): v for k, v in row.items() if k}, f"row {i}") for i, row in enumerate(reader, start=2)]
    else:
        data = json.loads(text)
        if isinstance(data, dict):
            count = data.get("count", count)
            repeats = data.get("repeats", repeats)
            data = data.get("pairs")
        if not isinstance(data, list):
            raise ValueError(f"{path}: the JSON is a list of pairs or an object with a pairs list")
        rows = [(row if isinstance(row, dict) else {}, f"pair {i}") for i, row in enumerate(data, start=1)]
    pairs, seen = [], set()
    for row, where in rows:
        pair = _pair(row, where, count, repeats)
        name = (pair["a"], pair["count_a"], pair["b"], pair["count_b"])
        if name in seen:
            raise ValueError(f"{where}: the pair {pair['a']} against {pair['b']} at these counts is in the list twice; use repeats")
        seen.add(name)
        pairs.append(pair)
    if not pairs:
        raise ValueError(f"{path}: no pair in the file")
    return pairs


def plan(pairs):
    """Every battle in run order: the first repeat of every pair, then the second, and so on."""
    battles = []
    for repeat in range(1, max(p["repeats"] for p in pairs) + 1):
        battles += [Battle(p["a"], p["count_a"], p["b"], p["count_b"], repeat) for p in pairs if repeat <= p["repeats"]]
    return battles


def wrapper_command(battle, args):
    return [sys.executable, str(WRAPPER), "--steps", STEP, "--duel-a", battle.a, "--duel-b", battle.b,
            "--count-a", str(battle.count_a), "--count-b", str(battle.count_b), "--a-side", battle.a_side,
            "--scene", args.scene, "--live-limit", f"{args.live_limit:g}", "--require-idle-minutes", f"{args.require_idle_minutes:g}",
            "--runs-root", str(Path(args.runs_root) / battle.folder_name)]


def _value(text):
    if NUMBER.fullmatch(text):
        return float(text) if "." in text else int(text)
    return text


def parse_result(log_text):
    """(PASS or FAIL, {key: value}) of the last roles_duel line in the log, or None when there is none."""
    found = None
    for line in log_text.splitlines():
        match = RESULT_LINE.search(line)
        if match:
            found = match
    if found is None:
        return None
    facts = {}
    for part in found.group(2).split():
        key, sep, value = part.partition("=")
        if sep:
            facts[key] = _value(value)
    return found.group(1), facts


def build_label(log_text):
    match = BUILD_LINE.search(log_text)
    return match.group(1) if match else None


def load_roles_data(moduledata=MODULEDATA):
    """The roles files through the calculator's port, or None when they are missing or unreadable: a record then has no role data."""
    try:
        return roles_port.load_roles(moduledata)
    except (OSError, ValueError, AttributeError):
        return None


def troop_meta(roles, troop_id, culture_id):
    """What the roles data says of one troop at its culture: weight, function, the tiers its culture's specialties give, the assassin
    mark and the names of its merged traits. The race row is left out (the runner does not read the troop's race)."""
    resolved = roles_port.resolve(roles, troop_id, culture_id, None) if roles is not None else None
    if resolved is None:
        return {"culture": culture_id, "known": False}
    return {"culture": culture_id, "known": True, "weight": resolved.weight, "function": resolved.function,
            "function_tier": resolved.function_tier, "weight_tier": resolved.weight_tier, "tier": resolved.top_tier,
            "assassin": resolved.assassin, "assassin_tier": resolved.assassin_tier, "traits": sorted(resolved.traits)}


def read_done_records(out):
    """The records already ok or refused in the JSONL file, in file order. A line that does not parse (a run stopped mid-write) is skipped."""
    records = []
    if not Path(out).is_file():
        return records
    for line in Path(out).read_text(encoding="utf-8").splitlines():
        try:
            record = json.loads(line)
        except ValueError:
            continue
        if isinstance(record, dict) and record.get("status") in DONE_STATUSES:
            records.append(record)
    return records


def read_done(out):
    """The keys already ok or refused in the JSONL file."""
    return {record.get("key") for record in read_done_records(out)}


def tree_value(changed):
    """The checkout's uncommitted state as one short value: "" for a clean tree, else the first 12 hex digits of a sha1 of every
    uncommitted watched path with its edit time, in path order. changed: the second half of autorun_build.checkout_state()."""
    if not changed:
        return ""
    text = "\n".join(f"{path}\t{when.isoformat()}" for path, when in sorted(changed.items()))
    return hashlib.sha1(text.encode("utf-8")).hexdigest()[:12]


def run_values(checkout, args):
    """What a done record must share with this run to be skipped: the checkout's HEAD and uncommitted state, the scene and the live
    limit. checkout: autorun_build.checkout_state() as main read it."""
    return {"head": checkout[0], "tree": tree_value(checkout[1]), "scene": args.scene, "live_limit": float(args.live_limit)}


def _same(name, have, wanted):
    if have is None:
        return False
    if name == "live_limit":
        try:
            return float(have) == wanted
        except (TypeError, ValueError):
            return False
    return have == wanted


def resume_problem(done_records, values):
    """Why the done records of --out cannot be resumed by a run with these values, else None. A record that names no value (written
    before the runner kept them) cannot be matched, so it refuses too."""
    for record in done_records:
        for name, wanted in values.items():
            have = record.get(name)
            if not _same(name, have, wanted):
                shown = f"{wanted:g}" if name == "live_limit" else wanted or "clean"
                had = "none recorded" if have is None else have or "clean"
                return (f"the done record {record.get('key')} has {name}={had}, this run has "
                        f"{name}={shown}; its result is not this run's, so nothing was started: give another --out")
    return None


def last_build(done_records):
    """The build label of the last done record that has one, or None: the night's build when a run resumes."""
    builds = [record.get("build") for record in done_records if record.get("build")]
    return builds[-1] if builds else None


def append(out, record):
    """Appends one record line. When the file ends in a partial line (a run stopped mid-write), the record starts on a new line."""
    out = Path(out)
    out.parent.mkdir(parents=True, exist_ok=True)
    open_end = out.is_file() and out.stat().st_size > 0 and not out.read_bytes().endswith(b"\n")
    with out.open("a", encoding="utf-8", newline="\n") as handle:
        handle.write(("\n" if open_end else "") + json.dumps(record, sort_keys=False) + "\n")
        handle.flush()
        os.fsync(handle.fileno())


def gate(require_idle_minutes):
    """The wrapper's own preflight: a list of reasons not to start, empty for a go."""
    return runner.preflight(runner.game_dir(runner.DEFAULT_GAME_ROOT), require_idle_minutes)


def launch_wrapper(command, **kwargs):
    return subprocess.run(command, **kwargs)


def _run_folders(root):
    return {p for p in Path(root).iterdir() if p.is_dir()} if Path(root).is_dir() else set()


def _status_file(folder):
    values = {}
    path = folder / "runner_status.txt"
    if path.is_file():
        for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
            key, sep, value = line.partition("=")
            if sep:
                values[key.strip()] = value.strip()
    return values


def run_battle(battle, args, roles, checkout):
    """Runs one battle through the wrapper and returns its record. checkout: autorun_build.checkout_state() as main read it. An error
    while the finished run is read still gives a record: status failed, the error in stop_reason."""
    root = Path(args.runs_root) / battle.folder_name
    root.mkdir(parents=True, exist_ok=True)
    before = _run_folders(root)
    record = {"key": battle.key, "a": battle.a, "count_a": battle.count_a, "b": battle.b, "count_b": battle.count_b,
              "repeat": battle.repeat, "a_side": battle.a_side, "status": "failed", "exit_code": None, "stop_reason": None,
              "folder": None, "build": None, **run_values(checkout, args), "result": None, "facts": {}, "meta": {}}
    try:
        with (root / "wrapper_output.txt").open("a", encoding="utf-8") as output:
            done = launch_wrapper(wrapper_command(battle, args), stdout=output, stderr=subprocess.STDOUT, timeout=WRAPPER_TIMEOUT_SECONDS)
        record["exit_code"] = done.returncode
    except subprocess.TimeoutExpired:
        record["stop_reason"] = f"timeout: the wrapper ran past {WRAPPER_TIMEOUT_SECONDS} s; the game may still run"
    try:
        _read_run(record, root, before, checkout)
        facts = record["facts"]
        record["meta"] = {"a": troop_meta(roles, battle.a, facts.get("a_culture")), "b": troop_meta(roles, battle.b, facts.get("b_culture"))}
    except Exception as error:  # noqa: BLE001 - the battle ran: its record must reach the file whatever failed in the reading
        record["status"] = "failed"
        record["stop_reason"] = f"the runner could not read the finished run: {type(error).__name__}: {error}"
    record["recorded"] = datetime.now(timezone.utc).isoformat(timespec="seconds")
    return record


def _read_run(record, root, before, checkout):
    """Fills the record from the wrapper's new run folder: its status file, its copied TAOM log and the result line."""
    new = sorted(_run_folders(root) - before, key=lambda p: p.name)
    if not new:
        if record["stop_reason"] is None:
            record["stop_reason"] = "the wrapper made no run folder (see wrapper_output.txt)"
        return
    folder = new[-1]
    record["folder"] = str(folder)
    status = _status_file(folder)
    record["stop_reason"] = record["stop_reason"] or status.get("stop_reason") or _no_status_reason(folder)
    logs = sorted(folder.glob("taom_debug_*.log"))
    text = logs[-1].read_text(encoding="utf-8", errors="replace") if logs else ""
    record["build"] = build_label(text)
    own = _untrusted_log_reason(text, checkout) if text else None
    if own is not None and not untrusted(record["stop_reason"]):
        record["stop_reason"] = own + (f" (the wrapper said: {record['stop_reason']})" if record["stop_reason"] else "")
    parsed = parse_result(text)
    if parsed is not None:
        record["result"], record["facts"] = parsed
        record["status"] = result_status(parsed, record["exit_code"], record["stop_reason"], text, checkout)


def _no_status_reason(folder):
    """The stop reason of a run folder with no runner_status.txt (the wrapper's preflight refused, or it failed before its verdict):
    the last line of its runner_log.txt."""
    log = folder / "runner_log.txt"
    lines = log.read_text(encoding="utf-8", errors="replace").splitlines() if log.is_file() else []
    lines = [line for line in lines if line.strip()]
    if lines:
        return "the wrapper wrote no runner_status.txt; its log ends: " + lines[-1].strip()
    return "the wrapper wrote no runner_status.txt and no runner_log.txt"


def _untrusted_log_reason(text, checkout):
    """The runner's own check of a copied log, in the judge's words so the night stops at once: a stamp that is not this checkout, or a
    CrashReport block. The judge stops before both for a refused run (reason=start_refused) and before the CrashReport check at a FAIL
    line. None when the log is this checkout's and holds no block."""
    stale = autorun_build.stale_build(text, *checkout)
    if stale is not None:
        return "the game ran a build that is not this checkout: " + stale
    block = runner.crash_report_line(text, None)
    if block is not None:
        return "the TAOM log holds a CrashReport block: " + block[:200]
    return None


def untrusted(reason):
    """True when the wrapper's judge says the log is not this checkout's build, or the run crashed (run_command_trial.judge)."""
    return any(marker in (reason or "") for marker in UNTRUSTED_REASONS)


def result_status(parsed, exit_code, reason, log_text, checkout):
    """ok: a PASS line and the judge passed. refused: the game refused the duel, and the log's [BuildStamp] is this checkout. The judge
    stops at reason=start_refused before its build check, so the runner checks the stamp itself against the checkout main read once.
    judged: the line is there, but the judge failed the run or the refusal came from another build, so the facts are kept and the battle
    runs again on resume."""
    result, facts = parsed
    if result == "PASS" and exit_code == 0:
        return "ok"
    if (result == "FAIL" and str(facts.get("why")) == "refused" and not untrusted(reason)
            and autorun_build.stale_build(log_text, *checkout) is None):
        return "refused"
    return "judged"


def stop_reason(record, previous_failed, first_build):
    """Why the night stops after this record, or None to go on. The reason is matched with its case: a passing reason holds 'no CrashReport block'."""
    reason = record.get("stop_reason") or ""
    if "crash" in reason or reason.startswith("timeout") or untrusted(reason):
        return reason
    if record["status"] in FAILED_STATUSES and previous_failed:
        return "two failures in a row: " + reason
    if first_build and record.get("build") and record["build"] != first_build:
        return f"the build changed from {first_build} to {record['build']}"
    return None


def build_parser():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--pairs", required=True, help="a JSON or CSV file of pairs (see the module doc)")
    parser.add_argument("--count", type=int, default=DEFAULT_COUNT, help="men a side when a row names none (default %(default)s)")
    parser.add_argument("--repeats", type=int, default=DEFAULT_REPEATS, help="battles a pair when a row names none (default %(default)s)")
    parser.add_argument("--out", default=OUT, help="the JSONL file results are appended to and resumed from (default %(default)s)")
    parser.add_argument("--runs-root", default=RUNS_ROOT, help="one folder a battle under this, for the wrapper's run folders (default %(default)s)")
    parser.add_argument("--scene", default=trial.DEFAULT_SCENE)
    parser.add_argument("--live-limit", type=runner.positive_seconds, default=trial.DEFAULT_LIVE_LIMIT)
    parser.add_argument("--require-idle-minutes", type=runner.non_negative_minutes, default=runner.DEFAULT_IDLE_MINUTES,
                        help="the wrapper's idle gate (default %(default)g; 0 only when the maintainer has said yes)")
    parser.add_argument("--max-battles", type=int, help="stop after this many battles in this run")
    parser.add_argument("--dry-run", action="store_true", help="print the plan, the first command and the preflight, start nothing")
    return parser


def main(argv=None):
    parser = build_parser()
    args = parser.parse_args(argv)
    try:
        pairs = read_pairs(args.pairs, args.count, args.repeats)
    except (OSError, ValueError) as error:
        parser.error(str(error))
    battles = plan(pairs)
    done_records = read_done_records(args.out)
    done = {record.get("key") for record in done_records}
    todo = [b for b in battles if b.key not in done]
    print(f"{len(battles)} battles from {len(pairs)} pairs; {len(battles) - len(todo)} of {len(battles)} already done in {args.out}")

    if args.dry_run:
        for battle in battles:
            print(f"  {battle.key} a_side={battle.a_side}" + (" (done)" if battle.key in done else ""))
        if todo:
            print("first command: " + " ".join(wrapper_command(todo[0], args)))
        problems = gate(args.require_idle_minutes)
        print("preflight: " + ("; ".join(problems) if problems else "ok"))
        return 1 if problems else 0

    # Read once, before the first launch, as the wrapper does: a refused duel is done only when its log's stamp is this checkout.
    checkout, refusal = autorun_build.read_checkout_for_launch()
    if refusal:
        print(refusal)
        return 1
    problem = resume_problem(done_records, run_values(checkout, args))
    if problem:
        print(problem)
        return 1
    roles = load_roles_data()
    if roles is None:
        print("roles data unreadable: the records carry no role data")
    previous_failed, first_build, ran = False, last_build(done_records), 0
    for battle in todo:
        if args.max_battles is not None and ran >= args.max_battles:
            print(f"stopped after {ran} battles (--max-battles)")
            return 0
        problems = gate(args.require_idle_minutes)
        if problems:
            print("preflight refused, nothing started: " + "; ".join(problems))
            return 1
        print(f"=== {battle.key} a_side={battle.a_side} ===", flush=True)
        record = run_battle(battle, args, roles, checkout)
        append(args.out, record)
        ran += 1
        print(f"{record['status']}: winner={record['facts'].get('winner')} stop_reason={record['stop_reason']}", flush=True)
        why = stop_reason(record, previous_failed, first_build)
        if why:
            print("the night stops: " + why)
            return 1
        previous_failed = record["status"] in FAILED_STATUSES
        first_build = first_build or record.get("build")
    print(f"done: {ran} battles in this run")
    return 0


if __name__ == "__main__":
    sys.exit(main())
