# Paths of the Host

## Overview

While the order panel is open (which the Seat's command mouse keeps open), one long arrow on the ground for each leg shows the road of each
selected company: a shaft along the leg and one head at its end. Green runs from where the company stands to its Move point and on to each
queued step in order; red runs to the enemy company it charges or marks. It is part of Marshal's Word ([marshals-word.md](marshals-word.md))
and shares its session, its gate and its settings group. It adds no numbers to the flags and no Harmony patch.

## Why This Exists

- **Vanilla behavior:** the order panel shows a flag where a company walks to and a width arrow, and nothing for the steps a player has queued
  or for the company a charge aims at.
- **TAOM requirement:** the flags of Marshal's Word M1 are plain pegs. With several companies and several queued orders the player cannot read
  which company goes where, in what order, or at whom.
- **Without this feature:** a long queue has to be remembered, and a mark on an enemy company is invisible until the soldiers act.

## Architecture

### Design Challenge

Roads change as companies move, so the walk and attack legs have to be read again about four times a second, while the queue changes only
when an order is given. The scene entities are drawable on the main thread only, and a ground probe is a native call. A leg can be hundreds of
metres long over hills, so one straight mesh would cut into a rise or hang over a dip.

### Solution Approach

Patch (none) to service to adapter, as the rest of Marshal's Word:

- `Domain/MarshalRouteRules` (pure, BCL only): `Legs(route, queuedPoints)` builds the road of one company, `Pieces(legs, segment, head, budget)`
  lays each leg's arrow as pieces (`ArrowPiece`: one head and the shaft stretches), and `Yaw(dx, dy)` is the turn that points a mesh along a
  leg.
- `IMarshalOrderAdapter.ReadRoute(company)` reads one company: where it stands, whether its Move is under way, its order point, and the enemy
  company it aims at (`Formation.TargetFormation`, which a charge, an advance and a mark set).
- `MarshalSession.RefreshFlags` builds the legs of every selected company, with queued points from the steps that have not started, and hands
  the pieces to `IMarshalScreenAdapter.ShowArrows`. The flags keep their rule (redrawn on a queue change and while a step is queued); the arrows
  are read every 0.25 s because the companies move.
- `OrderArrowPool` (client) keeps one scene entity per piece, on four shelves (shaft or head, green or red), each built once and reused. Each
  entity holds its own small mesh built in code: a unit quad for a shaft stretch, a unit triangle for the head. Each end of a piece lies on
  the ground the scene probe finds, probed from 1.5 m above the higher of the leg's interpolated height and the terrain (so a ridge between two
  ends cannot hide it), and is probed again only when it moved more than 0.5 m. The piece is drawn 0.15 m above the ground.

### Orientation

Vanilla points `order_arrow_a` along its local y axis: `OrderFlag` measures the arrow's length on y
(`_arrowLength = boundingBox.max.y - boundingBox.min.y`, v1.5.7 OrderFlag.cs:151), turns it with
`m.RotateAboutUp(_arrowDirection.RotationInRadians)` (OrderFlag.cs:307-309) and backs it up by its own length along that axis
(`frame2.Advance(0f - _arrowLength)`, :312), so the tip sits on the flag. `Vec2.RotationInRadians` is `MathF.Atan2(0f - x, y)` (Vec2.cs:31),
and `Mat3.RotateAboutUp(a)` from the identity leaves `f = (-sin a, cos a)` (Mat3.cs:79-86), which is the leg's direction. The first build
turned the mesh by `Atan2(dy, dx)`, the angle from the x axis, a quarter turn short: a leg up the screen drew its chevrons pointing left. Our
pieces are built along local +y too, and `MarshalRouteRules.Yaw` is vanilla's rule; the pool then sets `f` to the whole piece (its slope
included), `s` to the width, and `u` to the cross product of `s` and `f` normalized, so the frame stays square to the slope.

### Colour

The first build tinted copies of `order_arrow_a` with `GameEntity.SetFactorColor`. Vanilla never tints that mesh: its three uses
(OrderFlag.cs:118-120, OrderTroopPlacer.cs:268-271) set no colour, and Luiz's look at build 28 showed order flags that a factor colour should
have tinted still dark. So the pieces carry the colour in their vertices (`Mesh.AddTriangleWithVertexColors`), on a copy of the first of
Realm Borders' vertex-colour materials that exists (`BorderRenderAdapter.AutomaticMaterials`: `vertex_color_blend_after_postfx_mat`,
`vertex_color_mat`, `vertex_color_lighting`), with Realm Borders' grounded flags (`NoModifyDepthBuffer`, drawn after post effects) and both
windings when the material culls back faces. Realm Borders draws its lines this way on the campaign map, and its look sessions saw them
([realm-borders.md](realm-borders.md)). Green is `0xFF39FF14`, red `0xFFFF3B30`.

UNVERIFIED: that the same materials draw in a mission scene, at full colour and under the depth test, is not seen yet (in-game check 2). If
`vertex_color_mat` is the one found, it blends by adding (Realm Borders logged "its own blend AddAlpha"), so red over green grass reads
lighter than `0xFFFF3B30`.

### The rules

- A walk leg runs from the company to its order point while its Move has not arrived. Each queued step adds one leg from the point before it.
  A point less than 2 m from the one before is skipped. An attack leg runs from the company to the target company when that has soldiers left.
- A coordinate that is NaN or infinite drops its leg. A company that cannot be found, or has no soldiers, has no road.
- A company whose one unit is the player-controlled lord (`MarshalRouteRules.PlayerAlone`: one unit, `Mission.MainAgent` with
  `IsPlayerControlled` true; the Formation setter adds him as a unit, Agent.cs:1176) has no road. The player walks by his own keys, not by the
  company's order, so its walk leg started at his feet (Luiz, build 30, 29 Nov 2026); when `SeatHeroFightsOn` hands him to the AI, he obeys his company's order and keeps its road. A company the player stands in with at least one soldier is a real company and keeps
  its road. `ReadRoute` sets `RouteRead.PlayerAlone`, and `Legs` returns no leg for it; other readers of `ReadRoute` are unchanged.
- Each leg is one arrow: a head 4 m long (the whole leg when it is shorter) that ends on the leg's end, and a shaft from the leg's start to the
  head in stretches of at most 5 m. The stretches step back from the head, so while a company walks only the stretch at its feet changes and
  the others keep their ground probes. The head is 3.5 m wide, the shaft 1.2 m.
- At most 160 pieces are drawn. When the roads want more, every leg keeps its head while any is left, the rest are shared in turn, and a cut
  shaft is split evenly over its whole length.
- **All routes:** while the Seat is up, holding the "Show all routes" key (game key 548, category `TaomMarshalHotKeyCategory`, default Space, rebindable under Options > Keybindings > Action, read as a game key) adds the roads of every own company that has soldiers, after the selected ones; release removes them. The press or release redraws at once, and the 4 Hz refresh and the pool are unchanged. Outside the Seat the key does nothing. The Seat's controller is shut, so the hero does not jump, and the Seat's flight no longer reads the jump key (the wheel sets the height), so Space only shows routes. The Paths of the Host setting still applies.
- Hidden when the panel is closed, in a deployment (no road to show), when the setting is off, after a fault and at teardown.

## Configuration

MCM group "Marshal's Word", `MarshalOrderArrows` ("Paths of the Host", Order 7), default on. It is client side only and is not in the co-op
fingerprint (`CoopSettingsRelevance`). Key 548 name and description rows: `taom_key_marshal_all_routes`, `taom_key_marshal_all_routes_desc`. Texts `taom_marshal_mcm_order_arrows` and `taom_marshal_mcm_order_arrows_hint`.

The sizes are constants for the first look in the game: `OrderArrowPool.ShaftWidth`, `HeadWidth` and `Lift`, and
`MarshalRouteRules.HeadMetres` and `ShaftSegmentMetres`.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/MarshalsWord/Domain/MarshalRouteRules.cs` | `RouteRead`, `RouteLeg`, `ArrowPiece`, `LegKind` and the rules |
| `Main/Adapters/IMarshalOrderAdapter.cs`, `MarshalOrderAdapter.cs` | `ReadRoute` |
| `Client/Adapters/OrderArrowPool.cs` | The pool of piece entities and their vertex-colour meshes |
| `Client/Adapters/IMarshalScreenAdapter.cs`, `MarshalScreenAdapter.cs` | `ShowArrows`, `HideArrows`, `DropArrows` |
| `Client/Features/MarshalsWord/MarshalSession.cs` | Builds the roads, hides on fault, drops at teardown |
| `Main/Features/MarshalsWord/Domain/MarshalChecks.cs` | `ArrowsId`, `ArrowRefreshCounterId` |

## Dependencies

- `IMarshalOrderAdapter` (Adapters): the formations of the player team.
- `IMarshalScreenAdapter` (Client adapters): the scene entities.
- `BorderRenderAdapter` (Adapters): the material list, flags and winding rule the pool shares with Realm Borders.
- `IMarshalSettingsProvider`: the `OrderArrows` value.

## Tests

- `TAOM.Tests/Features/MarshalsWord/MarshalRouteRulesTests.cs`: the legs (none for a company of only the player's lord), vanilla's yaw rule against `Mat3.RotateAboutUp`, and the pieces: one
  head on the leg's end, an unbroken shaft, stretches that stay put while the company walks, a short leg, kind and height, the shared budget.
- `TAOM.Tests/Features/MarshalsWord/MarshalSessionArrowTests.cs`: the session: one arrow for a walk, a queued step, a started step and a target;
  the 4 Hz refresh; panel closed, setting off, deployment, fault, teardown; the pass line.
- `MarshalSessionArrowTests`: the all-routes key adds unselected companies at once, release drops them, the setting off shows nothing, and the 4 Hz hold stays.
- `MarshalSettingsProviderTests`, `SettingsFingerprintTests`, `ServerSettingsSchemaTests`: the setting and the pinned counts.

## How to verify in game

**Preconditions:** a single-player battle with Marshal's Word on and Paths of the Host on (the default), the order panel open or the Seat's command mouse live.

1. Select a company, right click far away. One green arrow runs from the company to the point. The log gets
   `[Check] id=taom.marshals-word.arrows result=pass` once per mission, with the arrow count (one per leg).
2. The arrow is bright green, its head points the way the company walks, and it is big enough to see from the Seat at 40 m up. It is hidden
   by soldiers and hills in front of it, not drawn over them. If not, see Colour and the size constants.
3. Over a hill, the shaft follows the ground with no long gap under it and no stretch buried.
4. Hold Shift and give two more moves: the arrows go on from the first point to the second and third, in order, and the first shortens as the
   company walks.
5. Order a charge on an enemy company, and with Ctrl a mark on another: a bright red arrow to the target, which follows it.
6. In a siege, queue a move from a wall into the yard: the arrow stays near the ground, no stretch hangs in the air for long (a probe takes the
   first body under it). Only a person can judge this.
7. Close the panel: all arrows go. Turn "Paths of the Host" off in MCM: they go at once, the flags stay.
8. Select every company with the player's lord alone in his own company (with `SeatHeroFightsOn` off) and order them to move, either from the
   Seat or on foot with the order panel open: no arrow starts at his feet; the other companies keep theirs.
9. In a battle of 500 or more soldiers, open the panel with all companies selected: no hitch.

## Accepted limits

- A network or co-op session never goes live (`MarshalView.MayRun`), so there are no arrows; Fords of War keeps Marshal's Word off.
- A column's target position is its vanguard's live position.
- Arrows with the show-indicators key held and the panel closed are a follow-up, and so are numbers on the queued flags.
- Only selected companies show a road.
- A shaft stretch is straight between its two probes, so a bump shorter than 5 m can still cover part of it.

## Changelog

- 2026-11-28: built from the plan in `output/taom-mod/rts-features/PLAN-order-arrows.md`; not yet played.
- 2026-11-29: after Luiz's look at build 28 (chevrons pointing sideways, colour not showing): one long arrow per leg in vertex colours,
  turned by vanilla's own rule.
- 2026-11-29: no road for a company that is only the player's own lord (build 30: a green arrow from his feet).

## GitHub Issue

- **Issue:** none; Luiz waived new GitHub issues for this work.

**All routes (in game):** In the Seat, hold the Show all routes key (default Space) with two companies walking and one selected: the other company's arrow shows while held and goes on release, and the hero does not jump.
