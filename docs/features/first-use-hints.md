# First-Use Hints (the interface tour)

## Overview

An opt-in tour of the screens and controls TAOM adds. When a campaign loads, a popup asks whether the player wants the tour. A player who accepts sees short hints, each shown once when they reach the screen it belongs to: a text bubble, and where a control exists, a gold frame around it. The hints are drawn by Bannerlord's own tutorial system, so they look and behave like vanilla tutorials.

The first stop is the career system: the Career button on the character page, the career page, and the ability key in battle.

## Why This Exists

- **Vanilla behavior:** Bannerlord teaches its own screens through StoryMode's tutorial steps. It knows nothing of a mod's screens.
- **TAOM requirement:** TAOM adds many screens and controls vanilla does not have (careers, field camps, the fief hub, the War of the Ring slider, realm borders, the Seat of Seeing). A player who is never told about the Career button may never open it.
- **Without this feature:** players find features by accident, or from the Discord.

The tour is opt-in because a returning player does not want popups for screens they know.

## Architecture

### Design Challenge

- Only StoryMode's submodule starts the tutorial system (`GauntletTutorialSystem`, SandBox.GauntletUI), and it does so in every game when StoryMode is loaded (`StoryModeGauntletUISubModule.OnGameInitializationFinished`, `GameType.RequiresTutorial`). TAOM does not need StoryMode. Without it, a TAOM campaign has no tutorial system until TAOM starts one.
- The system lives in a client-only assembly, which core may not name (ADR-013).
- The system builds each step with a parameterless constructor and calls its tests from its own frame tick with no try. A step that throws stops the frame.
- The engine runs option B of a two-option popup on Escape (`GauntletQueryManager`: the Exit hotkey calls `ExecuteNegativeAction`), so an Escape by reflex is a "no". The "no" is saved for that campaign only, and the offer text says that the mod options button still starts the tour.
- A co-op server has no screen and never accepts a tour, so a co-op player's accept would be lost at the next join. A tour accepted in single player stays in that save and waits for a single player load.

### Solution Approach

Core holds the tour state and the offer. The client holds the steps and starts the system.

- `FirstUseHintsService` (core, singleton) holds one campaign's tour: accepted, declined or neither, and the completed hint ids. It shows the offer once per session on a free map (`MapPopupGate`). Option A, "Show me", accepts and is saved. Option B, "No thanks" (also Escape), is saved as the campaign's decline: that campaign is not asked again. `Start` under Interface Tour still starts the tour and clears the decline. To stop the offer in every campaign, the player turns off `Offer the Interface Tour` in the mod options.
- `FirstUseHintsBehavior` resets the service in its constructor (one per campaign), saves the three values, lists the pending hints on `CampaignEvents.CollectAvailableTutorialsEvent` and records a completed one on `CampaignEvents.OnTutorialCompletedEvent`.
- `ITutorialSystemAdapter` is the core seam. Core registers `NullTutorialSystemAdapter` (`IsAvailable` false, so a dedicated server never offers the tour). TAOM.Client replaces it with `TutorialSystemAdapter`, which calls `GauntletTutorialSystem.OnInitialize()` when no system exists and unloads at game end only a system it started. `EnsureStarted` says whether a system runs; the tour is accepted only then. A start that returns false or throws is caught in one place in the service (`TryStartSystem`): it saves nothing, writes the fail line and shows the same message from the offer, from the mod options button and at the load of an accepted save.
- The tour is single player only (`CoopSessionPolicy.IsSinglePlayerAuthority`, read at each use and never kept, as `ICoopSessionProvider` requires). In a co-op session, or with a co-op mod TAOM cannot probe (BannerlordTogether), there is no offer, the button says the tour is not available, and no hint is listed. A single-player save keeps its tour.
- The system starts only for a player who accepted: at session launch for a loaded campaign with an unfinished tour, or at the moment of the accept.
- Each step is a `TutorialItemBase` subclass in TAOM.Client with `[Tutorial(HintIds.X)]`. `GauntletTutorialSystem.RegisterTutorialTypes` finds it by reflection over every active game assembly.
- Accepting the tour turns on Bannerlord's own tutorial hints option (`BannerlordConfig.EnableTutorialHints`) if it was off, because the player asked for hints. The offer text says so: the option is global, the game saves it with its other options, and StoryMode's own hints read it too. `GauntletTutorialSystem` itself does not read it; TAOM reads it so that the check box in a hint bubble also stops the tour. Unchecked, it lists no TAOM hint.
- The two screen steps set `MouseRequired`, as vanilla's screen steps do: `TutorialItemPanel.xml` shows the bubble's close button and the hint check box only when it is set. The close button completes the step (`DisableTutorialStep`). A mission bubble has neither, so the ability step also completes 60 seconds after it first shows in a battle (`OnScreenTimer`). The step's tests are cached delegates, because the system calls them every frame.
- `CareerButtonHint` clears its highlight when the character page closes. The page sends its context change from its deactivate, before its finalize unregisters the view model; the system resets the step only on its next tick, too late for the frame to move back, and the bubble's arrow would keep pointing at the closed page.
- `TutorialSystemAdapter` loads the types of every active game assembly before it starts the system. The system's constructor adds its layer and then calls `GetTypes` on the same assemblies with no catch; a throw there leaves a half-built system that throws on every frame. TAOM.Dependencies' `CollectAssemblyTypesShim` swallows most such throws, so the check covers what it lets through: an active Coop module's assembly that loads in part during single player, an exception that is not a `ReflectionTypeLoadException`, or a shim that did not install. A failed load writes the engine check's fail line with the assembly name, and the tour does not start.

### Component Diagram

```
FirstUseHintsBehavior (per campaign: reset, save, events)
        |
FirstUseHintsService (tour state, offer, pending list)
   |            |                  |
IInquiryAdapter IFirstUseHintsAdapter  ITutorialSystemAdapter
(the popup)     (map free, hints       (Null in core; TutorialSystemAdapter
                 option, campaign)      in TAOM.Client starts the system)

GauntletTutorialSystem (vanilla)
   reads the pending ids each frame  ->  CareerButtonHint, CareerPageHint,
   and completes a step              ->  CareerAbilityHint (TAOM.Client)
```

### One hint id, three uses

A hint id in `HintIds` is the `[Tutorial]` id of its step, the variation of its two text rows (`str_campaign_tutorial_title.<id>` and `str_campaign_tutorial_description.<id>` in `taom_module_strings.xml`), and the value saved when it is completed. Never rename one. `FirstUseHintsWiringTests` pins the three together.

### The highlight frame

`ElementNotificationWidget` finds the widget to frame by its `Id`, searching from the screen root. The screen's view model must own a `TutorialNotification` property. Vanilla's `CharacterDeveloperVM` has one, so the vanilla character page works as it is. The themed page (`TAOMCharacterDeveloper.xml`) wraps that view model as `Native`, so it carries its own `ElementNotificationWidget` inside a `DataSource="{Native}"` widget. Both pages name the Career button `TaomCareerButton`.

## Configuration

MCM, group `Interface Tour`:

| Setting | Default | Description |
|---|---|---|
| `Offer the Interface Tour` (`InterfaceTourOffer`) | on | Ask once per load in a campaign that has not accepted or declined the tour. Off: never ask in any campaign. |
| `Start the Interface Tour` (button) | | Starts the tour in the loaded campaign from the first hint, whatever the player has seen of it. |

Saved with the campaign: `_taomTourAccepted` (bool), `_taomTourDeclined` (bool) and `_taomHintsCompleted` (list of hint ids). A save from before the decline key loads as not declined. An id no longer in `HintIds` is dropped on load.

### Current stops

| Hint id | Shows | Completes |
|---|---|---|
| `TaomCareerButtonHint` | On the character page, for a hero with a career; frames the Career button. | The career page opens. |
| `TaomCareerPageHint` | On the career page (not the career picker of the retrain dialogue). | The page closes. Also completes the button hint. |
| `TaomCareerAbilityHint` | In a mission whose mode is `MissionMode.Battle` (a field battle and a siege assault after deployment, a tournament or arena fight), when the player controls the career hero and the ability key is bound. Not in deployment, a town walk or a hideout (its mode is Stealth), although the ability works there. The text names the bound key. | The ability is used, or 60 seconds pass after the bubble first shows in that battle. |

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/FirstUseHints/FirstUseHintsService.cs` | Tour state, the offer, the pending list |
| `Main/Features/FirstUseHints/HintIds.cs` | The hint ids and the Career button's widget id |
| `Main/Features/FirstUseHints/Hooks/FirstUseHintsBehavior.cs` | Campaign events and save data |
| `Main/Features/FirstUseHints/FirstUseHintsModule.cs` | Feature module: services and the behavior |
| `Main/Features/FirstUseHints/SeenThenGoneLatch.cs` | "Seen open, then closed" for a page hint |
| `Main/Features/FirstUseHints/OnScreenTimer.cs` | Seconds on screen in one battle, for the ability hint |
| `Main/Adapters/IFirstUseHintsAdapter.cs`, `FirstUseHintsAdapter.cs` | Map-free test, campaign test, the vanilla hints option |
| `Main/Adapters/ITutorialSystemAdapter.cs`, `NullTutorialSystemAdapter.cs` | Core seam to the tutorial system |
| `Client/Features/FirstUseHints/TutorialSystemAdapter.cs` | Starts and stops `GauntletTutorialSystem` |
| `Client/Features/FirstUseHints/CareerHints.cs` | The three career steps |
| `Main/_Module/GUI/PreFabs/FactionUI/TAOMCharacterDeveloper.xml` | The highlight frame on the themed character page |
| `tools/ingame_checks/882.toml` | In-game check manifest |

## Dependencies

- `IInquiryAdapter` (Adapters): the two-option popup and the toast.
- `ICoopSessionProvider`, `IDedicatedServerProvider` (CoopInterop): the single-player test.
- `ICareerDataService`, `ICareerRegistry`, `ICareerAbilityService`, `IAbilityInputAdapter` (CareerSystem): the career steps' tests.
- `IOutcomeLog` (Core): the `[Check]` lines.

## Tests

- `TAOM.Tests/Features/FirstUseHints/FirstUseHintsServiceTests.cs`: the offer's gates, option B's saved decline, accept, a start that fails or throws, the co-op session, the pending list, completion, the `[Check]` lines, load, the per-campaign reset, the mod options button.
- `TAOM.Tests/Features/FirstUseHints/FirstUseHintsBehaviorTests.cs` (RequiresGame): the constructor reset, the save round trip into a fresh behavior, the listing, the fault paths.
- `TAOM.Tests/Features/FirstUseHints/FirstUseHintsWiringTests.cs`: the module row, the per-campaign `new`, a step and two text rows for every hint id, each step's base class and public constructor, the page step's reset, the battle test, each step's `MouseRequired`, the button step's highlight clear, the ability step's time limit, the type load before the start, the shared Career button id, the frame on the themed page, the unload in `ClientSubModule.OnGameEnd`, the mod options button, the module's registrations in a real container.
- `TAOM.Tests/Features/CampaignHotPathSettingsProvidersTests.cs`: the settings provider's rows and its read-through test.
- `TAOM.Tests/Features/FirstUseHints/SeenThenGoneLatchTests.cs`, `OnScreenTimerTests.cs`.
- Not unit tested: `TutorialSystemAdapter` and the steps' tests in `CareerHints.cs`. They derive from or call SandBox.GauntletUI, which the test host does not load, so source pins hold their shape and the game run below owes their behaviour.
- Co-op: `FirstUseHintsBehavior` is in "Deliberately NOT gated" in [coop-interop.md](coop-interop.md): the service refuses the tour in a co-op session.

## How to verify in game

**Preconditions:** a campaign whose hero has a career, `Offer the Interface Tour` on. No in-game run has been made yet (2026-12-01): every step below is owed.

1. Load the campaign and wait on the map. The offer popup opens. Press Escape: the popup closes. Save and load again: the offer does not return. Load a campaign that was never offered for the steps below.
2. Answer `Show me`. The log has `[Check] id=taom.first-use-hints.accepted result=pass` and `[Check] id=taom.first-use-hints.engine result=pass started_by=taom`.
3. Open the character page. A person must see the bubble "Your Career" and the gold frame on the Career button, on the themed page and, with the themed page off, on the vanilla page.
4. Click Career. The log has `[Check] id=taom.first-use-hints.completed result=pass hint=TaomCareerButtonHint`. A person must see the "Career Choices" bubble on the career page.
5. Close the career page. The log has the completed line for `TaomCareerPageHint`.
6. Enter a battle as the career hero. A person must see the "Career Ability" bubble name the bound key. Use the ability: the log has the completed line for `TaomCareerAbilityHint`.
7. Save, load, open the character page: no hint shows. Press `Start` under Interface Tour in the mod options: the hints show again.
8. Return to the main menu and load a second campaign: the offer shows for that campaign, and no hint of the first one is listed.
9. Turn off the game's tutorial hints in the game options, load a campaign that has not accepted, and answer `Show me`: the hints option is on again, and the button hint shows on the character page.
10. In a bubble on the character page or the career page, uncheck the tutorial hints box: no further TAOM hint shows. With the bubble up, click the framed Career button: the career page opens.

`python tools/ingame_verdict.py --issue 882` reads steps 2, 4, 5 and 6 from the log; the completed check passes only when all three hints wrote their line. Steps 1, 3, 4, 6 and 7 also need a person's look, listed as `[[human]]` rows in the manifest: the bubble's placement over each screen was chosen without one.

Not covered by any step: a co-op session (expected: no offer, and the button says the tour is not available).

## How to add a tour stop

1. Add a const id to `HintIds` and put it in `HintIds.All`, in the order the stops should be offered.
2. Add a `TutorialItemBase` subclass with `[Tutorial(HintIds.<Name>)]` to `Client/Features/FirstUseHints/` (the wiring test reads `CareerHints.cs`: add the new file to it when a stop gets its own file). Keep the constructor to property sets. Run each test through `CareerHintState.Safe`.
3. Add the two text rows `str_campaign_tutorial_title.<id>` and `str_campaign_tutorial_description.<id>` to `taom_module_strings.xml`.
4. To frame a control: give the widget an `Id`, set `HighlightedVisualElementID` to it, and make sure the screen's prefab has an `ElementNotificationWidget` bound to a view model that owns `TutorialNotification` and listens for `TutorialNotificationElementChangeEvent`. A TAOM-only view model needs both added.
5. Choose the step's context (`TutorialContexts`). A TAOM screen pushed as its own GameState shows while the context is `None`, because the screen it covers raises `None` when it deactivates (the map screen, the character page); its step uses `None` and tests for the screen in its activation test, as `CareerPageHint` does. A TAOM view shown as a layer on the map sees `MapWindow`.
6. Set `MouseRequired = true` for a step on a screen, `false` for a step in a mission. A mission step needs a completion the player can reach without the bubble: it has no close button.
7. The `ElementNotificationWidget` searches for the target id once for each id it gets, depth first from the UI root, and takes the first match (`ElementNotificationWidget.cs` `OnUpdate`, `FindElementWithID`). So the target must be in the widget tree when the step activates, its `Id` must be unique on screen, and it must not sit inside an `ItemTemplate`, where every item carries the same id.
8. A step that highlights a control on a screen whose view model is finalized when the screen closes clears its highlight in `OnTutorialContextChanged` when the context leaves its own, as `CareerButtonHint` does. Closing the screen with Escape goes through the same order as a completion.
9. A new id in `HintIds.All` reaches saves that finished the tour: their pending list gains it at the next load, and the system starts for it. This is intended: a player who took the tour gets the new stop.

## Performance

- `FirstUseHintsService.Tick` runs every campaign frame: two field reads once the offer has shown.
- With the tour accepted and no hint showing, the tutorial system asks for the pending list every frame. The behavior adds cached `CampaignTutorial` objects; nothing is allocated.
- A pending step's activation test runs every frame while its screen context is current: a dictionary lookup for the career tests.
- Without StoryMode loaded, a player who has not accepted the tour has no tutorial system at all. With StoryMode loaded, StoryMode's system builds TAOM's three steps (their constructors only set properties) and never runs their tests for a campaign that lists no hint.

## Not yet specified

- The other stops: Make Camp, the fief hub, time controls, the War of the Ring slider, realm borders, the faction screen, inventory presets, the Seat of Seeing. The map bar movie (`TAOMMapBar.xml`) already carries an `ElementNotificationWidget` bound to `MapBarVM`'s `TutorialNotification`; a stop there needs only a widget `Id` on its target in `TAOMCampaignNavigation`, `TAOMCampaignTime`, `TAOMCampaignStats` or `TAOMCampaignMuster`.
- A tutorial system started in the middle of a session has seen no screen context event, so its context is `None` until the next screen opens or closes. A map-window stop must handle that. For the same reason, Start pressed during a battle shows the ability hint in the next battle, not in that one.
- The type load before the start covers a `GetTypes` throw in the system's step scan. A throw in another mod's step constructor, in the same scan, is not covered: no known mod has one.
- Known costs, accepted (consequence review of 2026-12-02):
  - Each start leaves one `TutorialScreenWidget` subscribed to the static UI event manager after the unload. That is one widget graph for each campaign load with an unfinished tour; StoryMode's own start has the same pattern.
  - Vanilla's "Reset Tutorials" in the campaign options does not reset the TAOM tour; Start under Interface Tour does. The engine's reset path also rebuilds its step map while a listed step keeps its old instance, which can throw at that step's completion, in StoryMode too.
  - A started system also runs other mods' `[Tutorial]` steps and tutorial listeners, which a sandbox campaign without StoryMode never ran before. The system shows the first matching step in list order, not by priority.
  - A finished tour does not unload the system in that session: the completion call comes from inside the system's own tick. The next load does not start it.
- Whether a hint with long text needs the wider bubble that #882 describes.

## Changelog

- 2026-12-01: first version (#882): the offer, the saved tour, the tutorial system start, the career stop.
- 2026-12-02: "No thanks" is saved for the campaign (the player opts out on the map; the mod options button still starts the tour).
- 2026-12-02: consequence review: the bubble controls, the highlight clear, the type load before the start, the battle hint's time limit, the offer text about the global option, no system start with the hints option off.

## GitHub Issue

- **Issue:** #882: [First-use tutorial hints for TAOM's hidden UI entry points](https://github.com/haterade22/TAOM/issues/882)
- **Status:** Open
