#!/usr/bin/env python
"""tools/run_scenario.py: one unattended run in the real game (#1075 slice 1, used by #1283; the story-mission kind is #1368, the story-offer kind #1105), judged by its done file and log.

A wrapper on run_fords_autorun.py, in the way run_long_defeat.py is: it keeps that tool's idle gate, launch recipe, dialog handling,
crash scan and log collection, and swaps in this feature's names, arm file, judge and printer. It arms TAOM_AUTORUN with an arm file
under E:\\Temp\\scenario-runs\\<yyyyMMdd-HHmmss>\\. The game starts a new campaign, runs the wanted days at the wanted speed, writes
autorun_done.txt and quits.

The kind campaign-load (#1075) prints any leftover TAOMAutorun_load_*.sav files at start without deleting them, copies an existing .sav
read-only into Game Saves under a staged name, loads it directly from the main menu without comparing modules, runs the wanted real days
from when the map is ready, quits, and deletes only that copy (retrying up to 10 s if held). A copy that could not be deleted fails the
run. It refuses new-campaign options (--culture, --life-death, --map-tour) and --days 0.

The kind story-mission starts a new campaign, opens one story mission through the dev menu's own click path, waits for the mission to end and
the map to come back, and quits. It runs no campaign days of its own, so --days, --speed and --stall-seconds are refused with it.

The kind story-offer drives the real story offer of the War Chronicle (#1105 slices 3 to 5): the armed console command taom.chronicle_open
opens the event's window on the settled map, the driver presses the offer popup's accept button, picks the wanted option of the menu
taom_story_offer, plays the mission with the bot, clicks Continue and runs taom.war_effects and taom.chronicle_status. --choice fate picks "Let fate decide" and plays
no mission. It refuses --mission, --days and --stall-seconds, as the story-mission kind does, and --speed unless --by-date is given.
With --by-date it arms no open command: the campaign runs on fast forward until the event's window opens on its own day, and the driver
waits for the popup as long as the wall limit. A siege window (hornburg) opens only in the Full War, day 44 by default, so it needs this.

Own arguments (everything else goes to the Fords runner, for example --dry-run, --runs, --wall-limit, --require-idle-minutes):
  --kind campaign-new|campaign-load|story-mission|story-offer   --days N (campaign-new and campaign-load: 1 to 1000, default 3; 0 for campaign-new with --map-tour only)
  --save FILE.sav (campaign-load only, required: existing .sav copied read-only into Game Saves and removed after the game ends)
  --culture ID (new-campaign kinds only, default gondor)
  --speed X (campaign-new, campaign-load, and story-offer with --by-date: above 0, at most 30, default 15)   --scenario LABEL (default the kind)
  --stall-seconds N (campaign-new and campaign-load, default 600)
  --map-tour PLAN.json (campaign-new only: a tour of the map camera after the days, for example tools/map_tours/icons.json. --days is then
  1 by default and may be 0)
  --command LINE (repeatable: a console command run once the map is ready; output in the TAOM log and commands.txt.
  A taom.* command needs cheat_mode = 1 in engine_config.txt, or its output says cheat mode is disabled)
  --after-command LINE (campaign-new and campaign-load only, repeatable: a console command run once when the wanted days are done, before a
  map tour; a run that ends early runs none. For a command that needs days of data, such as taom.print_town_ledger: #1755)
  --mission ID (story-mission only, required: a story mission id of Main/_Module/ModuleData/story_missions/story_missions.json, for
  example helms_deep_defend or helms_deep_attack; an unknown id is refused)
  --by-date (story-offer only: no open command, fast forward at --speed, default 15, until the window opens by its date)
  --event ID --choice defend|attack|fate (story-offer only, both required: a War Chronicle event of war_chronicle.json that has a story block,
  breaking or hornburg; attack needs an event with an attackMission, which both have). --culture decides the sides the offer shows: the
  default gondor is a free people (defend); attack needs an evil one that character creation offers, for example isengard. The sides are read
  as StorySideGate reads them, from execution/alignment.json and the event's defender and first attacker: a culture that file does not list,
  or a choice the culture is never offered (fate needs one side), is refused.
  A taom.* command needs cheat_mode = 1, so the run needs it too: without it the driver ends as offer_refused and the log quotes the refusal.

With --map-tour PLAN.json (campaign-new only, #1709) the game makes a tour of the map camera after the days: it stops the campaign's time,
goes to each stop of the plan at each height and measures the frame with the settlements' models shown and hidden. The plan goes into the arm
file as one line (map_tour=). The run passes only when the tour ended once, with reason=done, and the log holds exactly one shown and one
hidden half of every stop and height of the plan; a hidden half must have hidden models, and none of them shown again. The [MapTour] lines are copied to map_tour.txt in the run folder. The plan's keys: docs/features/map-tour.md.

This tool does not build or deploy: deploy this tree with `pwsh ./build.ps1` first. It reads the checkout (HEAD and the uncommitted files
under the build's own pathspec) once, at launch, with tools/autorun_build.py, and refuses to start when git cannot say.

Exit 0 needs reason=ok, days_run at least days_wanted, the [Check] pass line in the TAOM log, no CrashReport error block, the clean
module unload line, a done file that echoes the armed plan, no arm file warning, a [BuildStamp] that is the checkout as read at
launch (autorun_build.stale_build: the sha is HEAD, no MISMATCH, the .dirty mark agrees with the tree, no uncommitted watched file is newer
than the build), and a game that left by itself. The PASS line names that build. Then the war ledger of the run is saved as ledger.txt in
the run folder.

Exit 0 for campaign-load needs the same conditions with campaign-load.done, real days_run at least days_wanted, no [SaveLoad] failure
for this load, and the staged save copy removed.

Exit 0 for story-mission needs reason=ok, a Won or Lost verdict echoed by the done file for the armed mission, the story done [Check] pass
line, the hosted.boot and ended pass lines of the story mission (a reason=Abandoned end is not one), exactly one [StoryMissions] launching
line (the armed id, autoplay True) and no other launching line, and the same log, crash, unload, arm warning and build conditions. The ended
line must name the row's own side (side=Defending for a defence row, side=Attacking for an attack row, read from the checkout's
story_missions.json). A build
that does not know the kind stays unarmed and writes no done file, so the runner ends it as a 10 minute stall and never calls the judge; the
printers then quote the log's first "not armed:" line. The default wall limit is the campaign-new one plus the mission limit (1200 s, the
arm file's mission_limit_seconds). The driver reads no wall limit for this kind: --wall-limit only moves the runner's give-up time.

Exit 0 for story-offer needs reason=ok, the done [Check] pass line (verdict Won or Lost for defend and attack, "-" for fate) for the armed
event and choice, the offer.shown pass line for the event's story mission, and the common log, crash, unload, arm warning and build
conditions. For defend and attack also the hosted.boot pass line (siege or field, by the mission's row), the ended pass line of the side,
the offer.result pass line and exactly one launching line (the chosen mission, autoplay True). For fate the line the chronicle logs when
the decline lands (a hero story resolves Occurred at once; a fortress window logs the decline) and no launching line at all.

Run:  python tools/run_scenario.py --days 30 --dry-run
      python tools/run_scenario.py --kind campaign-load --save path/to/save.sav --days 3 --dry-run
      python tools/run_scenario.py --map-tour tools/map_tours/icons.json --dry-run
      python tools/run_scenario.py --kind story-offer --event breaking --choice defend --dry-run
      python tools/run_scenario.py --kind story-offer --event breaking --choice attack --culture isengard --dry-run
      python tools/run_scenario.py --kind story-offer --event hornburg --choice defend --by-date --dry-run
      python tools/run_scenario.py --kind story-mission --mission helms_deep_defend --dry-run
      python tools/run_scenario.py --kind story-mission --mission helms_deep_attack --dry-run
Tests: python -m unittest tools.tests.test_run_scenario
"""
import argparse
import collections
import json
import math
import re
import shutil
import subprocess
import sys
import time
from datetime import datetime
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import autorun_build  # noqa: E402
import run_fords_autorun as runner  # noqa: E402
# Imported here, never after main swaps runner.handle_dialogs: run_long_defeat captures the Fords handler at import.
import run_long_defeat as long_defeat  # noqa: E402

ENV_VAR = "TAOM_AUTORUN"
DONE_FILE = "autorun_done.txt"
STATUS_FILE = "autorun_status.txt"
COMMANDS_FILE = "commands.txt"  # ScenarioAutorunDriver.CommandsFile
RUNS_ROOT = r"E:\Temp\scenario-runs"
KIND_CAMPAIGN = "campaign-new"
KIND_LOAD = "campaign-load"
KIND_STORY = "story-mission"
KIND_OFFER = "story-offer"
KINDS = (KIND_CAMPAIGN, KIND_LOAD, KIND_STORY, KIND_OFFER)
CHECK_ID = "taom.autorun.campaign-new.done"
LOAD_CHECK_ID = "taom.autorun.campaign-load.done"
STORY_CHECK_ID = "taom.autorun.story-mission.done"
OFFER_CHECK_ID = "taom.autorun.story-offer.done"  # ScenarioOutcomes.StoryOfferDoneId
PASS_LINE = re.compile(r"\[Check\] id=" + re.escape(CHECK_ID) + r"\s+result=pass\b")
LOAD_PASS_LINE = re.compile(r"\[Check\] id=" + re.escape(LOAD_CHECK_ID) + r"\s+result=pass\b")
SAVE_COPY_PREFIX = "TAOMAutorun_load_"
SAVE_DELETE_RETRY_SECONDS = 10.0
SAVE_DELETE_POLL_SECONDS = 0.5
LOAD_ALLOWANCE_SECONDS = 600
LOAD_STALL_SECONDS = 900
SAVELOAD_LINE = re.compile(r"\[SaveLoad\] seq=\d+ t=\+\d+ms phase=(\w+)\b(.*)")
SAVELOAD_NAME = re.compile(r"\bname='([^']+)'")
DRIVER_LOADING = re.compile(r"\[Autorun\]\[Scenario\] loading save='([^']+)'")
SAVELOAD_FAILURE_PHASES = frozenset({"LoadFailed", "LoadFault", "GraphFault"})
# The same patterns as tools/ingame_checks/1105.toml (a test holds them equal): the boot line, and the end line that names only the three
# ways a run ends by itself, so a reason=Abandoned retreat is not a pass. Matched line by line.
STORY_BOOT_PASS = r"\[Check\] id=taom\.story-missions\.hosted\.boot result=pass deployment_finished=true siege_ai=true main=true friendly=false"
# A mission on a field scene (#1105 slice 2: its row has a "field" block) boots with no siege team AI and says so. The judge anchors both patterns at the line's end, so a
# siege line never passes for a field mission, nor a field line for a siege mission.
STORY_FIELD_BOOT_PASS = (r"\[Check\] id=taom\.story-missions\.hosted\.boot result=pass deployment_finished=true siege_ai=false main=true friendly=false"
                         r" field=true$")
ROOT = Path(__file__).resolve().parent.parent
STORY_MISSIONS_FILE = ROOT / "Main" / "_Module" / "ModuleData" / "story_missions" / "story_missions.json"
STORY_SIDES = {"Defend": "Defending", "Attack": "Attacking"}
CHRONICLE_FILE = ROOT / "Main" / "_Module" / "ModuleData" / "war_chronicle" / "war_chronicle.json"
ALIGNMENT_FILE = ROOT / "Main" / "_Module" / "ModuleData" / "execution" / "alignment.json"
OFFER_CHOICES = ("defend", "attack", "fate")
# The popup needs campaign ticks with time moving (Campaign.Tick runs the tick event only when the campaign dt is above 0); the driver
# holds fast forward at this multiplier while it waits, so as few days as possible pass.
OFFER_SPEED = 1
BY_DATE_DAYS = 120  # the campaign days a --by-date run may take to reach its window: the Full War starts on day 44 by default
OFFER_EVIL_CULTURE = "isengard"  # in cultures.json and alignment.json "evil"


def story_ended_pass(side, must_live=False, verdict=None):
    """The ended line's pass pattern for a row's side (Defending or Attacking), as tools/ingame_checks/1105.toml (Defending) and 1409.toml
    (Attacking) hold it. The verdict is tied to the reason as StoryVerdict.Of maps them: the defence wins by TargetReached and loses by a
    fall (DefendersDead, KeepLost), the attack the reverse. A row that names a hero who must live ("mustLive") can also end by his fall
    (reason=HeroFell), as SurvivalRun.HeroDown ends it. verdict (Won or Lost) narrows the pattern to that verdict."""
    falls = "(DefendersDead|KeepLost" + ("|HeroFell" if must_live else "") + ")"
    reason = {"Won": "TargetReached", "Lost": falls} if side == "Defending" else {"Won": falls, "Lost": "TargetReached"}
    pairs = "|".join(f"{v} side={side} reason={reason[v]}" for v in ("Won", "Lost") if verdict in (None, v))
    return r"\[Check\] id=taom\.story-missions\.ended result=pass verdict=(" + pairs + r") waves=\d+$"


def offer_result_pass(side, hero, verdict=None):
    """The offer.result pass pattern as StoryOfferService.Apply writes the line. What the defence guards is saved when the defending side
    won: the walls are Held, the hero's event is Averted. Otherwise the walls Fell to a taker, or the event Occurred (DeathOwed while the
    engine has not yet granted the hero's death). verdict (Won or Lost) narrows the pattern to that verdict."""
    attacked = side == "Attacking"
    saved, lost = ("Averted", "(Occurred|DeathOwed)") if hero else ("Held", r"Fell taker=\S+")
    cells = "|".join(f"{v} result={saved if (v == 'Won') != attacked else lost}" for v in ("Won", "Lost") if verdict in (None, v))
    return (r"\[Check\] id=taom\.story-missions\.offer\.result result=pass " + ("side=Attacking " if attacked else "") + "verdict=(" + cells + ")"
            + (r" hero=\S+$" if hero else "$"))


def story_rows():
    """{lowercase mission id: "Defending" or "Attacking"} read from this checkout's story_missions.json. An unreadable file is an empty table."""
    try:
        data = json.loads(STORY_MISSIONS_FILE.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return {}
    rows = data.get("missions", []) if isinstance(data, dict) else []
    return {str(row.get("id", "")).lower(): STORY_SIDES[row["side"]] for row in rows if isinstance(row, dict) and row.get("side") in STORY_SIDES}


def story_row(mission):
    """The checkout's row for the story mission id, or an empty dict for an id it does not hold or a file it cannot read."""
    try:
        data = json.loads(STORY_MISSIONS_FILE.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return {}
    rows = data.get("missions", []) if isinstance(data, dict) else []
    wanted = str(mission).strip().lower()
    return next((row for row in rows if isinstance(row, dict) and str(row.get("id", "")).lower() == wanted), {})


def story_field(mission):
    """True when the mission's row has a "field" block (a mission on a field scene), as StoryMissionCatalog.TryField reads it."""
    return isinstance(story_row(mission).get("field"), dict)


def story_must_live(mission):
    """True when the mission's row names a hero who must live, whose fall ends the run with reason=HeroFell."""
    return isinstance(story_row(mission).get("mustLive"), str)


def story_side(mission):
    """"Defending" or "Attacking" for a story mission id of the checkout, None for an id it does not hold."""
    return story_rows().get(str(mission).strip().lower())


def chronicle_stories():
    """{event id: {"story": the event's story block, "hero": True for a hero story, "defender": its defender id, "attackers": its attacker ids}}
    for the events of this checkout's war_chronicle.json that carry a story block. An unreadable file is an empty table."""
    try:
        data = json.loads(CHRONICLE_FILE.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return {}
    events = data.get("events", []) if isinstance(data, dict) else []
    return {str(e.get("id", "")).lower(): {"story": e["story"], "hero": isinstance(e["story"].get("hero"), str),
                                           "defender": str(e.get("defender") or ""), "attackers": [str(a) for a in e.get("attackers") or []]}
            for e in events if isinstance(e, dict) and isinstance(e.get("story"), dict)}


def culture_alignment(culture):
    """"free", "evil" or "neutral" for a culture id of execution/alignment.json, None for an id it does not list or a file it cannot read."""
    try:
        data = json.loads(ALIGNMENT_FILE.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return None
    value = data.get(str(culture).strip().lower()) if isinstance(data, dict) else None
    return value if isinstance(value, str) else None


def offer_sides(player, row):
    """(defend shown, attack shown) for a player of this alignment ("free", "evil" or "neutral") at the event row, as StorySideGate.Choose
    decides it: a side shows when its mission ships and the player's side is not opposed to the defender (defend) or the first attacker
    (attack); neutral is opposed to nobody. A kingdom the table does not list is neutral (AlignmentService.GetSide). The runner cannot know
    the tie rule (a player already in the defender's or an attacker's kingdom never takes the other side): a new campaign has none."""
    def opposed(a, b):
        return a != "neutral" and b != "neutral" and a != b

    defender = culture_alignment(row["defender"]) or "neutral"
    attackers = row.get("attackers") or [""]
    lead = culture_alignment(attackers[0]) or "neutral"
    story = row["story"]
    return (isinstance(story.get("mission"), str) and not opposed(player, defender),
            isinstance(story.get("attackMission"), str) and not opposed(player, lead))


# Both launchers log "[X] launching ..." once per run; a story run holds exactly one such line.
ANY_LAUNCH = re.compile(r"\[(LongDefeat|StoryMissions)\] launching ")
# ScenarioAutorunStart logs this when the arm file is refused; a build that lacks the story kind refuses it.
NOT_ARMED = "[Autorun][Scenario] not armed: "
DEFAULT_MISSION_LIMIT_SECONDS = 1200
UNLOAD_LINE = "[Shutdown] clean module unload"
DEFAULT_DAYS = 3
DEFAULT_CULTURE = "gondor"
DEFAULT_SPEED = 15.0
DEFAULT_STALL_SECONDS = 600
MAX_DAYS = 1000
MAX_SPEED = 30.0
MAP_TOUR_FILE = "map_tour.txt"
MAP_TOUR_CAMERA_SECONDS = 30  # the allowance for one move of the camera; the game gives up after 120 (MapTourMachine.CameraWaitSeconds)
MAP_TOUR_HALF = re.compile(r"\[MapTour\] (stop=.*)")
MAP_TOUR_MIN_FPS = 5        # fewer frames than this in a window is a stall, not a measurement
MAP_TOUR_END = re.compile(r"\[MapTour\] end reason=(\S+)")
LEDGER_FILE = "ledger.txt"
LEDGER_TOOL = Path(__file__).resolve().parent / "analyze_war_ledger.py"
LEDGER_TIMEOUT_SECONDS = 300
# ScenarioAutorunDriver.cs logs every arm file warning with this text (Prefix + "arm file: "); the game then ran a default instead.
ARM_WARNING = "[Autorun][Scenario] arm file: "
RUNNER_OPTIONS = ("Fords runner options this tool passes on: --wall-limit SECONDS (default max(1800, 600 + days * 20), plus 1200 for "
                  "story-mission and story-offer, plus 600 for campaign-load, and with --map-tour the tour's share: for each stop and "
                  f"height the camera's {MAP_TOUR_CAMERA_SECONDS} s, two windows and three waits), --runs N, "
                  "--runs-root DIR, --require-idle-minutes N, --keep-on-crash MINUTES, --dry-run. The Fords match options (factions, maps, "
                  "AI profile) are parsed and ignored; --speed is this tool's campaign speed.")


def days_arg(text):
    try:
        value = int(text)
    except ValueError:
        raise argparse.ArgumentTypeError(f"days must be a whole number from 1 to {MAX_DAYS} (0 with --map-tour), got '{text}'") from None
    if not 0 <= value <= MAX_DAYS:
        raise argparse.ArgumentTypeError(f"days must be from 1 to {MAX_DAYS} (0 with --map-tour), got {value}")
    return value


def speed_arg(text):
    try:
        value = float(text)
    except ValueError:
        raise argparse.ArgumentTypeError(f"speed must be a number above 0 and at most {MAX_SPEED:g}, got '{text}'") from None
    if math.isnan(value) or not 0 < value <= MAX_SPEED:
        raise argparse.ArgumentTypeError(f"speed must be above 0 and at most {MAX_SPEED:g}, got '{text}'")
    return value


def stall_arg(text):
    try:
        value = int(text)
    except ValueError:
        raise argparse.ArgumentTypeError(f"stall seconds must be a whole number above 0, got '{text}'") from None
    if value <= 0:
        raise argparse.ArgumentTypeError(f"stall seconds must be above 0, got {value}")
    return value


def command_arg(text):
    if "\n" in text or "\r" in text or not text.strip():
        raise argparse.ArgumentTypeError("a console command is one non-empty line")
    return text.strip()


def map_tour_arg(text):
    """The plan of a map tour as a dict. The game's own parser judges the values (MapTourPlanParser); this reads what the runner needs of it:
    the number of stops and heights and the seconds, for the wall limit and the judge."""
    try:
        plan = json.loads(Path(text).read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as error:
        raise argparse.ArgumentTypeError(f"the tour plan {text} could not be read: {error}") from None
    if not isinstance(plan, dict) or not all(isinstance(plan.get(key), list) and plan[key] for key in ("stops", "heights")):
        raise argparse.ArgumentTypeError(f"the tour plan {text} needs a list of stops and a list of heights")
    if not all(isinstance(stop, dict) and isinstance(stop.get("name"), str) for stop in plan["stops"]):
        raise argparse.ArgumentTypeError(f"the tour plan {text} has a stop without a name")
    if not all(isinstance(height, (int, float)) and not isinstance(height, bool) for height in plan["heights"]):
        raise argparse.ArgumentTypeError(f"the tour plan {text} has a height that is not a number")
    for key in ("measure_seconds", "settle_seconds"):
        value = plan.get(key)
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not 0 < value < 1000:
            raise argparse.ArgumentTypeError(f"the tour plan {text} needs {key}, a number of seconds")
    return plan


def map_tour_places(plan):
    return len(plan["stops"]) * len(plan["heights"])


def map_tour_seconds(plan):
    """The longest a tour should take: a place has two windows and at most three waits (MapTourMachine)."""
    return map_tour_places(plan) * (MAP_TOUR_CAMERA_SECONDS + 2 * plan["measure_seconds"] + 3 * plan["settle_seconds"])


def save_folder(docs=None):
    """The player's Bannerlord single-player save folder."""
    base = runner.my_documents() if docs is None else Path(docs)
    return base / "Mount and Blade II Bannerlord" / "Game Saves"


def staged_save_name(now=None):
    stamp = (datetime.now() if now is None else now).strftime("%Y%m%d-%H%M%S")
    return f"{SAVE_COPY_PREFIX}{stamp}"


def validate_save_source(path_text):
    """Checks --save before anything runs: must be an existing .sav file. Returns the resolved Path or raises ValueError."""
    raw = (path_text or "").strip()
    if not raw:
        raise ValueError("--kind campaign-load needs --save <path.sav>")
    path = Path(raw)
    if not path.is_file():
        raise ValueError(f"--save '{raw}' does not exist or is not a file")
    if path.suffix.lower() != ".sav":
        raise ValueError(f"--save '{raw}' is not a .sav file")
    return path.resolve()


def stage_save(source, folder, name):
    """Copies source read-only into folder/<name>.sav without overwriting an existing file. Returns the copy Path."""
    src = validate_save_source(str(source))
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    target = folder / f"{name}.sav"
    if target.exists():
        raise FileExistsError(f"staged save already exists: {target}")
    created = False
    try:
        with open(src, "rb") as reader, open(target, "xb") as writer:
            created = True
            shutil.copyfileobj(reader, writer)
    except BaseException:
        if created:
            try:
                target.unlink()
            except OSError:
                pass
        raise
    return target


def leftover_staged_saves(folder):
    """Sorted paths of any TAOMAutorun_load_*.sav files already in folder from an older, killed run; deletes none."""
    path = Path(folder)
    try:
        if not path.is_dir():
            return []
        return sorted(p for p in path.glob(f"{SAVE_COPY_PREFIX}*.sav") if p.is_file())
    except OSError:
        return []


def report_leftover_staged_saves(folder, say=print):
    """Prints every leftover TAOMAutorun_load_*.sav from an older, killed run with the note that they can be deleted by hand; deletes none."""
    found = leftover_staged_saves(folder)
    if not found:
        return found
    for path in found:
        say(f"leftover staged save from an older run: {path}")
    say("these copies can be deleted by hand; this runner deletes none of them")
    return found


def remove_staged_save(target, timeout=None, poll=SAVE_DELETE_POLL_SECONDS, now=None, sleep=None):
    """Deletes only the exact staged copy this runner created, retrying up to timeout seconds while OneDrive or Steam holds the file.
    Returns None on success (or if already absent), else a failure reason with the full path."""
    if target is None:
        return None
    if timeout is None:
        timeout = SAVE_DELETE_RETRY_SECONDS
    if now is None:
        now = time.monotonic
    if sleep is None:
        sleep = time.sleep
    path = Path(target)
    full = path if path.is_absolute() else path.resolve()
    deadline = now() + timeout
    while True:
        try:
            path.unlink()
            return None
        except FileNotFoundError:
            return None
        except OSError as error:
            remaining = deadline - now()
            if remaining <= 0:
                return f"could not remove staged save {full}: {error}"
            sleep(min(poll, remaining))


def attach_cleanup_problem(code, why, cleanup_problem):
    """Attach a staged-save removal failure to the run verdict; a passing run becomes FAIL, and a failing run keeps its first reason first."""
    if cleanup_problem is None:
        return code, why
    if code == 0:
        return 1, cleanup_problem
    return code, f"{why}; {cleanup_problem}"


def build_own_parser():
    parser = argparse.ArgumentParser(description="Run one unattended scenario in the real game: a new campaign, a loaded save, a story mission or a story offer.",
                                     epilog=RUNNER_OPTIONS)
    parser.add_argument("--kind", choices=KINDS, default=KIND_CAMPAIGN, help="the scenario kind (default campaign-new)")
    parser.add_argument("--event", default=None,
                        help="story-offer only, required: the War Chronicle event whose story offer the run takes, for example breaking or hornburg")
    parser.add_argument("--choice", choices=OFFER_CHOICES, default=None,
                        help="story-offer only, required: defend (defend or stand), attack (attack or hunt; needs --culture evil, for example "
                             f"{OFFER_EVIL_CULTURE}) or fate (Let fate decide, no mission)")
    parser.add_argument("--by-date", action="store_true",
                        help="story-offer only: arm no open command; run the campaign on fast forward (--speed, default "
                             f"{DEFAULT_SPEED:g}) until the event's window opens on its own day. A siege window such as hornburg opens only in the "
                             "Full War, so it needs this")
    parser.add_argument("--save", default=None, metavar="FILE.sav",
                        help="campaign-load only, required: path to an existing .sav file to copy and load")
    parser.add_argument("--days", type=days_arg, default=None,
                        help=f"campaign-new and campaign-load: campaign days to run, 1 to {MAX_DAYS} (default {DEFAULT_DAYS}); 0 is for campaign-new with --map-tour only (default 1 with --map-tour)")
    parser.add_argument("--mission", default=None, help="story-mission only, required: the story mission id, for example helms_deep_defend")
    parser.add_argument("--culture", default=None,
                        help=f"new-campaign kinds only: the player's culture id (default {DEFAULT_CULTURE}, a free people; story-offer attack needs an evil one such as {OFFER_EVIL_CULTURE})")
    parser.add_argument("--speed", type=speed_arg, default=None,
                        help=f"campaign-new, campaign-load, and story-offer with --by-date: campaign speed, above 0 and at most {MAX_SPEED:g} (default {DEFAULT_SPEED:g})")
    parser.add_argument("--scenario", default=None, help="label written to the arm and done files (default the kind)")
    parser.add_argument("--command", action="append", default=[], type=command_arg,
                        help="a console command line to run once the map is ready, repeatable; the output goes to the TAOM log and "
                             "commands.txt in the run folder (#1434)")
    parser.add_argument("--after-command", action="append", default=[], type=command_arg,
                        help="campaign-new and campaign-load only: a console command line to run once when the wanted days are done, before a "
                             "map tour, repeatable; a run that ends early runs none. The output goes where --command's goes (#1755)")
    parser.add_argument("--life-death", type=int, choices=(0, 1), default=None,
                        help="campaign-new only: set the Birth and Aging box at character creation (0 off, 1 on) and write the "
                             "taom.autorun.life-death.cycle check when the run ends (#1521)")
    parser.add_argument("--map-tour", type=map_tour_arg, default=None, metavar="PLAN.json",
                        help="campaign-new only: after the days, make a tour of the map camera over the plan's stops and measure the frame with "
                             "the settlements' models shown and hidden, for example tools/map_tours/icons.json (#1709). --days is then 1 by "
                             "default and may be 0")
    parser.add_argument("--stall-seconds", type=stall_arg, default=None,
                        help=f"campaign-new and campaign-load: seconds without campaign progress before the game ends the run (default {DEFAULT_STALL_SECONDS})")
    return parser


def parse_own(argv):
    """(own arguments, the rest for the Fords runner). A bad value exits through argparse with a message that names it."""
    parser = build_own_parser()
    known, rest = parser.parse_known_args(argv)
    if known.kind != KIND_LOAD and known.save is not None:
        parser.error("--save is only for --kind campaign-load")
    if known.kind == KIND_LOAD and known.culture is not None:
        parser.error("--culture is only for a new campaign; --kind campaign-load uses the save's own culture")
    if known.kind != KIND_LOAD and known.culture is None:
        known.culture = DEFAULT_CULTURE
    if known.kind != KIND_OFFER and (known.event is not None or known.choice is not None):
        parser.error("--event and --choice are only for --kind story-offer")
    if known.kind != KIND_OFFER and known.by_date:
        parser.error("--by-date is only for --kind story-offer")
    if known.kind != KIND_CAMPAIGN and known.life_death is not None:
        parser.error("--life-death is only for --kind campaign-new")
    if known.kind != KIND_CAMPAIGN and known.map_tour is not None:
        parser.error("--map-tour is only for --kind campaign-new")
    if known.kind not in (KIND_CAMPAIGN, KIND_LOAD) and known.after_command:
        parser.error("--after-command is only for --kind campaign-new or --kind campaign-load; the story kinds end without campaign days")
    if known.kind == KIND_OFFER:
        parse_offer(parser, known)
    elif known.kind == KIND_STORY:
        if known.days is not None:
            parser.error("--days is only for --kind campaign-new or --kind campaign-load; a story-mission run ends when the map is back")
        if known.mission is None or not known.mission.strip():
            parser.error("--kind story-mission needs --mission <story mission id>")
        for flag, value in (("--speed", known.speed), ("--stall-seconds", known.stall_seconds)):
            if value is not None:
                parser.error(f"{flag} is only for --kind campaign-new or --kind campaign-load; a story-mission run reads neither")
        # The game takes the id in any case and logs the catalog's lowercase id, which the judge and tools/ingame_checks/1368.toml match.
        known.mission = known.mission.strip().lower()
        # The side and the two traits below are read once, here, at launch: the judge uses these values, so an edit of the JSON while the
        # game runs cannot fail a good run.
        rows = story_rows()
        known.side = rows.get(known.mission)
        known.field, known.must_live = story_field(known.mission), story_must_live(known.mission)
        if known.side is None:
            parser.error(f"--mission '{known.mission}' is not a story mission of this checkout"
                         + (f" (known: {', '.join(sorted(rows))})" if rows else f" ({STORY_MISSIONS_FILE} could not be read or holds no row with side Defend or Attack)"))
    elif known.kind == KIND_LOAD:
        if known.mission is not None:
            parser.error("--mission is only for --kind story-mission")
        try:
            known.save = validate_save_source(known.save)
        except ValueError as error:
            parser.error(str(error))
        known.save_name = staged_save_name()
        if known.days is None:
            known.days = DEFAULT_DAYS
        if known.days == 0:
            parser.error("--days 0 is only for --kind campaign-new with --map-tour")
        if known.speed is None:
            known.speed = DEFAULT_SPEED
        if known.stall_seconds is None:
            known.stall_seconds = DEFAULT_STALL_SECONDS
    else:
        if known.mission is not None:
            parser.error("--mission is only for --kind story-mission")
        if known.days is None:
            known.days = DEFAULT_DAYS if known.map_tour is None else 1
        if known.days == 0 and known.map_tour is None:
            parser.error("--days 0 is only for a run with --map-tour")
        if known.speed is None:
            known.speed = DEFAULT_SPEED
        if known.stall_seconds is None:
            known.stall_seconds = DEFAULT_STALL_SECONDS
    if known.scenario is None:
        known.scenario = known.kind
    return known, rest


def parse_offer(parser, known):
    """Checks the story-offer arguments and adds what the arm text and the judge read: event, story, hero, mission (the one the choice launches,
    None for fate), shown_mission (the one the offer.shown line names) and side. All of it is read once here, at launch."""
    for flag, value in (("--days", known.days), ("--stall-seconds", known.stall_seconds)):
        if value is not None:
            parser.error(f"{flag} is only for --kind campaign-new or --kind campaign-load; a story-offer run reads neither")
    if known.speed is not None and not known.by_date:
        parser.error("--speed with --kind story-offer needs --by-date; without it the run holds speed 1 while it waits for the popup")
    if known.mission is not None:
        parser.error("--mission is only for --kind story-mission; a story-offer run takes the event's own mission")
    stories = chronicle_stories()
    event = (known.event or "").strip().lower()
    if not event:
        parser.error("--kind story-offer needs --event <chronicle event id>")
    if known.choice is None:
        parser.error("--kind story-offer needs --choice defend|attack|fate")
    row = stories.get(event)
    if row is None:
        parser.error(f"--event '{event}' is not a story event of this checkout"
                     + (f" (known: {', '.join(sorted(stories))})" if stories else f" ({CHRONICLE_FILE} could not be read or holds no event with a story block)"))
    story = row["story"]
    mission = {"defend": story.get("mission"), "attack": story.get("attackMission"), "fate": None}[known.choice]
    if known.choice != "fate" and not isinstance(mission, str):
        parser.error(f"--choice {known.choice} is not offered by '{event}': its story has no {'attackMission' if known.choice == 'attack' else 'mission'}")
    alignment = culture_alignment(known.culture)
    if alignment is None:
        parser.error(f"--culture '{known.culture}' is not listed in {ALIGNMENT_FILE} (or the file could not be read), so the sides of the offer are unknown")
    defend, attack = offer_sides(alignment, row)
    if not {"defend": defend, "attack": attack, "fate": defend or attack}[known.choice]:
        what = "sees no side of" if known.choice == "fate" else f"is not offered the {known.choice} at"
        parser.error(f"culture {known.culture} ({alignment}) {what} '{event}' (defend={defend}, attack={attack}), so --choice {known.choice} never shows"
                     + (f" (try --culture {OFFER_EVIL_CULTURE})" if known.choice == "attack" else ""))
    known.event = event
    known.story = story
    known.hero = row["hero"]
    known.mission = mission.lower() if mission else None
    known.shown_mission = story.get("mission")
    known.side = story_rows().get(known.mission) if known.mission else None
    known.field, known.must_live = (story_field(known.mission), story_must_live(known.mission)) if known.mission else (False, False)
    wanted = {"defend": "Defending", "attack": "Attacking"}.get(known.choice)
    if wanted and known.side != wanted:
        parser.error(f"story mission '{known.mission}' has side {known.side}, not {wanted} ({STORY_MISSIONS_FILE})")


def default_wall_limit(days, mission_limit=0):
    return max(1800, 600 + days * 20) + mission_limit


def number_text(value):
    return str(int(value)) if float(value).is_integer() else repr(float(value))


def arm_text_for(out, known, args):
    """(arm file text, wall limit). The wall limit is the runner's --wall-limit when given, else computed from the days (campaign-new) or the
    boot allowance plus the mission limit (story-mission and story-offer). For campaign-new the Fords runner stops the process 15 minutes after
    this limit, so the game's own limit trips first. The two story kinds write the key. Their driver reads it only in a --by-date offer run,
    where the wait for the popup is this limit less the mission limit (ScenarioRules.OfferPopupLimit) and the default covers BY_DATE_DAYS of
    campaign. Otherwise --wall-limit only moves the runner's give-up time (this limit plus 15 minutes), which must stay above
    the boot time plus the story phases' own bounds, 2,880 s after the menu: creation 600 (ScenarioRules.CreationWaitSeconds), map 600
    (MapWaitSeconds), four steps of 120 (StoryStepWaitSeconds, or OfferPopupWaitSeconds for the offer's first: menu or popup, open or
    menu, mission seen, return) and the 1200 s mission limit (ScenarioPlan.DefaultMissionLimitSeconds). The story-mission kind writes no days,
    speed or stall seconds: its driver reads none of them. The story-offer kind writes the speed it holds while it waits for the popup."""
    if known.kind == KIND_OFFER:
        # The same steps as the story kind (the popup wait, the menu, the mission seen and the return, four waits of 120 s) and the same 1200 s mission.
        # By date, the popup wait is the days until the window opens: the wall limit covers BY_DATE_DAYS of campaign and the driver waits that long.
        by_date = getattr(known, "by_date", False)
        wall_limit = args.wall_limit if args.wall_limit else default_wall_limit(BY_DATE_DAYS if by_date else DEFAULT_DAYS, DEFAULT_MISSION_LIMIT_SECONDS)
        speed = (known.speed if known.speed is not None else DEFAULT_SPEED) if by_date else OFFER_SPEED
        pairs = [("kind", known.kind), ("out", out), ("scenario", known.scenario), ("event", known.event), ("choice", known.choice),
                 ("mission_limit_seconds", DEFAULT_MISSION_LIMIT_SECONDS), ("culture", known.culture), ("speed", number_text(speed)),
                 ("wall_limit_seconds", number_text(wall_limit)), ("quit", 1)]
        pairs += [("open_by_date", 1)] if by_date else [("command", f"taom.chronicle_open {known.event} confirm")]
        # The effects first, the status last: the status entry is the one the printer shows in its own block; commands.txt holds both.
        pairs += [("command", c) for c in known.command] + [("after", "taom.war_effects"), ("after", "taom.chronicle_status")]
        return "".join(f"{key}={value}\n" for key, value in pairs), wall_limit
    if known.kind == KIND_STORY:
        wall_limit = args.wall_limit if args.wall_limit else default_wall_limit(DEFAULT_DAYS, DEFAULT_MISSION_LIMIT_SECONDS)
        pairs = [("kind", known.kind), ("out", out), ("scenario", known.scenario), ("mission", known.mission),
                 ("mission_limit_seconds", DEFAULT_MISSION_LIMIT_SECONDS), ("culture", known.culture),
                 ("wall_limit_seconds", number_text(wall_limit)), ("quit", 1)] + [("command", c) for c in known.command]
        return "".join(f"{key}={value}\n" for key, value in pairs), wall_limit
    if known.kind == KIND_LOAD:
        wall_limit = args.wall_limit if args.wall_limit else default_wall_limit(known.days, LOAD_ALLOWANCE_SECONDS)
        pairs = [("kind", known.kind), ("out", out), ("scenario", known.scenario), ("save", known.save_name), ("days", known.days),
                 ("speed", number_text(known.speed)), ("stall_seconds", known.stall_seconds),
                 ("wall_limit_seconds", number_text(wall_limit)), ("quit", 1)] + [("command", c) for c in known.command]
        pairs += [("after", c) for c in getattr(known, "after_command", [])]
        return "".join(f"{key}={value}\n" for key, value in pairs), wall_limit
    tour = getattr(known, "map_tour", None)
    wall_limit = args.wall_limit if args.wall_limit else default_wall_limit(known.days) + (map_tour_seconds(tour) if tour else 0)
    pairs = [("kind", known.kind), ("out", out), ("scenario", known.scenario), ("culture", known.culture), ("days", known.days),
             ("speed", number_text(known.speed)), ("stall_seconds", known.stall_seconds),
             ("wall_limit_seconds", number_text(wall_limit)), ("quit", 1)] + [("command", c) for c in known.command]
    pairs += [("after", c) for c in getattr(known, "after_command", [])]
    if getattr(known, "life_death", None) is not None:
        pairs.append(("life_death", known.life_death))
    if tour:
        pairs.append(("map_tour", json.dumps(tour, separators=(",", ":"))))
    return "".join(f"{key}={value}\n" for key, value in pairs), wall_limit


def parse_count(done, key):
    try:
        return int(done.get(key, ""))
    except ValueError:
        return None


def said_verdict(done_pass, lines):
    """The Won or Lost verdict of the first line the done pattern matches (its first group), or None when no line matches."""
    found = next((m for m in (re.search(done_pass, line) for line in lines) if m), None)
    return found.group(1) if found else None


def story_log_problems(log_text, mission, side, field=None, must_live=None):
    """The story kind's log conditions, one reason each. The driver's done line alone could pass a mission the player's own agent walked out
    of (reason=Abandoned reads as a loss), so the story's end line and its boot line are required too, and a run holds one launch only.
    side is the row's side, Defending or Attacking: an end line of the other side is no pass, nor is one whose verdict is not the done
    line's. field and must_live are the row's traits as the launch read them; None reads the checkout (a caller with no armed plan)."""
    lines = log_text.splitlines()
    problems = []
    done_pass = (r"\[Check\] id=" + re.escape(STORY_CHECK_ID) + r" result=pass reason=ok mission=" + re.escape(mission)
                 + r" verdict=(Won|Lost) mission_seconds=\S+ culture=\S+$")
    said = said_verdict(done_pass, lines)
    if said is None:
        problems.append(f"the TAOM log has no [Check] id={STORY_CHECK_ID} result=pass line for mission {mission} with a Won or Lost verdict")
    field = story_field(mission) if field is None else field
    boot = STORY_FIELD_BOOT_PASS if field else STORY_BOOT_PASS + "$"
    if not any(re.search(boot, line) for line in lines):
        problems.append(f"the TAOM log has no taom.story-missions.hosted.boot pass line for a {'field' if field else 'siege'} mission")
    ended = story_ended_pass(side, story_must_live(mission) if must_live is None else must_live, said)
    if not any(re.search(ended, line) for line in lines):
        problems.append(f"the TAOM log has no taom.story-missions.ended pass line with side={side}" + (f" and verdict={said}, as the done line says" if said else "")
                        + " (a reason=Abandoned end is not one, nor a reason that cannot give its verdict)")
    launch = r"\[StoryMissions\] launching \S+ for '" + re.escape(mission) + r"' \(story\d+, autoplay True\)"
    wanted = [line for line in lines if re.search(launch, line)]
    others = [line for line in lines if ANY_LAUNCH.search(line)]
    if len(wanted) != 1 or len(others) != 1:
        problems.append(f"the TAOM log holds {len(wanted)} launching lines for '{mission}' with autoplay True and {len(others)} launching "
                        "lines in all (wanted one and one)")
    return problems


def offer_log_problems(log_text, armed):
    """The story-offer kind's log conditions, one reason each (armed: event, choice, hero, mission, side, field, must_live, shown_mission, as parse_offer set them).
    The offer.shown line names the window's own mission whichever side was chosen; a fate run launches nothing."""
    lines = log_text.splitlines()
    problems = []
    event, choice = armed.event, armed.choice
    verdict = "-" if choice == "fate" else r"(Won|Lost)"
    done_pass = (r"\[Check\] id=" + re.escape(OFFER_CHECK_ID) + r" result=pass reason=ok event=" + re.escape(event) + " choice=" + choice
                 + " verdict=" + verdict + r" mission_seconds=\S+ culture=\S+$")
    said = said_verdict(done_pass, lines) if choice != "fate" else None
    if not any(re.search(done_pass, line) for line in lines):
        problems.append(f"the TAOM log has no [Check] id={OFFER_CHECK_ID} result=pass line for event {event}, choice {choice}"
                        + ("" if choice == "fate" else " and a Won or Lost verdict"))
    shown = r"\[Check\] id=taom\.story-missions\.offer\.shown result=pass mission=" + re.escape(str(armed.shown_mission)) + " "
    if not any(re.search(shown, line) for line in lines):
        problems.append(f"the TAOM log has no taom.story-missions.offer.shown pass line for mission {armed.shown_mission}")
    others = [line for line in lines if ANY_LAUNCH.search(line)]
    if choice == "fate":
        resolved = (r"\[WarChronicle\] '" + re.escape(event) + r"' Occurred on day \d+ \(the player let fate decide" if armed.hero
                    else r"\[WarChronicle\] '" + re.escape(event) + r"': the player let fate decide the story offer\.")
        if not any(re.search(resolved, line) for line in lines):
            problems.append(f"the TAOM log has no [WarChronicle] line that says the decline of '{event}' landed")
        if others:
            problems.append(f"the TAOM log holds {len(others)} launching lines, but a fate run opens no mission")
        return problems
    mission, side = armed.mission, armed.side
    # The traits parse_offer read at launch; an armed plan without them (older callers) reads the checkout.
    field, must_live = getattr(armed, "field", None), getattr(armed, "must_live", None)
    field = story_field(mission) if field is None else field
    boot = STORY_FIELD_BOOT_PASS if field else STORY_BOOT_PASS + "$"
    if not any(re.search(boot, line) for line in lines):
        problems.append(f"the TAOM log has no taom.story-missions.hosted.boot pass line for a {'field' if field else 'siege'} mission")
    same = f" and verdict={said}, as the done line says" if said else ""
    ended = story_ended_pass(side, story_must_live(mission) if must_live is None else must_live, said)
    if not any(re.search(ended, line) for line in lines):
        problems.append(f"the TAOM log has no taom.story-missions.ended pass line with side={side}{same}"
                        " (a reason=Abandoned end is not one, nor a reason that cannot give its verdict)")
    if not any(re.search(offer_result_pass(side, armed.hero, said), line) for line in lines):
        problems.append(f"the TAOM log has no taom.story-missions.offer.result pass line with side={side}{same} and the result that verdict gives"
                        " (the verdict did not reach the chronicle, or the lines contradict each other)")
    launch = r"\[StoryMissions\] launching \S+ for '" + re.escape(mission) + r"' \(story\d+, autoplay True\)"
    wanted = [line for line in lines if re.search(launch, line)]
    if len(wanted) != 1 or len(others) != 1:
        problems.append(f"the TAOM log holds {len(wanted)} launching lines for '{mission}' with autoplay True and {len(others)} launching "
                        "lines in all (wanted one and one)")
    return problems


LIFE_DEATH_ID = "taom.autorun.life-death.cycle"


def life_death_problems(log_text, armed):
    """#1521: a --life-death run needs its own check line, a pass for the value it armed (LifeDeathCheck.cs writes it when the run ends)."""
    want = getattr(armed, "life_death", None) if armed is not None else None
    if want is None:
        return []
    line = re.compile(r"\[Check\] id=" + re.escape(LIFE_DEATH_ID) + r" result=(pass|fail) wanted=" + str(want) + " ")
    hit = next((m for m in map(line.search, log_text.splitlines()) if m), None)
    if hit is None:
        return [f"the TAOM log has no [Check] id={LIFE_DEATH_ID} line for wanted={want}"]
    if hit.group(1) != "pass":
        return [f"the {LIFE_DEATH_ID} check failed: " + hit.string[hit.start():][:200]]
    return []


def map_tour_problems(done, log_text, armed):
    """#1709: a --map-tour run needs one tour that ended with reason=done, in the done file and in the log, and exactly one shown and one hidden
    half for each stop and height of the armed plan. A hidden half counts only when models were hidden and none came back."""
    plan = getattr(armed, "map_tour", None) if armed is not None else None
    if plan is None:
        return []
    problems = []
    if done.get("map_tour") != "done":
        problems.append(f"map_tour={done.get('map_tour', '?')} in the done file (wanted done)")
    ends = MAP_TOUR_END.findall(log_text)
    if ends != ["done"]:
        problems.append("the TAOM log needs one [MapTour] end line, with reason=done; it has " + (", ".join(f"reason={end}" for end in ends) or "none"))
    halves = [dict(word.split("=", 1) for word in line.split() if "=" in word) for line in MAP_TOUR_HALF.findall(log_text)]
    found = collections.Counter(map_tour_half_key(half.get("stop"), half.get("height"), half.get("models")) for half in halves)
    wanted = collections.Counter(map_tour_half_key(stop["name"], height, models) for stop in plan["stops"] for height in plan["heights"]
                                 for models in ("shown", "hidden"))
    for label, difference in (("misses", wanted - found), ("has too many of", found - wanted)):
        if difference:
            problems.append(f"the map tour {label} {sum(difference.values())} measured half(s): " + ", ".join(sorted(difference.elements())[:4]))
    for half in halves:
        if half.get("models") == "hidden" and (half.get("shown_again") != "0" or not re.fullmatch(r"[1-9]\d*", half.get("hidden_models", ""))):
            problems.append(f"the hidden half of {half.get('stop')} at {half.get('height')} is not clean: hidden_models="
                            f"{half.get('hidden_models', '?')} (wanted above 0), shown_again={half.get('shown_again', '?')} (wanted 0)")
        if half.get("models") == "shown" and half.get("hidden_models") != "0":
            problems.append(f"the shown half of {half.get('stop')} at {half.get('height')} has hidden_models={half.get('hidden_models', '?')} (wanted 0)")
        frames = half.get("frames", "")
        if not frames.isdigit() or int(frames) < MAP_TOUR_MIN_FPS * plan["measure_seconds"]:
            problems.append(f"the {half.get('models')} half of {half.get('stop')} at {half.get('height')} has only {frames or '?'} frames in {plan['measure_seconds']} s")
    failed = re.findall(r"\[MapTour\] (.{1,80}?) failed:", log_text)
    if failed:
        problems.append("the tour logged a failure: " + ", ".join(sorted(set(failed))))
    return problems


def map_tour_half_key(stop, height, models):
    """One half as 'dale 15.0 shown'. The game writes a height with one decimal (MapTourLines.Half)."""
    try:
        height = f"{float(height):.1f}"
    except (TypeError, ValueError):
        height = str(height)
    return f"{stop} {height} {models}"


def save_load_problems(log_text, save_name):
    """#1075: any [SaveLoad] failure line belonging to THIS load (LoadFailed, LoadFault, GraphFault, or BehaviorSyncFault dir=load).
    Lines naming another save, nameless lines under another attempt, and save-side faults are ignored."""
    problems = []
    wanted = (save_name or "").lower()
    current = None
    in_save = False
    for line in log_text.splitlines():
        loading = DRIVER_LOADING.search(line)
        if loading:
            current = loading.group(1).lower()
            in_save = False
            continue
        match = SAVELOAD_LINE.search(line)
        if match is None:
            continue
        phase, detail = match.group(1), match.group(2)
        named = SAVELOAD_NAME.search(detail)
        line_name = named.group(1).lower() if named else None
        if phase == "LoadRequested":
            current = line_name
            in_save = False
            continue
        if phase == "LoadDataOk" and line_name:
            current = line_name
            in_save = False
            continue
        if phase == "SaveBegin":
            in_save = True
            continue
        is_load_fault = phase in SAVELOAD_FAILURE_PHASES or (phase == "BehaviorSyncFault" and re.search(r"\bdir=load\b", detail) is not None)
        if not is_load_fault:
            continue
        if line_name is not None:
            belongs = not wanted or line_name == wanted
        else:
            belongs = not in_save and (current is None or not wanted or current == wanted)
        if belongs:
            problems.append("the TAOM log holds a [SaveLoad] failure for this load: " + line.strip()[:200])
    return problems


def save_version_from_log(log_text):
    """The version that wrote the loaded save, from [SaveLoad] phase=ModuleCheck or the driver's loaded/load_failed line, else None."""
    app_version = taom_version = taom_build = None
    for line in (log_text or "").splitlines():
        if "phase=ModuleCheck" in line or "[Autorun][Scenario] loaded " in line or "[Autorun][Scenario] load_failed:" in line:
            m = re.search(r"appVersion='([^']*)'", line)
            if m and m.group(1):
                app_version = m.group(1)
            m = re.search(r"taom='([^']*)'", line)
            if m and m.group(1):
                taom_version = m.group(1)
            m = re.search(r"taomBuild='([^']*)'", line)
            if m and m.group(1):
                taom_build = m.group(1)
            m = re.search(r"modules=\[([^\]]*)\]", line)
            if m:
                tm = re.search(r"\bTAOM:([^;\s]+)", m.group(1))
                if tm:
                    taom_version = tm.group(1)
    parts = []
    if app_version:
        parts.append(f"appVersion={app_version}")
    if taom_version:
        parts.append(f"TAOM={taom_version}")
    if taom_build:
        parts.append(f"taomBuild={taom_build}")
    return " ".join(parts) if parts else None


def judge(done, report_json, log_text=None, armed=None, checkout=None):
    """(exit code, why). Every failed condition adds one reason; the reasons are joined with '; '. armed is the parsed plan the done file
    must echo; checkout is (HEAD sha, {path: mtime}) as main read it with autorun_build.checkout_state() before the game started, which the
    log's [BuildStamp] must match (autorun_build.stale_build). main passes both; a judge called without a checkout fails."""
    if not done:
        return 1, "no done file"
    kind = armed.kind if armed is not None else done.get("kind")
    offer = kind == KIND_OFFER
    story = kind == KIND_STORY
    load = kind == KIND_LOAD
    mission = armed.mission if armed is not None and story else done.get("mission", "")
    problems = []
    if armed is not None:
        if load:
            echoed = [("kind", armed.kind), ("scenario", armed.scenario), ("save", armed.save_name), ("days_wanted", str(armed.days))]
        else:
            echoed = [("kind", armed.kind), ("scenario", armed.scenario), ("culture", armed.culture)]
            if offer:
                echoed += [("event", armed.event), ("choice", armed.choice)]
            else:
                echoed.append(("mission", armed.mission) if story else ("days_wanted", str(armed.days)))
        for key, want in echoed:
            if done.get(key) != want:
                problems.append(f"{key}={done.get(key, '?')} in the done file, but the arm file asked for {want}")
    reason = done.get("reason", "")
    if reason != "ok":
        problems.append(f"reason={reason or '?'} (wanted ok)")
    if story or offer:
        fate = offer and armed is not None and armed.choice == "fate"
        if fate and done.get("verdict") != "-":
            problems.append(f"verdict={done.get('verdict') or '?'} in the done file (a fate run plays no mission: wanted -)")
        elif not fate and done.get("verdict") not in ("Won", "Lost"):
            problems.append(f"verdict={done.get('verdict') or '?'} in the done file (wanted Won or Lost)")
        days_run = days_wanted = None
    else:
        days_run, days_wanted = parse_count(done, "days_run"), parse_count(done, "days_wanted")
        if days_run is None or days_wanted is None:
            problems.append(f"days_run={done.get('days_run', '?')} or days_wanted={done.get('days_wanted', '?')} is not a whole number")
        elif days_run < days_wanted:
            problems.append(f"days_run={days_run} is below days_wanted={days_wanted}")
    if log_text is None:
        problems.append("no TAOM log copy, so the result=pass line and the crash scan could not be checked")
    else:
        if offer:
            if armed is None:
                problems.append("the story-offer kind is judged against the armed plan only")
            else:
                problems.extend(offer_log_problems(log_text, armed))
        elif story:
            # The side parse_own read at launch; a judge called without it (older callers) reads the checkout.
            side = getattr(armed, "side", None) if armed is not None else None
            if side is None:
                side = story_side(mission)
            if side is None:
                problems.append(f"'{mission}' is not a story mission of this checkout, so its side is unknown")
            else:
                problems.extend(story_log_problems(log_text, mission, side, getattr(armed, "field", None), getattr(armed, "must_live", None)))
        elif load:
            if not LOAD_PASS_LINE.search(log_text):
                problems.append(f"the TAOM log has no [Check] id={LOAD_CHECK_ID} result=pass line")
            save_name = armed.save_name if armed is not None else done.get("save")
            problems.extend(save_load_problems(log_text, save_name))
        elif not PASS_LINE.search(log_text):
            problems.append(f"the TAOM log has no [Check] id={CHECK_ID} result=pass line")
        problems.extend(life_death_problems(log_text, armed) + map_tour_problems(done, log_text, armed) if kind == KIND_CAMPAIGN else [])
        # The whole log is this session's (the runner takes the newest log created after launch), and TAOM's load comes before the driver.
        block = runner.crash_report_line(log_text, None)
        if block is not None:
            problems.append("the TAOM log holds a CrashReport block: " + block[:200])
        if UNLOAD_LINE not in log_text:
            problems.append("the log has no clean module unload line")
        warning = next((line for line in log_text.splitlines() if ARM_WARNING in line), None)
        if warning is not None:
            problems.append("the game did not take the arm file as written: " + warning[:200])
    build = None
    if checkout is None:
        problems.append("the checkout was not read at launch, so the build cannot be judged")
    elif log_text is not None:
        problem = autorun_build.stale_build(log_text, *checkout)
        if problem is not None:
            problems.append("the game ran a build that is not this checkout: " + problem)
        else:
            build = autorun_build.build_label(log_text)
    if problems:
        return 1, "; ".join(problems)
    proved = f"build {build}, " if build else ""
    if offer:
        return 0, (f"{proved}reason=ok, event {armed.event} choice {armed.choice} verdict {done['verdict']}, back on the map, pass lines present, "
                   "no CrashReport block, clean unload")
    if story:
        return 0, (f"{proved}reason=ok, mission {mission} verdict {done['verdict']}, back on the map, pass line present, "
                   "no CrashReport block, clean unload")
    if load:
        version = save_version_from_log(log_text) if log_text else None
        wrote = f"save version ({version}), " if version else ""
        return 0, f"{proved}{wrote}reason=ok, {days_run} of {days_wanted} days, pass line present, no SaveLoad failure, no CrashReport block, clean unload"
    return 0, f"{proved}reason=ok, {days_run} of {days_wanted} days, pass line present, no CrashReport block, clean unload"


def run_ledger(log_copy, say):
    """Runs analyze_war_ledger.py on the copied log and prints it; on exit 0 saves ledger.txt beside the log. A failure is reported,
    never fatal, and leaves no ledger.txt."""
    try:
        done = subprocess.run([sys.executable, "-X", "utf8", str(LEDGER_TOOL), str(log_copy)], capture_output=True, text=True,
                              encoding="utf-8", errors="replace", timeout=LEDGER_TIMEOUT_SECONDS)
    except (OSError, subprocess.SubprocessError) as error:
        say(f"war ledger not produced: {error}")
        return
    text = done.stdout + (("\n" + done.stderr) if done.stderr else "")
    print(f"---- war ledger (exit {done.returncode}) ----\n" + text.strip())
    if done.returncode != 0:
        say(f"war ledger tool exited {done.returncode}; no {LEDGER_FILE}: " + text.strip()[:200])
        return
    try:
        (Path(log_copy).parent / LEDGER_FILE).write_text(text, encoding="utf-8")
    except OSError as error:
        say(f"war ledger not saved: {error}")


def say_if_unarmed(text, say):
    """An unarmed build writes no done file and ends as the runner's stall, so the judge never runs for it: the printers name the cause
    from the first 'not armed:' line of the collected log."""
    line = next((line for line in text.splitlines() if NOT_ARMED in line), None)
    if line is not None:
        say("this build did not arm the run: " + line[line.index(NOT_ARMED):][:300])


def show_results(done_text, log_copy, report_json, say):
    print(f"---- {DONE_FILE} ----\n" + done_text.strip())
    if log_copy is None:
        say("no TAOM log copy, so no [Check] lines and no war ledger")
        return
    text = Path(log_copy).read_text(encoding="utf-8", errors="replace")
    say_if_unarmed(text, say)
    print("---- [Check] lines of the log ----")
    for line in text.splitlines():
        if "[Check] id=taom.autorun." in line:
            print(line)
    stamp = [line for line in text.splitlines() if "[BuildStamp]" in line]
    print(stamp[0] if stamp else "no [BuildStamp] line")
    say("clean module unload line: " + ("present" if UNLOAD_LINE in text else "ABSENT"))
    version = save_version_from_log(text)
    if version:
        say("save version: " + version)
    show_commands(Path(log_copy).parent, say)
    show_map_tour(text, Path(log_copy).parent, say)
    run_ledger(log_copy, say)


def show_map_tour(log_text, folder, say):
    """Copies the [MapTour] lines of the log into map_tour.txt and prints them, when the run made a map tour (#1709). A failure is reported."""
    lines = [line[line.index("[MapTour] "):] for line in log_text.splitlines() if "[MapTour] " in line]
    if not lines:
        return
    text = "\n".join(lines) + "\n"
    print(f"---- {MAP_TOUR_FILE} ----\n" + text.strip())
    try:
        (Path(folder) / MAP_TOUR_FILE).write_text(text, encoding="utf-8")
    except OSError as error:
        say(f"map tour lines not saved: {error}")


def show_commands(folder, say):
    """Prints commands.txt, the armed console commands' output, when the run wrote one (#1434)."""
    path = Path(folder) / COMMANDS_FILE
    if path.is_file():
        print(f"---- {COMMANDS_FILE} ----\n" + path.read_text(encoding="utf-8", errors="replace").strip())
        return
    arm = Path(folder) / "arm.txt"
    armed = "\n" + arm.read_text(encoding="utf-8", errors="replace") if arm.is_file() else ""
    if "\ncommand=" in armed:
        say(f"the arm file asked for console commands, but the run wrote no {COMMANDS_FILE}")
    elif "\nafter=" in armed:
        say(f"the arm file asked for console commands at the end of the run, but the run wrote no {COMMANDS_FILE}; "
            "they run only when the run reaches its end")


def show_story_results(done_text, log_copy, report_json, say):
    """The story kind's printer: the done file, the driver's and the story's [Check] lines, the launch line and the build stamp. It runs no
    war ledger: a story run plays no campaign days."""
    print(f"---- {DONE_FILE} ----\n" + done_text.strip())
    if log_copy is None:
        say("no TAOM log copy, so no [Check] lines")
        return
    text = Path(log_copy).read_text(encoding="utf-8", errors="replace")
    say_if_unarmed(text, say)
    print("---- [Check] and launch lines of the log ----")
    for line in text.splitlines():
        if "[Check] id=taom.autorun." in line or "[Check] id=taom.story-missions." in line or ANY_LAUNCH.search(line):
            print(line)
    stamp = [line for line in text.splitlines() if "[BuildStamp]" in line]
    print(stamp[0] if stamp else "no [BuildStamp] line")
    say("clean module unload line: " + ("present" if UNLOAD_LINE in text else "ABSENT"))
    show_commands(Path(log_copy).parent, say)


# ScenarioAutorunDriver logs one warning per refused run: "[Autorun][Scenario] <reason>: <why> open_menu=<id>".
DRIVER_REFUSAL = re.compile(r"\[Autorun\]\[Scenario\] (offer_\w+|return_failed|mission_\w+|tick failed in )")
LOG_STAMP = re.compile(r"^\[\d{4}-\d\d-\d\d ")


def status_block(text):
    """The driver logs each console command as one entry, its output on the lines after it; this returns the taom.chronicle_status entry
    (the command line and the lines up to the next timestamped log line), or an empty list."""
    lines = text.splitlines()
    for index, line in enumerate(lines):
        if "[Autorun][Scenario] command taom.chronicle_status" in line:
            block = [line]
            for follow in lines[index + 1:]:
                if LOG_STAMP.match(follow):
                    break
                block.append(follow)
            return block
    return []


def show_offer_results(done_text, log_copy, report_json, say):
    """The story-offer kind's printer: the done file, the driver's and the story's [Check] lines, the launch line, the chronicle's own lines
    for the event, the driver's refusal warning (offer_refused, offer_not_shown, return_failed or a mission_ reason, with its cause), the
    chronicle_status output and the build stamp. It runs no war ledger: an offer run plays no campaign days."""
    print(f"---- {DONE_FILE} ----\n" + done_text.strip())
    if log_copy is None:
        say("no TAOM log copy, so no [Check] lines")
        return
    text = Path(log_copy).read_text(encoding="utf-8", errors="replace")
    say_if_unarmed(text, say)
    found = re.search(r"^event=(\S+)", done_text, re.MULTILINE)
    chronicle = f"[WarChronicle] '{found.group(1)}'" if found else "[WarChronicle] '"
    print("---- [Check], launch and chronicle lines of the log ----")
    for line in text.splitlines():
        if ("[Check] id=taom.autorun." in line or "[Check] id=taom.story-missions." in line or ANY_LAUNCH.search(line)
                or chronicle in line or DRIVER_REFUSAL.search(line)):
            print(line)
    block = status_block(text)
    print("---- taom.chronicle_status ----\n" + ("\n".join(block) if block else "no taom.chronicle_status entry in the log"))
    stamp = [line for line in text.splitlines() if "[BuildStamp]" in line]
    print(stamp[0] if stamp else "no [BuildStamp] line")
    say("clean module unload line: " + ("present" if UNLOAD_LINE in text else "ABSENT"))
    show_commands(Path(log_copy).parent, say)


def main(argv=None):
    known, rest = parse_own(argv)

    def armed_text(out, args):
        return arm_text_for(str(out), known, args)

    runner.ENV_VAR = ENV_VAR
    runner.DONE_FILE = DONE_FILE
    runner.STATUS_FILE = STATUS_FILE
    runner.RUNS_ROOT = RUNS_ROOT
    runner.arm_text_for = armed_text
    # Read once, before the game starts: a commit or an edit made during the run is not the deployed build.
    checkout, refusal = autorun_build.read_checkout_for_launch()
    if refusal:
        print(refusal)
        return 1
    runner.judge = lambda done, report_json, log_text=None: judge(done, report_json, log_text, known, checkout)
    if known.kind in (KIND_STORY, KIND_OFFER):
        # Helm's Deep can stop its load at the terrain shader dialog, which the Long Defeat runner's handler presses Cancel on.
        runner.handle_dialogs = long_defeat.handle_dialogs
        runner.show_results = show_story_results if known.kind == KIND_STORY else show_offer_results
    else:
        runner.show_results = show_results
    if known.kind != KIND_LOAD:
        return runner.main(rest)

    report_leftover_staged_saves(save_folder())
    orig_run_once = runner.run_once
    orig_stall = runner.STALL_SECONDS
    orig_final_verdict = runner.final_verdict
    runner.STALL_SECONDS = max(orig_stall, LOAD_STALL_SECONDS)
    cleanup_state = {"staged": None, "handled": False, "problem": None}

    def cleanup_staged():
        if cleanup_state["handled"]:
            return cleanup_state["problem"]
        cleanup_state["handled"] = True
        cleanup_state["problem"] = remove_staged_save(cleanup_state["staged"])
        return cleanup_state["problem"]

    def load_final_verdict(judged, crash, game_alive, exit_code=None):
        code, why = orig_final_verdict(judged, crash, game_alive, exit_code)
        return attach_cleanup_problem(code, why, cleanup_staged())

    def load_run_once(args, game, modules):
        folder = save_folder()
        try:
            staged = stage_save(known.save, folder, known.save_name)
        except (OSError, ValueError) as error:
            print(f"cannot stage save: {error}")
            return 1
        cleanup_state["staged"] = staged
        cleanup_state["handled"] = False
        cleanup_state["problem"] = None
        try:
            code = orig_run_once(args, game, modules)
        finally:
            if not cleanup_state["handled"]:
                problem = cleanup_staged()
                if problem:
                    print(f"FAIL: {problem}")
            known.save_name = staged_save_name()
        if cleanup_state["problem"] and code == 0:
            return 1
        return code

    runner.run_once = load_run_once
    runner.final_verdict = load_final_verdict
    try:
        return runner.main(rest)
    finally:
        runner.run_once = orig_run_once
        runner.final_verdict = orig_final_verdict
        runner.STALL_SECONDS = orig_stall


if __name__ == "__main__":
    sys.exit(main())
