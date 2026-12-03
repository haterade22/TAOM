# Party Icon Scale

## Overview

Shrinks the campaign-map party-icon **leader figure, its mount and the pack animal of a caravan** from the vanilla
hardcoded `0.3` scale to an MCM-configurable value (default `0.15` = half). Three Harmony transpilers rewrite the four `0.3f` literals across
`MobilePartyVisual.AddCharacterToPartyIcon`, `MobilePartyVisual.AddMountToPartyIcon` and
`SandBoxViewHelpers+MobilePartyVisualHelper.GetHumanAgentPartyVisual` into a call that reads the live MCM "Map Figure Scale" slider, so the
figures honour a runtime-tunable size instead of the engine constant.

## Why This Exists

On the campaign map the leader figure standing on each party icon felt oversized relative to settlements — the
`0.3` figure scale is large next to town/castle/village meshes. Halving it (people **and** their mount together,
so the rider stays proportional) makes parties read as map tokens rather than dominating the terrain. The value is
a slider rather than a constant because the "right" size is a visual judgement best eyeballed in-game.

This follows the [bannerlordmodding.lt "Scale World Map Entities" guide](https://docs.bannerlordmodding.lt/guides/scale_world_map_entities/),
adapted to the engine's real type name and TAOM's config conventions.

## Architecture

**Design challenge.** The scale is a hardcoded `ldc.r4 0.3` IL literal in a private engine method — there's no
GameModel or virtual to override. The only seam is a transpiler. But a transpiler can't read a runtime config
value directly; it only edits IL. **Solution:** rewrite each `0.3` literal into `call PartyIconScaleConfig.GetScale()`
(a static, parameterless, `float`-returning method) — a stack-neutral swap (`ldc.r4` and the call each push one
float, pop none). `GetScale()` reads the MCM slider each invocation, so a slider change applies on the next icon
rebuild. This is the same "transpiler calls a static" pattern as `CastleAiToggle` in CastleRecruitment.

**Four scale sites in three methods** since Bannerlord v1.5.0, each uniquely
matchable by the instruction that follows the `ldc.r4 0.3`:

| Site | Method (v1.5.x) | Vanilla C# | IL shape | Match rule |
|------|-----------------|-----------|----------|-----------|
| Leader figure | `SandBoxViewHelpers+MobilePartyVisualHelper.GetHumanAgentPartyVisual` | `.Scale(0.3f)` | `ldc.r4 0.3` then `callvirt AgentVisualsData::Scale` | `0.3` immediately before a `Scale` call (`RewriteHumanVisualSite`) |
| Mount | `MobilePartyVisual.AddCharacterToPartyIcon` | `.Scale(item.ScaleFactor * 0.3f)` | `ldc.r4 0.3` then `mul` | `0.3` immediately before `mul` (`RewriteIconSites`) |
| Human world frame | `MobilePartyVisual.AddCharacterToPartyIcon` | `ApplyScaleLocal(0.3f)` | `ldc.r4 0.3` then `call ApplyScaleLocal` | `0.3` immediately before `ApplyScaleLocal` (`RewriteIconSites`) |
| Pack animal | `MobilePartyVisual.AddMountToPartyIcon` | `.Scale(itemObject.ScaleFactor * 0.3f)` | `ldc.r4 0.3` then `mul` | `0.3` immediately before `mul` (`RewritePackAnimalSite`) |

The engine puts the pack animal at (0.3, -0.25) beside the leader. The prefix of `Patch53_PartyIconScalePackAnimal` multiplies that place by
`GetScale() / 0.3`, so a small animal stands as near to a small leader as in vanilla.

v1.5.0 moved the people literal out of `AddCharacterToPartyIcon` into the new helper and hardcoded the third one,
so the feature needs a patch class for each method, all in one category: `Patch53_PartyIconScale` on the original method,
`Patch53_PartyIconScaleHumanVisual` on the helper and `Patch53_PartyIconScalePackAnimal` on the pack animal's. The methods' other `0.3` literals feed animation-speed math
(`… / 0.3f` = `div`) and are not matched. If a site is absent after an engine change, that swap is skipped with a
warning and vanilla `0.3` is preserved; the transpiler never throws (so a Harmony category re-apply cannot crash).
That fail-safe is also how the v1.5.0 relocation shipped silently: Harmony never feeds one method's IL to another
method's transpiler, so the people swap simply stopped and the slider scaled the mount but not the rider.

```
Patch53_PartyIconScale, ...HumanVisual, ...PackAnimal (thin Harmony entries)
        │ delegates IL surgery to
PartyIconScaleTranspiler.Rewrite... ← pure, synthetic-IL tested
        │ rewrites `ldc.r4 0.3` → `call`
PartyIconScaleConfig.GetScale()    ← static the rewritten IL calls
        │ reads + validates
TaomSettings.MapFigureScale        ← MCM slider
```

Coexists with the BannerColorPersistence transpiler on `GetHumanAgentPartyVisual` (v1.5.x): Harmony chains
transpilers on one method, and the two match different instructions (a `0.3f` literal before `Scale` here, the
faction-colour reads there), so neither disturbs the other's site.

## Configuration

| Knob | Where | Default | Range | Notes |
|------|-------|---------|-------|-------|
| **Map Figure Scale** | MCM → TAOM → Map UI → Party Icons | `0.15` | `0.05`–`1.0` | Drives people, mounts and pack animals. Vanilla = `0.30`. Applies on next icon rebuild. |

Validation (`PartyIconScaleConfig.Resolve`): NaN / ±Infinity / out-of-range / null fall back to `Default` (0.15)
via `FiniteFloatValidator`. The slider UI already clamps input to `[Min, Max]`, so the guard only matters for a
hand-corrupted settings JSON; `Resolve` does not log on fallback because `GetScale` runs per icon rebuild and would
spam.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/PartyIconScale/PartyIconScaleConfig.cs` | `GetScale()` (IL call target) + pure validated `Resolve()` + `BesideLeader()` (the pack animal's place) + Default/Min/Max consts |
| `Main/Features/PartyIconScale/PartyIconScaleTranspiler.cs` | IL surgery: the four `0.3` to `GetScale` swaps, fail-safe |
| `Main/Features/PartyIconScale/Hooks/Patch53_PartyIconScale.cs` | Thin transpiler entry on `MobilePartyVisual.AddCharacterToPartyIcon` |
| `Main/Features/PartyIconScale/Hooks/Patch53_PartyIconScaleHumanVisual.cs` | Thin transpiler entry on `GetHumanAgentPartyVisual` |
| `Main/Features/PartyIconScale/Hooks/Patch53_PartyIconScalePackAnimal.cs` | Thin prefix and transpiler entry on `MobilePartyVisual.AddMountToPartyIcon` |
| `Main/Features/TaomSettings.cs` | `MapFigureScale` MCM slider (Map UI/Party Icons group) |
| `Main/SubModule.cs` | `Initialize` of the three patch classes + `PatchCategory` registration |

## Dependencies

- HarmonyLib transpiler; target type `SandBox.View.Map.Visuals.MobilePartyVisual` (`SandBox.View.dll`).
- MCM (`TaomSettings`) for the slider; `FiniteFloatValidator` for validation.

## Tests

| File | Coverage |
|------|----------|
| `TAOM.Tests/Features/PartyIconScale/PartyIconScaleConfigTests.cs` | `Resolve`: valid mid/boundary pass-through; NaN/±Inf/below-min/above-max/null → Default; `BesideLeader` at three scales |
| `TAOM.Tests/Features/PartyIconScale/PartyIconScaleTranspilerTests.cs` | Synthetic IL: people, mount, human frame and pack animal sites swap to `GetScale`; `0.325`/`0.3-before-Div` decoys untouched; labels preserved; null-getScale + missing-site fail-safe |

`TAOM.Tests/Migration/TranspilerSiteBindingTests.cs` feeds the installed engine's IL of all three methods through the helpers.

## How to verify in game

Open a campaign and look at a caravan: the pack animal has the size of a lord's mount and stands close to its leader. Villagers have no pack animal in v1.5.7.

## How-To

**Retune the size:** move the MCM "Map Figure Scale" slider (no rebuild). `0.30` = vanilla parity; `0.05`/`1.0` =
bounds. Because `TaomSettings` is process-cached, the value reads live, but figures only re-render on the next icon
rebuild (e.g., a party moves or composition changes).

## Notes

- Custom TAOM mounts (warg/elephant/spider) need no special handling — the mount swap is `ScaleFactor * GetScale()`,
  so their larger `ScaleFactor` stays proportionally large, just halved.
- Settlements are scaled in the editor, not via code (per the source guide) — out of scope here.

## Changelog

- 2026-12-03: pack animals of caravans, quest caravans and smugglers follow the slider too (#1711). They stood at full size beside leaders of half size.
- 2026-09-14: corrected the Overview, which still described the pre-v1.5.0 shape (one method, one transpiler, two literals) that the Architecture section below it had already moved past.
- 2026-06-24 — Added MCM-configurable party-icon figure scale (default `0.15`, half vanilla `0.30`): `Patch53_PartyIconScale` transpiler rewrites both `0.3f` literals (leader figure + mount) in `MobilePartyVisual.AddCharacterToPartyIcon` to `PartyIconScaleConfig.GetScale()`, reading the new "Map Figure Scale" MCM slider. Issue #297.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/reference/feature-map.md](../reference/feature-map.md)

<!-- backlinks-end -->
