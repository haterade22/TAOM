#!/usr/bin/env python
"""Play one match of The Board Is Set (#1721) in the real game with nobody at the keyboard, and judge it.

Run:  python tools/run_board_autorun.py [--west C] [--east C] [--scene S] [--seed N] [--pictures N] [--wall-limit N]
                                        [--match-speed 1|2|4|10] [--looks SCENE,SCENE,...] [--then-match] [--by-hand] [--again]
                                        [--west-troops ID,ID,...] [--east-troops ID,ID,...] [--no-panel] [--view-height M]
                                        [--strike-camera] [--click-seconds S] [--require-idle-minutes N] [--keep-on-crash N]
                                        [--runs N] [--runs-root DIR] [--dry-run]
Test: python -m unittest tools.tests.test_run_board_autorun

A wrapper on run_fords_autorun.py: its idle gate, launch recipe, dialog handling, crash scan and log collection. It arms
TAOM_BOARD_AUTORUN with an arm file under E:\\Temp\\board-runs\\<yyyyMMdd-HHmmss>\\. The in-game BoardAutorunDriver starts
the match from the main menu with the computer on both sides, saves pictures in the moments the blows land, writes
board_autorun_done.txt and quits. Deploy the tree first: a build without the driver idles at the menu and ends as a stall.

Exit 0 needs reason=final, a match that ended (its result is not "unfinished"), no order the rules refused and no quiet
moment in which the field showed another number of soldiers than the rules (in every [Match] line of the log, a look's and
an earlier battle's too), no [BoardIsSet] error line,
no CrashReport block, a [BuildStamp] that is this checkout, and a game that left by itself. A run of looks alone needs
the same log. Each look needs its [BoardIsSet][Look] count line, and no [Look] or [Hand] line may say WRONG or FAIL.
With --by-hand and pictures the log also needs a pointer check that passed, a popup that opened and a forecast line.
"""
import argparse
import functools
import os
import re
import sys
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import autorun_build  # noqa: E402
import run_fords_autorun as runner  # noqa: E402

ENV_VAR = "TAOM_BOARD_AUTORUN"
DONE_FILE = "board_autorun_done.txt"
STATUS_FILE = "board_autorun_status.txt"
RUNS_ROOT = r"E:\Temp\board-runs"
DEFAULT_WALL_LIMIT = 1800
ERROR_LINE = re.compile(r"^.*\[ERROR\].*\[BoardIsSet\].*$", re.M)
MATCH_LINE = re.compile(r"\[BoardIsSet\]\[Match\] (.*)$", re.M)
SHARED_FLAGS = ("--wall-limit", "--require-idle-minutes", "--keep-on-crash", "--runs", "--runs-root", "--dry-run")
HAND_FAULT = re.compile(r"^.*\[BoardIsSet\]\[(Hand|Look)\] .*\b(WRONG|FAIL)\b.*$", re.M)
LOOK_COUNTED = re.compile(r"\[BoardIsSet\]\[Look\] \S+: \d+ squads counted, ", re.M)
POPUP = re.compile(r"\[BoardIsSet\]\[Hand\] the popup opens over ", re.M)
POINTER_PASS = re.compile(r"\[BoardIsSet\]\[Hand\] pointer check: .*: pass$", re.M)
FORECAST = re.compile(r"\[BoardIsSet\]\[Hand\] hud_hand_\S+: squad \S+ on \S+, charged=", re.M)


def match_values(done):
    """The key=value pairs of the done file's match line."""
    return dict(pair.split("=", 1) for pair in done.get("match", "").split(" ") if "=" in pair)


def arm_text(out, known, wall_limit):
    pairs = [("west", known.west), ("east", known.east), ("scene", known.scene), ("seed", known.seed), ("pictures", known.pictures),
             ("west_troops", known.west_troops), ("east_troops", known.east_troops), ("no_panel", 1 if known.no_panel else None), ("again", 1 if known.again else None), ("click_seconds", known.click_seconds), ("view_height", known.view_height), ("strike_camera", 1 if known.strike_camera else None), ("by_hand", 1 if known.by_hand else None), ("speed", known.match_speed), ("looks", ",".join(scenes(known)) or None), ("then_match", 1 if known.then_match else None), ("wall_limit_seconds", wall_limit), ("out", out)]
    return "".join(f"{key}={value}\n" for key, value in pairs if value is not None)


def scenes(known):
    """The scenes of the looks, with the spaces around each name taken off."""
    return [scene.strip() for scene in (known.looks or "").split(",") if scene.strip()]


def plays_a_match(known):
    """A run without looks plays a match; with looks only when --then-match asks for it too."""
    return not known.looks or known.then_match


def hand_pictures(known):
    """True when the hand plays with pictures: only then does it point at the ground and log a forecast."""
    return bool(known.by_hand) and known.pictures > 0


def look_count(known):
    """The number of looks the arm file asks for."""
    return len(scenes(known))


def judge(done, report_json, log_text=None, checkout=None, looks=False, hand_pictures=False, look_count=0):
    """(exit code, why). The JSON report of the Fords runner does not exist here. The log is read in every run, a look's included."""
    if not done:
        return 1, "no done file"
    if done.get("reason") != "final":
        error = ERROR_LINE.search(log_text or "")
        return 1, f"reason={done.get('reason') or '?'}" + ("; the log says: " + error.group(0)[:300] if error else "")
    if not looks:
        match = match_values(done)
        if match.get("result") in (None, "unfinished"):
            return 1, "the match has no result"
        for key in ("refused", "wrong"):
            if match.get(key) != "0":
                return 1, f"{key}={match.get(key)}: {done['match']}"
    if log_text is None:
        return 1, "no TAOM log"
    error = ERROR_LINE.search(log_text)
    if error:
        return 1, "the TAOM log holds an error of the mode: " + error.group(0)[:300]
    block = runner.crash_report_line(log_text, None)
    if block is not None:
        return 1, "the TAOM log holds a CrashReport block: " + block[:200]
    if checkout is not None:
        stale = autorun_build.stale_build(log_text, *checkout)
        if stale:
            return 1, stale
    for line in MATCH_LINE.findall(log_text):
        values = match_values({"match": line})
        if values.get("refused") != "0":
            return 1, "the rules refused an order: " + line[:300]
        if values.get("wrong") != "0":
            return 1, "a field showed another number of soldiers than the rules: " + line[:300]
    hand = HAND_FAULT.search(log_text)
    if hand:
        return 1, "the run saw a fault: " + hand.group(0)[:300]
    counted = len(LOOK_COUNTED.findall(log_text))
    if counted < look_count:
        return 1, f"only {counted} of {look_count} looks counted their soldiers"
    if hand_pictures and not POINTER_PASS.search(log_text):
        return 1, "no pointer check passed: the popup picture may show another hex"
    if hand_pictures and not POPUP.search(log_text):
        return 1, "the popup never opened over a hex"
    if hand_pictures and not FORECAST.search(log_text):
        return 1, "no picture of an aim logged its forecast"
    if looks:
        return 0, "reason=final, a look at fields and no match"
    return 0, "reason=final, " + done["match"]


def parse(argv):
    parser = argparse.ArgumentParser(description="Play one unattended match of The Board Is Set.", allow_abbrev=False,
                                     epilog="The Fords runner's " + ", ".join(SHARED_FLAGS) + " apply as well; its other flags do not.")
    parser.add_argument("--west", default="gondor")
    parser.add_argument("--east", default="mordor")
    parser.add_argument("--scene")
    parser.add_argument("--seed", type=int, default=1721)
    parser.add_argument("--pictures", type=int, default=60)
    parser.add_argument("--west-troops", help="the West squads by troop id, comma separated, in place of a drafted army")
    parser.add_argument("--east-troops", help="the same for the East squads")
    parser.add_argument("--no-panel", action="store_true", help="show the field without the panel, for pictures")
    parser.add_argument("--view-height", type=float, help="the height of the camera in metres")
    parser.add_argument("--strike-camera", action="store_true", help="show each blow from near, for a film")
    parser.add_argument("--click-seconds", type=float, help="the seconds between two clicks with --by-hand (default 0.7)")
    parser.add_argument("--again", action="store_true", help="ask for another battle after the first and leave when it stands")
    parser.add_argument("--by-hand", action="store_true", help="play the West side by the player's own clicks, muster included, with pictures of the panel")
    parser.add_argument("--match-speed", type=int, choices=[1, 2, 4, 10])
    parser.add_argument("--looks", help="scenes to take one picture of each, comma separated, in place of a match")
    parser.add_argument("--then-match", action="store_true", help="after the looks, play the match too, in the same start of the game")
    known, rest = parser.parse_known_args(argv)
    stray = [arg.split("=")[0] for arg in rest if arg.startswith("-") and arg.split("=")[0] not in SHARED_FLAGS]
    if stray:
        parser.error("not a flag of this runner: " + ", ".join(stray))
    return known, rest


def show_results(done_text, log_copy, report_json, say):
    """The Fords printer labels verdict rows the board does not write: print the board's match and check lines instead."""
    print(f"---- {DONE_FILE} ----\n" + done_text.strip())
    if log_copy is not None:
        text = Path(log_copy).read_text(encoding="utf-8", errors="replace")
        print("---- board lines in the log ----")
        for line in text.splitlines():
            if "[BoardIsSet][Match]" in line or "[Check] id=taom.board-is-set.match" in line:
                print(line)
        stamp = [line for line in text.splitlines() if "[BuildStamp]" in line]
        print(stamp[0] if stamp else "no [BuildStamp] line")
        say("clean module unload line: " + ("present" if "[Shutdown] clean module unload" in text else "ABSENT"))


def main(argv=None):
    known, rest = parse(argv)
    checkout, refusal = autorun_build.read_checkout_for_launch()
    if refusal:
        print(refusal)
        return 1

    def arm_text_for(out, args):
        wall_limit = args.wall_limit if args.wall_limit else DEFAULT_WALL_LIMIT
        return arm_text(out, known, wall_limit), wall_limit

    runner.ENV_VAR = ENV_VAR
    runner.DONE_FILE = DONE_FILE
    runner.STATUS_FILE = STATUS_FILE
    runner.RUNS_ROOT = RUNS_ROOT
    runner.COPIES_REPORT = False
    runner.arm_text_for = arm_text_for
    runner.judge = functools.partial(judge, checkout=checkout, looks=not plays_a_match(known), hand_pictures=hand_pictures(known) and plays_a_match(known),
                                     look_count=look_count(known))
    runner.show_results = show_results
    return runner.main(rest)


if __name__ == "__main__":
    sys.exit(main())
