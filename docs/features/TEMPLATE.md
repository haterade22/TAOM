# Feature Name

## Record

- **Who asked and decided:** a role or public handle, the date and the words; `unknown` when no source says.
- **Where this lives:** this file; while the work is unpushed, also its branch, checkout and machine (drop them once it is on trunk).
- **Open:** owed checks and undecided points, or `none`.
- **Dead ends:** what was tried and why it failed, or `none`.
- **Next step:** one action, `undecided`, or `none`.

What, why, how and when are in Overview, Why This Exists, Architecture and Changelog. Update this section after each result, not at the end.

## Overview

What this feature does in 2-3 sentences. What gameplay behavior does it change or add?

## Why This Exists

The problem this feature solves. Be specific: reference vanilla Bannerlord behavior, Middle-earth lore requirements, or gameplay gaps.

- **Vanilla behavior:** What Bannerlord does by default
- **TAOM requirement:** What we need instead and why
- **Without this feature:** What goes wrong (crashes, immersion breaks, gameplay issues)

## Architecture

### Design Challenge

What makes this non-trivial? API limitations, engine constraints, sealed types, etc.

### Solution Approach

How the feature is structured. Which Bannerlord extension points are used (GameModel override, CampaignBehavior, Harmony patch, etc.) and why.

### Component Diagram

```
config_file.json/xml
        |
  ConfigProvider (loads data)
        |
    Service (core logic)
       / \
      /   \
Model/Behavior  Adapter
(engine hook)   (TaleWorlds API wrapper)
```

## Configuration

### Config File: `Main/_Module/ModuleData/<path>`

Description of the config format and what each field controls.

| Field | Type | Description |
|-------|------|-------------|
| `exampleField` | string | What it does |

### Current Values

Table of current configuration values with notes explaining the choices.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/<Name>/Service.cs` | Core logic |
| `Main/Features/<Name>/IService.cs` | Service interface |
| `Main/Features/<Name>/Behavior.cs` | CampaignBehavior or GameModel |
| `Main/Features/<Name>/<Name>Module.cs` | Feature module: DI, patches and models it declares |
| `Main/Adapters/IXxxAdapter.cs` | Adapter interface |
| `Main/Adapters/XxxAdapter.cs` | TaleWorlds API wrapper |
| `Main/_Module/ModuleData/<config>` | Configuration data |

## Dependencies

- `IServiceName` (Core/Feature): what it provides
- `IAdapterName` (Adapters): what TaleWorlds API it wraps

## Tests

- `TAOM.Tests/Features/<Name>/ServiceTests.cs`: N tests covering [summary]
- `TAOM.Tests/Features/<Name>/BehaviorTests.cs`: N tests covering [summary]
- A campaign behavior declared by a feature module also needs its co-op row in `docs/features/coop-interop.md` (gated table or "Deliberately NOT gated"); `CoopGateDocCoverageTests` enforces it. Behaviors that predate the test are listed in its `Baseline` and still need classifying; behaviors added by hand in `Main/SubModule.cs` are not checked by the test but still need a row.

## How to verify in game

**Preconditions:** new campaign or existing save, whether a restart is needed, the MCM toggle, the module set.

1. One exact `taom.*` command or UI action, then the `[Check]` line, log line or report field that proves pass or fail, written by the code before the first test (Mike, 2026-10-31). Add a manifest in `tools/ingame_checks/` when an issue exists. A result only a person can see says so.
2. Next step, same pairing.

An unreachable step is reported with the command tried and the unmet precondition. Never mark it verified through another path.

## How to [Common Operation]

Step-by-step guide for the most common modification (e.g., "How to add a new race", "How to add a new culture", "How to change X threshold").

1. Step one
2. Step two
3. No code changes needed / Code changes required in X

## Performance

_Optional section: include only if there are meaningful performance considerations._

Description of any optimizations, caching, or performance-sensitive patterns used.

## Changelog

Dated, feature-sliced history (newest first). Add a bullet here whenever the feature changes; the commit bodies, which `/release` gathers into `CHANGELOG.md`, are the chronological log of record.

- YYYY-MM-DD: summary of the change to this feature.

## GitHub Issue

- **Issue:** #NNN: [title](link)
- **Status:** Closed / Open
