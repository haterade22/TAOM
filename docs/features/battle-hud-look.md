# Battle HUD look

## Overview

The standard battle HUD wears the TAOM look across the order bar and troop cards, formation markers, crosshair and hits-taken
flashes, kill feed, and army power bar and Tab board: stone plates, pale gold for selected states, cream text in `minionpro` and
`ringbearer` titles. It uses four brush override files (`TAOMBattleHud.Order.xml`, `TAOMBattleHud.Markers.xml`,
`TAOMBattleHud.KillFeed.xml`, `TAOMBattleHud.Scoreboard.xml`) and nine small UIExtenderEx prefab extensions under
`Client/Features/BattleHudLook/UI/`, pinned by `HudBrushOverrideGateTests`, `OrderBarLookPinTests`, `KillFeedLookPinTests` and
`ScoreboardLookPinTests`. No vanilla prefab is replaced, no Harmony patch is added, and there is no switch back to the vanilla look.
Two parts came with #1722 and are more than a look: the ten rows of the kill feed and the [company marks](#company-marks), which bring
the 32 role and effect pictures of `Main/_Module/GUI/SpriteData/FactionMap/` (`role_*.png`, `effect_*.png`), drawn for TAOM with an
image generator to our own brief and cut by a script; no other game's art is in them.

## Why This Exists

- **Vanilla behavior:** the order bar uses a light square tile, a neon green card glow, white Fira text and a white sub-menu arrow.
  The troop cards already wear TAOM stone through `ui_taom` sprites of the vanilla names.
- **TAOM requirement:** Luiz asked for the standard battle HUD to look like TAOM, with stability first.
- **Without this feature:** a TAOM card sits in a vanilla-looking bar.

## Architecture

### Design Challenge

Vanilla brushes are loaded from Native files that TAOM does not own. A same-name brush shadows the vanilla one whole, which would
break every state TAOM does not restate.

### Solution Approach

Four files under `Main/_Module/GUI/Brushes/` (`TAOMBattleHud.Order.xml`, `TAOMBattleHud.Markers.xml`, `TAOMBattleHud.KillFeed.xml`
and `TAOMBattleHud.Scoreboard.xml`) declare brushes with `OverrideBrush="<vanilla name>"`, paired with nine prefab extensions in
`Client/Features/BattleHudLook/UI/`. Engine facts, read in the
v1.5.7 decompile (`pwsh tools/taom-src.ps1 path BrushFactory`):

- `BrushFactory.LoadBrushFrom` queues a brush that names `OverrideBrush` and asserts if it also names `BaseBrush` (lines 469-475).
- `LoadBrushFromFileAux` stores every brush of the file under its own `Name` first (`_brushes[brush.Name] = brush`). After the file
  has loaded, each queued brush runs `FillForOverride(current brush of the target name)`, then its own attributes are applied, and
  it is stored under the target name (lines 912-924). A missing target asserts "Failed to find brush for override".
- Layers and styles in the override merge by name into the copied brush (`LoadBrushFrom`: `brush.GetLayer(name)` then
  `LoadBrushLayerInto`, `brush.GetStyle(name)` then `LoadStyleInto`); unnamed ones are added, and a new layer is added to every style
  (`Brush.AddLayer`).
- The depot lists files in module order, Native first (`ResourceDepot.CollectResources` fills one dictionary in location order),
  so Native's brush files have loaded when `TAOMBattleHud.Order.xml`, `TAOMBattleHud.Markers.xml`, `TAOMBattleHud.KillFeed.xml` and
  `TAOMBattleHud.Scoreboard.xml` do.
- **The override needs its own `Name`.** The first store uses `brush.Name`; with no `Name` that key is null and the dictionary
  throws, which `LoadBrushFile` catches and the rest of the file is dropped. With the target's own name the brush would be its own
  "current brush" and copy an empty brush into itself. The vanilla NavalDLC brushes follow the same pattern (a new `Name` plus
  `OverrideBrush`). `HudBrushOverrideGateTests` gates all four brush files; `OrderBarLookPinTests`, `KillFeedLookPinTests` and
  `ScoreboardLookPinTests` pin the vanilla prefab paths and sizing layers.
- A vanilla brush that another vanilla brush copied with `BaseBrush` at load (`Order.Card.Highlight.Ranged` from `...Melee`) is not
  changed by overriding its source, so each gets its own entry.

Deviation from the plan, found in the engine: the order button size is not read from a declared layer size. The prefab constants
(`OrderItemBar.xml`, `OrderSetBar.xml`) resolve to the sprite width minus `ExtendLeft` and `ExtendRight` of the brush layer
(`ConstantDefinition.GetValue`, `BrushLayerWidth`); `OverridenWidth` is ignored there. So the override keeps the vanilla 100 by 100
sprite on the `Default` layer, hides it, and draws the stone plate (`Order\SiegeItemBackground`, 146 square, stretched to the
75 by 75 button) on the `Highlight` layer, with a new `Glow` layer above it for the gold states. Buttons, the sub-menu place and the
Seat panel hit areas keep their size.

The icon colour is not on `Order.Icons.Square`: `IconBrushWidget.UpdateIcon` copies only the sprite from it, so the tint is on
`Order.Icon` (cream, pale gold when selected or hovered). The button background has no hover state (the prefab sets
`OverrideDefaultStateSwitchingEnabled`), so hover shows on the icon only.

If the in-game check shows that `OverrideBrush` does not take effect, the fallback is a full same-name copy of each vanilla brush in
the same file (`Name` equal to the vanilla name), and this section records why.

## Configuration

None. No MCM setting.

### Current Values

| Part | Look |
|------|------|
| Order button | stone plate; Active: pale gold glow (#F0CE80, ColorFactor 1.6, alpha 0.55); PartiallyActive: gold (#D6B266, alpha 0.6); Disabled: ColorFactor 0.4 |
| Order icon | cream #EFE7D2; pale gold #F0CE80 selected or hovered |
| Button name | `minionpro` 13 (radial 16), cream, black outline 0.3 |
| Key shortcut text (`Order.Item.ShortcutText`) | `minionpro` 18, gold #D6B266 (used only by `OrderTroopItem` alternative-layout hints, which override `Brush.FontSize` to 16; order bar and radial shortcut keys draw with `InputKeyVisualWidget` key-cap sprites) |
| Card selection glow | pale gold #F0CE80, ColorFactor 2, alpha 0.5 (melee and ranged) |
| Card count | `minionpro`, cream |
| Disabled card | TAOM default card at ColorFactor 0.45 |
| Sub-menu arrow | gold #D6B266 (SetAttribute extension) |
| Formation markers | player pale gold #F0CE80, ally cream #EFE7D2, enemy deep red #B03A2E, neutral #9A9387, all at alpha CC |
| Marker text (`NameMarker.Distance.Text`, also town name markers) | `minionpro` 20, cream |
| Crosshair arms | cream #EFE7D2 at alpha AA; style Invalid deep red #B03A2E |
| Hit marker | hit pale gold #F0CE80; style `ShowDeath` ember #FF8C1A; headshot ember |
| Hits taken (four screen edges) | deep red #B03A2E |
| Kill feed row | stone plate #15110D (`BlankWhiteSquare_9`), 4 px edge on the right in the vanilla friend or foe colour |
| Kill feed length | the newest 10 rows, the top third of the screen; vanilla has no limit |
| Kill feed text | `minionpro` 19, cream, black outline 0.3 |
| Power bar | stone plate #15110D (alpha E6) on the box, 1 px gold rules above and below, a 14 px pale gold lozenge at the centre; vanilla frame hidden; side colours stay as the code sets them |
| Power bar banner boxes | gold #D6B266 (a 2 px frame around the banner) instead of the olive square |
| Tab board | parchment overlay (`TAOM\SPScoreboard\background_overlay`, alpha 0.3) in `MainContents`; row text `minionpro` 22 cream; title `ringbearer` cream; time text `minionpro` 22 cream |
| Personal feed | message text `minionpro` cream #EFE7D2 in singleplayer (`Normal` state; the shared `MPHUD.PersonalNotification.MessageText` override also styles multiplayer-only `GoldChangePositive` gold #D6B266 and `GoldChangeNegative` deep red #B03A2E), kill and assist icons deep red |

## Key Files

| File | Purpose |
|------|---------|
| `Main/_Module/GUI/Brushes/TAOMBattleHud.Order.xml` | the order bar override brushes |
| `Main/_Module/GUI/Brushes/TAOMBattleHud.Markers.xml` | formation markers, crosshair, hit marker, hits taken |
| `Main/_Module/GUI/Brushes/TAOMBattleHud.KillFeed.xml` | kill feed text and the personal feed |
| `Client/Features/BattleHudLook/UI/KillFeedPlatePrefabs.cs` | the row plate (SetAttribute) and the side edge (Insert) in `SingleplayerKillfeed` |
| `Client/Features/BattleHudLook/UI/KillFeedLimitMixin.cs` | drops the oldest row when an eleventh comes |
| `TAOM.Tests/Features/BattleHudLook/KillFeedLookPinTests.cs` | pins both kill feed paths on the vanilla file |
| `Main/Features/TroopRoles/CompanyMarkCount.cs` | what a company shows: the limits of the role picture and the marks |
| `Client/Features/BattleHud/CompanyMarks/` | the count in the mission tick, the view model for each `Formation`, the two inserts and the pictures' hold |
| `Main/_Module/GUI/PreFabs/BattleHud/` `TaomCompanyMarksStrip.xml`, `TaomCompanyMarksColumn.xml` | the marks above a company and on its card |
| `Main/_Module/GUI/Brushes/TAOMBattleHud.Scoreboard.xml` | Tab board font brushes |
| `Client/Features/BattleHudLook/UI/ScoreboardLookPrefabs.cs` | power bar plate, frame, banner frames, trim; the Tab board overlay |
| `TAOM.Tests/Features/BattleHudLook/ScoreboardLookPinTests.cs` | pins every `SPScoreboard` path, the power bar size and the insert positions |
| `Client/Features/BattleHudLook/UI/OrderPointerTintPrefab.cs` | gold tint of the sub-menu arrow in `OrderSetBar` |
| `TAOM.Tests/Features/BattleHudLook/HudBrushOverrideGateTests.cs` | gate for every `TAOMBattleHud.*.xml` |
| `TAOM.Tests/Features/BattleHudLook/OrderBarLookPinTests.cs` | pins the pointer path, the `@MarginLeft='115'` path and the size layer |

## Dependencies

Native brushes overridden by `TAOMBattleHud.Order.xml` (`Order.*`), `TAOMBattleHud.Markers.xml` (`FormationMarker.TeamType`,
`NameMarker.Distance.Text`, `Crosshair.*`, `Mission.TakenDamage.*`), `TAOMBattleHud.KillFeed.xml` (`SPHUD.KillFeed.Text`,
`MPHUD.PersonalNotification.*`) and `TAOMBattleHud.Scoreboard.xml` (`ScoreboardDefaultFontBrush`, `ScoreboardTitleFontBrush`,
`Scoreboard.Time.Text`), and Native prefabs `OrderSetBar`, `OrderItemBar`, `OrderTroopItem`, `SingleplayerKillfeed` and
`SPScoreboard`. The Seat relay finds `OrderItemButtonWidget` and `OrderTroopItemBrushWidget` by type; neither is touched. A TAOM
branch that inserts into `OrderSetBar` at `descendant::Widget[@MarginLeft='115']/Children` keeps working; that attribute is pinned
(`OrderBarLookPinTests`). A mod loaded later that restyles the same brushes wins.

## Tests

- `HudBrushOverrideGateTests`: gates `TAOMBattleHud.Order.xml`, `TAOMBattleHud.Markers.xml`, `TAOMBattleHud.KillFeed.xml` and
  `TAOMBattleHud.Scoreboard.xml`. Each `OverrideBrush` target is a Native brush (LiveInstall); none names both `OverrideBrush` and
  `BaseBrush`; each override has a unique `Name` that is not its target's; each target is overridden once; every sprite is in
  `ui_taom` or `ui_group1` (AlwaysLoad), or `ui_order` for `TAOMBattleHud.Order*` files; every font is a `GUI/Fonts` file; no override
  repeats an animation name of its target (the engine would throw).
- `OrderBarLookPinTests`: the pointer path matches the vanilla arrow once; the `@MarginLeft='115'` paths match once; the Seat relay
  widget types remain in `OrderItemBar` and `OrderTroopItem`; the size layer keeps the vanilla 100 by 100 sprite with no extends; the
  plate is on the `Highlight` layer.
- `KillFeedLookPinTests`: both `SingleplayerKillfeed` paths match `BackgroundWidget` once; `BackgroundWidget` carries `@BackgroundColor`
  and holds `ItemContainer`; `KillFeedEdgePrefab` inserts first with `@BackgroundColor`; `KillFeedPlatePrefab` sets `BlankWhiteSquare_9`
  and `#15110DFF`.
- `KillFeedLimitTests`: the eleventh row removes the oldest, and ten rows end in the top third. The company marks' tests are in that section.
- `ScoreboardLookPinTests`: every `SPScoreboard` extension path matches once; the outer power bar box keeps its constant size and no
  extension touches its layout; no `TAOMBattleHud.*.xml` overrides `Scoreboard.PowerLevelComparer.Background` or its battle fill
  brushes; the trim and board overlay insert at index 1; inserted widgets set `DoNotAcceptEvents="true"`; both banner boxes keep their
  2 px margins.

## How to verify in game

**Preconditions:** a custom battle with several formations; the Seat of Seeing if the panel clicks are to be checked.

1. F1 with a formation selected: the selected card glows pale gold, not green. UNVERIFIED until played.
2. F1 to F9 menu: buttons are stone tiles of the same size as before, the sub-menu opens in the same place, the active order is
   gold, names are cream, the arrow is gold, and shortcut keys keep their `InputKeyVisualWidget` key-cap sprites. UNVERIFIED until played.
3. Radial option: icons and radial order descriptions use the TAOM colours and `minionpro` font; radial button backgrounds
   (`Order.Item.Background`) and the selected-order title (`Order.SelectedOrder.Text`) remain vanilla because they are not overridden.
   No `Failed to find brush for override` or `Failed to load brush from file` in the rgl log. UNVERIFIED until played.
4. With the Seat panel clicks branch installed: clicks on order buttons and cards still act.

### Company marks

Each company shows the role that most of its men have and what their hits leave (#1722): on the engine's formation marker, friend and
enemy, on the engine's order card, and in the Seat of Seeing on TAOM's standard and company card. `CompanyMarkCount` holds the limits:
the role picture from 50 percent of the living men, a mark from 30 percent, at most three, the greatest share first. A mixed company
shows no role picture and keeps the engine's class icon. `CompanyMarksView` counts in the mission tick, one company at a time, each
about once a second and at most 256 men a frame, and writes one `CompanyMarksVM` per `Formation`, which all four places share. Two
mixins give the engine's view models the name `TaomMarks`; two inserts add `TaomCompanyMarksStrip` inside the marker's `TeamTypeWidget`,
so the engine's own fade hides the marks with the marker (a company out of sight shows neither), and `TaomCompanyMarksColumn` on the
card. No Harmony patch. The Seat's standards show every company already, so there the marks follow the standard and not the engine's
sight rule. `CompanyMarkPictures` holds all role and mark pictures from the first result to the end of the mission, loaded one a frame.
Tests: `CompanyMarkCountTests`, `CompanyMarkRoundTests`, `CompanyMarksMarkupTests`. Owed, UNVERIFIED until played: the look of all four
places (place and size of the strip near and far, the card with two or more filters, the gold tint, the fade), and the frame cost with
2,000 soldiers.

### Kill feed

Vanilla sets the row `BackgroundWidget` colour from `@BackgroundColor` (friend or foe). The plate replaces that binding with stone,
so the edge widget `TaomKillFeedEdge` carries it. The item widget fades every child to alpha 0.5 (`SetGlobalAlphaRecursively`), so
the plate's own alpha 0.8 never shows; the row is as translucent as vanilla. The skull colour is set in code (`Initialize`: red, or
white when unconscious), so a prefab tint would be overwritten and the skull keeps vanilla colours. The personal feed brushes sit in
the multiplayer HUD file but the singleplayer movie uses them.

`SPGeneralKillNotificationVM.OnAgentRemoved` adds a row for each death and nothing limits the list; a row lives 4 s, less when many
newer rows are above it. In a big fight the feed therefore ran down the right edge, where the [effect bar](battle-hud.md) is.
`KillFeedLimitMixin` runs after each death and removes the oldest rows above ten. A row takes 32 of the screen's 1080 units, so ten rows end at 340.

### Power bar and Tab board

`SPScoreboard` is one movie for the in-battle power bar, the Tab board, the end-of-battle results and the troop simulation, so each
change shows on all four. The outer power bar box is the only widget bound to `IsPowerComparerEnabled`; its width and height are the
prefab constants of the brush `Scoreboard.PowerLevelComparer.Background`. No extension sets a size, margin or alignment on it and no
TAOM brush overrides that brush (`ScoreboardLookPinTests`), so the Seat's time buttons and the Long Defeat HUD keep their place.
The plate is a Sprite and Color on that box itself (a parent draws before its children), so no widget has to be inserted below the
fill and no insert index depends on another patch. The vanilla frame is hollow metal drawn over the fill; it is hidden and the trim
(two 1 px rules and the lozenge, one insert at index 1) takes its place. The overlay is inside `MainContents`, so it exists only while
the board is shown.

Not done, with the reason: the stat icon and header sort brushes (`ScoreboardKillItem` and the like) carry colour keyframes in
animations, so tinting them gold needs new animations per brush; the side headers on `divider_nameplate` replace `ally_bar` and
`enemy_bar`, which are the friend or foe cue, so they wait for a look at the board in game. `ScoreboardDefaultFontBrush` is also used
by the tournament screens (`Tournament.xml`, `Tournament.Round.xml`) and the spectator control (`SpectatorControl.xml`);
`ScoreboardTitleFontBrush` and `Scoreboard.Time.Text` are not.

## Art request list

None yet. Wanted, none blocking: a TAOM crosshair set (leaf-blade cross, about 40 px) and a TAOM kill icon (broken blade, 29 by 27)
to replace the vanilla skull.

## Changelog

- 2026-12-03: company marks on the markers, the order cards and the Seat's standards and cards (#1722).
- 2026-12-03: the kill feed keeps its newest 10 rows (#1722): the effect bar stands on the same edge.
- 2026-11-30: power bar plate, trim and banner frames, Tab board overlay and fonts (plan job 5); client extension count 70 to 76.
- 2026-11-30: kill feed plate and text (plan job 4); client extension count 68 to 70.
- 2026-11-30: markers, crosshair, hit marker and hits-taken colours (plan job 3). `Crosshair.HitMarker` animations carry a fixed
  colour and `Brush.AddAnimation` uses `Dictionary.Add`, so the override adds new animations (`TaomShowAnimation`,
  `TaomShowDeathAnimation`) that the `Show` styles point to; `HudBrushOverrideGateTests` fails an override that repeats a target
  animation name. `CrosshairWidget.ShowHitMarkerChanged` sets `"ShowDeath"` when `IsVictimDead` is true and `"Show"` otherwise
  (visual look in play still UNVERIFIED).
- 2026-11-30: order bar brushes and the arrow tint (plan jobs 1 and 2); the `OverrideBrush` mechanism checked in the engine source; client extension count 67 to 68.

## GitHub Issue

- **Issue:** none. Luiz waived new GitHub issues for this work.
