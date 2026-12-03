# GUI & Sprite System

**Status:** Verified in-game (2026-04-14, Gondor campaign). Career button sprite, map bar resource display with tooltip, and shader precompilation all confirmed working.

## Overview

TAOM's UI layer uses Bannerlord's Gauntlet UI framework with UIExtenderEx for injecting into vanilla screens. Sprites are PNG source images compiled into sprite sheets by the game engine. All UI data binding uses the `@PropertyName` / `{DataSourceName}` pattern from Gauntlet XML prefabs backed by `ViewModel` subclasses with `[DataSourceProperty]` attributes.

## Why This Exists

- **Vanilla behavior:** No career screen, no special resource display, no per-faction UI elements
- **TAOM requirement:** Career choice trees, resource tracking on map bar, faction-specific icons
- **Without this feature:** Players have no way to interact with careers or see resource status

## Sprite Pipeline

### How It Works

```
GUI/SpriteParts/ui_taom/<subfolder>/*.png    ← Source PNGs (any resolution)
        ↓ (game engine sprite compiler)
GUI/SpriteData/ui_taom/                      ← Compiled sprite sheets
        ↓ (referenced by)
GUI/TAOMSpriteData.xml                       ← Declares categories + sheet dimensions
        ↓ (loaded at runtime by)
Context.SpriteData.GetSprite("sprite_name")  ← C# or XML Sprite="sprite_name"
```

### Sprite Name = Filename Without Extension

A PNG at `SpriteParts/ui_taom/SpecialResources/taom_gems_icon.png` becomes sprite ID `taom_gems_icon`. Reference it in XML as `Sprite="taom_gems_icon"` or in C# as `Context.SpriteData.GetSprite("taom_gems_icon")`.

### Folder Structure

```
GUI/
├── Brushes/                          ← Brush XML definitions (colors, fonts, states); CareerSystem.xml holds the career brushes
├── Fonts/                            ← Custom fonts
├── PreFabs/                          ← Gauntlet XML UI layouts
│   └── CareerSystem/
│       └── CareerScreen.xml          ← Main career screen prefab (the battle energy bar is injected into Native's AgentStatus prefab at runtime, no prefab of its own)
├── SpriteData/                       ← Compiled sprite sheets (auto-generated)
│   └── FactionMap/                   ← ⚠ NOT sprites — loose PNGs, see the trap below
├── SpriteParts/                      ← Source PNGs (organized by category)
│   ├── Config.xml                    ← Sprite compiler config
│   ├── ui_taom_career_system/        ← The career screen's own sprite category
│   │   └── CareerSystem/             ← career_button_placeholder, career_point_pip(_lit), plus/minus icons, locked_gate_*, Portraits/, Abilities/
│   └── ui_taom/                      ← TAOM's main sprite category
│       ├── TAOM/Encyclopedia/        ← includes clan_diamond_mask.png, the career diamond's shape
│       ├── MapBar/                   ← Map bar icons (existing vanilla overrides)
│       ├── SpecialResources/         ← Special resource icons
│       │   ├── taom_gems_icon.png    ← Erebor (gemstone wheel)
│       │   ├── taom_caster_icon.png  ← Gondor (White Tree coin)
│       │   └── taom_marks_icon.png   ← Rohan (horse coin)
│       └── ... (other subfolders)
└── TAOMSpriteData.xml                ← Master sprite category declaration
```

### ⚠ Trap — `GUI/SpriteData/FactionMap/` is NOT part of the sprite system

The name is actively misleading: `SpriteData/` is where the generator writes compiled sheets, but
the `FactionMap/` subfolder under it holds **loose runtime-loaded PNGs that never touch the bake**.

`Client/Features/FactionMap/Widgets/FactionImageWidget.cs` builds the path itself:
`Path.Combine(modPath, "GUI", "SpriteData", "FactionMap", $"{_imageId}.png")`, and hands it to
`RuntimeSpriteFactory.Acquire`, which calls `TaleWorlds.Engine.Texture.LoadTextureFromPath`. Verified 2026-08-08: **zero** references to
FactionMap in `TAOMSpriteData.xml`, and it is **not** declared in `SpriteParts/Config.xml`, so it is
not a sprite category at all. `PolygonWidget` and `BannerWidget` load the same way. Yotthani's measured cost of this call and the
`Texture.CreateFromByteArray` pin caveat are in
[gauntletui-viewmodel-screen.md](../reference/engine/gauntletui-viewmodel-screen.md).

Consequences, all the opposite of the baked path:

| | Baked sprites (`SpriteParts/<category>/`) | FactionMap (`SpriteData/FactionMap/`) |
|---|---|---|
| Change a PNG | **must** rerun the generator + texture compile | just copy the file |
| Restart law | applies (rebake moves every atlas rect) | does not apply |
| Manifest entry | required, else renders blank | none exists |
| Memory | resident per category with `AlwaysLoad`; else while a screen holds the sheet ("Sheets on demand") | resident while a widget shows the image (#1696) |

Editing these PNGs in the repo alone changes nothing in game: the widget reads `FactionMapPaths.ModulePath`, i.e. the **install**.

**Who shows a picture gives it back (#1696).** `RuntimeSpriteFactory` counts the users of each file. A widget releases in
`OnDisconnectedFromRoot` and when its picture changes; the Custom Battle screen's map previews (`TcbSprites`) when the strip
moves on and when the screen closes. The last one back calls `Texture.ReleaseImmediately`. In the native code (v1.5.7,
`ITexture.Release` at `0x510ED0`, then `0x25F0C0`) that frees the video memory only, on the render thread, and marks the texture as not
loaded. The object stays in the engine's list under its name and folder. The next `LoadTextureFromPath` of the same file finds it,
loads it again and waits for it (`0xA0400`, `0xA25D0`, `0x260480`), so a released picture can come back at any time. Keep each folder in
one store: two stores would not see each other's users of one file.

### Sheets on demand

Two categories have no `AlwaysLoad` (#1712): `ui_loading` (the pictures of vanilla's loading screens, two sheets of 85 MB) and
`ui_taom_bannericons` (TAOM's banner icons, 64 MB and 16 MB). `SpriteSheetHolds` keeps a sheet in memory only while a screen holds it,
and it counts the holders, so a second open screen keeps its icons when the first one closes. Each change writes a line:
`[FactionUI] sprite sheets of ui_taom_bannericons in memory: none -> 1+2, N ms`, and reports the sheets the engine actually loaded
through `IOutcomeLog` (`taom.sprite-sheets.banner-icons`, `taom.sprite-sheets.loading-pictures`).

| Holder | Sheets | Held from, until |
|---|---|---|
| `BannerEditorView` (creation and campaign, themed or vanilla) and the engine's `GauntletBannerBuilderScreen` | both icon sheets | the screen is built, until its `OnFinalize` (`Patch189_BannerIcons`), or `ClientSubModule.OnGameEnd` if the game ends without `OnFinalize` |
| The battle HUD, when the player's hero has a career | the one icon sheet with the career's sigil (`keystone_icon`) | the HUD is built, behind the loading screen, until it closes (`MissionAgentStatusCareerMixin` via `CareerSigilSheetHold`) |
| The loading window, when the player sees one of the category's pictures | the one sheet with that picture | the picture is set, until the next picture (`Patch189_LoadingPictures`) |

**The rule: no holder, no picture, and no log line.** The engine finds the sprite in the manifest, and the sprite's texture is null.
A new place that draws a sprite of one of these categories calls `SpriteSheetHolds.HoldAll` or `HoldSheetOf` before it draws, and
`Release` when it closes. `SpriteSheetWiringTests` fails a sprite name of these categories that is written in a prefab, a brush or
code, a career prefab that binds an icon name, and any type in `SandBox.GauntletUI` or `TaleWorlds.MountAndBlade.GauntletUI` that
starts to use the base game's `ui_bannericons`. It cannot see a name that a new view model builds from a banner's mesh id.

Why the code does not do it the obvious way (v1.5.7, installed DLLs):

- **The icons do not follow the base game's `ui_bannericons`.** The engine never unloads that category after the campaign's banner
  editor: `BannerEditorView.OnFinalize` unloads it only when `_isOpenedFromCharacterCreation` is false, and the constructor sets that
  field to true for the campaign's editor. The culture stage loads it too and never unloads it.
- **The engine's own loading of `ui_loading` names a picture on another sheet.** `GauntletDefaultLoadingWindowManager.LoadImage(index)`
  loads sheet `index` and gives the name of `SpriteParts[index - 1]`. The base game has one picture on each sheet. TAOM has nine on
  two: `SpriteParts[0]` is `ui_loading_10` on sheet 2, and `SpriteParts[1]` is `ui_loading_2` on sheet 1. `AlwaysLoad` hid that.
  `Patch189_LoadingPictureLoad` keeps the engine's pick and skips its load, and `Patch189_LoadingPictureShown` loads the sheet that
  holds the picture.
- **The engine shows only the first two of the nine pictures** (`SetTotalGenericImageCount(SpriteSheetCount)`), as before #1712.
- **A resource refresh keeps the held sheets.** `SpriteData.Reload` keeps the `SpriteCategory` object, loads its sheets again
  (`SpriteCategory.Reload`) and points the new sprites at it. `SpriteSheetEngineTests` runs it.

### TAOMSpriteData.xml

Declares the `ui_taom` sprite category with `AlwaysLoad` — all PNGs in `SpriteParts/ui_taom/` are compiled into this category's sprite sheets automatically.

```xml
<SpriteCategory>
  <Name>ui_taom</Name>
  <AlwaysLoad />
  <SpriteSheetCount>4</SpriteSheetCount>
  <SpriteSheetSize ID="1" Width="4096" Height="4096" />
  ...
</SpriteCategory>
```

If adding many new sprites, increase `SpriteSheetCount` or sheet dimensions.

### The sprite-bake pipeline

*(Decompile-verified 2026-05-31 — `TaleWorlds.TwoDimension.SpriteSheetGenerator.exe` + `.Library.dll`.)*

**A new loose PNG renders blank until it is packed** (observed with `career_point_pip` this session — see the worked example below). Each category's sprite-sheet textures are **baked offline**: `TaleWorlds.TwoDimension.SpriteSheetGenerator.exe` packs the loose `SpriteParts/**.png` into atlas sheet PNGs + a manifest, and the editor's downstream **texture-compile pass** turns those into the loadable `_tex.tpac`. The loose PNGs are the **source**, not what the shipping client loads directly. *(The generator decompile confirms the offline pack flow; the exact editor-vs-shipping launch-time behavior was not independently decompiled — but empirically a loose-only PNG does not render.)*

What the generator reads and writes (verified by decompiling `...SpriteSheetGenerator.Library.dll` → `SpriteEditorDomain.Tick()` + `SpriteDataEditor.Save*`, and by inspecting the live output):

| Stage | Path (per module, **Engine** output mode) |
|-------|-------------------------------------------|
| **Input — sprites** | `<Module>/GUI/SpriteParts/<category>/**.png` (recursive; **max folder depth 8**) |
| **Input: pack config** | `<Module>/GUI/SpriteParts/Config.xml` (a category with no entry gets the defaults, `AlwaysLoad` off; a bake writes the flag from here, so change both files; per-category: `AlwaysLoad`, `EdgeSize`, `PackAllSpritesToUniqueTextures`, `SingleChannel`, `NoAlphaChannel`) |
| **Output — manifest** | `<Module>/GUI/<ModuleName>SpriteData.xml` (e.g. `TAOMSpriteData.xml`) — `<SpriteCategory>` (Name, AlwaysLoad, SpriteSheetCount, per-sheet `SpriteSheetSize`), `<SpritePart>` (SheetID, Name, Width, Height, **SheetX/SheetY**, CategoryName), `<GenericSprite>` (Name → SpritePartName) |
| **Output — packed source sheet** | `<Module>/AssetSources/GauntletUI/<category>_<n>.png` (the bin-packed atlas PNG; this dir is **emptied then rewritten** every run) |
| **Downstream — compiled texture** *(NOT written by the generator)* | `<Module>/Assets/GauntletUI/<category>_<n>_tex.tpac` — a small (~500-byte) descriptor compiled by the editor's **texture-compile pass** that runs *after* the generator (live timestamps: manifest + `AssetSources` PNG at T, `_tex.tpac` ~1–2 min later). |

There is **NO `pack0.tpac`** for UI sprites — UI atlases are per-category `<category>_<n>` pairs (`AssetSources/...png` + `Assets/..._tex.tpac`). (`pack0.tpac` does not exist in the TAOM module at all; an earlier version of this doc was wrong.) The `SpriteSheetGenerator` binary itself writes **only** the manifest + the `AssetSources` PNG (every `SaveSheet` path calls `ImageWriter.WritePng`; it `CreateDirectory`s `Assets/GauntletUI/` but never writes a `.tpac` there) — the `_tex.tpac` is the separate downstream texture-compile. In the editor's normal sprite-generation flow both get produced (which is why running it "just works"); if you ever invoke only the bare generator, the texture compile must also run for the sprite to load.

**Invocation** (CLI; the exe is at `bin/Win64_Shipping_wEditor/TaleWorlds.TwoDimension.SpriteSheetGenerator.exe`):
- No args → packs **all** modules under `Modules/` (default `SourceDirectory=<exe>/../../Modules/`, `OutputType=Engine`, `CollectionType=AllAvailableModules`).
- `SourceDirectory=<full path>` — a `Modules/` folder or a single module dir.
- `OutputType=Engine` (Bannerlord) | `Standalone` (launcher — writes `SpriteSheets/<category>/` instead).
- `CollectionType=SingleModule | AllAvailableModules`.

### Adding a New Sprite

1. Place the PNG in `GUI/SpriteParts/<category>/<subfolder>/your_sprite_name.png` (resize to a sane size first — oversized PNGs corrupt the atlas; see `feedback_sprite_dimensions`). Do NOT hand-edit `TAOMSpriteData.xml` to add the sprite — the generator overwrites the whole manifest, so a hand-added entry (e.g. inventing a new sheet ID) is pointless and can mislead.
2. **Run the sprite generator** (`SpriteSheetGenerator.exe`) — REQUIRED, not optional. It re-packs the loose PNGs and rewrites `<ModuleName>SpriteData.xml` + `AssetSources/GauntletUI/*.png`; the editor's downstream **texture-compile pass** then (re)builds `Assets/GauntletUI/*_tex.tpac` from the new PNG (the generator binary itself does not write the `.tpac` — see the pipeline table). A loose PNG that is never packed renders **blank** in the player client.
3. Reference in XML: `Sprite="<category-path>\your_sprite_name"` (verify the exact registered `<Name>` in `TAOMSpriteData.xml` after regen — see `.claude/rules/gui-ui.md`).
4. Reference in C#: `Context.SpriteData.GetSprite("...")`.
5. **Baked ≠ visible.** A correctly-baked sprite can still render invisibly if the prefab sizes or tints it badly. After regen, verify in-game: widget size large enough to read, `Color` alpha high enough against the background, and a sprite-capable widget (`Widget`/`ImageWidget`/`ButtonWidget` all render `Sprite=`).

**Worked example — `career_point_pip` (career screen, 2026-05-31, TWO distinct causes):**
- **Cause 1 (bake):** the One Ring pip first rendered blank because it was a *new* loose PNG that had never been packed — `Assets/GauntletUI/ui_taom_career_system_1_tex.tpac` + the `AssetSources` sheet had no pip pixels. Running `SpriteSheetGenerator.exe` fixed the bake: the pip landed on sheet 1 at `SheetX=2428 SheetY=1670` (256×256), confirmed by cropping that rect out of the regenerated `AssetSources/GauntletUI/ui_taom_career_system_1.png` and seeing the ring.
- **Cause 2 (render) — the one that survived the regen:** after a correct bake the pip was *still* invisible in-game. Root cause was the **prefab**, not the asset: the pip was drawn at `22×28px` with `Color="#FFFFFF45"` (27% alpha) for the empty state — a thin gold line-art ring at that size/opacity on a near-black node reads as faint embossing. Fix: bump the pip to `38×38` and raise the state opacities (`#FFFFFFFF` taken / `#FFFFFFE0` available / `#FFFFFF78` empty). No regen needed for this — it's prefab-only.
- **Review lesson:** the earlier `/deep-review` + Codex passes verified the manifest *shape* and (wrongly) assumed a runtime-build model + `pack0.tpac`; and the first RCA wrongly concluded "regen will fix the blank pip." Both the asset bake AND the prefab render must be verified, and **only the live game confirms a sprite is visible** — a CLEAN review cannot. Memory: `feedback_sprite_atlas_baked_regen_required`.
- **2026-06-19 follow-up — pip never "lit up" on point-take.** The render fix above raised the empty-state opacity but left all three states on the *same hollow ring*; taken (`#FFFFFFFF`) vs available (`#FFFFFFE0`) was only a ~12% alpha gap, imperceptible. Since Gauntlet `Color` is a multiplicative tint (can't brighten a sprite past its own pixels), the fix needed a brighter *taken* sprite plus a wider alpha gap (`@IsFreeToTake` `#FFFFFF55`, `@IsUnavailable` `#FFFFFF22`) across all 3 tiers of `CareerScreen.xml`. The **first attempt** used a *filled-disc* sprite (`career_point_pip_filled`) — but it both read wrong (user wanted a *brighter ring*, not a disc) **and** rendered blank in-game because the new loose PNG was never baked/synced. That blank was itself diagnostic: when pips were taken the faint rings *disappeared*, proving `@IsTaken` binds correctly and only the asset was missing. **Final fix:** `career_point_pip_lit` — the existing ring brightened toward white + a soft glow halo — for `@IsTaken`; the disc was deleted. Re-confirms the lesson twice over: a hollow ring at +12% alpha "bakes correctly yet reads identical," and a brand-new sprite is blank until the editor bake + sync — visual distinction is a *design* property, and rendering is an *in-game-only* property, neither provable by static review. **Bake completed** via the editor sprite-generation (manifest registers `_lit` on `ui_taom_career_system` sheet 1 at rect (3764,3124); atlas + `_tex.tpac` rebuilt and synced; committed in f221ba37 + 92281887). Deploy footnote: the bare `SpriteSheetGenerator.exe` CLI is awkward for one module — its `CollectionType=SingleModule` branch looks for `Config.xml` under `<dir>\SpriteParts` (missing the `\GUI\`) so it silently no-ops; the working CLI path is `CollectionType=AllAvailableModules` pointed at a folder containing only the target module (e.g. a temp junction to it), and you must let the process run to completion (piping to `Select-Object -First` kills it mid-pack). The editor's own sprite-generation remains the simplest path since it also rebuilds the `_tex.tpac` the bare CLI never writes. **Confirmed working in-game 2026-06-22** (taken pips brighten to the glowing ring; `+`/`-` work). **Restart-after-rebake gotcha:** a re-bake re-bin-packs the whole category, so existing sprites move to new atlas rects (here `plus`/`minus`/`lit` moved while `career_point_pip` happened to stay put). A *running* game holds the pre-bake atlas **texture** but reads the **new** manifest rects on the next screen open → sprites whose rects moved render from empty/garbage texture regions (the `-` button vanished, `+` went dead) while the unmoved one still looked fine. It is not a code/asset bug and a `/deep-review`/`/investigate` is the wrong tool — **fully exit and relaunch the game** so atlas + manifest + tpac reload together. Add "restart the game after a sprite re-bake" to the deploy checklist whenever the bake repositions existing sprites.

### Verifying a sprite (bake + render) — BOTH are required

A sprite has two independent failure modes. Check both; they are diagnosed differently.

**1. Bake — "is the sprite in the compiled sheet?"** (static, scriptable):
- Read the `<SpritePart>` for your sprite in `GUI/<Module>SpriteData.xml`; note `SheetID` + `SheetX`/`SheetY` + `Width`/`Height`.
- Crop that exact rect out of `AssetSources/GauntletUI/<category>_<SheetID>.png` and confirm non-transparent pixels are present:
  ```python
  from PIL import Image
  im = Image.open(r"<game>/Modules/TAOM/AssetSources/GauntletUI/<category>_<SheetID>.png")
  crop = im.crop((X, Y, X+W, Y+H)); crop.save("crop.png")        # then look at crop.png
  print(crop.split()[-1].getextrema())                            # alpha extrema; (0,0) == empty/unbaked
  ```
  If the rect is empty/transparent, the generator has not packed it — re-run the generator.
- Confirm `Assets/GauntletUI/<category>_<SheetID>_tex.tpac` exists. **~500 bytes is normal** — it's a descriptor, not the texture payload, so size is NOT a bake indicator.

**2. Render — "does the prefab actually show it?"** (in-game ONLY):
- Widget large enough to read — a thin line-art sprite at ~22px is effectively invisible.
- `Color` alpha high enough vs. the background — e.g. `#FFFFFF45` (27%) on a near-black node ≈ invisible.
- A sprite-capable widget — `Widget`, `ImageWidget`, and `ButtonWidget` all render `Sprite=`.
- Prefab `Sprite="..."` name exactly matches the registered `<Name>` (case + backslashes, no module prefix) — see `.claude/rules/gui-ui.md`.

Static review (including `/deep-review` + Codex) can confirm bake *shape* but **cannot confirm a sprite renders**. Always flag new-sprite rendering as in-game-only in the commit's `Not-tested:` trailer; never let a CLEAN review imply a sprite will display.

### Deploying a prefab/sprite change for in-game testing

- **Prefab XML** is loaded at runtime (not baked). A normal `./build.ps1` copies `Main/_Module/**` to the game install, or — for a fast prefab-only iteration — copy the single file to `<game>/Modules/TAOM/GUI/Prefabs/<Feature>/<Screen>.xml`. No regen needed for a prefab-only change.
- **A new/changed sprite PNG** must be deployed to the game install AND the generator re-run there (it rewrites the install's `GUI/<Module>SpriteData.xml` + `AssetSources/` + `Assets/`). **Then sync the regenerated manifest + `AssetSources/` + `Assets/` back into the repo** so a later `./build.ps1` doesn't clobber the bake with the stale repo manifest. Verify the sync with `diff` — repo and install `<Module>SpriteData.xml` should be byte-identical.
  - **Sync back ONLY those three (`GUI/<Module>SpriteData.xml` + `AssetSources/` + `Assets/`) — NOT `GUI/PreFabs/`, `GUI/Brushes/`, `GUI/SpriteParts/`, or `ModuleData/`.** An over-broad install→repo sync (copying the whole module or `GUI/` folder) copies the install's (older) prefabs/brushes/JSON back over the repo and silently reverts any uncommitted edits that hadn't been deployed yet. This bit the WotR-momentum bar repeatedly (2026-07-05): the title-reposition, popup side-swap, the clean frame PNG, and even `momentum.json` all reverted and looked "unchanged in-game" because the repo edits had been clobbered by the bake sync. Source (prefabs/brushes/SpriteParts PNGs/ModuleData) flows **repo→install** (via `build.ps1`), never the other way.
  - **Use `pwsh tools/sync_sprite_bake.ps1`** (add `-WhatIf` to preview) — it copies exactly the manifest + the two `GauntletUI` dirs (mirrored) install→repo and touches nothing else, so it can't revert source edits. This is the safe replacement for a manual folder copy.

### Sprite gotchas (consolidated — each links a memory)

| Gotcha | Rule | Memory |
|--------|------|--------|
| Oversized source PNG corrupts the atlas | Resize to the target display size (or a sane power-of-two) before packing | `feedback_sprite_dimensions` |
| Baked ≠ visible | A correctly-baked sprite still renders blank if the prefab sizes/tints it badly — verify in-game (render failure mode above) | `feedback_sprite_atlas_baked_regen_required` |
| Moving a sprite between categories leaves a ghost | Delete the old loose PNG from BOTH repo and game install, then regen — else the old atlas keeps the stale copy | `feedback_sprite_atlas_cleanup` |
| Wrong sprite name renders blank silently | Sprite id = path under the category folder with backslashes, NO module prefix; verify against `<Module>SpriteData.xml` after regen | `.claude/rules/gui-ui.md` |

## Gauntlet UI Architecture

### Binding Model

```
Prefab XML (declarative layout)
    @PropertyName    → ViewModel.[DataSourceProperty] string/bool/int
    {CollectionName} → ViewModel.[DataSourceProperty] MBBindingList<T>
    Command.Click    → ViewModel.ExecuteMethodName()
    Command.HoverBegin/End → ViewModel.ExecuteMethodName()
```

### Screen Lifecycle

```
ScreenManager.PushScreen(new GauntletXxxScreen(...))
    → OnInitialize()
        → new GauntletLayer("name", order)
        → layer.LoadMovie("PrefabName", viewModel)
        → AddLayer(layer)
    → OnFrameTick(dt)  [per-frame update]
    → OnFinalize()
        → layer.ReleaseMovie(movie)
        → viewModel.OnFinalize()
        → ScreenManager.PopScreen()
```

### UIExtenderEx Integration

TAOM uses UIExtenderEx for two types of injection:

**1. ViewModel Mixin** — adds properties/methods to existing ViewModels:
```csharp
[ViewModelMixin("RefreshValues")]
internal class MyMixin : BaseViewModelMixin<TargetVM>
{
    [DataSourceProperty]
    public string MyProperty { get; set; }
    
    public void ExecuteMyCommand() { ... }
}
```

**2. Prefab Extension** — injects widgets into existing XML prefabs:
```csharp
[PrefabExtension("TargetPrefab", "descendant::Widget[@Id='Target']")]
internal class MyPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Append;
    
    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument() { ... }
}
```

## Career Screen UI

### Prefab: `CareerScreen.xml`

The diamond grid of #388, not the earlier expandable pip panels. The prefab declares two visual definitions, `CareerHeaderSlide` and `CareerFooterSlide` (the title bar and the Done button slide in); there is no `ExtendablePanel`.

**Layout** (normal mode; one fixed-width 1720 column, centred):
```
┌──────────────────────────────────────────────────────────────┐
│                       Career (title)                          │
├──────────────────────────────────────────────────────────────┤
│ name, description, │ portrait │ ability icon, name, effects   │  header bar
│ root perk line     │          │                               │
├────────────────────────────────────────┬─────────────────────┤
│ Tier 3  (Requires Level N)             │ Free Points: N      │
│   group name        group name         │ Next point at lvl N │
│   ◇ ◇ ◇ ◇ ◇         ◇ ◇ ◇ ◇ ◇          │ [Retrain (G gold)]  │
│ Tier 2  (Requires Level N)             │ ─────────────────── │
│   ...                                  │ Active Effects      │
│ Tier 1                                 │   keystone lines    │
│   ...                                  │   passive lines     │
├────────────────────────────────────────┴─────────────────────┤
│                           [Done]                              │
└──────────────────────────────────────────────────────────────┘
```

**Key features:**
- Fixed width: 1330 for the tier rows, 20 gap, 340 for the right column, inside the 1720 container. Do not restore `StretchToParent` (see [career-system.md](career-system.md)).
- Each choice is a `ButtonWidget` with `Command.Click="ExecuteToggleChoice"` holding a `TaomCareerDiamondWidget` (`IsTakenState="@IsTaken"`, `IsKeystoneState="@IsKeystone"`). Its children are 78px copies of the baked sprite `TAOM\Encyclopedia\clan_diamond_mask` (category `ui_taom`, 1000x1000), tinted per tier and state: `@IsUnavailable` (dim rim), `@IsForkLocked` (dark red `#6B2E2EFF`), `@IsFreeToTake` (mid rim), `DiamondGlow` (shown by the widget while `IsTakenState`), a 70px `DiamondCentre`, and three state icons (`IconLocked`, `IconFree`, `IconTaken`) using fixed sprites (`StdAssets\lock_closed`, `fs_diamond`, `ec_list_tick`); no career prefab binds `@IconSprite` today.
- The tooltip is the `DiamondTooltip` child (`RenderLate`, shown while the cursor is inside the diamond's rect): `@Description`, `@EffectScopeBadge` gated on `@IsKeystone`, and `@LockReasonText` gated on `@HasLockReason`.
- The pip strip is gone. `CareerSystem\career_point_pip` and `career_point_pip_lit` are still baked into the atlas, but no prefab draws them; the worked examples above ("Adding a New Sprite") are bake history. `CareerSystem\plus_sign_icon` and `minus_sign_icon` survive only as the `CareerSystem.PlusButton` and `CareerSystem.MinusButton` brushes, which no prefab uses either.
- Locked tiers show a text label, not an overlay: `@Tier2RequirementText` and `@Tier3RequirementText` ("Requires Level N"), gated on `@Tier2Locked` and `@Tier3Locked`. Tier 1 has neither. `CareerSystem\locked_gate_*` are baked and unused, and no `locked_chains` sprite exists.
- The right column's Retrain button is a `ButtonWidget` (`Brush="Popup.Done.Button.NineGrid"`) with `IsVisible="@ShowRetrain"`, `IsEnabled="@CanRetrain"` and `Command.Click="ExecuteRetrain"`, whose child `TextWidget` binds `@RetrainText`. `@NextPointText` shows under the points line when `@HasNextPoint`.
- The Active Effects column binds `@ActiveEffectsLabel`, `{KeystoneEffectLines}` and `{PassiveEffectLines}`. It lists the taken keystones' descriptions and the passives of the root choice and of every stored choice, keystones included, summed per effect type and troop class by the rule `CareerPassiveService.RefreshCache` applies to the hero's choices (each stored id once, the root when it is not stored). It shows no `attack_type_mask`: `CareerScreenVM` keys its lines on effect type and troop class only, so a Melee pip and a Ranged pip of one type sum into one line, and a masked root reads `+5% damage` in the panel against `+5% melee damage.` in the header. The counts and the cases are in the "Active Effects panel" known gap in [career-system.md](career-system.md).
- The header bar's left column ends with the root perk line: a `TextWidget` bound to `@RootPerkDescription`, gated on `@HasRootPerk`, in the `CareerSystem.Effects.Passive` brush at font size 17, with no alignment override, so it is centred like the description above it (the brush file reserves the gold `Keystone` brush for lines that change the ability). It is the career's always-held identity perk (the root choice's description), and it has no label because a label would be a new localization key. The bar is a fixed 185 px high. A text-metrics estimate from a review puts the tallest left column at about 120 px for the Latin and Cyrillic languages; Chinese, Japanese and Korean were not measured. The in-game look at height, alignment and colour is owed. `CareerScreenPrefabBindingTests` pins the binding and its `@HasRootPerk` gate.
- Switch mode (`@IsSwitchMode`) swaps the middle area for the career picker: a `ScrollablePanel` over `{EligibleSwitchTargets}`, gated on `@IsBrowsingTargets`, with `@NoTargetsMessage` gated on `@HasNoSwitchTargets`.
- `<Standard.Background />` and `<Standard.DialogCloseButtons />` (`Parameter.DoneButtonAction="ExecuteClose"`) for native look.
- `CareerScreenPrefabBindingTests` (`RequiresGame`) checks that every `@Property` and `Command.*` in the prefab resolves on the VM of its scope.

### Binding Chain

```
CareerScreenVM
├── @ScreenTitle, @DoneLbl, @CareerName, @CareerDescription
├── @HasCareer, @CareerPortraitSprite (CareerSystem\Portraits\<portrait_sprite>)
├── @AbilityName, @AbilitySpriteName (CareerSystem\Abilities\<ability_sprite, else ability template id>), @HasAbilitySprite
├── @FreeCareerPointsText ("Free Points: 5"), @NextPointText, @HasNextPoint
├── @ShowRetrain, @CanRetrain, @RetrainText, ExecuteRetrain()
├── @Tier1/2/3Label, @Tier2/3Locked, @Tier2/3RequirementText
├── @ActiveEffectsLabel
├── {KeystoneEffectLines}, {PassiveEffectLines}, {AbilityEffects} → MBBindingList<CareerAbilityEffectVM>
│   └── @LineText
├── {ChoiceGroupsTier1/2/3} → MBBindingList<CareerChoiceGroupObjectVM>
│   ├── @GroupName
│   └── {Choices} → MBBindingList<CareerChoiceObjectVM>
│       ├── @Description, @IsKeystone, @EffectScopeBadge
│       ├── @IsTaken, @IsFreeToTake, @IsUnavailable, @IsForkLocked
│       ├── @LockReasonText, @HasLockReason
│       ├── ExecuteToggleChoice() (the diamond click)
│       └── ChoiceId (non-binding, used by parent)
├── @IsNormalMode, @IsSwitchMode, @SwitchModeSubtitle, @NoTargetsMessage
├── @IsBrowsingTargets, @HasNoSwitchTargets
├── {EligibleSwitchTargets} → MBBindingList<CareerSwitchTargetVM>
│   └── @PortraitSprite, @Name, @Description, @AbilityName, @ChooseLabel, ExecuteChoose()
└── ExecuteClose()
```

`@IsForkLocked` is true only for an untaken choice refused with `ForkFull`; the other lock reasons dim the diamond through `@IsUnavailable` and speak through `@LockReasonText`. Exposed by the VMs but bound by no prefab: `AbilityLabel` and the int `FreeCareerPoints` on the screen VM, `Name`, `IconSprite`, `KeystoneIconSprite` and `HasKeystoneIcon` on the choice, and `Tier` on the group. The group has no lock property: the screen shows a locked tier through `Tier2Locked` and `Tier3Locked`.

### Career Button on Character Developer

**Status:** Verified in-game (2026-04-14). Dark steel banner sprite with "Career" text overlay.

Injected via `CareerButtonPrefab.cs` → `PrefabExtensionInsertPatch` on `CharacterDeveloper` prefab's `TopPanelParent`. A 220x93 `ButtonWidget` (`Id="TaomCareerButton"`) with `Brush="CareerSystem.CareerButton"` (Default, Hovered, Pressed and Disabled `ColorFactor` styles over the sprite `CareerSystem\career_button_placeholder`, 1024x434 in the atlas); a bare `Sprite=` would have no press state. Visibility gated by `@HasCareer`. A red disc child (`BlankWhiteCircle`, `Color="#C43B2FFF"`) shows `@UnspentPointsText` through the `CareerSystem.Badge.Text` brush while `@HasUnspentPoints`. All three bindings come from `CharacterDeveloperCareerMixin`.

**Opening flow:** `Patch27` Harmony postfix on `ViewModel.ExecuteCommand` catches `"ExecuteOpenCareerScreen"` (the button's only handler: the mixin has none, #971) → calls `charDevVM.ExecuteDone()` to close Character Developer first, and vanilla's close callback plays the click sound `event:/ui/default` → then `GauntletCareerScreen.OpenCareerScreen()` creates the `CareerScreenGameState` and pushes it. The `[GameStateScreen]` attribute on `GauntletCareerScreen` properly deactivates the map bar input layer.

**Critical:** Must close CharacterDeveloper BEFORE pushing career state. Without `ExecuteDone()`, the map bar global layer continues ticking input with invalid context → `IndexOutOfRangeException`.

### Ability energy bar in Battle

The standalone `AbilityHUD.xml` panel, `CareerAbilityHudVM` and the `GauntletLayer("CareerAbilityHUD", 50)` were retired by #382. The replacement is `CareerEnergyBarPrefab`, a `PrefabExtensionInsertPatch` (`InsertType.Child`) into Native's `AgentStatus` prefab, fed by `MissionAgentStatusCareerMixin` (`[ViewModelMixin("Tick")]` on `MissionAgentStatusVM`) and `CareerEnergyBarStateMapper`. See [career-system.md](career-system.md).

## Special Resource Map Bar

**Status:** Verified in-game (2026-04-14). Gondor Caster showing with tooltip on map bar.

### Architecture

Uses `SecondaryInfoItems.Add()` with proper `MapInfoItemVM` objects. A `SpecialResourceSpriteWidget` (extends `IconBrushWidget`) replaces the default icon in the item template to dynamically load the resource's sprite.

```
SpecialResourceMapBarMixin (ViewModelMixin on MapInfoVM, hooks "Refresh")
├── Creates MapInfoItemVM("special_resource", GetTooltipProperties)
├── Adds to SecondaryInfoItems on the first refresh, guarded by Contains (#958)
├── Removes it while the hero has no resource (#977)
├── Updates Value, IntValue, HasWarning on every refresh (every 0.2 s)
└── GetTooltipProperties() → rich tooltip with tier, daily change, earning rates

SpecialResourceIconPrefab (PrefabExtension on MapBar)
└── Replaces IconBrushWidget in BottomInfoBar ItemTemplate
    with SpecialResourceSpriteWidget (dynamic icon loading)
```

**Critical:** The mixin MUST hook `"Refresh"` (the map bar's timed refresh), NOT `"RefreshValues"` (one-time init).

### Tooltip Content

The hover tooltip shows:
- Resource name + amount/cap (title)
- Current tier name + description (if tier active)
- Next tier threshold (if below all tiers)
- Daily change breakdown: income (N towns) vs elite upkeep
- Per-event earning rates: battle, raid, siege, prisoner

## Sprites Needed (Not Yet Created)

| Sprite ID | Size | Count | Used By |
|-----------|------|-------|---------|
| `career_{id}_portrait` | 800x400 | 21 PNGs (`ls` of `SpriteParts/ui_taom_career_system/CareerSystem/Portraits`), used by 46 of the 91 careers (counted 2026-11-04) because new-faction careers reuse portraits; 45 careers have none | CareerScreen header bar |
| `{career_id}_ability` | 256x256 | 49 baked (named effect-icon set from 2026-07-07; see career-system.md); the 42 cloned careers name their root source's icon through `ability_sprite` until their own PNG is baked and the attribute deleted | CareerScreen header bar ability icon |
| `taom_{resource}_icon` | 45x45 | 8 remaining | Map bar resource icons |

The 3 completed resource icons (gems, caster, marks) are in `SpriteParts/ui_taom/SpecialResources/`. The remaining 8 resources need icons generated (ComfyUI at `E:\ComfyUI_windows_portable_nvidia`).

## Key Files

| File | Purpose |
|------|---------|
| `Main/_Module/GUI/PreFabs/CareerSystem/CareerScreen.xml` | Career screen layout |
| `Main/_Module/GUI/Brushes/CareerSystem.xml` | Career brushes (`CareerButton`, `Badge.Text`, `Effects.Title`, `Effects.Passive`, `Effects.Keystone`; `PlusButton` and `MinusButton` are unused) |
| `Main/_Module/GUI/TAOMSpriteData.xml` | Sprite category declaration |
| `Main/Features/FactionUI/Resources/SpriteSheetHolds.cs`, `Client/Adapters/SpriteSheetAdapter.cs` | Sheets on demand: who holds which sheet, and the engine's one-sheet loading |
| `Main/Features/FactionUI/SpriteSheetsModule.cs`, `Client/Features/FactionUI/Hooks/Patch189_*.cs` | Their feature module and patches |
| `Main/Features/CareerSystem/UI/GauntletCareerScreen.cs` | Screen creation + lifecycle |
| `Main/Features/CareerSystem/UI/CareerScreenVM.cs` | Career screen ViewModel (root) |
| `Main/Features/CareerSystem/UI/CareerChoiceGroupObjectVM.cs` | Choice group VM (group name, tier and its choices) |
| `Main/Features/CareerSystem/UI/CareerChoiceObjectVM.cs` | Individual choice VM (taken, free, unavailable, fork-locked state and the lock-reason line) |
| `Client/Features/CareerSystem/UI/TaomCareerDiamondWidget.cs` | The diamond widget: glow, tooltip and keystone tint |
| `Main/Features/CareerSystem/UI/CareerEffectDisplayMap.cs` | Diamond icon, label and Active Effects line format per effect type |
| `Main/Features/CareerSystem/UI/CareerSwitchTargetVM.cs` | One card of the switch-mode career picker |
| `Main/Features/CareerSystem/UI/CareerAbilityEffectVM.cs` | Ability effect and Active Effects line item VM |
| `Client/Features/CareerSystem/UI/CareerEnergyBarPrefab.cs`, `MissionAgentStatusCareerMixin.cs`, `Main/Features/CareerSystem/UI/CareerSigilSheetHold.cs` | Battle energy bar injected into Native's `AgentStatus` prefab and its career sigil sheet hold |
| `Client/Features/CareerSystem/UI/CharacterDeveloperCareerMixin.cs` | Mixin for career button on CharDev |
| `Client/Features/CareerSystem/UI/CareerButtonPrefab.cs` | Prefab injection for career button |
| `Client/Features/SpecialResources/UI/SpecialResourceMapBarMixin.cs` | Mixin for resource on map bar |
| `Client/Features/SpecialResources/UI/SpecialResourcePrefab.cs` | Prefab injection for resource widget |
| `Client/Features/SpecialResources/UI/SpecialResourceSpriteWidget.cs` | Custom widget for dynamic sprite |

## How-To

> Both recipes below are instances of the canonical [Adding a New Sprite](#adding-a-new-sprite) workflow — the same bake (run the generator) + verify (bake-then-render) steps apply. "Launch game — it's automatic" is true ONLY in editor/dev mode, never the player client.

### Add a sprite for a new resource
1. Create PNG icon (recommended 45x45 or higher; resize first — `feedback_sprite_dimensions`)
2. Place at `GUI/SpriteParts/ui_taom/SpecialResources/taom_{resource_id}_icon.png`
3. Set `icon_sprite="taom_{resource_id}_icon"` in `special_resources_config.xml`
4. **Run the sprite generator** (`SpriteSheetGenerator.exe` — see [the bake pipeline](#the-sprite-bake-pipeline)); a loose PNG alone renders blank in the player client. Then [verify bake + render](#verifying-a-sprite-bake--render--both-are-required).

### Add a career portrait
1. Create PNG (800x400; resize first)
2. Place at `GUI/SpriteParts/ui_taom_career_system/CareerSystem/Portraits/career_{career_id}_portrait.png`
3. Set `portrait_sprite="career_{career_id}_portrait"` in `taom_careers.xml`
4. **Run the sprite generator** and [verify](#verifying-a-sprite-bake--render--both-are-required) — same as above.

### Inject a widget into a vanilla screen
1. Create a `PrefabExtensionInsertPatch` class with `[PrefabExtension("TargetPrefab", "xpath")]`
2. Return XML from `GetDocument()` with `@PropertyName` bindings
3. Create a `BaseViewModelMixin<TargetVM>` with `[DataSourceProperty]` for each binding
4. **Prefer bound properties plus prefab injection** to adding items to a vanilla collection property (`SecondaryInfoItems` and others), which `.claude/rules/gui-ui.md` discourages on ownership grounds. If an item must go into such a list, add it on every refresh behind a `Contains` check, never skip the first refresh, and remove it when it no longer applies, as `SpecialResourceMapBarMixin` does (#958, #977)

### Debug UI bindings
1. Check Bannerlord's `rgl_log.txt` for Gauntlet binding errors
2. Property name in XML must EXACTLY match `[DataSourceProperty]` name (case-sensitive)
3. `Command.Click="ExecuteX"` requires a public `void ExecuteX()` method on the ViewModel
4. `{CollectionName}` requires `MBBindingList<T>` — not `List<T>` or `IReadOnlyList<T>`

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/career-system.md](./career-system.md)
- [docs/features/special-resources.md](./special-resources.md)
- [docs/features/war-of-the-ring-momentum.md](./war-of-the-ring-momentum.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/banners-and-heraldry.md](../modding/banners-and-heraldry.md)
- [docs/modding/module-taom.md](../modding/module-taom.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)

<!-- backlinks-end -->
## Changelog

- 2026-12-03 (#1712): `ui_loading` and `ui_taom_bannericons` lost `AlwaysLoad` and load sheet by sheet ("Sheets on demand"). Not seen in game yet.
- 2026-10-15 (#769, root and keystone passives on the screen): The Career Screen UI section now shows the root perk line in the header bar (`@RootPerkDescription`, `@HasRootPerk`) and says the Active Effects column sums the root choice and every stored choice, keystones included. The old known gap is gone. The in-game look at the new line is owed.
- 2026-10-14 (#769): The Career Screen UI section now describes the diamond screen as built: no `ExtendablePanel` and no pip strip, the diamond click is `ExecuteToggleChoice`, `@IsForkLocked` and `@LockReasonText` carry the fork lock, the right column holds Free Points, the next point level, Retrain and Active Effects. Binding chain rewritten from the VMs, the career button is a brush, the battle HUD panel is the energy bar, and the Key Files and Sprites Needed tables were corrected. The Active Effects gaps (keystone and root passives absent; `MountHealth` and `InventoryCapacity` print nothing) are named.
- 2026-07-07 — All 49 career ability icons baked (see career-system.md). Two empirical bake-pipeline findings: (1) **the CLI junction pack works but can be clobbered** — a repo→install deploy fired mid-verification and silently reverted the fresh manifest+atlas to the repo's stale copies (old mtimes preserved, looks like a revert); the fix is bake-then-`sync_sprite_bake.ps1` **in the same breath**, after which any deploy copies identical files. (2) **An editor pass may rebuild only the `_tex.tpac` without re-packing** — mtime the manifest/atlas/tpac trio after any bake: all three must be newer than the newest source PNG, and the tpac must postdate the atlas it compiles. A tpac compiled from a pre-repack atlas renders the old art, not blanks.
- 2026-06-19 — Career-ability pips now visibly light up on point-take: new `career_point_pip_lit` ring sprite (brightened + glow halo) for the taken state, widened alpha gaps on the other states, baked + committed.
- 2026-05-31 — Decompile-verified GUI sprite-bake pipeline documented end-to-end (`SpriteSheetGenerator.exe` inputs/outputs, no `pack0.tpac` for UI atlases, `_tex.tpac` is a separate downstream texture-compile); added "Verifying a sprite (bake + render)" and "Deploying a prefab/sprite change" sections plus the consolidated gotchas table.
- 2026-05-31 — Career-pip blank-render fix established the "two failure modes" rule: a new loose PNG must be packed by the generator (bake) AND the prefab must size/tint it readably (render); baked != visible, only the live game confirms render.
- 2026-04-14 — Career-screen sprite atlas established: dedicated `ui_taom_career_system` category created to stop oversized career images corrupting the main `ui_taom` atlas; portraits 800x400, ability icons 256x256; in-game sprite-path fixes (removed extra `TAOM\` prefix, added `SpecialResources\` prefix).
