#!/usr/bin/env python
"""Run a list of troop duels through the command trial, several battles for each game start, and keep every result line in a JSONL file (#1670, #1678).

Usage:  python tools/run_troop_duels.py --pairs <file.json|file.csv> [--count N] [--repeats N] [--out results.jsonl]
                                        [--batch N] [--fixed-step-ms N] [--draw | --no-draw]
                                        [--runs-root DIR] [--scene ID] [--live-limit S] [--require-idle-minutes N]
                                        [--max-battles N] [--dry-run]

The pair file is a JSON list of {"a", "b"} rows, or an object {"count", "repeats", "pairs": [...]}, or a CSV file with the header
a,b and the optional columns count_a, count_b and repeats (lines that start with # are skipped). A row without a count or repeats
takes the file's or the flag's default. Each pair runs repeats times: troop A stands on the player's side on the odd repeats and on
the enemy's on the even ones, so the side does not decide the result. The first repeat of every pair runs first.

Each game start is one run of tools/run_command_trial.py --steps roles_duel with up to --batch battles, which the game fights one after
the other. --fixed-step-ms is the mission time each frame adds (default 16.7; 0: real time), and the scene is not drawn unless --draw asks
for it. Before each launch the runner asks the wrapper's own preflight (run_fords_autorun.preflight): no start while Bannerlord.exe or the Modding
Kit's Watchdog.exe runs, or before the idle gate. The wrapper asks it again. The runner never builds or deploys: run it on a build that
is already in the game.

The runner cuts the copied log at the launcher's battle lines, and judges each battle by its own part with the part before the first
battle (run_command_trial.log_problem), so a battle that failed does not spoil those beside it. A fault the process logs once (a CrashReport, a patch
that failed, the thread guard's line, the career share reader's) is every later battle's too. A battle's line must name the troops,
the counts, the side, the step and the drawing that were asked. A run that ended badly (a crash, a killed game, no clean unload, a reason
no battle explains) is charged to the last battle it reached. A battle the run never reached has no record and is fought in the next
game start.

The results of a run are appended to the --out file as soon as the run ends, one line for each battle: the key, the ids, counts, repeat
and side, the status (ok: the battle wrote its PASS line and nothing in its part of the log is at fault; refused: the game refused the
duel, for example an unknown troop id, and the log's [BuildStamp] is this checkout; judged: the battle wrote its line but its part of
the log or the end of the run is at fault, or the refusal came from another build, so the facts are kept as evidence only; failed: no
line), the run folder, the battle's place in the run, the build label, the checkout's HEAD, the scene, the live limit, the step and the
drawing, every key=value of the result line, and what the roles data says of both troops. A second run with the same --out skips the
battles that are ok or refused and runs the judged and failed ones again. It refuses to start (exit 1, nothing launched) when a done
record in the file names another HEAD, another uncommitted state (tree: a short hash of every uncommitted watched path with its edit
time, empty for a clean tree), scene, live limit, step or drawing than this run, or names none: give another --out then. So a dirty
build made again after an edit never shares a file with the old one. It takes the build label of the file's last done record as the
night's build, so a rebuild of the same tree still stops the night after its first game. A partial last line is skipped, and the next
record starts on a new line.

The night stops at a crash, when the runner's stamp check says the game ran a build that is not this checkout or cannot judge the
build, at a CrashReport block in the log, at two judged or failed battles in a row, when the build label changes between games, when the
wrapper runs past its timeout (the game may still run then), or at a preflight refusal. Exit 0 when the run ended without a stop: every
planned battle ran, or --max-battles was reached with battles still unrun. Exit 1 when the night stopped early, a resume was refused or
the dry run's preflight refused; 2 for a bad pair file. Doc: docs/reference/unattended-game-runs.md, "The duel step and the duel runner".
"""
import argparse
import csv
import hashlib
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass, field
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
DEFAULT_BATCH = 20
# The wrapper's command line carries one flag for each battle, and Windows ends a command line at 32,767 characters.
MAX_BATCH = 100
# The mission milliseconds each frame adds (0: the frame's own real time) and whether the scene is drawn. A fixed step with no drawing
# fights about five times as fast as the clock (the doc of the duel runner has the measurement). The mission time then does not depend on the PC,
# and behaviour trees wait on it since #1708. No run has compared the paces for them: run creature, troll and foot dwarf pairs with --fixed-step-ms 0 --draw.
DEFAULT_STEP_MS = 16.7
DEFAULT_DRAW = False
# The wrapper ends its own run at its deadline; the runner waits this much longer before it gives the wrapper up.
WRAPPER_MARGIN_SECONDS = 600
DONE_STATUSES = ("ok", "refused")
# judged (a line, but the judge failed the run) counts as a failure for the two-in-a-row stop.
FAILED_STATUSES = ("failed", "judged")
# The judge's reasons (run_command_trial.judge) that say the log is not this checkout's build or the run crashed: the night stops at once.
UNTRUSTED_REASONS = ("is not this checkout", "cannot be judged", "CrashReport block:")
# How a run's end is appended to a battle's own reason.
RUN_ENDED = "; the run ended: "
RESULT_LINE = re.compile(r"\[SeatTrial\] step=" + STEP + r" result=(PASS|FAIL)(.*)$")
BATTLE_LINE = re.compile(r"\[SeatTrial\] battle ([0-9]+) of [0-9]+\s*$")
BUILD_LINE = re.compile(r"\[BuildStamp\] TAOM=\S+ build\.(\S+)")
# The [ERROR] lines the process writes once and not again: a CrashReport (CrashBundleThrottle logs at occurrences 1, 2, 10, 100), a patch category that
# failed or a class that was skipped (the applier runs once), the thread guard's line for a site (MissionThreadGuard.NoteCall, once for each site) and the
# career share reader's fault (CareerShareReader, a singleton that logs its first fault) and a role or stamina data file that did not parse (the config
# providers load it once, in a Lazy, inside the first battle). A battle after the one that holds the line is judged with it too.
ONCE_PER_PROCESS = re.compile(
    r"\] \[ERROR\] (?:\[CrashReport\]|\[PatchApply\] |\[TAOM\] .*ran off the main mission thread|\[TroopRoles\] the career share of a man could not be read"
    r"|TroopRolesConfigProvider: Failed to parse|StaminaConfigProvider: failed to parse)")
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


def batch_folder(battles):
    """The folder a run's own folder goes under: the first battle's name, and how many more the run fights."""
    return battles[0].folder_name + (f"_and_{len(battles) - 1}_more" if len(battles) > 1 else "")


def wrapper_command(battles, args):
    command = [sys.executable, str(WRAPPER), "--steps", STEP]
    for b in battles:
        command += ["--duel", f"{b.a},{b.count_a},{b.b},{b.count_b},{b.a_side}"]
    if args.fixed_step_ms:
        command += ["--fixed-step-ms", f"{args.fixed_step_ms:g}"]
    if not args.draw:
        command.append("--no-draw")
    return command + ["--scene", args.scene, "--live-limit", f"{args.live_limit:g}", "--require-idle-minutes", f"{args.require_idle_minutes:g}",
                      "--runs-root", str(Path(args.runs_root) / batch_folder(battles))]


def wrapper_timeout(battles, live_limit):
    """The seconds a wrapper of this many battles may take: its own deadline (run_command_trial.main) and a margin."""
    return trial.wall_limit(battles, live_limit) + runner.OVERTIME_SECONDS + WRAPPER_MARGIN_SECONDS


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


def battle_parts(log_text):
    """(the log before its first battle, [the log of each battle the run reached]), cut at the launcher's battle lines. A battle's part runs
    to the next battle's line, so it holds the mission's end too. ValueError when the lines do not count up from 1."""
    boot, parts = [], []
    for line in log_text.splitlines():
        match = BATTLE_LINE.search(line)
        if match:
            if int(match.group(1)) != len(parts) + 1:
                raise ValueError(f"the log's battle {match.group(1)} follows battle {len(parts)}")
            parts.append([])
        (parts[-1] if parts else boot).append(line)
    return "\n".join(boot), ["\n".join(part) for part in parts]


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
    """What a done record must share with this run to be skipped: the checkout's HEAD and uncommitted state, the scene, the live limit, the
    fixed step and the drawing. checkout: autorun_build.checkout_state() as main read it."""
    return {"head": checkout[0], "tree": tree_value(checkout[1]), "scene": args.scene, "live_limit": float(args.live_limit),
            "step_ms": float(args.fixed_step_ms), "drawn": bool(args.draw)}


def _same(have, wanted):
    if have is None:
        return False
    if isinstance(wanted, float):
        try:
            return float(have) == wanted
        except (TypeError, ValueError):
            return False
    return have == wanted


def _shown(name, value):
    if value is None:
        return "none recorded"
    if name == "tree":
        return value or "clean"
    return f"{value:g}" if isinstance(value, float) else value


def resume_problem(done_records, values):
    """Why the done records of --out cannot be resumed by a run with these values, else None. A record that names no value (written
    before the runner kept them) cannot be matched, so it refuses too."""
    for record in done_records:
        for name, wanted in values.items():
            have = record.get(name)
            if not _same(have, wanted):
                return (f"the done record {record.get('key')} has {name}={_shown(name, have)}, this run has "
                        f"{name}={_shown(name, wanted)}; its result is not this run's, so nothing was started: give another --out")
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


@dataclass
class Run:
    """One game start: what the wrapper returned and what its run folder holds."""
    exit_code: int | None = None
    reason: str | None = None
    killed: bool = False
    folder: Path | None = None
    log: str = ""
    boot: str = ""
    parts: list = field(default_factory=list)


def run_batch(battles, args, roles, checkout):
    """Fights the battles in one game start and returns a record for each battle the run reached, in order; a run that reached none gives
    one failed record, of its first battle. checkout: autorun_build.checkout_state() as main read it. An error while a finished run is read
    still gives its record: status failed, the error in stop_reason."""
    root = Path(args.runs_root) / batch_folder(battles)
    root.mkdir(parents=True, exist_ok=True)
    before, run = _run_folders(root), Run()
    timeout = wrapper_timeout(len(battles), args.live_limit)
    try:
        with (root / "wrapper_output.txt").open("a", encoding="utf-8") as output:
            run.exit_code = launch_wrapper(wrapper_command(battles, args), stdout=output, stderr=subprocess.STDOUT, timeout=timeout).returncode
    except subprocess.TimeoutExpired:
        run.reason = f"timeout: the wrapper ran past {timeout:g} s; the game may still run"
    try:
        _read_run(run, root, before)
    except Exception as error:  # noqa: BLE001 - the game ran: a record must reach the file whatever failed in the reading
        run.boot, run.parts = run.log, []
        unread = f"the runner could not read the finished run: {type(error).__name__}: {error}"
        run.reason = f"{run.reason}; {unread}" if run.reason else unread  # a timeout stays first: it stops the night
    records = []
    for n, battle in enumerate(battles[:max(1, len(run.parts))], start=1):
        record = {"key": battle.key, "a": battle.a, "count_a": battle.count_a, "b": battle.b, "count_b": battle.count_b,
                  "repeat": battle.repeat, "a_side": battle.a_side, "status": "failed", "exit_code": run.exit_code, "stop_reason": run.reason,
                  "folder": str(run.folder) if run.folder else None, "battle": n, "battles": len(battles), "build": build_label(run.log),
                  **run_values(checkout, args), "result": None, "facts": {}, "meta": {}}
        try:
            _read_battle(record, run, battle, checkout, args)
            facts = record["facts"]
            record["meta"] = {"a": troop_meta(roles, battle.a, facts.get("a_culture")), "b": troop_meta(roles, battle.b, facts.get("b_culture"))}
        except Exception as error:  # noqa: BLE001 - as above
            record["status"] = "failed"
            record["stop_reason"] = f"the runner could not read the finished run: {type(error).__name__}: {error}"
        records.append(record)
    _charge_the_end(records, run, checkout, len(battles))
    for record in records:
        record["recorded"] = datetime.now(timezone.utc).isoformat(timespec="seconds")
    return records


def _read_run(run, root, before):
    """Fills the run from the wrapper's new run folder: its status file and its copied TAOM log."""
    new = sorted(_run_folders(root) - before, key=lambda p: p.name)
    if not new:
        run.reason = run.reason or "the wrapper made no run folder (see wrapper_output.txt)"
        return
    run.folder = new[-1]
    status = _status_file(run.folder)
    run.reason = run.reason or status.get("stop_reason") or _no_status_reason(run.folder)
    run.killed = status.get("runner_killed") == "True"
    logs = sorted(run.folder.glob("taom_debug_*.log"))
    run.log = logs[-1].read_text(encoding="utf-8", errors="replace") if logs else ""
    run.boot, run.parts = battle_parts(run.log)


def battle_text(run, n):
    """What the judge reads for battle n (from 1): the part before the first battle, the once-a-process error lines of the battles before it, and its own part."""
    earlier = [line for part in run.parts[:n - 1] for line in part.splitlines() if ONCE_PER_PROCESS.search(line)]
    return "\n".join([run.boot, *earlier, run.parts[n - 1] if run.parts else ""])


def _read_battle(record, run, battle, checkout, args):
    """Fills the record from the battle's own part of the log: its result line, and what is at fault there, in the part before the first battle or in
    a once-a-process line of an earlier battle."""
    part = run.parts[record["battle"] - 1] if run.parts else ""
    text = battle_text(run, record["battle"])
    own = _untrusted_log_reason(text, checkout) if run.log else None
    parsed = parse_result(part)
    if parsed is None:
        if own is not None and not untrusted(run.reason):
            record["stop_reason"] = own + (f" (the wrapper said: {run.reason})" if run.reason else "")
        return
    record["result"], record["facts"] = parsed
    other = _other_battle(battle, parsed, args)
    problem = own or other or trial.log_problem(text, (STEP,), checkout)
    if problem is None:
        record["status"] = "ok"
        record["stop_reason"] = run.reason if run.exit_code == 0 else "a PASS line and nothing at fault in the battle's part of the log"
        return
    # own holds the runner's build check: a refusal counts only from this checkout's build.
    refused = parsed[0] == "FAIL" and str(parsed[1].get("why")) == "refused"
    record["status"] = "refused" if refused and own is None and other is None else "judged"
    record["stop_reason"] = problem


def _other_battle(battle, parsed, args):
    """Why the line is not this battle's, or None. A PASS line names everything that was asked; a FAIL line is held to what it names."""
    result, facts = parsed
    asked = {"a": battle.a, "b": battle.b, "a_count": battle.count_a, "b_count": battle.count_b, "a_side": battle.a_side,
             "step_ms": round(float(args.fixed_step_ms), 1), "drawn": "true" if args.draw else "false"}
    for name, wanted in asked.items():
        have = facts.get(name)
        if have is None and result == "FAIL":
            continue
        if str(have) != str(wanted) and not (isinstance(wanted, float) and isinstance(have, (int, float)) and abs(have - wanted) < 0.06):
            return f"the line is for another battle: {name}={have}, asked {wanted}"
    return None


def _charge_the_end(records, run, checkout, battles):
    """A run that ended badly (the wrapper killed the game, the log has no clean unload, or the run's reason is not what the judge says of the log) belongs
    to the last battle the run reached: those before it were over, each with a line of its own. battles: how many the run was asked for."""
    if run.exit_code == 0:
        return
    last = records[-1]
    problem = trial.log_problem(run.log, (STEP,), checkout, battles) if run.log else None
    explained = problem is not None and run.reason == problem
    charged = run.killed or trial.UNLOAD_LINE not in run.log or not explained
    if last["status"] == "ok":
        if charged or all(record["status"] == "ok" for record in records):
            last.update(status="judged", stop_reason=run.reason)
    elif charged and run.reason and run.reason not in (last["stop_reason"] or ""):
        last["stop_reason"] = f"{last['stop_reason']}{RUN_ENDED}{run.reason}"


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
    CrashReport block. The judge stops before the CrashReport check at a FAIL line. None when the log is this checkout's and holds no block."""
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


def stop_reason(record, previous_failed, first_build):
    """Why the night stops after this record, or None to go on."""
    reason = record.get("stop_reason") or ""
    timed_out = reason.startswith("timeout") or (RUN_ENDED + "timeout") in reason
    if record["status"] != "ok" and ("crash" in reason or timed_out or untrusted(reason)):
        return reason
    if record["status"] in FAILED_STATUSES and previous_failed:
        return "two failures in a row: " + reason
    if first_build and record.get("build") and record["build"] != first_build:
        return f"the build changed from {first_build} to {record['build']}"
    return None


def batch_size(text):
    if not re.fullmatch(r"[0-9]+", text) or not 1 <= int(text) <= MAX_BATCH:
        raise argparse.ArgumentTypeError(f"a whole number from 1 to {MAX_BATCH}, not {text!r}")
    return int(text)


def step_or_real_time(text):
    """The wrapper's fixed step, or 0 for real time: any number that is zero."""
    try:
        if float(text) == 0:
            return 0.0
    except ValueError:
        pass
    return trial.step_ms(text)


def build_parser():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--pairs", required=True, help="a JSON or CSV file of pairs (see the module doc)")
    parser.add_argument("--count", type=int, default=DEFAULT_COUNT, help="men a side when a row names none (default %(default)s)")
    parser.add_argument("--repeats", type=int, default=DEFAULT_REPEATS, help="battles a pair when a row names none (default %(default)s)")
    parser.add_argument("--out", default=OUT, help="the JSONL file results are appended to and resumed from (default %(default)s)")
    parser.add_argument("--batch", type=batch_size, default=DEFAULT_BATCH, help=f"battles for each game start, 1 to {MAX_BATCH} (default %(default)s)")
    parser.add_argument("--fixed-step-ms", type=step_or_real_time, default=DEFAULT_STEP_MS,
                        help=f"mission milliseconds each frame adds, {trial.MIN_STEP_MS} to {trial.MAX_STEP_MS}, or 0 for real time (default %(default)g)")
    parser.add_argument("--draw", action=argparse.BooleanOptionalAction, default=DEFAULT_DRAW, help="draw the scene")
    parser.add_argument("--runs-root", default=RUNS_ROOT, help="one folder a game start under this, for the wrapper's run folders (default %(default)s)")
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
        planned = todo if args.max_battles is None else todo[:max(0, args.max_battles)]
        print(f"{-(-len(planned) // args.batch)} game starts of at most {args.batch} battles")
        if planned:
            print("first command: " + " ".join(wrapper_command(planned[:args.batch], args)))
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
    while todo:
        if args.max_battles is not None and ran >= args.max_battles:
            print(f"stopped after {ran} battles (--max-battles)")
            return 0
        batch = todo[:args.batch if args.max_battles is None else min(args.batch, args.max_battles - ran)]
        problems = gate(args.require_idle_minutes)
        if problems:
            print("preflight refused, nothing started: " + "; ".join(problems))
            return 1
        print(f"=== {batch_folder(batch)} ===", flush=True)
        records = run_batch(batch, args, roles, checkout)
        for record in records:
            append(args.out, record)
        ran += len(records)
        # The battles the run never reached stay at the head of the list.
        todo = todo[len(records):]
        for record in records:
            print(f"{record['key']} a_side={record['a_side']} {record['status']}: winner={record['facts'].get('winner')} stop_reason={record['stop_reason']}", flush=True)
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
