# RCA: The Board Is Set, pre-commit review (#1721, 2026-12-04)

## Summary

The Board Is Set is a turn-based mode inside a normal mission. The tier 1 review before its first commit ran the Data flow,
Engine, Runtime cost, XML and Tooling lenses and two Gemini runs, and cross-examined every HIGH both ways. Three HIGH findings were
confirmed against the code. All three come from the same move: the mode reused a mission path built for real-time battles and
checked only the entry it wrote itself, while the engine or another TAOM path reached the same place by a second entry. Nothing had
been committed or shipped. Each fix has a test that fails on the old code. The second wave, which these HIGH findings started, found
three MEDIUM findings that repeat recorded lessons ([Second wave](#second-wave)).

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The board's behaviour filter (`BoardMissionPolicy`) ran only in `SubModule.AddTaomBehavior`. `FeatureModuleHooks.AddMissionBehaviors(mission, AddBuiltTaomBehavior)` passes the other method as a method group (`SubModule.cs:2414` now), so every feature module's mission behaviour (troop roles, stamina, hero abilities, lost footing and the rest) joined a board match and could act on soldiers outside the dice. | A filter on one of two doors | The source-text pin counted the literal call `AddBuiltTaomBehavior(behavior);` and the check before it. A method-group pass has no `(behavior)`, so the scan read less than the engine runs. | The check now sits inside `AddBuiltTaomBehavior`, the one method that adds TAOM's own behaviours and the feature modules' behaviours. `SubModule_AsksThePolicy_BeforeItAddsAnyBehavior` pins its place, and allows one other `AddMissionBehavior` in the file: the battle-load closer (`BattleLoadPhaseBehavior`). Because the policy check made `AddBuiltTaomBehavior` longer, the co-op pin `CoopMissionAddFilterPinTests` now reads that method to its end, not a fixed 900 characters (decision d-20261204171734-3232; the maintainer approved this gate change on 2026-12-04). `ShouldAdd_TheFeatureModulesBehaviors_OnlyTheGuardAndTheMeasurersOnTheBoard` runs every `FeatureModules.All` declaration through the policy, so a new module is judged by the test, not by the scan. |
| F2 | HIGH | Tab is the board's "next squad" key (`BoardKeys.Next`). `MissionState.OpenNew` opens a friendly mission (`Mission.cs:956`, `IsFriendlyMission = true`), and a friendly mission ends on game key 4, Leave, which is Tab (`Mission.cs:3767-3771`, `GenericGameKeyContext.cs:54`). Held for 0.6 s of mission time (the leave timer), the key ended the match through the engine's exit, without the board's `EndGame` and with a partial match report. | An engine default that the launcher never read | `BoardMissionLauncher` discarded the return of `OpenNew`, as `FordsMissionLauncher.cs:86` does. The Long Defeat and Story Missions launchers set the flag with a comment that names this exact fault (`LongDefeatMissionLauncher.cs:94-96`, `StoryMissionLauncher.cs:75-77`), but no lesson or rule carried it, and the board's key map was designed after its launcher. | `mission.IsFriendlyMission = false` after `OpenNew` (`BoardMissionLauncher.cs:67`), pinned by `BoardMissionLauncherTests.Launch_TheMissionItOpens_IsNotFriendly`. Lesson below. |
| F3 | HIGH | A muster exchange (`BoardMusterVM` command, and the hand player in `BoardFieldView.OnMissionScreenTick`) and a deploy-time redeploy (a click in the field view) reached `BoardStageAdapter`, which fades, spawns and places agents, from the UI and view phase. The project rule puts spawns and fades in `OnMissionTick` because agent ticks run in parallel (`MissionState.cs:201` ticks with `asyncAITick: true`; `Mission.cs:3615` `TWParallel.For(0, AllAgents.Count, ...)`). | A UI entry that writes mission state | The rule was known (`csharp-architecture.md` item 2: "Blows, spawns and fades belong in `OnMissionTick`"), and the playing phase obeys it: `BoardDirector.Tick` runs from `BoardMissionLogic.OnMissionTick`. The deploy phase was added later through `BoardSession.Exchange` and `Redeploy`, two methods that look like data calls; nobody traced them through the director to the stage. Lens 2 asked the thread question and left it UNVERIFIED. | `BoardDirector` queues both stage calls (`_staging`) and drains the queue at the start of `Tick`, before the deploy-phase return. `BoardMusterTests` asserts no stage exchange before `Tick` and exactly one after it; `BoardDirectorTests` does the same for a placement. Recurrence line added to the console-command lesson. |

## The pattern

Each defect had a guarded door and an unguarded one. The filter guarded the call the board's own code made and not the method group
the feature modules use. The board's exit was its own code, and the engine's Leave key is a second exit. The stage was called from
the mission tick in play, and from the UI in deploy. Two questions find this class before the build:

1. Which other caller reaches the line I guard? Grep the method name without the parentheses, and read the engine default of the
   object I receive.
2. From which phase of the frame does each caller run? A VM command, a view tick and a console command are not the mission tick.

F3 repeats the console-command finding of [rca-staged-siege-2026-10-29.md](rca-staged-siege-2026-10-29.md) (finding 5), with a
Gauntlet command in place of the console. F1 repeats the class of [rca-taom-client-b4c-2026-10-22.md](rca-taom-client-b4c-2026-10-22.md)
F1 and F2: a source-text gate that passes a wrong program.

## Why each reviewer missed or found it

- **Engine lens (2):** found F1 and F2 as HIGH, with the engine lines for the Leave key. It raised the thread question behind F3 and
  marked it UNVERIFIED (it asked for a native decompile of the async join).
- **Data flow lens (5):** found F1, with the data flow from `TaomFeatureModule.MissionBehaviors` to `AddMissionBehavior` and the gap
  in the test oracle. It did not reach F2 or F3.
- **Runtime cost lens (3):** found F1, as the cost of the feature-module behaviours (26 `MissionBehaviorDecl.Of` declarations) ticking in a board match.
- **Gemini, run 1:** found F1. **Gemini, run 2:** found F1 and F3, with the full call chain from `BoardOfferVM.ExecuteTake` to
  `SpawnTroopWithAgentBuildData`. Neither run found F2. Gemini confirmed F2 in the cross-examination
  ([raw](raw/gemini-crossexam-board-is-set-2026-12-04.md)).
- **The builder (this session):** wrote the policy check where the board's first symptom appeared and pinned that line, chose Tab
  for the board's keys without reading what the engine binds to it in a friendly mission, and added the deploy phase as session calls
  without a check of the phase they run in.

FOLLOW-UP (no issue: Fords of War binds nothing to Tab, so its friendly flag is the engine's normal leave and no report says it is
wrong): `FordsMissionLauncher.cs:86` also discards the mission `OpenNew` returns; if Fords ever binds Tab, it needs the same line.

## Second wave

Each of these was rated MEDIUM: no path a player sees reaches it (cross-examination rule 5). Each repeats a lesson that names its
own prevention, so the RCA records it.

| # | Sev | Bug | Repeats | Why missed | Preventive action |
|---|---|---|---|---|---|
| W1 | MEDIUM | The draft manifest `tools/ingame_checks/1721.toml` failed a session only on a `[Check] ... result=fail` line. A first match left by Escape after a wrong look, and every `[ERROR] [BoardIsSet]` line, write no `[Check]` line, so a session that held one and then a clean match passed. A pass line whose fields moved did not read FAIL. | [build-tooling-workflow.md](lessons/build-tooling-workflow.md) "A new in-game check manifest is loaded by tools/tests" (#1121: one tag for every error text, one `fail` pattern for it, a test that scans the source) and [testing-qa.md](lessons/testing-qa.md) "A wrong world can write a pass line" (#1409) | The manifest was written for the line the feature writes when it works. The wrong worlds (a fault, a match left early) write other lines, and nobody listed them. | The fail list holds the mode's error tag and any `[BoardIsSet][Match]` line with `refused` or `wrong` above 0; the manifest has no absence line. `BoardIsSetManifestTests` (6 tests) judges a pass, a fail, an earlier wrong look, an error line, no match and moved fields; three of them fail on the draft. `BoardErrorLineTests.EveryErrorTheModeLogs_CarriesTheTagTheManifestFails` scans the source. |
| W2 | MEDIUM | No test rendered the `[Match]` and `[Check]` lines through the real `OutcomeLog` and judged them on the manifest, so a change of the line format would read NOT REACHED with every test green. | [testing-qa.md](lessons/testing-qa.md) "A verdict manifest needs a test that renders the real line and judges it" (2026-11-12) | The report's tests asserted the detail through a substitute `IOutcomeLog`, and the Python tests did not exist. | `BoardRunReportTests.RenderedLines_OfAPassAndAFail_AreTheOnesTheManifestFixturesHold` renders both lines through the real `OutcomeLog` and requires each in its fixture; `BoardIsSetManifestTests` judges the same fixtures. |
| W3 | MEDIUM | The panel's and the muster's commands that do work (begin, guard, call, next, end turn, leave, again, and the muster's exchange) had nothing to catch a throw, and Gauntlet's command dispatch rethrows. | [localization-ui.md](lessons/localization-ui.md) "A Gauntlet command handler is an entry point: guard it like a patch" (2026-10-01) | The guards went where the engine calls TAOM (the mission tick, the views); a view-model command did not read as an entry point. | `BoardClick.Safely` logs the fault and drops the click. `BoardClickTests` pins that every command of `BoardHudVM`, `BoardMusterVM` and `BoardOfferVM` that does work runs inside it. |

The Standards lens (1) quoted the command handler lesson for W3. W1 and W2 came from the second wave's reading of the manifest and
its tests.

## Lessons recorded

- [lessons/adapters-taleworlds-api.md](lessons/adapters-taleworlds-api.md): new entry "A mission from `MissionState.OpenNew` is
  friendly: set `IsFriendlyMission = false` before a mode binds Tab".
- [lessons/build-tooling-workflow.md](lessons/build-tooling-workflow.md): a recurrence line under "A source-text gate must fail on
  the wrong code, not only on missing code".
- [lessons/harmony-il.md](lessons/harmony-il.md): a recurrence line under "Never write engine AI or mission state from a console
  command: queue it for OnMissionTick".
- [lessons/build-tooling-workflow.md](lessons/build-tooling-workflow.md): a recurrence line (W1) under "A new in-game check
  manifest is loaded by tools/tests, which the C# suite never runs".
- [lessons/testing-qa.md](lessons/testing-qa.md): recurrence lines under "A wrong world can write a pass line" (W1) and "A verdict
  manifest needs a test that renders the real line and judges it" (W2).
- [lessons/localization-ui.md](lessons/localization-ui.md): a recurrence line (W3) under "A Gauntlet command handler is an entry
  point: guard it like a patch".
