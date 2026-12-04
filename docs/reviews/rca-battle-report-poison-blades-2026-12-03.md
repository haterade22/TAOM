# RCA: the battle role report and the poisoned blades (#1726, #1720), 2026-12-03

One HIGH and three findings that repeat a recorded cause, found by the deep review (Data flow, Engine, XML with Tooling) and by Codex before the commit. No player saw any of them. All are repaired and each has a check that fails without the repair.

## Findings

| # | Sev | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|---|
| 1 | HIGH | Nine of the 38 troops of the variant `venom_blade` strike with a mace in every battle set, and `dg_orc_reaver` in four of five. A blunt blow never poisons, so they could not, while their page said "Poisoned strikes". | data against code | The list was written from the role ("every melee foot soldier of Dol Guldur") and checked against the role. The shipped data test asked for the same rule, so it held the fault in place. Nobody opened a kit. | `PoisonedBladesHaveAnEdge` (`tools/tests/test_troop_duel.py`) reads the weapons of each listed troop from the install and fails when less than half of his battle sets cut or pierce. It was red on the old list. |
| 2 | MEDIUM | An effect that nobody used stayed as bright as the others: `AlphaFactor` was bound on a brush widget, which never reads it. | Gauntlet | The lesson of 2026-09-30 is about text widgets, and the picture widget of TAOM was taken for a plain one. | A prefab test holds `Brush.GlobalAlphaFactor` and forbids `AlphaFactor` in the file. The lesson names every brush widget now. |
| 3 | MEDIUM | In co-op, a report that was open when a simulated battle ended kept the numbers of the moment before. BannerlordCoop skips `SPScoreboardVM.OnTick` once such a battle is over, and the refresh sat inside that method. | co-op | The design named the method that the two view models declare, and did not ask who else patches it. | The last refresh hangs on the property `IsOver`. The list of Coop's patches on a method belongs to the choice of a mixin's refresh method. |
| 4 | MEDIUM | The test "a blow that TAOM wrote poisons nobody" looked up a field that does not exist, and returned. It passed without an assertion. | vacuous test | It was written without running the code, and a green test was taken for a proof. | It enters the real scope and has a second half in which the same blow poisons. |

## Repeats of a recorded cause

- Finding 1 repeats "A role override is chosen by the kit and by what it takes away, never by the name" (`lessons/data-content-cultures.md`, 2026-11-29). The gate above is new.
- Finding 2 repeats "Fade a TextWidget through `Brush.GlobalAlphaFactor`, never `AlphaFactor`" (`lessons/localization-ui.md`, 2026-09-30).
- Finding 4 repeats "A test must be able to fail, ban vacuous assertions" (`lessons/testing-qa.md`). No machine check: an early `return` in a test is legal where a game file is absent. The nearest check is the review of each new test for the line that fails.

## Why each reviewer missed these

- The builder (an outside model) cannot run code and cannot read the Armory, so findings 1 and 4 were out of its reach. The packet gave it the list by role.
- Data flow found 3 and not 1: it followed the hit through the code and took the list as given.
- Codex found 4 and not 1 or 2: both need files outside the checkout.
