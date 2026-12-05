#!/usr/bin/env python
"""Run the field trial of the Seat of Seeing and Marshal's Word (build-spec section 12) in the real game with nobody at the keyboard.

Run:  python tools/run_command_trial.py [--scene battle_terrain_a] [--live-limit S] [--steps enter,fly,...]
                                        [--require-idle-minutes N] [--keep-on-crash S] [--dry-run]

Deploy the tree under test with ./build.ps1 first: a build without the trial idles at the main menu, and the run ends as a stall after
10 minutes. The game plays one custom battle by itself (see docs/features/seat-of-seeing.md, "Field trial"), presses the Seat's own
controls in order, and writes one line per step:

    [SeatTrial] step=<name> result=<PASS|FAIL> <facts>

Exit 0 means every step in --steps has a PASS line and no FAIL line, the done file says reason=final, the log has no CrashReport block,
no failed Seat, Marshal's Word, crew seat, stamina or troop roles check line, no [ERROR] line of the Seat or its trial (a Seat patch that failed to apply and the thread guard's
line for a trial or Seat site count), no [ERROR] line of Marshal's Word (a hotkey registration that failed, a session that could not start, a patch
class of its category that failed or was skipped, the Patch_MissionTime_MarshalsWord category that failed to apply (the two thrower patches), the thrower stand that failed, the order panel's registration failure, the spacing repair's degraded method, and the thread guard's line for one of its adapters' sites), and a clean module unload line, the game left by itself, and the log's [BuildStamp] is this checkout, read once at launch before the game starts
(tools/autorun_build.py, shared with run_scenario.py and run_long_defeat.py): the stamp's sha is HEAD, no tier of the stamp says MISMATCH, its .dirty mark agrees with the tree (dirty with uncommitted files,
clean without), and no uncommitted file under the build's own pathspec (autorun_build.WATCHED_PATHS) is newer than the stamp's build time. A deploy made before the last edit fails the run when
the edited file is still uncommitted (docs/features/seat-of-seeing.md names the cases only a content hash in the stamp could close),
and the PASS text names the build that was judged and the [Session] swallowed counts. A commit or an edit made while the game runs is not read, so it cannot fail a good run. Exit 1 is any failure, including a preflight refusal or an unreadable git at launch (nothing is started); exit
2 is a bad argument; a --dry-run that exits 0 only means the preflight passed. A person still looks at the hud_*.png pictures the run
saves.

A run with no --steps arms every step, the Seat's and Marshal's Word's together, in ONE battle. Prove each stage by its subset; the Seat's rows ran in one battle once.
Marshal's Word's do not all fit it, because the battle runs out of time and soldiers before the volley and mark steps (docs/features/marshals-word.md, "How to verify in game",
lists the subsets). Run each Marshal's Word subset with its own --steps list, one battle each.

The crew steps (#1503) are not in that list: --steps enter,crew_mumakil,crew_howdah fields one mumakil and two war elephants in the player's army,
keeps the Seat's view to an archer of each beast in turn and saves hud_crew_*.png pictures (docs/features/mumakil.md, "The crew steps of the command trial").
A failed taom.crew-seats check line fails the run.

The spider step (#1541) is not in that list either: --steps enter,spider_gaits fields twelve spider riders in the player's army against 300 melee orcs, holds the army, charges it,
holds it again while the Seat follows one rider, saves hud_spider_gaits_*.png pictures and reports the mounts' speeds (docs/features/spider.md, "The spider gait step of the command trial").

The warg step (#1563) is not in that list either: --steps enter,warg_gaits adds twelve warg riders to the player's army against 300 melee orcs, holds the army,
charges it and reports the wargs' top speed, speed limit and scale beside the horsemen's top speed. It cannot see which gait clip
plays, so a PASS means the wargs ran, not that their gaits are right (docs/reference/lotrlome-warg-gait-changes.md).

The chariot step is not in that list either: --steps enter,chariot_gaits adds six Wainrider Warlord chariot riders to the player's army against 300 melee orcs, holds the army,
charges it, holds it again while the Seat follows one rider from close by, saves hud_chariot_gaits_*.png pictures and reports the team's speeds and which skeleton the mount
used (skeleton, monster, visual, bones, scale). It names the troop, never a mount item: edit the deployed troop's Horse and HorseHarness to test another team
(docs/features/chariot.md, "The chariot gait step of the command trial").

The stamina steps (#1506) are not in that list either: --steps stamina_gate,stamina_walk,stamina_fight (stamina_gate alone, or with either or both of the others) turns the stamina rules on
for the run, fields 300 orc fighters against the player's army and forces bands on soldiers (docs/features/stamina.md, "The stamina steps of the command
trial"). They run beside no step of another feature. A failed taom.stamina.* check line or an [ERROR] line of the stamina feature fails every run of
this tool, a Seat, Marshal's Word or crew run too: the stamina mission logic and its patch load in every mission.

The roles steps (#1649) are not in that list either. --steps roles_outnumbered (#1652, alone, or with enter, and never beside roles_battle) fields 60 Gundabad shieldbearers and berserkers against
180 Rohirrim on foot, orders the charge, watches about 120 real seconds or until the player's side has lost 80 percent or the enemy 70, saves hud_roles_outnumbered.png and reports whether the
team board read the player's side as outnumbered and a dynamic rule changed blows. --steps roles_battle (alone, or with enter) fields 150 Gundabad troops of every role against 150 Rohirrim,
turns Enable Troop Roles and Role Formations For Your Troops on in memory for the run, orders the player's army to charge, watches about 150 real seconds or until a side has lost 70 percent,
saves hud_roles_start.png and hud_roles_fight.png and reports the Troop Roles counts (docs/features/troop-roles.md, "The command trial step"). A failed taom.troop-roles.* check line fails every run
of this tool, a Seat, Marshal's Word, crew or stamina run too: the Troop Roles mission logic loads in every mission.

The roles_thousand step (#1649, alone, or with enter, and never beside another roles step) measures the frame time of a large battle: it fields 500 Gundabad troops of every role against
500 Rohirrim, turns Large Battles and the Troop Roles switches on in memory for the run, so that the whole field stands at the start whatever the Battle Size option says, takes
hud_roles_thousand.png, orders the charge two seconds later and counts the length of every frame, by a stopwatch of its own, for about 120 real seconds or until a side has lost 70 percent. Its line reports frames, fps, frame_mean_ms, frame_p50_ms, frame_p95_ms,
frame_p99_ms, frame_slowest_ms, frame_slowest_at (seconds after the charge), frames_over_33ms, soldiers_peak and soldiers_mean. roles_thousand_off is its control: the same armies and the same watch with every Troop Roles switch
off in memory. Run each in a game of its own and compare the two lines: the difference is the cost of the feature. Each passes when it measured the state its name says and the field
held 900 soldiers; no frame time fails a step.

The roles_full step (#1690, the same rules) is that watch over the largest field the default slot budget of Large Battles holds: 950 Gundabad troops against 900 Rohirrim, all of them
with a role effect. It passes when the field held 1,700 soldiers. Its control is a run of the same step with every effect row (bleed, sunder, stun,
puncture, suppress, demoralize, slow, wheels, unsteady, chargeDefence, fearless, reckless, poison, poisonBlade, hearten) and the careers block taken out of the deployed troop_roles.json. The option Enable Role Effects is no control: a trial reads it as on. The step's line says which one
a run was: effects=on or effects=off.

The warg_full step (#1717, the same rules, alone or with enter, and never beside another roles step) is that watch with beasts among the soldiers: 180 Nurn Warg Raiders and 700 Mordor orcs on foot against 880 Rohirrim
on foot, with the slot total of roles_full. It turns the tick profiler on in its full mode for the run (the arm comes before the game starts, so the install reads it), so the [TickProfile] lines name each behaviour, and
once a second it counts the live wargs and the bites; every 5 real seconds it writes a [SeatTrial] warg_window line with the frame time, the live wargs and the bites of that window. It passes when the watch had frames, the field
held 1,620 soldiers, 150 wargs stood on it and they bit. The run fails when the log holds no [TickProfile] line that names BehaviorTreeMissionLogic (the profiler was not armed, so the run cannot show where the frame went) or holds an [ERROR] line of the wargs ([Warg]).
tools/warg_scan_windows.py sets the windows after the first bite beside the [TickProfile] and [MissionPerf] lines of the same seconds. Run it on a build before the warg scan change (#1717) and on one after, each in a game of its own.

The roles_show step (alone: enter leaves the view in the Seat, where the crosshair plate never shows) films and pictures the battle interface: it fields 220 Gondor troops with a Fountain Guard hero against 270 Gundabad troops, opens the order panel twice, lets the hero fight on the AI while aiming at the nearest enemy and keeping him alive, pauses on player control to look at nearby soldiers for the crosshair plate, saves hud_roles_show_*.png pictures and passes when the hero held at least two effects at once, focused a soldier within 10 m for at least a second and opened the panel twice.

The roles_spears step (#1652 slice 10, alone, or with enter, and never beside another roles step) measures the reach trait: it fields 60 Gundabad Spearmen against 60 Rohan foot swordsmen, orders the charge,
watches about 90 real seconds or until a side has lost 70 percent, saves hud_roles_spears.png and reports reach_thrusts, reach_asks and reach_knockbacks. It is a measurement: it passes when it ran
(reach_thrusts above 0), and reach_knockbacks is reported, not required (docs/features/troop-roles.md, "Spears that matter: set spear and reach (#1652)").

The roles_screen step (#1649, alone, or with enter, and never beside another roles step) measures the AI side of the spear behaviour, which never runs for the player's side: the player fields 60 Rohan
riders (culture vlandia) against 40 Gundabad spearmen and 30 Gundabad archers (culture gundabad) on the AI side, orders the charge, watches about 100 real seconds or until a side has lost 70 percent,
saves hud_roles_screen.png 25 seconds after the charge and reports ai_screens, ai_braces, ai_rings (the screens that were a ring), set_blows, rears and bonus, and how many of the enemy archers stood at the start and the end (archers_start,
archers_left). It is a measurement: it passes when the mission was live and the AI placed a screen or formed a brace (ai_screens plus ai_braces above 0); why=ai_idle names a run where it did neither.

The slow probe (#1690, alone, or with enter, and never beside another roles step) asks whether an AI rider's horse runs slower when its speed falls in mid-battle: --steps roles_slow fields the armies of
roles_screen, gives the mounts of 60 riders a slow of 0, 20, 30 and 50 percent in four groups, charges twice (the engine's formation speed limiter on, then off), slows the free group at the gallop and
times the fall, and writes slow_write, slow_rest, slow_row, slow_brake and slow_refresh lines. It is a measurement: it passes when it is complete and valid, whatever the speeds are
(docs/reference/unattended-game-runs.md, "The slow probe").

The brace probe (#1652 slice 10) comes after it in the rows list: --steps brace_probe (alone, or with enter, and never beside another step) fields 40 Gundabad war-pikes with no shield against 40 Rohirrim riders, orders
the player's army to hold in a line, arms 12 of the pikemen through their AI input when the nearest rider is within 40 m, holds them for 6 real seconds, saves hud_brace_probe.png and reports how many could brace,
were asked to, held the bracing usage, met the passive usage conditions and played the passive usage action, and what the AI showed alone before the arming (pre_*) and at the last look
(end_usage_is_brace). It is an experiment: it passes when the probe ran, whatever the counts are (docs/features/troop-roles.md, "The brace probe (#1652 slice 10, an experiment)").
--steps brace_probe_spear is the same experiment with 40 Gundabad spearmen, whose bracing usage is an alternative one, and it too runs alone or beside enter and never beside another roles step.

The duel step (#1670, alone, or with enter, and never beside another step) fights troop A against troop B for the balance runs: --steps roles_duel --duel <a>,<count>,<b>,<count>[,player|enemy[,charge|wall]].
The fifth word is the side A stands on (default player); a sixth word wall puts A in Shield Wall at its own place while B charges (#1738, #1740; default charge). Repeat --duel for more battles: they run one after the other in one game (#1678), each in a mission of its own, and the arm file has one duel
line for each. Each count is a whole number from 1 to 99. The game fields the two troops alone, moves the hero behind his own side and out of every count, orders both sides to charge, watches until
a side has no fighting man left or 150 mission seconds, and writes one line with both sides' numbers for each battle. --fixed-step-ms N makes every frame add N mission milliseconds, so the battle runs
as fast as the PC draws frames, and --no-draw leaves the scene out of the frames. The wrapper refuses the step without a battle, and these flags without the step; the game refuses an id it does not
have with a FAIL line (why=refused) and goes on to the next battle. The judge wants one line of each step for each battle. The runner's deadline grows by one live limit for each battle after the first.
tools/run_troop_duels.py runs a list of pairs through this wrapper (docs/reference/unattended-game-runs.md, "The duel step and the duel runner").

The mesh probe step (#1676) asks the real game for named metameshes and pictures them: --steps enter,mesh_probe --mesh-probe name1,name2 [--mesh-probe-absent name3] writes the names into the arm file (keys
mesh_probe and mesh_probe_absent). It runs in the usual battle, beside enter. The game asks the engine for each name with no error popup, puts each metamesh it finds on an entity of its own in a row in front of
the camera, saves hud_mesh_probe.png and removes the entities. It passes only when every --mesh-probe name exists and was put on an entity (the picture shows whether it draws), and every --mesh-probe-absent name (a control: a name no package defines, which
proves the lookup can miss) is not found. The wrapper refuses the step without a name, a name in both lists, a name that is not ASCII letters, digits, `_`, `.` and `-`, and either flag without the step (docs/features/kitless-mesh-export.md,
"The mesh probe step").
--mesh-probe-levels N (1 to 8) shows each metamesh that exists once for each of its authored distance versions (LODs), up to N: copy k is drawn at its level number (its lod bias, on an entity whose enforced maximum level is 0, so the
bias alone names the level at any distance) in a row, scaled so that its largest side is about 2 m. The line then also reports the authored levels of each name, the meshes, faces and default-material meshes of each, the scale and the
levels left out (not_shown) when N is smaller than a name has (arm key mesh_probe_levels). --mesh-probe-min-levels M (1 to 8) fails the step, with reason=levels, when a name has fewer authored levels than M, and reads the levels with no copies
when --mesh-probe-levels is not given (arm key mesh_probe_min_levels). With either flag the step also fails with reason=levels when level 0 has no mesh, a name has no authored level, or an authored level has no face, and with reason=material
when any mesh has no material or the engine's default one, unless its name is in --mesh-probe-allow-default (a comma list, or the flag repeated; arm key mesh_probe_allow_default; every name must be in --mesh-probe). All three flags need --mesh-probe.

The far_cost step (docs/features/mission-perf-heartbeat.md, "The far_cost step") fields the 950 against 900 armies of roles_full with AI paused and the Seat camera fixed (--steps far_cost, alone or with enter),
times 41 windows (five rounds of A S A L A H30 A H0 plus a closing A, 8 s each with the first 2 s dropped), defaults --live-limit to 540 s, copies engine_config.txt before the start and, after the game ends in any way
once no game process of this run is alive, atomically writes those bytes back whenever the file differs (logging one line with the first differing option without failing the run by that alone; a restore failure fails the run
and names engine_config.before.txt in the run folder), and prints each arm's difference to the mean of its two neighbouring A windows (by window number) with the A spread (the sample stdev of the A residuals, each A window n
minus the mean of A windows n - 2 and n + 2, which leaves out a slow drift over the battle), "no change on this PC" naming the options and their values when an arm lowers nothing, and "no difference" below twice that spread.

The helmets steps (#1728, docs/features/skeleton-buffer-guard.md, "The helmets_full steps") field 1,500 Erebor dwarf foot soldiers with helmets on each side with Host Size Limit raised in memory to 4,080 slots
and Large Battles at 3,400 slots. --steps helmets_full_off (forces budget off via HelmetFitTrial.Override) and --steps helmets_full (forces budget on via HelmetFitTrial.Override) can run alone or together in one launch (--steps helmets_full_off,helmets_full),
taking two pre-fight pictures (12 m in front of the first row at head height, and 40 m up) and two fight pictures over a 90 s battle. In helmets_full only, after the pre-fight pictures and before the charge, the step logs [SeatTrial] helmets_pause begin, pauses the battle for 65 s via MBCommon.PauseGameEngine and GameStateManager.RegisterActiveStateDisableRequest (the Escape menu's two engine calls), undoes both, logs [SeatTrial] helmets_pause end seconds=<n>, and waits for one mission tick; both steps report pause_seconds=<n> and stall_sampler=on|off. The runner fails if fewer than 2,900 soldiers stood at start, and for helmets_full also fails when
Patch191 fails to apply or is skipped, Patch191 logs that the helmet fit budget is off, taom.skeleton-buffer.helmet-budget reports result=fail, the log has no taom.skeleton-buffer.helmet-budget result=pass line (a skip is no proof), the log lacks helmets_pause begin or helmets_pause end, any [MissionStall] line appears after helmets_pause begin, the end line reports under 65 s or disagrees with the step's pause_seconds, Patch91 fails to apply or is skipped, or the step does not report stall_sampler=on (a helmets_full_off-only run needs none of these). It reports soldiers alive at start, pause seconds, [MissionStall] line count, all [SkeletonBuffer] log lines, battle FPS,
and picture paths without judging the pictures. Known limit: the pause proves that a disabled game state silences [MissionStall]; it cannot prove that a real freeze still speaks.

This reuses the Fords runner (tools/run_fords_autorun.py): its preflight, idle gate, launch recipe, dialog handling, crash scan and
log collection. It only changes the arm variable, the done and status files, the arm text and the judge. The standing permission
and its gate are in docs/reference/unattended-game-runs.md. A builder never launches this; the orchestrator does.
"""
import argparse
import functools
import math
import os
import re
import statistics
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import autorun_build  # noqa: E402
import run_fords_autorun as runner  # noqa: E402

ENV_VAR = "TAOM_COMMAND_TRIAL"
DONE_FILE = "command_trial_done.txt"
STATUS_FILE = "command_trial_status.txt"
RUNS_ROOT = r"E:\Temp\command-trial-runs"

DEFAULT_SCENE = "battle_terrain_a"
DEFAULT_LIVE_LIMIT = 420
FAR_COST_LIVE_LIMIT = 540

# The step names of Main/Features/SeatOfSeeing/Domain/SeatTrialRows.cs, in its order. A later Seat stage adds its rows to both; another
# feature adds a tuple of its own beside this one and joins it into STEPS, each tied to its row list by a test.
SEAT_STEPS = (
    "refuse_in_deployment",
    "enter",
    "fly",
    "hero_stands",
    "leave_glide",
    "reenter_keeps_height",
    "cursor_with_panel",
    "focus_follows_cursor",
    "keep_panel_reopens",
    "hide_bars_restored",
    "keep_to_soldier",
    "keep_to_company",
    "let_go_on_death",
    "fight_on",
    "morale_held",
    "back_to_stand",
    "pause_flies",
    "slow",
    "fast",
    "adopt_flag",
    "speed_cleared",
    "rise_with_panel",
    "sink_on_close",
    "panel_click_card",
    "panel_click_order",
    "edge_pan",
    "rotate_pivot",
    "zoom_smooth",
    "select_click",
    "select_shift",
    "move_right_click",
    "drag_facing",
    "charge_enemy",
    "queue_with_mouse",
    "select_box",
    "transfer_ctrl_number",
    "hero_falls",
    "take_soldier",
)
# The step names of Main/Features/MarshalsWord/Domain/MarshalTrialRows.cs, in its order.
MARSHAL_STEPS = (
    "queue_two_moves",
    "direct_order_clears",
    "array_keeps_offsets",
    "arrive_together",
    "volley_holds",
    "volley_looses",
    "mark_keeps_order",
    "outline_clears",
    "volley_massed",
    "square_side_kept",
    "spacing_one_rider",
    "hold_line_proof",
    "hold_line_slot",
    "hold_line_strike",
    "hold_line_flag",
    "advance_throwers",
    "advance_throwers_vanilla",
)
STEPS = SEAT_STEPS + MARSHAL_STEPS
# The crew steps (#1503), the step names of Main/Features/Elephant/CrewTrialRows.cs: a custom battle with one mumakil and two war elephants in the
# player's army. They run only when --steps names them, because the other steps were proved in a battle with no beast on the field.
CREW_STEPS = ("crew_mumakil", "crew_howdah")
# The stamina steps (#1506), the step names of Main/Features/Stamina/Domain/StaminaTrialRows.cs: 300 orc fighters against the player's army, with the stamina
# rules switched on for the run. They run only when --steps names them, in a battle of their own.
STAMINA_STEPS = ("stamina_gate", "stamina_walk", "stamina_fight")
# The spider step (#1541), the step name of Main/Features/Spider/SpiderTrialRows.cs: twelve spider riders in the player's army against the crew battle's melee enemy,
# held, charged and held again while the Seat follows one of them. It runs only when --steps names it, beside enter and no other step.
SPIDER_STEPS = ("spider_gaits",)
# The warg step (#1563), the step name of Main/Features/Warg/WargTrialRows.cs: twelve warg riders beside the army's horsemen against the crew battle's melee enemy,
# held and charged. It runs only when --steps names it, beside enter and no other step.
WARG_STEPS = ("warg_gaits",)
# The roles steps (#1649, #1652), the step names of Main/Features/TroopRoles/RolesTrialRows.cs: roles_battle fields 150 Gundabad troops of every role against 150 Rohirrim, and
# roles_outnumbered 60 Gundabad shieldbearers and berserkers against 180 Rohirrim on foot; each is charged and watched. They run only when --steps names one, alone or beside enter, never
# both in one battle, and turn the two Troop Roles switches on in memory for the run.
# The brace probe (#1652 slice 10, an experiment), the last row of the same list: 40 Gundabad war-pikes hold a line against 40 Rohirrim riders, and 12 of them are armed through their AI input
# to brace. It runs only when --steps names it, alone or beside enter, and shares a battle with no other step, the roles steps included.
# Its sibling brace_probe_spear is the same experiment with 40 Gundabad spearmen: a spear's first usage is a thrust and its bracing usage an alternative one. Same rules, same handler, never both in one run.
BRACE_STEPS = ("brace_probe", "brace_probe_spear")
# roles_spears (#1652 slice 10) fields 60 Gundabad Spearmen against 60 Rohan foot swordsmen and measures the reach trait; it sits before the brace probes in the rows list and shares a battle with no other step.
# roles_screen (#1649) fields 60 Rohan riders against 40 Gundabad spearmen and 30 Gundabad archers, so the spear behaviour runs on the AI side; it follows roles_spears in the rows list and shares a battle with no other step.
# roles_thousand and roles_thousand_off (#1649) field 500 Gundabad troops against 500 Rohirrim and time every frame of the watch, the first with the roles on and the second, its
# control, with them off; they follow roles_screen in the rows list, each runs in a battle of its own, and both turn Large Battles on in memory for the run.
THOUSAND_STEPS = ("roles_thousand", "roles_thousand_off")
# roles_duel (#1670) fights troop A against troop B, the ids and the counts from the arm file; it follows the thousand rows and comes before the brace probes in the rows list.
DUEL_STEPS = ("roles_duel",)
# roles_slow (#1690) is a probe: the roles_screen armies, 60 riders in four groups whose mounts get a MountSpeed slow of 0, 20, 30 and 50 percent, two charges and a braking time; it follows roles_duel in the rows list.
SLOW_STEPS = ("roles_slow",)
# roles_full (#1690) fields 950 Gundabad troops against 900 Rohirrim, the most the default slot budget holds, and times every frame as roles_thousand does; it follows roles_slow in the rows list.
FULL_STEPS = ("roles_full",)
# warg_full (#1717) fields 180 warg riders and 700 orcs on foot against 880 Rohirrim on foot, with the tick profiler in its full mode, and counts the live wargs and their bites in every window; it follows roles_full in the rows list.
WARG_FULL_STEPS = ("warg_full",)
# roles_show fields 220 Gondor troops with a Fountain Guard hero against 270 Gundabad troops for pictures of the effect bar, company marks and crosshair plate; it follows warg_full in the rows list.
SHOW_STEPS = ("roles_show",)
ROLES_STEPS = ("roles_battle", "roles_outnumbered", "roles_spears", "roles_screen") + THOUSAND_STEPS + DUEL_STEPS + SLOW_STEPS + FULL_STEPS + WARG_FULL_STEPS + SHOW_STEPS + BRACE_STEPS
# The chariot step, the step name of Main/Features/Chariot/ChariotTrialRows.cs: six chariot riders in the player's army against the crew battle's melee enemy,
# held, charged and held again while the Seat follows one of them from close by. It runs only when --steps names it, beside enter and no other step.
CHARIOT_STEPS = ("chariot_gaits",)
# The mesh probe step (#1676), the step name of Main/Features/MeshProbe/MeshProbeTrialRows.cs: it asks the game for the metameshes the --mesh-probe flag names, draws the ones that exist in front of the camera and
# saves a picture. It runs only when --steps names it, in the usual battle, and needs the names.
MESH_PROBE_STEPS = ("mesh_probe",)
# The far_cost step, the step name of Main/Features/MissionPerf/FarCostTrialRows.cs: times 41 windows (five rounds of A S A L A H30 A H0 plus a closing A) over the 950 vs 900 field with AI paused.
FAR_COST_STEPS = ("far_cost",)
# The helmets steps (#1728), the step names of Main/Features/SkeletonBuffer/HelmetsTrialRows.cs: 1,500 Erebor dwarf foot soldiers per side with Host Size Limit 4,080 and Large Battles 3,400, off then on in one launch.
HELMETS_STEPS = ("helmets_full_off", "helmets_full")
MIN_HELMETS_START_SOLDIERS = 2900
KNOWN_STEPS = STEPS + CREW_STEPS + STAMINA_STEPS + SPIDER_STEPS + WARG_STEPS + ROLES_STEPS + CHARIOT_STEPS + MESH_PROBE_STEPS + FAR_COST_STEPS + HELMETS_STEPS
# The two thrower steps each run in a battle of their own: the roster swaps javelineers in for the spearmen for the whole battle (SeatTrialRoster.PlayerFor).
THROWER_STEPS = ("advance_throwers", "advance_throwers_vanilla")

# The duel's counts, ids, sides and orders, the game's rules (Main/Features/TroopRoles/DuelTrialRules.cs MaxCount, IdProblem and Row), so the wrapper refuses what the game would.
MAX_DUEL_COUNT = 99
DUEL_ID = re.compile(r"[A-Za-z0-9_.-]+")
DUEL_SIDES = ("player", "enemy")
# The order of A (#1738, #1740): charge, the default, which the arm line leaves out, or wall, A in Shield Wall at its own place while B charges.
DUEL_ORDERS = ("charge", "wall")
# The range of the fixed step, the game's (CommandTrialOptions.cs MinFixedStepMs and MaxFixedStepMs).
MIN_STEP_MS, MAX_STEP_MS = 1, 50

# A metamesh name as the game reads it from the arm file: the same characters as a duel id (Main/Features/MeshProbe/MeshProbeTrialRules.cs IsGoodName).
MESH_NAME = re.compile(r"[A-Za-z0-9_.-]+")
# (flag, attribute, arm key) of the mesh probe's two lists.
MESH_PROBE_LISTS = (("--mesh-probe", "mesh_probe", "mesh_probe"), ("--mesh-probe-absent", "mesh_probe_absent", "mesh_probe_absent"))
# (flag, attribute, arm key, least, most, help) of the mesh probe's two level counts, the game's rule (Main/Features/MeshProbe/MeshProbeLevelRules.cs MaxLevels: the engine's levels 0 to 7).
MESH_PROBE_COUNTS = (
    ("--mesh-probe-levels", "mesh_probe_levels", "mesh_probe_levels", 1, 8, "mesh_probe: show each metamesh once for each of its authored distance versions (LODs), up to this many, each at its own level"),
    ("--mesh-probe-min-levels", "mesh_probe_min_levels", "mesh_probe_min_levels", 1, 8, "mesh_probe: fail when a named metamesh has fewer authored distance versions (LODs) than this"),
)

# A [TickProfile] line of the full mode names the behaviours in its top list (Main/Features/MissionPerf/TickProfileLines.cs). The warg_full step needs one that names the tree logic: with the profiler off the list is
# "top=none" and the run measured nothing it was built for.
TICK_PROFILE_NAMES_TREES = re.compile(r"\[TickProfile\] .*\btop=(?:[^\s,]+,)*BehaviorTreeMissionLogic:")
# An [ERROR] line of the wargs (Main/Features/Warg/WargAttackService.cs, WargMissionBehavior.cs), read on a warg_full run.
WARG_ERROR = re.compile(r"\] \[ERROR\] \[Warg\]")
STEP_LINE = re.compile(r"\[SeatTrial\] step=(\w+) result=(PASS|FAIL)\b")
SEAT_CHECK_FAIL = re.compile(r"\bid=(taom\.seat-of-seeing\.[a-z0-9.-]+) result=fail\b")
MARSHAL_CHECK_FAIL = re.compile(r"\bid=(taom\.marshals-word\.[a-z0-9.-]+) result=fail\b")
# A crew seat that needed a rescue teleport writes a failed held line when it lets its archer go (Main/Features/Elephant/CrewSeatChecks.cs, #1482).
# The line is written at the mission's end too, so it can come after the crew step's own PASS line.
CREW_CHECK_FAIL = re.compile(r"\bid=(taom\.crew-seats\.[a-z0-9.-]+) result=fail\b")
# A failed Troop Roles check line (Main/Features/TroopRoles/TroopRoleChecks.cs, #1649). The mission logic writes its armed line at the first tick and the other seven when the mission closes, in every battle;
# a line that says result=skip does not fail. It can come after the roles step's own PASS line.
ROLES_CHECK_FAIL = re.compile(r"\bid=(taom\.troop-roles\.[a-z0-9.-]+) result=fail\b")
# An [ERROR] line of the troop roles feature (#1649): its own tag (a gate, a spawn assignment, a rally aura or a mission end that failed), the
# config provider that could not read a data file, and a patch class of its namespace or the Patch179_PlayerRoleFormations category that failed
# to apply or was skipped. tools/ingame_checks/1649.toml counts the same tagged lines as a fail.
ROLES_ERROR = re.compile(
    r"\] \[ERROR\] (?:\[TroopRoles\]|TroopRolesConfigProvider: |\[PatchApply\] (?:Patch179_PlayerRoleFormations|TAOM\.Features\.TroopRoles\.\S+) (?:FAILED|SKIPPED))")
# A failed stamina check line (Main/Features/Stamina/StaminaChecks.cs). A run that turns the stamina rules on writes the armed line at its first tick and the lock and refresh lines at its end; a lock line that
# says result=skip does not fail.
STAMINA_CHECK_FAIL = re.compile(r"\bid=(taom\.stamina\.[a-z0-9.-]+) result=fail\b")
# An [ERROR] line of the stamina feature: its own tag, the config provider that fell back to its defaults, and a patch class of its namespace or the
# Patch171_Stamina category that failed to apply or was skipped.
STAMINA_ERROR = re.compile(
    r"\] \[ERROR\] (?:\[Stamina\]|StaminaConfigProvider: |\[PatchApply\] (?:Patch171_Stamina|TAOM\.Features\.Stamina\.\S+) (?:FAILED|SKIPPED))")
# An [ERROR] line of the Seat or its trial (stage S2 onward): a fault, a failed start or a script failure; a Seat patch that failed to apply
# or was skipped (Harmony stops a category at its first failing class, so one line can leave every later patch of it off: Main/PatchCategoryApplier.cs); the
# thread guard's line for a trial or Seat site (MissionThreadGuard.NoteCall, written at LogError by CommandTrialHost, SeatHeroAdapter, SeatScreenAdapter and SeatCommandAdapter). The
# hot key failure is logged at LogError for the same reason. Another feature's patch or guard line does not fail this run.
SEAT_ERROR = re.compile(
    r"\] \[ERROR\] (?:\[Seat(?:OfSeeing|Trial)\]|\[PatchApply\] \S*Patch140_|\[TAOM\] (?:CommandTrialHost|SeatHeroAdapter|SeatScreenAdapter|SeatCommandAdapter)\.\w+ ran off the main mission thread)")
# An [ERROR] line of Marshal's Word: its own tag (the hotkey registration that failed, which leaves every key unbound, a session that could not
# start, the order panel's registration that failed, the spacing repair's transpiler that left a method as it was, and the thrower stand that failed); the category Patch141 or the
# Patch_MissionTime_MarshalsWord (the two thrower patches) that failed to apply (the applier writes the category name, one line is the whole category off) or a class of its
# namespace that was skipped (the applier writes the class's full name, which holds no "Patch141_"); and the thread guard's line for one of its
# adapters' native writes. Its fault and its array fault also write a failed check line, which MARSHAL_CHECK_FAIL reads.
MARSHAL_ERROR = re.compile(
    r"\] \[ERROR\] (?:\[MarshalsWord\]"
    r"|\[PatchApply\] (?:\S*Patch141_\S*|Patch_MissionTime_MarshalsWord|TAOM\.Features\.MarshalsWord\.\S+) (?:FAILED|SKIPPED)"
    r"|\[TAOM\] Marshal(?:Order|Fire|Outline)Adapter\.\w+ ran off the main mission thread)")
SESSION_SUMMARY = re.compile(r"\[Session\] summary reason=\S+ .*?\bswallowed=(\d+) shield_swallowed=(\d+)(?:.*?\berrors=(\d+))?")
SESSION_SITE = re.compile(r"\[Session\] swallowed feature=(\S+) site=(\S+) n=(\d+)")
UNLOAD_LINE = "[Shutdown] clean module unload"
FAR_COST_WINDOW_LINE = re.compile(
    r"\[SeatTrial\] far_cost_window step=far_cost arm=(A|S|L|H30|H0) number=(\d+) frames=(\d+) "
    r"frame_mean_ms=(\S+) frame_p95_ms=(\S+) main_ms=(\S+) render_ms=(\S+) cpu_ms=(\S+) "
    r"shadow_type=(-?\d+) anim=(-?\d+) char_detail=(-?\d+) cloth=(-?\d+) ragdolls=(-?\d+) particle=(-?\d+) "
    r"hidden=(\d+) bands=(\d+,\d+,\d+,\d+,\d+)(?: (no change on this PC)(?: \([^)]*\))?)?"
)
FAR_COST_ARMS = ("S", "L", "H30", "H0")
FAR_COST_METRICS = ("frame_mean_ms", "frame_p95_ms", "main_ms", "render_ms", "cpu_ms")
FAR_COST_OPTION_NAMES = ("shadow_type", "anim", "char_detail", "cloth", "ragdolls", "particle")
HELMETS_STEP_FACTS = re.compile(r"\[SeatTrial\] step=(helmets_full(?:_off)?) result=(PASS|FAIL)\b(.*)")
SOLDIERS_START_TOKEN = re.compile(r"\bsoldiers_start=(\d+)\b")
FPS_TOKEN = re.compile(r"\bfps=([^\s]+)")
PAUSE_SECONDS_TOKEN = re.compile(r"\bpause_seconds=(\d+)\b")
STALL_SAMPLER_TOKEN = re.compile(r"\bstall_sampler=(on|off)\b")
HELMETS_PAUSE_BEGIN = re.compile(r"\[SeatTrial\] helmets_pause begin\b")
HELMETS_PAUSE_END = re.compile(r"\[SeatTrial\] helmets_pause end seconds=(\d+)\b")
HELMET_BUDGET_CHECK_FAIL = re.compile(r"\[Check\] id=(taom\.skeleton-buffer\.helmet-budget) result=fail\b")
HELMET_BUDGET_CHECK_PASS = re.compile(r"\[Check\] id=(taom\.skeleton-buffer\.helmet-budget) result=pass\b")
HELMET_BUDGET_CHECK_SKIP = re.compile(r"\[Check\] id=(taom\.skeleton-buffer\.helmet-budget) result=skip\b")
HELMET_BUDGET_PATCH_APPLY_FAIL = re.compile(r"\[PatchApply\] \S*Patch191_\S* (?:FAILED|SKIPPED)")
# The stall watch between frames lives in Patch91: if it did not apply, a silent pause proves nothing.
STALL_PATCH_APPLY_FAIL = re.compile(r"\[PatchApply\] \S*Patch91_\S* (?:FAILED|SKIPPED)")
# HelmetsTrialRules.PauseSeconds: the pause outlasts the stall watch's last step (40 s).
HELMETS_PAUSE_MIN_SECONDS = 65
HELMET_BUDGET_PATCH_OFF = re.compile(
    r"\[SkeletonBuffer\] expected exactly one MetaMesh\.UseHeadBoneFaceGenScaling call in MissionScreen\.OnEquipItemsFromSpawnEquipment, found \d+; helmet fit budget is off")
MISSION_STALL_TAG = "[MissionStall]"


def session_swallowed(log_text):
    """The [Session] swallowed counts of the log, for the PASS text: the last summary line's two counters and errors, and every site that was
    written. A PASS with a swallowed exception is still a PASS, and the reader sees the number beside it. errors above zero means a check
    line may be missing (ingame_verdict.py warns of it), so the text carries it too."""
    summaries = SESSION_SUMMARY.findall(log_text)
    if not summaries:
        return "no [Session] summary line in the log"
    swallowed, shielded, errors = summaries[-1]
    text = f"[Session] swallowed={swallowed} shield_swallowed={shielded}"
    if errors:
        text += f" errors={errors}"
    sites = {(feature, site): count for feature, site, count in SESSION_SITE.findall(log_text)}
    if sites:
        text += " (" + ", ".join(f"{feature}.{site}={count}" for (feature, site), count in sites.items()) + ")"
    return text


def parse_far_cost_windows(log_text):
    """Parsed [SeatTrial] far_cost_window rows in window-number order."""
    windows = []
    for line in (log_text or "").splitlines():
        match = FAR_COST_WINDOW_LINE.search(line)
        if match is None:
            continue
        windows.append({
            "arm": match.group(1),
            "number": int(match.group(2)),
            "frames": int(match.group(3)),
            "frame_mean_ms": float(match.group(4)),
            "frame_p95_ms": float(match.group(5)),
            "main_ms": float(match.group(6)),
            "render_ms": float(match.group(7)),
            "cpu_ms": float(match.group(8)),
            "options": tuple(int(match.group(i)) for i in range(9, 15)),
            "hidden": int(match.group(15)),
            "bands": tuple(int(x) for x in match.group(16).split(",")),
            "no_change": match.group(17) is not None,
        })
    windows.sort(key=lambda row: row["number"])
    return windows


def format_far_cost_arm_options(arm, options):
    """Named option=value pairs for the options an arm tests (S: shadow_type; L: the five Lighten the Host options)."""
    if options is None or len(options) != len(FAR_COST_OPTION_NAMES):
        return ""
    indices = (0,) if arm == "S" else (1, 2, 3, 4, 5) if arm == "L" else ()
    return " ".join(f"{FAR_COST_OPTION_NAMES[i]}={options[i]}" for i in indices)


def summarize_far_cost(windows, metric="frame_mean_ms"):
    """Per-arm mean difference to its neighbouring A windows, the A spread (sample stdev of A residuals: each A window minus the mean of the A windows two numbers before and after it, leaving out slow drift over the battle), and the 2-spread verdict."""
    by_number = {w["number"]: w for w in windows}
    a_rows = [w for w in windows if w["arm"] == "A"]
    a_vals = [w[metric] for w in a_rows if math.isfinite(w[metric])]
    a_residuals = []
    for row in a_rows:
        left = by_number.get(row["number"] - 2)
        right = by_number.get(row["number"] + 2)
        if (left is None or right is None or left["arm"] != "A" or right["arm"] != "A"
                or not all(math.isfinite(w[metric]) for w in (row, left, right))):
            continue
        a_residuals.append(row[metric] - 0.5 * (left[metric] + right[metric]))
    a_mean = statistics.fmean(a_vals) if a_vals else None
    a_spread = statistics.stdev(a_residuals) if len(a_residuals) >= 2 else None
    a_opts = {w["options"] for w in a_rows if w.get("options") is not None}
    arms = {}
    for arm in FAR_COST_ARMS:
        arm_rows = [w for w in windows if w["arm"] == arm]
        diffs = []
        omitted = 0
        for row in arm_rows:
            if not math.isfinite(row[metric]):
                omitted += 1
                continue
            left = by_number.get(row["number"] - 1)
            right = by_number.get(row["number"] + 1)
            if (left is None or right is None
                    or left["arm"] != "A" or right["arm"] != "A"
                    or not math.isfinite(left[metric]) or not math.isfinite(right[metric])):
                omitted += 1
                continue
            diffs.append(row[metric] - 0.5 * (left[metric] + right[metric]))
        delta = statistics.fmean(diffs) if diffs else None
        no_change = (arm in ("S", "L") and bool(arm_rows)
                     and all(row.get("no_change") or (len(a_opts) == 1 and row.get("options") in a_opts) for row in arm_rows))
        options_text = ""
        if no_change:
            verdict = "no change on this PC"
            first_opts = next((row.get("options") for row in arm_rows if row.get("options") is not None), None)
            options_text = format_far_cost_arm_options(arm, first_opts)
        elif delta is None or a_spread is None:
            verdict = "inconclusive"
        elif delta == 0.0 or abs(delta) < 2.0 * a_spread:
            verdict = "no difference"
        elif delta < 0.0:
            verdict = "faster"
        else:
            verdict = "slower"
        arms[arm] = {"count": len(diffs), "omitted": omitted, "delta": delta, "verdict": verdict, "options_text": options_text}
    return {"metric": metric, "windows": len(windows), "a_count": len(a_vals), "a_mean": a_mean, "a_spread": a_spread, "arms": arms}


def format_far_cost_report(windows):
    """Printable summary of far_cost arm deltas against neighbouring A windows and the A spread."""
    if not windows:
        return ""
    lines = [f"---- far_cost summary ({len(windows)} windows) ----"]
    for metric in FAR_COST_METRICS:
        summary = summarize_far_cost(windows, metric)
        a_mean = f"{summary['a_mean']:.2f}" if summary["a_mean"] is not None else "na"
        a_spread = f"{summary['a_spread']:.2f}" if summary["a_spread"] is not None else "na"
        lines.append(f"metric={metric} a_count={summary['a_count']} a_mean={a_mean} a_spread={a_spread}")
        for arm in FAR_COST_ARMS:
            row = summary["arms"][arm]
            delta = f"{row['delta']:+.2f}" if row["delta"] is not None else "na"
            opts = f" ({row['options_text']})" if row.get("options_text") else ""
            note = f" omitted={row['omitted']} (missing neighbour)" if row["omitted"] else ""
            lines.append(f"  arm={arm:<3} n={row['count']} delta={delta} a_spread={a_spread} verdict={row['verdict']}{opts}{note}")
    return "\n".join(lines)


def parse_helmets_steps(log_text):
    """Parsed [SeatTrial] step=helmets_full[_off] rows keyed by step name."""
    rows = {}
    for line in (log_text or "").splitlines():
        match = HELMETS_STEP_FACTS.search(line)
        if match is None:
            continue
        step, result, tail = match.group(1), match.group(2), match.group(3)
        soldiers_match = SOLDIERS_START_TOKEN.search(tail)
        fps_match = FPS_TOKEN.search(tail)
        pause_match = PAUSE_SECONDS_TOKEN.search(tail)
        sampler_match = STALL_SAMPLER_TOKEN.search(tail)
        rows[step] = {
            "result": result,
            "soldiers_start": int(soldiers_match.group(1)) if soldiers_match else None,
            "fps": fps_match.group(1) if fps_match else None,
            "pause_seconds": int(pause_match.group(1)) if pause_match else None,
            "stall_sampler": sampler_match.group(1) if sampler_match else None,
        }
    return rows


def parse_helmets_pause(log_text):
    """Pause begin/end markers and [MissionStall] lines for helmets_full."""
    lines = (log_text or "").splitlines()
    begin_index = None
    end_index = None
    end_seconds = None
    stall_lines = []
    stall_after_begin = []
    for index, line in enumerate(lines):
        if MISSION_STALL_TAG in line:
            stripped = line.strip()
            stall_lines.append(stripped)
            if begin_index is not None:
                stall_after_begin.append(stripped)
        if begin_index is None and HELMETS_PAUSE_BEGIN.search(line):
            begin_index = index
        elif begin_index is not None and end_index is None:
            end_match = HELMETS_PAUSE_END.search(line)
            if end_match is not None:
                end_index = index
                end_seconds = int(end_match.group(1))
    return {
        "has_begin": begin_index is not None,
        "has_end": end_index is not None,
        "end_seconds": end_seconds,
        "stall_lines": stall_lines,
        "stall_after_begin": stall_after_begin,
    }


def skeleton_buffer_lines(log_text):
    """Every log line containing [SkeletonBuffer], stripped, in log order."""
    return [line.strip() for line in (log_text or "").splitlines() if "[SkeletonBuffer]" in line]


def helmets_pictures(folder, steps):
    """Full paths of hud_<step>_*.png (or remaining .bmp) pictures in folder for the chosen helmets steps."""
    if folder is None:
        return []
    root = Path(folder)
    if not root.is_dir():
        return []
    paths = []
    for step in steps:
        if step not in HELMETS_STEPS:
            continue
        for ext in ("png", "bmp"):
            paths.extend(sorted(root.glob(f"hud_{step}_*.{ext}")))
    return [str(path) for path in sorted(set(paths), key=lambda p: str(p))]


def format_helmets_report(log_text, steps, folder=None):
    """Printable summary for helmets_full_off / helmets_full: starting soldiers, FPS, pause seconds, [MissionStall] count, [SkeletonBuffer] lines, and picture paths."""
    chosen = [step for step in steps if step in HELMETS_STEPS]
    if not chosen:
        return ""
    parsed = parse_helmets_steps(log_text)
    pause = parse_helmets_pause(log_text)
    sb_lines = skeleton_buffer_lines(log_text)
    pics = helmets_pictures(folder, chosen)
    lines = ["---- helmets summary ----"]
    for step in chosen:
        row = parsed.get(step) or {}
        soldiers = row.get("soldiers_start")
        fps = row.get("fps") or "na"
        pause_s = row.get("pause_seconds")
        if pause_s is None and step == "helmets_full":
            pause_s = pause["end_seconds"]
        pause_part = f" pause_seconds={pause_s if pause_s is not None else 'na'}" if step == "helmets_full" else ""
        lines.append(f"step={step} soldiers_start={soldiers if soldiers is not None else 'missing'} fps={fps}{pause_part}")
    lines.append(f"[MissionStall] lines: {len(pause['stall_lines'])}")
    lines.append(f"[SkeletonBuffer] lines ({len(sb_lines)}):")
    lines.extend(f"  {entry}" for entry in sb_lines) if sb_lines else lines.append("  (none)")
    lines.append(f"pictures ({len(pics)}):")
    lines.extend(f"  {path}" for path in pics) if pics else lines.append("  (none)")
    return "\n".join(lines)


def helmets_verdict_summary(log_text, steps, folder=None):
    """Compact helmets facts appended to judge()'s PASS text: starting soldiers, FPS, pause seconds, [MissionStall] and [SkeletonBuffer] counts, and picture paths."""
    chosen = [step for step in steps if step in HELMETS_STEPS]
    if not chosen:
        return ""
    parsed = parse_helmets_steps(log_text)
    pause = parse_helmets_pause(log_text)
    parts = []
    for step in chosen:
        row = parsed.get(step) or {}
        extra = ""
        if step == "helmets_full":
            pause_s = row.get("pause_seconds")
            if pause_s is None:
                pause_s = pause["end_seconds"]
            extra = f", pause_seconds={pause_s if pause_s is not None else 'na'}"
        parts.append(f"{step}(soldiers_start={row.get('soldiers_start', 'missing')}, fps={row.get('fps', 'na')}{extra})")
    sb_count = len(skeleton_buffer_lines(log_text))
    stall_count = len(pause["stall_lines"])
    pics = helmets_pictures(folder, chosen)
    pics_text = ", ".join(pics) if pics else "none"
    return f", helmets: {', '.join(parts)}; [MissionStall] lines={stall_count}; [SkeletonBuffer] lines={sb_count}; pictures={pics_text}"


def write_bytes_atomically(target, data):
    """Write data to a temporary file beside target, flush, and replace target so a stop in the middle cannot leave half a file."""
    target = Path(target)
    tmp_path = None
    try:
        with tempfile.NamedTemporaryFile(dir=str(target.parent), prefix=target.name + ".", suffix=".tmp", delete=False) as handle:
            tmp_path = Path(handle.name)
            handle.write(data)
            handle.flush()
            os.fsync(handle.fileno())
        os.replace(tmp_path, target)
        tmp_path = None
    finally:
        if tmp_path is not None:
            try:
                tmp_path.unlink()
            except OSError:
                pass


def first_engine_config_diff(before_bytes, after_bytes):
    """One-line description of the first differing line between before and after bytes, or None when identical."""
    if before_bytes == after_bytes:
        return None
    if after_bytes is None:
        return "missing or unreadable after the run"
    before_lines = before_bytes.decode("utf-8", errors="replace").splitlines()
    after_lines = after_bytes.decode("utf-8", errors="replace").splitlines()
    for index in range(max(len(before_lines), len(after_lines))):
        old = before_lines[index] if index < len(before_lines) else "<eof>"
        new = after_lines[index] if index < len(after_lines) else "<eof>"
        if old != new:
            return f"line {index + 1}: before={old!r}, after={new!r}"
    return "byte difference"


def restore_engine_config(config_path, before_bytes, backup_path, say=None, game_alive=False, after_copy_path=None):
    """Restore engine_config.txt from before_bytes if it differs and no game process of this run is alive.
    Returns None when unchanged or restored, else a failure reason naming backup_path."""
    if before_bytes is None:
        return "engine_config.txt was missing or unreadable before the run started"
    if config_path is None:
        return f"could not restore engine_config.txt (path unknown); restore from {backup_path}"
    after_bytes = None
    try:
        after_bytes = Path(config_path).read_bytes()
    except OSError:
        after_bytes = None
    if after_bytes is not None and after_copy_path is not None:
        try:
            Path(after_copy_path).write_bytes(after_bytes)
        except OSError:
            pass
    diff = first_engine_config_diff(before_bytes, after_bytes)
    if diff is None:
        return None
    if game_alive:
        return f"could not restore engine_config.txt because the game process is still alive ({diff}); restore from {backup_path}"
    try:
        write_bytes_atomically(config_path, before_bytes)
    except OSError as error:
        return f"could not restore engine_config.txt ({error}); restore from {backup_path}"
    if say is not None:
        say(f"restored engine_config.txt ({diff})")
    return None


def apply_engine_config_restore(code, why, restore_problem):
    """Attach a restore failure to the run verdict; a clean restore or unchanged file never fails a passing run."""
    if restore_problem is None:
        return code, why
    if code == 0:
        return 1, restore_problem
    return code, f"{why}; {restore_problem}"


def wall_limit(battles, live_limit):
    """The seconds a run may take before the runner's overtime: one live limit more for each battle after the first."""
    return runner.DEFAULT_WALL_LIMIT_SECONDS + max(0, battles - 1) * live_limit


def log_problem(log_text, steps, checkout, duels=1):
    """The first fault of a TAOM log, or of one battle's part of it with the boot part before it (tools/run_troop_duels.py), else None: the build,
    the step lines (one roles_duel line for each of the duels), a CrashReport block, a failed check and an [ERROR] line. It says nothing of how the run ended."""
    if checkout is None:
        return "the checkout was not read at launch, so the build cannot be judged"
    stale = autorun_build.stale_build(log_text, *checkout)
    if stale is not None:
        return "the game ran a build that is not this checkout: " + stale

    lines = log_text.splitlines()
    results = {}
    for line in lines:
        match = STEP_LINE.search(line)
        if match:
            results.setdefault(match.group(1), []).append(match.group(2))
    failed = sorted({step for step, seen in results.items() if "FAIL" in seen})
    other_fails = [line.strip() for line in lines if "result=FAIL" in line and not STEP_LINE.search(line)]
    faults = sorted({match.group(1) for pattern in (SEAT_CHECK_FAIL, MARSHAL_CHECK_FAIL, CREW_CHECK_FAIL, STAMINA_CHECK_FAIL, ROLES_CHECK_FAIL) for match in map(pattern.search, lines) if match})
    if failed or other_fails:
        named = ", ".join(failed + [line[:120] for line in other_fails])
        return f"FAIL lines: {named}" + (f"; failed checks: {', '.join(faults)}" if faults else "")
    missing = [step for step in steps if step not in results]
    if missing:
        return "reason=final but the log has no [SeatTrial] line for: " + ", ".join(missing)
    if "roles_duel" in steps:
        for step in steps:
            if len(results[step]) != duels:
                return f"the log has {len(results[step])} {step} lines for {duels} battles"
    if "warg_full" in steps and not any(TICK_PROFILE_NAMES_TREES.search(line) for line in lines):
        return ("warg_full ran with no [TickProfile] line that names BehaviorTreeMissionLogic: the tick profiler did not run in its full mode "
                "(CommandTrialRun.Arm turns it on before the game starts), so the run cannot show where the frame went")
    block = runner.crash_report_line(log_text, None)
    if block is not None:
        return "the TAOM log holds a CrashReport block: " + block[:200]
    if faults:
        return "a Seat, Marshal's Word, crew seat, stamina or troop roles check line failed: " + ", ".join(faults)
    errors = [line.strip() for line in lines
              if SEAT_ERROR.search(line) or MARSHAL_ERROR.search(line) or STAMINA_ERROR.search(line) or ROLES_ERROR.search(line)]
    if errors:
        return f"{len(errors)} [ERROR] line(s) of the Seat, Marshal's Word, the trial, stamina or troop roles in the log, the first: " + errors[0][:200]
    if "warg_full" in steps:
        warg_errors = [line.strip() for line in lines if WARG_ERROR.search(line)]
        if warg_errors:
            return f"{len(warg_errors)} [ERROR] line(s) of the wargs in the log, the first: " + warg_errors[0][:200]
    helmets_chosen = [step for step in steps if step in HELMETS_STEPS]
    if helmets_chosen:
        parsed = parse_helmets_steps(log_text)
        for step in helmets_chosen:
            soldiers = (parsed.get(step) or {}).get("soldiers_start")
            if soldiers is None:
                return f"{step} reported no soldiers_start count (need at least {MIN_HELMETS_START_SOLDIERS})"
            if soldiers < MIN_HELMETS_START_SOLDIERS:
                return f"{step} started with {soldiers} soldiers (need at least {MIN_HELMETS_START_SOLDIERS})"
        if "helmets_full" in helmets_chosen:
            patch_apply_fails = [line.strip() for line in lines if HELMET_BUDGET_PATCH_APPLY_FAIL.search(line)]
            if patch_apply_fails:
                return "helmets_full had a Patch191 apply failure: " + patch_apply_fails[0][:200]
            budget_fails = [line.strip() for line in lines if HELMET_BUDGET_CHECK_FAIL.search(line)]
            if budget_fails:
                return "helmets_full failed taom.skeleton-buffer.helmet-budget: " + budget_fails[0][:200]
            patch_off = [line.strip() for line in lines if HELMET_BUDGET_PATCH_OFF.search(line)]
            if patch_off:
                return "helmets_full ran with the helmet fit budget off: " + patch_off[0][:200]
            if not any(HELMET_BUDGET_CHECK_PASS.search(line) for line in lines):
                budget_skips = [line.strip() for line in lines if HELMET_BUDGET_CHECK_SKIP.search(line)]
                if budget_skips:
                    return "helmets_full had no taom.skeleton-buffer.helmet-budget pass (skipped: " + budget_skips[-1][:200] + ")"
                return "helmets_full had no [Check] id=taom.skeleton-buffer.helmet-budget result=pass line"
            full_row = parsed.get("helmets_full") or {}
            if full_row.get("stall_sampler") != "on":
                return f"helmets_full reported stall_sampler={full_row.get('stall_sampler') or 'missing'}, so silence proves nothing"
            stall_patch_fails = [line.strip() for line in lines if STALL_PATCH_APPLY_FAIL.search(line)]
            if stall_patch_fails:
                return "helmets_full had a Patch91 apply failure, so silence proves nothing: " + stall_patch_fails[0][:200]
            pause = parse_helmets_pause(log_text)
            if not pause["has_begin"]:
                return "helmets_full had no [SeatTrial] helmets_pause begin line"
            if not pause["has_end"]:
                return "helmets_full had no [SeatTrial] helmets_pause end line"
            if pause["end_seconds"] < HELMETS_PAUSE_MIN_SECONDS:
                return f"helmets_full logged helmets_pause end seconds={pause['end_seconds']}, under {HELMETS_PAUSE_MIN_SECONDS}"
            if full_row.get("pause_seconds") != pause["end_seconds"]:
                return f"helmets_full reported pause_seconds={full_row.get('pause_seconds')} but helmets_pause end seconds={pause['end_seconds']}"
            if pause["stall_after_begin"]:
                return (f"helmets_full logged {len(pause['stall_after_begin'])} [MissionStall] line(s) after helmets_pause begin, "
                        f"the first: {pause['stall_after_begin'][0][:200]}")
    return None


def judge(done, report_json, log_text=None, steps=STEPS, checkout=None, duels=1, folder=None):
    """(exit code, why). A trial run has no JSON report: its evidence is the tagged log lines. The whole log counts for the CrashReport
    check: it opens at this launch, so a boot-time swallow is this run's too. The log must come from this checkout's build.
    checkout is (HEAD sha, {path: mtime}) as main read it with autorun_build.checkout_state() before the game started; a commit or an edit made
    while the game ran is not seen. None fails the run. duels: the battles of a roles_duel run, each with a line of its own."""
    if not done:
        return 1, "no done file"
    reason = done.get("reason", "")
    if reason != "final":
        return 1, f"reason={reason or '?'}"
    if not log_text:
        return 1, "reason=final but no TAOM log was copied, and that log is the trial's evidence"
    problem = log_problem(log_text, steps, checkout, duels)
    if problem is not None:
        return 1, problem
    if UNLOAD_LINE not in log_text:
        return 1, "reason=final but the TAOM log has no clean module unload line"
    build = autorun_build.build_label(log_text)
    helmets_tail = helmets_verdict_summary(log_text, steps, folder)
    return 0, f"reason=final, {len(steps)} steps with a PASS line, no FAIL line, no CrashReport block, no failed Seat, Marshal's Word, crew seat, stamina or troop roles check, no Seat, Marshal's Word, stamina or troop roles [ERROR] line, clean unload, {session_swallowed(log_text)}, build {build}{helmets_tail}"


def normalised_steps(text):
    """The steps in the table's order, names lower-cased and trimmed, duplicates dropped. None means every step of STEPS, which holds no crew and no stamina step.
    A name not in the table raises ValueError, and so does a list that names a thrower step beside any other step, a crew step beside any step but enter, the spider step, the warg step or the chariot step beside any step but enter, or a stamina step beside any step but another stamina step, or the roles step beside any step but enter, or roles_show beside enter (the game refuses those lists too: SeatTrialSteps.TryChoose). Prerequisites are the game's to check: it refuses to start on a list that skips one, and the done file says start_refused."""
    if text is None:
        return STEPS
    names = {name.strip().lower() for name in text.split(",") if name.strip()}
    if not names:
        raise ValueError("--steps names no step")
    unknown = sorted(names - set(KNOWN_STEPS))
    if unknown:
        raise ValueError("unknown step: " + ", ".join(unknown) + "; known: " + ", ".join(KNOWN_STEPS))
    if len(names) > 1 and names & set(THROWER_STEPS):
        raise ValueError("advance_throwers and advance_throwers_vanilla each run alone, in their own battle")
    spider_beside = sorted(names - set(SPIDER_STEPS) - {"enter"})
    if names & set(SPIDER_STEPS) and spider_beside:
        raise ValueError("a spider step runs with enter only, in a battle of its own; it cannot share it with: " + ", ".join(spider_beside))
    warg_beside = sorted(names - set(WARG_STEPS) - {"enter"})
    if names & set(WARG_STEPS) and warg_beside:
        raise ValueError("a warg step runs with enter only, in a battle of its own; it cannot share it with: " + ", ".join(warg_beside))
    chariot_beside = sorted(names - set(CHARIOT_STEPS) - {"enter"})
    if names & set(CHARIOT_STEPS) and chariot_beside:
        raise ValueError("a chariot step runs with enter only, in a battle of its own; it cannot share it with: " + ", ".join(chariot_beside))
    beside = sorted(names - set(CREW_STEPS) - {"enter"})
    if names & set(CREW_STEPS) and beside:
        raise ValueError("a crew step runs with enter only, in a battle of its own; it cannot share it with: " + ", ".join(beside))
    outside = sorted(names - set(STAMINA_STEPS))
    if names & set(STAMINA_STEPS) and outside:
        raise ValueError("a stamina step runs beside other stamina steps only, in a battle of its own; it cannot share it with: " + ", ".join(outside))
    if names & set(SHOW_STEPS) and "enter" in names:
        raise ValueError("roles_show runs alone: enter leaves the view in the Seat, where the crosshair plate never shows")
    roles_beside = sorted(names - set(ROLES_STEPS) - {"enter"})
    if names & set(ROLES_STEPS) and roles_beside:
        raise ValueError("a roles step runs with enter only, in a battle of its own; it cannot share it with: " + ", ".join(roles_beside))
    if len(names & set(ROLES_STEPS)) > 1:
        raise ValueError("the roles steps each run in a battle of their own, with armies of their own; they cannot share one: " + ", ".join(step for step in ROLES_STEPS if step in names))
    far_cost_beside = sorted(names - set(FAR_COST_STEPS) - {"enter"})
    if names & set(FAR_COST_STEPS) and far_cost_beside:
        raise ValueError("the far_cost step runs alone or with enter only, in a battle of its own; it cannot share it with: " + ", ".join(far_cost_beside))
    helmets_beside = sorted(names - set(HELMETS_STEPS) - {"enter"})
    if names & set(HELMETS_STEPS) and helmets_beside:
        raise ValueError("a helmets step runs alone, beside the other helmets step, or with enter only, in battles of its own; it cannot share a run with: " + ", ".join(helmets_beside))
    return tuple(step for step in KNOWN_STEPS if step in names)


EPILOG = (
    "Flags of the Fords runner that apply here: --require-idle-minutes, --runs, --keep-on-crash, --runs-root and --dry-run. "
    "--wall-limit moves only the runner's own deadline (the arm file never carries it) and does not end the match. "
    "The Fords match flags (--west, --east, --ai, --west-ai, --speed, --live-seconds, --screenshots) parse and are ignored. "
    "Keep --live-limit well under the wall limit plus 15 minutes, which is the runner's deadline (3300 s by default); at 100000 or more the game keeps its default of 420."
)


def duel_row(text):
    """One battle, a,count_a,b,count_b[,player|enemy[,charge|wall]], as the arm file writes it: trimmed, with its side, and with the order of A only when it is wall.
    An empty side is the player's and an empty order is charge, as the game reads them. Refuses what the game would."""
    parts = [part.strip() for part in text.split(",")]
    if len(parts) not in (4, 5, 6):
        raise argparse.ArgumentTypeError(f"{text!r} is not a,count_a,b,count_b[,player|enemy[,charge|wall]]")
    for troop in parts[0], parts[2]:
        if not DUEL_ID.fullmatch(troop):
            raise argparse.ArgumentTypeError(f"{troop!r} is not a troop id")
    for count in parts[1], parts[3]:
        if not re.fullmatch(r"[0-9]+", count) or not 1 <= int(count) <= MAX_DUEL_COUNT:
            raise argparse.ArgumentTypeError(f"a duel count is a whole number from 1 to {MAX_DUEL_COUNT}, not {count!r}")
    side = parts[4].lower() if len(parts) >= 5 and parts[4] else DUEL_SIDES[0]
    if side not in DUEL_SIDES:
        raise argparse.ArgumentTypeError(f"the side of A is {' or '.join(DUEL_SIDES)}, not {parts[4]!r}")
    order = parts[5].lower() if len(parts) == 6 and parts[5] else DUEL_ORDERS[0]
    if order not in DUEL_ORDERS:
        raise argparse.ArgumentTypeError(f"the order of A is {' or '.join(DUEL_ORDERS)}, not {parts[5]!r}")
    return ",".join((parts[0], str(int(parts[1])), parts[2], str(int(parts[3])), side) + ((order,) if order != DUEL_ORDERS[0] else ()))


def step_ms(text):
    """The fixed step in milliseconds, in the game's range."""
    try:
        value = float(text)
    except ValueError:
        value = float("nan")
    if not MIN_STEP_MS <= value <= MAX_STEP_MS:
        raise argparse.ArgumentTypeError(f"the fixed step is a number of milliseconds from {MIN_STEP_MS} to {MAX_STEP_MS}, not {text!r}")
    return value


def duel_problem(known, steps):
    """Why the duel flags cannot run, or None: the duel step needs a battle, and the flags need the duel step."""
    if "roles_duel" in steps:
        return None if known.duel else "roles_duel needs --duel a,count_a,b,count_b[,player|enemy[,charge|wall]], once for each battle"
    given = [flag for flag, value in (("--duel", known.duel), ("--fixed-step-ms", known.fixed_step_ms), ("--no-draw", known.no_draw)) if value]
    return ", ".join(given) + " are read only by the roles_duel step; name it in --steps" if given else None


def mesh_names(text):
    """The names of a comma list, trimmed, in order; an empty text is no name. A name that is empty or has a character the game refuses raises ValueError."""
    names = [name.strip() for name in (text or "").split(",")] if (text or "").strip() else []
    bad = [name for name in names if not MESH_NAME.fullmatch(name)]
    if bad:
        raise ValueError(f"{bad[0]!r} is not a metamesh name: use ASCII letters, digits, '_', '.' and '-', with no empty name between commas")
    return names


def mesh_probe_count(least, most):
    """An argparse type for a mesh probe level count: a whole number from least to most, as the game reads it."""
    def parse(text):
        if not re.fullmatch(r"[0-9]+", text or "") or not least <= int(text) <= most:
            raise argparse.ArgumentTypeError(f"a level count is a whole number from {least} to {most}, not {text!r}")
        return int(text)
    return parse


def mesh_probe_problem(known, steps):
    """Why the mesh probe flags cannot run, or None: the step needs at least one name, no name may stand in both lists, and the flags need the step."""
    given = [flag for flag, attribute, _ in MESH_PROBE_LISTS if getattr(known, attribute, None) is not None]
    given += [flag for flag, attribute, _, _, _, _ in MESH_PROBE_COUNTS if getattr(known, attribute, None) is not None]
    if getattr(known, "mesh_probe_allow_default", None) is not None:
        given.append("--mesh-probe-allow-default")
    if "mesh_probe" not in steps:
        return ", ".join(given) + " are read only by the mesh_probe step; name it in --steps" if given else None
    try:
        present = mesh_names(getattr(known, "mesh_probe", None))
        absent = mesh_names(getattr(known, "mesh_probe_absent", None))
        allowed = allow_default_names(known)
    except ValueError as error:
        return str(error)
    if not present:
        return "mesh_probe needs --mesh-probe name1,name2: a check that checks no name has not passed"
    both = sorted({name.lower() for name in present} & {name.lower() for name in absent})
    if both:
        return "a name is in both --mesh-probe and --mesh-probe-absent: " + ", ".join(both)
    stray = sorted({name.lower() for name in allowed} - {name.lower() for name in present})
    if stray:
        return "--mesh-probe-allow-default names a metamesh that --mesh-probe does not: " + ", ".join(stray)
    return None


def allow_default_names(known):
    """The names of --mesh-probe-allow-default, flattened from the repeated flag and its comma lists, in order, each checked as a metamesh name."""
    names = []
    for text in getattr(known, "mesh_probe_allow_default", None) or []:
        names += mesh_names(text)
    return names


class _ExplicitLiveLimit(argparse.Action):
    """Marks when --live-limit was passed on the command line so step-specific defaults do not override it."""

    def __call__(self, parser, namespace, values, option_string=None):
        setattr(namespace, self.dest, values)
        namespace._live_limit_explicit = True


def default_live_limit(steps):
    """Default live_limit_seconds for the chosen steps: FAR_COST_LIVE_LIMIT when far_cost is chosen, else DEFAULT_LIVE_LIMIT."""
    return FAR_COST_LIVE_LIMIT if "far_cost" in steps else DEFAULT_LIVE_LIMIT


def build_parser():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0], epilog=EPILOG)
    parser.add_argument("--scene", default=DEFAULT_SCENE)
    parser.add_argument("--live-limit", type=runner.positive_seconds, default=DEFAULT_LIVE_LIMIT, action=_ExplicitLiveLimit, help=f"real seconds with a mission open before the game ends the run (default %(default)s, or {FAR_COST_LIVE_LIMIT} for far_cost)")
    parser.add_argument("--steps", help="a comma list of steps (default: all of " + ", ".join(STEPS) + "). The crew steps run only when named, each with enter: "
                        + ", ".join(CREW_STEPS) + ". The stamina steps run only when named, beside each other and no other step: " + ", ".join(STAMINA_STEPS)
                        + ". The spider step runs only when named, with enter and no other step: " + ", ".join(SPIDER_STEPS)
                        + ". The warg step runs only when named, with enter and no other step: " + ", ".join(WARG_STEPS)
                        + ". The roles steps run only when named, alone or with enter and no other step, and never two in one run (" + ", ".join(SHOW_STEPS) + " runs alone): " + ", ".join(ROLES_STEPS)
                        + ". The chariot step runs only when named, with enter and no other step: " + ", ".join(CHARIOT_STEPS)
                        + ". The mesh probe step runs only when named, with enter and --mesh-probe: " + ", ".join(MESH_PROBE_STEPS)
                        + ". The far_cost step runs only when named, alone or with enter and no other step: " + ", ".join(FAR_COST_STEPS)
                        + ". The helmets steps run only when named, alone, beside each other, or with enter only: " + ", ".join(HELMETS_STEPS))
    parser.add_argument("--duel", type=duel_row, action="append", metavar="A,COUNT,B,COUNT[,SIDE[,ORDER]]",
                        help=f"roles_duel: one battle, two troop ids with their counts (1 to {MAX_DUEL_COUNT}) and the side A stands on, player (the defenders, the default) or enemy (the attackers), "
                             "and the order of A, charge (the default) or wall (Shield Wall at its own place while B charges); repeat it for more battles in the same game")
    parser.add_argument("--fixed-step-ms", type=step_ms, help=f"roles_duel: the mission milliseconds each frame adds ({MIN_STEP_MS} to {MAX_STEP_MS}); default: real time")
    parser.add_argument("--no-draw", action="store_true", help="roles_duel: do not draw the scene")
    parser.add_argument("--mesh-probe", help="mesh_probe: a comma list of metamesh names that must exist; the picture shows whether they draw")
    parser.add_argument("--mesh-probe-absent", help="mesh_probe: a comma list of names that must NOT be found (a control); may be empty")
    for flag, attribute, _, least, most, text in MESH_PROBE_COUNTS:
        parser.add_argument(flag, dest=attribute, type=mesh_probe_count(least, most), help=f"{text} ({least} to {most})")
    parser.add_argument("--mesh-probe-allow-default", action="append", help="mesh_probe: a comma list of names from --mesh-probe that really use the engine's default material, so the material check lets them pass; may be repeated")
    return parser


def arm_pairs(known, out):
    pairs = [("scene", known.scene), ("live_limit_seconds", f"{known.live_limit:g}")]
    if known.steps:
        pairs.append(("steps", known.steps))
    pairs += [("duel", row) for row in getattr(known, "duel", None) or ()]
    if getattr(known, "fixed_step_ms", None):
        pairs.append(("fixed_step_ms", f"{known.fixed_step_ms:g}"))
    if getattr(known, "no_draw", False):
        pairs.append(("draw", 0))
    for _, attribute, key in MESH_PROBE_LISTS:
        names = mesh_names(getattr(known, attribute, None))
        if names:
            pairs.append((key, ",".join(names)))
    for _, attribute, key, _, _, _ in MESH_PROBE_COUNTS:
        if getattr(known, attribute, None) is not None:
            pairs.append((key, str(getattr(known, attribute))))
    allowed = allow_default_names(known)
    if allowed:
        pairs.append(("mesh_probe_allow_default", ",".join(allowed)))
    return pairs + [("out", out), ("quit", 1)]


def main(argv=None):
    parser = build_parser()
    known, rest = parser.parse_known_args(argv)
    try:
        steps = normalised_steps(known.steps)
    except ValueError as error:
        parser.error(str(error))
    problem = duel_problem(known, steps) or mesh_probe_problem(known, steps)
    if problem:
        parser.error(problem)
    known.steps = ",".join(steps) if known.steps else None
    helmets_chosen = [step for step in steps if step in HELMETS_STEPS]
    battles = len(known.duel or ()) if known.duel else len(helmets_chosen)
    if not getattr(known, "_live_limit_explicit", False):
        known.live_limit = default_live_limit(steps)

    # The checkout is read once, here, before the game starts: the judge uses this state, so a commit or an edit made during the run is not seen.
    checkout, refusal = autorun_build.read_checkout_for_launch()
    if refusal:
        print(refusal)
        return 1

    def arm_text_for(out, args):
        return "".join(f"{key}={value}\n" for key, value in arm_pairs(known, out)), args.wall_limit or wall_limit(battles, known.live_limit)

    runner.ENV_VAR = ENV_VAR
    runner.DONE_FILE = DONE_FILE
    runner.STATUS_FILE = STATUS_FILE
    runner.RUNS_ROOT = RUNS_ROOT
    if helmets_chosen:
        helmets_state = {"folder": None}
        orig_show = runner.show_results

        def helmets_arm_text(out, args):
            helmets_state["folder"] = Path(out)
            return arm_text_for(out, args)

        def helmets_show(done_text, log_copy, report_json, say):
            orig_show(done_text, log_copy, report_json, say)
            if log_copy is not None:
                text = log_copy.read_text(encoding="utf-8", errors="replace")
                report = format_helmets_report(text, steps, helmets_state["folder"])
                if report:
                    print(report)

        runner.arm_text_for = helmets_arm_text
        runner.judge = lambda done, report_json, log_text=None: judge(done, report_json, log_text, steps=steps, checkout=checkout, duels=battles, folder=helmets_state["folder"])
        runner.show_results = helmets_show
        try:
            return runner.main(rest)
        finally:
            runner.show_results = orig_show
    if "far_cost" not in steps:
        runner.arm_text_for = arm_text_for
        runner.judge = functools.partial(judge, steps=steps, checkout=checkout, duels=battles)
        return runner.main(rest)

    config_state = {"folder": None, "path": None, "before": None, "proc": None, "say": None, "handled": False, "problem": None}
    orig_reset = runner.reset_safely_exited
    orig_safe_watch = runner.safe_watch
    orig_show = runner.show_results
    orig_final_verdict = runner.final_verdict

    def far_cost_arm_text(out, args):
        config_state["folder"] = Path(out)
        config_state["path"] = None
        config_state["before"] = None
        config_state["proc"] = None
        config_state["say"] = None
        config_state["handled"] = False
        config_state["problem"] = None
        return arm_text_for(out, args)

    def far_cost_reset(config_path, say):
        config_state["say"] = say
        if config_state["proc"] is not None:
            return
        orig_reset(config_path, say)
        if config_state["before"] is None and config_state["folder"] is not None:
            config_state["path"] = Path(config_path)
            try:
                data = Path(config_path).read_bytes()
                config_state["before"] = data
                (config_state["folder"] / "engine_config.before.txt").write_bytes(data)
                say("copied engine_config.txt before start")
            except OSError as error:
                say(f"could not copy engine_config.txt before start ({error})")

    def far_cost_safe_watch(proc, folder, wall_limit, say):
        config_state["proc"] = proc
        config_state["say"] = say
        return orig_safe_watch(proc, folder, wall_limit, say)

    def far_cost_show(done_text, log_copy, report_json, say):
        orig_show(done_text, log_copy, report_json, say)
        if log_copy is not None:
            text = log_copy.read_text(encoding="utf-8", errors="replace")
            report = format_far_cost_report(parse_far_cost_windows(text))
            if report:
                print(report)

    def finish_engine_config(stop_if_alive=False):
        if config_state["handled"]:
            return config_state["problem"]
        config_state["handled"] = True
        say = config_state["say"] or print
        proc = config_state["proc"]
        if stop_if_alive and proc is not None and proc.poll() is None:
            runner.stop_own_tree(proc, say)
        game_alive = proc is not None and proc.poll() is None
        folder = config_state["folder"]
        backup_path = (folder / "engine_config.before.txt") if folder is not None else Path("engine_config.before.txt")
        after_path = (folder / "engine_config.after.txt") if folder is not None else None
        config_state["problem"] = restore_engine_config(
            config_state["path"],
            config_state["before"],
            backup_path,
            say=say,
            game_alive=game_alive,
            after_copy_path=after_path,
        )
        return config_state["problem"]

    def far_cost_final_verdict(judged, crash, game_alive, exit_code):
        code, why = orig_final_verdict(judged, crash, game_alive, exit_code)
        return apply_engine_config_restore(code, why, finish_engine_config(stop_if_alive=False))

    runner.arm_text_for = far_cost_arm_text
    runner.judge = functools.partial(judge, steps=steps, checkout=checkout)
    runner.reset_safely_exited = far_cost_reset
    runner.safe_watch = far_cost_safe_watch
    runner.show_results = far_cost_show
    runner.final_verdict = far_cost_final_verdict
    try:
        return runner.main(rest)
    finally:
        try:
            if config_state["before"] is not None and not config_state["handled"]:
                problem = finish_engine_config(stop_if_alive=True)
                if problem:
                    (config_state["say"] or print)(f"FAIL: {problem}")
        finally:
            runner.reset_safely_exited = orig_reset
            runner.safe_watch = orig_safe_watch
            runner.show_results = orig_show
            runner.final_verdict = orig_final_verdict


if __name__ == "__main__":
    sys.exit(main())
