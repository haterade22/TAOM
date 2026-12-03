# Ladder queue slot search

## Overview

In a siege, soldiers who wait for a ladder, a siege tower or a gate stand in a queue. When a soldier joins, the engine
searches for a free place. This feature makes that search score each place once. The place chosen does not change.

## Why This Exists

- **Vanilla behavior:** `LadderQueueManager.AddAgentToQueue` (v1.5.7) scores every slot of the last row with
  `GetScoreForAddingAgentToQueueIndex`. That method calls itself for both empty parent slots and keeps no result, so the
  number of calls grows exponentially with the empty rows in front of the last queued soldier.
- **When rows are empty:** an order or a death takes many soldiers out at once (`OnFormationFrameChanged`,
  `ConditionsAreMet`), and the list is trimmed only from its end, so one soldier left at the back keeps the empty rows in
  front of him. He can walk forward about one row per queue update (0.2 to 0.3 s). Each soldier who joins before then pays
  for the rows that remain.
- **Without this feature:** one soldier who joins a deep, empty tower queue can hold a worker thread for seconds, and the
  main thread waits for it in `ManagedScriptHolder.TickComponents`. The battle stands still with no error (#1693).

The player report behind #1693 (1,791 soldiers, `sturgia_castle_siege_001`) froze in that parallel loop for 21 s after a
charge order, and again at the end of the battle until the player ended the game. UNVERIFIED: that the queue search was
the cause. The freeze sampler records the main thread only, so the log names the loop and not the component.

## Measurements

One search on the installed v1.5.7 class, run in the test host on the desktop on 2026-12-02, with the numbers the engine
passes for a tower and a ladder. "Empty" means only the last slot is filled.

| Queue | Slots | Engine calls | Engine | With the patch |
|---|---|---|---|---|
| Tower, empty | 100 | 19,273 | 1.6 ms | 0.03 ms |
| Tower, empty | 200 | 1,097,140 | 84 ms | 0.03 ms |
| Tower, empty | 300 | 42,841,431 | 3,383 ms | 0.08 ms |
| Ladder, empty | 400 | 694,149 | 69 ms | 0.14 ms |
| Ladder, empty | 600 | 10,638,619 | 1,022 ms | 0.12 ms |
| Tower, full | 300 | 25 | 0.01 ms | 0.02 ms |
| Ladder, full | 600 | 54 | 0.04 ms | 0.04 ms |

## Architecture

`Patch185_LadderQueue` has two classes:

- `LadderQueueAddPatch` opens a `SlotSearchMemo` for one `AddAgentToQueue` call. Its finalizer closes the memo, also when
  the engine method throws.
- `LadderQueueScorePatch` answers a slot that this search has already scored, and keeps each new score. The engine's own
  code computes every score, so an engine change to the formula needs no change here.

The agent's position and the queue do not change while a search runs, so a kept score equals a new one. The memo is per
thread, because the queues tick on worker threads (`OnTickParallel`). With no search open, `LadderQueueScorePatch` does nothing.

Cost: one array lookup per scoring call. Nothing is allocated after a thread's first search, except when a queue grows past
the array.

## Configuration

None. The result is the engine's, so there is nothing to choose.

## Log line

```
[LadderQueue] slow slot search avoided: engine_calls=42841431 slots_scored=305
```

`engine_calls` is the number of scoring calls the engine alone would have made, about 12,700 per millisecond in the
measurement above. The first line needs 250,000 calls (about 20 ms), and each later line a search ten times worse than the
last one written in the same game session. The line proves that a deep, empty queue occurred in that battle. A missing
line proves nothing: many searches below the limit can add up, and a worse search earlier in the session raises the limit.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/LadderQueue/SlotSearchMemo.cs` | The scores of one search, per thread |
| `Main/Features/LadderQueue/SlotSearchReport.cs` | The log line |
| `Main/Features/LadderQueue/LadderQueueModule.cs` | Feature module |
| `Main/Features/LadderQueue/Hooks/LadderQueueAddPatch.cs` | Opens and closes a search |
| `Main/Features/LadderQueue/Hooks/LadderQueueScorePatch.cs` | Answers and keeps scores |

## Tests

- `LadderQueueSlotSearchTests`: the engine's own class with and without the patches. The same slot and score on queues of
  three shapes, each slot scored once in a deep empty queue, the exact engine call count, no reuse between searches, and a
  search that closes when the engine method throws.
  Also the report of a slow search, the Harmony cases (a stripped prefix, a later finalizer that throws) and the module.
- `SlotSearchMemoTests`: the memo alone, with its thread isolation.
- `SlotSearchReportTests`: when a line is written.

## How to verify in game

**Preconditions:** a siege assault as the attacker with 1,000 or more soldiers and siege towers or ladders. No setting.

1. Let the soldiers gather at a tower or ladder, then order Charge, Hold and Charge again several times. The battle must
   not stand still. `[MissionStall]` must not appear in the TAOM log.
2. Look for `[LadderQueue] slow slot search avoided` in the TAOM log. Divide `engine_calls` by 12,700 for the milliseconds
   that one search would have taken. A count in the range of the reported 21 s freeze supports the cause named in #1693.
