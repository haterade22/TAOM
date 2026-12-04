# Dynamic shadow motion fix

## Overview

With Shadow Type "Static and Dynamic", a soldier who leaves the picture and comes back can be drawn with wrong motion vectors for one
frame, which shows as a short smear when a temporal anti-aliasing method, DLSS or motion blur is on. This feature rewrites two blocks
(39 changed bytes in one 139-byte write) of `TaleWorlds.Native.dll` in memory, once, at the first main menu, so that only views that
also store the matrix (scene views and reflections, flag 0x20) stamp a mesh with the frame number, and every other view treats it as
not new. MCM: CrashReport page, group "Master", "Dynamic Shadow Motion Fix", **default OFF**, restart needed. Issue
[#1707](https://github.com/haterade22/TAOM/issues/1707); the fault and its evidence are in
[dynamic-shadows-and-posed-meshes.md](../reference/engine/dynamic-shadows-and-posed-meshes.md), "An engine fault: old motion vectors".

## Why This Exists

- **Vanilla behavior:** every view that draws a mesh writes the frame number into `mesh+0x1D0` (`0x61DE4`), but only a view with flag
  0x20 (scene views and environment reflections; flag test at `0x61DEA`, matrix stores from `0x61DEF`) writes the previous-frame matrix
  at `mesh+0x160`. The test at `0x61D64` reads "stamped in this frame or the last one" as "the previous matrix is valid". At Shadow Type 2
  a soldier outside the picture is still drawn by a shadow view, so he keeps a fresh stamp and an old matrix, and `motion_vector.rsh` uses
  that matrix for one frame when he returns. At Shadow Type 1 the stamp is old and the matrix is reset correctly, unless a shadow-casting
  local light draws him (not traced).
- **TAOM requirement:** the maintainer asked for the engine fault to be fixed (#1707) after the investigation found it. The fix is an
  option, not a default, until the look in game and the render time of a large battle have been checked live.
- **Without this feature:** the player keeps the workaround, Shadow Type "Static Only".

## Architecture

### Design Challenge

The code is inside a native function TAOM does not own, so there is no Harmony target. The bytes have to be found by pattern, proved to be
the expected ones, and left alone on any doubt. The fix replaces two blocks in one 139-byte write (the 100 bytes between them are written
back as scanned, so 39 bytes change), with no external code block:

1. **The "new" test** (28 bytes at `0x61D64` on v1.5.7): in a view with flag 0x20, keeps the engine's answer (new when `cl` bit 0 is set
   or the stamp is neither this frame nor the last one); in every other view, clears the answer to "not new" (the value those views get in
   a normal frame), so no extra draw work is added.

```
old: F6 C1 01 75 15 8B 93 D0 01 00 00 3B D6 74 07 8D 46 FF 3B D0 75 04 33 C0 EB 02 B0 01
new: 8B C6 2B 83 D0 01 00 00 83 F8 01 0F 97 C0 0A C1 41 F6 C6 20 75 06 33 C0 0F 1F 40 00
```

2. **The stamp block** (11 bytes at `0x61DE4` on v1.5.7): reorders the engine's three instructions so only views with flag 0x20 write the
   frame stamp. Both jumps end at `0x61E0D`: the old one passes the four matrix stores, and the new one passes the stamp as well.

```
old: 89 B3 D0 01 00 00  45 84 F6  74 1E    mov [rbx+1D0h], esi / test r14b, r14b / je +1Eh
new: 45 84 F6  74 24  89 B3 D0 01 00 00    test r14b, r14b / je +24h / mov [rbx+1D0h], esi
```

The first block is safe because of who reads the "new" mark. It selects the offset of the previous frame (`0x31FC45`), the buffer bound to
vertex slot t72 (`0xD4546`) and whether two items merge into one draw (`0xD7516`). The processor never reads memory through that offset.
Only shaders with `SYSTEM_WRITE_MOTION_VECTORS` use it: shadow views mask that flag out (`0x3268FB`, `0x324B1C`), the G-buffer pass needs
flag 0x20 (`0xD4C12`), and the forward pass removes it (`0x26B935`). A mesh that is "not new" without a drawn position in the last frame
also exists in the engine today: the second view of a mesh's first frame. Portraits and the inventory draw through scene and tableau
views, which have flag 0x20 (`0x34AD66`).

Checked outside the game on v1.5.7: the pattern occurs once in the file; no branch from outside lands inside either changed block (long
branches are checked by the installed-binary test, and the engine's three own short jumps stay inside the first block); an emulator
compared 15,360 states of old and new code (256 flag bytes, six view flags, ten stamp ages) and found equal results in a view with flag
0x20, and never stamped, never new and the same register and flag-byte results in every other view.

#### Alternatives

- **Reordering the stamp block alone (11 bytes at `0x61DE4`):** refused because every mesh that only a view without flag 0x20 draws (a
  shadow view, a local light, the interface) would count as new in each frame. The engine then binds two more buffers for each such draw
  (`0xD44C0`), and it no longer merges two equal neighbouring meshes into one instanced draw when their "new" marks differ (`0xD750E`).
- **Letting every view store the previous-frame matrix:** refused because it fails when a shadow view runs before the main view.

### Solution Approach

`MotionMatrixFixModule` (a `TaomFeatureModule`, no Harmony patch) installs in `OnPhase(MainMenu)`. MCM settings are null in
`OnSubModuleLoad`, and the engine joins all mesh registration of a frame before the next application tick, which this hook runs inside,
so no thread is inside the patched bytes while they change. It reuses `ISkeletonBufferMemoryAdapter` (`GetModuleBase`, `Read`, `PatchCode`;
one of the adapter files that write native memory), `PeSectionTable` and `EngineSignatureCache`. A new adapter would be one more file that writes
engine memory, which `NativeWriteCode_LivesInTheWriterAdapterFilesOnly` refuses until it is on its list.

**The install** (`MotionMatrixFixService.Install`) runs once, never throws, and routes every exit through one helper that writes both a
`[MotionMatrix]` line and an `IOutcomeLog` check line (`taom.motion-matrix.install`, key `""`, manifest `tools/ingame_checks/1707.toml`):

| Step | `[MotionMatrix]` line | Outcome |
|---|---|---|
| Dedicated server | `OFF: dedicated server, nothing is drawn` | `skip` (`reason=dedicated-server`) |
| MCM toggle off (the default) | `OFF: setting off (MCM Dynamic Shadow Motion Fix)`; no memory is touched, no scan runs | `skip` (`reason=setting-off`) |
| Module, headers, `.text` | `OFF:` with which read failed | `fail` (`reason=module-not-loaded`, `headers-unreadable`, `headers-invalid`, `no-text-section`, `text-unreadable`) |
| Pattern matches nothing | `OFF: not found`, and a build that differs gets nothing written | `fail` (`reason=not-found`) |
| Pattern matches twice | `OFF: found twice` | `fail` (`reason=found-twice`) |
| The changed byte order is already there | `OFF: already changed by another module`, nothing written | `skip` (`reason=already-changed`) |
| `PatchCode` returns `NotWritten` | `OFF: write failed` (the bytes changed after the scan or the write failed, engine code unchanged; WARNING) | `fail` (`reason=write-failed`) |
| `PatchCode` returns `Unknown` or throws | `OFF: state unconfirmed` (ERROR), restart the game | `fail` (`reason=state-unconfirmed`) |
| Outer exception | `OFF: the install threw <Type>: <Message>` (WARNING) | `fail` (`reason=install-threw`) |
| `PatchCode` returns `Written` | `ON: site=0x61D64 scanMs=... scan=scanned` or `cached` | `pass` (`site=0x61D64 scan=scanned` or `cached`) |

Nothing is written unless the pattern matched once: counted by a full scan of this engine file, or confirmed at the cached address from an
earlier full scan of the same file. `PatchCode` compares the scanned site bytes with live memory before writing and reads back after.

**The signature** (`MotionMatrixFixSignature`) is 183 bytes with four wildcard bytes (the 4-byte distance of a call between the two
blocks, which a rebuild moves). It runs from the load of the view's flags and the frame number, through both blocks and the 100 bytes
between them, to the four 16-byte stores of the previous-frame matrix at `[rbx+160h]` to `[rbx+190h]`. Every fixed byte is an opcode, a
register or a field offset of the mesh, so a build that only moves the function is still patched and a build that changes the routine
matches nothing. The changed shape has its own pattern, searched only when the original matched nowhere.

### Component Diagram

```
MotionMatrixFixModule
  MainMenu -> IMotionMatrixFixService.Install
                |
       MotionMatrixFixService
       Signature (pure) + Lines (pure)
         |                |                 |
  ISkeletonBufferMemoryAdapter  IMotionMatrixFixSettingsProvider  IOutcomeLog
  (kernel32, shared with the    (CrashReportSettings.Instance)    ([Check] lines)
   skeleton buffer guard)
  EngineSignatureCache (shared address cache)
```

## Configuration

MCM, CrashReport page, group "Master":

| Setting | Default | Restart | Read |
|---|---|---|---|
| Dynamic Shadow Motion Fix | off | yes | once, at the first main menu |

It falls back to off when MCM has no instance. It is excluded from the co-op settings fingerprint in `CoopSettingsRelevance` (a
presentation setting: it changes how this client draws, never what is simulated), and it has an entry in the restart allowlist of
`SettingRequireRestartPostureTests`.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/MotionMatrixFix/MotionMatrixFixModule.cs` | Registrations, install at MainMenu |
| `Main/Features/MotionMatrixFix/MotionMatrixFixService.cs` | The install decisions, their order, and `[Check]` outcome reporting |
| `Main/Features/MotionMatrixFix/MotionMatrixFixSignature.cs` | The 183-byte patterns, `Resolve` (returning `SiteBytes`), and `Rewrite` |
| `Main/Features/MotionMatrixFix/MotionMatrixFixLines.cs` | Every `[MotionMatrix]` log line's wording |
| `Main/Features/MotionMatrixFix/IMotionMatrixFixService.cs`, `IMotionMatrixFixSettingsProvider.cs`, `MotionMatrixFixSettingsProvider.cs` | The service seam for the module test, and the MCM read |
| `Main/Adapters/SkeletonBufferMemoryAdapter.cs` | `Read` and `PatchCode`: the write of this fix and of the Skeleton Buffer Guard |
| `Main/Features/CrashReport/CrashReportSettings.cs` | The toggle |
| `tools/ingame_checks/1707.toml` | Verdict manifest for `taom.motion-matrix.install` and the two human checks |

## Dependencies

- `ISkeletonBufferMemoryAdapter` (Adapters), `PeSectionTable`, `EngineSignatureCache`, `ClipBudgetSignature` (AnimMemory).
- `IDedicatedServerProvider` (CoopInterop): no install on a dedicated server.
- `IModLogger` (`taom_debug.log`) and `IOutcomeLog` (`[Check]` lines).

## Tests

`TAOM.Tests/Features/MotionMatrixFix/`; `grep -rFc '[TestMethod]' TAOM.Tests/Features/MotionMatrixFix/` counts them.

- `MotionMatrixFixBytes`: typed-out v1.5.7 byte arrays shared by the signature, service and installed-binary tests.
- `MotionMatrixFixSignatureTests`: one, zero and two matches, a one-byte change at every fixed position (miss) and every wildcard byte
  (match), the changed shape (not searched when the original matches, keeping `session.Path` as `cached` on a hit), a moved function,
  `Rewrite` changing only the two blocks while keeping the 100 bytes and call distance between them, and the stamp-block instruction order.
- `MotionMatrixFixNewTestTests`: small exact-encoding interpreter that runs both 28-byte "new" test blocks over all 256 values of `cl`,
  view flags with and without `0x20`, and stamp ages `0`, `1`, `2`, `0xFFFFFFFF` across normal and wrapped frame numbers, comparing
  `(cl & 0xFE) | al`.
- `MotionMatrixFixServiceTests`: every row of the install table writes one `[MotionMatrix]` line and one outcome call with the right
  result and reason, `PatchCode` receives the scanned and rewritten bytes with no separate site read, a second launch answers from the
  cache, and a throwing adapter, setting, logger or outcome log never escapes.
- `MotionMatrixFixInstalledBinaryTests` (`LiveInstall`, `BindingVerification`, one `KnownBuilds` row per build): on the installed DLL file
  the pattern is unique and the changed pattern matches nothing (searched directly), the site is `0x61D64` and the stamp block `0x61DE4`
  for v1.5.7 with the engine's own bytes, both stamp jumps end at `0x61E0D`, the rewritten stamp bytes decode to the same three
  instructions in the new order, and no long branch lands inside either changed block. `NativePinGateTests` holds the class to the
  engine-bump list.
- `MotionMatrixFixWiringTests`: listed once, installs only at MainMenu, shares one memory adapter and cache with the skeleton buffer
  module in either registration order, the toggle (default off, restart, hint text, MCM read-through via `CountingMcm`), co-op relevance,
  module strings registration, and that the feature folder holds no native call. The repo-wide pin on native writes is
  `SkeletonBufferWiringTests.NativeWriteCode_LivesInTheWriterAdapterFilesOnly`.

## How to verify in game

**Preconditions:** the desktop install of v1.5.7, Shadow Type "Static and Dynamic", motion blur or a temporal anti-aliasing method on,
MCM CrashReport page "Dynamic Shadow Motion Fix" on, then a restart (the setting reads once, at the first main menu).

1. Start the game and open `taom_debug_*.log`: the lines `[MotionMatrix] ON: site=0x61D64` and
   `[Check] id=taom.motion-matrix.install result=pass site=0x61D64 scan=...` prove the write succeeded (checked by
   `python tools/ingame_verdict.py --issue 1707`). Any `[MotionMatrix] OFF:` line names why it did not. With the toggle off the lines are
   `OFF: setting off` and `result=skip reason=setting-off`.
2. Load a battle with at least 100 soldiers on both sides and walk the camera along the edge of a formation so that soldiers leave and
   re-enter the picture. A person looks for a short smear or stretch on a soldier as he comes back, with the toggle off and then on (restart
   between). A log cannot show this, so it stays a check Mike makes.
3. Compare battle render cost with the toggle off and on. Frame time is pinned near 115 fps on the desktop by Smooth Motion, so compare
   `renderMs` and the render thread sampler rather than raw FPS, and check that the log carries `shadowType=2` and `[MotionMatrix] ON`.
   The method and the bands are in [perf-method.md](../ai-includes/perf-method.md) section 8.

An unreachable step is reported with what was tried. A green `[MotionMatrix] ON` line proves the write, not the look.

## After an engine bump

`MotionMatrixFixInstalledBinaryTests` fails in the binding gate on a build with no `KnownBuilds` row. If the pattern matches once, add the
row (site RVA, stamp RVA and the RVA both stamp jumps end at). If it matches nothing, the routine changed: find the "new" test of
`mesh+0x1D0` against the frame and the frame before it and the stamp `mov [reg+1D0h], reg` followed by `test r, r; je` over the four
16-byte stores of the matrix (`python tools/native_decompile.py`), re-derive the patterns and both replacement blocks in
`MotionMatrixFixSignature`, and re-prove that no branch lands inside either changed block and that the readers of the "new" mark are still
the ones under "Design Challenge" (`0x31FC45`, `0xD4546`, `0xD7516`, and the gates `0x3268FB`, `0x324B1C`, `0xD4C12`, `0x26B935`). In the game, players on an unmatched build get
`OFF: not found` and no write.

## Performance

- **Install:** runs once at the first main menu; when the toggle is off (the default), nothing is read or scanned. On a cache miss, it
  copies `.text` (about 10.6 MB) and runs one pattern scan. On a cache hit, the search is saved, but reading the whole `.text` section
  (10.6 MB, about 10 ms) still runs before checking the cached address.
- **Render:** because the first block gives views without flag 0x20 the value "not new" that they already get in a normal frame, the fix
  adds no extra buffer bindings and no instancing splits to any view.
- **Battle measure (step 3, 2026-12-03):** one unattended pair of `roles_full` command trial runs on trunk d18f57577 (about 1,950
  soldiers at the start, Shadow Type 2 in both logs, `[MotionMatrix] ON: site=0x61D64` in the second run only). Over the whole run,
  `renderMs` was 9.97 off and 9.85 on. In the windows with 1,850 to 2,000 soldiers on the field, the mean frame time was 13.26 ms off
  (17 windows) and 13.10 ms on (22 windows). The fix has no cost that this pair can measure. The render thread was sampled in both runs,
  but the samples were not compared: with the fix on, the frame was not slower, so there was no cost to locate.
- **Second pair (2026-12-04), NVIDIA Smooth Motion off:** the same pair on trunk 146599b5e (1,851 soldiers at the start, Shadow
  Type 2 in both logs). Median `avgMs` was 11.12 off and 11.54 on, median `p95Ms` 13.75 and 13.94, whole-run `renderMs` 7.08 and
  7.00, and 7 and 5 frames took over 33 ms. The gap is main thread time, and the render thread sampler put no larger share of its
  samples within 0x200 bytes of the patched site (0.241 percent off, 0.224 percent on). The render thread's samples with return
  address 0xCE5F9 on the stack, the check the design decision named, were 3.31 percent off and 3.20 percent on (about 0.23 and
  0.22 ms a frame, inside the 0.05 ms it allowed). Every gap is inside the run-to-run spread
  of [perf-method.md](../ai-includes/perf-method.md) section 8, so the band is green.

## Changelog

- 2026-12-03: added (#1707), default off.

## GitHub Issue

- **Issue:** #1707: [Soldiers' armour and cloth warp in battle while dynamic shadows are on](https://github.com/haterade22/TAOM/issues/1707)
- **Status:** Open. The look in game and the player tests are owed.
