#!/usr/bin/env python
"""Read the windows after the first warg bite out of a warg_full run (#1717).

Run:  python tools/warg_scan_windows.py <taom log> [<second taom log>]

The warg_full step of the command trial (tools/run_command_trial.py --steps warg_full) writes one [SeatTrial] warg_window line every 5 real seconds of its watch: the frame
time, the live wargs, the soldiers and the bites of that window. The tick profiler, armed in its full mode for the run, writes a [TickProfile] line every 5 seconds, and the
heartbeat a [MissionPerf] line. This tool sets each window beside the profile and heartbeat line written nearest to it (by the log's own clock, within 3 seconds, each
line used once) and prints, for the windows from the one that holds the first bite on:

  step ms        mean and 95 percent frame time by the step's own stopwatch
  avgMs, mainMs, renderMs   the heartbeat's frame time, main thread and render thread
  tickMs         missionTickMs of the profile line, for each frame
  treesMs        BehaviorTreeMissionLogic of the profile line, for each frame (the trees of every creature, wargs included)
  combatMs       AdvancedCombatBehavior of the profile line, for each frame
  wargs, bites   the live wargs at the window's last read, and the bites the window started and landed

then the median of each column. With two logs it prints both and the change from the first (the build before the scan change) to the second.

The verdict of the job (docs/features/warg-combat.md, "Tick cost"): the trees fall by 3 ms a frame or more between the runs, and the bites each minute are not lower by more than a
quarter. The tool prints both numbers and the word PASS or FAIL for that rule, and says nothing else about whether a battle is faster: the frame time is the judge, and one run
for each side is enough only because the expected change is many times the spread of the number.
"""
import re
import statistics
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import perf_runs  # noqa: E402

WINDOW_LINE = re.compile(r"\[SeatTrial\] warg_window ((?:\w+=\S+ ?)+)")
KEY_VALUE = re.compile(r"(\w+)=(\S+)")
TREES = "BehaviorTreeMissionLogic"
COMBAT = "AdvancedCombatBehavior"
MATCH_SECONDS = 3.0
TREES_FALL_MS = 3.0
BITES_KEPT = 0.75
COLUMNS = ("at", "step_mean_ms", "step_p95_ms", "avg_ms", "main_ms", "render_ms", "tick_ms", "trees_ms", "combat_ms", "wargs", "bites_started", "bites_landed")


def _number(text):
    try:
        value = float(text)
    except ValueError:
        return None
    return value if value == value and abs(value) != float("inf") else None


def parse_window(line):
    """The numbers of a warg_window line, or None for a line that is not one or whose numbers are not numbers."""
    match = WINDOW_LINE.search(line)
    if not match:
        return None
    fields = {key: _number(value) for key, value in KEY_VALUE.findall(match.group(1))}
    needed = ("n", "at", "frames", "wargs_live", "soldiers", "bites_started", "bites_landed")
    if any(fields.get(key) is None for key in needed):
        return None
    fields.setdefault("frame_mean_ms", None)
    fields.setdefault("frame_p95_ms", None)
    return fields


def read_log(text):
    """(windows, profiles, heartbeats): each a list of (log seconds, parsed) in file order. A line with no readable stamp or numbers is left out."""
    windows, profiles, heartbeats = [], [], []
    for raw in text.splitlines():
        stamp = perf_runs._timestamp(raw)
        if stamp is None:
            continue
        window = parse_window(raw)
        if window is not None:
            windows.append((stamp, window))
            continue
        if perf_runs.TAG_TICK in raw:
            profile = perf_runs.parse_tick_profile(raw)
            if profile is not None:
                profiles.append((stamp, profile))
            continue
        heartbeat = perf_runs.parse_mission_perf(raw)
        if heartbeat is not None:
            heartbeats.append((stamp, heartbeat))
    return windows, profiles, heartbeats


def _nearest(stamp, candidates, used):
    best = None
    for index, (when, _) in enumerate(candidates):
        if index in used or abs(when - stamp) > MATCH_SECONDS:
            continue
        if best is None or abs(when - stamp) < abs(candidates[best][0] - stamp):
            best = index
    if best is not None:
        used.add(best)
    return None if best is None else candidates[best][1]


def _per_frame(profile, name):
    if profile is None or not profile["frames"]:
        return None
    if name is None:
        return profile["missionTickMs"] / profile["frames"]
    for entry in profile["top"]:
        if entry["type"] == name:
            return entry["ms"] / profile["frames"]
    return None


def windows_after_contact(text):
    """The rows from the first window whose bites_started is above zero: dicts keyed by COLUMNS, with None for a value the log does not hold. Raises ValueError for a log with no window line."""
    windows, profiles, heartbeats = read_log(text)
    if not windows:
        raise ValueError("no [SeatTrial] warg_window line in the log: it is not the log of a warg_full run")
    first = next((i for i, (_, w) in enumerate(windows) if w["bites_started"] > 0), None)
    if first is None:
        raise ValueError("no warg_window line holds a bite: the wargs never bit, so there is no contact to read")
    used_profiles, used_heartbeats = set(), set()
    rows = []
    previous_at = 0.0
    for i, (stamp, window) in enumerate(windows):
        profile = _nearest(stamp, profiles, used_profiles)
        heartbeat = _nearest(stamp, heartbeats, used_heartbeats)
        seconds = window["at"] - previous_at
        previous_at = window["at"]
        if i < first:
            continue
        rows.append({
            "at": window["at"], "step_mean_ms": window["frame_mean_ms"], "step_p95_ms": window["frame_p95_ms"],
            "avg_ms": None if heartbeat is None else heartbeat.avg_ms, "main_ms": None if heartbeat is None else heartbeat.main_ms,
            "render_ms": None if heartbeat is None else heartbeat.render_ms,
            "tick_ms": _per_frame(profile, None), "trees_ms": _per_frame(profile, TREES), "combat_ms": _per_frame(profile, COMBAT),
            "wargs": window["wargs_live"], "bites_started": window["bites_started"], "bites_landed": window["bites_landed"], "seconds": seconds,
        })
    return rows


def median_row(rows):
    """The median of each column over the rows that hold it, and the bites for each minute over the rows' own seconds. None for a column no row holds."""
    out = {}
    for key in COLUMNS:
        values = [row[key] for row in rows if row[key] is not None]
        out[key] = statistics.median(values) if values else None
    seconds = sum(row["seconds"] for row in rows)
    out["bites_started_per_minute"] = sum(row["bites_started"] for row in rows) * 60.0 / seconds if seconds > 0 else None
    out["bites_landed_per_minute"] = sum(row["bites_landed"] for row in rows) * 60.0 / seconds if seconds > 0 else None
    out["windows"] = len(rows)
    return out


def fmt(value, digits=2):
    return "-" if value is None else f"{value:.{digits}f}"


def table(rows):
    head = ("at", "step_mean", "step_p95", "avgMs", "mainMs", "renderMs", "tickMs", "treesMs", "combatMs", "wargs", "bites_st", "bites_ld")
    lines = ["  ".join(f"{name:>9}" for name in head)]
    for row in rows:
        lines.append("  ".join(f"{fmt(row[key], 1 if key in ('at', 'wargs', 'bites_started', 'bites_landed') else 2):>9}" for key in COLUMNS))
    return "\n".join(lines)


def summary(label, rows):
    med = median_row(rows)
    return [f"{label}: {med['windows']} windows after the first bite",
            "  median " + "  ".join(f"{key}={fmt(med[key])}" for key in COLUMNS if key not in ("at", "bites_started", "bites_landed")),
            f"  bites a minute: started {fmt(med['bites_started_per_minute'], 1)}, landed {fmt(med['bites_landed_per_minute'], 1)}"]


def compare(before, after):
    """The two numbers of the job's rule and its word. The trees' change is before minus after in ms for each frame; the bites keep their share when a run starts at least BITES_KEPT of the first run's."""
    a, b = median_row(before), median_row(after)
    lines = ["change from the first log to the second:"]
    for key in ("avg_ms", "main_ms", "render_ms", "tick_ms", "trees_ms", "combat_ms", "step_mean_ms"):
        delta = None if a[key] is None or b[key] is None else b[key] - a[key]
        lines.append(f"  {key}: {fmt(a[key])} -> {fmt(b[key])} ({'-' if delta is None else f'{delta:+.2f}'})")
    fall = None if a["trees_ms"] is None or b["trees_ms"] is None else a["trees_ms"] - b["trees_ms"]
    kept = None
    if a["bites_started_per_minute"] and b["bites_started_per_minute"] is not None:
        kept = b["bites_started_per_minute"] / a["bites_started_per_minute"]
    if fall is None or kept is None:
        lines.append("job rule: UNVERIFIED, a log holds no BehaviorTreeMissionLogic window or no bite rate (the profiler line did not name the trees in the window)")
        return lines, None
    passed = fall >= TREES_FALL_MS and kept >= BITES_KEPT
    lines.append(f"job rule: the trees fell by {fall:.2f} ms a frame (need {TREES_FALL_MS:g} or more) and the bites a minute kept {kept * 100:.0f} percent (need {BITES_KEPT * 100:.0f} or more): "
                 + ("PASS" if passed else "FAIL"))
    return lines, passed


def main(argv=None):
    paths = list(sys.argv[1:] if argv is None else argv)
    if len(paths) not in (1, 2):
        print(__doc__.split("\n\n")[0])
        print("usage: python tools/warg_scan_windows.py <taom log> [<second taom log>]")
        return 2
    runs = []
    for path in paths:
        try:
            text = Path(path).read_text(encoding="utf-8", errors="replace")
        except OSError as error:
            print(f"cannot read {path}: {error}")
            return 2
        try:
            rows = windows_after_contact(text)
        except ValueError as error:
            print(f"{path}: {error}")
            return 2
        runs.append(rows)
        print(f"== {path}")
        print(table(rows))
        print("\n".join(summary("this log", rows)))
    if len(runs) == 2:
        lines, passed = compare(*runs)
        print("\n".join(lines))
        return 0 if passed else 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
