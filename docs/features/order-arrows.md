# Order Arrows

## Overview

While the order panel is open (which the Seat's command mouse keeps open), a dashed line of small arrows on the ground shows the road of
each selected company: green from where it stands to its Move point and on to each queued step in order, red to the enemy company it
charges or marks. It is part of Marshal's Word ([marshals-word.md](marshals-word.md)) and shares its session, its gate and its settings
group. It adds no numbers to the flags and no Harmony patch.

## Why This Exists

- **Vanilla behavior:** the order panel shows a flag where a company walks to and a width arrow, and nothing for the steps a player has queued
  or for the company a charge aims at.
- **TAOM requirement:** the flags of Marshal's Word M1 are plain pegs. With several companies and several queued orders the player cannot read
  which company goes where, in what order, or at whom.
- **Without this feature:** a long queue has to be remembered, and a mark on an enemy company is invisible until the soldiers act.

## Architecture

### Design Challenge

Roads change as companies move, so the walk and attack legs have to be read again about four times a second, while the queue changes only
when an order is given. The scene entities are drawable on the main thread only, and a ground probe is a native call.

### Solution Approach

Patch (none) to service to adapter, as the rest of Marshal's Word:

- `Domain/MarshalRouteRules` (pure, BCL only): `Legs(route, queuedPoints)` builds the road of one company, `Dashes(legs, spacing, budget)` lays the
  arrows along it, `Heading(dx, dy)` turns a leg into an angle.
- `IMarshalOrderAdapter.ReadRoute(company)` reads one company: where it stands, whether its Move is under way, its order point, and the enemy
  company it aims at (`Formation.TargetFormation`, which a charge, an advance and a mark set).
- `MarshalSession.RefreshFlags` builds the legs of every selected company, with queued points from the steps that have not started, and hands
  the marks to `IMarshalScreenAdapter.ShowArrows`. The flags keep their rule (redrawn on a queue change and while a step is queued); the arrows
  are read every 0.25 s because the companies move.
- `OrderArrowPool` (client) keeps one scene entity per arrow, built as `OrderFlagPool` builds a flag but with the `order_arrow_a` metamesh that
  vanilla uses for its width arrows, tinted green (`0xFF39FF14`, the order flag colour) or red (`0xFFFF3B30`). Each arrow lies on the ground the scene
  probe finds, probed from 1.5 m above the higher of the arrow's interpolated height and the terrain (so a ridge between two ends
cannot hide it), and probes again only when it moved more than 0.5 m.

### The rules

- A walk leg runs from the company to its order point while its Move has not arrived. Each queued step adds one leg from the point before it.
  A point less than 2 m from the one before is skipped. An attack leg runs from the company to the target company when that has soldiers left.
- A coordinate that is NaN or infinite drops its leg. A company that cannot be found, or has no soldiers, has no road.
- Arrows sit half a spacing (3 m) in and then every 3 m; a leg shorter than the spacing gets one arrow at its middle. At most 160 arrows are drawn,
  and when the roads want more, every leg keeps its first arrow while any is left and a cut leg spreads its arrows over its whole length.
- Hidden when the panel is closed, in a deployment (no road to show), when the setting is off, after a fault and at teardown.

## Configuration

MCM group "Marshal's Word", `MarshalOrderArrows` ("Order arrows", Order 7), default on. It is client side only and is not in the co-op
fingerprint (`CoopSettingsRelevance`). Texts `taom_marshal_mcm_order_arrows` and `taom_marshal_mcm_order_arrows_hint`.

Two constants in `OrderArrowPool` are for the first look in the game: `TurnOffset` (the mesh's forward axis against the leg heading) and `Scale`.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/MarshalsWord/Domain/MarshalRouteRules.cs` | `RouteRead`, `RouteLeg`, `ArrowMark`, `LegKind` and the rules |
| `Main/Adapters/IMarshalOrderAdapter.cs`, `MarshalOrderAdapter.cs` | `ReadRoute` |
| `Client/Adapters/OrderArrowPool.cs` | The pool of arrow entities |
| `Client/Adapters/IMarshalScreenAdapter.cs`, `MarshalScreenAdapter.cs` | `ShowArrows`, `HideArrows`, `DropArrows` |
| `Client/Features/MarshalsWord/MarshalSession.cs` | Builds the roads, hides on fault, drops at teardown |
| `Main/Features/MarshalsWord/Domain/MarshalChecks.cs` | `ArrowsId`, `ArrowRefreshCounterId` |

## Dependencies

- `IMarshalOrderAdapter` (Adapters): the formations of the player team.
- `IMarshalScreenAdapter` (Client adapters): the scene entities.
- `IMarshalSettingsProvider`: the `OrderArrows` value.

## Tests

- `TAOM.Tests/Features/MarshalsWord/MarshalRouteRulesTests.cs`: 17 tests of the legs, the heading and the dashes, including non-finite points and the shared budget.
- `TAOM.Tests/Features/MarshalsWord/MarshalSessionArrowTests.cs`: the session: arrows for a walk, a queued step, a started step and a target; the 4 Hz refresh; panel closed, setting off, deployment, fault, teardown; the pass line.
- `MarshalSettingsProviderTests`, `SettingsFingerprintTests`, `ServerSettingsSchemaTests`: the setting and the pinned counts.

## How to verify in game

**Preconditions:** a single-player battle with Marshal's Word on and Order arrows on (the default), the order panel open or the Seat's command mouse live.

1. Select a company, right click far away. Green arrows run from the company to the point, pointing the way it walks. The log gets
   `[Check] id=taom.marshals-word.arrows result=pass` once per mission, with the arrow count.
2. The arrows point forward along the line, not sideways, and are big enough to see from the Seat at 40 m up. If not, set `TurnOffset` and `Scale`.
3. Hold Shift and give two more moves: the arrows go on from the first point to the second and third, in order, and the line shortens as the company walks.
4. Order a charge on an enemy company, and with Ctrl a mark on another: a red arrow line to the target, which follows it.
5. In a siege, queue a move from a wall into the yard: the arrows stay near the ground, none hangs in the air for long (a probe takes the first body under it). Only a person can judge this.
6. Close the panel: all arrows go. Turn "Order arrows" off in MCM: they go at once, the flags stay.
7. In a battle of 500 or more soldiers, open the panel with all companies selected: no hitch.

## Accepted limits

- A network or co-op session never goes live (`MarshalView.MayRun`), so there are no arrows; Fords of War keeps Marshal's Word off.
- A column's target position is its vanguard's live position.
- Arrows with the show-indicators key held and the panel closed are a follow-up, and so are numbers on the queued flags.
- Only selected companies show a road.

## Changelog

- 2026-11-28: built from the plan in `output/taom-mod/rts-features/PLAN-order-arrows.md`; not yet played.

## GitHub Issue

- **Issue:** none; Luiz waived new GitHub issues for this work.
