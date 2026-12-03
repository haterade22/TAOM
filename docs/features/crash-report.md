# CrashReport

## Overview

Comprehensive crash diagnostic capture for TAOM. When an exception escapes any of 5 TaleWorlds lifecycle methods (or one of the allowlisted native-to-managed callback shims in `Native2ManagedTargets`), TAOM captures a full snapshot of process, game, and Harmony state, writes it to the debug log + a per-crash ZIP bundle, optionally suspends BUTR's exception handler, and surfaces a 2-button native dialog to the player.

This feature is **inspired by but not a port of** [BetterExceptionWindow](https://www.nexusmods.com/mountandblade2bannerlord/mods/3535) (BEW) v8.0.0 — BEW is GNU AGPL v3, so we authored TAOM-native equivalents from scratch using BEW only as a design reference for *what to patch* and *what to display*. The TaleWorlds API surface BEW patches is itself uncopyrightable.

## Why This Exists

Players running TAOM hit exceptions all the time — third-party mod conflicts, vanilla edge cases, save-game corruption, our own bugs. Before CrashReport, they got:

- Vanilla red error screen (often unhelpful and discards game state)
- Silent freezes (when the throw is inside a Harmony Transpiler's JIT prep)
- BUTR ButterLib's stock crash window (limited diagnostic surface)

After CrashReport, every crash produces a structured `Logs/taom_debug_*.log` entry plus a `Logs/taom_crash_<timestamp>_<sig>.zip` containing:

- `report.txt` — full diagnostic dump (sectioned plain text)
- `report.json` — machine-parseable equivalent
- `taom_debug.log` — current session's TAOM log
- `rgl_log.txt` — current session's TaleWorlds RGL log (the main `rgl_log_<n>.txt`, never `rgl_log_errors_<n>.txt`, which holds only the error lines)
- `diag.log`: TAOM.Dependencies' log, carrying PatchShield's swallowed `MissingMethod` / `MissingField` / `TypeLoad` exceptions (the engine-mismatch signature) when the path resolves
- `manifest.txt` — file inventory + size + SHA1

Players upload one ZIP, we reproduce locally without playing twenty questions.

## Bug report (player-made)

A native crash (the log just ends), a freeze the player closes, or a bug with no crash never reaches the capture above. For those the player makes the zip:

- **MCM button** "Make Bug Report" (page TAOM — Crash Report, group Bug Report). MCM is where TAOM's other player tools live and is reachable from the main menu and in a game; a new main-menu or Esc-menu button would need a prefab change and a look in game for a tool used once per problem.
- **Offer on the next start.** On the first main menu of a launch, `BugReportStartup.CheckPreviousSession` reads the end of the previous `taom_debug_*.log`. If it lacks `[Shutdown] clean module unload` (written by `OnSubModuleUnloaded` on every quit to desktop), the previous session died, and an inquiry asks "Make bug report" / "No". It runs once per launch, at the first main menu, and not at all when that menu showed the battle-load stall notice (that notice covers its own case, and `TakeTurn(stallNoticeShown: true)` uses the launch's turn, so a later return to the main menu does not offer it either), and the MCM toggle "Offer A Bug Report After An Unexpected End" turns it off.

`CrashReportService.WriteBugReport` runs the crash report's collectors with no exception (the Exception section of `report.txt` reads `(no exception captured)`, and the origin is `BugReport:button` or `BugReport:after-unexpected-end`) and writes `Logs/taom_report_<utc>.zip`: the crash bundle's files plus, from `BugReportSources`,

- `taom_debug_previous.log`: the newest `taom_debug_*.log` other than this session's.
- `rgl_log_previous.txt`: the main rgl log before the newest.
- `crash/<file>`: the files of the newest folder in the engine's `crashes` folder (the `logs` folder's sibling under `%ProgramData%\Mount and Blade II Bannerlord`, `TaleWorlds.Library.Watchdog`) written at or after the previous session's start, read from its log's file name. A file over 64 MB (a large minidump) stays out, and the manifest says so. The crash files together take at most 128 MB (`BugReportFiles.MaxCrashFolderBytes`), smallest first, because the zip is written on the main thread and its size is a pause the player sees (#1297); a file past that total also stays out with a manifest note.

The manifest starts with "TAOM bug report" and names each added file by file name only, with notes: the previous log's name and whether it ended cleanly, and the crash folder used. A result inquiry shows the zip's absolute path with "Open folder".

**Personal data in the zip**, the same kinds the crash bundle already carries: the PC's name (`[MissionDiag]` in the TAOM logs), install and log folder paths (which hold the Windows user name when the game or Documents is under the user folder), the hero's and clan's names, hardware and OS, and TAOM's settings. A minidump in `crash/` holds a slice of the game's memory. No save file.

## Architecture

```
HarmonyFinalizer ──────► CrashReportPatchHelper ──► ICrashReportService.HandleException
   (5 lifecycle methods)                               │
AppDomain.UnhandledException ────────────────────────► │
Native2ManagedPatcher (allowlisted shims) ───────────► │
                                                       │
                                                       ▼
                                          ComposeContext (calls every collector)
                                                       │
                                                       ▼
                              ┌────────────────────────┼─────────────────────────┐
                              ▼                        ▼                          ▼
                       PlainTextRenderer        JsonRenderer            CrashBundleWriter
                              │                        │                          │
                              ▼                        ▼                          ▼
                       IModLogger              (bundle JSON)            Logs/taom_crash_*.zip
                       (taom_debug.log)
                              │
                              ▼
                      CrashNotifier (InformationManager.ShowInquiry)
```

### Catch points (Patch37_CrashReport)

| # | Type.Method | Why |
|---|---|---|
| 1 | `TaleWorlds.DotNet.Managed.ApplicationTick` | Top-of-stack tick |
| 2 | `TaleWorlds.MountAndBlade.Module.OnApplicationTick` | Module tick |
| 3 | `TaleWorlds.ScreenSystem.ScreenManager.Tick` | Screen system tick |
| 4 | `TaleWorlds.ScreenSystem.ScreenManager.Update` (private, no-arg) | Screen system update |
| 5 | `TaleWorlds.MountAndBlade.Mission.Tick` | Mission tick. Its body is one native call (`MBAPI.IMBMission.Tick`), so it catches only a managed throw that unwinds back out through native code; mission behaviours' `OnMissionTick` runs later from `Mission.OnTick` and is caught at row 2 |
| 6 | Native2Managed allowlist (`Native2ManagedTargets.All`, 16 shims): in `EngineCallbacksGenerated`, `EngineScreenManager_PreTick`, `EngineScreenManager_LateTick`, `EngineScreenManager_Update`, `ManagedScriptHolder_TickComponents`, `ThumbnailCreatorView_OnThumbnailRenderComplete`, `RenderTargetComponent_OnPaintNeeded`; in `CoreCallbacksGenerated`, the ten mission combat callbacks `Mission_MeleeHitCallback`, `Mission_MissileHitCallback`, `Mission_ChargeDamageCallback`, `Mission_FallDamageCallback`, `Mission_MissileAreaDamageCallback`, `Mission_OnAgentHitBlocked`, `Mission_GetDefendCollisionResults`, `Mission_OnAgentRemoved`, `Mission_OnAgentDeleted`, `Mission_OnAgentShootMissile` | Native-to-managed callback shims whose managed work no row above is known to wrap; attached by hand at startup. The combat entries' traces are under Risks, "Mission combat callbacks" |

Plus `AppDomain.CurrentDomain.UnhandledException` as a final safety net.

Rows 1 to 5 run at Harmony priority 800, matching BEW, and route through `CrashReportPatchHelper.HandleAndSwallow`. The row 6 bridge (`Native2ManagedBridge.Finalizer`) is attached with `new HarmonyMethod(...)` and no priority, so it runs at Harmony's default 400; it reaches `HandleAndSwallow` only while Enable Native-to-Managed Capture is on. Harmony runs a finalizer on every call of its target, with a null `__exception` when nothing threw, and that path returns at once. Every exception a finalizer hands back (the bridge with the toggle off, and `HandleAndSwallow` when capture is off, the service is unreachable or a capture is already on the stack) goes through `RethrowStackPreserver.PreserveForRethrow`, so Harmony's rethrow keeps the throw site. Four more targets (`ScriptComponentBehavior.OnTick`, `MissionView.OnMissionScreenTick`, `MissionBehavior.OnMissionTick`, `MBSubModuleBase.OnSubModuleLoad`) were removed on 2026-09-24: they are base virtuals with empty or assert-only bodies, and a finalizer on a base method never runs for an override, so they could never fire. `Patch37TargetShapeTests` now refuses an overridable virtual target.

**Off-main-thread captures (#650).** Native decides which thread raises a callback shim, and several combat callbacks arrive off the main thread (`harmony-patches.md`, "Which thread runs your target"). `AppDomainExceptionHook.Subscribe()`, called from `SubModule.OnSubModuleLoad` on the main thread before the bridge is attached, records that thread's managed id, logs it (`[CrashReport] main thread id N recorded at Subscribe()`) and exposes it as the internal `AppDomainExceptionHook.MainThreadId`. When the bridge captures (Enable Native-to-Managed Capture on) on any other thread, it passes `offMainThread: true` through `HandleAndSwallow` to `ICrashReportService.HandleException`, as the AppDomain hook does for its own captures; both use `AppDomainExceptionHook.IsOffMainThread`. The verdict is a parameter rather than a mark in `Exception.Data`, because a read-only `Data` (the runtime's preallocated out-of-memory and stack-overflow exceptions return one) would drop the mark and send a worker-thread capture down the full path. `CrashReportService` then skips the Campaign and Mission collectors (recorded as `OffMainThreadSkipped` collector failures) and the on-screen inquiry, and logs `[CrashReport] off-main-thread capture; UI inquiry skipped`. An id of 0 (the hook never subscribed) also counts as off-main: the safe direction, since a main-thread capture then loses only those two sections and the inquiry. `MissionThreadGuard` is not the reference because it learns its thread only at the first mission tick and reports every thread as main before that. The remaining collectors (modules, assemblies, Harmony, TAOM state, MCM, process, GPU, logs) still run on the capturing thread, as they already did for an AppDomain capture; for a bridge capture the game keeps running meanwhile. Whether the thread that runs `OnSubModuleLoad` is the thread that later runs the game loop is UNVERIFIED: if it is not, every bridge capture takes the reduced path. The logged id, compared with a `MissionThreadGuard` "main N" line from the same session, settles it.

**Swallow event.** `CrashReportPatchHelper.HandleAndSwallow` raises the internal event `Swallowed(Exception, string originatingPatchTarget)` on the throwing thread once per exception it swallows, including one whose bundle the throttle suppressed (`CrashReportPatchHelper.cs:57-72`). A feature that must know whether its run swallowed anything subscribes for the run and unsubscribes at its end; Fords of War's run report does (`FordsTelemetryMeter.cs:94-99`). Nothing is raised when the exception is handed back, and a listener that throws never turns the swallow into a hand-back (`CrashReportPatchHelperTests`).

### Re-entry guard

Two layers of protection prevent infinite recursion if a collector / renderer itself throws:

1. `CrashReportPatchHelper._onPatchStack`, a thread-static `bool`. Set by every Finalizer entry; if already set, hands the original exception back with its throw site preserved (lets vanilla / BUTR take over).
2. `CrashReportService._handling` (also thread-static) — short-circuits a second `HandleException` call on the same thread.

### Bundle deduplication / throttle

The thread-static re-entry guards above stop a *single* `HandleException` from recursing — they do **not** stop the *same crash from being captured on successive ticks*. Because the catch points are per-tick/per-frame lifecycle methods, a crash that recurs every frame (the normal failure mode for a broken mission/campaign — the same NRE throws each tick) called `_bundleWriter.Write(...)` on every cycle. Each cycle re-zipped the ever-growing `taom_debug.log` (which `WriteToLog` had just appended the full report to), producing **hundreds of monotonically-growing `taom_crash_*.zip` files** at a few-second cadence. (Reported 2026-06-15.)

[`CrashBundleThrottle`](../../Main/Features/CrashReport/CrashBundleThrottle.cs), a pure, lock-guarded, clock-injected session singleton, sits at the `HandleException` chokepoint (consulted right after the BUTR-suspend block, before the heavy `ComposeContext`). The signature is computed cheaply up front (frozen stack only, no engine collectors); on any non-`WriteBundle` decision the method returns at once, skipping collection, bundle, and the player inquiry. It writes a suppression log line only on occurrences 1, 2, 10, 100, 1000 and so on of that signature (`CrashBundleThrottle.IsLoggedOccurrence`), so a throw that recurs every frame no longer writes one line per frame into the log the bundle tails. This simultaneously caps disk writes **and** breaks the growing-log feedback loop.

Three session-scoped layers (reset only on a fresh game launch; constants in `CrashReportIoC`, **not** MCM):

| Layer | Rule | Decision |
|---|---|---|
| **Dedup** | a signature that already produced a bundle is never re-bundled | `SuppressDuplicate` |
| **Cap** | at most **25** distinct bundles per session | `SuppressCap` |
| **Cooldown** | a *new* signature within **30 s** of the last write is held off — but **not** marked bundled, so it can still get its one bundle later | `SuppressCooldown` |

The very first bundle is never cooldown-gated (`_bundlesWritten > 0` guard), so the real crash is always captured. Net effect: a recurring crash produces **exactly one** zip; a degenerate "different exception every tick" burst is bounded by cap + cooldown. Unit-tested in [`CrashBundleThrottleTests`](../../TAOM.Tests/Features/CrashReport/CrashBundleThrottleTests.cs).

**Session summary (#1071).** An admitted capture (a crash) then writes the `[Session] summary reason=crash` lines through `IOutcomeLog.WriteSummary` before `ComposeContext` collects the log tail, so both the TAOM log tail in `report.txt` and the bundle's `taom_debug.log` contain the session's check, counter and swallowed-exception totals. They are not the last lines of that log: the report itself is written back into it as `[CrashReport]` lines afterwards, tail included, so the copied log holds the summary twice. A suppressed repeat writes no summary, which keeps a crash that recurs every frame from writing one per frame.

**Swallowed exceptions and the silent catch ratchet (#1073).** A catch that keeps the game running by dropping an exception reports it with `Outcomes.Swallowed("<feature folder>", "<Class.Method>", ex)`: one `[Swallowed]` WARNING per site for the process, then a count in the `[Session]` summary, with the catch's fallback unchanged. A catch where silence is right (the log call itself threw, for example) carries a `// swallow-ok: <reason>` comment instead. [`SilentCatchRatchetTests`](../../TAOM.Tests/Infrastructure/SilentCatchRatchetTests.cs) scans every Hooks folder and Harmony patch file of `Main` and `Client` and fails when a file holds more silent catches (no log call, no rethrow, no `Swallowed`, no `swallow-ok:`) than `SilentCatchBaseline.txt` allows, and also when it holds fewer, so a fix lowers its baseline line in the same commit.

### BUTR coexistence

TAOM ships ButterLib 2.11.0 via `TAOM.Dependencies`, which contains its own `ExceptionHandlerSubSystem`. By default we suspend it on the first capture via reflection — `ButterLibExceptionHandlerAdapter.TrySuspend()` calls `ExceptionHandlerSubSystem.Instance.Disable()`. This avoids both BUTR's window and ours firing for the same crash. The user can disable our suspension via MCM (`TAOM — Crash Report → Master → Suspend BUTR Exception Handler`).

## Configuration (MCM)

Settings live on a dedicated MCM page **TAOM — Crash Report** (separate from the main `TaomSettings` page).

| Group | Setting | Default | Effect |
|---|---|---|---|
| Master | Enable Crash Capture | true | Master toggle. When off, the AppDomain hook does nothing, and every Patch37 finalizer hands exceptions back uncaptured, with the throw site recorded (`RethrowStackPreserver`), so Harmony's rethrow keeps it with or without PatchShield. A later finalizer on the same method, such as ButterLib's BetterExceptionWindow finalizer on four of the Patch37 targets, then sees the exception without its live frames. Live: the patches are always installed. |
| Master | Suspend BUTR Exception Handler | true | On first capture, calls ButterLib's `Disable()`. |
| Master | Enable Native-to-Managed Capture | true | When off, the allowlisted callback-shim finalizers hand exceptions back uncaptured, with the throw site recorded (`RethrowStackPreserver`). Live: the shims are always patched. |
| Master | Survive Mission Start Failures | true | A behaviour, submodule or mission object that throws while a battle starts is logged, its call is cut short, and the battle starts, instead of the engine loading the mission again ([mission-start-guard.md](mission-start-guard.md), Patch103). Independent of Enable Crash Capture: turning capture off does not bring the endless reload back. Live: read when an exception arrives. |
| Master | Skeleton Buffer Guard | true | Bounds-checks both of the engine's per-frame skeleton pools, so a crowded battle no longer freezes when either of them fills (the engine has more unbounded per-frame pools, which are not guarded: [skeleton-buffer-guard.md](skeleton-buffer-guard.md)). Restart: installed once at the first main menu. |
| Master | Skeleton Buffer Watch | true | Logs each mission's peak fill of both skeleton pools ([skeleton-buffer-guard.md](skeleton-buffer-guard.md)). Live: read at each mission start. |
| Master | Dynamic Shadow Motion Fix | false | Rewrites two blocks of `TaleWorlds.Native.dll` (39 changed bytes in a 139-byte site) so views without flag 0x20 neither stamp a mesh nor mark it as new, removing the one-frame motion-vector smear at Shadow Type "Static and Dynamic" ([motion-matrix-fix.md](motion-matrix-fix.md)). Restart: installed once at the first main menu. |
| Bundle | Write Crash Bundle ZIP | true | Produces `Logs/taom_crash_*.zip`. Set false if you only want the log line. |
| Bug Report | Make Bug Report (button) | | Writes `Logs/taom_report_*.zip` and shows its path ("Bug report" above). |
| Bug Report | Offer A Bug Report After An Unexpected End | true | On the first main menu after a session whose log lacks the clean unload line, ask whether to make a bug report. Live. |
| QA — Dev Triggers | Throw On Next Mission Tick | false | Throws `TaomDevTriggerException` on the next `MissionLogic.OnMissionTick`. Auto-resets. |
| QA — Dev Triggers | Throw On Next Application Tick | false | Throws `TaomDevTriggerException` on the next `Module.OnApplicationTick`. Auto-resets. Works on the main menu (no mission needed). |
| `QA — Dev Triggers` | Throw On Next Mission AfterStart | false | Throws `TaomDevTriggerException` from a TAOM behaviour's `AfterStart` on the next mission start (#699's shape). Auto-resets before it throws. With "Survive Mission Start Failures" on, the battle starts and one message shows; with it off, the throw escapes once, TAOM's crash capture writes a bundle and shows its crash dialog, and the engine loads the mission again. Needs Enable Crash Capture on. |

## Data captured (sections in `report.txt`)

Each section is gathered by a dedicated collector. Any collector that throws is reported in the `Collector failures` section at the bottom — partial reports are always written.

| Section | Source |
|---|---|
| Identity | `Native` + `TAOM` module versions, Bannerlord.exe FileVersion, TAOM.dll SHA1, TAOM build stamp (`InformationalVersion`: build time, commit SHA, `.dirty` or `nogit` flag; also in `manifest.txt`), language code |
| Exception | Type, message, source, HResult, target site, stack trace, `Exception.Data` dictionary, full inner chain (≤10 deep) |
| Stack Frames | Per-frame method, declaring type/assembly, file/line (when PDB present), IL offset |
| Harmony Correlation | Patches affecting **every** frame in the stack, plus full inventory (every patched method grouped by owner). Harmony replacement frames (`Foo_PatchN`) are resolved back to their original method via `Harmony.GetOriginalMethodFromStackframe` before the patch lookup — without this every patched frame printed `(no patches)`, exactly the frames that matter (#339, fixed 2026-07-13) |
| Modules | Per-mod: id, version, load index, official flag, main DLL SHA1, manifest path, declared deps, dep-order inversion flag, XML files declared |
| Assemblies | Every loaded assembly with name, version, location, GAC flag |
| Campaign | UniqueGameId, time, hero (level/clan/kingdom/gold/renown/influence/race), party (size/wounded/prisoners/morale/food/tier histogram), current settlement or map position, recent CampaignEvents ring buffer |
| Mission | Scene, mode, time-of-day, teams (alive/total per team), player formations (count/orders), player agent (health/pos/mount/wielded item) |
| TAOM State | Career, special resources, cultural feats, revolt tuning, active messengers — populated when feature adapters are wired (v1 ships with stubs; subsystems can register state providers later) |
| MCM Settings | Reflected snapshot of TAOM's own MCM settings classes: the four that declare their own static `Instance` (the B8 hide, [server-settings](server-settings.md)). The collector reads only settings classes from TAOM's own assembly, so a third-party settings class is skipped by design: its constructor, `Instance` getter and property getters never run inside crash handling, and none of its free-text values are copied into an uploaded bundle; the module list already names every mod and version. Known limitation: TAOM's own `Instance` getters still ask MCM, and when MCM has no TAOM settings registered it can consult the external settings providers other mods registered with it. A dropdown shows its selected value, and MCM's `DiscoveryType` metadata is not listed |
| Process | Working set, private bytes, GC totals + gen 0/1/2 counts, thread count, uptime, throwing-thread id+name+bg+apartment |
| System Memory | Process priv/ws/heap **plus** system commit used/limit, headroom + %, available/total physical, memLoad %, and a MEMORY PRESSURE verdict. Rendered `(unavailable)` wholesale when the reader fails, never as zeros |
| GPU | Per adapter: name, driver version, driver date, VRAM, video processor (via WMI `Win32_VideoController`) |
| Display | Resolution, refresh rate, monitor count |
| OS | Description, version, 64-bit flag, CPU count, architecture, locale, CLR version |
| AppDomain & Environment | Friendly name, base dir, trust flag, env vars matching `BANNERLORD_* / TAOM_* / DOTNET_* / STEAM_*` |
| Performance | Last N frame deltas (ms), avg, FPS — currently empty ring buffer (v1 doesn't wire the frame-time hook; reserved for v2) |
| Logs | TAOM debug log path + tail, RGL log path + tail (newest across `%ProgramData%\Mount and Blade II Bannerlord\logs\` and the `Documents` equivalent, probed in that order), TAOM.Dependencies `diag.log` path + tail |
| Collector failures | Per-section reason if any collector threw |

### The memory verdict (#385 follow-up)

**#385 was diagnosed BY a figure this bundle did not carry.** A tester's facegen CTD was attributed
to commit exhaustion (20.3 GB against a 31.6 GB limit on a 16 GB machine, managed heap only 654 MB)
and doing so required hand-parsing a 1.3 GB minidump. The bundle held `WorkingSet64` and
`PrivateMemorySize64` and nothing else: no commit, no headroom, no physical state. An
out-of-memory death and a logic fault looked identical.

The verdict now sits on **line 4 of `report.txt`, above the exception**, and is repeated in
`manifest.txt` so the ZIP self-describes without being unzipped:

```
Memory:    MEMORY PRESSURE - privMB=4211 wsMB=3900 heapMB=654 (managed 15% of private), commit 29847/31646MB, headroom 1799MB (5%)
```

Three choices worth knowing before changing any of it:

| Choice | Why |
|---|---|
| **The threshold is not defined here.** `MemoryPressureVerdict.IsUnderPressure` calls `MemoryPressureSampler.IsLowHeadroom` | Those constants already have a C#/Python mirror, and a deep review caught that pair drifting in the integer-floor band. A third copy is how it recurs. `IsUnderPressure_AgreesWithMemoryPressureSamplerForTheSameInputs` asserts the two never fork across a boundary table |
| **Native-vs-managed is reported, not classified** (`managed 15% of private`, no "native-dominant" label) | Labelling it means inventing a ratio threshold nobody can defend. `TableauDiagnostics.LogRenderCensus` sets the precedent: it states observations because an earlier version asserted a conclusion that the decompile later refuted. "managed 3%" reads as native-dominant to any reader and carries nothing to drift |
| **`SystemMemorySnapshot?` is a nullable SIBLING of `ProcessSnapshot`, not extra fields on it** | `ProcessSnapshot` has a `?? new ProcessSnapshot(0, ...)` fallback, so widening it would force a fabricated `0` into `availPhysMB` on every failed read, and the renderer could not tell that from a real and alarming reading. Null renders `(unavailable)` instead, the same omit-on-failure discipline as `MemStats()` and `MemoryProbeReportFormatter` |

The token names (`privMB`, `wsMB`, `heapMB`, `sysCommitUsedMB`, `sysCommitLimitMB`, `availPhysMB`,
`memLoad`) are byte-identical to `MemoryPressureSampler.FormatSample`, so one `grep privMB` over an
unzipped bundle hits the report, the manifest, the `[MemSample]` trajectory in the bundled
`taom_debug.log` and the `[BattleLoad]`/`[MemStation]` lines alike. The reader is
`MemorySampleReader` (`GlobalMemoryStatusEx` + `GetProcessMemoryInfo`), reached across the feature
boundary on purpose rather than duplicated: see
[battle-load-diagnostics.md](battle-load-diagnostics.md).

### Crash signature

`CrashSignatureCalculator.Compute(exception, originatingPatchTarget, topFiveStackFrameNames)` produces a SHA1 hash over the exception's IDENTITY, the originating patch target, and the top five frame names. Lets us dedup crash reports: multiple players hitting the same bug produce the same signature even with totally different game state. Short prefix (8 chars) goes into the bundle filename for quick visual matching.

**The identity is the whole inner chain, not just the outer type** (#552, added 2026-09-06). `DescribeIdentity` walks `InnerException` to `InnerChainDepth` (3), appending each inner type and its `TargetSite`, and stops early on a self-referential chain. An exception with no inner chain still yields exactly its type name, so signatures already in the wild keep pointing at the same crash.

Hashing the outer type alone was a real failure, not a theoretical one. Every crash dispatched through the Gauntlet UI arrives as `TargetInvocationException @ ScreenManager.Update` over the same eight frames, so the outer identity is a constant and any two such crashes collided. In bundle `31942985` two clicks in one broken menu produced a `NullReferenceException` and then an `IndexOutOfRangeException`; the throttle suppressed the second as a duplicate, and it was the one that named the state corruption behind a fatal CTD three seconds later. The chain was only reconstructable because the raw `rgl_log.txt` rode along in the surviving bundle.

**A preserved throw site joins the identity when a shield recorded one** (2026-09-22, player bundle `2d446100`). PatchShield and SaveShield hand non-swallowed exceptions back to Harmony, which rethrows them with `throw`, and that used to replace the stack trace at every shielded method the exception crossed. `RethrowStackPreserver` (`Dependencies/Foundation`) now keeps the frames: the report's `StackTrace` prints the original frames first, with one `--- End of stack trace from previous location (rethrown by a Harmony finalizer on <method>) ---` line per rethrow, and the report's `Data` block carries `TAOM.ThrowSite`, the first five frames of the original throw. `DescribeIdentity` appends that site as `|site=...` after each level of the inner chain that carries one, because the frame list it hashes comes from `new StackTrace(ex)`, which only sees the segment after the last rethrow: before this, every NullReferenceException through the shielded `MapState.OnTick` hashed the same five frames, and occurrences #2 and #3 of `40de8e64` were suppressed unread. Per level, not just the outer: for a `TargetInvocationException` the outer's recorded site is the reflection path and the inner's `TargetSite` is the shielded wrapper, both constants, so only the inner's site separates two UI crashes. The `Stack Frames` and `Patches on throwing call stack` sections are built from `new StackTrace(ex)` too, so they still cover the last segment only, and when `TAOM.ThrowSite` is present the report says so under both headings; read the trace text for the inner frames. An exception that never crossed a shield has no site and keeps its old signature; one that did gets a new signature once, on purpose. RCA: [rca-shield-rethrow-stack-2026-09-22.md](../reviews/rca-shield-rethrow-stack-2026-09-22.md).

Both `CrashReportService` call sites use the same overload, the cheap early one that feeds `CrashBundleThrottle` and the one inside `ComposeContext`. They MUST agree: deriving the identity two different ways would admit a bundle under one signature and file it under another. The walk stays cheap enough for the early path because it reads only already-materialised managed state, no collectors.

## Key Files

| File | Purpose |
|---|---|
| [Main/Features/CrashReport/Domain/](../../Main/Features/CrashReport/Domain) | 19 record types, pure CLR DTOs, no TaleWorlds deps (ADR-007) |
| [Main/Features/CrashReport/Rendering/PlainTextCrashReportRenderer.cs](../../Main/Features/CrashReport/Rendering/PlainTextCrashReportRenderer.cs) | Sectioned text format for log + clipboard |
| [Main/Features/CrashReport/Rendering/JsonCrashReportRenderer.cs](../../Main/Features/CrashReport/Rendering/JsonCrashReportRenderer.cs) | Newtonsoft.Json serialization for bundle |
| [Main/Features/CrashReport/Rendering/CrashBundleWriter.cs](../../Main/Features/CrashReport/Rendering/CrashBundleWriter.cs) | ZIP via in-BCL `System.IO.Compression.ZipArchive` |
| [Main/Features/CrashReport/Collectors/](../../Main/Features/CrashReport/Collectors) | 14 collectors + 5 utility classes (RingBuffer, DllHasher, CrashSignatureCalculator, ExceptionFrameBuilder, StackFrameSnapshotBuilder) |
| [Main/Features/CrashReport/Adapters/ButterLibExceptionHandlerAdapter.cs](../../Main/Features/CrashReport/Adapters/ButterLibExceptionHandlerAdapter.cs) | Reflection-only adapter for ButterLib's `ExceptionHandlerSubSystem.Disable()` |
| [Main/Features/CrashReport/Hooks/Patch37_CrashReport.cs](../../Main/Features/CrashReport/Hooks/Patch37_CrashReport.cs) | 5 Harmony Finalizer patches + category marker |
| [Main/Features/CrashReport/Hooks/Native2ManagedPatcher.cs](../../Main/Features/CrashReport/Hooks/Native2ManagedPatcher.cs) | Attaches the crash finalizer to the callback-shim allowlist, and holds `Native2ManagedBridge` |
| [Main/Features/CrashReport/Hooks/Native2ManagedTargets.cs](../../Main/Features/CrashReport/Hooks/Native2ManagedTargets.cs) | The callback-shim allowlist, one stated reason per entry |
| [Main/Features/CrashReport/Hooks/AppDomainExceptionHook.cs](../../Main/Features/CrashReport/Hooks/AppDomainExceptionHook.cs) | `AppDomain.CurrentDomain.UnhandledException` safety net |
| [Main/Features/CrashReport/CrashReportService.cs](../../Main/Features/CrashReport/CrashReportService.cs) | Composes context, renders, writes log + bundle, notifies player |
| [Main/Features/CrashReport/CrashReportIoC.cs](../../Main/Features/CrashReport/CrashReportIoC.cs) | DryIoc singleton registrations |
| [Main/Features/CrashReport/CrashReportSettings.cs](../../Main/Features/CrashReport/CrashReportSettings.cs) | MCM settings page |
| [Main/Features/CrashReport/DevTriggers/](../../Main/Features/CrashReport/DevTriggers) | QA-only throw triggers + tagged `TaomDevTriggerException` |
| [Main/Features/CrashReport/UI/CrashNotifier.cs](../../Main/Features/CrashReport/UI/CrashNotifier.cs) | `InformationManager.ShowInquiry` 2-button dialog (Continue / Open Bundle Folder); the log path is shown absolute |
| [Main/Features/CrashReport/BugReport/](../../Main/Features/CrashReport/BugReport) | Player bug report: `BugReportFiles` (pure rules), `BugReportSources` (files from the previous session), `BugReportStartup` (MCM button, next-start offer) |
| [Main/Features/CrashReport/UI/BugReportNotifier.cs](../../Main/Features/CrashReport/UI/BugReportNotifier.cs) | The offer and result inquiries; English rows `taom_bugreport_*` in `taom_module_strings.xml` |

## Dependencies

- `System.Management` (.NET Framework 4.7.2 BCL) — WMI for GPU info
- `System.IO.Compression` + `System.IO.Compression.FileSystem` (.NET BCL) — ZIP bundle
- `HarmonyLib` 2.4.2 — Finalizer attribute + reflection patching
- `Newtonsoft.Json` 13.0.3 (already a TAOM PackageReference) — JSON renderer
- `Bannerlord.MCM` 5.12.1 (existing) — settings page
- `TaleWorlds.{DotNet,Engine,MountAndBlade,ScreenSystem}` — patch targets, type references

No new third-party dependencies.

## Tests

[TAOM.Tests/Features/CrashReport/](../../TAOM.Tests/Features/CrashReport), among them:

- `ExceptionFrameBuilderTests` — depth cap, null handling, inner-chain walking, `Data` dictionary
- `StackFrameSnapshotBuilderTests` — null exception, real thrown exception
- `CrashSignatureCalculatorTests`: deterministic, sensitive to exception type and origin, ignores frames beyond depth 5, separates two crashes that differ only in their INNER exception while still deduplicating identical ones (#552), keeps an inner-less exception's signature identical to the old plain-type hash, caps the inner-chain walk, separates two exceptions of one type through one frame when a shield preserved different throw sites (`TAOM.ThrowSite`), including two `TargetInvocationException`s whose INNER sites differ, and ignores a non-string value under that key
- `RethrowStackPreserverTests` (`TAOM.Tests/Infrastructure/Dependencies/`, 19): real in-process Harmony patches pinning the premise (a value-returning finalizer's rethrow drops the throw-site frame), PatchShield's own two finalizers keeping it across one and two rethrows, the recorded site staying the innermost and exactly five frames long, idempotency, the same instance returned, the rethrow counter kept apart from swallows, a priority-800 reporter finalizer seeing live frames before PatchShield's 400 preserves (and Patch37 declaring a priority above `Priority.Normal`), and IL call presence of the preserver on every shield rethrow path
- `RingBufferTests` — push order, overflow chronological, clear, capacity, empty snapshot
- `Patch37TargetShapeTests` (`BindingVerification`): every Patch37 target resolves, through the same resolver as `HarmonyPatchBindingTests`, and is not an overridable virtual
- `Native2ManagedTargetsTests`: every allowlisted shim resolves against the installed engine (`BindingVerification`); the list is exactly the reviewed shims, pinned by literal name (the assertion also rejects a duplicate or an extra entry); a missing assembly, type or method, or a lookup that throws, is reported and skipped
- `Native2ManagedBridgeTests`: with the toggle off the bridge hands back the same exception with `TAOM.ThrowSite` recorded; with the toggle on and the service unreachable its hand-back still names the throw site after a `throw` of the same object (what Harmony's wrapper does); with a reachable service (`RecordingCrashService`) a capture is swallowed with the callback origin, and the service is told it is off-main on a worker thread (also when the exception's `Data` is read-only) or with no recorded main thread, and not on the recorded main thread; `Finalizer` compares against the id the hook recorded (not off-main on the subscribing thread, off-main on a worker); with the toggle off on a worker thread the service is never called; with no exception it returns null
- `AppDomainExceptionHookTests`: `Subscribe()` records the subscribing thread as `MainThreadId`; `IsOffMainThread` is false only on the recorded thread, and true for an unset id; `OnUnhandled` passes the service `offMainThread: false` on the subscribing thread and `true` on a worker
- `CrashReportPatchHelperTests`: `HandleAndSwallow` with the service unreachable hands back the same instance, which keeps its throw site across that `throw`; with a reachable service it swallows and passes the origin; when the service throws it hands back the original with its throw site; re-entered from inside the service it hands the inner exception back without capturing it; with no exception it returns null
- `CrashBundleThrottleTests`: dedup, session cap and cooldown admission, and the 1, 2, 10, 100 suppression-log cadence
- [`McmSettingsCollectorTests`](../../TAOM.Tests/Features/CrashReport/McmSettingsCollectorTests.cs) (8): `Collect` skips a foreign-assembly class that declares its own `Instance` and runs none of its code (`Collect_SkipsAForeignClassThatDeclaresItsOwnInstance_AndRunsNoCode`) and lists TAOM's settings (`Collect_ListsTaomSettings`); a dropdown renders as its selected value, not its type name, and a dropdown whose selection is out of range renders a marker in parentheses instead of throwing; `ResolveInstance`, the `DeclaredOnly` second guard, skips a class that declares no `Instance` and runs none of its code (its constructor flag stays false), takes a class's own hiding `Instance` over the base, and resolves `TaomSettings` without throwing; the entry list omits `DiscoveryType`
- `PlainTextCrashReportRendererTests`: all 19 sections render, signature in header, inner exception chain, collector failures, and the "last segment only" note under both frame sections exactly when `TAOM.ThrowSite` is present

Components NOT unit-tested (per ADR-008 + the plan's "Not-tested:" trailer policy):

- The 5 Harmony Finalizers: `ModuleOnApplicationTickFinalizer` is exercised in game by both MCM dev triggers (the mission trigger's `OnMissionTick` runs inside `Module.OnApplicationTick`); the other four have no trigger. Both triggers return early while Enable Crash Capture is off, so they cannot test the master toggle's pass-through
- The live Native2Managed attach: only the `attached N of M` launch log line checks it; no trigger throws inside a callback shim, so the native toggle's pass-through has no in-game check
- `CrashReportService.HandleException` composition — depends on 14 collectors, each touching TaleWorlds APIs; integration-only
- TaleWorlds-facing collectors (`Modules`, `Assemblies`, `Campaign`, `Mission`, `Process`, `Gpu`, `Logs`) — best-effort with try/catch on every field; failure surfaces in `CollectorFailures` section
- MCM settings reflection collector: `McmSettingsCollectorTests` covers value rendering, `Instance` resolution and the ownership gate through `Collect()` (a foreign class is skipped, TAOM's settings are listed); the live MCM provider path in a running game is not unit-tested
- `CrashNotifier` — `InformationManager.ShowInquiry` requires a running engine
- `ButterLibExceptionHandlerAdapter` — reflection wrapper, exercised by integration

## How-To

### Trigger a test crash to validate the pipeline

1. Launch the game with TAOM.
2. Open MCM → **TAOM — Crash Report** → **QA — Dev Triggers**.
3. Toggle either:
   - **Throw On Next Application Tick** — fires on the main menu (no mission needed).
   - **Throw On Next Mission Tick** — start a mission first, then flip.
4. Within ~1 tick: the Inquiry dialog appears with "Exception: TAOM.Features.CrashReport.DevTriggers.TaomDevTriggerException" plus paths to the log + bundle.
5. Mission-tick trigger only: the battle keeps running after you close the dialog, and the TAOM log holds one `[TickRecovery]` ERROR line: the throw left `Mission.OnTick` after the engine cleared `tickCompleted`, and Patch91b restored it ([mission-tick-guard.md](mission-tick-guard.md)). A frozen game here means the guard is off; look for `[TickRecovery] off` near the top of the log.
6. The MCM toggle auto-resets to OFF.

### Verify a captured crash

```bash
# Find the most recent bundle.
ls -t Logs/taom_crash_*.zip | head -1

# Inspect contents:
unzip -l Logs/taom_crash_<...>.zip

# Read the plain-text report:
unzip -p Logs/taom_crash_<...>.zip report.txt | less
```

Grep the live log for the report (each line is prefixed `[CrashReport]`):

```bash
grep '\[CrashReport\]' Logs/taom_debug_*.log
```

### Disable a captured section

Crash UI doesn't expose per-section toggles in v1 — every collector runs by default. To skip an expensive collector, edit `CrashReportSettings` and add a new toggle, then gate the collector call in `CrashReportService.ComposeContext`.

### Coexist with another crash mod (BEW, third-party)

Default: TAOM's handler wins on the Patch37 targets (rows 1 to 5: priority 800, first registration, suspends BUTR). The row 6 callback shims carry TAOM's bridge at Harmony's default 400, so another mod's finalizer above 400 on those shims runs before it; whether BEW patches them is unverified. If you want another mod's UI:

1. MCM → **Master** → uncheck **Suspend BUTR Exception Handler**.
2. MCM → **Master** → uncheck **Enable Crash Capture**.

No restart is needed before TAOM's first capture of the session: TAOM's finalizers stay installed but pass every exception through, so the other mod's Finalizers take over. After a capture with Suspend BUTR on, TAOM has already called ButterLib's `Disable()`, and nothing in TAOM re-enables it: re-enable it on ButterLib's own MCM page or restart the game.

## Performance

- **Boot cost: one `harmony.Patch` per target.** Each attach cost about 120 to 190 ms on the maintainer's desktop on 2026-09-23 (the old sweep of all 247 `*CallbacksGenerated` methods cost 29 to 33 s on 30 of 30 launches, and PatchShield timed 186 ms per attach in the same process). On 11 player processes the same 247-method sweep took 0 to 1 s, under about 8 ms per attach ([followup-patch-tax.md](../../plans/_audit/2026-09-23-opus/followup-patch-tax.md)), so the saving is large on that desktop and about a second for players. The 16-entry allowlist drops 231 attaches at boot; the ten combat entries added on 2026-09-24 (#650) have no measured attach time yet. `[CrashReport] Native2Managed: attached N of M Finalizer(s) in X ms` in `taom_debug.log` shows the current cost. Before plan 007, PatchShield's pass 2 also attached a finalizer to each shim at the first game start (it shields every patched method not declared in a TAOM assembly, outside its namespace exclusions, and `ManagedCallbacks` was not excluded), so the allowlist also dropped about as many of those attaches. Since plan 007, pass 2 skips the `ManagedCallbacks` namespace (`PatchShieldPolicy.ExcludedTargetNamespacePrefixes`), so that second attach no longer happens.
- **Steady-state cost: small, not zero.** Harmony runs a finalizer on every call of its target (with a null `__exception` on success, which returns at once), and the patched method becomes a replacement wrapped in try/catch. The combat callbacks run once per hit, block, missile or agent removal; that cost is unmeasured. PatchShield adds nothing to it: plan 007 put `ManagedCallbacks` on its exclusion list (`PatchShieldPolicy.ExcludedTargetNamespacePrefixes`), so its pass 2 attaches no finalizer to a shim. Before that, and until plan 034 on every other target, a shield finalizer took `__originalMethod`, so Harmony's wrapper called `MethodBase.GetMethodFromHandle` (a reflection-cache lookup that allocates and takes a lock) on every call, per hit for the combat entries ([lessons/harmony-il.md](../reviews/lessons/harmony-il.md), #331).
- **Suppression log cadence trades recency for volume.** A throw that recurs every frame logs its 1000th occurrence after about 17 s at 60 fps and its 10,000th after about 3 minutes, so before a later hard crash the last suppression line can be minutes old. The bundle (occurrence 1) and the lines at 2, 10 and 100 remain.
- **WMI for GPU info** runs once per captured crash (not per tick). ~50ms typical.
- **MCM reflection collector** scans every loaded assembly for `AttributeGlobalSettings<>` derivatives — runs once per captured crash. ~10ms typical.

## Risks & Known Limitations

- **Other mods' `OnSubModuleLoad` throws are not captured.** TAOM applies Patch37 inside its own `OnSubModuleLoad`, and a finalizer on the base `MBSubModuleBase.OnSubModuleLoad` would never see an override's throw, so none is attached; those throws land in vanilla or BUTR. TAOM applies its own categories through `TryPatchCategory`, so a binding that no longer resolves logs a `[PatchApply]` error and stops that one category at its failing class instead of failing the load (a class whose attribute names a type the engine no longer has is skipped and reported on its own: `PatchCategoryIndex` indexes the categories class by class, where Harmony's own index would fail every category, #653). Patch37 is still registered first so its tick finalizers are live as early as possible.
- **Most native-to-managed callbacks are no longer wrapped.** The 2026-09-24 allowlist keeps 16 of the 247 shims. A managed throw inside any of the other 231 (for example `Agent_OnDismount`, `Agent_OnMount` or `Agent_UpdateAgentStats` in `CoreCallbacksGenerated`) is caught only if it unwinds through native code into a Patch37 finalizer such as `Mission.Tick`; whether it can is UNVERIFIED, so such a throw may now reach vanilla's handler, or crash to desktop with no bundle. The sixth entry is the tableau render callback `RenderTargetComponent_OnPaintNeeded`, which raises `RenderTargetComponent.PaintNeeded`, the render function each `TableauView.AddTableau` caller registers (`CharacterTableau`, `BasicCharacterTableau`, `ItemTableau`, `BannerTableau` and `BrightnessDemoTableau` in `TaleWorlds.MountAndBlade.View`, `MapConversationTableau` in `SandBox.View`, v1.5.3). It replaced `BannerlordTableauManager_RequestCharacterTableauSetup` on 2026-09-24 (#650), because nothing in v1.5.3 assigns that one's `RequestCallback`. Which thread native runs the tableau and thumbnail callbacks on is UNVERIFIED; a capture there off the main thread takes the reduced path like any other bridge capture.
- **Mission combat callbacks (on the allowlist since 2026-09-24, #650).** The maintainer put the ten combat callbacks below back on the allowlist once the bridge told the service about its off-main-thread captures (see "Off-main-thread captures" under Catch points). The trace (installed v1.5.3) finds a path into TAOM code for each. Several can arrive off the main thread (`harmony-patches.md`, "Which thread runs your target"), and such a capture writes a bundle without its Mission and Campaign sections and shows no inquiry. A capture swallows the throw, so native gets the callback's default result (for example `false` from `Mission_MissileHitCallback`, 0 from `Mission_OnAgentHitBlocked`), as it did under the 247-shim sweep before 2026-09-24. Swallowing is not recovery: the rest of the managed method is abandoned. A throw in one behaviour's `OnAgentRemoved` skips the later behaviours, `_activeAgents.Remove` and `Agent.OnRemove` (`Mission.cs:3019-3040`), and a throw in `OnAgentDeleted` skips `_allAgents.Remove` and `Agent.OnDelete`, while the game continues. Native also reads back every `ref` and `out` argument as the managed side left it: `Mission.MissileHitCallback` writes `out extraHitParticleIndex` only after `AgentApplyDamageModel.DecideMissileWeaponFlags` (`Mission.cs:5789-5790`), which `TaomCombatMechanicsModel` overrides, and the hit callbacks pass their collision data by `ref`. What native does with such values is UNVERIFIED.

  | Callback (`CoreCallbacksGenerated`) | Managed target (v1.5.3) | TAOM code reached |
  |---|---|---|
  | `Mission_MeleeHitCallback` | `Mission.MeleeHitCallback` | `OnMeleeHit` (`SignatureStrikesMissionLogic`); `TaomCombatMechanicsModel.DecideWeaponCollisionReaction` (campaign) and `TaomCustomBattleDamageModel.DecideWeaponCollisionReaction` (Custom Battle); `RegisterBlow` into `Agent.HandleBlow`: `Mission.OnAgentHit` (`BehaviorTreeMissionLogic.OnAgentHit`, `CareerPerkMissionBehavior.OnScoreHit`), `Agent.Die` and `Agent.HandleBlowAux` (BlowDiagnostics and Spider patches) |
  | `Mission_MissileHitCallback` | `Mission.MissileHitCallback` | the same `RegisterBlow` chain |
  | `Mission_ChargeDamageCallback` | `Mission.ChargeDamageCallback` | the same `RegisterBlow` chain |
  | `Mission_FallDamageCallback` | `Mission.FallDamageCallback` | the same `RegisterBlow` chain |
  | `Mission_MissileAreaDamageCallback` | `Mission.MissileAreaDamageCallback` | the same `RegisterBlow` chain |
  | `Mission_OnAgentHitBlocked` | `Mission.OnAgentHitBlocked` | `Mission.OnAgentHit`: `BehaviorTreeMissionLogic.OnAgentHit`, `CareerPerkMissionBehavior.OnScoreHit` |
  | `Mission_GetDefendCollisionResults` | `Mission.GetDefendCollisionResults` | `MissionCombatMechanicsHelper.GetDefendCollisionResults`: `TaomCombatMechanicsModel.DecideCrushedThrough` (campaign) and `TaomCustomBattleDamageModel.DecideCrushedThrough` (Custom Battle) |
  | `Mission_OnAgentRemoved` | `Mission.OnAgentRemoved` | `OnAgentRemoved` in `BehaviorTreeMissionLogic`, `CareerPerkMissionBehavior`, `EnlistmentMeritMissionBehavior`, `FieldCommissionMissionLogic`, `MountDespawnMissionBehavior`; `Agent.OnRemove` into `BehaviorTreeAgentComponent.OnAgentRemoved` |
  | `Mission_OnAgentDeleted` | `Mission.OnAgentDeleted` | `OnAgentDeleted` in `BehaviorTreeMissionLogic`, `AdvancedCombatBehavior`, `CareerPerkMissionBehavior`, `MixedFormationsMissionBehavior`, `MountDespawnMissionBehavior`, `SignatureStrikesMissionLogic` |
  | `Mission_OnAgentShootMissile` | `Mission.OnAgentShootMissile` | `OnAgentShootMissile` in `BehaviorTreeMissionLogic`, `ElephantMissionBehavior` |

  Not combat, left out: `Agent_OnDismount` and `Agent_OnMount` (`Mission.OnAgentDismount`/`OnAgentMount`: `WargMissionBehavior`, `BehaviorTreeMissionLogic`) and `Agent_OnAgentAlarmedStateChanged` (`BehaviorTreeMissionLogic`). `Mission_GetAgentState` reaches no TAOM override.
- **Crash UI re-entry.** A throw in our own collector or renderer would loop. Two layers of thread-static `_handling` flags break the loop and let the original exception bubble out to vanilla.
- **Unexpected-end offer, limits.** It reads only the previous log: an Alt-F4 or a process killed by Steam or Windows also lacks the unload line, so the offer says "ended unexpectedly", not "crashed". A session that never wrote a log offers nothing. Two game copies sharing one `Logs` folder would compare each other's logs. Discord takes files of 10 MB without Nitro; a zip with a crash dump can be larger, and the player then needs another host.
- **ZIP bundle write to `Logs/`.** If `Logs/` is read-only or full, only the log line lands (no bundle). Bundle write is wrapped in try/catch.
- **Frame timing buffer not yet populated.** v1 instantiates the `FrameTimingBuffer` singleton but no hook pushes into it. v2 will add a `Mission.Tick` / `ScreenManager.Tick` Postfix that samples `dt`. For now the section shows 0 samples.
- **TAOM-state collectors are stubs.** `CareerStateSnapshot`, `SpecialResourceEntry`, etc. are part of the DTO but the collector returns null/empty until each feature wires a state-provider lambda. Comprehensive captures of these will land per-feature as PRs ship.

## Future Enhancements (v2 candidates)

- Frame-timing Postfix hook
- CampaignEvents ring buffer subscription (subscribe to every CampaignEvents.* at session start)
- Per-feature state providers (career, resources, feats, messengers, revolt) wired into `TaomStateCollector`
- Gauntlet overlay replacing the InquiryData dialog (richer formatting, copyable sections, screenshot button)
- Per-section MCM disable toggles
- Save-game attachment toggle (currently the player attaches manually; the bug report leaves saves out too)
- Crash signature de-dup ring buffer (suppress duplicate-signature crashes after N within a session)

## Changelog

- 2026-11-14: **Player bug report.** MCM button "Make Bug Report" and an offer on the first main menu after a session whose log lacks `[Shutdown] clean module unload`; both write `Logs/taom_report_<utc>.zip` with the crash bundle's files, the previous session's TAOM log and rgl log, and the engine's crash folder from that session. The crash bundle's `rgl_log.txt` is now always the main rgl log (the `rgl_log_*.txt` pattern also matched `rgl_log_errors_*.txt`), and the crash dialog shows the log path absolute.
- 2026-10-31: **Swallowed exceptions reported, silent catch ratchet** (#1073). The behaviour tree wrapper, the enlistment lord-conversation gate, character creation, hero race, order of battle and army targeting catches report through `Outcomes.Swallowed`. The enlistment menu and detach hooks already logged their failures, so only the guards around their log calls gained a `swallow-ok:` comment. `SilentCatchRatchetTests` holds every other silent catch in a patch file to its baseline.
- 2026-10-31: **Session summary in the bundle** (#1071). An admitted crash writes the `[Session] summary reason=crash` lines before the log tail is collected.
- 2026-10-23: **Third-party settings are not collected, by design** (#982). `McmSettingsCollector.Collect` enumerates only TAOM's own assembly, so no third-party settings class is read inside crash handling and no third-party value is copied (TAOM's own getters still ask MCM, which can consult other mods' external providers: a known limitation); `ResolveInstance` looks up only an `Instance` the class declares itself (`DeclaredOnly`) as a second guard. The `DiscoveryType` row is removed from the listing. `FlattenHierarchy` is not used: it throws `AmbiguousMatchException` on TAOM's classes.
- 2026-10-23: **TAOM's settings appear in bundles** (B8). The four TAOM settings classes now declare their own static `Instance`, so the MCM Settings section lists them on clients and on a dedicated server (where it shows the values from `taom-server-settings.json`). Dropdowns render as their selected values instead of the `Dropdown` type name.
- 2026-09-24: **Boot cost and dead finalizers** (plan 006). The Native2Managed sweep patched all 247 `*CallbacksGenerated` methods and cost 29 to 33 s of every launch on the maintainer's desktop (0 to 1 s on player machines); it is now an allowlist of six shims (`Native2ManagedTargets`) and logs its attach time. Four Patch37 finalizers on empty base virtuals were deleted. Both MCM toggles are read at capture time (the `OnSubModuleLoad` gate always saw a null MCM instance) and no longer ask for a restart. Suppression log lines for a recurring crash are written at occurrences 1, 2, 10, 100 and so on.
- 2026-09-24: **Maintainer decisions** (#650). The sixth allowlist entry is now `RenderTargetComponent_OnPaintNeeded`, the tableau render callback, in place of the never-armed `BannerlordTableauManager_RequestCharacterTableauSetup`. Every exception the bridge or `CrashReportPatchHelper.HandleAndSwallow` hands back now goes through `RethrowStackPreserver.PreserveForRethrow`, so Harmony's rethrow keeps the throw site. The bridge stays at Harmony priority 400, the suppression log keeps its powers-of-ten cadence with no time floor, and capture stays on by default with Enable Native-to-Managed Capture as its toggle.
- 2026-09-24: **Combat callbacks and off-thread captures** (#650). The bridge marks a capture made on any thread other than the one `AppDomainExceptionHook.Subscribe()` recorded at `OnSubModuleLoad` (or with no recorded thread) as off-main, so the service takes its reduced path. The ten mission combat callbacks with a traced path into TAOM code are back on the allowlist, now 16 entries; mount, dismount and alarmed-state stay out.
- 2026-09-24: **Review follow-ups** (#650). The off-main verdict now reaches the service as a `HandleException` parameter from both the bridge and the AppDomain hook, instead of a mark in `Exception.Data` that a read-only `Data` silently dropped; the hook logs the main thread id it records. The Enable Native-to-Managed Capture hint names the tableau and combat callbacks.
- 2026-09-24: **Added the TAOM build stamp to the Identity section** (plan 017, #658). `report.txt` prints a `Build:` line, `manifest.txt` a `TAOM build:` line and `report.json` gains `TaomBuild`: the assembly's `InformationalVersion`, which names the commit and carries `.dirty` or `nogit` when the build could not prove a clean tree. `TaomVersion` alone is shared by every commit since the last version bump.

- 2026-09-01: **Added the System Memory section + the header memory verdict** (#385 follow-up). The bundle carried no commit or headroom figure, which is the exact number #385 was diagnosed by. Reuses `MemorySampleReader` and delegates the threshold to `MemoryPressureSampler.IsLowHeadroom` rather than copying its constants; the snapshot is a nullable sibling record so a failed read renders `(unavailable)` instead of zeros.

- 2026-06-15 — Deduplicated crash bundle ZIPs: new session-scoped `CrashBundleThrottle` (dedup + ≤25/session cap + 30s cooldown) at the `HandleException` chokepoint so a per-tick recurring crash produces exactly one zip instead of hundreds; 10 throttle tests added.
- 2026-05-25 — Codex adversarial review (Review 41): 8 confirmed findings fixed (2 HIGH including post-reload disposed-logger Finalizers and a decorative `EnableCrashCapture` toggle, plus 4 MED / 2 LOW such as the dead per-frame Harmony-correlation block).
- 2026-05-25 — Initial feature: TAOM-native comprehensive crash diagnostic capture — 10 Harmony Finalizers (Patch37_CrashReport) + `*CallbacksGenerated` reflection hooks + AppDomain safety net, full sectioned `report.txt`/`report.json` capture, ZIP bundle, ButterLib coexistence, and a dedicated MCM page.

## GitHub Issue

- **Issue:** #650 [Crash capture: 247 callback patches per boot, dead toggles, 4 finalizers that never fire](https://github.com/haterade22/TAOM/issues/650)
- **Status:** Open. Owed in game: the boot time and the `attached 16 of 16` line (the combat entries' attach time is unmeasured), an off-main-thread capture's bundle (a QA throw in a TAOM `OnAgentRemoved` override, which reaches the bridge through `Mission_OnAgentRemoved`, often off the main thread), the `main thread id N recorded` line against a `MissionThreadGuard` "main N" line from the same session, live MCM toggling, a large-battle frame-time check of the per-hit cost, and the probe for a throw in a dropped callback, raised by native through a shim that is not on the list (for example a behaviour's `OnAgentDismount`, through `Agent_OnDismount`, when a mount dies under its rider)

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/battle-load-diagnostics.md](./battle-load-diagnostics.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/troubleshooting.md](../modding/troubleshooting.md)
- [docs/reference/provenance-register.md](../reference/provenance-register.md)
- [docs/reference/scripted-melee-strikes.md](../reference/scripted-melee-strikes.md)

<!-- backlinks-end -->
