# Unattended game runs

A Claude session can start Bannerlord by itself, let TAOM play a scenario with nobody at the keyboard, and judge the result from
the logs the game wrote. This page is the standing runbook: the permission and its gate, how the launch works, which game-side
files it touches, how to read a run, and what it costs. The skill that follows it is [`/game-run`](../../.claude/skills/game-run/SKILL.md).

## What it is for

In-game evidence without a person. A check that reads `NOT_SEEN` or `NOT REACHED` in [in-game verdicts](../features/ingame-verdicts.md),
or a change to mission or engine-facing code, owes a real game. Today that game is one Fords of War match, driven from the main
menu to the self-check report ([fords-of-war.md](../features/fords-of-war.md), "Unattended runs (autorun)").

## The standing permission

The maintainer decided on 2026-11-01: a session may start the game by itself, without asking, when **both** hold:

1. No `Bannerlord.exe` is running.
2. The PC has had no keyboard or mouse input for 10 minutes.

Otherwise the session asks once. Every run is reported afterwards: the run folder, the verdicts, and what was deployed.

`python tools/run_fords_autorun.py` enforces both conditions in its preflight. It refuses while any `Bannerlord.exe` or the game
folder's `Watchdog.exe` runs, and while `--require-idle-minutes` (default 10) of input silence has not passed. The idle age is
`GetLastInputInfo` against `GetTickCount` (32-bit ticks, so the difference wraps correctly); an age it cannot read refuses too.
`--require-idle-minutes 0` switches the gate off, and a session passes it only after the maintainer has said yes for that run or
that session. An open Modding Kit also refuses, with no override. The Kit and the game share one shader cache, and an engine that starts with another module list deletes it. On 2026-11-03 a match started beside the Kit and the Kit crashed 14 s later (`+0x14C7F7` in its `Win64_Shipping_wEditor` DLL), and the Kit started beside a match and the game crashed about 3 minutes later on its next missing shader (`+0x1FF7FA`). Two crashes with this timing, not yet a proof; 20 matches with the Kit closed had no crash. `--dry-run` prints the idle state without starting anything. The launcher answers the game's dialogs with posted
messages, which are not user input, so a run does not reset the clock it is gated on.

`--keep-on-crash <seconds>` makes the launcher wait after a crash, because the Watchdog holds the process until someone answers the
Watchdog's crash box. That box is a Windows message box owned by `csrss` (title `*_*`, Yes and No, No the default: "The application faced a problem. We need
to collect necessary files to fix this problem. Would you like to proceed?"), and the Watchdog writes the dump only after Yes. UI
Automation cannot read the box, but a `WM_COMMAND` with 6 (Yes) posted to it works (2026-12-04, #1757); the launcher does not post it
yet. Killing the game then loses the dump, so with a value above 0 the launcher waits up to that long for the
game to end. While it waits, it copies the engine's own dump into the run folder as `engine_dump.dmp`, because the crash uploader deletes that
crash's `crashes\<time>` folder when a person sends the report (2026-11-05: one dump lost that way). The game's `watchdog_log_<pid>.txt`
decides: it names the dump, which the Watchdog writes twice (a stack-only pass, then the full one), and its `Starting Crash Uploader`
line says both passes are done. A dump that is gone or cannot be copied is said once, with the path to copy by hand. The default 0 does not wait: the launcher takes its own dump with procdump if that is on the PATH (below), then stops the
game, so the dump the dialog would have written is lost. Pass it whenever someone may be near the PC.

`--speed 10` runs the match at that speed from the first frame (1, 2, 4 or 10). `--live-seconds` stays in mission seconds, so a 900-second match at 10x takes about 90 seconds after the load. Use 4x for balance runs and 10x only for smoke and crash runs: 10x changes the match, as [balance-log.md](../features/fords-of-war/balance-log.md) measures.

`--control-check 240` starts the scripted soldier control at that mission second: it takes the front soldier and hands it back, takes one and waits for its fall, then takes one again. Read the `[FordsOfWar][Control]` lines and the `[Speed]` lines in the run's log. Give `--live-seconds` about 300 seconds more than the start, and put `--screenshots` inside the holds to see the camera.

The launcher does not judge the `[FordsOfWar][Control]` lines: its exit code covers the match, the report and the crash scan, so a session reads them. Each take writes a `took` line, each hand-back a `returned` line and each fall a `fell` line. Ten seconds after a return a `rejoin` line gives `moved`, `ai`, `brain` and `formation` for the returned soldier, which says whether its AI drives it again. A soldier that outlives the 180-second hold of the second round is handed back, so it writes `returned`, not `fell`. While a soldier is held the match runs at 1x, so above 1x the speed changes at each take and `tools/fords_match_review.py` calls the run not a clean sample: do not use a control-check run as a balance sample.

`--screenshots 8,45,65` saves a picture of the screen at those live seconds, plus one during the countdown, through the engine's
`Utilities.TakeScreenshot`. The picture holds the UI, so a session can read the panel itself. The engine writes 24-bit BMP data whatever the file is called, so the launcher
turns each `hud_*.bmp` into a PNG in the run folder when the match ends. Static review cannot see a Gauntlet layout: use this for any change to a prefab.

## Why not headless

Single player cannot run without the client. A dedicated server does not load `TAOM.Client`, and the Fords start needs the client
game manager (`IFordsOfWarGameManagerFactory`, which `TaomClientComposition` replaces in `TAOM.Client`). So a run opens a real window, takes the GPU and the
screen, and needs a desktop session.

## The launch recipe

| Step | What happens |
|---|---|
| Module list | Read from `Main/Properties/launchSettings.json`, profile `Bannerlord`, `$(ModuleId)` read as `TAOM`: the same list as the maintainer's F5 session |
| Process | `bin/Win64_Shipping_Client/Bannerlord.exe /singleplayer _MODULES_*...*_MODULES_`, started directly from that folder with no shell, so the environment reaches the game |
| Arming | Environment variable `TAOM_FORDS_AUTORUN` holds the absolute path of `arm.txt` in the run folder |
| Watching | Polls every 5 s for the done file or the exit; scans `rgl_log_<pid>.txt` and `watchdog_log_<pid>.txt` every 30 s for a crash marker; fails a status heartbeat that stalls 10 minutes |
| Ending | The game quits itself; the launcher waits 120 s, then kills only the process it started (and a `Watchdog.exe` whose command line holds `-p <pid>`) |
| Collecting | Copies the TAOM log, the Fords JSON report and the two engine logs into the run folder before TAOM prunes them |

A boot to the main menu takes about 20 to 80 s, longer when the shader cache is rebuilt. Defaults: 600 mission seconds, a wall limit of
2400 s, and the launcher gives up 15 minutes after the wall limit.

## Game-side files it touches

| File | What the launcher does | Why it matters |
|---|---|---|
| `<MyDocuments>/Mount and Blade II Bannerlord/Configs/engine_config.txt` | Rewrites `safely_exited = 0` to `1` before the start and after any kill (bytes and CRLF otherwise untouched) | A killed game leaves `0`, and the next start stops at a Safe Mode window. `MyDocuments` is OneDrive-redirected on this PC, so the launcher asks PowerShell for the real folder |
| `Configs/BannerlordConfig.txt` | Reads only; logs `StopGameOnFocusLost`. An armed run ignores it: `FordsCommandView` declines the Escape menu that a lost focus opens, and that menu would pause the mission until someone closed it. The value itself stays untouched, because the engine saves the config when the game closes | In the runs so far mission time ran at ratio 1.00 to wall time although it is `True`; the `[Autorun] clock` lines show the ratio on every run |
| `C:/ProgramData/Mount and Blade II Bannerlord/Shaders/CoreShaders/D3D11/shader_mapping.bin` | Reads only; logs whether its module list matches | A cache built for another module list makes the engine show a blocking "Mod change detected" notice before the graphics device starts. The first launch stalled 10 minutes on it. The launcher posts `WM_COMMAND` for that dialog's OK button; its OK only lets the engine rebuild the cache |
| `Modules/TAOM` in the game folder | Not touched by the launcher; whatever is deployed there is what runs | `build.ps1` from a checkout deploys that checkout and replaces the maintainer's own deploy; his next F5 redeploys trunk. Check the `[BuildStamp]` line in the run's log |
| `bin/Win64_Shipping_Client/Logs/taom_debug_*.log` and `fords_report_*_run1.json` | Copies the newest | TAOM prunes about 30 logs and 20 reports |
| `C:/ProgramData/Mount and Blade II Bannerlord/logs/rgl_log_<pid>.txt`, `watchdog_log_<pid>.txt` | Scans and copies | The only native evidence of a crash in an unattended run |

To test other numbers (a different cap, a different wave), edit only the **deployed** ModuleData file, back it up first, and restore it
after the run. Never edit the repo copy for a throwaway test.

## The in-game driver contract

Only the environment variable arms the driver; there is no file fallback, and an unarmed session costs one bool and one null check
per application tick. The full key list and the wiring are in [fords-of-war.md](../features/fords-of-war.md); the shape is:

| Part | Content |
|---|---|
| Env var | `TAOM_FORDS_AUTORUN` = absolute path of a UTF-8 `key=value` arm file (LF) |
| Arm keys | `out` (required, absolute folder), `quit`, `west`, `east`, `ai`, `west_ai`, `speed`, `control_check`, `screenshots`, `scene`, `live_seconds`, `live_wait_seconds`, `wall_limit_seconds` |
| Phases | Wait until the main menu has been up for 4 s (hiding any inquiry), start the match, wait for live, end it after `live_seconds` of mission time or at the wall limit, wait for the final=1 report pass, write the done file, quit |
| Status | `fords_autorun_status.txt` rewritten every 5 s |
| Done file | `fords_autorun_done.txt`: `reason`, `run`, `report`, `log`, `live_seconds`, `wall_seconds`, `final_passes`, `final_total`, `started`, `ended` |
| Reasons | `final` is the only success. Failures: `start_refused`, `start_failed`, `never_live`, `wall_limit`, `final_timeout`, `exit_stalled`, or two joined with `+` |

## Judging a run

The launcher exits 0 only when all of these hold; the run folder's `runner_log.txt` and `runner_status.txt` name the one that failed.

| Evidence | Pass looks like |
|---|---|
| `fords_autorun_done.txt` | `reason=final` |
| `fords_report_*_run1.json` | `"final": true` and no verdict row with `Result` FAIL |
| TAOM log | No `[ERROR] [CrashReport]` line from the done file's `started` time to the end of the log (a swallowed engine exception prints that block even when every in-game check passes; the driver writes `ended` before it quits, so a quit-time capture comes later and still counts) |
| Exit | The game left by itself within 120 s of the done file with code 0 or `4294967295` (-1, normal after the game's own `QuitGame`); any other code, for example `0xC0000005`, fails the run |
| Engine logs | No `Unhandled Exception Code` in `rgl_log`, no `Crash occurred` in `watchdog_log` |

The launcher prints the TAOM log's `[Shutdown] clean module unload` line for the reader and does not judge it: a run passes without it.

The `[BuildStamp]` line in the copied log names the build that ran; quote it in the evidence. A PASS from a stale deploy proves nothing
about the change under test.

For a balance reading rather than a pass or fail, run `python tools/fords_match_review.py <run folder>` and record the result in [balance-log.md](../features/fords-of-war/balance-log.md).

## Costs and risks

- **Screen and GPU.** The game window opens on the desktop and runs for minutes (a boot plus the live time, up to the wall limit). The
  idle gate is why a person is not in the middle of something else.
- **The deploy replaces the maintainer's.** Building from a worktree changes what `Modules/TAOM` holds. Say which build you deployed in the report.
- **A failed deploy breaks the module.** The copy task deletes the old files of `Modules/TAOM.Dependencies` before it copies, so a
  DLL that a `dotnet test` host of any checkout holds (`Bannerlord.ButterLib.dll` on 2026-12-05) stops it halfway, and `0Harmony.dll`
  is gone. The next start then says the TAOM submodule could not be loaded. Wait until no `testhost.net472.exe` runs, deploy again,
  check the build's exit code and that `0Harmony.dll` exists, and hold the `game` claim until it does.
- **Logs are pruned.** The launcher copies them out; the folder under `E:/Temp/fords-runs` is the record.
- **A crash dump is tried, not promised.** On a crash, and on a stall (the status heartbeat unchanged for 10 minutes), the launcher runs `procdump -accepteula -ma <pid>` into `crash.dmp` in the run folder
  (about 60 s, 180 s limit) before it kills the game, and says in `runner_log.txt` when procdump is missing, times out or leaves no dump. A dump counts as written when `crash.dmp` exists and is not empty, because procdump v12.01 exits 0xFFFFFFFE for success and for a missing pid alike; its own output is in `procdump.log` beside it. The first real
  crash (2026-11-07, run `20261107-175526`) wrote a full dump with no exception stream, because the Watchdog holds the exception: find the
  faulting thread with WinDbg `~* r rip` and subtract the `TaleWorlds_Native` base. A stall is a hung mission frame, which raises nothing,
  so the dump is the only record of the loop it spins in (`native-crash-triage`, "A hang"). A value of `--keep-on-crash` above 0 waits for a person to answer the Watchdog dialog first.
- **A killed game leaves `safely_exited = 0`.** The launcher resets it; if a session aborts the launcher by hand, check the value before the next start.
- **One game at a time.** The preflight refuses while a game runs, including the maintainer's.

## What ArmorySim taught

ArmorySim 0.2 is the maintainer's standalone tool and stays standalone: nothing was integrated, only the techniques were read.

| Technique | ArmorySim | TAOM launcher and driver |
|---|---|---|
| Launch | `Bannerlord.exe` directly with `/singleplayer _MODULES_*...*_MODULES_`, no shell, from `bin/Win64_Shipping_Client` | Same; the module list is the F5 profile's |
| Arming | Environment variables name an arm file and an output folder | One variable, `TAOM_FORDS_AUTORUN`, naming the arm file; the folder is the arm file's `out` |
| Menu detection | Polls `GameStateManager` for `InitialState`, acts after 4 s | Same idea: `ActiveState is InitialState` with no `Game.Current`, settled for 4 s, polled from `ClientSubModule.OnApplicationTick` |
| Inquiries | Hides them while working | `HideAnyInquiry` while waiting at the menu |
| Ending | Done file, then `Utilities.QuitGame` | Done file, then `Utilities.QuitGame` when `quit=1` |
| Safe Mode window | Resets `safely_exited` in `engine_config.txt` | Same, before the start and after any kill |
| Shader cache | Guards the module list in `shader_mapping.bin` (its probe module changes the list) | Reads and logs it; the list is the F5 list, so it stays valid, and the notice is answered if it appears |
| Crash detection | Scans `rgl_log_<pid>` and `watchdog_log_<pid>` | Same markers, plus the TAOM log's `[CrashReport]` block |
| Stopping | Kills its own process tree after a creation-time check | Kills the process it started through its handle, plus a `-p <pid>` watchdog |

## Harness gotchas measured by Kysaro

From his own test harnesses, unverified in TAOM.

- **`SaveHandler.SaveAs` only queues the save.** He saves through `OnBeforeSave` plus `MBSaveLoad`, and notes that the
  bare `MBSaveLoad` path drops behaviour data (his note `gameplay/project_taom_kysaro_diplomacy.md`, 2026-11-05).
- **`HideInquiry` leaves "active state disabled" requests in `GameStateManager`, and the map stops ticking.** His
  `ReleaseStalePause` clears them (same note). TAOM's driver calls `HideAnyInquiry` while it waits at the menu (table
  above); whether that leaves such requests is not checked.
- **Never Harmony-patch campaign view models before `OnGameInitializationFinished`.** Patching `EncyclopediaHeroPageVM`
  and similar at `OnBeforeInitialModuleScreenSetAsRoot` JITs the class, which runs `CampaignUIHelper`'s static
  constructor before `GameTexts` exists. The result was a `TypeInitializationException` for the whole session, a hung
  save load and a failed new game (same note, 2026-11-04 entry).
- **Launch `Bannerlord.exe /singleplayer _MODULES_*...*_MODULES_` from `bin\Win64_Shipping_Client`.** Starting
  `TaleWorlds.MountAndBlade.Launcher.exe` directly shows "There is no target file!", and `steam://run/261550` stops at
  the launcher UI (his note `scenes/project_calembel_siege_crash.md`, 2026-10-17). The recipe above already starts
  `Bannerlord.exe` directly.

## A custom battle check for your own work

The command trial (`tools/run_command_trial.py`, arm variable `TAOM_COMMAND_TRIAL`) opens one real custom battle with nobody at
the keyboard and runs named steps in it. A session that changes mission code adds a step for its own feature and runs it, so the
proof does not wait for a person or for a Fords match to show the case (Mike, 2026-11-20). `/game-run` drives it. The crew steps
of the mumakil and the war elephant (#1503) are the worked example: each file below has a `Crew` twin to copy.

**When it fits.** The check is a thing an ordinary field battle shows: a troop, a mount, a creature and its crew, a formation or an
order, a camera or a panel of the battle screen. It does not fit a campaign screen, a town or tavern scene, a siege or co-op.

**What a step is.** One row with a name, the steps it needs first and a budget in real seconds, and one handler that waits, acts
and ends with a PASS or a FAIL and its facts as `key=value` words on a `[SeatTrial] step=<name> result=<PASS|FAIL> <facts>` line.

**The files, in the order to write them** (tests first for each):

1. **The rule, in core.** `Main/Features/<Feature>/<Name>TrialRules.cs`: the pass rule and the facts text as pure functions with no
   engine type, plus the times the step uses. Write a positive requirement for every number, so a value that is no number fails
   (`CrewTrialRules`).
2. **The rows.** `Main/Features/<Feature>/<Name>TrialRows.cs`: one `SeatTrialStep(name, requires, budgetSeconds)` for each step
   (`CrewTrialRows`). Join them in `SeatTrialSteps`: into `All` when the step can run in the trial's usual battle, or only into
   `Known` when it needs armies of its own. A step in `Known` only runs when `--steps` names it.
3. **The armies, only if the usual ones do not show the case.** `SeatTrialRoster.PlayerFor(steps)` and `EnemyFor(steps)` choose
   by the step list. Take troop ids from `Main/_Module/ModuleData/fords_of_war/fords_troops.xml`; `SeatTrialRoster.Missing`
   refuses the start when the game does not have one. A step with armies of its own runs with `enter` only, or alone with its own feature's steps (the stamina steps, #1506): add its
   rule beside `CrewTrialRows.StepThatCannotShareACrewBattle` (or `StaminaTrialRows.StepThatCannotShareAStaminaBattle`) and in the
   wrapper's `normalised_steps`.
4. **The host.** `Client/Features/<Feature>/Trial/ICommandTrialHost.<Name>.cs` and `CommandTrialHost.<Name>.cs` (partial types):
   every read of the engine and every write to it. A write to an agent or a formation calls `NoteWrite("CommandTrialHost.<Method>")`.
   A held `Agent` passes `AgentSlotIdentity.IsCurrentOccupant` before each use.
5. **The handler.** `Client/Features/<Feature>/Trial/CommandTrialScript.<Name>.cs` (a partial class), registered in the static
   constructor of `CommandTrialScript`. It is an iterator: `yield return Verdict.Waiting("what")` waits one screen tick,
   `yield return Verdict.InMissionTick` moves the code after it into the mission tick, and `Verdict.Passed(facts)` or
   `Verdict.Failed(facts)` ends the step. Read agents and write orders only after the in-mission-tick marker. Press a key of the
   player and take a picture from the screen tick.
6. **The stand-in.** `TAOM.Tests/Features/<Feature>/CommandTrialWorld.<Name>.cs` (a partial of the test world) with one switch for
   each fact, and step tests that pass on a world that works and fail on each fact broken alone (`CommandTrialCrewStepsTests`).
   Make the stand-in refuse what the real host refuses.
7. **The wrapper.** A tuple of the step names in `tools/run_command_trial.py`, tied to the rows file by a test in
   `tools/tests/test_run_command_trial.py`. If the feature writes `[Check]` lines, add its failed-line pattern to the judge.
8. **The doc.** How to run the step and what its line means, in the feature's own doc, and each real run with its folder.

**The view and the pictures.** `_host.Screenshot("hud_<name>.bmp")` saves a picture, and the runner turns `hud_*.bmp` into a PNG.
The Seat of Seeing is the camera: the `enter` step raises it, and a keep makes it follow one soldier. A step hands a soldier that
the pointer cannot pick to the next keep through `SeatScreenAdapter.TrialKeepTarget` (`ChooseCrewArcher`). Take the first picture
some seconds after the keep: the armies start among trees on `battle_terrain_a`.

**Run it.** From the checkout that holds the change, with no game running: `pwsh ./build.ps1`, then
`python tools/run_command_trial.py --steps enter,<your steps>`. The gate and the judging are in `/game-run`. The wrapper fails a
run whose build is not this checkout, a step with no PASS line, a FAIL line, a failed check line and a log with no clean unload.

**What three runs taught** (2026-11-20, #1503):

- The usual enemy has 30 archers. They killed a mumakil 38 s after the charge, and the battle was decided after 61 s. Choose an
  enemy that lets the thing under test live for the whole watch.
- Count a fact from the engine's own event (a missile count, a rescue count), and keep the highest value of each seat or soldier
  over the watch: a soldier who did the thing and then fell must still count.
- A real key press reaches the game. One run failed at `enter` because the Seat left with `reason=key` 2 s after it entered; the
  cause is not proved. Do not use the PC while a run plays, and read the line of the first failed step before the others.
- An MCM value a step needs is an in-memory trial switch, set at `Arm` and cleared when the run writes its done file
  (`CommandTrialRun.Close`), never a write to the settings file (`StaminaSettingsProvider.TrialOn`, #1506). It stays on while
  the mission closes, so the battle's last lines read the settings its steps ran on. A switch that outlives the run, or a file that a crash leaves edited,
  changes the next battle for a reason nobody sees.
- Orders given with `Formation.SetMovementOrder` hold while the trial's hero commands the army. If he falls, the engine gives the
  companies to its AI.

### The duel step and the duel runner

The step `roles_duel` (#1670) is one battle of troop A against troop B, each at its own count, read by one line. One game start
fights as many of these battles as the arm file lists (#1678). It runs alone or with `enter` and no other step:

```
python tools/run_command_trial.py --steps roles_duel --duel <id>,30,<id>,30 [--duel <id>,30,<id>,30,enemy ...] [--fixed-step-ms 16.7] [--no-draw]
```

Each `--duel a,count_a,b,count_b[,player|enemy[,charge|wall]]` is one battle, fought in the order given; the fifth word is the side A
stands on (default `player`, also when the word is empty), and a sixth word `wall` puts A in Shield Wall at its own place while B
charges (#1738, #1740; default `charge`, also when the word is empty). `--fixed-step-ms` and `--no-draw` set the pace of every battle of the run ("Fast battles" below); with neither, the
battle runs in real time and is drawn.

The wrapper refuses the step without a `--duel`, a count outside 1 to 99, an id that is not ASCII letters, digits, `_`, `.` and `-`
(the game's rule too), a side or an order that is neither of its words, a step outside 1 to 50 ms, and any of these flags without the step. It writes one
`duel=` line for each battle, `fixed_step_ms=` and `draw=0` into the arm file (`CommandTrialOptions` reads them; a bad `duel` line keeps
its place in the list, and its battle is refused). The game refuses a troop id it does not have before the battle starts: it writes
`[SeatTrial] step=roles_duel result=FAIL why=refused a= b= bad_key= missing=` and ends that battle as `final`, so the run goes on to the
next battle. This path ran in a game on 2026-12-04 ("Proof run" below).

**What the step does.** At the battle's first tick it arms its tally (`DuelTallyLogic`, a mission logic added only in this step,
so a normal battle pays nothing), takes every formation of both sides off AI control with a stop order, and reads where each side
stands. Without the hold the enemy team's formations run their AI tactics in the wait while the player's team stands, and in 70
battles of the first night the enemy side won 33 of the 62 decided ones and a mirror pair twice. It gives the hold again once a
second through the wait, as it gives the charge later: the AI takes back a formation that empties outside deployment
(`Formation.cs:2376-2378`) and the player's team when the hero dies (`Team.DelegateCommandToAI`), and a formation with no men at the
first tick is skipped until it has some. The team AI cannot split a formation that is off AI control here, because both teams have a
player general (`Formation.IsSplittableByAI`). Whether either happens in the 4 s is not known yet; `a_moved` and `b_moved` show a side that
moved all the same. After 4 s of mission time it reads both sides
again, sets the tally back to zero (so the counts, `_start` and `real_s` all begin at the charge), moves the trial's hero 80, 60 or
40 m behind his own side's centre (the first point inside the boundary and on the navmesh), and orders every formation of both
sides to charge. It gives the charge again at each one-second read, for the same reasons, and a repeated order that is the same costs nothing (`Formation.SetMovementOrder` cancels nothing
when the orders are practically the same). Both sides charge so neither stands and receives: the team AI of the two sides is not
the same, and the troop roles' spear screen and brace run only for a formation the AI controls, so both are off for both sides
alike. The hero is left out of every count: `hero_gave` counts his blows, `hero_took` the blows on him and `hero_kills` the men he
killed or knocked out. A mount has no team of its own in v1.5.7 (only `Agent.SetTeam` sets one, and the mission calls it for the
rider and not the horse), so a blow by or on a riderless mount counts for no side. The watch ends when a side has no fighting man
(`ended=wipe`, or `ended=rout` when its last men are running; when both sides end at once, `wipe` only when neither has a live man)
or after 150 s of mission time (`ended=limit`, `winner=none`). The step passes when it measured and the roles were live; it fails when it could not
(no battle, no armies, no duel armed, the roles off).

**The wall** (`wall` as the sixth word, #1738, #1740). A's formations get a move to their own order place and Shield Wall in the hold
and at each one-second read, in place of the hold or the charge; B's formations hold and charge as above (`DuelTrialRules.WallsSide`,
`CommandTrialHost.OrderBoth`). The move comes first, as in the engine's own Shield Wall order (`OrderController.TryCancelStopOrder`,
v1.5.7): under a stop order each man stands where he is (`Formation.GetOrderPositionOfUnit`, `StandGround`), so the wall would never
close. Given again, the move goes to the same place and the same arrangement does nothing (`Formation.SetArrangementOrder` calls only
`ArrangementOrder.SoftUpdate`, which acts on Scatter alone). In the wall the AI gives A's men a weight of 0 for shooting (the
`DefensiveArrangementMove` set of `HumanAIComponent`), so expect `a_shots=0`; the step walls a troop without shields too. It is the
battle for the checks that need a Shield Wall under missiles or under heavy swings; as in a charge, no AI controls A, so the spear
screen and the brace stay off.

**The line.** `a= b= a_side= a_order=charge|wall a_culture= b_culture= winner=a|b|draw|none ended= real_s= mission_s= step_ms= drawn= gap=`, then for `a` and then
`b`: `_count _start _moved _left _fleeing _mounted _hp _hp_full _hp_start _kills _dead _wounded _routed _hits _blocked _dmg _taken
_mount_hits _mount_dmg _mhits _shots _walk_shots _ff`, then `hero_gave hero_took hero_kills hero_moved` and the troop roles counters of the
battle. `step_ms` is the fixed step (0.0 in real time) and `drawn` is `true` or `false`. `gap` is the distance in metres between the two sides' centres at the charge, and `_moved` how far a side's centre moved
from the battle's first tick to the charge (`nan` for a side with nobody); a large `_moved` says a side was not held. `_left`, `_hp`
and `_hp_full` count the live men on the field, running ones included: their number, their health and their health limits;
`_hp_start` is the health limit of the side at the start. `_shots` counts the missiles a side loosed, and `_walk_shots` those that a man on foot
loosed while his own movement speed (`Agent.MovementVelocity`) was over 1 m/s. That is the speed of his gait: a man who pushes
against the rank before him may count too, and so does a thrown weapon. A record from before 2026-12-03 has no such key, which is not the same as 0. Damage is the engine's health loss of each blow
(`OnScoreHit`), so a blocked blow adds 0 and counts as `_blocked`. The troop roles check lines of the battle still print, and a
failed one fails the run as in every roles step.

**What two columns can show.** `_wounded` is always 0 in this step: the custom battle game adds
`DefaultAgentDecideKilledOrUnconsciousModel` (`CustomGame.cs:66`), whose chance of death is 1 (`:8-12`), so the mission gives every
fallen man `Killed` (`Mission.cs:5056-5061`). `_ff` counts only damage a blow on the own side took from health. In a single player
mission the engine cancels a friend's melee blow (`Mission.CancelsDamageAndBlocksAttackBecauseOfNonEnemyCase`, `Mission.cs:6352-6358`,
for `!GameNetwork.IsSessionActive`), and friendly missiles and horse charges take their own paths (`:5867-5886`, `:6097`); in the
first night's 70 battles both columns were 0 in every one.

**Custom battle, not campaign.** Read the numbers as a custom battle: a mount's charge does 2.5 times its campaign damage there, and
no troop has perks ([troop-duel-calculator.md](../features/troop-duel-calculator.md) has both modes). Both armies need a culture
the game knows; each side takes the culture of its troop.

Before you spend a game on a pair, `python tools/troop_duel_sim.py --pair <id>:<men> <id>:<men>` forecasts it in seconds, with no game
([how far to trust it](../features/troop-duel-calculator.md#the-group-fight-simulator)). It shows which pairs are near even and need more repeats.

**Several battles in one game (#1678).** One game start used to fight one battle, and most of its 134 s were the start, the load and the
exit. `CommandTrialAutostart` now takes the next `duel` line when a battle's script reports or the launcher refuses it: it ends the
mission, waits until the custom battle screen is the active state with no mission open, and opens the next mission in the same
`CustomGame`. The engine gives that for nothing: at the end of a mission `MissionState` pops itself off the state stack when the game
manager is not ending, and cleans all states when it is (`MissionState.cs:120-129`), so `Mission.EndMission` alone leaves the game and
`MBGameManager.EndGame` ends it. The live limit counts each battle from zero; `live_seconds` in the done file is the sum. The launcher
writes `[SeatTrial] battle <n> of <m>` before it opens each battle, which is where the runner cuts the log, and the status file names
the battle. The run ends early, with the reason in the done file, at a battle that reached the live limit or lost its mission, and with
`next_stalled` when the custom battle screen does not come back within 60 s. A refused duel ends its battle as `final`, because its FAIL
line is the battle's result: the run goes on, and the wrapper's judge fails the run with `FAIL lines: roles_duel`. `start_refused` ends
the run at once and is for a roster that another step cannot field. Over a run of 20 battles (2026-12-03) the process grew by about 20 MB a battle,
so the runner starts a new game after 20 (`--batch`, 1 to 100).

**Proof run (2026-12-04, build fb928c4da).** Two lists ran at the default pace, each in one game, 10 men a side. The first (a good
pair, a pair with the unknown id `no_such_troop_zz`, the good pair again) gave `ok`, `refused`, `ok`. The second, with the unknown id
first (the refusal that comes from `OnLoadFinished`), gave `refused`, `ok`. Each run had one clean unload and the done reason `final`,
and its judge failed it with `FAIL lines: roles_duel`, as above. The game wrote `[SeatTrial] step=roles_duel result=FAIL why=refused
a=no_such_troop_zz b=mordor_uruk_warrior bad_key=none missing=character:no_such_troop_zz` and then opened the next battle. Run folders:
`E:/Temp/troop-duels/proof/runs_refused1/erebor_reg_warrior_10_mordor_uruk_warrior_10_r1_and_2_more/20261204-001144` and
`E:/Temp/troop-duels/proof/runs_refused2/no_such_troop_zz_10_mordor_uruk_warrior_10_r1_and_1_more/20261204-001316`.

**Fast battles (#1678).** `fixed_step_ms` sets `Mission.FixedDeltaTime` and `FixedDeltaTimeMode`: each frame then adds that many
milliseconds to the mission in place of the frame's own time (`MissionState.cs:150-158`), so the mission runs as fast as the PC makes
frames. With a fixed step the mission time does not depend on the PC. Three things still do. The frame limiter and VSync of the game's
options bound the pace: each frame adds one fixed step, so 360 frames a second at 16.7 ms is at most 6.0 times the clock and 60 frames a second is 1.0.
The proof ran with `frameLimiter=360 vsync=0` (its `[PerfContext]` line), so set them so before a night, and read `mission_s` divided by `real_s` of
a record to see the pace. Whether the engine treats exactly 360 as a cap is not verified. The 1 to 50 ms range of the step is our choice;
only 16.7 ms is measured against real time. The waits and cooldowns of behaviour trees run
on mission time since #1708. Before it they ran on the wall clock, and a creature, a troll or a foot dwarf got fewer decisions and
attacks for each second of a fast battle. No run has compared both paces with the repaired trees yet: until one has, run such pairs
in real time, `--fixed-step-ms 0 --draw`. And below
about 32 frames a second the engine lowers the animation detail, with an effect on blows that is not known.
`draw=0` turns the scene view off (`SceneView.SetEnable(false)`), and then a frame costs the mission's own work. The step sets both at
the battle's first tick, until the mission closes. When the scene view is missing the scene stays on, and the line says `drawn=true`.
Its own times (the 4 s hold, the one-second reads, the 150 s limit) are mission time, so they are the same for the men
on the field at every pace; only the wait for the battle and the step's budget (300 s) are wall time. 16.7 ms is a frame at 60 a second,
which is what a player's battle gets. The engine's own fast-forward (`Mission.IsFastForward`) is not used: it runs nine frames' time in
steps of at most 0.1 s (`MissionState` of the engine), and a blow is shorter than some of those.

**Does a fast battle fight like one in real time?** Four pairs (`goblin_brute` against `mordor_num_initiate`, `dg_orc_archer` against
`harad_reg_archer`, `harad_reg_scout_cav` against `ironpass_ram_rider`, `gondor_mt_fountain_guard` against `orthanc_bodyguard`) fought 2
battles each in real time and 5 each at 16.7 ms, not drawn, on one build (2026-12-03). The same troop won every battle of a pair. The
third pair, the riders, is 30 dwarfs on 30 war rams, and these runs had the trees of before #1708. A ram's attack
cooldown of 35 s ran on the wall clock, and a fast battle of the pair lasted about 10 real seconds, so the rams could not attack as often as in
real time. That pair is not valid evidence and has to fight again. The figures below are over all four pairs, the
riders included. Over the four pairs the difference was -0.3 standard errors in the margin of kills, +0.5 in the share of blows stopped, +0.5 in the damage of a landed blow, +0.2
in the hit share of shots and -1.4 in the man-seconds for a blow. The length was 16 percent shorter (-2.4 standard errors); one control
battle holds a pursuit of 114 s. The fast battles ran 4.8 to 5.3 times as fast as the clock, and a battle took 19 s from start to start
(8.2 s of it the pause between battles) against 134 s before.

Recomputed for this correction without the riders pair, by one plain method that is not the one of the figures above (for each pair the
difference of the means of the fast and the real-time battles over its standard error, summed over the pairs and divided by the square
root of their number; the margin of kills is the kills of A less those of B over the count of A, the damage of a blow is the damage over
the blows that landed): over the other three pairs the difference was +2.2 standard errors in the margin of kills, -0.8 in the share of blows
stopped, -0.1 in the damage of a landed blow and -1.2 in the length (a pair whose standard error is zero is left out of a figure: two pairs are
in the share of blows stopped). The same method over all four pairs gives +1.6, +1.8 (three pairs), +0.9 and -2.1, so the two sets of figures are not comparable, and with two real-time battles for each pair
all of them are weak. Rerun the comparison with the pairs that the check below names before it is used for a decision.

**The runner.** `tools/run_troop_duels.py --pairs <file>` runs a list of duels through the wrapper, up to `--batch` battles (20) for each
game start, at the fixed step and not drawn unless told otherwise (`--fixed-step-ms 0 --draw` is a battle in real time):

```
python tools/run_troop_duels.py --pairs pairs.json --count 30 --repeats 3 --dry-run
python tools/run_troop_duels.py --pairs pairs.json --count 30 --repeats 3
```

The pair file is a JSON list of `{"a", "b"}` rows (extra keys are ignored), an object `{"count", "repeats", "pairs"}`, or a CSV
with the header `a,b` and the optional columns `count_a`, `count_b` and `repeats`. Each pair runs `repeats` times; A stands with
the enemy on the even repeats, so the side does not decide the result. The first repeat of every pair runs first. Before each
launch it asks the wrapper's preflight (no start while `Bannerlord.exe` or the Kit's `Watchdog.exe` runs, or before the idle gate),
and it never builds or deploys. The results of a game go into `--out` (default `E:\Temp\troop-duels\results.jsonl`) when the game
ends, one record for each battle the run reached: the ids, counts, repeat and side, `status`, the run folder, the battle's place in the
run (`battle`, `battles`), the build, every `key=value` of the line under `facts`, and under `meta` what the roles data says of both
troops at their culture: weight, function, the tiers the culture's specialties give, the assassin mark and the names of the merged
traits (through `tools/troop_duel_roles.py`, without the race row). Data that is missing changes nothing. A battle the run never
reached has no record, and the next game start fights it.

Each battle is judged by its own part of the log with the part before the first battle (`run_command_trial.log_problem`), so a failed
battle leaves those beside it whole. A fault the process writes once is every later battle's too: a CrashReport block, a patch category
that failed to apply or a class that was skipped, the thread guard's line for a site, the career share reader's first fault and a role or
stamina data file that does not parse (the config providers load it once, inside the first battle; `ONCE_PER_PROCESS` of the runner,
each text tied by a test to its C# source), so the battles after the one that holds the line are judged with it. Its line must also name the troops, counts, side, step and drawing that were asked. `status` is `ok`
when the battle wrote its PASS line and nothing in its part is at fault; `refused` when the game refused the duel and the log's
`[BuildStamp]` is this checkout; `judged` when the line is there but its part is at fault or the refusal came from another build (its
facts are kept, but they are not a result); `failed` when there is no line. A run that ended badly (a crash, a game the wrapper killed,
no clean unload, or a reason that the log's faults do not explain, such as `next_stalled`) counts against the last battle it reached,
also when an earlier battle of the run was refused or judged. When the game ended badly after the done file (a crash, a kill or an abnormal
exit code), the wrapper puts that behind the reason it already had, so the runner compares the reason with the judge's own text for the log
and charges whatever differs. The runner also checks a refusal's stamp itself, against the checkout it reads once before the first launch (a git that cannot answer starts
nothing, exit 1). A second run with the same `--out` skips `ok` and `refused` battles and runs the `judged` and `failed` ones again.

The night stops at a crash, a judge reason that says the game ran a build that is not this checkout or that the build cannot be judged,
a CrashReport block in the log, two `judged` or `failed` battles in a row, a new build label, a wrapper that outlives its own deadline
by 10 minutes (the game may still run then: look before the next start; this stops the night also when a battle's own reason comes first) or a preflight refusal. The deadline grows with the battles of
the run, one live limit for each after the first (`run_command_trial.wall_limit`, which the wrapper and the runner both use). The runner checks the copied log itself for a `[BuildStamp]` that is not this
checkout and for a CrashReport block. The judge looks for the block only after the FAIL lines, so without the runner's own check a crash behind a FAIL line would stay unseen.
A run folder with no `runner_status.txt` gives the last line of the wrapper's log as the reason, and an error while the runner reads a
finished run still appends a record, as `failed` with the error. Every run needs a build of the checkout it starts from, as the
wrapper checks.

Each record also names the checkout's HEAD, its uncommitted state (`tree`: the first 12 hex digits of a sha1 of every uncommitted
watched path with its edit time, empty for a clean tree), the scene, the live limit, the step (`step_ms`) and the drawing (`drawn`). A
second run refuses to start (exit 1, nothing launched) when a done record in `--out` differs from this run in one of them, or names none
of them: give another `--out` then. So an edit and a new dirty build of the same HEAD never mix with the old build's results in one
file, and neither do fast battles and battles in real time. It takes the build label of the file's last done record as the night's
build, so a rebuild of the same tree still stops the night after its first game. A partial last line (a runner killed while it wrote) is
skipped, and the next record starts on a new line. Exit 0 means the run ended without a stop: every planned battle ran, or
`--max-battles` was reached with battles still unrun. Exit 1 is an early stop, a refused resume or a refused dry-run preflight; exit 2 a
bad pair file. `--dry-run` plans as far as `--max-battles` goes, and `--fixed-step-ms` takes any number that is zero for real time (`0.0`).
The judge of a run with `roles_duel` and `enter` wants one line of each step for each battle.

### The slow probe

The step `roles_slow` (#1690) is a probe, not a check of a feature: it asks whether an AI rider's horse runs visibly slower when its
`MountSpeed` falls in mid-battle, and from what percent. It runs alone or with `enter` and no other step, in the armies of
`roles_screen` (60 riders against 40 spearmen and 30 archers):

```
python tools/run_command_trial.py --steps roles_slow
```

The 60 riders, in agent order and without the hero, are dealt out in turn to four groups of 15 whose mounts get a slow of 0, 20, 30 and 50 percent. The
step holds 4 s, writes each slow once (`mount.AgentDrivenProperties.MountSpeed *= 1 - s`, then
`mount.UpdateCustomDrivenProperties()`, in the mission tick), reads the ceilings while the horses stand, and charges for 8 s with the engine's formation speed limiter on. Then it
holds 6 s and charges for 8 s with `HumanAIComponent.FormationSpeedAdjustmentEnabled` off. While the free group still gallops it writes 50
percent on it and times the fall to its new ceiling; then it puts the flag back. Last it times `mount.UpdateAgentProperties()` once for
each mount; that call rebuilds the stats, so it ends every slow.

The charge with the limiter comes first because the limiter slows a rider by his distance ahead of his place in the formation
(`HumanAIComponent.GetDesiredSpeedInFormation`, v1.5.7). It must start from the formed line: after a charge without the limiter the free
group is in front, the hold does not form the line again, and the free group would read slower than the slowed ones. The flag goes back
at the step's end and when a read in it throws; a run that ends inside that charge gets it back from `CommandTrialRun.Close`.

It writes one line for each write (`[SeatTrial] slow_write group= percent= written=`; no mount written fails the step with
`reason=not-written`), one line for each group at the stand (`slow_rest group= percent= ceiling= ceiling_ratio=`), one line for each group
and phase (`[SeatTrial] slow_row phase= group= percent= alive= lost= ceiling= ceiling_ratio= speed_start= speed_mean= speed_top=
moved_2s= moved_4s= moved_8s= enemy_min=`), one braking line (`slow_brake percent= speed_before= target= ceiling= speed= alive= lost=
brake_ms=`), one refresh line (`slow_refresh count= mean_us= p95_us=`), and the step line the runner reads.
`ceiling_ratio` is the mean `GetMaximumForwardUnlimitedSpeed` of the group's mounts over the free group's. The one of `slow_rest` shows
whether the write arrived: at a stand the slope has no part in it. The one of `slow_row` is read at the gallop and holds the slope under
each group too, at about 0.8 of the slope (v1.5.7), so do not judge it to a few percent. `speed_start` is the forward speed at the charge
order, and `speed_mean` and `speed_top` are the forward speed of the mounts over the last second of the charge. `lost` counts the mounts
whose `MountSpeed` is not what was written: a banner bearer who falls makes the engine rebuild the stats of his formation's mounts.
In `slow_brake`, `target` is the old ceiling with the slow on it, and `ceiling` and `speed` are the last ones read. `brake_ms=none` says
that the group did not come to its new ceiling in 4 s: with `ceiling` near the old one the write did not reach a galloping horse, and with
`ceiling` near `target` the horses kept their speed.

**Two limits of the numbers.** A free horse gains speed as about 5 times the root of the seconds, so it reaches 14 m/s only near the
end of the 8 s, and a slow of 20 percent binds after about 5 s. And in the charge with the limiter 45 of the 60 riders are slowed: the
limiter scales every rider by the formation's mean ceiling, here 0.75 of the free one, so that phase shows a formation that is slowed
almost whole, not one slowed rider among free ones.

PASS means the measurement is complete and valid: each group has at least 10 riders alive and mounted at the end of each phase, no
mount lost its slow (`why=slow_lost`), and the nearest enemy stayed more than 40 m away. It does not mean the slow works; the numbers decide that. Whether the field has room
for two charges of 8 s is not known yet (in 19 `roles_screen` runs the first enemy was within 30 m after 24 to 29 s of one charge): when `enemy_min` is 40 or less, the step fails with `why=row_invalid`, or with
`why=brake_enemy_near` when only the braking came that near. `why=brake_not_fast` says that the free group was already at its new
ceiling before the write, so there was no braking to time, and `why=brake_group_lost` that fewer than 10 of its riders were left or a mount lost its
slow in the braking. The step ends at once with `reason=no-battle`, or with `reason=no-riders riders= needed=40`; `why=no_refresh` says that no
refresh was timed.

**Result** (2026-12-02, engine v1.5.7, one run, PASS; run folder `20261202-172329`). The write arrives and the ceiling follows it exactly: at the
stand the groups had 1.000, 0.800, 0.700 and 0.500 of the free ceiling (14.20 m/s). What the eye gets is less:

| Slow | Speed in the last second, limiter on | Limiter off | Metres in 8 s, limiter off |
|---|---|---|---|
| 0 | 6.42 m/s | 10.16 | 52.0 |
| 20 | 6.55 | 9.84 | 50.2 |
| 30 | 6.53 | 9.09 | 47.1 |
| 50 | 6.57 | 6.35 | 38.9 |

Inside a closed formation no slow shows at all, because the engine holds every rider to one pace. A rider who runs free shows 20 percent by 3
percent, 30 by 11 and 50 by 38. A galloping horse came down to a ceiling of half in 444 ms. A stat update of one mount costs 2.0 microseconds,
2.5 at the 95th percentile (a man's costs 19 to 28, [stamina.md](../features/stamina.md)). The slow that ships is 30 percent
([role-effects.md](../features/role-effects.md#the-slow-slice-3)).

## Scope today and what is planned

The Fords driver plays a Fords of War match, so it serves Fords checks and any change a Fords match exercises
(mission start, agents, formations, destructibles). The command trial plays a custom battle with armies the code chooses, and it is
the first driver to try for a session's own mission work. The scenario autorun (#1075 slice 1, [doc](../features/scenario-autorun.md)) has its
own wrapper, `tools/run_scenario.py`, under this same permission and gate: it arms `TAOM_AUTORUN`, starts a new campaign, runs the wanted
days on fast forward and quits. `kind=campaign-new` runs the days, and with `--map-tour PLAN.json` it then measures the map's frame at fixed
places ([map-tour.md](../features/map-tour.md), #1709, not run in the game yet). `kind=story-mission` (#1368, built and unit tested, never run in the
game) starts the new campaign, opens one story mission through the dev menu's click path, waits for the end and the map, and quits
(`--mission ID` is required, `--days` is refused). `kind=story-offer` (#1105, first runs 2026-11-21) drives the War
Chronicle's real offer: `--event` and `--choice defend|attack|fate` are required, the run opens the window with `taom.chronicle_open` (or, with `--by-date`, waits on fast forward for the window's own day, which `hornburg` needs), so it
needs `cheat_mode = 1`, presses the popup's accept button, picks the menu option, plays the mission with the bot and clicks Continue. A check
that needs a save, another battle or a menu outside these still needs a person to play it.
The Long Defeat (#1079) has its own wrapper, `tools/run_long_defeat.py`, under this same permission and gate. It reuses this runner's
preflight, idle gate, launch, dialog handling and crash scan, arms the game with `TAOM_LONGDEFEAT_AUTORUN`, and presses Cancel on the
Helm's Deep terrain shader dialog. `/game-run` names it for changes under `LongDefeat`. Exit 0 needs the `[Check]` lines of the plan, so
read the run folder before rerunning.
The Board Is Set (#1721) has `tools/run_board_autorun.py`, under the same permission and gate (arm variable `TAOM_BOARD_AUTORUN`, runs in `E:\Temp\board-runs`). A match takes about 7 minutes at 1x and 2 at `--match-speed 4`.
The Seat of Seeing's field trial has its own wrapper too, `tools/run_command_trial.py` (arm variable `TAOM_COMMAND_TRIAL`, runs in `E:\Temp\command-trial-runs`), under the same permission and gate, and `/game-run` drives it for any check a custom battle shows ([add a step for your own work](#a-custom-battle-check-for-your-own-work)). [Its steps and how to read a run](../features/seat-of-seeing.md#field-trial). It refuses a log with no `[Shutdown] clean module unload` line. The same wrapper checks the mumakil and war elephant crews in a custom battle (#1503): `--steps enter,crew_mumakil,crew_howdah` ([what the steps do](../features/mumakil.md#the-crew-steps-of-the-command-trial)). The spider's gaits have one too (#1541): `--steps enter,spider_gaits` ([what the step does](../features/spider.md#the-spider-gait-step-of-the-command-trial)). So do the warg riders (#1563): `--steps enter,warg_gaits` proves their speed and cannot see their gait ([what the step does](../features/warg-combat.md#the-warg-gait-step-of-the-command-trial)). So does a Rhûn chariot team: `--steps enter,chariot_gaits` shows it standing, charging and stopping in seven pictures and names the skeleton the game used, for a team on a swapped horse and harness too ([what the step does](../features/chariot.md#the-chariot-gait-step-of-the-command-trial)). The troop roles steps (#1649 `roles_battle`: Gundabad against Rohan, read by the role counts of the battle; #1652 `roles_outnumbered`: 60 against 180, read by the team board) are in [troop-roles.md](../features/troop-roles.md), "The command trial step". The 3,000-dwarf helmet steps (#1728): `--steps helmets_full_off,helmets_full` compare the fitted-helmet budget off and on in one launch ([what the steps do](../features/skeleton-buffer-guard.md#the-helmets_full-steps)).
All three wrappers share one build check, `tools/autorun_build.py`. Each reads the checkout once, before the game starts, and starts nothing when git cannot answer. A run fails when its `[BuildStamp]` is not that checkout: another sha than HEAD, a `MISMATCH` stamp, a `.dirty` mark the tree does not match, or an uncommitted file under the build's own pathspec newer than the build. A commit made while the game runs does not fail it. Each PASS names the build with its build time.
