# RCA: the gate for the campaign map passed maps that break in the game (#1704, 2026-12-03)

Review of `tools/check_map_places.py` before its first commit (Tooling lens). Three HIGH findings: the gate judged a place by what the
repaired map has, not by what each line of the engine asks. No player saw anything: the live map of 2026-12-03 has none of the faults that the gate missed.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The gate never read the scene's own level list. Without `looted` in it, the first fault of #1704 comes back and the gate says 0. | Input not read | The repair script adds the line to the list, and the gate was written from the parts of the places. | The gate reads the list, names and masks; one test for each name and each mask. |
| F2 | HIGH | A place inside an ordinary group passed, although the engine looks at the top level and in `campaign_icon_capsule` entities only and the campaign load throws. | Search wider than the reader's | The search was copied from the repair script, which must find a place anywhere. | The search is the engine's; tests for the group, the capsule and a group in a capsule. |
| F3 | HIGH | Minimums where the engine needs exact numbers, and no number at all for the attackers' ranged places: 3 places throw when the fourth engine fires, 5 throw in a siege of the player. The order of the walls was in the document and not in the gate. | Minimum for an array index | The document said "a place works without them", from the base game's data, not from `CalculateDataAndDurationsForSiegeMachine`. | Exact numbers and the order; a test under and over for each. |
| F4 | MEDIUM | A wall with no broken piece, a `settlements_scripts` entity with no script, a banner under a group with no wall level, and a missing `lz4` (exit 1, not 2). | Same | Same. | One rule and one test each. |

## Root-cause pattern

All four have one cause: the demands came from the data of two good maps and from the repair script, and the engine lines were read for the parts that were
broken. A gate for a file that the engine reads needs the list of its READERS first: each line that indexes, compares or looks up something in the file, with what
happens when it is absent, one too few, one too many or elsewhere. The earlier lesson "break each value it owns" was followed, but a gate owns only the values that it knows.

## Why each lens missed or found it

Only the Tooling lens ran on the tool. It read `SettlementVisual`, `SettlementVisualManager`, `MapSiegePOIVM` and the native lookup, and broke the live scene in memory for each demand.
