# Party Troop Search

## Overview

The party screen has a search box above the troop list on each side. Typing in a box hides every troop and
prisoner row on that side whose name does not hold every word typed. Case and accents do not matter ("rhun" finds
"Rhûn"), and the words can come in any order. An empty box shows every row. While the cursor is in a box, the
screen's hotkeys do not fire. Issue: #1731.

## Why This Exists

A large party fills the party screen with hundreds of rows (a test party of 16,410 men), and the player
scrolled through all of them to find one troop. The engine's inventory screen has a search box on each side;
the engine's party screen has none (`PartyVM` and `PartyCharacterVM`, v1.5.7, have no search or filter member).

## Architecture

### Design Challenge

The engine changes the row lists while the screen is open: a transfer adds a new row on the far side (or reuses
the row already there), and Transfer All, Reset and an upgrade or recruit rebuild a list (`Clear`, then `Add` for
each row). A filter applied once would miss rows that appear later.

The party screen also reads its hotkeys every frame with no test for a focused text box
(`GauntletPartyScreen.OnFrameTick`, v1.5.7 :103-258). Without a guard, the letters typed in a box fire Q (take
all troops), E (give all troops), A and D (prisoners), P and Escape (cancel) and Enter (done). The inventory screen
has the guard for its own boxes (`GauntletInventoryScreen.OnFrameTick` :45).

### Solution Approach

Two UIExtenderEx mixins and one Harmony patch, all in the Client project:

- `PartySearchRowMixin` on `PartyCharacterVM` holds one bound flag, `TaomIsSearchHidden`. Both row prefabs bind
  it to `IsHidden` on their root widget, so a hidden row takes no space. The flag is get-only, so the widget's
  own visibility changes (a dragged row is hidden while it moves) never write back into it. Each row mixin
  registers itself in a `ConditionalWeakTable`, so the screen mixin can find it without keeping the row alive.
- `PartySearchMixin` on `PartyVM` holds the bound texts `TaomLeftSearchText` and `TaomRightSearchText` and the
  placeholder `TaomSearchPlaceholderText`. Each side is one small object with its text and its troop and prisoner
  lists; a change of the text filters both lists. `PartyVM` assigns its four lists once, in its constructor
  (PartyVM.cs:1903-1906), so each side hooks `ListChanged` of its lists once and filters a row that is added or a
  list that is reset. Each opening of the screen builds a new `PartyVM`, and so a new mixin whose texts are empty;
  `OnFinalize` releases the list hooks.
- Patch192 (`GauntletPartyScreen_OnFrameTick_PartySearch_Patch`, declared by `PartySearchModule`) is a prefix on
  `GauntletPartyScreen.OnFrameTick`. While a text box of the layer has the focus, it sets the layer's
  `Input.IsKeysAllowed` to false for that frame, so every key the original reads reads as not pressed. The engine
  sets the flag again before the next frame (`ScreenLayer.ProcessEvents`, v1.5.7 :157), and the original always
  runs. Typing still works: the text box reads the global input, not the layer's. Registry:
  [harmony-patch-registry.md](../reference/harmony-patch-registry.md) `Patch192_PartySearchKeys`.
- `PartyTroopSearch` holds the match rule and the in-game check id.

A fault logs `[Swallowed] feature=PartySearch`. In a text change or a list event, the fault turns that side's
filter off and shows all its rows. After a list event it also empties the box; after a text change the box keeps
the typed text, and the next key tries the filter again. A fault in Patch192 leaves the keys on for that
frame, so the vanilla hotkeys work as before.

### What a player should know

- The search reads the name as the row shows it, without the short role code ("[BOW] ", "[INF] ") that the
  companion role option puts before the name of a hero of the player's clan (Mike, 2026-12-04). Typing "bow" does
  not find a hero by that code. A troop keeps its culture tag ("[Rhûn] "), which has the same shape, so typing
  "rhun" finds the troops of Rhûn. Regular troop rows show their role in a separate field (#1722), and the
  search does not read it.
- Transfer All and Give All move every troop of the side, the hidden rows too.
- A troop dropped into a filtered list can land out of order among the shown rows: the engine finds the drop
  place among all rows, hidden ones included (`StackLayout.GetIndexForDrop`). Nothing is lost.
- The boxes are for mouse and keyboard. They have no gamepad navigation index, because no navigation scope of the
  party screen covers them. An in-game claim checks that the screen still works with a gamepad.

## Key Files

| File | Role |
|---|---|
| `Client/Features/PartySearch/PartyTroopSearch.cs` | The match rule and the check id |
| `Client/Features/PartySearch/PartySearchMixin.cs` | The two texts, the list hooks, the filter and the check line |
| `Client/Features/PartySearch/PartySearchRowMixin.cs` | The hidden flag of one row |
| `Client/Features/PartySearch/Hooks/GauntletPartyScreen_OnFrameTick_PartySearch_Patch.cs` | Patch192: the hotkeys do not fire while a box has the focus |
| `Main/Features/PartySearch/PartySearchModule.cs` | Declares the Patch192 category at GameInit |
| `Main/_Module/GUI/PreFabs/Party/PartyScreen.xml` | The two boxes (inventory search look, `SaveLoad.Search.*` brushes); the scroll panels start below the box (`SidePanel.ScrollablePanel.MarginTop` = `SidePanel.SearchBox.MarginTop` + `SidePanel.SearchBox.Height`) |
| `Main/_Module/GUI/PreFabs/Party/PartyTroopTuple.xml`, `PartyTroopTupleLeft.xml` | `IsHidden="@TaomIsSearchHidden"` on the row root |
| `Main/_Module/ModuleData/taom_module_strings.xml` | `taom_party_search_placeholder` ("Search troops...") |

## Dependencies

UIExtenderEx (`[ViewModelMixin]`) and Harmony, both already used by the Client project.

## Tests

- `TAOM.Tests/Features/PartySearch/PartyTroopSearchTests.cs`: the match rule, accents and the companion role
  code included.
- `TAOM.Tests/Features/PartySearch/PartySearchPrefabTests.cs`: the row binding, one box on each side, the
  scroll offset rule, and the mixins' bound properties with their types and setters.
- `TAOM.Tests/Features/PartySearch/PartySearchKeysBindingTests.cs` (needs the game's IL): the engine resets
  `IsKeysAllowed` each frame before the screen's frame tick, and `OnFrameTick` reads every key through the layer.
- `TAOM.Tests/Infrastructure/TextBoxHotkeyGuardGateTests.cs`: every TAOM prefab with a text box names what stops
  its screen's hotkeys.
- `PartyTupleVanillaParityTests` leaves out the `IsHidden` binding as a TAOM edit; the prefab test pins it.
- The mixins' list handling has no unit test: it runs only on engine view models. The in-game check covers it.

## How to verify in game

**Preconditions:** a campaign with a party of many troop kinds and some prisoners; any save. No option to turn on.

1. Open the party screen. A search box shows above each troop list, with the text "Search troops...", and the
   first row is not hidden under the box. A person checks this by eye.
2. Type "axe" in the right box. Only your rows whose names hold "axe" stay, troops and prisoners. Clear the box:
   all rows come back. A person checks this by eye; the log gets the `taom.party-search.filter` pass line.
3. With the cursor in a box, type q, e, a, d and p, then press Enter and Escape. No troop moves and the screen
   stays open. Click outside the box: Q, E and Escape work again, and a Shift-click on a transfer arrow moves 5 in practice.
   A person checks this by eye.
4. With text in a box, transfer a troop from one side to the other. The moved row follows the filter of the
   side it lands on. A person checks this by eye.
5. Close and open the screen: both boxes are empty and all rows show.
6. With a gamepad, open the party screen: transfers, upgrades and closing work as before. A person checks this.

The manifest is `tools/ingame_checks/1731.toml`: one logged check (`taom.party-search.filter`) and the six
steps as a person's claims. No unattended driver opens the party screen.

## Performance

A text change walks one side's rows once, one string search per row. A row is a troop type, not a man
(`PartyVM.InitializePartyList`), so a 16,000-man party costs what its troop types cost. An added row costs one
search. Patch192 reads the focused widget once a frame while the party screen is open and allocates nothing.
Nothing runs in a battle or on a campaign tick. Not measured.

## Changelog

- 2026-12-03: first version (#1731).
- 2026-12-04: review fixes: the hotkeys do not fire while a box has the focus (Patch192), the row flag is
  get-only, a fault turns the side's filter off, one logged check, accents ignored.
- 2026-12-04: the search ignores the companion role code before a hero's name (`PartyTroopSearch.SearchedName`, the
  rule `RoleTooltipDecorator.WithoutRoleCode`).

## GitHub Issue

#1731
