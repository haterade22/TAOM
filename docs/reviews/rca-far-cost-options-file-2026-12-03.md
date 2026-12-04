# RCA: the far soldiers step could leave the game's options lowered (#1718, 2026-12-03)

Review before the first commit: Codex, Gemini and Grok blind, then one Claude agent with the engine's native code. Only the last one found F1.
The step never ran in a game, so no options file was changed.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The step lowers graphics options and applies them with `NativeOptions.Apply`. Code, document, issue and a test said that this never writes `engine_config.txt`. The engine's apply always ends with the save of that file, and so does its shutdown. After a crash in a lowered window the options stayed low, and the next run took them as its baseline. | An engine effect taken from a name | The sentence came from Lighten the Host, whose adapter has a parameter `persist`. With false it leaves out `SaveConfig`, and everybody read that as "nothing is saved". The managed code shows no save. The outside models do not see the engine. | The runner writes the options file from before the start back after every end of the game. The sentence is corrected in six places, also for Lighten the Host and the map profiler. |
| F2 | LOW | Hidden riders left their horses on the field, so "all hidden" was not all. | A list by one flag | The filter skipped mounts, as the battle's other counts do. | A mount goes with its rider, with tests for a rider who dies or leaves his mount. |

## Root-cause pattern

The claim was copied from one feature to the next and became a fact by repetition. A statement about what the engine does NOT write needs a look
at the native function, not at the managed wrapper. For a player Lighten the Host is safe by another part of its design: the crash file is written
before the first option and read at the next main menu. The lesson is in `docs/reviews/lessons/adapters-taleworlds-api.md`.
