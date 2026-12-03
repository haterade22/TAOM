# Dynamic shadow motion fix

## Overview

With Shadow Type "Static and Dynamic", a soldier who leaves the picture and comes back can be drawn with wrong motion vectors for one
frame, which shows as a short smear when a temporal anti-aliasing method, DLSS or motion blur is on. This feature swaps 11 bytes of
`TaleWorlds.Native.dll` in memory, once, at the first main menu, so that only the main view stamps a mesh with the frame number. MCM:
CrashReport page, group "Master", "Dynamic Shadow Motion Fix", **default OFF**, restart needed. Issue
[#1707](https://github.com/haterade22/TAOM/issues/1707); the fault and its evidence are in
[dynamic-shadows-and-posed-meshes.md](../reference/engine/dynamic-shadows-and-posed-meshes.md), "An engine fault: old motion vectors".

## Why This Exists

- **Vanilla behavior:** every view that draws a mesh writes the frame number into `mesh+0x1D0` (`0x61DE4`), but only a view with flag
  0x20 (the main view and the environment reflections) writes the previous-frame matrix at `mesh+0x160` (`0x61DEA`). The test at `0x61D69`
  reads "stamped in this frame or the last one" as "the previous matrix is valid". At Shadow Type 2 a soldier outside the picture is still
  drawn by a shadow view, so he keeps a fresh stamp and an old matrix, and `motion_vector.rsh` uses that matrix for one frame when he
  returns. At Shadow Type 1 the stamp is old and the matrix is reset correctly.
- **TAOM requirement:** the maintainer asked for the engine fault to be fixed (#1707) after the investigation found it. The fix is an
  option, not a default, because its render cost is not measured.
- **Without this feature:** the player keeps the workaround, Shadow Type "Static Only".

## Architecture

### Design Challenge

The code is inside a native function TAOM does not own, so there is no Harmony target. The bytes have to be found by pattern, proved to be
the expected ones, and left alone on any doubt. The 11 bytes hold three instructions that are only reordered, so no code block is
needed:

```
old: 89 B3 D0 01 00 00  45 84 F6  74 1E    mov [rbx+1D0h], esi / test r14b, r14b / je +1Eh
new: 45 84 F6  74 24  89 B3 D0 01 00 00    test r14b, r14b / je +24h / mov [rbx+1D0h], esi
```

Both jumps end at `0x61E0D` (v1.5.7): the old one passes the four matrix stores, the new one passes the stamp as well. A jump that lands
inside the 11 bytes would break; the installed-binary test finds no long branch that does, and a linear disassembly sweep of
`0x61000` to `0x62800` (2026-12-03, by hand, not a test) found no short one.

### Solution Approach

`MotionMatrixFixModule` (a `TaomFeatureModule`, no Harmony patch) installs in `OnPhase(MainMenu)`, for the reasons the
[skeleton buffer guard](skeleton-buffer-guard.md) gives: MCM settings are null before the main menu, and nothing that draws meshes
is running yet. It reuses that feature's parts: `ISkeletonBufferMemoryAdapter` (`GetModuleBase`, `Read`, `PatchCode`; the one file
that writes native memory), `PeSectionTable` and `EngineSignatureCache`. A new adapter would be a second file that writes engine
memory, which `NativeWriteCode_LivesInOneAdapterFileOnly` forbids.

**The install** (`MotionMatrixFixService.Install`) ends in one `[MotionMatrix]` line. It runs once and never throws:

| Step | Line |
|---|---|
| Dedicated server | `OFF: dedicated server, nothing is drawn` |
| MCM toggle off (the default) | `OFF: setting off (MCM Dynamic Shadow Motion Fix)`; no memory is touched, no scan runs |
| Module, headers, `.text` | `OFF:` with which read failed |
| Pattern matches nothing | `OFF: not found`, and a build that differs gets nothing written |
| Pattern matches twice | `OFF: found twice` |
| The new byte order is already there | `OFF: already changed by another module`, nothing written |
| The 11 bytes read again differ from the engine's | `OFF: bytes differ` |
| `PatchCode` returns `NotWritten` | `OFF: write failed`, engine code unchanged (WARNING) |
| `PatchCode` returns `Unknown` or throws | `OFF: state unconfirmed` (ERROR), restart the game |
| `PatchCode` returns `Written` | `ON: site=0x61DE4 scanMs=... scan=scanned` or `cached` |

**The signature** (`MotionMatrixFixSignature`) is 48 bytes with no wildcard: `and byte [rbx+0FDh], 0FEh`, the 11 bytes, then the four
16-byte stores of the previous-frame matrix at `[rbx+160h]` to `[rbx+190h]`. Every byte is an opcode, a register or a field offset of the
mesh, and none is an address a rebuild would move, so a build that only moves the function is still patched and a build that changes the
routine matches nothing. The new byte order has its own pattern, searched only when the original matched nowhere.

### Component Diagram

```
MotionMatrixFixModule
  MainMenu -> IMotionMatrixFixService.Install
                |
       MotionMatrixFixService
       Signature (pure) + Lines (pure)
         |                    |
  ISkeletonBufferMemoryAdapter   IMotionMatrixFixSettingsProvider
  (kernel32, shared with the     (CrashReportSettings.Instance)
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
| `Main/Features/MotionMatrixFix/MotionMatrixFixService.cs` | The install decisions and their order |
| `Main/Features/MotionMatrixFix/MotionMatrixFixSignature.cs` | The pattern, the new byte order and the 11 byte arrays |
| `Main/Features/MotionMatrixFix/MotionMatrixFixLines.cs` | Every log line's wording |
| `Main/Features/MotionMatrixFix/IMotionMatrixFixService.cs`, `IMotionMatrixFixSettingsProvider.cs`, `MotionMatrixFixSettingsProvider.cs` | The service seam for the module test, and the MCM read |
| `Main/Adapters/SkeletonBufferMemoryAdapter.cs` | `Read` and `PatchCode`: the only file that writes engine memory |
| `Main/Features/CrashReport/CrashReportSettings.cs` | The toggle |

## Dependencies

- `ISkeletonBufferMemoryAdapter` (Adapters), `PeSectionTable`, `EngineSignatureCache`, `ClipBudgetSignature` (AnimMemory).
- `IDedicatedServerProvider` (CoopInterop): no install on a dedicated server.
- `IModLogger`: `taom_debug.log`.

## Tests

`TAOM.Tests/Features/MotionMatrixFix/`; `grep -rFc '[TestMethod]' TAOM.Tests/Features/MotionMatrixFix/` counts them.

- `MotionMatrixFixSignatureTests`: one, zero and two matches, a one-byte change at every position of the pattern, the new byte order, a moved
  function, and that the replacement is the same three instructions with the jump six longer.
- `MotionMatrixFixServiceTests`: every line of the table above over a synthetic image and a fake adapter, that nothing but `PatchCode`
  writes, that a second launch answers from the cache, and that a throwing adapter, setting or logger never escapes.
- `MotionMatrixFixInstalledBinaryTests` (`LiveInstall`, `BindingVerification`, one `KnownBuilds` row per build): on the installed DLL file
  the pattern is unique, the site is `0x61DE4` for v1.5.7 with the engine's own bytes, both jumps end at the same address, the new bytes
  decode to the same three instructions in the new order, and no long branch lands inside the 11 bytes. `NativePinGateTests` holds the
  class to the engine-bump list.
- `MotionMatrixFixWiringTests`: listed once, installs only at MainMenu, shares one memory adapter with the skeleton buffer module in either
  registration order, the toggle (default off, restart, hint text), co-op relevance, and that the feature folder holds no native call.
  The repo-wide pin on native writes is `SkeletonBufferWiringTests.NativeWriteCode_LivesInOneAdapterFileOnly`.

## How to verify in game

**Preconditions:** the desktop install of v1.5.7, Shadow Type "Static and Dynamic", motion blur or a temporal anti-aliasing method on,
MCM CrashReport page "Dynamic Shadow Motion Fix" on, then a restart (the setting reads once, at the first main menu).

1. Start the game and open `taom_debug_*.log`: the line `[MotionMatrix] ON: site=0x61DE4` proves the bytes were swapped. Any `[MotionMatrix] OFF:`
   line names why they were not. With the toggle off the line is `OFF: setting off`.
2. Load a battle with at least 100 soldiers on both sides and walk the camera along the edge of a formation so that soldiers leave and
   re-enter the picture. A person looks for a short smear or stretch on a soldier as he comes back, with the toggle off and then on (restart
   between). A log cannot show this, so it stays a check Mike makes.
3. Compare frame time in the same battle with the toggle off and on (a mesh that only a shadow view sees counts as new in each frame and
   takes two more buffer bindings for each draw, the cost this option is off for). The method and the bands are in
   [perf-method.md](../ai-includes/perf-method.md) section 8.

An unreachable step is reported with what was tried. A green `[MotionMatrix] ON` line proves the write, not the look.

## After an engine bump

`MotionMatrixFixInstalledBinaryTests` fails in the binding gate on a build with no `KnownBuilds` row. If the pattern matches once, add the
row (site RVA and the RVA both jumps end at). If it matches nothing, the routine changed: find the store `mov [reg+1D0h], reg` of the frame
number that is followed by `test r, r; je` over the four 16-byte stores of the matrix (`python tools/native_decompile.py`, the function
holding the test of `mesh+0x1D0` against the frame and the frame before it), re-derive `Before`, `After` and the two 11-byte constants in
`MotionMatrixFixSignature`, and re-prove that no branch lands inside the swapped bytes. In the game, players on an unmatched build get
`OFF: not found` and no write.

## Performance

The install runs once and costs one scan of `.text` at the first main menu, or none when the toggle is off (the default) or the address
cache answers. The render cost is **not measured**: a mesh that only a shadow view sees counts as new in each frame and costs two more
buffer bindings for each draw (`0xD44C0`, from the native report). The number a battle gives is owed, step 3 above.

## Changelog

- 2026-12-03: added (#1707), default off.

## GitHub Issue

- **Issue:** #1707: [Soldiers' armour and cloth warp in battle while dynamic shadows are on](https://github.com/haterade22/TAOM/issues/1707)
- **Status:** Open. The look in game and the render cost are owed.
