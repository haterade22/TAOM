# MCM Layout Fix (Patch41)

## Overview

Repairs the MCM (Mod Configuration Menu) options screen, which rendered every mod's settings vertically inverted on Bannerlord v1.4.x — group headers below their members, members in reverse `Order`, groups in reverse `GroupOrder`. A single Harmony Postfix flips the reversed layout attributes in MCM's embedded prefabs at registration time.

**Scope note:** MCM itself is a BUTR dependency provided via TAOM.Dependencies (`Bannerlord.MBOptionScreen*.dll` + `MCM.UI.Adapter.MCMv5.dll` + the `Bannerlord.MCM` NuGet — see [docs/migration/dr3-maintenance.md](../migration/dr3-maintenance.md)). This feature owns only TAOM's layout fix for it, nothing else.

## Why This Exists

- **Vanilla/engine behavior:** Bannerlord v1.4.0 fixed a long-standing engine bug where `LayoutMethod="VerticalBottomToTop"` actually rendered top-to-bottom (`McmLayoutRewriter.cs:10-12`). TAOM's own loose prefabs were mass-flipped for this regression in `ad836d1`, but that pass grepped only `Main/_Module/GUI/PreFabs/` (changelog archive, 2026-05-29 entry).
- **The gap:** MCM v5.11.4's options-screen prefabs (`SettingsView`, `SettingsPropertyGroupView`, `ModOptionsView`, `ModOptionsPageView`) are authored against the old engine and still carry `LayoutImp.LayoutMethod="VerticalBottomToTop"` — but they ship as **embedded resources** inside `Bannerlord.MBOptionScreen.v1.4.x.dll`, not as loose XML TAOM could patch on disk (`McmLayoutRewriter.cs:12-19`).
- **Without this feature:** the entire settings list renders inverted for every mod's MCM page — headers under members, reversed ordering (`McmLayoutRewriter.cs:14-16`).

## Architecture

### Design Challenge

The obvious tool — a UIExtenderEx `[PrefabExtension]` `PrefabExtensionSetAttributePatch` — is a **silent no-op** here. MCM registers its embedded prefabs through `WidgetFactoryManager.CreateAndRegister(name, XmlDocument)`, which builds them via UIExtenderEx's `LoadFromDocument` reverse-patch — a path that bypasses the `ProcessMovie` step where `[PrefabExtension]` patches are applied (`McmLayoutRewriter.cs:18-23`, `Patch41_McmLayoutFix.cs:17-20`). The first attempt (commit `312e4693`, `Mcm/UI/McmSettingsLayoutPrefab.cs`) used exactly that mechanism and was structurally dead; commit `f23434b0` deleted it and replaced it with the Harmony approach ("the earlier PrefabExtension attempt was a structural no-op" — `f23434b0` commit message).

### Solution Approach

Postfix on MCM's actual load path. The `Func<WidgetPrefab>` that `CreateAndRegister` registers closes over the **same** `XmlDocument` reference and parses it lazily at first screen-open, so mutating the document in the Postfix — before that parse — repairs the layout (`Patch41_McmLayoutFix.cs:12-15`).

- **Exact Harmony target:** `Bannerlord.UIExtenderEx.ResourceManager.WidgetFactoryManager.CreateAndRegister(string, XmlDocument)` — Postfix, category `Patch41_McmLayoutFix` (`Patch41_McmLayoutFix.cs:26-28`).
- **What the rewriter changes:** every `LayoutImp.LayoutMethod` or `StackLayout.LayoutMethod` attribute valued `VerticalBottomToTop` becomes `VerticalTopToBottom` (`McmLayoutRewriter.cs:30-39, 69-91`). `StackLayout.LayoutMethod` is handled defensively — MCM's prefabs use the `LayoutImp.` spelling (`McmLayoutRewriter.cs:33-34`).
- **Scoping:** only prefabs named in `McmLayoutPrefabNames` (`SettingsView`, `SettingsPropertyGroupView`, `ModOptionsView_MCM`, `ModOptionsView`, `ModOptionsPageView`) are touched, case-insensitive with an optional `.xml` suffix — verified against the embedded `MCM.UI.GUI.Prefabs.*.xml` resources; other mods' embedded prefabs pass through untouched (`McmLayoutRewriter.cs:41-62`).
- **Safety:** null-safe, idempotent (re-running flips 0), and the Postfix try/catch-swallows everything: a cosmetic layout fix must never break MCM screen registration (`McmLayoutRewriter.cs:26, 67`; `Patch41_McmLayoutFix.cs:44-49`).
- **Apply timing:** registered in `SubModule.OnSubModuleLoad` (`Main/SubModule.cs:261`), NOT the late `OnGameInitializationFinished` batch: MCM's `ResourceInjector.Inject()` runs at `OnBeforeInitialModuleScreenSetAsRoot`, after every module's `OnSubModuleLoad`, so the Postfix must already be attached by then (`Main/SubModule.cs:254-260`, `Patch41_McmLayoutFix.cs:22-24`).

### Component Diagram

```
MCM ResourceInjector.Inject()  (OnBeforeInitialModuleScreenSetAsRoot)
        |
WidgetFactoryManager.CreateAndRegister(name, XmlDocument)   [UIExtenderEx]
        |
Patch41_McmLayoutFix (Harmony Postfix — thin, logs + swallows)
        |
McmLayoutRewriter.FlipMcmLayout(name, doc)   (pure, static, testable)
        |
mutated XmlDocument → parsed lazily at first options-screen open
```

## Configuration

None — no config file and no MCM toggle. The fix is hardcoded always-on: it corrects a rendering defect with no tuning surface, and it self-scopes (a future MCM build that ships already-correct prefabs flips 0 attributes and the feature is inert).

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/Mcm/McmLayoutRewriter.cs` | Pure XML transform: prefab-name gate + attribute flip; returns flip count |
| `Main/Features/Mcm/Hooks/Patch41_McmLayoutFix.cs` | Thin Harmony Postfix on `WidgetFactoryManager.CreateAndRegister`; delegates to the rewriter |
| `Main/SubModule.cs:254-261` | Applies category `Patch41_McmLayoutFix` in `OnSubModuleLoad` (timing-critical) |

No IoC registration, service interface, or adapter: the rewriter is a static pure function on `System.Xml` types only; the patch resolves `IModLogger` lazily (`Patch41_McmLayoutFix.cs:32-33`).

## Dependencies

- **Bannerlord.UIExtenderEx** — owns the patched `WidgetFactoryManager.CreateAndRegister` and the `LoadFromDocument` reverse-patch that necessitates this approach.
- **MCM v5.11.4** (`Bannerlord.MBOptionScreen.v1.4.x.dll`, via TAOM.Dependencies) — the prefab source being repaired.
- `IModLogger` (Core/Logging) — flip-count info log + failure error log.

## Tests

- `TAOM.Tests/Features/Mcm/McmLayoutRewriterTests.cs` — 17 test cases: flips all 3 reversed ListPanels in a `SettingsPropertyGroupView`-shaped doc; leaves `HorizontalLeftToRight` and already-correct panels untouched; handles the `StackLayout.LayoutMethod` spelling; ignores non-MCM prefab names; accepts a `name.xml` suffix; null doc / null-or-empty name return 0 without throwing; idempotency (second run flips 0); and a 9-row data test pinning the exact scoped name set (incl. case-insensitivity and `SettingsPropertyView` correctly out of scope).
- `TAOM.Tests/Features/CampaignHotPathSettingsProvidersTests.cs`: the tests (`grep -c "\[TestMethod\]\|\[DataTestMethod\]"` on the file prints 46 on 2026-11-15) for the campaign settings providers that read MCM on a hot path (plan 037; `SupplyLinesSettingsProvider` and `CampSettingsProvider` joined for #746, each read every campaign frame). The IL rule, `OnlyTheLazySettingsAccessor_ReadsTheMcmInstance`, has one `DataRow` per provider (56 on 2026-11-15, eight of them from #1168): each resolves `TaomSettings.Instance` only in its private lazy `Settings` accessor, and `NoPropertyGetter_ReadsTheMcmInstanceOutsideALazyAccessor_ExceptTheAllowlist` scans for a getter that reads it anywhere else. The eight #1168 providers have no read-through or container row yet. Thirty-eight of them must resolve from a real DryIoc container (`FieldCommissionSettingsProvider` registers through a delegate and `PartyIconScaleConfig` is static; `HarvestRoadSettingsProvider`, `RecruitmentAlignmentSettingsProvider`, `RedArrowSettingsProvider` and `SettlementServicesSettingsProvider` are registered but have no row). Thirty-three read-through tests sample one to five values to show a live MCM edit applies through the cached reference. The no-MCM fallback is pinned for `QuickActionsSettingsProvider`, `PartyIconScaleConfig`, `CastleRecruitmentSettingsProvider`, `FiefManagementSettingsProvider`, `FireAndTributeSettingsProvider`, `UnlookedForAidSettingsProvider` and `NameplateCullSettingsProvider`. Pattern: `BattleBalanceSettingsProvider` (plan 003).
- `TAOM.Tests/Infrastructure/HotPathSettingsProvidersTests.cs`: the same rule for the settings providers read per blow, per frame or per agent update (plan 031; `RefugeSettingsProvider` joined for #745, `SignatureStrikesSettingsProvider` and the static `CreatureBanditTuning` for #746, the last in the IL rule, with its counting test in `CreatureBanditTuningLiveTests` since it has no instance to construct): the IL rule, a resolve from a real DryIoc container, and a counting stand-in for MCM's own provider that proves each takes the settings object once, keeps it, and still sees a live edit.
- The Harmony Postfix itself is live-game-only (`Not-tested:` trailer in `f23434b0`); success is visible in the log as `[McmLayoutFix] Flipped N VerticalBottomToTop layout(s) in MCM prefab '<name>'`.

## How to React to an MCM Version Bump

1. If the options screen renders correctly and the `[McmLayoutFix]` log lines disappear, the new MCM likely ships corrected prefabs — the fix is inert by design; consider deleting the feature.
2. If the screen inverts again with **no** `[McmLayoutFix]` log lines, the new MCM probably renamed its embedded prefabs: decompile `Bannerlord.MBOptionScreen.v1.4.x.dll`, check the `MCM.UI.GUI.Prefabs.*.xml` resource names, add the new name(s) to `McmLayoutPrefabNames` (`McmLayoutRewriter.cs:44-52`), and add a matching `[DataRow]` to `IsMcmLayoutPrefab_MatchesOnlyTheScopedSet`.
3. If MCM stops loading through UIExtenderEx's `WidgetFactoryManager`, the Postfix target itself is gone — re-research the load path before re-targeting (see the `Research:` trailer on `f23434b0`).

## Settings posture (since #559, 2026-09-11)

This doc is the layout fix above, but it is also where the rules for TAOM's MCM settings surface
live, because nothing else catalogues them (the handbook says so in
[balance-levers.md](../modding/balance-levers.md)). Measured 2026-09-11: `TaomSettings.cs` declares
219 value knobs in 56 groups; `BattleLoadDiagnosticsSettings`, `CrashReportSettings` and
`BlowDiagnosticsSettings` add 14 more.

**Every value knob is read live and carries `RequireRestart = false`.** MCM's
`BaseSettingPropertyAttribute` constructor defaults `requireRestart` to true. With it true, pressing
Done on a changed setting raises "Game Needs to Restart"; Yes saves and quits, and Cancel is an empty
delegate followed by `return` in `ModOptionsVM.ExecuteDone` (decompiled MBOptionScreen v1.4.5), so the
change never reaches `TAOM.json`. It still applies in-session, because the undo stack writes through
to the live instance as the slider moves, which is what makes it look applied until the next launch
reverts it. 166 settings shipped in that state until #559; the player report that exposed it is in
[bandit-management.md](bandit-management.md).

`TAOM.Tests/Features/Mcm/SettingRequireRestartPostureTests.cs` reflects over the four settings
classes and fails on any value attribute without the flag. Some are allowlisted by `Class.Property`,
each with a reason: the three profiler toggles `BattleLoadDiagnosticsSettings.EnableTickProfiler`,
`BattleLoadDiagnosticsSettings.EnableHitchProbe` and `BattleLoadDiagnosticsSettings.EnableMapProfiler` (see below),
`CrashReportSettings.SkeletonBufferGuard` and `CrashReportSettings.MotionMatrixFix`, each read once at the first main menu because it
writes engine code once ([skeleton-buffer-guard.md](skeleton-buffer-guard.md), [motion-matrix-fix.md](motion-matrix-fix.md)). The two CrashReport toggles sat on that list until 2026-09-24 on the
belief that `SubModule.OnSubModuleLoad` read them to decide whether to install the crash patches. It
never could: `GlobalSettings<T>.Instance` is null until MCM's own
`OnBeforeInitialModuleScreenSetAsRoot`, so the read always took its `?? true` fallback. Both are now
read at capture time and apply live. A new setting whose consumer really does bind at process start
goes on that list with its reason, not on a flag alone, and no MCM setting can gate anything in
`OnSubModuleLoad`. The three profiler toggles are such settings: `BattleLoadDiagnosticsSettings.EnableTickProfiler`
(Patch97), `EnableHitchProbe` (Patch98) and `EnableMapProfiler` (Patch101) are each read once per process at the
first game init, where their Harmony category installs or is skipped, so each carries `RequireRestart = true` and an
allowlist entry: turning it on needs a restart. The two mission toggles are read again at each mission start, so
turning either off takes effect from the next mission (the profiler's stops behaviour timing, the probe's stops probe
measuring unless the profiler is on, whose full mode keeps every probe bracket); the map toggle is read again at each
campaign session start, so turning it off stops measuring from the next session. The patches stay until a restart.

**Never flip a compiled default; rename the setting.** MCM persists per property and loads the file
over the compiled default from then on, so a default moved under an unchanged name reaches fresh
installs only. Rename the setting (comment why) and the new default reaches every player; the gate
`python tools/check_mcm_default_flips.py` fails on a flip (#1017), unless it is allowlisted with a
reason. The renamed setting's `HintText` tells the player their saved value was reset and to set
their own again (`.claude/rules/csharp-architecture.md`, "Doc requirement"); the CHANGELOG is for
us, the tooltip is what the player reads.

**A JSON behind an MCM knob is dead.** `GlobalSettings<T>.Instance` is non-null whenever MCM is
loaded, UI opened or not, so a `SettingClamp.Clamp(TaomSettings.Instance?.X, jsonValue, ...)`
fallback never reads the file for that field. This holds on a co-op dedicated server too: MCM is not
loaded there, but `X.Instance` returns the instance built from `taom-server-settings.json`
([server-settings](server-settings.md)), so the JSON is dead there as well. The bandit one was deleted in #559; the twelve other
features shipping the same shape are #561. Fields the UI does not expose still come from the file.

`AiPartySizeSettingsWatcher` is the one subscriber to `BaseSettings.PropertyChanged`; it acts on
`SaveTriggered`, which MCM raises from `SaveSettings`, which the no-restart Done path calls for every
changed settings VM. That is the loop the flag closes.

## Changelog

- 2026-09-11, `2652fe2f` / `37411388` / `2a8ba271` fix(mcm): the settings-posture section above; no change to Patch41. #559.
- 2026-05-30 — `f23434b0` fix(ui): MCM options screen top-to-bottom via Patch41 — Harmony Postfix + pure rewriter + 17 tests; deletes the dead UIExtenderEx attempt. Closes #252.
- 2026-05-30 — `312e4693` fix(ui): first attempt via UIExtenderEx `PrefabExtensionSetAttributePatch` (`Mcm/UI/McmSettingsLayoutPrefab.cs`) — superseded same day; structurally a no-op on MCM's embedded-prefab load path.

## GitHub Issue

- **Issue:** #252 — fix(ui): MCM mod-options screen renders bottom-to-top on v1.4.5
- **Status:** Closed

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/INDEX.md](../INDEX.md)
- [docs/modding/balance-levers.md](../modding/balance-levers.md)
- [docs/modding/module-dependencies.md](../modding/module-dependencies.md)
- [docs/modding/module-taom.md](../modding/module-taom.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)

<!-- backlinks-end -->
