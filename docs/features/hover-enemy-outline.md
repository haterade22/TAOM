# Hover Enemy Outline

## Overview

While at least one company of the player's is selected and the cursor shows, the enemy company under the cursor wears an ember-orange
outline, so the player sees what a right click will attack. It works in the Seat of Seeing (command mouse) and in the normal order camera
with the order panel open. MCM `Marshal's Word` > `Hover Outline`, default on.

## Why This Exists

- **Vanilla behaviour:** the base game shows the focused enemy company only as a banner marker at the screen centre; nothing shows what the cursor points at.
- **TAOM requirement:** a click that charges an enemy company is picked by the Seat (`SeatCommandAdapter.EnemyAt`); the player must see that pick before clicking.
- **Without this feature:** the player clicks a company, finds out afterwards which one it was.

## Architecture

It rides on Marshal's Word's outline service, so it adds no pass of its own and no second writer of contours.

- `HoverOutlineRule.Applies` (`Main/Features/MarshalsWord/Domain/`): setting on, a company selected, an enemy under the cursor.
- `MarshalTuning.HoverOutline` = `0xFFFF8C1A`, ember orange, apart from the gold selected (`0xFFD9B44A`) and the red marked target (`0xFFB03A2E`).
- `IMarshalOutlineAdapter.ReadHover` (`MarshalOutlineAdapter`): the soldiers and mounts of the hovered company, read only while a company is selected.
- `MarshalHoverPicker` (`Client/Adapters/`): the enemy soldier nearest the pointer (`SeatPick.Winner`, 4 percent of the screen height) and not hidden behind terrain or an object (`SeatKeepRule.AgentCounts`). Reads nothing while no cursor shows.
- `MarshalOutlineService.Pass(now, show, hover)`: hover units are added to the wanted set only where no gold or red outline is wanted, then the existing `OutlineDiff` paints and clears.

Precedence: gold selected and red marked win; hover adds only where the unit has no outline of Marshal's Word. A hovered company that becomes a marked target takes the red, and keeps it when the cursor leaves.

Cost: one pick per outline pass (every 0.25 s of mission time), and a contour is written only for units whose wanted colour changed.

Restore: the diff clears hover outlines when the cursor leaves the company, no company is selected, the setting goes off, a soldier is no longer an active agent in its slot (`AgentSlotIdentity`), and `ClearAll` / `Drop` at the end of the session or mission, as for Marshal's outlines.

The hover needs a live Marshal's Word session (Enable Marshal's Word on, single-player battle or hideout). Not in co-op.

Engine call: `MBAgentVisuals.SetContourColor(uint? color, bool alwaysVisible = true)` (v1.5.7, via the existing `MarshalOutlineAdapter.PaintOne`).

## Settings

| Property | Default | MCM |
|---|---|---|
| `MarshalHoverOutline` | on | Marshal's Word > Hover Outline |

## How to verify in game

1. Start a single-player battle with Marshal's Word on, open the order panel (or take the Seat with the command mouse) and select one company.
2. Move the cursor over an enemy soldier: the whole enemy company turns ember orange. Move off: it clears within a quarter second.
3. Select no company: nothing lights. Mark an enemy company (Left Ctrl, charge): it stays red when hovered.
4. Turn Hover Outline off in MCM: nothing lights.

## Tests

`TAOM.Tests/Features/MarshalsWord/HoverOutlineTests.cs`, `MarshalSettingsProviderTests`, `MarshalSessionTests`. Not verified in game.
