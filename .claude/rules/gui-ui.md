---
paths:
  - "Main/**/*Mixin*.cs"
  - "Main/**/*Prefab*.cs"
  - "Main/**/*Widget*.cs"
  - "Main/**/*VM.cs"
  - "Main/**/*ViewModel*.cs"
  - "Client/**/*Mixin*.cs"
  - "Client/**/*Prefab*.cs"
  - "Client/**/*Widget*.cs"
  - "Client/**/*VM.cs"
  - "Client/**/*ViewModel*.cs"
  - "Main/_Module/GUI/**"
---

# GUI / UI / Sprite Rules

A new or changed screen also passes the [Gauntlet screen checklist](../../docs/reference/gauntlet-screen-checklist.md)
in game: empty, many and long-text states, disabled reasons, a way out, consistency with vanilla.
No unattended driver reaches a campaign screen or moves a pointer. A "look in game" or "hover it in game"
line below that you cannot do goes in the commit body's `Not-tested:` trailer and stays owed on the issue
(`triage-needs-ingame`); it is never written as seen.
## Sprite AND Brush References

Before writing ANY `Sprite="X"` in XML or `GetSprite("X")` in C#:

Use the exact registered name, with no module prefix: a PNG at `SpriteParts/ui_taom/CareerSystem/foo.png` is `CareerSystem\foo`, NOT `TAOM\CareerSystem\foo`. Find the `<Name>` in `Main/_Module/GUI/TAOMSpriteData.xml`. Gate for `Sprite=` in a prefab or PrefabExtension: `PrefabSpriteTests` (vanilla and runtime sprites count). `GetSprite("X")` in C# is not gated, so check that name by hand.

**Why:** Sprite="TAOM\CareerSystem\career_button_placeholder" failed silently (blank button, no crash, no log) because the registered name was "CareerSystem\career_button_placeholder". This class of bug is invisible without in-game testing.

**Brushes and attributes.** Gauntlet drops an unknown `Brush=`, `Brush.<Property>` or widget attribute silently. Run `PrefabExtensionBrushTests`, not a grep (a brush in a vanilla file TAOM replaces whole never loads). Gates: `EveryGuiPrefabBrush_IsDeclaredByAModule`, `EveryGuiPrefabBrushProperty_NamesABrushProperty`, `EveryPrefabAttribute_NamesASettableWidgetProperty`. In a shipped prefab delete a failing attribute: players never saw it apply. In new markup fix it and look in game.

### Adding a NEW sprite (not just referencing an existing one)

A loose PNG plus a hand-added manifest entry renders blank. Run the bake pipeline in [gui-sprite-system.md](../../docs/features/gui-sprite-system.md), verify both the bake and the in-game render, and say so in the `Not-tested:` trailer.

## GUI Prefab Clones Go Stale Across Engine Versions

TAOM ships full `<Prefab>` clones of many vanilla prefabs. Vanilla renames widget attributes between versions; a stale clone keeps the old one and the widget silently mis-renders. A prefab clone goes stale across versions: diff it against the installed vanilla `Modules/{SandBox,SandBoxCore,Native}/GUI/Prefabs/<same-name>.xml` (`diff -w --strip-trailing-cr <vanilla> <taom>`) before editing and after an engine bump; gates and method in [gui-prefab-clones.md](../../docs/reference/gui-prefab-clones.md). Only the running game confirms a prefab renders.

A clone can also stop consuming an engine signal with every attribute still valid: moving the `Sprite` off the widget the engine writes `Color` / `AlphaFactor` / `ColorFactor` to (vanilla's `SettlementNameplateItemWidget`) leaves those writes with nothing to draw, because `Widget.Render` never passes them to children. TAOM's nameplate redesign lost relation colour and plate transparency this way for five months (#591). When a clone re-parents visuals, list what the engine writes on the original element and make a custom container widget consume it: `docs/features/settlement-nameplate-relation.md`.

## UIExtenderEx PrefabExtension Safety

Before injecting into ANY vanilla prefab container:

1. **Research the target container** — decompile vanilla code that accesses the container's children
2. **Check for hardcoded indexing** — does vanilla code do `children[i]` with a fixed index?
3. **Check for typed iteration** — does vanilla code cast all children to a specific type?
4. **Check for count assumptions** — does vanilla code assume `children.Count == N`?

If ANY of these are true: **do NOT inject children into that container**. Use bound `[DataSourceProperty]` on a ViewModel mixin + inject into a DIFFERENT container that's safe.

**Why:** any data-bound `ListPanel` whose contents vanilla indexes by position is unsafe to grow.

`PrefabInsertPositionTests` fails a Child insert without its own Index or not on `/Children`, and an Append or Prepend on `/Children`.

**Safe pattern:**
```
[ViewModelMixin] → [DataSourceProperty] bindings
[PrefabExtension] → inject widget into a NON-data-bound container, bind to mixin properties
```

**Hover targets:** a `HintWidget` relays only its parent's hover, and `EventManager.CollectEnableWidgetsAt` enters a child only when it is enabled and the pointer is inside its own `AreaRect`. So a hint's parent must be enabled and lie inside every ancestor's rectangle (no offset past a parent's edge), with `DoNotPassEventsToChildren` when it has enabled children. Pin the shape with a structural test and hover it in game (`docs/reviews/lessons/localization-ui.md`, #877). `PrefabHintParentGateTests` fails any in-code prefab hint whose parent sets `DoNotAcceptEvents="true"` (#910, the third repeat).

**Discouraged, on ownership grounds:**
```
mapInfo.SecondaryInfoItems.Add(new MapInfoItemVM(...))
```
A mod mutating a vanilla ViewModel collection it does not own can have its addition dropped without warning: `MapInfoVM.CreateItems()` calls `OnFinalize()` on every item, `Clear()`s both `PrimaryInfoItems` and `SecondaryInfoItems`, and re-adds only vanilla's nine. Anything a mixin added is gone. In v1.4.8 and v1.5.5 that method is called from exactly one site, the constructor (`MapInfoVM.cs:138`), before any mixin exists, so the hazard is real in shape but dormant in practice. If you add anyway, do it on every refresh behind `Contains`, so a rebuilt list gets the item back, and remove it when it no longer applies, as `SpecialResourceMapBarMixin` does (#958, #977). Never skip the first refresh: `MapBarVM.Initialize` runs it before the view loads and the next one comes 2 s later.

## Custom GauntletLayer Input Wiring

When adding a custom `GauntletLayer` overlay that contains interactive widgets (buttons, click bindings, drag handles) to **either** a `ScreenBase` (via Harmony postfix on `OnInitialize`) **or** a `MissionScreen` (via `MissionView.OnMissionScreenInitialize`, `MissionLogic` overlay attach, or any other feature-overlay attach path), the layer MUST call `_layer.InputRestrictions.SetInputRestrictions(...)` after construction or it paints but never registers with the screen's input dispatcher — mouse clicks pass through. Pair with `_layer.InputRestrictions.ResetInputRestrictions()` in the teardown path before `RemoveLayer`.

**In a battle, pass `(false, InputUsageMask.MouseButtons)`, never the parameterless call** (#970). The defaults are a visible cursor and all input: a visible cursor stops vanilla attack and block (`MissionMainAgentController` runs them only while it is hidden) and turns the camera into an edge scroll. Put `DoNotAcceptEvents="true"` on every non-button widget of the prefab, because any widget that accepts events wins the mouse buttons from the scene layer. Note that with the cursor hidden the engine pins it to the screen centre, so a battle overlay button can be clicked only while another view shows a cursor (the Esc menu).

The input dispatcher does not distinguish between `ScreenBase` and `MissionScreen` hosts for this purpose. Both require explicit input registration. Display-only overlays with zero interactive widgets (no `ButtonWidget`, no `Command.Click`, no `AcceptEvents`) are the only exception; verify with grep before claiming it.

**Correct pattern (MissionScreen overlay via MissionView):**
```csharp
public override void OnMissionScreenInitialize()
{
    base.OnMissionScreenInitialize();
    _vm = new MyOverlayVM(...);
    _layer = new GauntletLayer("GauntletLayer", zOrder, false);
    _layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.MouseButtons); // ← REQUIRED; cursor stays hidden
    _layer.LoadMovie(prefabName, _vm);
    MissionScreen.AddLayer(_layer);
}

public override void OnMissionScreenFinalize()
{
    if (_layer != null)
    {
        _layer.InputRestrictions.ResetInputRestrictions();  // ← REQUIRED before Remove
        MissionScreen?.RemoveLayer(_layer);
        _layer = null;
    }
    base.OnMissionScreenFinalize();
}
```

A `ScreenBase` overlay does the same in an `OnInitialize` postfix and an `OnFinalize` prefix, with the parameterless call.

**Do NOT** also set `IsFocusLayer = true` on a parasitic overlay, which steals Esc/Tab/hotkey focus from the live vanilla screen underneath. `IsFocusLayer = true` is appropriate ONLY for full-screen replacements (`GauntletCareerScreen`, `GauntletFiefManagementScreen`), where the layer IS the screen. For overlays, the parent widget in the prefab should have `DoNotAcceptEvents="true"` so non-button areas pass clicks through to vanilla.

A sibling that works by hotkey is no proof its mouse path works (`rca-companiontactics-overlay-input-2026-05-25.md`).

A text box stops its screen's hotkeys while it has the focus (`IsFocusedOnInput`; on a vanilla screen, a prefix that turns the layer's keys off for the frame, as Patch192 does). A subclass of `EditableTextWidget` is a text box too. Gate: `TextBoxHotkeyGuardGateTests`.

## ViewModel Binding Rules

- `@PropertyName` in XML must EXACTLY match `[DataSourceProperty]` name (case-sensitive)
- `Command.Click="ExecuteX"` requires a public `void ExecuteX()` method
- `{CollectionName}` requires `MBBindingList<T>`, NOT `List<T>`
- Every `[DataSourceProperty]` that is set must have a corresponding XML binding — unused properties are dead code
- C# that writes a TaleWorlds-owned ViewModel property (`SelectedIndex`, a selector, any `Selected*`):
  `gui-vm-properties.md`, loaded with Mixin, VM and Rebuilder files. Read it by hand in a patch or hook.

## File Conventions

| File Type | Location | Naming |
|---|---|---|
| Prefab XML | `Main/_Module/GUI/PreFabs/<Feature>/` | `<ScreenName>.xml` |
| ViewModel | `Main/Features/<Feature>/UI/` | `<Name>VM.cs` |
| Mixin | `Client/Features/<Feature>/UI/` (TAOM.Client registers every UIExtenderEx extension, ADR-013; `ClientIsolationGateTests` fails one in TAOM.dll) | `<Target>Mixin.cs` |
| Prefab extension | `Client/Features/<Feature>/UI/` (same rule) | `<Feature>Prefab.cs` |
| Harmony patch that names a TAOM.Client type | `Client/Features/<Feature>/Hooks/` (the patch index reads both assemblies; harmony-patches.md "Patch Organization") | `Patch<N>_<Target>.cs` |
| Custom widget | `Client/Features/<Feature>/Widgets/` (TAOM.Client, ADR-013; `ServerLoadGateTests` fails a new widget in TAOM.dll) | `<Name>Widget.cs` |
| MapView, map navigation element, map conversation provider | `Client/Features/<Feature>/`, behind a core interface with a null version (ADR-013) | `<Name>MapView.cs` |
| Map-scene visual service (entities on MapScreen.MapScene) | `Client/Features/<Feature>/` with the source's relative path, behind the core interface with a `Null<Name>` registered by the feature's IoC and replaced in `TaomClientComposition` (ADR-013) | `<Name>VisualService.cs` |
| MissionView, `[DefaultView]` view, visual order provider, CustomBattle game manager, WinForms window | `Client/Features/<Feature>/` with the source's relative path (TAOM.Client, ADR-013; a new one in TAOM.dll fails `ServerLoadGateTests`) | the type name; a MissionView is a `[DefaultView]` the engine builds (never added through `AddTaomBehavior`, which runs after the screen registers views: #970); other types sit behind a core interface with a null version (`IAutonomousMovementController`) |
| Source sprites | `GUI/SpriteParts/ui_taom/<Feature>/` | `<sprite_name>.png` |
