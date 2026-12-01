# Seat Time Buttons

## Overview

While the player's view is in the Seat of a battle, three buttons (Slower, Pause or resume, Faster) and a level label show at the top centre of
the screen. A click does what the matching time key does: it puts the key in the Seat's mailbox, and the screen tick presses it through the
same `SeatSession.PressTime` the keys use. So the ceiling, the other-clock rule, the Fords of War speed path and the cancel debt stay the one
rule. The label reads "0.25x" to "10x", or "Paused". Part of the [Seat of Seeing](seat-of-seeing.md), under the MCM option "Time buttons"
(default on).

## Why This Exists

- **Vanilla behavior:** mission time has no on-screen control in a battle; the Seat adds three keys (Page Up, Page Down, Home by default).
- **TAOM requirement:** the owner asked for time controls a mouse player can click, in the place the other Seat overlays leave free (the cards
  take the bottom).
- **Without this feature:** a player who commands with the mouse reaches for the keyboard to slow or pause the battle.

## Architecture

### Design Challenge

- A click must not become a second time rule. The buttons only ask; `SeatTimeControl.Press` stays the one writer of the clock.
- A view TAOM adds in `OnMissionBehaviorInitialize` never ticks (#970), so the buttons are their own `[DefaultView]`
  (`SeatTimeButtonsView`), as the company cards are.
- The buttons need the Seat's level, the highest level a key could reach now and the Seat's permission for time, which only the time control
  and the mission policy know. The time control publishes them to `SeatPresence`; the buttons read them there.
- The click shield yields to any active layer with the mouse buttons in its mask whose `HitTest()` is true (`SeatPanelYieldRule.LayerMayClaim`),
  so a click on a button never reaches the ground. A drag that began in the field and crosses a button is not claimed
  (`CompanyCardRules.Claims`). The layer asks the shared `CompanyCardPressTracker`, which answers once per engine frame, so the second ask of
  a frame (the click shield) gets the first answer.
- A greyed button is never `IsEnabled=false` (the hit test skips a disabled widget, so the click would reach the ground); a dim overlay greys it
  and the session drops the click. The strip is one block that takes events, so the gaps and the label hold the mouse too.
- The shield layer reads a mouse press whichever layer holds the mouse (`InputContext.IsKeyPressed` checks only the mask, a release needs
  `MouseOnMe`), so the Seat's pointer read counts a press while `SeatPresence.PointerOverTimeButtons` is set as over a panel
  (`SeatPanelYieldRule.PressOverPanel`); the press and its release never become a move, attack-move, guard or box select.

### Solution Approach

Pure rules in `Main/Features/SeatOfSeeing/Domain/SeatTimeButtonRules.cs` (`TimeButtonFacts`, `TimeButtonLabel`, `Visible`, `Clickable`,
`SlowerEnabled`, `FasterEnabled`, `Label`, `StripTop`, `LevelShown`). `SeatTimeButtonsSession` (the service) takes an adapter, the Seat settings, a logger and
the outcome log. `SeatTimeButtonsAdapter` holds every engine read and write. `SeatPresence` carries the click mailbox, the published level, and
the pointer-over flag.

### Component Diagram

```
click --> SeatTimeButtonsVM --> SeatTimeButtonsSession --> SeatPresence.RequestTime (one slot)
                                                                  |
screen tick: SeatKeys.Tick --> SeatSession.TakeTimeClick --> SeatSession.PressTime --> SeatTimeControl.Press
                                                                  |
SeatSession.OnFrameTick --> SeatTimeControl.Publish --> SeatPresence.PublishTime (level, ceiling, allowed)
                                                                  |
SeatTimeButtonsView (screen tick) --> SeatTimeButtonsSession.Tick --> ISeatTimeButtonsAdapter.ReadFacts --> SeatTimeButtons.xml (layer 32)
```

### Rules worth knowing

| Rule | Value |
|------|-------|
| Visible | setting on, seated, the Seat grants time (Seat enabled and the mission policy's `Time`), Battle mode, the player's "hide battle interface" option off, the hide-interface key not in force |
| Clickable | visible and the Seat shows a cursor; the layer's mouse mask is empty otherwise |
| Strip top | 22 below the vanilla power bar; 48 while another system owns the clock (Long Defeat HUD), when the level label is hidden as well |
| Leaving the Seat | pause or slow time stays as it was; the buttons are gone, and the time keys resume it |
| Slower | greyed at 0.25x |
| Faster | greyed at the ceiling a key could reach (10x with the Seat up, 4x with the Seat down and the hero alive, 1x while another view owns the clock) |
| While paused | both step buttons stay live (a step while paused is legal today); the pause button shows ">" and the label reads Paused |
| Mailbox | one pending key; a second click before the tick replaces the first; ignored while not seated; `SeatPresence.Set(false)` drops it |
| A click and a key in one frame | two steps; both are the player's |
| Publish | every 0.25 s real time while seated, and at once when the level changed |
| Edge scroll | stands still while the pointer is over a button |

## Configuration

### Settings: MCM group "Seat of Seeing"

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `SeatTimeButtons` | bool | on | The three buttons and the level label, Order 11 (after the company cards). Read each tick, so a change applies at once. |

It is `Presentation` in `CoopSettingsRelevance`: the buttons draw on this peer's screen and press the time keys, which the Seat denies in a
network session. The English rows are `taom_seat_mcm_time_buttons` and `taom_seat_mcm_time_buttons_hint`; the button hints are
`taom_seat_time_button_slower`, `_pause` and `_faster` (each with the bound key as `{KEY}`), and the label is `taom_seat_time_button_paused` and
`taom_seat_time_button_level` (`{LEVEL}x`). The English rows live in `Main/_Module/ModuleData/taom_module_strings.xml`.

### Co-op, Fords of War, siege, deployment

- Network or co-op session: the policy's `Time` is false, so the buttons are hidden; the keys are denied there already.
- Fords of War: its own camera makes the policy return nothing, so the Seat never sits and the buttons stay hidden.
- Siege and hideout: shown (both have orders, so `Time`). Deployment: hidden (`Press` acts only in Battle mode).
- Dedicated server: `TAOM.Client` does not load.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/SeatOfSeeing/Domain/SeatTimeButtonRules.cs` | The pure rules and the plain records |
| `Main/Features/SeatOfSeeing/SeatPresence.cs` | The click mailbox, the published level, the pointer-over flag |
| `Client/Features/SeatOfSeeing/SeatTimeControl.cs` | `Publish`: level, ceiling and permission every 0.25 s |
| `Client/Features/SeatOfSeeing/SeatSession.cs`, `SeatKeys.cs` | `TakeTimeClick`, called from the screen tick before the frame rule |
| `Client/Features/SeatOfSeeing/TimeButtons/SeatTimeButtonsView.cs` | `[DefaultView]` entry point |
| `Client/Features/SeatOfSeeing/TimeButtons/SeatTimeButtonsSession.cs` | The service |
| `Client/Features/SeatOfSeeing/TimeButtons/SeatTimeButtonsVM.cs` | The view model: three commands, label, glyph, enabled flags, hints |
| `Client/Adapters/ISeatTimeButtonsAdapter.cs`, `SeatTimeButtonsAdapter.cs`, `SeatTimeButtonsLayer.cs` | Every engine read and write; the layer |
| `Client/Adapters/SeatScreenAdapter.cs` | The edge scroll stands still over a button |
| `Main/_Module/GUI/PreFabs/SeatOfSeeing/SeatTimeButtons.xml` | The movie |
| `tools/ingame_checks/0.toml` | The check `taom.seat-of-seeing.time-buttons` |

## Dependencies

- `ISeatSettingsProvider` (Seat): the `TimeButtons` value.
- `SeatPresence` (Seat): seated, cursor shown, and the three outputs above.
- `MissionState` (engine, `Paused`), `BannerlordConfig.HideBattleUI`, `MBDebug.DisableAllUI` through `SeatScreenAdapter.UiHiddenNow`, all behind the adapter.
- `SeatHotKeys`: the key names in the hints.

## Tests

- `SeatTimeButtonRulesTests`: the pure rules.
- `SeatPresenceTimeTests`: the mailbox, the published state, the clear on leaving.
- `SeatTimePublishTests`: what the session publishes, the throttle, and the click reaching `PressTime` (pause resumes, the ceiling holds).
- `SeatTimeButtonsSessionTests` (with `FakeSeatTimeButtonsAdapter`): show and hide edges, the mask following the cursor, greying, clicks, a fault, `Finish` twice.
- `SeatTimeButtonsWiringTests`: the prefab and the view model agree, the layer, adapter and view wiring, the edge-scroll pin, the game's own brush names.
- `SeatSettingsProviderTests`, `SettingsFingerprintTests`, `ServerSettingsSchemaTests`: the setting and the counts.

## How to verify in game

**Preconditions:** a custom battle, then a siege.

1. Custom battle, press Q. Check: three buttons and "1x" at the top centre.
2. Click Faster four times. Check: 2x, 4x, 10x, then Faster greys. Click Slower down to 0.25x. Check: Slower greys.
3. Click Pause. Check: the battle freezes and the label says Paused; click again and it runs.
4. Check that nothing else hides behind the buttons, in a field battle and in a siege (the boundary countdown, a siege or Long Defeat clock).
5. Drag a box from the field across the buttons. Check: it still selects. Hold the pointer on the buttons at the top edge. Check: the view does not scroll.
6. Press the hide-interface key. Check: the buttons go. Turn "Time buttons" off in MCM. Check: they go at once.
7. Deployment and Fords of War: no buttons.

A result only a person can see says so: the overlap with other top-centre text has no log line. The log lines are the check
`taom.seat-of-seeing.time-buttons` (shown, and one click line for each button) and the existing `time` lines (level, stay, resume).

## How to change the buttons

1. Sizes and horizontal margins are in `SeatTimeButtons.xml` (unscaled). `MarginTop` on the `ListPanel` is bound to `@StripTop`; change the vertical offset in `SeatTimeButtonRules.StripTop`.
2. A new button needs a command on the view model, a mailbox key (or a new rule), and a row in `SeatTimeButtonsWiringTests` (the command count).

## Performance

Per frame: one read of the pause flag and a few static reads. The label and the hints are built only when the level or the pause changes, or
when the buttons rise. The permission and the clock owner are read every 0.25 s while seated. Every view model property is set only on change.
The hints are read when the buttons rise, so a key rebound while the buttons show updates the hint at the next rise.

## Changelog

- 2026-11-28: first build. Hub decisions: the buttons sit at the top centre, 12 px down; they show only in the Seat; default on.
  Deviation from the plan: the hover hints run through the view model's own commands, so the buttons keep `DoNotPassEventsToChildren`.

## GitHub Issue

- **Issue:** none. Luiz waived new GitHub issues for this work.
- **Status:** built, awaiting the in-game checks above.
