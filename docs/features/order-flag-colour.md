# Order flag colour

## Overview

The order markers, the marks on the ground that show where each soldier of a formation will stand, are small filled neon green arrowheads in every single-player battle, each pointing the way that soldier will face. They are arrowheads while the player drags a line (the planned destination), after he lets go (the placed markers that fade out), and in the formation, facing and destination previews. The markers that the Seat of Seeing's line preview and Marshal's Word's queued orders draw are the same arrowheads.

## Why This Exists

- **Vanilla behavior:** the base game spawns one `order_flag_small` metamesh per soldier (`OrderTroopPlacer.AddOrderPositionEntity`, OrderTroopPlacer.cs:503-512). It is a small dark peg.
- **TAOM requirement:** the pegs nearly vanish on sand (Luiz, 28 Nov 2026). A neon green factor colour on the peg did not show in build 28. Luiz asked for neon green markers, the planned destination markers of a drag in the same green, and then (29 Nov 2026) for an arrowhead per soldier pointing the way he will face, so the marker is a shape of our own and not a ring or a circle.
- **Without this feature:** the player cannot see where a formation will stand, or which way it will face.

## Architecture

### Solution Approach

`OrderFlagTint.Apply` takes the `order_flag_small` metamesh out of the marker's entity (`RemoveMultiMesh`) and adds a copy (`Mesh.CreateCopy`) of one cached arrowhead mesh. The mesh is built once, the first time a marker needs it: two triangles from `OrderArrowhead.Triangles` (a filled arrowhead with a notch at the back, 0.7 m long and 0.52 m wide, pointing along local +y, centred on the soldier's place, raised `OrderArrowhead.Lift` = 0.08 m), added with `Mesh.AddTriangleWithVertexColors` in `OrderFlagTint.Colour` (`0xFF39FF14`, the one value to change), on a copy of the first material of `BorderRenderAdapter.AutomaticMaterials` that exists, with `BorderRenderAdapter.BorderFlags(drawThroughTerrain: false)` added and the second winding when the material culls back faces. This is the build the Marshal's Word order arrows use (`OrderArrowPool`, PR #1651). With none of those materials the marker stays the base game's flag.

The entity is kept, so the base game's own calls on it (`SetVisibilityExcludeParents`, `SetAlpha`, `FadeIn`, `FadeOut` at OrderTroopPlacer.cs:517-528, `HideIfNotFadingOut` at :549) still apply, and nothing here calls them.

### The facing

The base game does not give a marker a facing. `AddOrderPositionEntity` sets every marker's frame to an identity rotation at the ground point:

```
MatrixFrame frame = new MatrixFrame(Mat3.Identity, in groundPosition);
gameEntity2.SetFrame(ref frame);
```

(OrderTroopPlacer.cs:515-516), and the simulations its callers read hand back `List<WorldPosition>`, positions only. So each drawing method gets a Harmony prefix that sets the facing for that drawing in `OrderMarkerFacing` (thread-static), and a finalizer that clears it. On every call, the `AddOrderPositionEntity` postfix turns the marker at the index to that facing with a second `SetFrame` (`OrderMarkerFacing.Frame`: `f` the facing, `s` the facing turned a quarter clockwise, `u` up, the same handedness as the identity), after vanilla's own.

| Drawing method | Facing | Source in the base game |
|---|---|---|
| `UpdateFormationDrawingForMovementOrder` (:403), a drag or a click | The line's left normal `(-dy, dx)`; for a line shorter than the threshold, the largest formation's `Direction` | OrderController.cs:1318 and :1382; threshold :1210-1217; short line rebuilt across the largest formation's direction :1234-1238 |
| `UpdateFormationDrawingForFacingOrder` (:293) | `OrderController.GetOrderLookAtDirection(SelectedFormations, flag)` | OrderTroopPlacer.cs:297 |
| `UpdateFormationDrawingForDestination` (:308) | The `Direction` of the selected formation whose `OrderPosition` is nearest the marker | `SimulateDestinationFrames` (OrderController.cs:1443) gives positions only |
| `UpdateFormationDrawingForFormingOrder` (:321) | The same nearest-formation rule | `SimulateNewCustomWidthOrder` keeps `formation.Direction` (OrderController.cs:1272-1294) |

The pure rules (`LineFacing`, `MinLineLength`, `Nearest`, `RouteHeading`, `Basis`, `TryUnit`) are in `OrderArrowhead`. Where no facing is known, the marker keeps the base game's identity rotation and points north.

### The size

From the Seat a 0.7 m arrowhead is a few pixels wide (Luiz, build 30, 29 Nov 2026: "very hard to see at a distance"). So each marker grows with its distance from the combat camera, the camera the Seat moves (`SeatScreenAdapter`), on the ground axes of its frame only (`OrderMarkerFacing.Frame`'s `scale` multiplies `s` and `f`, never `u`, so the 0.08 m lift stays). The rule is `OrderMarkerSize.Scale`, pure:

- scale = clamp(distance / 25 m, 1, min(6, cap)): up to 25 m the marker keeps its own size, then it grows in step with the distance, so it covers about the same part of the screen; it stops at 6 times (4.2 m).
- cap = min(file pitch / 0.52 m, rank pitch / 0.7 m), from the tightest selected formation with soldiers: file pitch `UnitDiameter + Interval`, rank pitch `UnitDiameter + Distance` (Formation.cs:220, :516, :540). Neighbouring arrowheads may touch but never overlap. The cap never goes below 1, so a tight formation keeps the 0.7 m marker. With no formation (Marshal's Word route flags), only the 6 times limit holds.

`OrderMarkerSizing` reads the camera position (one native read) and the spacing once per drawing; each marker then costs a distance and a clamp inside the `SetFrame` that already places it. Patch181 reads it at index 0, where every drawing method starts (`int num = 0` at :299, :312, :330, :418), into a thread-static that the next drawing overwrites; the Seat line preview reads it on each preview; Marshal's Word flags read it at their own 0.25 s refresh, from the camera of the mission screen on top.

Every path that draws a position marker reaches `Apply`:

| Path | Where it is drawn | How it gets the arrowhead and its facing |
|---|---|---|
| Drag preview (planned destination, `giveOrder` false) | `UpdateFormationDrawingForMovementOrder` (:421) and the facing and forming previews (:303, :335, :348) | Patch181 |
| Placed markers after release (`giveOrder` true, `FadeOut`) | the same methods with `giveOrder` true | Patch181: the same list, the same entities |
| Destination preview (alpha 0.7) | `UpdateFormationDrawingForDestination` (:316) | Patch181 |
| Seat line preview | `SeatCommandAdapter.LinePreview` through `OrderFlagPool` | `OrderFlagPool.FlagAt`; facing from `OrderMarkerFacing.TryLine`, the same rule as a drag |
| Marshal's Word queued orders | `MarshalScreenAdapter` through `OrderFlagPool` | `OrderFlagPool.FlagAt`; facing from `MarshalSession`: along the leg that arrives at the flag, the first along the leg that leaves it, none for a lone flag |

The placer keeps one list of marker entities, `_orderPositionEntities`, and every method above draws into it by index (:503-514). `Patch181_OrderFlagColour`, a prefix and postfix on the private `AddOrderPositionEntity`, keeps the list's count in the prefix and passes the flags the loop just created to `Apply` in the postfix, so each marker changes its mesh once, when it is created and still hidden; the postfix then turns the marker at the index on every call. All five patches stand down when `GameNetwork.IsMultiplayer` is true, so the order code of a multiplayer session is left as it was. The normal camera and the Seat both use this placer, so both are covered. The big cursor flag (`OrderFlag`, `order_flag_a`) is not a position marker and is unchanged.

There is no setting. The patch category `Patch181_OrderFlagColour` is declared by `OrderFlagColourModule` and applies at the first game initialization; the patched methods reach no type initializer that needs a mission.

Known gaps: with Marshal's Word's keep-the-array layout (two or more companies), a click keeps each company's own direction, while the markers of a short line follow the largest company's direction. The forming preview's width marks (:348) face the nearest formation, not the order flag's frame. A Marshal's Word flag faces along the queued route, not the facing the order will give.

## Key Files

| File | Purpose |
|------|---------|
| `Client/Adapters/OrderFlagTint.cs` | The colour, the cached arrowhead mesh, and the swap of the flag mesh for a copy |
| `Client/Adapters/OrderMarkerFacing.cs` | The facing of the current drawing (thread-static), the line facing for the Seat, and the turned frame |
| `Client/Features/OrderFlagColour/OrderArrowhead.cs` | Pure: the arrowhead's triangles and lift, and the facing rules |
| `Client/Features/OrderFlagColour/OrderMarkerSize.cs` | Pure: the size rule (distance, 6 times limit, spacing cap) |
| `Client/Adapters/OrderMarkerSizing.cs` | The camera position and soldier spacing of one drawing, and the scale per marker |
| `Client/Adapters/OrderFlagPool.cs` | The pool of markers for the Seat and Marshal's Word, made arrowheads at construction and turned per point |
| `Client/Features/OrderFlagColour/Hooks/Patch181_OrderFlagColour.cs` | The prefix and postfix on the base game's markers |
| `Client/Features/OrderFlagColour/Hooks/Patch181_MarkerFacing*.cs` | One prefix and finalizer per drawing method (Movement, Facing, Destination, Forming) |
| `Main/Features/OrderFlagColour/OrderFlagColourModule.cs` | Feature module: the patch category |

## Dependencies

- `Mesh.CreateMesh`, `Mesh.SetMaterial`, `Mesh.LockEditDataWrite`, `Mesh.AddTriangleWithVertexColors`, `Mesh.UnlockEditDataWrite`, `Mesh.ComputeNormals`, `Mesh.RecomputeBoundingBox`, `Mesh.CreateCopy`, `Material.CreateCopy`, `GameEntity.RemoveMultiMesh`, `GameEntity.AddMesh`, `GameEntity.SetFrame` (TaleWorlds.Engine).
- `BorderRenderAdapter.AutomaticMaterials`, `BorderFlags` and `NeedsSecondWinding` (Realm Borders' vertex colour materials).
- `OrderTroopPlacer` (TaleWorlds.MountAndBlade.View): the private list `_orderPositionEntities` is injected as `____orderPositionEntities`, the private field `_orderController` as `____orderController` (null when the placer uses the player team's controller, as its getter at :105-114 does).
- `OrderController.GetOrderLookAtDirection`, `Formation.Direction`, `Formation.OrderPosition`, `ManagedParametersEnum.BipedalRadius`.
- `MissionView.MissionScreen`, `MissionScreen.CombatCamera`, `Camera.Position`, `ScreenManager.TopScreen`, `Formation.UnitDiameter`, `Formation.Interval`, `Formation.Distance` (the size).

## Tests

- `TAOM.Tests/Features/OrderFlagColour/OrderArrowheadTests.cs`: the shape (two upward triangles, 0.6 to 0.8 m long, symmetric, centred, notched, lifted) and the facing rules (line normal, short line fallback, threshold, nearest formation, route heading, basis). Pure.
- `TAOM.Tests/Features/OrderFlagColour/OrderMarkerSizeTests.cs`: the size rule (own size up close, growth with distance, the 6 times limit, the spacing cap and its floor, bad input) and that the frame scales the ground axes only. Pure.
- `TAOM.Tests/Features/OrderFlagColour/OrderFlagColourTests.cs`: the colour, the created-index rule, and, as source text because a test cannot run a mission, the swap's calls, the one-time mesh build, that it calls no fade, visibility or frame method, the pool's call and turn, the Seat and Marshal facings, the five patches' targets, category, injection, multiplayer gate and finalizer, the thread-static state, and the one sizing read per drawing.
- `TAOM.Tests/Features/MarshalsWord/MarshalSessionTests.cs`: queued flags face along their legs; a lone flag has no facing.

## How to verify in game

**Preconditions:** a field battle with the player's troops selected.

1. Click and hold, and drag a line from left to right in front of you. While dragging, a neon green arrowhead marks each soldier's planned place, on sand and on grass, all pointing away from you, the way the line will face.
2. Let go. The arrowheads stay at the soldiers' places and fade or vanish as the base game's flags did.
3. Give a facing order toward a point: the arrowheads point toward it. In the destination preview, each formation's arrowheads point the way that formation faces.
4. In the Seat, drag a line with the right mouse button: the arrowheads point to the line's front. Queue two moves with Marshal's Word: each flag points along its leg.
5. Open the Seat high over a field battle and order a move: the arrowheads read clearly from that height. Fly the camera down to the ground: they shrink back to their own size, and neighbours never run into one blob.
6. A person has to look; no log line proves the look. If the markers are still the dark pegs, no vertex colour material was found: report it.

Not checked in game: that the arrowhead draws in a battle scene, its size against the soldiers' spacing, that it points the right way, and whether the base game's `SetAlpha`, `FadeIn` and `FadeOut` fade a vertex colour mesh on this material or only show and hide it (UNVERIFIED; the show and hide path does not depend on the material).

## Changelog

- 2026-11-28: added (factor colour on the flag).
- 2026-11-29: the flag mesh is swapped for a neon green ground dot; the factor colour did not show in build 28.
- 2026-11-29: the dot is replaced by a neon green arrowhead per soldier, turned to the way he will face.
- 2026-11-29: the arrowheads grow with the camera distance, up to 6 times and never past the soldier spacing (build 30: too small from the Seat).

## GitHub Issue

- **Issue:** none. Luiz waived a new GitHub issue for this work.
