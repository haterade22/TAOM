# RCA: duel list and fast battles (#1678 step 3, 2026-12-03)

## Summary

Step 3 runs many custom battles in one game process, at a fixed mission step and not drawn. Four reviewers read it before any commit:
the Data flow, Engine and Tooling lenses of `/deep-review` and one Gemini run. Two HIGH findings were confirmed against the code. Both
come from the same move: a thing that was true for one battle in one process at the speed of the clock was taken as true for a list of
battles at five times that speed. Nothing had been committed or used for a decision. The eleven lower findings were repaired with tests.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The waits and attack cooldowns of the creature behaviour trees read `DateTime.UtcNow`. A battle at five times the clock gives an elephant, a warg, a troll or a foot dwarf about a fifth of its attacks for each second of the battle, so every fast duel with such a troop measures another fight. Players had the same fault at the fast-forward speed, in slow motion and in a pause. | Two clocks in one battle | The fidelity proof compared four pairs (archers, a shield wall, two-handed men, riders), and one of them did run wall-clock trees: the riders pair, `harad_reg_scout_cav` against `ironpass_ram_rider`, is 30 dwarfs on 30 war rams, and both logs hold `[DwarfAttacks] 30 tree(s) built late` and `[WarRam] 30 tree(s) late-attached`. The numbers that the proof compared (margin of kills, shares of blows, damage of a blow, length) could not show it: a ram's attack cooldown is 35 s on the wall clock (`WarRamConfig.AttackCooldownSeconds`, read through `ElephantLikeAttackOffCooldownDecorator`), a fast battle of that pair lasts about 10 real seconds and one in real time about 54, and none of the compared numbers is an attack of the ram. The design note said "the load of the PC changes the speed and not the battle" without a search for readers of the wall clock. The wall clock was also written down as intended (`docs/features/elephant.md`, and a test that pinned it), so nobody read it as a fault. | The trees move to mission time in #1708, with a gate: `CreatureTreeClockTests.CreatureTreeCode_NeverReadsAWallClock` will fail on a wall-clock read in creature tree code. Until #1708 is on trunk nothing fails on `DateTime.UtcNow` there (the test that exists, `CreatureTreeCode_NeverReadsDateTimeNow`, asks for it), and the runner's documents send such pairs to real time. For each system with timers the proof compares a number of that system itself, its attacks for each mission second, as the third acceptance point of #1708 does. |
| F2 | HIGH | The runner judged each battle by its own part of the log. The game writes some faults once for a process: a `[CrashReport]` block (throttled by `CrashBundleThrottle`), a `[PatchApply]` failure and the thread guard's line. With such a fault in battle 1, battles 2 to 20 were recorded as `ok` although the same patch was missing in them. | Evidence that is written once, read for each item | The single-battle runner was right to read the whole log, because the log was one battle. The batch mode cut the log, and the cut was tested for lines that repeat in each battle only. | `battle_text` gives the judge the boot part, the once-for-a-process lines of every earlier part, and the battle's own part. Tests: a crash block in part 1 of 3 refuses all three battles, a failed patch in part 1 stops the night, and a crash in part 3 leaves battles 1 and 2 `ok`. A role or stamina data file that does not parse is written once too (the config providers load it in a `Lazy` inside battle 1), and the list now holds both lines, each tied by a test to the text in its C# source. |

## The pattern

A check that is right for one item in one process loses its meaning when the process gets many items, and it does so in silence: the list
runs, the records look complete, and only the content is wrong. Two questions find it before the build:

1. Which state or evidence does the process hold once, and which item is it charged to?
2. Which clock does each part of the measured system read, and does the new pace move all of them together?

F1 is a repeat. [The Fords of War RCA](rca-fords-of-war-2026-10-31.md) has the warg's return time on the wall clock, judged on mission
time, as its finding L2. That repair changed one reader. The other readers stayed, because nothing failed on them. This time the gate
is planned with the repair (#1708).

## Why each reviewer missed or found it

- **Data flow lens:** found both. It followed the fixed step out of the diff to every system that it does not move (F1, HIGH), and a
  crash block from battle k to the records after it (F2, as two MEDIUM findings).
- **Engine lens:** found F1, with the list of the wall-clock reads, and the line of `elephant.md` that states them as intended.
- **Tooling lens:** found F2 as HIGH, with a run that shows it, and made 33 deliberate breaks, six of which the suite did not notice.
- **Gemini:** found neither. It read the changed files and their neighbours, and reported five MEDIUM and five LOW findings in them, all
  correct. The trees and the crash throttle are outside the changed files.
- **The builder (this session):** wrote the sentence about the load of the PC from the engine's handling of the frame time alone, and
  chose the proof pairs for their weapons, not for the systems that they run, and did not see that the riders pair runs two of them.

## Lessons recorded

Two entries in [lessons/testing-qa.md](lessons/testing-qa.md): "Before you change the pace of a battle, list every clock that its systems
read" and "When one process serves many items, carry the once-for-a-process faults to every later item".
