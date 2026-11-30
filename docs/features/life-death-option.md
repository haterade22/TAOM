# Life and Death Cycle Option

## Overview

TAOM shows the engine's "life and death cycle" switch (option id `IsLifeDeathCycleEnabled`, shown as "Enable Birth and Aging") on its own campaign options screen. The switch is on by default. A player who turns it off at the start of a campaign gets heroes who do not age, no deaths of old age (TAOM's race lifespans included) and no births.

## Why This Exists

- **Vanilla behavior:** the engine reads `CampaignOptions.IsLifeDeathCycleDisabled`, but only the official optional module `BirthAndDeath` puts the switch on the options screen.
- **TAOM requirement:** a player can turn the cycle off without the extra module.
- **Without this feature:** a TAOM player who wants immortal heroes must find and load `BirthAndDeath`.

## Architecture

### Design Challenge

`CampaignOptionsManager` does not dedupe options. If TAOM and `BirthAndDeath` both offer `IsLifeDeathCycleEnabled`, the box shows twice.

With the switch off, the engine freezes `Hero.Age` at `Hero._defaultAge` (`Hero.Age`, `BirthDay`, `DeathDay`), and `Hero.CanDie` refuses `DiedOfOldAge`. `_defaultAge` is the template's age, not the age a creator asks for (`Hero.SetInitialValuesFromCharacter`, Hero.cs:2313). Only `SetBirthDay` recomputes it.

### Solution Approach

`TaomLifeDeathOptionProvider` is an `ICampaignOptionProvider`. `CampaignOptionsManager.Initialize` creates it by reflection, so it needs no registration in `SubModule.cs` or IoC. It yields one `BooleanCampaignOptionData`:

| Screen | Enable state | Effect |
|---|---|---|
| New campaign (character creation) | `DisabledLater` | The player can change it |
| In-game options | `Disabled` | Read-only: the choice is fixed for the campaign |

`LifeDeathOptionService.ShouldOffer()` returns false when `BirthAndDeath` is among the loaded modules (case-insensitive, exact id match). The provider then yields nothing.

The box uses SandBox's `str_campaign_options_type.IsLifeDeathCycleEnabled` rows, so TAOM adds no string, and the base game's languages translate it.

`ChildCreatorAdapter` calls `hero.SetBirthDay(HeroHelper.GetRandomBirthDayForAge(age))` with the requested age. Without that call, every start-of-campaign child would freeze at its adult template's age while the switch is off. Other created heroes (Refuge wardens, field commissions) keep the template's age while the switch is off. That is cosmetic.

What needs no change:

- `RaceAgeBehavior`: `KillCharacterAction.ApplyByOldAge` goes through `CanDie`.
- `TaomPregnancyModel`: `PregnancyCampaignBehavior.DailyTickHero` skips every hero while the switch is off, so the engine never asks the model.
- The battle-death hint that asks for `BirthAndDeath` stops, because the option id now exists (`DefaultCampaignOptionsProvider.GetBattleDeathDisabledStatusWithReason`).

### Component Diagram

```
CampaignOptionsManager.Initialize (reflection)
        |
TaomLifeDeathOptionProvider (Client)
        |
LifeDeathOptionService.ShouldOffer()
        |
ILoadedModuleIds -> LoadedModuleIds (ModuleHelper.GetModules())
        |
CampaignOptions.IsLifeDeathCycleDisabled (engine)
```

## Configuration

No config file. The constants are in `LifeDeathOptionService`:

| Constant | Value | Purpose |
|---|---|---|
| `OptionId` | `IsLifeDeathCycleEnabled` | The engine's option id, which also keys the SandBox text |
| `OfficialModuleId` | `BirthAndDeath` | The module whose presence hides TAOM's copy |
| `PriorityIndex` | `890` | The `priorityIndex` argument of `BooleanCampaignOptionData` |

## Key Files

| File | Purpose |
|------|---------|
| `Client/Features/LifeDeathOption/TaomLifeDeathOptionProvider.cs` | The `ICampaignOptionProvider` the engine finds by reflection |
| `Main/Features/LifeDeathOption/LifeDeathOptionService.cs` | Decides whether to offer the box |
| `Main/Adapters/ILoadedModuleIds.cs` | Adapter interface: the loaded module ids |
| `Main/Adapters/LoadedModuleIds.cs` | Wraps `ModuleHelper.GetModules()` |
| `Main/Adapters/ChildCreatorAdapter.cs` | Sets the birthday of start-of-campaign children from the requested age |

## Dependencies

- `ILoadedModuleIds` (Adapters): wraps `ModuleHelper.GetModules()`.
- `CampaignOptions.IsLifeDeathCycleDisabled` (engine): the value the box reads and writes.

## Tests

- `TAOM.Tests/Features/LifeDeathOption/LifeDeathOptionServiceTests.cs`: 4 tests. They cover `BirthAndDeath` absent, present, present in another case, and an id that only contains `BirthAndDeath`.

The provider is a thin entry point with no unit test of its own.

- `TAOM.Tests/Features/Autorun/Scenario/ScenarioLifeDeathTests.cs`: the unattended check below. It covers the arm key, the box set once before creation ends, and the judge (a run that ends early, a birth, an old-age death, a pregnancy, a switch that reads on, no box or two boxes each fail).

## How to verify in game

**Unattended check:** `python tools/run_scenario.py --days 120 --life-death 0` (after `pwsh ./build.ps1`). At character creation the run sets the box off through `CampaignOptionsManager.GetCharacterCreationCampaignOptions`, the list the Options stage shows, so the engine must find TAOM's provider. When the run ends it writes `[Check] id=taom.autorun.life-death.cycle` (manifest `tools/ingame_checks/1521.toml`). Pass: `offered=1 disabled=1 reason=ok` (all days run), no births, no deaths of old age and no pregnant hero. While the switch is off, `Hero.Age` reads a fixed default age, so the run reads no age; the counts carry the proof. `run_scenario.py` fails the run when this line is missing or fails. The run covers step 3 and the data half of steps 1 and 4; it does not look at the screen.

**Preconditions:** a new campaign; TAOM loaded without `BirthAndDeath` for steps 1 to 3, and with it for step 4. Steps 1, 2 and 4 are screens only a person can see.

1. Start a new campaign through the normal culture start. On the Options stage, look for one "Enable Birth and Aging" box, ticked. Pass: the box shows once.
2. Untick the box and finish character creation. Open the in-game campaign options. Pass: the box shows unticked and cannot be changed.
3. In that campaign, wait one in-game year and open a hero's encyclopedia page. Pass: the hero's age has not changed, and start-of-campaign children show their child ages.
4. Load `BirthAndDeath` as well and start a new campaign. Pass: the Options stage shows the box once, from `BirthAndDeath`.

Takeover and adoption starts skip the Options stage (`FactionPickService`), so they always keep the cycle on. Do not use them for steps 1 to 3.

## Changelog

- 2026-11-22: the switch on the new-campaign screen, hidden when `BirthAndDeath` is loaded (PR #1521, `eb3d41b9d`).

## GitHub Issue

- **Issue:** none. The owner waived new GitHub issues for this work (commit `eb3d41b9d`).
- **Status:** shipped in v2.0.42.
