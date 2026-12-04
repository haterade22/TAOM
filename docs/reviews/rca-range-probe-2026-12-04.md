# RCA: the range probe of #1680 (deep review, 2026-12-04)

## Top line

The #1680 fix lets the range check line read a longbowman built after the Troop Roles gate: a queue
(`RangeProbeQueue`) filled at each spawn and a runner (`RangeProbeRunner`) that probes the first queued
soldier who holds his bow. `/deep-review` at tier 1 ran three lenses (5 Data flow, 2 Engine behaviour, 3
Runtime cost) and two outside runs (Gemini), with one refute pass on the outside findings. No finding was
CRITICAL or HIGH. This file exists because one finding repeats a cause that the lessons record twice. Every
finding named here was corrected in the same session, before any commit. A re-review of the fixes (the Data flow
lens and one outside run, with a refute pass on the outside findings) found LOW items only, listed below.

## Findings and root causes

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | LOW | The queue's producer and its drain had different gates. `TroopRoleRuntime.Warm` offered a longbowman at every spawn while the gate was live, in any mission mode, but the runner drained the queue only from `TeamBattleTicker.Tick`, which runs in `MissionMode.Battle` alone. A hideout assault is fought in `Stealth`, so its longbowmen waited until the mission's end and were never read. The runner's own fault latch (`_disabled`) was private, so after a throw `Warm` filled the queue again with soldiers that nothing drained. At most four entries, cleared at mission end, with no effect on play: the cost was a check line that could not reach a verdict there. | A queue whose drain sits behind a gate that its producer does not share. Repeat of "A latch that stops a queue's drain must also stop its producers" (state-lifecycle-save.md, #607) and of its #1690 addendum on a mode test. | The author copied the shape of the chariot wheels (#1719), whose runner sits in `Tick` beside the morale sway, and checked the new queue against that sibling rather than against the trap sheet row. The row in `traps/mission.md` names "a hit queue", and this queue is filled by spawns, so the row did not read as covering it. The cross-examiner refuted the Stealth half as "documented scope", because the runner's summary stated it. | The drain runs in `TeamBattleTicker.TickHits`, on every live frame whatever the mode, and the stand-down moves into the queue (`RangeProbeQueue.StandDown`), which then refuses every offer until `Clear`. `MarksmanWiringTests.TheRuntime_OffersEachSoldierBuiltWhileLive_ClearsTheQueueWithTheMission_AndEveryLiveFrameRunsTheProbe` fails when the drain leaves the body of `TickHits` or the catch stops calling `StandDown`; `RangeProbeQueueTests.StandDown_EmptiesTheQueue_RefusesEverySoldierForTheMission_AndClearLiftsIt` proves the latch stops the producer. The trap row now names any queue filled by a spawn or a hit. |

A machine check of the general pattern (every producer of a queue shares its drain's gates) would need to
know which method fills which queue and under which condition each one runs; no gate of the repo reads that,
and a text pin per queue is the nearest check. The chariot wheels (`WheelsStore`) have
the same shape, carts registered in `Warm` and drained in `Tick`, but no war machine troop fights in a
`Stealth` mission and the store's tables have fixed sizes, so nothing waits that matters.

## Other findings, corrected the same way

- One place for each troop (MEDIUM, the Data flow lens and both outside runs): the first four longbowmen built
  took every place, so four elves on their bow's speed floor kept a Dale longbowman of the same spawn out.
- An allocation test for the queue's offer and tick (MEDIUM, the Runtime cost lens: design gate 3).
- Wiring pins for the runner's drain and stand-down, the probe's guard, and a null-guard test (LOW).
- A fail line on the probe's stand-down (LOW, the fix re-review: the Data flow lens and the outside run): the
  Poison, Effects, Wheels and Reckless lines fail with `reason=stood-down` after their stand-downs, and the range
  line skipped with `reason=none`. `TroopRoleChecksTests.Range_TheProbeStoodDownAfterAThrow_Fails_EvenWithAReading`.
- From the fix re-review (LOW): the drain pin read file-wide offsets, so `_ranges.Tick();` moved into `Clear()`
  still passed (it now reads the body of `TickHits`); the held-out test asserted a reload with a row that had no
  reload percent; a soldier built without his bow in hand keeps his troop's place, which the doc did not name; the
  trap row named a Troop Roles method as advice for every mission queue.
- Text: the cost paragraph that still said "nothing per frame", the comments that said the read happens only
  at the gate, a comment premise the engine code does not prove (a stat update after the wield), the aura case
  among the causes of a false fail, and `passes=` counting the probe's two updates.

## Refuted or not taken

- `[ThreadStatic]` on the held-out field: refuted. The field is compared to one agent by reference, and the
  engine runs the mission behaviours' ticks after `WaitTickCompletion` and before the agents' async tick.
- A restoring stat update in a `finally` when a range read throws: no caller produces that throw, and the
  soldier's next stat update (his next shot) restores the values.
- Queuing the longbowmen on the field at the gate with no bow in hand: every one of the 105 battle lines read
  showed no agent at the gate, so this adds code for a case no run has shown.
- From the fix re-review, refuted with the line that shows it: a test for the second list on a drop (a
  reinforcement of the troop just read is queued again, `RangeProbeQueueTests.cs:204`, and a cleared queue holds no
  troop, `:237`); a test that the troop is compared by reference (`MBObjectBase` overrides only `GetHashCode` in
  v1.5.7, so `Equals` is reference equality for a character); nullable parameters on `Offer` (the sibling stores
  `WheelsStore.Register` and `RoleEffectStore.Post` use the same non-null parameters with a guard).
- Measuring the spread sum before the update to remove the aura case: it changes what `spread=` means and 15
  test sites for a narrow band; the doc names the case instead.

## Why each lens found or missed F1

The Data flow lens found both halves (the latch and the mode). Both outside runs found the mode half, and the
second found the latch half. The Engine lens and the Runtime cost lens read the engine calls and the frame cost,
which F1 does not change.
