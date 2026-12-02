# Character alert

## Overview

The Character button on the campaign map bar keeps its badge while perks stay open to pick. When the character screen closes, TAOM counts the open perks of the main hero (and of the other clan heroes the screen lists, unless the campaign auto-allocates their perks) and turns the badge back on if any are open.

## Why This Exists

- **Vanilla behavior:** the badge is a saved flag in `ViewDataTrackerCampaignBehavior`. A skill gain that opens a perk (main hero or a player clan hero) or a main hero level-up turns it on. The `CharacterDeveloperVM` constructor turns it off (v1.5.7 line 631), so opening the character screen clears it whatever is left unspent.
- **TAOM requirement:** a player who opens the screen, picks one perk (or a career choice) and closes it must still see that perks are waiting.
- **Without this feature:** the badge disappears after any visit and comes back only on the next skill gain or level-up, while perks stay open (#1685).

## Architecture

### Design Challenge

The map bar reads `CharacterDeveloperNavigationElement.HasAlert` every tick (`MapNavigationVM.Tick`), so a live perk count there would walk `PerkObject.All` each frame. `IViewDataTracker` has no setter for the flag: only `ClearCharacterNotification`.

### Solution Approach

A UIExtenderEx mixin on `CharacterDeveloperVM` overrides `OnFinalize`, which runs once the screen closes. Done has applied the choices by then, and Cancel or Escape has dropped them without touching the heroes, so the engine state is final. The mixin passes the hero ids to `CharacterAlertService`, which counts open perks with vanilla `PerkHelper.AvailablePerkCountOfHero` and, when any are open, has `CharacterAlertAdapter` write the two saved fields vanilla's own events write (`_isCharacterNotificationActive`, `_numOfPerks`). Nothing runs per frame.

What it counts, and why:

- **Open perks only.** Attribute and focus points can be unspendable (every attribute at its cap), career points can be locked by tier and keystone rules while the level budget still shows one free, and the badge tooltip reads "You have {NUMBER} new perks". Vanilla still raises the badge once on each level-up for points.
- **The main hero always; other clan heroes only with auto-allocate off.** With `CampaignOptions.AutoAllocateClanMemberPerks` on, vanilla spends clan members' perks on its daily tick, and nothing would clear a badge raised for them.

Edge cases checked before the build:

- The Career button calls `ExecuteDone` and closes the character screen before the career screen opens (`ViewModel_ExecuteCommand_CareerScreen_Patch`). The recount runs there, the career screen returns to a fresh character screen whose constructor clears the badge, and its close recounts again.
- UIExtenderEx can call the mixin's `OnFinalize` twice for one close: `LoremastersLineSkillMixin` targets `SkillVM`, which declares no `OnFinalize`, so UIExtenderEx also patches the base `ViewModel.OnFinalize`, which `CharacterDeveloperVM.OnFinalize` calls first. The mixin keeps a once-only latch, so only the first call recounts and writes.
- Leaving the campaign finalizes open screens while `Game.Current.CurrentState` is `Destroying`: the mixin returns at once.
- When a co-op module is in the active module list at startup, the mixin is not registered (`[CoopSuppressedUi]`, decided once from `CoopPresence.IsActive`), so a single-player campaign with a co-op module enabled also keeps vanilla behaviour. The reason: in a co-op session a client's perk choices may reach the hero only after the host confirms, so a recount at close could read stale state.
- Vanilla still writes the flag after a close: each later skill gain by a clan hero with an open perk adds 1 to `_numOfPerks` from the count written here, and a gain with `shouldNotify` false sets the flag false. Opening and closing the screen corrects both.

### Component Diagram

```
CharacterDeveloperVM.OnFinalize (screen close)
        |
  CharacterDeveloperAlertMixin (TAOM.Client)
        |
  CharacterAlertService (counts, decides)
        |
  CharacterAlertAdapter (PerkHelper, CampaignOptions, ViewDataTrackerCampaignBehavior fields)
```

## Configuration

None.

## Key Files

| File | Purpose |
|------|---------|
| `Client/Features/CharacterAlert/UI/CharacterDeveloperAlertMixin.cs` | Runs the recount when the character screen closes |
| `Main/Features/CharacterAlert/CharacterAlertService.cs` | Counts open perks, decides whether to raise the badge |
| `Main/Features/CharacterAlert/CharacterAlertIoC.cs` | Registrations |
| `Main/Adapters/ICharacterAlertAdapter.cs`, `CharacterAlertAdapter.cs` | Perk count, auto-allocate option, badge write |
| `tools/ingame_checks/1685.toml` | The in-game check manifest |

## Dependencies

UIExtenderEx (mixin and `OnFinalize` dispatch), Harmony `AccessTools.FieldRefAccess`, and the CoopInterop registration filter.

## Tests

`TAOM.Tests/Features/CharacterAlert/CharacterAlertServiceTests.cs`: nothing open, main hero only, clan heroes with auto-allocate off and on, the main hero listed twice, null or empty ids, a null list, two runs for one close, and a tracker write that fails (a fail line). `CharacterAlertWiringTests.cs`: the mixin's latch, game-state guard and recount order, its attributes, and the IoC registration. `ReflectionSiteBindingTests` rows bind the two private fields against the installed engine.

## How to verify in game

1. Load a campaign where the main hero has a skill high enough for an unpicked perk (or gain one in a battle).
2. Open the character screen from the map bar. The badge clears, as in vanilla.
3. Close the screen without picking that perk. The Character button shows its badge again, and its tooltip gives the open perk count.
4. Open the screen, pick every open perk, press Done. The badge stays off.
5. With "auto-allocate clan member perks" on in the campaign options, a companion's open perks alone do not raise the badge.
6. In the newest `taom_debug_*.log`, step 3 writes `[Check] id=taom.character-alert.raised result=pass open_perks=<n>` once per session.

## Performance

One `PerkHelper.AvailablePerkCountOfHero` call per counted hero per screen close: a walk of `PerkObject.All` with a small list. Nothing per frame, main thread only.

## Changelog

- 2026-12-02: first version (#1685).

## GitHub Issue

[#1685](https://github.com/haterade22/TAOM/issues/1685)
