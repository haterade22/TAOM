# Order flag colour

## Overview

The order markers, the marks on the ground that show where each soldier of a formation will stand, are neon green dots in every single-player battle. They are dots while the player drags a line (the planned destination), after he lets go (the placed markers that fade out), and in the formation and facing previews. The markers that the Seat of Seeing's line preview and Marshal's Word's queued orders draw are the same dots.

## Why This Exists

- **Vanilla behavior:** the base game spawns one `order_flag_small` metamesh per soldier (`OrderTroopPlacer.AddOrderPositionEntity`, OrderTroopPlacer.cs:503-512). It is a small dark peg.
- **TAOM requirement:** the pegs nearly vanish on sand (Luiz, 28 Nov 2026). A neon green factor colour on the peg did not show in build 28; Luiz asked for neon green dots, and for the planned destination markers of a drag to be the same green (29 Nov 2026).
- **Without this feature:** the player cannot see where a formation will stand.

## Architecture

### Solution Approach

`OrderFlagTint.Apply` takes the `order_flag_small` metamesh out of the marker's entity (`RemoveMultiMesh`) and puts a ground decal in: the `map_circle_decal` material, tile 0 of its six-tile strip, with the factor colour `OrderFlagTint.Colour` (`0xFF39FF14`, the one value to change) in linear space. This is the decal the campaign map draws as its move target: SandBox.View `MapScreen.DecalEntity.Create` (MapScreen.cs:62-75: `Decal.CreateDecal`, `SetMaterial`, `scene.AddDecalInstance(decal, "editor_set", deletable: false)`, `AddComponent`) and its use at MapScreen.cs:2536-2537 (`SetVectorArgument(0.166f, 1f, 0.166f * num3, 0f)`, `SetFactor1Linear`), where `num3` is 0 when no party is under the cursor. The map shows and hides it with the entity's `SetVisibilityExcludeParents` (MapScreen.cs:2518).

Why a decal: the factor colour multiplies the peg's dark texture, so it stays dark; a contour keeps the peg's shape and could stay bright after a fade; none of the meshes that vanilla's mission views name in code (`order_*`, `billboard_unit_mesh`, searched in TaleWorlds.MountAndBlade.View) is a round marker. The entity is kept, so the base game's own calls on it (`SetVisibilityExcludeParents`, `SetAlpha`, `FadeIn`, `FadeOut` at OrderTroopPlacer.cs:516-528, `HideIfNotFadingOut` at :549) still apply, and nothing here calls them. When the material is missing the marker stays the base game's flag. The base game sets the marker's frame to an identity rotation at the ground point each time it places it (:515-516), so the dot is the decal's 1 m box there.

Every path that draws a position marker reaches `Apply`:

| Path | Where it is drawn | How it gets the dot |
|---|---|---|
| Drag preview (planned destination, `giveOrder` false) | `UpdateFormationDrawingForMovementOrder` (:421) and the facing and forming previews (:303, :335, :348) | Patch179 |
| Placed markers after release (`giveOrder` true, `FadeOut`) | the same methods with `giveOrder` true | Patch179: the same list, the same entities |
| Destination preview (alpha 0.7) | `UpdateFormationDrawingForDestination` (:316) | Patch179 |
| Seat line preview | `SeatCommandAdapter` through `OrderFlagPool` | `OrderFlagPool.FlagAt` |
| Marshal's Word queued orders | `MarshalScreenAdapter` through `OrderFlagPool` | `OrderFlagPool.FlagAt` |

The placer keeps one list of marker entities, `_orderPositionEntities`, and every method above draws into it by index (:503-514). `Patch179_OrderFlagColour`, a prefix and postfix on the private `AddOrderPositionEntity`, keeps the list's count in the prefix and passes the flags the loop just created to `Apply` in the postfix, so each marker changes once, when it is created and still hidden. It stands down when `GameNetwork.IsMultiplayer` is true, so the order code of a multiplayer session is left as it was. The normal camera and the Seat both use this placer, so both are covered. The big cursor flag (`OrderFlag`, `order_flag_a`) is not a position marker and is unchanged.

There is no setting. The patch category `Patch179_OrderFlagColour` is declared by `OrderFlagColourModule` and applies at the first game initialization; the patched method reaches no type initializer that needs a mission.

## Key Files

| File | Purpose |
|------|---------|
| `Client/Adapters/OrderFlagTint.cs` | The colour, its linear form, and the swap of the flag mesh for the dot |
| `Client/Adapters/OrderFlagPool.cs` | The pool of markers for the Seat and Marshal's Word, made dots at construction |
| `Client/Features/OrderFlagColour/Hooks/Patch179_OrderFlagColour.cs` | The prefix and postfix on the base game's markers |
| `Main/Features/OrderFlagColour/OrderFlagColourModule.cs` | Feature module: the patch category |

## Dependencies

- `Decal.CreateDecal`, `Decal.SetMaterial`, `Decal.SetVectorArgument`, `Decal.SetFactor1Linear`, `Scene.AddDecalInstance`, `GameEntity.RemoveMultiMesh`, `GameEntity.AddComponent` (TaleWorlds.Engine).
- The `map_circle_decal` material (SandBox module resources).
- `OrderTroopPlacer` (TaleWorlds.MountAndBlade.View): the private list `_orderPositionEntities` is injected as `____orderPositionEntities`.

## Tests

- `TAOM.Tests/Features/OrderFlagColour/OrderFlagColourTests.cs`: the colour and its linear form (`ToLinear`, pure), the tile, the created-index rule, and, as source text because a test cannot run a mission, the swap's calls in the vanilla order, that it calls no fade or visibility method, the pool's call and the patch's target, category, injection and gate.

## How to verify in game

**Preconditions:** a field battle with the player's troops selected.

1. Click and hold to drag a line. While dragging, a neon green dot marks each soldier's planned place, on sand and on grass.
2. Let go. The dots stay at the soldiers' places and fade or vanish as the base game's flags did.
3. In the Seat, drag a line with the right mouse button, and queue an order with Marshal's Word: the markers are the same dots.
4. A person has to look; no log line proves the look. If the markers are still the dark pegs, the material was not found or the decal did not draw: report it.

Not checked in game: that the decal draws in a battle scene, the shape of tile 0 (a filled dot or a ring), its 1 m size against the soldiers' spacing, and whether the base game's `SetAlpha`, `FadeIn` and `FadeOut` fade a decal or only show and hide it.

## Changelog

- 2026-11-28: added (factor colour on the flag).
- 2026-11-29: the flag mesh is swapped for a neon green ground dot; the factor colour did not show in build 28.

## GitHub Issue

- **Issue:** none. Luiz waived a new GitHub issue for this work.
