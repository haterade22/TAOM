# RCA: the duel wall of the command trial (deep review, 2026-12-04)

## Top-line

The `/deep-review` of the duel wall (the sixth `--duel` word, #1738 and #1740) found 1 HIGH (engine lens), rated MEDIUM here
because only the unattended test driver meets it and no player does, plus LOW items from the tooling lens, the data-flow lens and
Gemini. The HIGH repeats a recorded cause: the driver gave side A Shield Wall and then a stop order, and under a stop order each man
stands where he is, so the wall never closed. SmartCavalry froze its riders the same way (#586,
`docs/reviews/rca-smart-cavalry-2026-09-13.md`). All findings were fixed before the commit, except the three LOW items named below.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | MEDIUM (engine lens HIGH; test driver only) | `CommandTrialHost.OrderBoth` gave a walled side `SetArrangementOrder(ShieldWall)` and then `SetMovementOrder(MovementOrderStop)`. Stop is `StandGround`, and for it `Formation.GetOrderPositionOfUnit` returns `unit.GetWorldPosition()` (`Formation.cs:1403-1404`, v1.5.7), so no man walked to his Shield Wall slot and the wall kept the 0.76 m gaps of Line. The engine's own Shield Wall order first turns a stop into a move to the formation's order place (`OrderController.cs:359-364`, `TryCancelStopOrder` at 1716-1726). | Engine order taken by its name | "Stop" was read as "hold the formation here". The lesson that says so (adapters-taleworlds-api.md, "A Stop order holds each rider where it stands") lives in a category file that nobody reads before a trial driver change, and no gate held it. | The wall branch now gives a move to `formation.CreateNewOrderWorldPosition(None)` and then Shield Wall, as the engine does. New gate `FormationStopOrderGateTests`: no block of `Main` or `Client` gives a stop order beside `SetArrangementOrder(` or `SetPositioning(`. |
| F2 | LOW (engine lens) | The doc and the summary said Shield Wall given again "only refreshes its shape". `Formation.SetArrangementOrder` calls only `ArrangementOrder.SoftUpdate` for the same type, and that acts on Scatter alone (`ArrangementOrder.cs:154-161`). | Engine claim not read | The sentence came from a reading of the method name. | Fixed in the doc and the summary, with the line. |
| F3 | LOW (engine lens) | The doc did not say that a walled A never chooses to shoot: Shield Wall under a non-charge order gives the `DefensiveArrangementMove` set, whose ranged weight is 0 (`HumanAIComponent.cs:736`, 805-807). | Missing effect | Nobody read the behaviour set that an arrangement selects. | One sentence in the doc: expect `a_shots=0`. |
| F4 | LOW (engine lens, older text) | The doc said the team AI takes back a formation it splits. With both teams under a player general it cannot split a formation off AI control (`Formation.IsSplittableByAI`, `Formation.cs:330-342`; `TransferUnitsAux` at 2154-2157), and the doc left out the hand-back when the hero dies. | Old engine claim | It predates this change. | Fixed in the same paragraph. |
| F5 | LOW (tooling, data flow, Gemini) | The wrapper refused an empty sixth word that the game reads as `charge`; the side's case folding and the order list had no test; the error text, the tools README row and the host summaries kept the old shape. | Parser twin drift | The change aligned the empty fifth word and not the sixth; no mutant ran on the new lines before the review. | Fixed, with tests that kill each mutant (four mutants run, four killed). |

Not fixed, each LOW: the `[SeatTrial] armed:` line does not name the order (its text is pinned and the result line already says
`a_order=`); `troop_duel_fit_data._turned` does not restore `a_order` (nothing reads it); two test fixtures keep the old line shape
(the parsers do not depend on key order).

## Why each lens missed or found it

- **Engine lens (2):** found F1 to F4 by reading the order chain to `GetOrderPositionOfUnit`.
- **Data-flow lens (5):** traced the orders to the role effects that read `ArrangementOrder.OrderEnum`, which the stop does not change,
  so the check lines stayed right while the shape was wrong. It saw no fault, because none of its rules asks where each man goes.
- **Tooling lens and Gemini:** read the wrapper and the text; the engine was out of their scope.

## The gate

`TAOM.Tests/Infrastructure/FormationStopOrderGateTests.cs` reads every `.cs` file under `Main` and `Client`, takes the innermost
block around each `MovementOrder.MovementOrderStop`, and fails when that block also calls `SetArrangementOrder(` or `SetPositioning(`.
One site was there when the gate came: the brace probe's `BraceHoldLine` (`CommandTrialHost.Brace.cs`), which gives a stop and then
Line. Its test pins the stop ("the line holds"), so it is the gate's one named baseline entry, and a new entry needs Mike's word. `FOLLOW-UP` (no issue: the brace probe's own game runs judge its line, and the gate stops the pattern from
spreading).

## Lesson

The recorded lesson gets this repeat in its source line; the durable rule is now the gate, not the text.
