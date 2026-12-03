# Siege Trebuchets (Defender)

## Overview

Adds trebuchets to the list of siege engines defenders can construct on the campaign-map siege UI. In vanilla, only attackers can build trebuchets; defenders are limited to ballistas and catapults. This feature grants equal trebuchet access to defenders.

## Why This Exists

- **Vanilla behavior:** `DefaultSiegeEventModel.GetAvailableDefenderSiegeEngines` yields only Ballista/FireBallista/Catapult/FireCatapult. The attacker ranged list adds Trebuchet on top.
- **TAOM requirement:** Minas Tirith and other major LOTR strongholds should be able to return long-range fire when besieged. A Gondor defender lobbing stones back at an invading Mordor army matches the source material.
- **Without this feature:** Defenders are out-ranged by attacker trebuchets, making heroic defensive holds (Helm's Deep, Minas Tirith) feel underpowered on the campaign map.

## Architecture

### Design Challenge

The defender engine list is hardcoded in a C# iterator method on `DefaultSiegeEventModel`. Not data-driven via XML (`siegeengines.xml` only defines engine *properties*, not availability). No configuration knob exists.

### Solution Approach

Standard TAOM GameModel override pattern (ADR). `TaomSiegeEventModel` inherits `DefaultSiegeEventModel`. For this feature it overrides `GetAvailableDefenderSiegeEngines`; the list itself comes from `ISiegeEngineAvailabilityService.GetDefenderEngines(hasFirePerks)`, which returns `DefenderSiegeEngineKind` values that the model maps to `DefaultSiegeEngineTypes`. The model has one more override, `GetSiegeEngineHitChance`, which belongs to the [siege clock](siege-clock.md) (the shots of an AI camp at a wall). All other methods (attacker ranged, ram, tower, sally-out roster) fall through to base behavior.

Perk gating for `FireBallista`/`FireCatapult` is preserved — the override reproduces vanilla's `HasPerk(Stonecutters || SiegeEngineer)` check. `Trebuchet` is yielded unconditionally (no perk gate), mirroring how vanilla exposes it to attackers.

### Component Diagram

```
SubModule.OnGameStart
        |
campaignStarter.AddModel(new TaomSiegeEventModel(ISiegeEngineAvailabilityService, SiegeClockService, IPlayerControlQuery))
        |
TaomSiegeEventModel : DefaultSiegeEventModel
        |
override GetAvailableDefenderSiegeEngines(PartyBase party)
  -> asks SiegeEngineAvailabilityService, yields Ballista, [FireBallista], Catapult, [FireCatapult], Trebuchet
        |
MapSiegeProductionVM (vanilla) populates defender dropdown
```

## Configuration

None. Trebuchets are unconditionally available to every defender. To change this to a per-culture or per-settlement gate, make `SiegeEngineAvailabilityService` read a JSON/XML config, but that is a non-goal for the current scope.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/Siege/Models/TaomSiegeEventModel.cs` | GameModel override: the perk check and the kind-to-engine mapping (and the wall hits of the siege clock) |
| `Main/Features/Siege/SiegeEngineAvailabilityService.cs` | Which engines a defender gets (`ISiegeEngineAvailabilityService`) |
| `TAOM.Tests/Features/Siege/SiegeEngineAvailabilityServiceTests.cs` | Unit tests for that list |
| `Main/SubModule.cs` | Registers the model in `OnGameStart` |
| `docs/reference/gamemodel-registry.md` | Entry in the GameModel overrides table |

## Dependencies

- `TaleWorlds.CampaignSystem.GameComponents.DefaultSiegeEventModel` (base class)
- `TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultPerks` (for fire-variant perk checks — preserves vanilla gating)
- `TaleWorlds.Core.DefaultSiegeEngineTypes` (static engine type registry, populated at game init)

## Tests

The engine list is unit tested: `SiegeEngineAvailabilityServiceTests` covers the perk and no-perk lists, the always-present Trebuchet, and the absence of ram and siege tower. The model itself has no unit test, because `DefaultSiegeEngineTypes.Trebuchet` resolves via `Game.Current.DefaultSiegeEngineTypes._siegeEngineTypeTrebuchet`, which is null in unit test context.

**Manual verification:**
1. Start a campaign, join a kingdom.
2. When an allied settlement is besieged, travel inside.
3. Open siege management UI. Confirm **Trebuchet** appears in the defender engine dropdown alongside Ballista and Catapult.
4. Construct it and verify it fires during the siege.

## How To Change the Defender Engine List

Edit `Main/Features/Siege/SiegeEngineAvailabilityService.cs`. Each `yield return` adds one engine; a new engine also needs a `DefenderSiegeEngineKind` value and a case in `TaomSiegeEventModel.Resolve`. Candidates available in `DefaultSiegeEngineTypes`: `Ballista`, `FireBallista`, `Catapult`, `FireCatapult`, `Onager`, `FireOnager`, `Bricole`, `Trebuchet`, `FireTrebuchet` **(avoid: engine getter bug returns non-fire Trebuchet field)**.

## Known Issues

- **`FireTrebuchet` is broken in current Bannerlord** — the getter returns the non-fire Trebuchet backing field. Do not yield it or players get duplicated Trebuchet entries. Re-check in a future Bannerlord update.
- Global scope: every defender everywhere gets trebuchets, not just Gondor. If this feels unthematic for, e.g., steppe castle defenders (Rhûn), convert to a culture-gated service.

## Changelog

- 2026-05-13 — Fixed `TaomSiegeEventModel` NRE (#134): garrison defenders have null `party.MobileParty`, so the unguarded `HasPerk(...)` chain threw on every garrison siege-defense calculation; added `?.HasPerk(...) == true` short-circuit matching vanilla's null-perk semantics.
- 2026-04-20 — Added `TaomSiegeEventModel` (extends `DefaultSiegeEventModel`) yielding `Trebuchet` to defenders in `GetAvailableDefenderSiegeEngines`, preserving vanilla fire-variant perk gating; `FireTrebuchet` skipped due to the getter bug. Registered in `SubModule.OnGameStart`.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/INDEX.md](../INDEX.md)

<!-- backlinks-end -->
