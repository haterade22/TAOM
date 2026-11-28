# Order flag colour

## Overview

The order flags, the markers on the ground that show where each soldier of a formation will stand when the player gives a move, a drag or a formation order, are neon green in every single-player battle. The same colour is used for the flags that the Seat of Seeing's line preview and Marshal's Word's queued orders draw.

## Why This Exists

- **Vanilla behavior:** the base game spawns one `order_flag_small` metamesh per soldier (`OrderTroopPlacer.AddOrderPositionEntity`, OrderTroopPlacer.cs:503-512). It is a small dark peg.
- **TAOM requirement:** the pegs nearly vanish on sand (Luiz, 28 Nov 2026), so the flags need a bright colour that reads on sand and grass.
- **Without this feature:** the player cannot see where a formation will stand.

## Architecture

### Solution Approach

`OrderFlagTint.Apply` sets the flag entity's factor colour and an always-visible contour to one constant, `OrderFlagTint.Colour` (`0xFF39FF14`, the one value to change). The contour is drawn whatever the flag's material does with the factor colour, and through terrain and props. Two callers use it:

- `Patch177_OrderFlagColour`, a postfix on the private `OrderTroopPlacer.AddOrderPositionEntity`, tints the base game's own flags once each (the flag whose factor colour is not yet the constant). It stands down when `GameNetwork.IsMultiplayer` is true, so the order code of a multiplayer session is left as it was. The normal camera and the Seat both use this placer, so both are covered.
- `OrderFlagPool.FlagAt` tints the flags the Seat's line preview and Marshal's Word build for themselves, when it builds them.

There is no setting. The patch category `Patch177_OrderFlagColour` is declared by `OrderFlagColourModule` and applies at the first game initialization; the patched method reaches no type initializer that needs a mission.

## Key Files

| File | Purpose |
|------|---------|
| `Client/Adapters/OrderFlagTint.cs` | The colour and the two engine calls |
| `Client/Adapters/OrderFlagPool.cs` | The pool of flags for the Seat and Marshal's Word, tinted at construction |
| `Client/Features/OrderFlagColour/Hooks/Patch177_OrderFlagColour.cs` | The postfix on the base game's flags |
| `Main/Features/OrderFlagColour/OrderFlagColourModule.cs` | Feature module: the patch category |

## Dependencies

- `GameEntity.SetFactorColor`, `SetContourColor` and `GetFactorColor` (TaleWorlds.Engine).
- `OrderTroopPlacer` (TaleWorlds.MountAndBlade.View): the private list `_orderPositionEntities` is injected as `____orderPositionEntities`.

## Tests

- `TAOM.Tests/Features/OrderFlagColour/OrderFlagColourTests.cs`: the colour, the two engine calls, the pool's tint and the patch's target, category, injection and gate, pinned as source text because a test cannot run a mission.

## How to verify in game

**Preconditions:** a field battle with the player's troops selected.

1. Give a move order (click and hold to drag a line). The flags at each soldier's place are neon green, on sand and on grass. A person has to look; no log line proves the colour.
2. If the flags are the old dark pegs, the factor colour did not reach the material and the contour did not draw: report it, the constant is not the cause.

Not checked in game: whether the flag's material takes the factor colour.

## Changelog

- 2026-11-28: added.

## GitHub Issue

- **Issue:** none. Luiz waived a new GitHub issue for this work.
