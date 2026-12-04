# RCA: the save probe could delete a player's progress (#1713, 2026-12-03)

Review before the first commit: one Claude agent with the lenses 5 and 2, Gemini in two runs and Codex, all blind. Only the Claude agent found F1.
The probe is a developer's console command and never ran in a game, so nobody lost a save.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The probe saves with the engine's "save as", and "save as" makes its file the active slot (`MBSaveLoad`). After a probe, the player's "Save", "Save and exit" and the quick save key wrote into `taom_probe_full`. `taom.save_probe delete`, or the next probe with the same name, deleted that file. | A side effect of an engine call on shared state | The code looked at what the call writes, the file, and not at what else it sets. The class summary said "can never delete a save of the player", and the delete rule was the file name alone. | The slot is put back after every probe. Each file that a probe writes has a marker in its metadata, and a `taom_probe*` file without the marker is never written over and never deleted. Tests for both. |
| F2 | MEDIUM | The second save of a pair was asked for at once. When the first one failed, the second one ran later with no filter and stayed on the disk. | A queue treated as a call | The test fake finished both saves in order, with success. | The second save is asked for from the end of the first, when that one succeeded. The test lets the first one fail. |
| F3 | MEDIUM | The comparison left out the time of the war check that only a filtered save pays, so a filter that is slower could pass. | A measurement that leaves out its own cost | The time was measured around the filter only. | `WarStateForSave` is timed, logged and part of the filtered time. |

## Root-cause pattern

An engine call that takes a name can also make that name the current one. Before a tool uses an engine call on the player's state, list every
field that the call writes, and put back each one that outlives the tool. A name pattern is no proof of who wrote a file: what a tool may delete
needs a mark that only the tool writes. The lesson is in `docs/reviews/lessons/state-lifecycle-save.md`.
