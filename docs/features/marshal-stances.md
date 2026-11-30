# Marshal Stances: Ride to Ruin, Keep Watch

## Overview

Two stances for Marshal's Word companies ([marshals-word.md](marshals-word.md)). **Ride to Ruin:** hold the Ride to Ruin key (default
Semicolon) while you give a company a Move or a line, and it walks to the point, charges an enemy company that comes near its road, and walks on
when that enemy is gone. **Keep Watch:** hold the Keep Watch key (default Apostrophe) instead, and the company walks to the point and
holds it, charges an enemy company that enters the circle around the point, and walks back to the point and its facing afterwards. Shift with
either key queues the order, and the stance begins when the step is issued. It adds no Harmony patch: the trigger is the engine's own order event.

## Why This Exists

- **Vanilla behavior:** a Move walks the company to its point whatever happens on the way, and a company that has arrived stands and fights only
  what reaches it. Reaching a nearby enemy takes a Charge, which drops the road, and after it the player must order the walk again.
- **TAOM requirement:** a marshal wants to say "go there and fight what you meet" and "hold this ground" in one order, with no babysitting.
- **Without this feature:** the player charges by hand, then orders the Move again, once for every enemy company on the road.

## Architecture

### Design Challenge

The orders come from the player's panel, from the Seat's right click and drag, and from queued steps. A company in a stance must keep its own
road and its own enemy, and a new order from the player must end the stance without the driver's own orders doing so.

### Solution Approach

Patch (none) to service to adapter:

- `Domain/MarshalStanceRules` (pure, BCL only): `Transition(entry, company, enemies, now, radius)` returns the next `StanceEntry`, the `StanceStep`
  to give (nothing, charge an enemy key, or move to a point) and a `StanceEvent` for the check line. States: Marching, Engaging, Returning,
  Holding, Done.
- `MarshalStanceDriver`: the table by company, and a pass every 0.25 s of mission time that reads the field once and applies each company's step.
- `IMarshalStanceAdapter`: `ReadCompany` (centre, height and class), `ReadEnemies` (every enemy company with units, as team index times 16 plus
  formation index), `Charge` and `MoveTo(company, x, y, z)`, all on the master controller. `MoveTo` is false when the company cannot be found
  or the position is not valid (`WorldPosition.IsValid` tests the x,y pair and the scene only, so a point off the navmesh is not refused).
- `IMarshalOrderAdapter.MoveGiven(companies, x, y, stance, z)`: raised in `OnOrderIssued` for a Move given with a stance key held, after the
  clearing `DirectOrder` of the same order.
- `MarshalOrderPayload.Stance` is captured when a Move or a line is given, as `KeepWidths` is. `MarshalQueueDriver.StepIssued` raises when a
  queued step has been issued, with the stance of its payload.
- `MarshalHooks.StanceHeld` is armed once a frame by `MarshalSession.OnScreenTick` from the two keys, the panel and the setting.

### The rules

All distances are on the ground plane, and every float gate is a positive requirement, so a value that is not a number never engages and never
keeps a company in a chase. The distance to an enemy company is its centre less its half depth, never below zero.

- **Reach:** foot 35 m, a company with riders 60 m, a ranged company four fifths of its missile range and at most 80 m (horse archers count as ranged).
- **Nearest enemy:** least distance, ties to more units, then the lower key.
- **Ride to Ruin.** Marching and the company stands on its point: Done. Marching and an enemy is within reach: Engaging, charge it (ranged: move
  to its own spot, so it halts and shoots). Engaging: the target is gone and another is in reach, charge that one; the target is gone and none
  is in reach: walk on at once; the target is farther than 1.5 times the reach and another enemy is in reach: take that enemy as the target
  and charge it (ranged: no order); the target is farther than 1.5 times the reach and none other is in reach for 2 s: walk on; the company is
  farther than 1.5 times the reach from where it left the road: walk on. A target inside 1.5 times the reach is kept even when another enemy
  is nearer, and a new target must lie inside the reach itself, so two enemies near the edge do not swap the target every pass. Walking on is a Move to the point of the order.
- **Guard.** Marching: Holding on arrival. Holding and an enemy is within the radius of the point: Engaging, charge it (ranged: no order, they hold
  and shoot). Engaging: the target is gone and another stands in the circle, charge that one; gone and none: Returning; farther than 1.5
  radii from the point and another stands in the circle: charge that one (ranged: no order), and with none in the circle: Returning; the
  company farther than 2 radii from the point: Returning. Returning ignores enemies until the company is back. Returning is a Move to the point, and on arrival
  the company holds again. A guard ends only with a new order.
- **A new movement order** (move, charge, follow, retreat or a mark) the player gives a company ends its stance, whether given directly (the clearing
  `DirectOrder`; a direct mark has no engine order event, so the queue driver raises `StepIssued` for it) or queued. Formation, arrangement, fire
  and riding orders keep it, directly or queued, as `MarshalOrderPayload.ClearsQueue` says. A queued stance Move first clears the company's old
  stance, so a begin that fails leaves no old guard behind. A company with no units or under AI control, a change of the player's team and the
  setting turned off mid battle (the pass drops every stance) end it too. The driver's own orders go through the master controller, which the
  order adapter does not listen to, so they never end their own stance.
- **Begin is deferred to the next mission tick.** A line order raises one Move event per company and then a clearing event for all of them
  (OrderController.cs:1578 and :1005), so a begin applied at once would be cleared at once. The driver stores the begin and `Pass` applies it first
  on the next mission tick, before its own 0.25 s gate.
- **A halt of its own is no arrival.** A ranged company that engages halts through a Move to its own spot, so the order adapter's `Arrived` is true
  while it shoots. `MarshalStanceDriver.IsEngaged` tells the queue driver, which then skips its arrival test for that company (the step waits), and the
  march driver, which holds its pass while any of its companies fights (a charge or a halt moves the order point it compares). Nothing else is
  changed: after the company resumes, arrival counts again.
- **Height.** The order point keeps its height (`StanceEntry.PointZ`, from the order's `WorldPosition.GetGroundZ()` or from `ReadRoute` for a
  queued step), and a company's own height rides with a halt. `MarshalStanceAdapter.MoveTo` builds `new WorldPosition(scene, new Vec3(x, y, z, -1f))`
  (`TaleWorlds.Engine.WorldPosition.cs:77`, `public WorldPosition(Scene scene, Vec3 position)`), so a return to a wall-top point carries the wall's
  height; a height that is not finite gives 0, which is the old x,y-only behaviour.

### Engine facts this relies on

| Fact | Line (v1.5.7) |
|---|---|
| A Move fires the order event with its position | `OrderController.cs:797` `FireOnOrderIssued(orderType, SelectedFormations, this, orderPosition);` |
| A line fires one Move per company with its own position, then a clearing event for all | `OrderController.cs:1578` `FireOnOrderIssued(OrderType.Move, appliedFormations, this, item4);` and `:1005` `FireOnOrderIssued(orderType, SelectedFormations, this, position1, position2);` |
| A charge on a company sets the order and the target | `OrderController.cs:815-816` `SetMovementOrder(MovementOrder.MovementOrderCharge)`, `SetTargetFormation(orderFormation)` |
| A Move sets the order and touches no facing | `OrderController.cs:771` `SetMovementOrder(MovementOrder.MovementOrderMove(orderPosition))` |
| A new movement order drops the target | `Formation.cs:734` `SetTargetFormation(null);` |
| The master controller is not the player's | `Team.cs:102` `MasterOrderController => _orderControllers[0]`, `:104` `PlayerOrderController => _orderControllers[1]` |
| Ranged class excludes horse archers | `FormationQuerySystem.cs:443` and `:445`, `IsRangedCavalryFormation` is its own flag |

## Configuration

MCM group "Marshal's Word": `MarshalStances` ("Ride to Ruin, Keep Watch", Order 9), default on; `MarshalGuardRadius` ("Guard radius", Order 10),
15 to 100 m, default 40, a value outside the range or not a number reads as 40. Both are client side only and are listed in `CoopSettingsRelevance`
as not simulation relevant, because Marshal's Word is off in a network session. Texts: `taom_marshal_mcm_stances`, `taom_marshal_mcm_stances_hint`,
`taom_marshal_mcm_guard_radius`, `taom_marshal_mcm_guard_radius_hint`, `taom_marshal_msg_march_and_fight`, `taom_marshal_msg_guard`, and the key
rows `str_key_name.TaomMarshalHotKeyCategory_546` and `_547` with their descriptions. The English rows live in `Main/_Module/ModuleData/taom_module_strings.xml` and `Main/_Module/ModuleData/global_strings.xml`.

### The keys

Game keys 546 (Ride to Ruin, default `SemiColon`) and 547 (Keep Watch, default `Apostrophe`), category `TaomMarshalHotKeyCategory`,
Options > Keybindings > Action, rebindable. They are read only while the order panel is open or the Seat's command mouse is live, as the other held
keys are. With both down, Ride to Ruin wins.

Why these two. Z and X, the first candidates, are vanilla: `CombatHotKeyCategory.cs:146` binds Z to Crouch and `:148` binds X to ToggleWeaponMode.
The default keyboard keys of seven of the eight categories the mission's scene layer reads (`CombatHotKeyCategory`, `GenericGameKeyContext`,
`GenericPanelGameKeyCategory`, `MissionOrderHotkeyCategory`, `GenericCampaignPanelsGameKeyCategory`, `ScoreboardHotKeyCategory`,
`ChatLogHotKeyCategory`; read from the cached 1.5.7 source) are A, B, C, D, E, F, G, H, I, J, K, L, N, O, P, Q, R, S, T, U, V, W, X, Y, Z, the number
row, F1 to F9, Tab, Enter, Escape, Delete, Back Space, Back Slash, Tilde, Caps Lock, Space, Left Alt, Left Ctrl, Left Shift, Right Ctrl, Right Shift, the
mouse buttons and wheel, the numpad plus, minus, enter and 1 to 4. Semicolon (`InputKey.SemiColon`) and Apostrophe appear in none of them; in the whole
cached engine source the two names occur only in the input system's own key tables (`Input.cs`, `InputContext.cs`). The eighth category, `Cheats`, is not
in the cache; `TaomMarshalHotKeyCategoryTests` builds it and checks both defaults against it at test time, with the seven above. TAOM's own keys use Left
Shift, Left Ctrl, Left Alt, Comma, M and Period (this category) and Q, Insert, Delete, Page Up, Page Down, Home, End (the Seat), so neither is taken. A player
whose layout has no Semicolon or Apostrophe key where they expect it can rebind both in Options.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/MarshalsWord/Domain/MarshalStanceRules.cs` | The pure transitions, records and enums |
| `Main/Features/MarshalsWord/Domain/MarshalTuning.cs` | `Stance*` and `GuardRadius*` constants |
| `Main/Features/MarshalsWord/MarshalStanceDriver.cs` | The table, the pass, the begins, the check lines |
| `Main/Adapters/IMarshalStanceAdapter.cs`, `MarshalStanceAdapter.cs` | The field reads and the two orders |
| `Main/Adapters/IMarshalOrderAdapter.cs`, `MarshalOrderAdapter.cs`, `MarshalOrderPayload.cs` | `MoveGiven`, `StanceOf`, `Stance` |
| `Main/Features/MarshalsWord/MarshalQueueDriver.cs` | `StepIssued` |
| `Main/Features/MarshalsWord/TaomMarshalHotKeyCategory.cs`, `MarshalHotKeys.cs`, `MarshalHooks.cs` | Keys 546 and 547, `StanceHeld` |
| `Client/Features/MarshalsWord/MarshalSession.cs`, `MarshalView.cs`, `MarshalScreenInput.cs` | Reads the keys, wires the driver |
| `Main/Features/MarshalsWord/Domain/MarshalChecks.cs` | `StanceId` |

## Dependencies

- `IMarshalOrderAdapter`: `Now`, `IsControllable`, `Arrived`, `ReadRoute`, the order events.
- `IMarshalStanceAdapter`: the formations of both sides and the master controller.
- `IMarshalSettingsProvider`: `Stances` and `GuardRadius`.
- `IMarshalScreenAdapter.SayCount`: the two messages.

## Tests

- `MarshalStanceRulesTests`: reach, nearest enemy and ties, both stances edge by edge (the 2 s timer, 1.5 and 2 times the radius), not-a-number gates.
- `MarshalStanceDriverTests`: begins at the next pass, a clearing order after the Move, a later order, the setting, deployment, AI control, a queued
  step, the 0.25 s pass, one enemy read a pass, a refused order (the stance does not advance), the setting turned off mid battle, a queued stance
  step clearing the old one, the height of the point, the check lines.
- `MarshalStanceWiringTests`: the keys arm the stance, the session joins the driver to the order events and unsubscribes it, a payload keeps its
  stance, the queue driver raises `StepIssued` (not for a fire or form step; for a mark, queued or direct), a halted ranged company does not finish
  the queued arrival step it heads, and does after it really arrives. `MarshalMarchDriverTests`: the march holds while a company fights.
- `MarshalStancePinTests`: the engine-facing source text above.
- `TaomMarshalHotKeyCategoryTests`, `MarshalSettingsProviderTests`, `SettingsFingerprintTests`, `ServerSettingsSchemaTests`.

## How to verify in game

**Preconditions:** a single-player battle with Marshal's Word and "Ride to Ruin, Keep Watch" on (the defaults), the order panel open or
the Seat's command mouse live. The log lines are `[Check] id=taom.marshals-word.stance`.

1. Hold Semicolon and right click past an enemy company. A message says "1 companies ride to ruin". Your company charges the enemy when it
   comes near, then walks on to the point. A line `stance=march event=engaged` and then `event=resumed` or `event=arrived`.
2. Do it with archers. They stop and shoot, then walk on.
3. Hold Apostrophe and right click a hill. The company holds. An enemy that walks to about 40 m of the point is charged. After it breaks, the
   company walks back to the point and faces the same way as before. `stance=guard event=engaged`, then `event=returned`.
4. Lure a guard far (cavalry bait). It turns back before about 80 m from its point.
5. Give the company a new movement order (a Move, a Charge, a mark), directly or queued. The stance ends: no more charges by itself. A fire or formation order keeps it.
6. Hold Shift and Semicolon and give two Moves. The first starts its stance when it is issued, and the second replaces it when issued.
7. Siege: guard a gate from the wall. Note whether the company running down to the yard is acceptable (the circle is flat).
8. In Options > Keybindings > Action find "Ride to Ruin (TAOM)" and "Keep Watch (TAOM)". Rebind one and check it works.
9. Drag a line for three companies with Apostrophe held: each company guards its own part of the line, and one message names three.

Known limits: enemies that are retreating are not read apart from others; the guard circle is flat, so a company on a wall may leave it; a queued
step that waits on a stance company waits while the company is charging or halted to shoot, and ends by arrival after it resumes, or by patience if
it never gets there; a company in a Move that the AI takes over loses its stance.

Accepted interactions, with no code: a stance charge on a company with riders also starts the Smart Cavalry AI charge cycle (its Patch31 postfix on
`Formation.SetMovementOrder`), which the next stance Move cancels. Stance orders also clear the Battle Action Bar troop stance when
`CancelStanceOnMove` is on (Patch35). The troop-card order icons can lag until the panel refreshes, because orders from the master controller do
not notify the panel.
