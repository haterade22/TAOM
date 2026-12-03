# RCA: the siege storm rule (#1688), 2026-12-03

## Top-line

The storm caution and `aiWallHitFactor` make an AI siege last about as long as the food (#1688). Round 1 reviewed one fixed caution: two Gemini runs, and the Data flow, Engine compatibility and Tooling lenses. Round 2 reviewed the caution that falls with the age of the siege. Standards, Completeness, Efficiency and Design, a consequence report and two blind reviews ran on outside models; Data flow, Engine compatibility, XML and Tooling ran on Claude. One Claude pass read the fixes and judged nine outside findings. Nothing here reached a player.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | `siege_clock.py --check` scored only the day a siege ends. The wall lever made the walls hold longer, and a fort with far too little food still passed, because the storm ended the siege and the food did not. | A new lever makes the old check weaker | The check asked for the end day (`check` on `end_day`), and nobody asked the food question again when the wall lever came. Both Gemini runs read the diff and did not run the tool. The Tooling lens found it. | `food_end_day` builds no ranged engine, and `problems` runs `check` on that day as well as on `end_day`. Test: `MainTests.test_check_judges_the_food_without_the_engines_too`. |
| F2 | MEDIUM | The simulator's camps of 1.2 to 2 times the defenders were a guess. The ledger wrote the camp as strength and the garrison as a number of men, so "about 4 times" compared two units. | Two units in one ratio | The log of campaign A (100 days, 202 sieges that ended) had no defenders' strength. | The ledger key `dstr` is the defenders' strength in the camp's unit. The check judges camps of 3 and 5 times the defenders. |
| F3 | HIGH | `ChronicleService.Step` closed a siege event of the War Chronicle at the latest one more `windowDays` (15 or 20) after its close day, also while an attacker still stood at the town. An AI camp now needs 28 to 57 days for the seven targets, so six of the events would have ended as Held, with the defender's reward, the announcement and the child events, while the camp was still there. | A length that another feature assumes | The old cap was right while a siege lasted about a week. The author listed the features that read the changed seams, and the chronicle reads none of them. | `ChronicleService.SiegeOvertimeDays` (75). Tests `WindowClose_ATownThatFallsAfterALongSiege_IsFell_NotHeld` and `WindowClose_StillBesiegedAtTheCap_Closes`. `check_chronicle` compares the constant in the C# file with the simulated siege of each target in `war_chronicle.json`, and the gate `siege-clock` runs when either file changes. |
| F4 | MEDIUM | `--check` did not judge what the new levers are for. A camp of 3 times the defenders had a first day only; a camp of 5 times and the wall hits were not judged. Caution 1.75 over 21 and 42 days passed, a caution that never falls passed, and `aiWallHitFactor` 0.02 passed (walls of level 3 hold 106 days of fire). The Tooling lens rated it HIGH; Gemini's refute pass confirmed each part and rated it MEDIUM, because the shipped values are good and `SiegeClockShippedConfigTests` pins them. | F1 again | The tests pinned the questions that the check already asked. | `STRONG_CAMPS` gives a camp of 5 times a first and a last day, and `check_walls` wants 28 to 56 days of fire for level 3. Tests: `StrongCampTests`, `WallFireTests`. |
| F5 | LOW | The first form of `check_chronicle` read the middle of the AI's three building plans. The slowest plan takes Caras Galadhon on day 61, one day after the 60 days that the event waited then. | F1 again, in the fix of F3 | The check took the function that the other checks use, and they ask about a median. | `slowest_day`; the wait is 75 days (61, and up to nine more for the food of the market). A target that is not on the map now fails too. |

## Root-cause pattern

F1, F4 and F5 share one cause. The gate asks when a siege ends. A new lever can end the siege by another path, or can have the wrong size, and the old question still passes. After F1 the food got its own question, and the work stopped there: nobody wrote down, for each new lever, the result that it has to move and the two values at which that result is wrong.

F3 is about the length itself. The change did not touch the chronicle, and the chronicle reads no value of the siege clock. It only assumed that a siege is over after a few weeks. The simulator built no chronicle window, and the file list of the gate did not name the two files of the chronicle, so no test could fail.

## Why each agent missed these

- **Round 1, both Gemini runs:** no HIGH. They read the diff and did not run `--check`.
- **Round 2, the two blind diff reviews (Gemini, Grok), Codex and every Claude lens:** none named F3. A diff review reads the lines that moved, and the cap of the chronicle did not move.
- **Gemini's consequence report** named F3. Its packet asked who reads or assumes a value that this change moves, and what happens one and two steps later.
- **The author** wrote F5 while fixing F3. The convergence pass found it.

## Left open

- The storm rule is UNVERIFIED in the game. The check list is `tools/ingame_checks/1688.toml`; campaign A is from before the garrisons and the storm rule, and the run with these values is owed (#1688).
- FOLLOW-UP no issue: `HomelandStronghold` decides its homeland rule on a `Settlement`. `GarrisonModelBoundary` has the same shape, the gates allow it and no player sees it.

## Lessons

- [testing-qa.md](lessons/testing-qa.md): a new lever gets its own question in the gate, and the old question is asked with that lever off.
- [campaign-mechanics.md](lessons/campaign-mechanics.md): a change to how long a thing lasts lists every feature that times it.
- F2 repeats "A budget has a unit for each reader" in [gamemodels-services.md](lessons/gamemodels-services.md), which now names a ratio too.
