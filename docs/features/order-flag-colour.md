# Order flag colour

## Overview

The order flags, the markers on the ground that show where each soldier of a formation will stand when the player gives a move, a drag or a formation order, are neon green in every single-player battle. The same colour is used for the flags that the Seat of Seeing's line preview and Marshal's Word's queued orders draw.

## Why This Exists

- **Vanilla behavior:** the base game spawns one `order_flag_small` metamesh per soldier (`OrderTroopPlacer.AddOrderPositionEntity`, OrderTroopPlacer.cs:503-512). It is a small dark peg.
- **TAOM requirement:** the pegs nearly vanish on sand (Luiz, 28 Nov 2026), so the flags need a bright colour that reads on sand and grass.
- **Without this feature:** the player cannot see where a formation will stand.

## Architecture

### Solution Approach

`OrderFlagTint.Apply` sets the flag entity's factor colour to one constant, `OrderFlagTint.Colour` (`0xFF39FF14`, the one value to change). There is no contour: the base game fades and hides these flags (`OrderTroopPlacer.cs:516-528`), and an always-visible contour could stay bright after a fade. Two callers use it:

- `Patch179_OrderFlagColour`, a prefix and postfix on the private `OrderTroopPlacer.AddOrderPositionEntity`, tints the base game's own flags once each, at creation: the prefix keeps the list's count, the postfix tints the flags added since. The base game's alpha and fades are then never overwritten. It stands down when `GameNetwork.IsMultiplayer` is true, so the order code of a multiplayer session is left as it was. The normal camera and the Seat both use this placer, so both are covered.
- `OrderFlagPool.FlagAt` tints the flags the Seat's line preview and Marshal's Word build for themselves, when it builds them.

There is no setting. The patch category `Patch179_OrderFlagColour` is declared by `OrderFlagColourModule` and applies at the first game initialization; the patched method reaches no type initializer that needs a mission.

## Key Files

| File | Purpose |
|------|---------|
| `Client/Adapters/OrderFlagTint.cs` | The colour and the two engine calls |
| `Client/Adapters/OrderFlagPool.cs` | The pool of flags for the Seat and Marshal's Word, tinted at construction |
| `Client/Features/OrderFlagColour/Hooks/Patch179_OrderFlagColour.cs` | The prefix and postfix on the base game's flags |
| `Main/Features/OrderFlagColour/OrderFlagColourModule.cs` | Feature module: the patch category |

## Dependencies

- `GameEntity.SetFactorColor` (TaleWorlds.Engine).
- `OrderTroopPlacer` (TaleWorlds.MountAndBlade.View): the private list `_orderPositionEntities` is injected as `____orderPositionEntities`.

## Tests

- `TAOM.Tests/Features/OrderFlagColour/OrderFlagColourTests.cs`: the colour, the two engine calls, the pool's tint and the patch's target, category, injection and gate, and the created-index rule, pinned as source text because a test cannot run a mission.

## How to verify in game

**Preconditions:** a field battle with the player's troops selected.

1. Give a move order (click and hold to drag a line). The flags at each soldier's place are neon green, on sand and on grass. A person has to look; no log line proves the colour.
2. If the flags are the old dark pegs, the factor colour did not reach the material: report it. A contour (`GameEntity.SetContourColor`) is the follow-up, left out on purpose because the base game fades and hides these flags and a contour could stay bright after a fade.

Not checked in game: whether the flag's material takes the factor colour.

## Changelog

- 2026-11-28: added.

## GitHub Issue

- **Issue:** none. Luiz waived a new GitHub issue for this work.
