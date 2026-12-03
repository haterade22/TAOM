# Bannerlord save system — SaveableTypeDefiner + SyncData (Phase 6)

> **One process, traced from the decompile** (`TaleWorlds.SaveSystem`, v1.4.5): how a feature persists state across
> save/load — the two mechanisms (`CampaignBehaviorBase.SyncData` for behavior state, `SaveableTypeDefiner` +
> `[SaveableField]` for custom classes) and the **base+localId collision gotcha** that has crashed TAOM. Many TAOM
> features persist here (SpecialResources, CultureConversion, Messengers, careers). Part of the phased engine study.

## WHAT it is

Two complementary mechanisms:
1. **`SyncData`** — a `CampaignBehaviorBase` reads/writes its own fields to the save via an `IDataStore`. The
   simplest path; needs no type registration for primitives, strings, lists of primitives, and already-registered
   types.
2. **`SaveableTypeDefiner` + `[SaveableField]`/`[SaveableProperty]`** — register a *custom class/struct/enum* so the
   serializer can persist instances of it (when a behavior wants to save a custom store object, not just primitives).
3. (And `MBObjectBase` objects — Monster/Item/Character/etc. — are saved by **`MBGUID`** using the `RegisterType`
   typeId from [Phase 5](object-system-mbobjectmanager.md), a *separate* id space from `SaveableTypeDefiner`.)

## HOW it works

### `CampaignBehaviorBase.SyncData(IDataStore dataStore)`
A behavior overrides `SyncData` and calls `dataStore.SyncData("unique_key", ref _field)` for each field to persist.
`IDataStore` is bidirectional (`IsSaving` true on save / false on load), so the same code path serializes both ways.
Works for primitives, strings, `List<>`/`Dictionary<>` of primitives, and any type the serializer knows (registered
types + `MBObjectBase`). **This is the default TAOM persistence path** — most features just `SyncData` a few fields
and need no `SaveableTypeDefiner`.

### `SaveableTypeDefiner` (SaveSystem.cs:1046) — register custom saveable types
```
protected SaveableTypeDefiner(int saveBaseId) { _saveBaseId = saveBaseId; }      // base id (ctor)
protected void AddClassDefinition(Type type, int saveId, …)                       // SaveSystem.cs:1123
    => new TypeDefinition(type, _saveBaseId + saveId, …);                         // ← real id = base + localId  ⭐
protected void AddEnumDefinition(Type type, int saveId, …)                        // :1167
protected void AddBasicTypeDefinition / AddStructDefinition / ConstructGenericClassDefinition …
// override the Define* virtuals to declare your types:
protected internal virtual void DefineClassTypes()   // :1066 — AddClassDefinition calls go here
protected internal virtual void DefineEnumTypes()    // :1082
protected internal virtual void DefineStructTypes / DefineContainerDefinitions / …
```
A mod subclasses `SaveableTypeDefiner(<base id>)`, overrides `DefineClassTypes()` (etc.), and calls
`AddClassDefinition(typeof(MyStore), <localId>)`. The serializer then knows how to save `MyStore`. The class's
**fields are tagged `[SaveableField(n)]`** (SaveSystem.cs:134) / properties `[SaveableProperty(n)]`, where `n` is the
field id *within that class*.

### ⚠️ The base+localId collision gotcha (confirmed at the source)
The actual registered id is **`_saveBaseId + saveId`** (SaveSystem.cs:1114/1125/1131). So a definer with base `B`
using localIds `1..N` occupies ids `B+1 .. B+N`. **If two definers' `(base+localId)` ranges overlap, the ids collide
→ a hard crash at `Module.Initialize`** (duplicate save-id). TAOM's convention: **bases step by 100**, so each
definer owns a ~100-id window — and a definer's localIds must stay within its window (don't let `localId` reach the
next definer's base offset). See the [lesson](../../reviews/lessons/state-lifecycle-save.md) for the exact convention and the
worked collision (CareerQuest base `726900701` + localId 1 = `726900702` = FormationPreset base `726900601` + localId
101 — adjacent bases only 100 apart, so a localId of 101 spills into the next window). **When adding a new
SaveableTypeDefiner: pick a fresh base ≥100 past the last one, and keep localIds well inside the window.**

## WHY it's shaped this way

`SyncData` keeps the common case trivial (a behavior just lists its fields). The `SaveableTypeDefiner` id space is
*global* across all mods + vanilla, so each definer must carve a non-overlapping range — the `base + localId` scheme
lets a mod claim a block (the base) and number within it (localId). The split from the `MBObjectManager` typeId
space (Phase 5) is because `MBObjectBase` objects are referenced by `MBGUID` (they live in the registry), whereas
`SaveableTypeDefiner` types are plain serialized objects.

## TAOM relevance + gotchas
- **Default path = `SyncData` primitives/strings.** TAOM features routinely avoid a `SaveableTypeDefiner` by storing
  **composite strings** (e.g. SpecialResources `heroId:resourceId`, CultureConversion composite-string store,
  PendingMessenger primitive-dict) and `SyncData`-ing those — simpler + no base-id management. Prefer this when the
  state is expressible as primitives.
- **A `SaveableTypeDefiner` is only needed for a custom class/struct/enum** you must serialize directly. Then: unique
  base (≥100 past the last), `[SaveableField(n)]` on each field, localIds inside the window. **Collision = crash at
  Module.Initialize**, not a soft failure.
- **One `SyncData` string over 32,763 UTF-8 bytes corrupts the save at write time.** v1.5.5
  `SaveContext.SaveStringTo` writes the entry length as `(short)(4 + UTF-8 bytes)`, so a longer string wraps and the
  save no longer loads (the v2.0.9 momentum incident, `docs/reviews/rca-momentum-save-corruption-2026-07-07.md`).
  Sync any payload that can grow through `SyncDataChunker.SyncChunks` (`Main/Core/Persistence`), as the momentum
  and War Chronicle behaviors do. Lesson: `docs/reviews/lessons/gamemodels-services.md`.
- **The elephant needs no SaveDefiner** (it's battle-only state) — confirmed in the [ADOD_Beasts comparison](../adod-beasts-architecture-and-taom-port.md); ADOD_Beasts's SaveDefiner persists the *wolf* (`_acquiredWolfId`). A creature-*troop* with no campaign state needs nothing here.
- `OnGameLoaded`/`SyncData` mutations on heroes/settlements must follow the entity-state-matrix rule
  (`.claude/rules/csharp-architecture.md`) — load-path mutation is destructive; guard it.
- New saveable validation: TAOM has no engine-level guard against base-id collision — discipline is on the author +
  the lesson. There's no build-time validator for this (unlike moduledata refs). `PresetSaveableTypeDefinerTests.BaseId_UniqueAcrossDiscoverableDefinersInTaomAssembly` fails the test run on a duplicate base id, and `SaveDefinerCollisionDetector` (CoopInterop) reports shared base ids at runtime. The detector compares base ids only, so a base+localId overlap stays on the author.

## Performance: what a save costs [yotthani]

Measured by yotthani in game and on an offline save bench (MithrilForge `docs/engine/perf.md`, sections K2 and
`save-no-forced-gc`, v1.5.3, 2026-10-02 to 2026-10-04; v1.5.4: not re-checked). One save of 145,000 to 152,000
objects.
- **`SaveContext.Save` takes 2.6 to 2.9 s**, all of it a frozen frame. It allocates about 1.72 GB to write about
  106 MB, and under the default workstation GC 66 to 72 % of that time is collections; the work alone is about
  0.5 s.
- **Server GC brings a save to about 1.05 s** in game (8 heaps, at about 1.5 GB more RAM), but the GC mode is
  fixed at runtime start: it can be set only in the starting exe's `.exe.config` (for BLSE,
  `Bannerlord.BLSE.Launcher.exe.config`), never by a mod. In a large battle (Black Gate, 500 against 500, 03.10.,
  measured in game) it cost no FPS (differences within plus or minus 4 %, inside the spread of hand-played runs) and
  halved the GC stall (7.6 to 9.5 ms a second down to 3.8 to 5.2), with private RAM 1.4 to 1.7 GB higher
  (`perf.md`@0a2f4761 lines 1090-1112; one run per state, v1.5.3).
- **The workstation variants were no help.** The same save work under non-concurrent workstation GC took 2.8 to
  4.4 s with pauses of 2.2 to 3.9 s (the longest 1.2 s), worse than the default concurrent mode's 2.3 to 3.5 s; only
  server GC reached 0.5 to 0.95 s (`perf.md` lines 1026-1032, same save work with only the runtime configuration
  changed, v1.5.3).
- **The hitch after a save is vanilla's forced collection:** `Game.OnSaveCompleted` calls
  `Common.MemoryCleanupGC()`, a blocking collection: 313 and 286 ms about a second after the save under server
  GC; under workstation GC, Gen-2 collections of 835 and 872 ms came 5 to 6 s after an instrumented save, likely
  the same call. Removing it is worse: the runtime collects the same garbage later, longer (535 ms) and with
  about 2 GB more RAM in between. Vanilla's other forced collections on game state changes are in
  [battle-load-diagnostics.md](../../features/battle-load-diagnostics.md) (`OnPushState`, `OnPopState`).
- **A faster rewrite measured offline was slower in the game** [yotthani, MithrilForge
  `docs/engine/for-taleworlds/bannerlord-engine-findings.html`@d09f44a4, section "Saving: allocation volume and a
  blocking collect", measured, game 1.5.5 per the header, timings mostly 1.5.3 and 1.5.4]: "A rewrite of the hot
  paths was byte-identical and 23-35 % faster in an offline bench, but slower inside the game (cause not found); we
  dropped it." The source gives no reason, so TAOM draws one conclusion only: a save-path rewrite needs an in-game
  measurement before its offline result is believed (TAOM's reading). The same section also says "Skipping or
  deferring the final collect moved the pause to later."
- **What fills a fresh TAOM save** [TAOM-verified, v1.5.7, `python tools/inspect_sav.py <save> --types` on a v2.0.42 campaign of day 0]:
  132.39 MB, 176,795 objects and 123,763 containers. The largest types are the hero relations (`Dictionary<long,int>`, 5,313 tables with
  503,767 entries, 24.28 MB, 20.1 % of the object and container bytes), `StanceLink` (44,025 objects, 24.17 MB, 20.0 %, all empty),
  `EquipmentElement` arrays (11.48 MB, 9.5 %) and `Hero` (5,824 objects, 9.69 MB, 8.0 %). The table of a late campaign is not read yet.
  The empty links can be left out: [save-slimming.md](../../features/save-slimming.md) (#1713).
- **Save bytes are not deterministic** [yotthani, MithrilForge `docs/engine/perf.md`@ea7a7bfb lines 997-1002, observation
  on yotthani's PC, game 1.5.3; the lock claim is not re-checked by TAOM]: string ids depend on the order the parallel workers reach
  `AddOrGetStringId`, so two saves of one state differ. Compare a save-path patch in sequential mode or after a
  load, never byte for byte.
- **A save loaded offline without its load callbacks gives every `TextObject` a hash of 0** [yotthani, same lines,
  151,902 objects, game 1.5.3: `CollectObjects` 3.5 s instead of 0.2 s; those timings are not re-checked by TAOM]. TAOM read the
  mechanism on v1.5.7 [TAOM-verified, `TextObject.cs:64-76, 164-168, 264-267`]: the private parameterless constructor sets
  `_internalId = 0`, the public constructor takes `_internalIdCounter++`, the `[LoadInitializationCallback] OnLoad` assigns a
  fresh id, and `GetHashCode()` returns `_internalId`. The game runs the callbacks through `loadResult.InitializeObjects()`
  (`Game.cs:171`). A tool that deserializes a save without that call gets every `TextObject` in one hash bucket. Any TAOM
  save bench that loads outside the game must run the callbacks first.
- **ButterLib may replace the engine's container rule.** `Bannerlord.ButterLib.Implementation.1.5.1.dll` in `TAOM.Dependencies` holds
  `SaveSystem.Patches.TypeExtensionsPatch`, a prefix on `TaleWorlds.SaveSystem.TypeExtensions.IsContainer(Type, out ContainerType)`
  that returns false after its own rule (generic type to its definition, then Array, `IDictionary`, `IList`, `Queue`);
  `SaveSystemSubSystem.Enable` (`:33-48`) installs it [TAOM-verified, v1.5.7 ilspy of the shipped DLL]. UNVERIFIED: that this
  implementation is the one loaded on v1.5.7 and that the subsystem is on by default (one `Harmony.GetPatchInfo` log in game
  settles it). The v1.5.7 engine rule returns `CustomList` (5) for `MBList<>` and `CustomReadOnlyList` (6) for `MBReadOnlyList<>`;
  ButterLib's prefix returns `List` (1) for both, because `MBReadOnlyList<T> : List<T>` and `MBList<T> : MBReadOnlyList<T>`; what
  that changes in a save is not measured. yotthani reports that a yotthani prefix forcing the game's rule back made saving twice
  as slow in game (`HoN/VanillaTuning/Integration/SaveFastPatch.cs@c45d8374:109`, 04.10.2026, game 1.5.3) and that an offline
  bench without ButterLib "is not the game" (`HoN/SaveBench/Program.cs`, option `--no-butterlib`). Before a save-path patch or
  bench, check who else patches `IsContainer`.
- **`HashSet<T>` is not a save container.** The v1.5.7 `ContainerType` enum is `None, List, Dictionary, Array, Queue, CustomList,
  CustomReadOnlyList`, and `IsContainer` matches `Dictionary<,>`, `List<>`, `MBList<>`, `MBReadOnlyList<>`, `Queue<>` and arrays only;
  ButterLib's prefix would not match a `HashSet<T>` either [TAOM-verified, v1.5.7 ilspy]. yotthani's statements that such a member
  "silently corrupts the load" (RingSystem specification, `HoN/RingSystem/Docs/RING_SYSTEM_SPECIFICATION.md@c45d8374:326`; the
  SupplyLines design says the same of a `[SaveableField]`) carry no measurement. Persist a `List<T>` and rebuild the set. TAOM has
  no saved `HashSet`: Grep of `Main/**/*.cs` found none on a `[SaveableField]` or `[SaveableProperty]` line (or the line after), and
  no `SyncData(..., ref x)` target declared as one (two scans, 56 and 50 names; a property or a non-`ref` form is not covered).
  `BannerExclusionService` keeps a `HashSet<string>` in memory but copies it to a `List<string>` before `SyncData`
  (`Main/Features/BannerInjection/BannerExclusionService.cs`:8, 33-45).

## One unexplained load hang across a build change [yotthani, single report, cause not found]
yotthani's probe notes (`docs/smithing/2026-11-06-probe-teil2abc-ergebnis.md@c45d8374`, "Alte Saves hängen") say a save made on
TAOM_Map 2.0.34 and game build 125053 hung when loaded on build 125270 (v1.5.6.125270, line 3; the note names no version for 125053) with TAOM_Map 2.0.36, installed since 04.11.2026:
the main thread sat in an engine PInvoke at the log line `Ticking map scene for first initialization`, memory grew from 9 to 15 GB,
and the process was killed after 10 minutes. New campaigns on the same build loaded in 50 ms. The note says the hang lies before any
mod code (SmithingExtended is not the cause) and calls the old probe saves probably unusable. One save, a module list with many foreign
mods, no cause found. TAOM has not reproduced it, and no TAOM doc mentions that log line. The check is a pre-2.0.36 save loaded on
current trunk; if it hangs, it is a TAOM_Map migration problem.

## The native boundary
The save *serializer* is largely managed (`TaleWorlds.SaveSystem` — `IDataStore`, `TypeDefinition`,
`DefinitionContext`); it walks tagged fields + registered types and writes the save blob. The objects it serializes
may reference native resources (an `MBObjectBase`'s `MBGUID`), but the persistence machinery is managed C#.

## Evidence (file:line, v1.4.5)
- `TaleWorlds.SaveSystem.cs`:1046 (`SaveableTypeDefiner`), 1052 (ctor `_saveBaseId`), 1123-1126 (`AddClassDefinition` → `_saveBaseId + saveId`), 1129-1135 (`AddClassDefinitionWithCustomFields`), 1167 (`AddEnumDefinition`), 1112 (`AddBasicTypeDefinition`), 1062-1100 (`Define*` virtuals), 134 (`SaveableFieldAttribute`).
- TAOM precedent + the collision rule: the [lesson](../../reviews/lessons/state-lifecycle-save.md); ADOD_Beasts's `ADODBeastsSaveDefiner` (the wolf) in the [ADOD_Beasts comparison](../adod-beasts-architecture-and-taom-port.md).
- `CampaignBehaviorBase.SyncData(IDataStore)` — the per-behavior persistence override (TAOM features override it widely).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/INDEX.md](../../INDEX.md)
- [docs/modding/id-cheatsheet.md](../../modding/id-cheatsheet.md)
- [docs/reference/engine/issue-and-quest-system.md](./issue-and-quest-system.md)

<!-- backlinks-end -->
