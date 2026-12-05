# Circular Battle HUD

## Overview

In a mission the player's health, horse and shield show as concentric full rings in one compact circle
at the bottom right, 160 GUI units across with all three (the size that replaced the 224 unit version
judged too big in game). Each ring fills clockwise from 12 o'clock with its channel's ratio, the rest
showing as track; there are no channel icons. The career ability sits in the centre
disk, which fills from the bottom with the ability's charge and carries the career's glyph and the
player's bound activation key. The native horizontal health, horse and shield bars and the 3D weapon
and shield previews are switched off. The ammo count moves into a small stone capsule hung under the
circle at 6 o'clock, with a leather quiver for a bow or crossbow and a single javelin for javelins.
The lance and brace row, troop count, damage feed and every gameplay rule are unchanged.

## Why This Exists

- **Vanilla behavior:** three horizontal bars, a weapon and shield thumbnail row, and (since #382) a
  separate TAOM career bar stacked above them.
- **TAOM requirement:** one circular composition (#1095): full health, horse and shield rings and
  the career charge in the centre. The first version's athelas, horse and shield icons were removed
  in favour of complete rings (maintainer's decision, 2026-11-08).
- **Without this feature:** the career bar and the native bars compete for the same corner.

## Architecture

### Design Challenge

The installed engine (v1.5.6) has no radial progress widget, and the HUD must not use a child widget
per segment or an image per fill level. The native AgentStatus prefab must keep its root visibility
(`IsCombatUIActive`), its prioritized/passive slide and its event pass-through.

### Solution Approach

- **Injection:** `CareerEnergyBarPrefab` inserts the HUD as the first child of the AgentStatus
  container (same anchor as the #382 bar); its `IsVisible` follows native `ShowAgentHealthBar`.
  `BattleHudNativeSuppressionPrefabs` sets the native bars' `ShowHealthBar` and `IsVisible` to false,
  sizes both weapon previews to zero (the primary keeps its node because the native ammo counter is
  its child), hides that counter (`BattleHudHideNativeAmmoCounter`, `IsVisible` false, node and
  bindings kept) and moves the lance row clear of the circle.
- **Ammo capsule:** the HUD's first child, so the ring widget's backing disk and shell rim draw over
  its top. It is 110 by 26.6 (the art's 4.138 aspect), centred at 6 o'clock with its top
  `BattleHudGeometry.AmmoCapsuleTop(rings)`: the shell of the circle actually drawn, less the 1.1 rim,
  so it tucks under the rim and never covers the health ring, for one, two or three rings. Its number
  is native's own `AgentAmmoTextWidget` bound to `AmmoCount` and `IsAmmoCountAlertEnabled` with the
  `AgentAmmoCount.Text` brush at size 22, so the count and low ammo alert are native. It shows only
  while native `ShowAmmoCount` and `IsAgentStatusPrioritized` (the gate on native's weapon column,
  which held the counter) are both true and the count is 0 or more. `BattleHudAmmoMapper` picks the
  icon from the primary wielded slot's current usage, read fresh each refresh: `Bow` and `Crossbow`
  get `bh_ammo_quiver`, `Javelin` gets `bh_ammo_javelin`, anything else (stones, throwing axes and
  knives) a centred number with no icon. A hidden capsule carries no icon. It sits inside the HUD
  root, so it also follows `ShowAgentHealthBar`. The standalone Gauntlet preview cannot build
  `AgentAmmoTextWidget`, so it shows the number as a `TextWidget` on the same brush with a static red
  for low ammo; the native animated alert has not been checked outside the game.
- **Data:** `MissionAgentStatusBattleHudMixin` reads the numbers the native prefab already binds on
  `MissionAgentStatusVM` (`AgentHealth`, `HorseHealth`, `ShieldHealth`, their maxima,
  `ShowMountHealthBar`, `ShowShieldHealthBar`) and maps them through `BattleHudStateMapper`. A
  missing horse or shield has no ring; present rings pack inward. It needs no campaign,
  so a custom battle shows health. `MissionAgentStatusCareerMixin` feeds the centre through
  `CareerEnergyBarStateMapper` (ready, active and cooldown semantics unchanged) and
  `BattleHudStateMapper.MapCentre`; with no ability the centre is a dark disk with no glyph or key.
- **Drawing:** `TaomBattleHudRingWidget` draws everything in one `OnRender`. Each drawable is a
  fresh `Rectangle2D.Create()` with local position, scale, pivot and rotation in screen pixels and
  `CalculateMatrixFrame` against an invalid parent: the renderer uses the rectangle's cached matrix
  frame, not its public corner fields, so a rectangle copied from `AreaRect` covers the whole widget
  (v1.5.6 IL of `DrawSprite` and `ImageDrawObject.Create`). Arcs are short tangent rectangles; the
  career fill is one disk under `PushScissor`. A fresh material alpha-blends by default (its
  `Blending` is read-only and true), and its nine-patch parameters are cleared, because a sprite's
  nine-slice border would break the thin rims. Each channel is edged inside and out by a fine gold rim;
  the gold leaf sprig (`bh_leaf_sprig`, the right-hand end of the existing `cb_branch.png`) grows from
  the shell at its upper left. At most about 900 quads a frame. The widget draws geometry units times
  the engine's scale, never from its own width, so the markup box (`CareerEnergyBarPrefab`), the glyph
  and the key are sized to `BattleHudGeometry` by hand; `BattleHudGeometryTests` pins both.
- **Ring spacing:** bands are 10.7 units thick on an 11.5 unit pitch, so with all three channels the
  outer edges sit at 53.8 (shield), 65.3 (horse) and 76.8 (health) and the HUD is 160 across. The 0.8
  gap equals the 0.8 channel rim, so neighbouring rims overlap into one gold separator and the
  innermost rim starts on the centre rim (42.3): no dark ring shows between channels. The shell keeps
  its 2.1 dark pad outside the health ring.
- **Full rings:** every ring and both its rims run the whole circle from 12 o'clock. The fill covers
  the channel's ratio clockwise (`FillEndDegrees`: 0 to 360, clamped, NaN empty) and the track the
  rest, so a full channel closes the ring and a partial one leaves its track visible.
- **Stone:** the bands and the career fill overlay the resident `ld_bar_stone` strip on their white
  masks (`SimpleMaterial` overlay, `UseOverlayAlphaAsMask`). Each segment samples only the strip slice
  between its two absolute angles (`BattleHudGeometry.BandTextureU`), with one material per segment,
  so the grain is continuous and does not move with the fill; each ring reads its own third of the
  strip's height, and the centre a fixed square crop. The shader multiplies the stone into the colour,
  so textured paints use `ColorFactor` 7 to stay readable; the leaf and rims keep 1. Without the stone the
  same paints draw flat.
- **Colour option:** the Accessibility dropdown `BattleHudColourMode` (Default, Deuteranopia,
  Protanopia, Tritanopia) recolours only the health, horse and shield rings. MCM persists it by
  index, so the order of `BattleHudColourPalette.Choices` never changes. The mixin reads
  `TaomSettings.Instance` on its first refresh and every 30 refreshes after, holding no settings
  object, and binds the resolved index to the widget's `ColourMode`; no settings, no dropdown or an
  unknown index is Default. Default is a null palette, so the widget draws exactly as before. Each
  other mode draws the three bands with no stone (the flat path, `ColorFactor` 1) in solid paints on
  a dark solid track, with each fill at least 3:1 against the track. Geometry, fill, rims and the
  career centre are the same in every mode, so ring position and length still tell the channels
  apart. The widget reads no settings itself, so the preview can compile it.
- **Images:** the `bh_*` runtime sprites form their own `FrontEndImageGroups.BattleHud` group,
  acquired by `FrontEndMovieService` when the native `MainAgentHUD` movie loads with a
  `MissionAgentStatusVM` (the native movie is kept, only the hold is taken) and released after it
  closes. They are not part of a chrome group. The stone is an `ld_` image, resident
  for the process once any group loads, so the HUD loads no second copy.
- **Effect bar:** when a lasting role effect (bleed, poison, dented armour, a slowed mount or Unsteadied) acts on
  the player, `BattleHudEffectBarPrefab` shows one row for each active effect in a vertical stack
  above the circular HUD at the bottom right, inside the same `AgentStatus` container so it hides and
  slides with the combat HUD. Each row shows the effect's icon (`FactionImageWidget`), its name in
  the effect's colour, its current strength in cream, the whole seconds left and a thin bar that
  shrinks with the time left and grows back when a new hit extends the effect. When nothing acts on
  the player, nothing is drawn. `MissionAgentStatusEffectBarMixin` reads `TroopRoleHooks.EffectsOnPlayer`
  once a frame through `EffectBarModel`, writes a message in the effect's colour when an effect starts
  (at most once every 10 seconds per kind), and latches hidden if a refresh throws.

### The soldier at the crosshair (#1722)

Under the name that the engine shows for the soldier at the crosshair, a small dark plate shows his role (picture and words) and the
marks of what his hits leave, at most four. `CrosshairRolePrefab` adds it to Native's `AgentFocus` prefab, and a part of the HUD mixin
(`MissionAgentStatusBattleHudMixin.Crosshair.cs`) feeds it from `TroopMarkBook`, so it says what the troop page says and goes with the
option "Troop Roles". The engine looks for a soldier at most 10 m along the camera's ray (`MissionMainAgentInteractionComponent.FocusTick`),
so the plate has the same reach as the name. It stands under the same three conditions as the name, and it is off in the Seat of Seeing,
without a player and for a mount (the engine names the player's own mount or a mount without a rider, never the rider). Where no effect acts (a town, the arena, a tournament)
the plate names the role and shows no mark. The name's block
keeps an empty row for an action ("Talk"); the plate stands in that row, and below it when the row has text, as in a town. The mixin
compares the engine's target with the last one by reference each frame and builds only for another one. The ten marks are widgets
with a fixed picture that are shown or hidden, and `TaomTroopRoleWidget` holds the 24 role pictures from the start of the HUD to its
end, so a new target reads no disk. The plate adds 4 draws for a troop with no marks and 8 at most: ground, frame, role, words, and one
for each mark. Tests: `CrosshairRoleLineTests`, `CrosshairRolePrefabTests`. **Owed:** the look in the game (size, place under the name,
the frame's weight, long words in other languages) and the load time of the pictures at the start of a battle have not been checked.

### The effect line in the feed and the target's effects (#1746)

When a hit of the player starts a lasting effect on an enemy, the personal combat feed (the lines at the bottom centre of the
screen where the game reports the player's own hits) gets one line for each effect the hit starts: "Bleed Delivered", "Puncture
Delivered", "Poison Delivered", "Armour Dented", "Mount Slowed", "Suppressed", "Demoralised" or "Unsteadied". When a
leader on the player's side clears bad effects from his men (Hearten, #1760), the feed gets one "Heartened" line for that
pulse, through `IEffectFeedAdapter.Heartened`. A hit that only
renews a running effect writes nothing, and
so does a stun or a knockdown, which the blow itself shows. The line follows the game's option for that feed
(`BannerlordConfig.ReportPersonalDamage`). `RoleEffectStore` calls `IRoleEffectWorld.EffectStarted` once for each add that
returns `Started` and for a new Unsteady, and `RoleEffectRunner` passes it to `IEffectFeedAdapter` only when the attacker is the
player's agent. Core registers `NullEffectFeedAdapter`, so a dedicated server writes nothing (ADR-013); TAOM.Client's
`EffectFeedAdapter` finds the kill feed handler and calls `SPKillFeedVM.OnPersonalMessage` through one bound field. If a call
throws, the adapter writes one `Swallowed` line and stays off until the game restarts, so the fault never reaches the effect tick,
whose own catch would stand the effects down.

Under the role row, the crosshair plate shows a second row with the lasting effects the soldier at the crosshair carries now: one
icon for each kind (bleed, poison, dented armour, a slowed mount, Unsteadied) in the icon and colour of the player's effect bar,
with the whole seconds left, and after them Suppressed or Demoralised, in the icon and colour of the company marks, while a morale
drain runs on him. The row shows only while the plate shows (a troop with a role, the option "Troop Roles" on), and
only for a live man that the effects can reach (`TroopRoleHooks.EffectsOn` with `EffectVictims.CanAffect`), friend or foe; never
for another co-op player's man. A co-op guest most likely sees neither part for the host's AI men: on the guest,
`EffectVictims.CanAffect` refuses them, and on the host the guest's agent is not the main agent (UNVERIFIED: not tried in a
co-op game). The plate grows down by 28 units (`CrosshairRoleLine.EffectsRowHeight`), so the role row stays
where it was. The mixin reads the effects into one buffer each HUD frame through a second `EffectBarModel`, and a bound value
tells the UI only when it changes.
The two morale drains share one stack for each man, so the plate shows one of them at a time: the stack keeps the mark of its
last start or renewal (`MoraleStacks`), and a hit of the other drain that renews it changes the icon. The plate shows the
drain while it runs, also at `EffectLimits.MoraleFloor` (10), where it holds the man by taking back the 0.4 morale a second
that the engine returns to a man under half his start morale (`CommonAIComponent.OnTickParallel`); it hides it for a man who
runs or has no morale (`RoleEffectStore.TryHeldFear`, #1748).

Cost: the feed line runs only when the player starts an effect, or when a leader on his side wins a Hearten roll: one search for the handler among the mission's behaviours, one
`TextObject`, and one item of the engine's feed, which makes the older items fade sooner
(`SingleplayerPersonalKillFeedWidget.UpdateSpeedModifiers`). The target row runs once a HUD frame while the plate shows: five
table reads for the man and his mount (`RoleEffectStore.Held`), and one count of the men a drain holds, which is zero in a battle
with no drain (`TroopRoleHooks.FearOn`). While some man has a drain it reads the target's stack, and for a target with a drain
also the victim check a second time and his morale from the engine (`RoleEffectRunner.MoraleOf`). With nothing held and nothing shown it stops there. Otherwise it
compares the rows and builds a string only when a number changes: the seconds, once a second for each shown effect, and the
strength text of the shared `EffectBarModel`, which the plate does not show, on the first frame of a new target and when a
strength changes. It adds at most 12 draws, an icon and a number for each effect. Tests: `EffectFeedTextTests`, the
`EffectStarted_*` and `TryHeldFear_*` tests in `RoleEffectStoreTests`, `TargetFearStateTests`, the wiring pins in
`RoleEffectWiringTests` and `TroopRolesWiringTests`, `CrosshairRoleLineTests`, `CrosshairRolePrefabTests`, the `_dataSource` row
of `ReflectionSiteBindingTests`. **Owed:** the look
in the game (the place of the second row, the icon size,
long words in other languages) and whether the feed line reads well beside the damage lines.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/BattleHud/UI/BattleHudStateMapper.cs` | Optional channels, ratios, centre state |
| `Main/Features/BattleHud/UI/BattleHudGeometry.cs` | Radii, packing, fill and texture angles, leaf, centre fill, ammo capsule |
| `Main/Features/BattleHud/UI/BattleHudAmmoMapper.cs` | Ammo capsule visibility, icon and place |
| `Main/Features/BattleHud/UI/BattleHudColourPalette.cs` | Colour option choices, index resolve and the three accessible ring palettes |
| `Client/Features/BattleHud/Widgets/TaomBattleHudRingWidget.cs` | Ring, rim, disk and leaf rendering |
| `Client/Features/BattleHud/UI/MissionAgentStatusBattleHudMixin.cs` | Health, horse, shield and ammo capsule values |
| `Main/Features/BattleHud/UI/CrosshairRoleLine.cs` | What the plate of the soldier at the crosshair shows, its marks and its place |
| `Client/Features/BattleHud/UI/CrosshairRolePrefab.cs`, `MissionAgentStatusBattleHudMixin.Crosshair.cs` | That plate's markup in AgentFocus and its values |
| `Main/Features/BattleHud/UI/TargetFearState.cs` | Which morale drain the plate shows for the target, and its seconds |
| `Main/Features/BattleHud/IEffectFeedAdapter.cs`, `NullEffectFeedAdapter.cs`, `Client/Features/BattleHud/EffectFeedAdapter.cs` | The feed line when the player starts an effect, and the Heartened line |
| `Main/Features/BattleHud/UI/EffectFeedText.cs` | The words of that line for each effect |
| `Client/Features/BattleHud/Widgets/TaomTroopRoleWidget.cs` | The role picture, with a hold on all role pictures |
| `Main/Features/BattleHud/UI/EffectBarModel.cs`, `Client/Features/BattleHud/UI/EffectBarRowVM.cs`, `MissionAgentStatusEffectBarMixin.cs`, `BattleHudEffectBarPrefab.cs` | The effect bar of the player |
| `Client/Features/BattleHud/UI/BattleHudNativeSuppressionPrefabs.cs` | Native bars, previews and ammo counter off, lance row moved |
| `Client/Features/CareerSystem/UI/CareerEnergyBarPrefab.cs` | The HUD markup injected into AgentStatus |
| `Client/Features/CareerSystem/UI/MissionAgentStatusCareerMixin.cs` | Career centre values |
| `Main/_Module/GUI/FactionUI/RuntimeSprites/bh_*.png` | The leaf sprig, the optional band mask, and `bh_ammo_capsule` (384 wide), `bh_ammo_quiver` and `bh_ammo_javelin` (128 square) |

## Tests

- `TAOM.Tests/Features/BattleHud/BattleHudStateMapperTests.cs`: equipment combinations, missing or
  invalid maxima, NaN, centre with and without an ability or key.
- `TAOM.Tests/Features/BattleHud/BattleHudGeometryTests.cs`: the 160 unit diameter, readable band
  thickness, band and rim spacing, packing for every equipment mix, full-circle rings, fill ratios
  (clamped, NaN empty), stone U once round by absolute angle, and the injected markup's box, margins,
  glyph and key against the geometry.
- `TAOM.Tests/Features/BattleHud/BattleHudAmmoMapperTests.cs`: the icon for every weapon class,
  visibility from native `ShowAmmoCount` and the count (0 shown, -1 hidden), no lingering icon, the
  number's place with and without an icon, and the capsule tucked under the rim for every ring count.
- `TAOM.Tests/Features/BattleHud/BattleHudAmmoMarkupTests.cs`: the capsule markup (sprites, sizes,
  order, `DoNotAcceptEvents`, native bindings and brush), that every binding resolves, that the mixin
  holds no agent or mission handle, and that the native hide patch matches the installed counter once
  and never the HUD's own (the installed-file check is `LiveInstall`).
- `TAOM.Tests/Features/BattleHud/BattleHudColourPaletteTests.cs`: choice order, index resolve with
  unknown and null indices, the exact palettes, fill against track contrast, the MCM attributes and
  hint scope, the mixin's read of a changed or replaced dropdown, and the binding from the mixin
  through the prefab to the widget, which bypasses the stone only for an accessible palette.
- `EffectBarModelTests`, `BattleHudEffectBarMarkupTests`: the rows, their bars and times, the one message for a new effect, and the
  places against the circle and the lance row.
- `CrosshairRoleLineTests`, `CrosshairRolePrefabTests`: what the plate shows, its place under the engine's lines, and its markup.
- `TargetFearStateTests`, the `TryHeldFear_*` tests in `RoleEffectStoreTests`: the drain the plate shows, its mark after a
  renewal, its seconds, the drain at the morale floor, and none for a man who runs or has a morale that is not a number.
- `EffectFeedTextTests`, the `EffectStarted_*` tests in `RoleEffectStoreTests`, `RoleEffectWiringTests`, `TroopRolesWiringTests`:
  the feed line's words, one start for each new effect and none for a renewal or a refused hit, the line only for the player's
  hits, the client adapter in the runtime, and the bound field of the kill feed.
- `FrontEndSpriteServiceTests` and `FrontEndMovieServiceTests` (Battle HUD sections): the group's
  load, hold and release, and the `MainAgentHUD` hold.

## How to verify in game

**Preconditions:** a campaign hero with a career, a horse and a shield in the inventory; a custom battle.

1. Start a field battle on foot with a sword and shield: health and shield rings, no horse ring, each
   full ring closed and a damaged one showing its track. Seen by a person only.
2. Mount: the horse ring appears between health and shield. Dismount: it goes.
3. Drop or break the shield: its ring goes.
4. Press the activation key shown in the centre: the disk turns bright and drains, then refills dim
   from the bottom and turns gold when ready.
5. Wield a bow: the capsule hangs under the circle with the quiver and the arrow count, its top
   under the gold rim; shoot down to the low count and it shows the native alert. Switch to a
   sword: the capsule goes. Wield javelins: the javelin icon; throwing axes: a number with no icon.
   Mount and dismount: the capsule follows the circle's size. No native counter shows anywhere.
   Couch a lance: the lance icon shows left of the circle and of the effect bar.
6. Custom battle: health shows, the centre is dark with no glyph or key.
7. Mounted with a shield, open Esc, Mod Options, TAOM, Accessibility, Battle HUD Colours. Pick each
   choice and return to the battle: within about half a second the three rings change to flat
   colours on a dark track, with the centre, rims, leaf and ammo capsule unchanged. Pick Default:
   the stone rings come back as in step 1.
8. The effect bar, the company marks and the crosshair plate, without a person at the keys:
   `python tools/run_command_trial.py --steps roles_show` fights one battle with the hero charging
   alone and saves six pictures ([the show step](troop-roles.md#the-thousand-soldier-steps-frame-time)).
   The step line says what he held. Whether the pictures look right is seen by a person only.
9. The feed line and the target's effects (#1746): in a custom battle, play a character of the orc, goblin or pale Uruk race.
   His race's row in `troop_roles.json` gives his melee hits Demoralised and his missiles Poison (`TroopRoleResolver.ResolveHero`
   adds the race row to a hero's traits; the row's `poison` acts only in `TroopRoleHooks.NoteMissileHit`). Hit an enemy once
   in melee: a "Demoralised" line shows in the feed beside the damage line, and under his role a Demoralised icon with its
   seconds counts down until the drain ends (#1748). Wound him with a bow or a thrown weapon: a "Poison Delivered" line, and a
   poison icon with the seconds left that goes when the poison ends. Wound him again while he is poisoned: no new "Poison
   Delivered" line. Turn off
   the game's personal damage report: no feed line. A bleed needs a `berserker` troop or the `wounds` career, which a custom
   battle does not give the player. The feed line and the look of the row are seen by a person only. Without a person,
   `python tools/run_command_trial.py --steps roles_show` reports in its step line the seconds the man in focus held a
   lasting effect and a drain (`target_effect_seconds=`, `target_drain_seconds=`), which `tools/ingame_checks/1746.toml`
   and `1748.toml` read; its look pictures show the row only when that man holds one as a picture is taken.

## Changelog

- 2026-11-08: replaces the #382 horizontal career bar and the native bars with the circular HUD (#1095).
- 2026-11-08: revised after in-game review: 160 units instead of 224, stone texture on the bands and
  career fill, each band starting next to its own icon. The ammo column and lance row moved in to suit.
- 2026-11-08: the channel icons removed; health, horse and shield are now full rings from 12 o'clock.
- 2026-11-10: the dark gaps between rings closed (bands 10.7 thick, 0.8 gap, same outer edges and
  size), and the health red made richer.
- 2026-11-10: the ammo count moved into a stone capsule under the circle, with a quiver icon for
  bows and crossbows and a javelin icon for javelins; the native counter is hidden.
- 2026-11-12: a Battle HUD Colours option under Accessibility draws the health, horse and shield
  rings in one of three flat palettes for red-green or blue-yellow colour vision. Default is unchanged.
- 2026-12-03: the effect bar of the player and the role plate at the crosshair (#1722).
- 2026-12-04: a feed line when the player's hit starts a lasting effect, and the target's effects on the crosshair plate (#1746).
- 2026-12-04: Suppressed and Demoralised on the crosshair plate (#1748).
- 2026-12-05: a "Heartened" feed line when a leader on the player's side clears bad effects from his men (#1760,
  [role-effects.md](role-effects.md#hearten-1760)).

## GitHub Issue

- **Issue:** #1095: [circular battle HUD](https://github.com/haterade22/TAOM/issues/1095)
- **Status:** Open
