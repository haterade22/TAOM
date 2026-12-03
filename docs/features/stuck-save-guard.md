# Stuck Save Guard (Patch186)

## Overview

A campaign save that fails before or during its file write ends with the vanilla "Save Error!" message, and the map keeps working. Without the guard the map stays locked until the player closes the game.

## Why This Exists

- **Vanilla behavior (v1.5.7):** while `SaveHandler.IsSaving` is true, `MapState.OnTick` runs `SaveTick` and returns. The map takes no click, time stands still, and new saves only join the queue. Only `OnSaveCompleted` ends that state.
- **The gap:** three failures never reach `OnSaveCompleted`. A save listener or the metadata step throws inside `SaveTick`. `Game.Save` throws and `MBSaveLoad.SaveGame` swallows it. The background write faults (`FileDriver.Save` has no catch), and `Game.OnTick` then throws on every frame.
- **TAOM's part:** in the first and third failure the crash capture (Patch37) swallows the exception, so the session goes on in the locked state where vanilla would have closed the game. The second failure locks the map in vanilla too.

Leaving a settlement can start an autosave, so the lock can look like a settlement bug (#1695).

## Architecture

```
SaveHandler.SaveTick
        |  Patch186_StuckSave (void finalizer, runs with and without an exception)
StuckSaveService.EndIfStuck
        |  IPendingSaveAdapter / PendingSaveAdapter
SaveHandler.OnSaveCompleted((GeneralFailure, ""))
```

| State read at the end of `SaveTick` | Action |
|---|---|
| Not in `AwaitingCompletion` | none: the next tick goes on |
| A write runs, or finished and waits for `Game.OnTick` | none |
| `AwaitingCompletion` with no active write | end as failed |
| The write task faulted or was cancelled | clear it, end as failed |
| An engine member is missing or has another type | none |

The engine takes the request off its queue before it tells any listener, so other queued saves still run. "Save And Exit" stays in the game when the save fails. An exception that leaves `SaveTick` goes on to the crash report, except the three missing-API types, which PatchShield swallows and writes to diag.log. A faulted write leaves no crash report, because the guard ends it first: its exception is in the `[StuckSave]` line. The guard has no setting and saves nothing. It runs only on frames where a save is pending.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/StuckSaveGuard/StuckSaveService.cs` | The rule and the log line |
| `Main/Features/StuckSaveGuard/Hooks/Patch186_StuckSave.cs` | The finalizer |
| `Main/Features/StuckSaveGuard/StuckSaveModule.cs` | DI and patch category |
| `Main/Adapters/PendingSaveAdapter.cs` | Reads and ends the engine's request |

## Testing

`StuckSavePatchTests` runs the installed `SaveHandler` with and without the patch. `StuckSaveServiceTests` covers the rule for every state. `ReflectionSiteBindingTests` gates the four private members.

In a log, search for `[StuckSave]`: the line names the state and the exception. When `Game.Save` threw and the engine swallowed it, the line says so, and the only trace is the text after "Unable to create save game data" in the engine log.

## How to verify in game

There is no known way to force a failed save in a normal session. When a log shows `[StuckSave] a save cannot finish`, the guard ran: confirm with the player that "Save Error!" appeared, that the party could move at once, and that a later save worked. `tools/ingame_checks/1695.toml` reads the line.

One normal check: save by hand, let one autosave run, and confirm that both saves load and the log holds no `[StuckSave]` line.

## Known Limitations

- The guard ends the failed save. It does not repair what made the save fail, so the next save can fail too. A failed autosave waits for the normal autosave interval before the next try.
- A `GameHandler.OnAfterSave` that throws after a good write still locks the map. The overrides in v1.5.7 are empty, and TAOM and Coop have none. An `OnSaveOver` listener that throws after a good write does not lock the map, but the next save can then report success before it is written; no known listener throws.
- Not seen in a game: no session with the lock has been captured.
