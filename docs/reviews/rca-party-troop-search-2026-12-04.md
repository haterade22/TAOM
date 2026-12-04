# RCA: the party screen troop search (#1731), 2026-12-04

One HIGH that repeats a recorded cause, found by three deep-review lenses (Data flow, Engine behaviour, XML) before the commit, plus two MEDIUM and several LOW findings from the outside pre-review (Gemini) and the lenses. No player saw any of them. All are repaired; the HIGH has a gate that fails on a new text box with no recorded guard.

## Findings

| # | Sev | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|---|
| 1 | HIGH | The letters typed in a search box also fired the party screen's hotkeys: Q and E take or give all troops, A and D all prisoners, P and Escape cancel, Enter commits. Typing "axe" (the doc's own test step) gave away every troop in the party. | Gauntlet input | The design read the view models (`PartyVM`, `PartyCharacterVM`) and the prefabs, and never opened the screen that hosts them, `GauntletPartyScreen.OnFrameTick`, which polls its keys with no focus test. The builder took the inventory screen's search box as the model and did not see that vanilla guards it by hand (`GauntletInventoryScreen.OnFrameTick` :45). The doc then promised "letters do not trigger the screen's hotkeys" with nothing behind it. | Patch192 turns the layer's keys off for the frame while it `IsFocusedOnInput` (`PartySearchKeysBindingTests` pins the engine's reset). `TextBoxHotkeyGuardGateTests` lists every TAOM prefab with a text box, an `EditableTextWidget` or a subclass, and the guard of its screen, so a new box fails until its author answers the question. |
| 2 | MEDIUM | The in-game check manifest had `fixed_in = ""` and no `[[check]]`, so `ingame_verdict.py` stopped with exit 2 and `RepoManifestGateTests` went red. | tooling | Written as a list of a person's looks, without reading the manifest loader. | One `Outcomes.Pass` line (`taom.party-search.filter`) and a valid manifest; the judge was run on written logs (feature absent, a fault, an old build). |
| 3 | MEDIUM | A test read `DataSourceProperty` through `GetCustomAttributes`, which runs the attribute's constructor; on the reference stubs of the CI build that throws. | test categories | Recorded in `lessons/testing-qa.md`; the sibling tests already read the attribute as metadata. | The test reads `CustomAttributes` (metadata only) and now also pins each bound property's type and setter. |
| 4 | LOW | The row flag bound to `IsHidden` had a public setter, so the widget's own visibility changes (a dragged row) wrote back into it. | Gauntlet binding | Recorded in `lessons/localization-ui.md` ("A VM property bound to IsHidden or IsVisible is get-only"). | Get-only flag; `PartySearchPrefabTests` asserts no public setter. |
| 5 | LOW | The mixin listened for a replaced list that `PartyVM` never replaces, and the doc gave TAOM's Shadowfax patches as the reason. | dead code, doc | The design assumed a rebuild without reading who assigns the lists (only the constructor, `PartyVM.cs:1903-1906`). | Deleted; the doc states the real writers. |
| 6 | LOW | Two catch blocks left the side's query set or hid rows on a fault, against the doc's fail-open sentence. | error path | The fail-open sentence was written for the design, not checked per catch. | A fault clears the side's query and shows all its rows; the doc names what each fault does. |

## Second wave

Lenses 1, 3, 4 and 6 and a blind Gemini re-review read the fixed tree. No new HIGH. Three findings changed the fix:

- The first gate matched only `<EditableTextWidget` and missed two boxes that are subclasses: `TAOMEncyclopediaBar.xml` (TAOM's `FrontEndEditableTextWidget`) and `ArmyComposition.xml` (vanilla's `IntegerInputTextWidget`). Both screens already guard their keys. `GauntletLayer.IsFocusedOnInput` counts a subclass (`FocusedWidget is EditableTextWidget`), so the gate now matches the subclass names and lists both.
- The first Patch192 skipped the original and copied its three lines that are not key handling, which an engine update could change without notice. It now turns the layer's keys off for one frame and lets the original run; `PartySearchKeysBindingTests` pins the engine's per-frame reset and that every key read goes through the layer.
- Search now ignores accents: 240 troop names in 10 files of `ModuleData/troops` have one (lord, notable and wanderer files not counted) (`[Rhûn]`, `[Lothlórien]`), and "rhun" found none of them.

## Repeats of a recorded cause

- Finding 1 repeats the supply order screen's review (`docs/reviews/rca-supply-search-2026-09-13.md` finding 8, #587), where TAOM took vanilla's `IsFocusedOnInput` rule for its own screen, and "Read the View and its hotkeys before claiming a UI has no action" (`lessons/localization-ui.md`, 2026-09-28). Neither record reached a screen that TAOM extends but does not own. The gate above is new: it reads every TAOM prefab, owned screen or not.
- Finding 3 repeats `lessons/testing-qa.md` (a TaleWorlds attribute constructor run by `GetCustomAttributes` on the stubs). No new gate: the CI stub run is the check, and it fails on the pattern.
- Finding 4 repeats `lessons/localization-ui.md` (IsHidden write-back). No machine check for a public setter on every `IsHidden` binding; the nearest is this feature's prefab test. `no issue:` a general binding scan needs the view model type for each prefab binding, which no tool maps today.

## Why each reviewer missed these

- The builder (this session) wrote the mixins from the view models and the prefab, and the tests only for the pure match rule; finding 1 lives in a third file no step opened.
- Gemini's pre-review found 2, 3, 5, 6 and the stale parity wording, and listed the hotkey question under "unverified": no engine code is sent to an outside model.
- Lenses 2, 5 and 7 each found finding 1 on their own: the brief for lens 2 asked about the screen's input code directly.

## Feedback memories to codify

None beyond the lessons entry: the rule is "a text box needs its screen's key guard", now a gate.
