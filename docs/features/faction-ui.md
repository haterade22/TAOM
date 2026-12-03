# Faction UI (Kysaro's themed front end)

## Overview

Kysaro's TAOM_FactionUI module, merged into TAOM (#704): a Middle-earth splash video, an animated main
menu with a Sauron video behind it, painted loading screens, Kysaro's skill icons, his reskins of every
character-creation screen, and his faction and hero picker, which lets a new character start as a named
lord or legend. Kysaro is TAOM's lead scener and lead UI designer; he built the module against TAOM on
Bannerlord v1.5.3 and sent it as a compiled DLL, which was decompiled and ported into TAOM's architecture.

## Why This Exists

- **Vanilla behavior:** Calradia's main menu, menu video and theme, TaleWorlds' splash and the vanilla
  loading paintings.
- **TAOM requirement:** a front end that reads as Middle-earth from the first frame.
- **Without this feature:** the module ships as a second mod beside TAOM that reaches into TAOM's
  internals by reflection and holds every one of its images in memory for the whole session.

## Architecture

### Design Challenge

Kysaro's module loaded all 262 of its runtime images at the first themed screen and kept them until the
game closed: about 337 MB of sprites plus up to 221 MB of loading screens once each had been shown
(uncompressed, measured from the PNG headers). TAOM has a history of memory-pressure crashes, so Mike
decided (2026-10-01) that the images load on demand instead. Gauntlet resolves a sprite name when a
prefab is built or a bound value is set, so an image must be registered before the screen that shows it
loads, and it can only be released once no screen draws it.

### Solution Approach

`FrontEndSpriteService` owns every runtime image. `FrontEndSpriteCatalog` sorts each by name:

| Kind | Names | Lifetime |
|---|---|---|
| Main menu (`MenuChrome`) | `mm_*`, plus the `TAOMMainMenu` brushes | while the themed main menu holds it |
| Screen chrome (`Chrome`) | every other name: `cb_*`, `cc_*`, `co_*`, `cs_*`, `ec_*` and the remaining `fs_*` (`fs_minimap_big` included), in one name list for each screen family (`FrontEndSpriteCatalog.SpritesForGroup`), plus that family's brush files | while a screen of the family holds it, then five more minutes |
| Faction art (`Art`) | `fs_portrait_*` (the hero cards), `fs_emblem_*`, `fs_territory_*`, `fs_bg_*` (no `fs_reveal_*` files ship) | loaded one image at a time as the faction screen shows it; held with the faction screen |
| Resident | `ld_*`, the `TAOMLoading` brushes and the three bitmap fonts | the process: the loading window is built once, and the engine cannot remove a font |
| Skill icons | `gui_skills_icon_*`, registered under vanilla's names from `sprite_overrides.json` | the process |

Each themed movie holds the image groups it draws (`FrontEndImageGroups`): the main menu its own, every
character-creation stage the shared frame, the faction screen its frame plus its art, and each campaign,
battle and popup screen its own family. A group is released 300 seconds after nothing holds it, so a
screen that the player opens again soon reads no file; the faction art goes after one second. Loading
screens are held one at a time, each new one releasing the one before 60 ticks later. Each group's load
and release writes a `[FactionUI] front-end images loaded:` or `released:` line with its image count and its
size, and `[FactionUI] front-end acquire: N ms, brush files included` gives the whole time of one opening; faction art joins its group one image at a time without a line of
its own, and loading paintings are not logged.

**One group for each screen family (#1093).** Until 2026-12 every chrome image was one group, which the map
bar held for the whole campaign: 170 images, 129.7 MiB uncompressed, 26 of which nothing draws.

- The lists overlap. `FrontEndSpriteService` has one table of loaded images;
  a group has only the names it uses. An image loads once and goes when the last group that has it goes.
- **The map bar also holds the encyclopedia and the character page** (101 images, 64 MiB together with the bar).
  Their images load behind the campaign's loading window, so the first opening of either screen on the map
  reads no file. A map bar that held only its own 33 images (6.4 MiB) would move a read of up to 51 files to the
  moment the player presses the key.
- The misty valley (`fs_bg_default`) is faction art by name and also in the character page's list.
- A new image needs its name in the list of every screen that draws it. `FrontEndMovieSpriteCoverageTests` reads
  the shipped prefabs and brushes and fails when a movie draws an image or a brush file that its groups do
  not have, or when a prefab draws one and no movie holds it.

**Emblems.** The top strip draws `fs_emblem_<faction key>` and falls back to `fs_emblem_default` (a
star) when that file is missing. Each emblem is one flat colour on alpha: cream `#ECE4CE` for the free
peoples, gold `#D6BA70` for neutral factions, red `#CE5E52` for evil ones. The Lindon, Arthedain,
Cardolan, Rhudaur and Ered Luin emblems are generated from the sigil of each kingdom's `banner_key`
by `python tools/make_faction_emblems.py --apply` (`--check` gates them); the other emblems are drawn by hand.

Release needs no patch. A screen's layer releases its movies through `GauntletLayer.OnFinalize` ->
`ClearContext` -> `movie.Release()`, never through the public `ReleaseMovie`, so the first build's
`ReleaseMovie` prefix never saw a themed screen close and freed nothing. `FrontEndMovieService` records
which movie object holds which groups; `FactionUITicker` asks each one whether it is released once per
tick, and the sprite service frees a group's textures with the engine's own UI-texture release
(`Texture.ReleaseImmediately`). When the engine rebuilds its sprite, font and brush tables (only when the
native side loads a module at runtime), a postfix on `UIResourceManager.Refresh` puts every loaded image,
font and brush back before the open screens are rebuilt.

`FrontEndMovieService` swaps a vanilla movie for a themed one when both the movie name and the view-model
type match: the main menu, the version line, the loading window, the face generator, the backstory,
review, banner, clan-naming and options stages, and the faction screen. The face generator and banner
editor are themed only inside character creation, so the barber and the campaign banner editor stay
vanilla. A themed prefab missing from the install keeps the vanilla screen with one warning, and a
themed movie that throws while building falls back to vanilla's and is not tried again until restart.
BannerlordCoop's `RobustnessPatches` swallows that exception inside the engine's private
`GauntletMovie.LoadMovie`, so in a Coop session the layer returns a half-built movie. A second patch on that
method marks each movie while it builds; Harmony skips its postfix whenever the build throws, so the mark
stays. For a swap with a vanilla movie, the load patch's postfix then takes the half-built movie off the
layer and throws, and its finalizer falls back as before (#1545; both Harmony facts:
`HarmonyPatchSemanticsTests`). A swap that keeps its own name, with no vanilla movie (`CareerScreen`, `MainAgentHUD`, `TAOMFactionScreen`,
`TaomCustomBattle`), keeps the
half-built screen in a Coop session, as before. The themed Camp icon, like the army panel, stays vanilla
when the themed map bar is missing or failed to build.

**The campaign map bar under co-op.** The themed `TAOMMapBar`, the themed Camp icon beside its clock
(`TAOMFieldCampOverlay`) and the themed army panel cut at its stats plate (`TAOMArmyOverlay`,
[campaign-army-panel.md](campaign-army-panel.md)) swap together, and since v2.0.42 they swap under co-op too.
`GauntletLayerLoadMoviePatch` keeps vanilla's for all three only when `ThemedMapBarCoopPolicy.KeepsNativeMapBar`
is true: `ICoopSessionProvider.ShouldDeferToHost` and no session TAOM can see (`!IsSessionActive`). That is the
reading under a co-op mod whose roles TAOM cannot probe (BannerlordTogether), whose own extensions to vanilla's MapBar
prefab would not reach the themed one, and after a failed Coop role bind (as for the camp button, [field-camp.md](field-camp.md)
"Co-op"). A BannerlordCoop client, its server process and solo play with the Coop
module enabled all get the themed bar. Until v2.0.42 the swap was skipped whenever a co-op module was merely
loaded (`CoopPresence.IsActive`), because the themed clock's fast-forward buttons bind `TimeAccelerationMixin`,
which the co-op UI registration dropped. The mixin is now registered under co-op and only forwards vanilla's time
change on a deferring peer, and the themed Extra Fast Forward hides there
([time-acceleration.md](time-acceleration.md), "Under co-op"). BannerlordCoop patches the map bar's view models,
not its prefab, so nothing of Coop's is lost by the swap. Pinned by `ThemedMapBarCoopPolicyTests` and
`CoopPresenceReadGateTests`.

### Character creation

- **Faction screen.** `FactionScreenLauncher` plugs into FactionMap's culture stage through
  `ICultureStageMovieOverride` and loads `TAOMFactionScreen` on TAOM's own `FactionSelectionVM` (Kysaro's
  module set a private static and called TAOM's methods by reflection). Confirming a faction selects its
  region and confirms its culture through the faction map's own path. Any failure returns null and the
  faction map shows instead. In a character creation where the screen is shown it takes the place of
  Player Switcher's panel (Mike, 2026-10-01: Kysaro's design): `SetPickerHidden(true)` keeps the panel
  off the face generator until the screen declines or the game ends, while Player Switcher's handover
  still runs for a hero taken over on the screen. Quitting to the main menu from the screen pops the
  character-creation state without closing the culture stage, so `SubModule.OnGameEnd` calls
  `ResetForGameEnd`, which lets go of the screen and the pick and shows the panel again.
- **The 3D character (Luiz, 2026-11-24).** The centre of the screen is always the 3D viewport, for
  every faction: it shows the faction's character (`faction_characters.json`, else its elite infantry
  troop) and slides in on each change (`FactionScreenWidgets.OnCharacterShown`, Kysaro's portrait slide).
  Clicking a hero card or a Leader, Lord or Wanderer entry swaps it to that character, drawn from the
  resolved pick (`FactionPickService.Display`): the same body, race and battle gear the face generator and
  the player then get, no mount. The faction's race and weapon tweaks (`faction_viewport.json`) frame its
  own character, also when that character is picked (Sauron's card on Mordor). A Ringwraith or Sauron
  anywhere else is drawn at human scale (`FactionRoster.ShownRace`), since those bodies overflow the frame;
  only the picture changes, the pick keeps its race. The small painted cards stay as the buttons. Kysaro's large painted
  faction portraits (`fs_portrait_<faction>`) and hero reveal pictures (`fs_reveal_*`) are no longer
  drawn, and their 54 files (about 76 MB) are removed from `RuntimeSprites`. The copies are in
  `E:/TAOM-Backups/faction-art-2026-11-24` on the desktop, with SHA-256 lists.
- **Taking over a hero.** Mike, 2026-10-01: "When I pick an existing character like Thranduil from the
  UI, it should skip the character creation all of the way until the career picker, user picks the
  career and it starts the game." `FactionPickService` decides each pick. A card or list entry whose
  character is a living hero with a clan, whom Player Switcher's rules would hand over
  (`IHeroPickerService.FindTakeover`: the hero's own culture, no child or notable, Sauron and the Nine only
  with "Allow Sauron and the Nazgul" (on by default since #1067), Player Switcher on) and whose handover would not refuse (the player
  clan can be moved, the creation clan holds no other lord, the hero is switchable), becomes Player
  Switcher's selection. The hero may be of another culture than the screen (#1067): `FindTakeover`
  asks the adapter for the hero's own culture and uses the screen's only when that lookup finds none.
  When the culture stage completes, the 1060 handler's `OnStageCompleted` hands
  the stage list to `FactionPickService`, which takes the face generator, banner, clan name, review and
  options stages out (through `CharacterCreationStagesAdapter`, the engine's public stage calls only)
  and shows the hero's look. `NextStage` runs the handlers before it opens the stage at its new index
  (pinned from the engine's IL), so the narrative stage opens next; Player Switcher's Patch78 walks the
  backstory to the career choice, and after the career its handover at 1100 makes the player that hero,
  with their clan, fiefs, kingdom, gear, skills and own treasury (not vanilla's 1,000 gold: Player
  Switcher's `TakeoverTreasuryService`). Unlike Player Switcher's own list, any clan member can
  be taken over (the handover makes them the clan's leader, and the ruler when that clan rules, as for a
  ruler's child there). The FACTION button, or Previous back through the six auto-answered backstory
  menus, returns to the faction screen, which drops the takeover; the next confirm that is not one puts
  every stage back in vanilla's order (the engine only appends, so every stage after the culture stage
  that is still in the list is taken out and all six are re-appended in order). Only vanilla's seven stages, with the culture stage first, are changed: on any other
  list the hero is taken over through every stage. Campaign options keep a new campaign's defaults
  (every difficulty at its easiest, Iron Man off, the life and death cycle on, as an untouched options
  screen leaves them); Iron Man and, with the Birth and Aging Options module, the life and death cycle
  can no longer be set, the rest can in the campaign's options. On the named cards, Bolg (Misty Mountains
  culture on the Gundabad screen) is taken over across culture (#1067; he was copied before, Mike
  2026-10-02, and Mike changed that on 2026-10-30). Haldir was the second such case, as a Mirkwood
  lord on the Lothlorien screen; on 2026-11-12 he became a Lothlorien lord (`lord_M3_3`, culture
  `lothlorien`, clan `clan_lothlorien_3`, id kept), so his takeover is no longer across culture.
  Bolg's career comes from the menu of the screen's culture and is stored under the hero's
  id, which holds no culture, so it carries over. A later career switch is judged against the hero's own
  culture (`CareerRegistry.IsEligible`), so once Bolg leaves a Gundabad career he cannot pick one
  again; Haldir can pick a Lothlorien career again. The Nazgûl card is `lord_1_155`, a member of the Witch-king's clan: taking him over makes him
  that clan's leader (Player Switcher's #550 rule), so the Witch-king stays on as a member of the
  player's clan and his gold moves to the player (Mike, 2026-10-30: keep it).
- **Adopting a clanless card hero (#1067).** Aragorn and Gimli have no clan. A named card whose hero is a
  clanless wanderer is adopted: `FindTakeover` returns a row with `HasClan` false (it does not ask for
  "Include Wanderers", which only fills the browse list) and Player Switcher plans
  `AdoptIntoPlayerClan`. The player still names the clan and designs the banner, so only the face
  generator, review and options stages are taken out. `StartupClanIsDisposable` is not asked, because an
  adoption keeps the creation clan. If the player returns to the faction screen and picks the other kind
  (takeover, then adoption, or the reverse), `FactionPickService` puts the stages back in vanilla's order
  and then takes out the new set.
- **Copied picks.** `FactionPresetService` keeps Kysaro's outcome (Mike, 2026-10-01) for every pick
  that is not taken over: a lord ends up on the player with name, body, race, gear and skills; a named
  card, a legend or a wanderer without the name. Mike's Option A sets when: the look and gear are
  copied when the face generator is built (its
  constructor prefix also dresses the model in the pick's gear), and the name and skills only from the
  finalize handler at priority 1060, after TAOM's 1050, where the look is copied again over the stages
  since. Backing out to "Custom Character" or another faction puts back the look the character had
  before the first pick, and nothing else was written. TAOM's culture race filter (Patch9) leaves the
  face generator's race alone while a pick is active. The pick is dropped when a character creation
  starts and once it has been applied, so a second campaign in one process starts clean.
- **Legends.** Eight picker-only characters in `characters/faction_ui_picker_characters.xml`
  (`taom_fui_gandalf`, `_isildur`, `_brand`, `_bard`, `_tauriel`, `_thorin`, `_azog`, `_gilgalad`):
  `is_hero="false"`, occupation `NotAssigned`, hidden from the encyclopedia, never spawned, each with an
  18-skill sheet and its own kit. Saruman (`lord_I1_0`), Bolg (`lord_MM6_5`) and the Nazgul card
  (`lord_1_155`) point at existing lords.
- **Roster.** `FactionRoster` makes every choice about characters on the screen (which troop the 3D
  viewport shows, the alive lords and the ruler of the faction's kingdom, the culture's wanderers, when
  the Leader tab shows, which faction a minimap click lands on) over `IFactionRosterAdapter`.
- **Camera.** `FaceGenCameraService` knows which themed screen owns the camera: the face generator sets
  it in its constructor prefix (it sets up its camera before its movie loads), the other three from
  their movie load (they load the movie first). The `InitCamera` patch moves the camera and widens the
  field of view by that screen's offsets.
- **Widgets.** Gauntlet builds widgets with only a `UIContext`, so the custom ones
  (`UI/Widgets/`) read services from `FactionUIWidgetContext`, set once at load. Fixed labels use
  `FrontEndTextWidget LocalizedText="{=key}English"`, which resolves through `TextObject`; the slider
  filter compares against vanilla's own localized label; the backstory skill icons are keyed on the
  option's localized text and rebuilt when the language changes. Kysaro matched English strings in all
  three places. The backstory Random button picks an option and presses Next once per click.

The patches are Patch95_FactionUI ([registry](../reference/harmony-patch-registry.md)), eleven classes: nine
permanent ones and a temporary face-generator diagnostic (`FaceGenFirstOpenDiagnosticPatch` and its nested
`TickWatch`, which still ships although the fix for the empty first open has landed; the count drops to nine when it goes). One of the nine, `BodyGeneratorViewOnTickPatch`, asks native
every tick for the resources of each face generator model still loading, because vanilla asks once and a lost
request leaves the model hidden. They are applied in `OnSubModuleLoad` because the splash, the main menu and the loading window all appear before
any campaign. Two of Kysaro's per-frame patches are gone: the loading window gets its fonts, stone bars
and brushes registered before its movie is built (so its prefab names them directly), and the
menu-music silence is lifted from `FactionUITicker` when the player leaves the main menu and the
game-loading screen (Custom Battle setup also has `IsMusicMenuState`, so the check names the two
states), not from a prefix on `MBMusicManager.Update`.

**Not ported:**

| Kysaro's piece | Why |
|---|---|
| `LoadingQuote_Patch` (a quote on the loading-screen footer) | off in his shipped `mainmenu.json` (`"loading_quotes": false`, "user asked to remove the quotes") |
| `FaceGenScene_Patch` (neutral lights, fog and a backdrop image in the face generator scene) | off in his shipped `facegen_scene.json` (`"enabled": false`) |
| `FaceGenSceneSwap_Patch` (his `character_menu_new` scene) | the scene's prop `kys_mordor_castle_prop_01` and material `t_mordor_tileable_black_iron` are in no installed package; asked of Kysaro |
| The `TAOM.CharacterDisplay` overlay suppressor | no such module in TAOM or its install; asked of Kysaro |
| `DeactivateMenuMode` prefix | vanilla already does what it did (see the registry) |
| `faction_text_overrides.json` | patched TAOM's faction text by array index; the vanilla culture names it covered were fixed in `factionmap/factions.json` itself |

### Component Diagram

```
Main/_Module/GUI/FactionUI/{RuntimeSprites,LoadingScreens,RuntimeFonts}   Main/_Module/Videos/FactionUI/
        |                                                                  |
FrontEndSpriteService (image groups)  <-  FrontEndMovieService (which movie)   MenuMediaService (video, splash, music)
        |                                         |                                  |
IFrontEndResourceAdapter (sprite table,     Hooks/GauntletLayerLoadMoviePatch  Hooks/VideoPlayerViewPlayVideoPatch,
 textures, brushes, fonts)                  Hooks/UIResourceManagerRefreshPatch     VideoPlaybackState*, MBMusicManager*
        |                                         |
LoadingImageService (one loading picture)   FactionUITicker (release, music, effects; SubModule.OnApplicationTick)
        ^
Hooks/LoadingWindowViewModelLoadingImageNamePatch

SpriteSheetHolds (baked sheets on demand, #1712)  <-  Client Hooks/Patch189_*, the battle HUD's career sigil

ICultureStageMovieOverride -> FactionScreenLauncher -> FactionScreenVM -> FactionRoster, FactionPresetService
                                                                               |              |
                                                                 IFactionRosterAdapter   IPresetAppearanceAdapter
```

## Configuration

### MCM: "Menus & Loading Screens"

| Setting | Default | Effect |
|---|---|---|
| Themed Main Menu | on | Kysaro's main menu; the next time the menu opens |
| Hide Game Version | on | hides the version line on the main menu (the TAOM log still records it); after a restart, because the game builds that line once |
| Main Menu Video | on | the Sauron video behind the main menu; the next time the menu opens |
| Mute Menu Music Under The Video | on | keeps the vanilla theme off the main menu while the video plays (needs Main Menu Video), and off the new-game loading screen after it (2026-11-24: the theme used to start there and play through a long shader load); vanilla's music returns at the next state that calls for it |
| Themed Loading Screens | on | Kysaro's paintings, never the same twice in a row; from the next loading screen. Off shows the baked pictures, whose sheet loads then (#1712) |
| Themed Skill Icons | on | on applies at the next main menu; off applies after a restart |

The splash and the loading window's frame are not settings: both appear before MCM has loaded the
player's choices.

### MCM: "Menus & Loading Screens / Character Creation"

All on by default; each applies the next time its screen opens. Each tooltip says so.

| Setting | Off means |
|---|---|
| Themed Faction & Hero Picker | TAOM's faction map, and Player Switcher stays available |
| Themed Face Generator | vanilla face generator (no camera offsets; a pick still dresses the model) |
| Themed Backstory Screens, Review Screen, Banner Editor, Clan Naming Screen, Options Screen | that stage's vanilla screen |

### Config files: `Main/_Module/ModuleData/FactionUI/`

Every file is read once per launch (restart after editing), keys starting with `_` are notes, and a bad
entry is skipped with a `[FactionUI]` warning, then one summary warning, while the rest load.

| File | Holds |
|---|---|
| `sprite_overrides.json` | each skill-icon image (`gui_skills_icon_*`) and the vanilla sprite it replaces; read when the main menu opens |
| `facegen_camera.json` | per screen (`FaceGen`, `Narrative`, `Review`, `Options`): `x_offset`, `distance_offset`, `fov_offset`, each range-checked |
| `faction_characters.json` | faction key to the character the 3D viewport shows (any character id, a lord or a troop); missing means the culture's elite infantry troop, picked by `FactionRoster.EliteInfantry` by tier, then level, then the lowest id. A new troop that ties the current top foot troop and sorts before it takes the viewport without anyone upgrading anything, so give the culture a line then (Arthedain, 2026-11-06: the Evendim Warden would have replaced the King's Guard; `FactionCharactersJson_ArthedainKey_PinsTheKingsGuard`) |
| `faction_kingdoms.json` | faction key to the kingdom whose ruler and lords the browse lists show |
| `faction_map_pos.json` | faction key to its minimap pin, `[x, y]` in 0 to 1 (Kysaro placed all 20 in game) |
| `faction_viewport.json` | faction key to a viewport offset, or an object of `offset`, `hide_weapons` and `race` |

The four realms made playable after Kysaro's pass (`kingdom_of_arthedain`, `kingdom_of_cardolan`,
`kingdom_of_rhudaur` and Ered Luin's `kingdom_of_ered_duin`, a key kept from the old placeholder card) have a
`faction_kingdoms.json` row only: their viewport shows the elite infantry troop, and their pin falls back to the
region's `capital_pos` in `regions.json` (`FactionScreenCatalog`). Of the four, only Arthedain is listed today;
the other three are parked.

A key naming no playable faction is reported once per process. `FactionUIConfigIdsTests` pins every
faction key to any faction in `factions.json` (so a misspelt key fails, but a row for a faction that is
never playable passes and only logs), and every character id in these files against the shipped data. The [parked realms](faction-map.md#parked-realms) keep their rows, so the first
faction screen of a launch logs that warning for `faction_characters.json`, `faction_kingdoms.json` and
`faction_map_pos.json`.

## Key Files

| File | Purpose |
|---|---|
| `Main/Features/FactionUI/Resources/FrontEndSpriteService.cs` | Image lifetime: groups, holds, deferred release, the refresh re-registration |
| `Main/Features/FactionUI/Resources/FrontEndSpriteCatalog.cs` | Name to kind, `.nine` border parsing |
| `Main/Features/FactionUI/Menus/FrontEndMovieService.cs` | The movie swap table and which movie holds which groups |
| `Main/Features/FactionUI/Menus/MenuMediaService.cs` | Menu video, splash, the menu-music latch |
| `Main/Features/FactionUI/Menus/LoadingImageService.cs` | Loading picture rotation |
| `Main/Features/FactionUI/UI/MainMenuWidgets.cs`, `ShimmerSweep.cs` | Title shimmer; the featured new-game entry, found by `MainMenuCustomizerService.NewGameName` |
| `Main/Features/FactionUI/FactionUITicker.cs` | Once-per-frame work, from `SubModule.OnApplicationTick` |
| `Main/Features/FactionUI/FactionUISettingsProvider.cs` | The thirteen MCM toggles, mapped by name |
| `Main/Features/FactionUI/FactionScreen/` | Launcher, catalog, roster, art table, the four tuning files |
| `Main/Features/FactionUI/Presets/` | What a pick does (take over or copy) and when; the priority 1060 handler |
| `Main/Features/FactionUI/CharacterCreation/` | Camera offsets, backstory skill icons |
| `Main/Features/FactionUI/UI/` | Live effects, the faction screen's view models, custom widgets |
| `Main/Features/FactionUI/Hooks/` | Patch95_FactionUI entry points |
| `Main/Features/FactionUI/SpriteSheetsModule.cs`, `Resources/SpriteSheetHolds.cs`, `Client/Features/FactionUI/Hooks/Patch189_*.cs` | The baked loading pictures and banner icons, loaded for the screens that show them ([gui-sprite-system.md](gui-sprite-system.md) "Sheets on demand") |
| `Main/Features/FactionMap/Hooks/ICultureStageMovieOverride.cs` | The culture stage seam the faction screen plugs into |
| `Main/Adapters/FrontEndResourceAdapter.cs`, `FrontEndStateAdapter.cs`, `MenuMusicAdapter.cs` | Sprite table, textures, fonts, prefab lookup; game state and movie release; music mode |
| `Main/Adapters/PresetAppearanceAdapter.cs`, `FactionRosterAdapter.cs`, `TextLocalizerAdapter.cs` | Copying a pick onto the player; heroes, troops and wanderers; the active language |
| `Main/Adapters/CharacterCreationStagesAdapter.cs` | The stage list by kind: count, index, take a stage out, append it back |
| `Main/_Module/GUI/PreFabs/FactionUI/` | Kysaro's 23 prefabs |
| `Main/_Module/GUI/Brushes/TAOM{MainMenu,Loading,CharCreation,FactionScreen}.xml` | Kysaro's brushes |
| `Main/_Module/ModuleData/characters/faction_ui_picker_characters.xml` | The eight picker-only legends |

## Dependencies

- `IPathService` (Core): the module root and ModuleData paths.
- `TaomSettings` (MCM), read through `FactionUISettingsProvider`.
- FactionMap: the culture stage, `FactionSelectionVM`, `IFactionSelectionService`.
- Player Switcher: `IPlayerSwitchPolicyProvider.SetPickerHidden` while the faction screen is shown; for
  a takeover, `IHeroPickerService.FindTakeover`, its session writer, `IPlayerIdentityAdapter`'s refusals,
  Patch78's career fast path and the 1100 handover. `FactionPickService` takes the hero picker lazily:
  only a takeover needs it, and its adapter takes the registry UncapturableHeroes registers, so building
  the launcher for a plain pick does not build that graph.
- CharacterCreation: the picks are applied after its finalize (1050); its race filter (Patch9) skips a
  face generator showing a pick.

## Data changes made with the port

Kysaro's data asks (`TAOM_special_character_requests.md`), as decided on 2026-10-01:

- Own gear sets for Elrond, Arwen, Haldir, Celeborn and Lurtz, who were dressed from shared faction
  templates; Aragorn now wears Faramir's kit without the helm, keeping his own sword.
- Kysaro's hair and beard tags for eight lords are not applied. A hero's face comes from the fixed key
  in his body properties (`Hero.Deserialize`, `CharacterObject.GetBodyProperties` for a hero), and the
  engine reads hair and beard tags only for characters without one, so tags cannot change a lord's
  look. A one-lord trial on Denethor II was added and then reverted for that reason. If a lord looks
  bald, the hair index inside his key is the cause, which is a face-key edit.
- The Mouth of Sauron keeps TAOM's helm (Mike).
- Eomer (`lord_4_3_1`) was defined in both `lords.xslt` and `characters/lords.xml`. #648 folded the row
  into the template, so the two kits can no longer union.

## Tests

- `TAOM.Tests/Features/FactionUI/FrontEndSpriteServiceTests.cs`: group holds and delayed releases, art,
  resident assets, skill icons, loading pictures, re-registration after the engine rebuilds its tables.
- `SpriteSheetHoldsTests.cs`, `SpriteSheetEngineTests.cs`, `SpriteSheetWiringTests.cs`, `CareerSigilSheetHoldTests.cs`: baked sheets on demand (#1712): the holders, the
  engine's own sprite classes over the shipped manifest, the HUD sigil decision, and who may draw from the two categories.
- `FrontEndMovieSpriteCoverageTests.cs`: every image and brush file that a themed movie's prefab tree can show is in
  its groups, read from the shipped files.
- `FrontEndMovieServiceTests.cs` (swap table, holds per movie object, missing prefabs, the screens that load
  nothing while the map bar lives),
  `FrontEndSpriteCatalogTests.cs`, `MenuMediaServiceTests.cs`, `LoadingImageServiceTests.cs`,
  `ShimmerSweepTests.cs`, `FrameTimeTests.cs` (a NaN frame time never moves an effect).
- `FactionPresetServiceTests.cs`: Option A (look at the face generator, identity at finalize), the
  restore on un-pick, the second campaign, Custom Character, a look shown without the face generator;
  `FactionPresetHandlerPriorityTests.cs`: 1050 < 1060 < 1100.
- `FactionPickServiceTests.cs`: which picks are taken over, each refusal (and a throw) falling back to a
  copy, dropping Player Switcher's selection but leaving it for the 1100 handover at finalize, a takeover
  copying nothing at the end, and the stage plan on a fake list that removes and appends as the engine
  does: the skip, the restore in vanilla's order, a second confirm, StoryMode's five stages, another
  mod's stage (added or in place of one), the culture stage not first, a stage the engine does not take
  back, and a new creation after a short one.
- `FactionScreenLauncherTests.cs` (Player Switcher's panel, a missing prefab, the game-end reset, a
  dropped takeover), `FactionRosterTests.cs`,
  `FactionScreenCatalogTests.cs`, `FactionScreenConfigProviderTests.cs` and `FaceGenCameraServiceTests.cs`
  (one test per validation rule), `NarrativeThemeIconMapTests.cs`, `FactionUIConfigIdsTests.cs`.
- `FactionScreenPrefabBindingTests.cs`: every binding in `TAOMFactionScreen.xml` resolves on the view
  model it binds against, and every bound view-model property is bound there.
- `FactionUIPrefabLocalizationTests.cs`: `LocalizedText` only on the two widgets that resolve it, and every
  key registered with the same English.
- `FactionUISettingsProviderTests.cs`: each MCM toggle reaches its own setting and no other.
- `FactionUIWiringTests.cs`: the feature registers every adapter its services take, every service
  SubModule resolves builds from it, the culture-stage seam and the game-end reset share one launcher,
  `IoC.cs` registers Player Switcher and the faction UI before FactionMap, and the launcher resolves
  before the uncapturable registry exists.
- `FactionUIBindingTests.cs`: every Patch95 target and its parameter names against the installed engine,
  the reflected members, the `MusicMode` values, the category on all eleven classes, SubModule's
  registration, vanilla's stage order as the takeover restores it and `NextStage` running the handlers
  before it opens the next stage (both read from the engine's IL), and Patch77 checking the hidden panel
  before it clears the selection. `ReflectionSiteBindingTests` carries the four reflected members as gate rows.
- Outside the folder: `CultureStageViewFinalizeHookTests.cs` (FactionMap), the hidden-panel tests in
  `PlayerSwitchPolicyProviderTests.cs`, the `FindTakeover` tests in `HeroPickerServiceTests.cs`.

## How to add a loading screen

1. Drop a PNG (1920x1080 is enough; 3840x2160 costs 31.6 MB while shown) into
   `Main/_Module/GUI/FactionUI/LoadingScreens/`.
2. No code change: the folder is listed the first time a loading screen opens.

The first screen at launch and the spinning ring in the corner are not these paintings: the native
loading view draws them below and above Kysaro's window. See
[native-loading-screen.md](native-loading-screen.md).

## Performance

In the campaign the resident group stays loaded (the fonts, three 2048x2048 sheets, 48 MB; the
loading-window frame; the skill icons), plus the loading painting shown last, which stays until the next
loading screen replaces it (up to 31.6 MB for a 3840x2160 painting; six of the ten are that size).
On the campaign map the bar holds 101 more images (64 MiB, its own, the encyclopedia's and the character page's).
Every other group goes five minutes after its last screen closes, the faction art after one second, a loading
painting 60 ticks after the next one shows; each writes a `[FactionUI] front-end images released` line.

**Baked sheets (#1712).** The two sheets of loading pictures (85 MB each, by the sizes in the issue) and the two of banner icons (64 and
16 MB) were in memory from the start of the game to its end, 250 MB. By reading, not measured in game:

| When | In memory now | Saved |
|---|---|---|
| Menu, campaign map, Custom Battle, themed loading screens on (the default) | none | 250 MB |
| A campaign mission with the battle HUD, hero with a career | the icon sheet of his sigil: 64 MB, or 16 MB for the careers whose sigil is on sheet 2 | 186 or 234 MB |
| A banner editor open | both icon sheets | 170 MB |
| Themed loading screens off, from the first loading screen on | also the sheet of the picture shown last, kept until the next picture | 85 MB less than the rows above |

The price is a load from the disk when a holder comes: the sigil's sheet at the start of each battle, both icon sheets when an editor
opens. It runs on the main thread (`PreloadTexture(true)`), behind the loading screen for the HUD; for the campaign's banner editor, the screen before it stands still while it loads. The
`[FactionUI] sprite sheets of` line gives the time; no run has measured it yet.

## Status and owed work

Every stage is ported. Mike deployed the first build on 2026-10-01 ("it looks fantastic"). A nine-lens
`/deep-review` plus a deploy audit followed, then a convergence pass (PASS, nine LOW fixed) and a Codex
pass (PASS, two P2: one bounded, one documented below); all their fixes are built and unit-tested but
**not yet deployed**. The new strings were translated into all twelve languages by the same day's
translation run (AI first drafts, like every TAOM language). The port went out in `0bd6abf3`. The
takeover follow-up (Mike, 2026-10-01) was reviewed by a six-lens `/deep-review` with its fixes
applied, and Mike's first takeover in game (Boromir, 2026-10-02) went from the faction screen to the
career page and into the game. Owed:

- **In game (Mike):** the checklist below, on the fixed build; of steps 6 to 8, only Boromir's takeover
  reaching the career page and the game has been seen.
- **Issue #704 (on Mike's word):** its body still records the first decision ("the pick copies name,
  body, race, gear and skills; the picker replaces Player Switcher"); a comment recording the takeover
  is drafted for posting.
- **Kysaro:** whether the finalize copy should overwrite the name typed on the review screen and the
  player's face edits; what `TAOM.CharacterDisplay` is; the source code; the Ringbearer font licence;
  the mesh `kys_mordor_castle_prop_01` and material `t_mordor_tileable_black_iron` for his replacement
  `character_menu_new` scene; the `cc_section` image (two brushes draw `cc_card` instead). Before he
  tests TAOM, his own TAOM_FactionUI module must be removed: both patch the same targets.

### Known limitations

- **A runtime module load on the main menu.** The engine rebuilds every open movie under its old
  identifier when a module loads at runtime, which it allows only while the main menu is active. The
  main menu's title shimmer and its featured new-game entry then keep pointing at the replaced widgets,
  so they stop until the menu next opens. It cannot happen on the faction screen or the face generator.
- **A themed prefab that throws while building.** The vanilla screen is shown instead, and that themed
  screen is not tried again until the game restarts: the engine keeps a movie that failed to build
  referenced by its resource factories, with no way for TAOM to release it, so at most one is retained
  per broken prefab.
- **After a Custom Battle round trip** the vanilla theme fades out on the main menu before the
  silence takes over, rather than starting silent (step 13).
- **During a takeover the career menu's button still reads "Next"**, though it now starts the game
  (only the options stage relabels it), and **the CHARACTER button on the backstory ribbon does
  nothing**: it jumps to stage 1, which is the backstory stage itself once the face generator is out.
- **Previous from the career menu walks back through six backstory menus that show the character from
  before the pick**, not the hero: vanilla refreshes those menus' figures only when the face generator
  stage completes (`FaceGenUpdated`), which a takeover skips. The career menu itself shows the hero.
- **A takeover the handover still refuses at the end** (it throws; the checks it can predict are made at
  the pick) leaves the created character with the hero's look, the name set on the faction screen, the
  culture's generated clan name and the default banner, since those stages were skipped; Player
  Switcher says so on screen ("You could not take the place of ...").
- **The last loading painting** (or, with Themed Loading Screens off, the sheet of the last baked loading picture) stays in memory until the next picture (see Performance).
- **Run-time textures with one file name in two folders: unexplained observation, TAOM not affected today.**
  `FrontEndResourceAdapter.LoadTexture` (line 80-86 in the v1.5.7 tree) calls `Texture.LoadTextureFromPath(fileName,
  directory)`. yotthani reports that the engine "knows a texture by its file name" and that two same-named files in
  different folders both drew the first (`RealmUI/Game/Theme/Themes.cs`@c45d8374:187-188 and :589-591, code comments,
  observed result "the peoples' inlays came out swapped", no date, version or test shown). TAOM-verified, v1.5.7 native
  pseudo-C: `ITexture.LoadTextureFromPath` (0x510B80) calls helper `FUN_1800a0400`, which caches by name AND full path, so two
  such files load as two textures; they do share `Texture.Name`, the bare file name. No name-keyed lookup was found in
  managed `TwoDimensionEnginePlatform` (its `_textMaterials` is keyed by the `Texture` object). The cause of yotthani's swap
  is therefore open (yotthani's own sprite-name stripping or a native path TAOM did not read). A two-file test in a dev
  build would settle it. TAOM's FactionUI PNG names had no duplicates when counted on 2026-11-13; no gate enforces that.

### In-game checklist

1. **Before launching the fixed build:** deploy with `./build.ps1`, then delete what earlier deploys
   left behind, since a deploy copies files but deletes none: `Modules/TAOM/Videos/initial_menu/` (vanilla
   plays any module's video from that folder, so this copy would show the Sauron video under the vanilla
   menu even with Main Menu Video off), `Modules/TAOM/Videos/splash/`, and
   `Modules/TAOM/GUI/Prefabs/FactionUI/TFG{Eyes,Face,FacePreset,Mouth,Nose}.xml`.
2. Launch: the splash plays, the themed main menu shows with the video and no menu music, no version
   line, and the log has a `[FactionUI] front-end images loaded: main menu` line.
3. MCM toggles: Themed Main Menu and Main Menu Video off show vanilla's menu and video the next time the
   menu opens; Hide Game Version off brings the version line back after a restart.
4. Loading screens: a painting each time, never the same twice in a row; off shows one of the two baked pictures (a blank, black
   screen between the bars is a fault, #1712); on again shows a painting at the next loading screen.
5. New campaign: the faction screen replaces the faction map; each faction shows its 3D character, pin and
   emblem tile; the minimap opens and its pins select factions. Click Théoden on Rohan, then a lord in the
   Lord list, then a wanderer: the 3D model changes to each one (an orc lord shows as an orc).
6. Takeover: pick Thranduil's card on Lasgalen and confirm. The career menu opens next, showing his face
   (no face generator, no backstory menus); pick a career and press its button (it still reads "Next"):
   the campaign starts with "You now play as Thranduil", in his clan and kingdom, with his gear, skills
   and fiefs, and only one Thranduil in the encyclopedia. His gold is his own treasury, not 1,000: the
   log has `Player Switcher: 'lord_M1_1' keeps their treasury of N gold`, with
   `[FactionUI] taking over Thranduil` and `Player Switcher: player is now` before it.
   Repeat with a lord from the Lords list and with Legolas (he leads the clan, so Lasgalen, afterwards).
7. Back from the career menu (Previous through the backstory, or the FACTION button) to the faction
   screen and choose Custom Character: the face generator, backstory, banner, clan name, review and
   options stages are all there again, in that order, and the hero's face is gone.
8. Copies: a legend card (Gandalf: his kit and skill sheet), Sauron with "Allow Sauron and the Nazgul"
   off, and any lord with Enable Player Switcher off go through the face generator showing the pick, and
   end with its look, gear and skills; backing out to Custom Character puts the earlier look back and the
   name and skills never land. Turning "Allow Sauron and the Nazgul" off is how Sauron's card is copied now
   (on by default, #1067: the card takes the player into Sauron's own clan and kingdom). Aragorn and Gimli
   are adopted, not copied (#1067): the banner and clan-name stages stay, then the player is that hero
   with his gear and skills, and the join offer follows. Note where his party appears: the engine puts a
   hero with no party at the gate of a town near the player clan's home (`Campaign.OnPlayerCharacterChanged`),
   not in his own town. Haldir (Lothlorien) and Bolg (Gundabad) are
   taken over. Check the new kits of Elrond, Arwen, Celeborn and Lurtz.
9. Walk every stage with each Character Creation setting on and off: the camera framing on the face
   generator, backstory, review and options screens; on the DETAILS tab, the face, eye, nose and mouth
   sections lock when vanilla locks them and the eyebrow and mouth arrows step through their options;
   the Random button picks an option and moves on one screen per click.
10. In a non-English language: the labels, the Voice Pitch row and the backstory icons all work. Kysaro's
    three bitmap fonts carry Latin-1 only (199 glyphs each), so Polish, Turkish, Cyrillic and CJK text
    falls back per character to the language's default font: mixed typefaces are expected, blanks are not.
11. In the campaign: the barber is vanilla and the clan banner editor is the themed one; a `[FactionUI] front-end images
    released` line comes about one second after the faction screen closes for its art, and about five minutes after
    their last use for the main menu and character creation; Player Switcher's panel is offered only when the faction
    screen setting is off.
12. Quit to the main menu from the faction screen, then start again with the faction screen off: Player
    Switcher's panel is offered. Start a second campaign without restarting: no pick or takeover carries over.
13. With the menu video's muting on, open Custom Battle from the main menu: the vanilla theme plays.
    Come back: the theme fades out and only the menu video's audio remains.
14. Co-op (BannerlordCoop): join a session as a client. The themed map bar and the themed Camp icon show;
    Pause, Play and Fast Forward change the speed for every player through the server; Extra Fast Forward is
    hidden. Solo with the Coop module enabled, before any co-op session in that process, shows Extra Fast Forward
    and it runs at the configured speed (Coop's patches stay installed after a session ends).

## Changelog

- 2026-12-03 (#1712): the baked loading pictures and banner icons load only for the screens that show them; not seen in game yet.
- 2026-10-01: stages 1 and 2 ported from the decompiled TAOM_FactionUI v0.1.0 (#704).
- 2026-10-01: character-creation reskins, the faction and hero picker, hero presets, the eight legends,
  Kysaro's tuning files and the data asks ported (#704).
- 2026-10-01: deep-review fixes: images released per held movie and per tick (the `ReleaseMovie` prefix
  never fired), the engine table refresh handled, Option A for hero picks, Player Switcher suppressed per
  character creation and reset on game end, Patch9 left alone during a pick, the dead `DeactivateMenuMode`
  prefix and five unused prefabs removed, config validation and binding, wiring and reflection gates added.
- 2026-10-01: convergence and Codex fixes: gates that could not fail replaced, the faction screen declines
  when its prefab is missing or after any failure, a themed build that threw is not retried, the camera
  config's summary counts ignored entries, a declined screen clears any pick, memory claims corrected.
- 2026-10-01: picking a living hero with a clan takes him over through Player Switcher, straight to the
  career choice and into the game (Mike); the faction screen now hides only Player Switcher's panel.
- 2026-10-02: a taken-over lord keeps their own treasury instead of vanilla's 1,000 gold (Mike), for
  faction-screen and Player Switcher takeovers alike; Haldir and Bolg stay copies (Mike: fine).
- 2026-11-12: Haldir (`lord_M3_3`), Rumil (`lord_M4_3`) and Orophin (`lord_M4_5`) moved from Mirkwood to
  Lothlorien (culture `lothlorien`, clan `clan_lothlorien_3`). The ids are kept so saves, the card and
  the name rows keep working. Haldir's two gear rosters now carry `Culture.lothlorien`. Rumil wears
  `lothlorien_bat_template_medium_d` and Orophin `_c`, with the matching civilian kits, so no
  Mirkwood moose gear reaches generated Lothlorien lords. Haldir's and Orophin's descriptions have new
  keys (`haldir_lothlorien_description`, `orophin_lothlorien_description`) with no language rows until
  the language pass. That pass keeps the 12 rows of the old keys `haldir_description` and
  `orophin_description`: a hero text is saved with the hero, so existing saves still show them.
- 2026-11-14: the Wanderer tab lists the ten Shaghana and ten Abanissa wanderers and
  `spc_wanderer_rohan_9` (#762). They spawned before, but their culture's `notable_templates` did not name
  them, and the tab reads that list. `RenamedCultureWandererListTests` now checks every culture,
  the ones `taom_spcultures.xml` defines as well.

- 2026-11-22 (v2.0.42): the themed map bar and Camp icon show under BannerlordCoop too; only a co-op mod TAOM
  cannot probe keeps the native bar (`ThemedMapBarCoopPolicy`).

- 2026-11-24 (v2.0.42): the faction screen shows the 3D character for every faction, and a picked hero, lord
  or wanderer replaces it with that character; the painted faction portraits and hero reveals are gone.
- 2026-12-02: One image group for each screen family; the campaign map holds 101 images (64 MiB) where it held 170 (130 MiB) (#1093).

## GitHub Issue

- **Issue:** #704, [Merge Kysaro's faction screen and front-end reskin (TAOM_FactionUI) into TAOM](https://github.com/haterade22/TAOM/issues/704)
- **Status:** Open

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/advanced-start-options.md](./advanced-start-options.md)
- [docs/features/native-loading-screen.md](./native-loading-screen.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)
- [docs/reference/harmony-patch-registry.md](../reference/harmony-patch-registry.md)

<!-- backlinks-end -->
