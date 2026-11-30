# Seat Company Cards

## Overview

While the player's view is in the Seat of a battle, a row of cards stands along the bottom of the screen, one for each company the player
commands. A card shows how many soldiers the company has, a bar for how much of its strength is left, its morale, its role, the tier of
its main troop, the ammunition of a ranged company, a picture of its main troop, and a gold + for ten seconds after reinforcements join it.
A click selects the company, Ctrl+click adds or removes one card, Shift+click selects every card from the last plain or Ctrl-clicked card (the anchor) to the clicked one in strip order, and a double click flies the view to it. The order panel hides its own
company cards while the strip shows, so the screen holds one set. Part of the [Seat of Seeing](seat-of-seeing.md), under the MCM option
"Company cards" (default on).

## Why This Exists

- **Vanilla behavior:** the company cards sit on the side of the order panel and show only while the panel is open. They hide in
  deployment. They cannot be clicked from the Seat except through the Seat's own click relay, and they take a tall column of the screen.
- **TAOM requirement:** the Seat is a commander's view, and a commander wants the state of every company in view at all times, with the same
  one-click selection as the mouse commands (stage S8).
- **Without this feature:** the player opens the order panel to see how a company fares, and cannot see ranged ammunition or the loss
  against the starting strength at a glance.

## Architecture

### Design Challenge

- A view TAOM adds in `OnMissionBehaviorInitialize` never ticks (#970), so the strip is its own `[DefaultView]` (`CompanyCardsView`).
- The Seat's click shield already yields to any active layer that has mouse buttons in its mask and whose `HitTest()` is true
  (`SeatPanelYieldRule.LayerMayClaim`). A plain `GauntletLayer.HitTest()` is true only over a widget that accepts events, so a click on a card
  never reaches the ground and the yield rule needs no change. A drag that began in the field and crosses the strip is not claimed
  (`CompanyCardRules.Claims`), or the shield would drop in the middle of a box or line drag.
- The strip keeps its own tally of the strength baseline from the counts it reads, and does not use the engine's casualty handler.
- Soldiers who join a company and soldiers moved between companies are told apart by comparing the soldiers each read finds with the last
  read's, by reference. A transfer moves the baseline with the soldiers and is never a loss.

### Solution Approach

Pure rules in `Main/Features/SeatOfSeeing/Domain/` with no engine type (`CompanyCardRules`, `CompanyCardTally`, `CompanyCardLayout`,
`CompanyCardClickRule`, `CompanyCardTypes`). `CompanyCardsSession` (the service) takes an adapter, the Seat settings and a logger.
`CompanyCardsAdapter` holds every engine read and write. The Seat reaches the strip through `SeatPresence`: the strip writes a look-at
point (double click), the bottom reserve (the strip's height) and a pointer-over-card flag; the Seat reads them.

### Component Diagram

```
CompanyCardsView ([DefaultView], screen tick)
        |
 CompanyCardsSession ---- CompanyCardTally, CompanyCardRules, CompanyCardLayout, CompanyCardClickRule
        |         \
 ICompanyCardsAdapter   CompanyCardsVM / CompanyCardVM  -->  SeatCompanyCards.xml (layer order 31)
        |
 CompanyCardsAdapter -- CompanyCardsLayer (hit test)
        |
 SeatPresence (look-at, bottom reserve, pointer over card)  -->  SeatSession (glide), Marshal column clamp, action bar, edge scroll
```

### What the strip does each frame

- Reads the engine's facts every frame: setting on, seated, not Fords of War, no network session, not Deployment, the order interface
  present, the player's own "hide battle interface" option off. While the hide-interface key is in force the strip stays up (keeping the
  order panel's own cards hidden and the bottom reserve steady), and drops its mouse mask to nothing so hidden cards take no clicks.
- While the strip shows, reads the companies every 0.5 s (soldiers, morale, ammunition, troop kinds) and the selection every frame.
- While the setting is on in a mission that can use it but the strip does not show, it reads only the soldier counts every 2 s, so the
  strength baselines are right when the view enters the Seat late.
- While the strip shows, writes `MissionOrderVM.IsTroopListShown = false` every frame, which hides the order panel's own company cards;
  leaving, turning the setting off, a fault and the mission's end write vanilla's own expression back.

### Rules worth knowing

| Rule | Value |
|------|-------|
| Strength | alive over baseline, 0 to 1. No baseline: 1 with soldiers, else 0 |
| Baseline | in deployment, who is alive; in the first 3 s of the battle the largest count, moved by transfers; after that it rises with joiners and moves with transfers; losses never lower it |
| "+" | shows 10 mission seconds after reinforcements joined; a transfer in shows none |
| Cards | at most 8, in the order of the number keys; an emptied company that once had soldiers keeps a greyed card with a count of 0, also when a transfer emptied it after deaths (display choice: the card stays so the number keys keep their places) |
| Count | as the order panel shows it: the hero is not counted in his own company; soldiers moved to the General or Bodyguard formations and back are followed, so they never count as joiners |
| Main troop | most soldiers, then higher tier, then lower id; the tier icon is the vanilla `icon_tier_1` to `icon_tier_7` |
| Double click | a second plain click on the same card within 0.35 s real time; a Shift or Ctrl click never pairs |
| Range select | Shift+click selects the strip cards from the anchor to the clicked card, inclusive, in strip order: the adapter selects the selectable cards in the range first, then drops the rest, and keeps the current selection if none in the range is selectable (`SelectRange`). The anchor is the last plain or Ctrl-clicked card and a Shift click keeps it. No anchor on the strip: a plain click. Ctrl+click toggles one card and becomes the anchor; Ctrl wins when both keys are down. The Seat field keeps Shift for add/remove. Rule: `CompanyCardClickRule` |
| Size | nominal 110 by 150, narrowed to fit the page (gap 4, margin 24), never under 64 wide |
| Reserve | 12 below, the card, 8 above: 170 at nominal size |
| Frame | content sits 7 in from the sides, 7 from the top and 9 from the bottom; the portrait and the bars span the inner width (96 at nominal size); the portrait is 90 tall at nominal size |
| Press on a card | counts as a press over a panel (`SeatPanelYieldRule.PressOverPanel`), so it never reaches the command mouse: the shield's `IsKeyPressed` reads only its layer's mask (`InputContext.IsKeyPressed`), not whether the mouse is on another layer's widget |

### Look

The cards draw in a mission, so they use only art that is loaded there. The FactionUI runtime images of the muster and encyclopedia
screens (`ec_panel_9`, `fs_*`, `cc_*`) are not: `FrontEndSpriteService` loads them only while a front-end screen holds them, and the
battle HUD's `bh_*` group only with `MainAgentHUD`. On a card they would draw nothing.

| Part | Asset | Where it comes from |
|------|-------|---------------------|
| Card | `Order\melee_unit_troop_card_default` (TAOM's stone troop card with gold rules) | `ui_taom`, AlwaysLoad, in `TAOMSpriteData.xml` |
| Hover | the same card at 1.2 brightness, with `Order\melee_unit_troop_card_selected` faded in at 0.6 | `ui_taom` |
| Selected | `Order\melee_unit_troop_card_selected` warmed to gold under the portrait, and a 1 px gold frame (`#F0CE80`) along the inside of the rim, never across the face | `ui_taom`, `BlankWhiteSquare_9` |
| Count, morale, + | `minionpro`: cream `#EFE7D2`, gold `#D6B266`, light gold `#F0CE80`, with a black outline | `GUI/Fonts`, the font the Career and faction map brushes use |
| Strength bar | gold `#D6B266` on a dark track, 3 px | `BlankWhiteSquare_9` |
| Role icon | Native's `Order\FormationTypeIcons\*` with the `Order.Troop.Icon` styles, tinted `#E6CC8C` | Native |
| Tier, ammunition | Native's `General\TroopTierIcons\icon_tier_N`, `Order\ranged_unit_troop_card_ammo_fillbar` | Native |

The palette is the one `TaomCustomBattle.xml` and the Seat's selection box use. The brushes are in `GUI/Brushes/TAOMSeatCards.xml`. The card
art has a soft shadow around its stone body; the brush layers' `Extend` values (6, 6, 5, 13) push it outside the card, so the stone fills the
card at its nominal size. Below about 90 wide the art's lower gold rule comes up into the bottom row by a few pixels.

## Configuration

### Settings: MCM group "Seat of Seeing"

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `SeatCompanyCards` | bool | on | The strip of company cards. Read each tick, so a change applies at once: off hides the strip and gives the order panel its own cards back. |

It is `Presentation` in `CoopSettingsRelevance` (it draws from reads of this peer's own companies, and the strip never runs in a network session).
The two English rows are `taom_seat_mcm_company_cards` and `taom_seat_mcm_company_cards_hint`.

### Placement against what else sits at the bottom

The Marshal's Word column adds the strip's reserve to its bottom margin, so it stays above the cards. The battle action bar (off by default)
binds its bottom margin: the old 120 plus the reserve, refreshed with the bar, so it rises above the strip. The Seat's edge scroll stands still
while the pointer is over a card, because the cards sit just above its zone. The hero's status bars at the bottom left are not moved; at a
narrow window the strip can reach them (check in game).

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/SeatOfSeeing/Domain/CompanyCardRules.cs` | Strength, which cards, main troop, tier icon, visible and clickable, who the strip claims a click from |
| `Main/Features/SeatOfSeeing/Domain/CompanyCardTally.cs` | The baselines and the "+" timer |
| `Main/Features/SeatOfSeeing/Domain/CompanyCardLayout.cs` | Card size, frame insets, portrait size, bottom reserve |
| `Main/_Module/GUI/PreFabs/SeatOfSeeing/SeatCompanyCards.xml`, `Main/_Module/GUI/Brushes/TAOMSeatCards.xml` | The strip, the card's look |
| `Main/Features/SeatOfSeeing/Domain/CompanyCardClickRule.cs` | Single, Ctrl toggle, Shift range and double click |
| `Main/Features/SeatOfSeeing/Domain/CompanyCardTypes.cs` | Plain data records |
| `Main/Features/SeatOfSeeing/SeatPresence.cs` | Look-at mailbox, bottom reserve, pointer-over-card flag |
| `Client/Features/SeatOfSeeing/CompanyCards/CompanyCardsView.cs` | `[DefaultView]` entry point |
| `Client/Features/SeatOfSeeing/CompanyCards/CompanyCardsSession.cs` | The service |
| `Client/Features/SeatOfSeeing/CompanyCards/CompanyCardsVM.cs`, `CompanyCardVM.cs` | View models |
| `Client/Adapters/ICompanyCardsAdapter.cs`, `CompanyCardsAdapter.cs`, `CompanyCardsLayer.cs` | Every engine read and write; the layer |
| `Client/Adapters/OrderPanelAccess.cs` | The one lookup of the order panel's view model, shared with the Seat |
| `Client/Features/SeatOfSeeing/SeatFlyTo.cs`, `SeatCameraMath.LookAtFlight` | The glide to a company |
| `Main/_Module/GUI/PreFabs/SeatOfSeeing/SeatCompanyCards.xml` | The strip's movie |

## Dependencies

- `ISeatSettingsProvider` (Seat): the `CompanyCards` value.
- `SeatPresence` (Seat): whether the view is seated, whether the cursor shows; the strip's three outputs.
- `OrderController`, `Formation`, `BattleMoraleModel`, `MissionOrderVM`, `GauntletOrderUIHandler` (engine), all behind the adapter.

## Tests

- `CompanyCardRulesTests`, `CompanyCardLayoutTests`, `CompanyCardClickRuleTests`, `CompanyCardTallyTests`: the pure rules.
- `SeatLookAtTests`, `SeatSessionFlyToTests`: the look-at point, the glide, the mailbox.
- `CompanyCardsSessionTests` (with `FakeCompanyCardsAdapter`): show and hide edges, the polls, clicks, release of the vanilla cards, faults.
- `CompanyCardsWiringTests`: the prefab and the view models agree, the layer, adapter and view wiring, that every brush and sprite
  the strip names is Native or TAOM AlwaysLoad art (never a front-end runtime image), that its fonts are the module's own, and that a press on
  a card is kept from the ground.
- `SeatPanelRulesTests` (`PressOverPanel`), `SeatSettingsProviderTests`, `MarshalColumnClampPrefabTests`, `BattleActionBarVMTests`: the setting, the column margin, the bar's margin.

## How to verify in game

**Preconditions:** a custom battle, then a siege; the strings patch applied (or the keys read raw); Marshal's Word on.

1. Enter a battle and press the Seat key. Check: one card per company along the bottom; the order panel's own cards are gone, and they come
   back on leaving the Seat.
2. Let soldiers fall. Check: the counts drop and the gold bar shrinks; a reinforcement wave shows a + for about 10 seconds.
3. Look at an archer company. Check: an ammunition bar that drains; the morale number moves.
4. Click a card, then Ctrl-click another, then Shift-click a third (the cards between the last Ctrl click and it join, replacing the selection), then double-click one. Check: the selection follows (gold rim and glow, the face clear); hovering a card lights its rim; the double click flies the view to
   the company; a click on a card never sends troops to the ground under it.
5. Drag a box from the field so it ends over the strip. Check: it still selects. Hold the pointer on a card at the bottom edge. Check: the
   view does not scroll.
6. Press the hide-interface key. Check: the strip goes with the rest of the interface. Turn "Company cards" off in MCM. Check: the strip goes
   at once and the panel's cards return.
7. Open the Marshal's Word panel with a low set. Check: its column stays above the strip. Try 1280 by 720 and a UI scale of 0.8.
8. Look at the pictures of men, dwarves, orcs, trolls and mounted troops. Check: framing is acceptable (the thumbnail camera is fixed).
9. Fords of War and deployment: no strip.
10. Look at the cards against Custom Battle's muster screen. Check: stone card with gold rules, cream and gold numbers, no blank card or
    missing frame; at 1280 by 720 with 8 companies the frame still reads.

A result only a person can see says so: the picture framing and the overlap with the bottom-left bars have no log line.

## How to change the card size or the reserve

1. Edit the constants in `CompanyCardLayout`.
2. Update `CompanyCardLayoutTests`. No prefab edit: sizes come from the view model.

## Performance

Per frame: the facts (a few static reads and a cached lookup), the selection of at most 8 companies, and one reflection read of the panel's
view model. Every 0.5 s while shown (every 2 s otherwise): one pass over the soldiers of each of 8 companies, with a dictionary the size
of the player's army. Every property of a card is set only on change.

## Changelog

- 2026-11-28: first build. Hub decisions: the portrait is the game thumbnail cropped to the card's width; no strip in deployment; transfers move
  the baseline with the soldiers; an emptied company keeps a greyed card; the strip does not cover the Marshal column or the battle action bar.
- 2026-11-29: restyled after Luiz's look at build 28 ("refer to our other custom UI assets"): TAOM's stone troop card, gold selection rim and
  glow in place of the green box over the face, hover glow, minionpro text in the TAOM palette, gold strength bar. A press on a card no longer
  reaches the command mouse.

## GitHub Issue

- **Issue:** none. Luiz waived new GitHub issues for this work.
- **Status:** built, awaiting the in-game checks above.
