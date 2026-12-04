# Race abilities (shared combat-effect infrastructure)

## Overview

`Main/Features/RaceAbilities/` holds the shared combat-effect, sensor, trigger and visual infrastructure used by [Hero Abilities](hero-abilities.md) (#1359), [Hero Auras](hero-auras.md) (#1127) and [The Long Defeat](long-defeat.md) (#1079). The folder and type names keep the `RaceAbilities` prefix for now, while the per-soldier race abilities from #730 were removed in #1727.

MCM options live under `Battle Tactics/Hero Abilities` in `Main/Features/TaomSettings.cs`:

- **War Cries** (`RaceAbilityWarCries`, default on): a hero who uses an ability shouts a war cry.
- **Ability Glow and Sparks** (`RaceAbilityGlowEffects`, default off): a hero whose ability is active wears a coloured outline and bursts with sparks on cast, drawn on this client only and hidden while Hide Battle UI is on.

Both options are excluded as presentation in `CoopSettingsRelevance`.

## What stays and who uses it

| File (`Main/Features/RaceAbilities/`) | Role | Consumers |
|---|---|---|
| `RaceAbilitiesModule.cs` | `TaomFeatureModule`: registers singleton `RaceAbilitySettingsProvider`, `RaceAbilityService` and `RaceAbilityRuntime`; sets `RaceAbilityHooks.Runtime`; adds zero mission behaviors | `FeatureModules` |
| `RaceAbilityService.cs` | Pure trigger evaluation (`FiringTrigger`, `PlanScan`, `IsClosing`, `IsOffCooldown`, `TookDamage`), effect scaling (`Scale`) and combat/morale arithmetic (`AmplifyHit`, `Reduce`, `ScaleResistance`, `MoraleTopUp`, `HoldsNerve`, `Times`, `Over`, `Chance`) | Hero Abilities, Hero Auras, Long Defeat (`LongDefeatStatHooks`), `RaceAbilityHooks`, `RaceAbilityStatApplier` |
| `RaceAbilitySettingsProvider.cs` | Lazy live reader of `RaceAbilityWarCries` and `RaceAbilityGlowEffects` | `RaceAbilityRuntime`, `HeroAbilityCaster`, `RaceAbilityVisuals` |
| `RaceAbilityTriggerCheck.cs` | Validates `hero_abilities.json` trigger clauses (`MaxRange = 40f`) and war-cry names (`Yell`, `Charge`, `Victory`, `Grunt`, empty) | `HeroAbilitiesConfigProvider` |
| `Domain/RaceAbilitiesConfig.cs` | `RaceAbilityProfile`, `RaceAbilityTrigger`, `RaceAbilityTriggerKind` (11 kinds) and `RaceAbilityEffects` (22 channels) | Hero Abilities, Hero Auras, Long Defeat (`LdStatTable`, `RunModifiers`) |
| `Domain/RaceAbilityEffectsMerge.cs` | `Combine(own, aura)`: takes the stronger value per channel (lower for `AimErrorPercent`), keeps negative values in `own`, ORs flags, takes the higher `MoraleFloor` | `RaceAbilityHooks.EffectsOf`, `HeroAbilityService`, `HeroAbilityCaster`, `HeroAuraService` |
| `Domain/RaceAbilityScanPlan.cs`, `Domain/RaceAbilitySenses.cs` | Minimal enemy-scan radii (`EnemyRange`, `ClosingRange`) and reusable per-decision sense carrier (`RaceAbilitySenses`, `EnemySense`) | `RaceAbilitySensor`, `RaceAbilityService` |
| `Hooks/RaceAbilityHooks.cs` | Static model facade with `AuraEffects` (wired by `HeroAurasModule`) and `BuffEffects` (wired by `HeroAbilitiesModule`) | Six shared models, `CombatMechanicsHooks`, `SignatureInstantKill`, `TroopRolesModule`, `LongDefeatEffectsAdapter` |
| `Hooks/RaceAbilityRuntime.cs` | Composition root holding `Service`, `Settings`, `Logger`, `Sensor` and `Visuals`; exposes `Clear()` | `RaceAbilitiesModule`, `HeroAbilityRuntime`, `HeroAbilityHost`, `HeroAbilityCaster` |
| `Hooks/RaceAbilitySensor.cs` | Main-thread sensor reading health, morale, mount, weapon and nearby human enemies into one reused `RaceAbilitySenses` | `HeroAbilityHost` |
| `Hooks/RaceAbilityStatApplier.cs` | Post-pass writing `RaceAbilityEffects` onto driven properties (`Apply` for humans, `ApplyMount` for mounts) | `RaceAbilityHooks.ApplyStats`, `LongDefeatStatHooks.UpdateStats` |
| `Hooks/RaceAbilityVisuals.cs` | Main-thread hero cast visuals (`Burst` with `psys_game_sparkle_a`, `Outline` through guarded `Paint`, `WarCry`) | `HeroAbilityCaster`, `HeroAbilityHost` |

## Seams

`RaceAbilityHooks` merges a soldier's live hero aura and hero-ability buff (`RaceAbilityEffectsMerge.Combine`) and feeds six shared GameModels in campaign and Custom Battle:

| Model | Mode | Calls |
|---|---|---|
| `TaomAgentStatCalculateModel`, `TaomCustomBattleAgentStatCalculateModel` | campaign, Custom Battle | `ApplyStats` (after `TroopRoleHooks.ApplyStats`, before `StaminaHooks.ApplyStats`); `KnockDownResistance`, `KnockBackResistance`, `DismountResistance` (over `base`, before `TroopRoleHooks`) |
| `TaomCombatMechanicsModel`, `TaomCustomBattleDamageModel` | campaign, Custom Battle | `AmplifyDamage` (after career amplification); `ReduceDamage` (after `CreatureBanditDamage`, before `RaceDamageTaken`); `ShrugsOff` (in `DecideAgentShrugOffBlow`) |
| `TaomBattleMoraleModel`, `TaomCustomBattleMoraleModel` | campaign, Custom Battle | `HoldsNerve` in `CanPanicDueToMorale` |

Four other callers query `RaceAbilityHooks`: `CombatMechanicsHooks` (`IsShruggingOff` and `KnockDownResistance` for Hammerhand), `SignatureInstantKill` (`IsShruggingOff`), `TroopRolesModule` (`IsShruggingOff` and `KnockDownResistance` for `PersonalKnockDownFactorOf`) and `LongDefeatEffectsAdapter` (`HasLiveEffects` to pick plain soldiers for affix and boon read-backs).

## What was removed and why (#1727)

Issue #1727 removed the per-soldier timed battle abilities (#730): the per-soldier behaviour tree (`RaceAbilityBehaviorTree`, `RaceAbilitiesMissionLogic`), all 18 race and culture abilities, `Main/_Module/ModuleData/race_abilities/race_abilities.json`, `RaceAbilityDefaults`, the store, activator, ticker, deaths handler, telemetry, `taom.print_race_abilities`, the fear-on-kill and racial fear aura drains, outlines and sparks on common soldiers, the two crush effects `forceCrushThrough` and `holdAgainstCrush` (no shipped ability or aura used them; a JSON file that still names them is read without them), and three MCM options (`Enable Race Abilities`, `Show Ability Messages`, `Race Ability Debug Log`).

The role system (#1690, #1719, #1720; [troop-roles.md](troop-roles.md)) now gives each troop a permanent identity that the player can read, with the cause in his own order. The old abilities cost one behaviour tree for each soldier, told the player nothing, had timers that he could not see, and did the same job a second time. The glow told nobody what the soldier did. The two parts with a use of their own, the block that holds and the berserker who breaks blocks, became timer-free traits (`holdBlock` and `frenzy`) in [Troop Roles](troop-roles.md#steady-block-and-frenzy-1727).

## How a mission ends

`RaceAbilitiesModule` adds zero mission behaviors. At every mission end, `HeroAbilityHost.Clear()` calls `RaceAbilityRuntime.Clear()`, which runs:

1. `Sensor.Clear()`: clears the `MBList<Agent>` scratch buffer and `RaceAbilitySenses`, dropping agent references so the ended mission can be collected.
2. `Visuals.Clear()`: resets `_failureLogged` with no native calls, because agents are being torn down.

## Tests

`TAOM.Tests/Features/RaceAbilities/`: `RaceAbilityServiceTests`, `RaceAbilityEffectsMergeTests`, `RaceAbilityHooksTests`, `RaceAbilityStatApplierTests`, `RaceAbilityTriggerCheckTests`, `RaceAbilitySettingsProviderTests`, `RaceAbilitiesLiveKeyTests` (`psys_game_sparkle_a`) and `RaceAbilitiesWiringTests` (model call sites, module registration, zero mission behaviors, `Clear()` wiring and `Visuals` main-thread and handle guards).

## GitHub issues

- #730: original per-soldier Race Abilities (shipped 2026-10-04).
- #1727: removed per-soldier abilities; kept shared infrastructure; moved steady block (`holdBlock`) and berserker crush (`frenzy`) to Troop Roles.
