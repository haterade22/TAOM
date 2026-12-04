# Native Agent Capacity

Status: in progress (generator, plan, apply service, adapters, module and the Host Size Limit setting are written and unit tested; nothing has run in game yet).

## Overview

Bannerlord's native Mission object holds 2,040 agent slots. TAOM raises that number itself, in process, from C#, by rewriting the engine's own size and offset constants in `TaleWorlds.Native.dll` before any Mission exists. The player picks 2,040 (off, the default), 4,080, 6,120, 8,160, 12,240, 16,320 or 20,400. Single player only.

## Why This Exists

- **Vanilla behavior:** `IMBAgent.GetMaximumNumberOfAgents` returns 2,040, and the Mission constructor lays out fixed arrays of that size. A battle cannot hold more agents than slots, so battle size and the managed slot budget stop there.
- **TAOM requirement:** large Middle-earth battles (the host fights of the War of the Ring) need more live agents than 2,040.
- **Without this feature:** every battle is capped at the vanilla slot count.

## Architecture

### Design Challenge

The slot arrays sit inside one 18 MB Mission object, and every field after the first slot array is reached by a fixed displacement from the Mission pointer. Growing the arrays moves everything behind them: 1,673 field rewrites (1,671 instruction fields plus two fields of one `.rdata` row), each the same length as the bytes it replaces. No code cave, no new instruction, no detour.

### Solution Approach

Relocate the tail. Pool A (the `Agent[C]` array of `0xC60` bytes each) does not move, so agent pointers and pointer-to-index arithmetic stay valid. Everything from pool A's link table to the end of the Mission moves by a slope that depends on the segment. Per added slot the Mission grows by 8,330 bytes.

Four pieces:

1. **Generator** (`tools/native_agent_capacity/`, Python, offline). Derives the Mission layout from the engine code, finds every site, and writes the site list for one DLL build. Step 2, done.
2. **Resource** (`Main/_Module/ModuleData/agent_capacity/native_agent_sites.json`). The generated site list, keyed by the SHA-256 of `TaleWorlds.Native.dll`. Step 3, done.
3. **`AgentCapacityPlan`** (`Main/Features/AgentCapacity/`, pure C#, no TaleWorlds types). From the resource, the DLL identity and a capacity N it produces the write batch (one entry per field, plus one region per instruction or data row for the byte comparison), compares read bytes with it before the write and after it, and refuses with a named reason (unknown build, header mismatch, N not a multiple of 120, N out of range, a value that does not fit, an inconsistent resource, a byte mismatch). Step 3, done.
4. **Apply** (adapters, thread barrier, entry at the first main menu, MCM setting). Steps 4 to 6, written; not yet run in game. See "How a failed apply ends".

### Rules the generator follows

| Rule | What it does |
|---|---|
| Capacity | `GetMaximumNumberOfAgents` is `mov eax, C; ret`; C comes from its bytes |
| Layout | The slot pool constructor, the Mission constructor and the allocation give every segment; each size is checked against C x stride arithmetic, and any mismatch stops the run |
| Field displacement | Every memory displacement inside a moved range, in the four frames (Mission, pool, container, record array) |
| Image-relative filter | Jump and data tables read as `[imagebase_reg + idx*4 + RVA]`; a hit whose register holds the image base is dropped unless its value is a confirmed field |
| Interior filter | A displacement deep inside a slot array belongs to another object |
| Confirmation | A value is a Mission field when a confirmed function uses it, seeded from the constructor, the `IMBMission` engine methods and pool-table users; the rest is a review item |
| Counts | C, C-1 and C+1 in Mission, pool, container and record-array code, or beside a vector call stride |
| Sizes | 2C and 8C in Mission code need a decision; `patch` writes 2N or 8N (`count` with a scale). On v1.5.7 two agent buffers in 0x5b0440 are 8C bytes and are filled with `lock xadd` and no bounds check (0x6020f3), so they are patched. 2048, 2047 and 2046 are the 11-bit agent flag: dropped under `test`, `and`, `or`, `xor` or `bt`, a decision otherwise, and a `patch` on them stops the run |
| Unrolled loops | `mov r32, C/k` with a `sub/dec` and backward `jne` and a pointer step of k x stride |
| Folded index | `add reg, K` where K x scale is a moved field and `reg*scale` is used as an index |
| Compression row | The `{min, max, bits}` row with the most Mission users holds agent ids on the wire. The run refuses (exit 1) when no row exists, the top row has no Mission user, or two rows tie; a `keep` decision takes a row out of the contest and a `patch` decision picks it |

Anything outside these rules is a review item. A person reads it and records `patch` or `keep` in `decisions.json` under the DLL hash. Exit code 0 means complete. A value other than `patch` or `keep` in `decisions.json` stops the run. Unrolled-count candidates (`mov r32, C/k`) that no stride-stepping loop claims are not patched; `summary.txt` counts them under "excluded by rule".

### How a failed apply ends

The apply service logs one outcome line and never throws. A window that stops before its first write (another thread busy in a patched function, a thread error, a timeout) is tried again, 5 attempts 10 ms apart. Three results are not tried again: a no-GC region that another thread's allocation ended (the writer's prepare step is not redone), a managed debugger attached when the window opened (`reason=debugger`), and too many threads. A throw after the first write of an attempt has started counts as poisoned, not as a thread error. A write that fails half way is rolled back, or completed (rolled forward) and verified; each has its own outcome line.

The breaker marker is written before the first window and removed after the first call into the patched engine code has returned and read N, so a hang or crash in between leaves it. It also stays when that check reads another value (`managed-mismatch`) or anything throws after the window opened. The next launch then skips the change with a one-button notice, and the launch after that tries again. A poisoned engine (a failed write that could be neither rolled back nor forward) shows the exit box, detaches the engine's watchdog by name when it exists, and ends the process. The exit runs in a `finally`: a throw in the log line, the outcome, the writer's release or the box itself does not stop it. It keeps the marker on purpose: the next launch takes the breaker skip and shows its notice instead of running the same change into the same state.

### The engine's Watchdog is a native debugger

On a launch without `no_watchdog` the engine starts `Watchdog.exe`, which attaches with `DebugActiveProcess` before the main menu. `IsDebuggerPresent` is therefore true on every normal launch, and a writer that refuses on it never writes. Only a managed debugger (`Debugger.IsAttached`) stops the window. A breakpoint that a native debugger has set in a patched site changes that site's bytes, and the byte check refuses. `Writer_NeverAsksForANativeDebugger_TheEnginesWatchdogIsOneOnEveryNormalLaunch` keeps the check out.

The notice after a failed launch shows while no `Game` exists, so its button text is a `TextObject`: `GameTexts` is null until the first `Game` starts.

### Residual risk: a collection while threads are held

The window suspends other threads one at a time, managed ones included. If another managed thread starts a garbage collection in that gap (the no-GC region ends when its budget runs out), the collection waits for a thread the window already suspended, and the window's next native call return waits for the collection: this launch hangs. Every call the window makes is bound and run once before the window opens, and the window refuses to start when the region has already ended, but the gap is not closed. The marker makes the next launch skip. UNVERIFIED in game: no run has hit it.

### Capacity rules

N is a multiple of 120 (8 for 16-byte alignment, 3 and 10 for two unrolled loops) and at most 32,760 (16-bit link tables). The Mission grows by 8,330 bytes per added slot (35 MB at 4,080, 69 MB at 8,160, 103 MB at 12,240, 137 MB at 16,320, 171 MB at 20,400; vanilla 18 MB). At 20,400 the largest new value is the allocation size, 171,308,144, well inside the signed 32-bit displacements and the 32-bit allocation size; the agent id compression row grows from 11 to 15 bits (14 at 12,240 and 16,320). `Plan_HighestCapacity_StillFitsEveryField` plans 32,760 against every field width. The agent id compression row changes the wire format, so the patch is single player only.

### TAOM's own tables by agent index

An agent index is below the slot count, so a TAOM table keyed by it must cover the highest choice. The troop role tables (auras, role effects, poison) take their size from `AuraBoostTable.AgentIndexBits` (15 bits, 32,768 slots); they held 2,048 until this feature, and every soldier above that would have lost his auras and effects in silence. `AuraBoostTableTests.Slots_CoverEveryAgentIndexOfEveryHostSizeLimit` fails when a new choice passes the tables. The other readers of the count (Large Battles, the Fords, the arena waves, the howdah and mumakil crews) ask the engine live.

### Resource format

`native_agent_sites.json`, one entry per DLL build, keyed by `sha256`, with the file size, PE timestamp and `SizeOfImage`, the layout numbers, the patched functions' `.pdata` ranges, and one row per site: `rva`, field offset `off`, width `w`, the whole instruction (or data row) bytes `b`, the old field value `old`, an `op` that says how the new value follows from N, and `sg` when the field is signed. Ops: `alloc`, `remap` (frame and scale), `count` (delta, and a scale of 1, 2, 4 or 8 that defaults to 1), `div` (k), `compMax` and `compBits`. The C# plan evaluates the ops from the layout, so one resource serves every N. Regenerate it with `tools/native_agent_capacity/emit_resource.py`; the generator's own output at every offered capacity is the golden data for the C# tests.

## Configuration

One MCM setting, Host Size Limit (see "Setting and in-game check"). It is not part of the co-op settings fingerprint: the apply service stands down whenever a co-op module is active, so `CoopSettingsRelevance` excludes it.

## Key Files

| File | Purpose |
|------|---------|
| `tools/native_agent_capacity/natlib.py` | PE sections, `.pdata` bounds, capstone sweep |
| `tools/native_agent_capacity/mission_layout.py` | derives the Mission layout and the segment remap for any N |
| `tools/native_agent_capacity/mission_sites.py` | the site generator |
| `tools/native_agent_capacity/decisions.json` | manual decisions per DLL hash (13 patch, 15 keep on v1.5.7) |
| `tools/native_agent_capacity/emit_resource.py` | writes the shipped resource and checks it against the generator |
| `Main/_Module/ModuleData/agent_capacity/native_agent_sites.json` | the shipped site list |
| `Main/Features/AgentCapacity/AgentCapacitySiteList.cs` | resource model and validating parser |
| `Main/Features/AgentCapacity/AgentCapacityPlanner.cs` | plan, preflight and refusal reasons |
| `Main/Features/AgentCapacity/AgentCapacityChoice.cs` | setting index to N (Off 2,040, 4,080, 6,120, 8,160, 12,240, 16,320, 20,400); new choices go last so a saved index keeps its N |
| `Main/Features/AgentCapacity/AgentCapacityBatchBuilder.cs` | plan to the write batch: regions, pages and their protection, flush span |
| `Main/Adapters/NativeWriteBatch.cs` | plain data across the writer adapter boundary |
| `Main/Adapters/NativeBarrierRules.cs` | pure checks the thread barrier calls: range search, call test, stack chunk scan |
| `Main/Adapters/NativeImageAdapter.cs` | read side of the loaded engine module: base, path, `ReadProcessMemory`, file read |
| `Main/Adapters/NativeCodeWriterAdapter.cs`, `NativeCodeWriterAdapter.Window.cs`, `NativeCodeWriterNative.cs` | the writer: validation, buffers, binding, no-GC region, page protection (adapter); the code that runs while other threads are held (window); the P/Invokes |
| `Main/Adapters/NativeBarrierOutcome.cs` | integers the window fills: result, threads held, passes, busy thread and RVA, first failed RVA |
| `Main/Adapters/AgentCapacityEnvironmentAdapter.cs` | single-player launch, game or mission exists, the managed capacity cache, the two notices |
| `Main/Adapters/AgentCapacityMarkerAdapter.cs` | the hang and crash breaker marker file |
| `Main/Features/AgentCapacity/AgentCapacityApplyService.cs` | the orchestration: gates, plan, file and memory preflight, batch, retries (5 attempts, 10 ms apart), recovery outcomes, breaker marker, managed check, one outcome line |
| `Main/Features/AgentCapacity/AgentCapacityLines.cs` | the log lines and outcome details |
| `Main/Features/AgentCapacity/IAgentCapacitySettingsProvider.cs`, `AgentCapacitySettingsProvider.cs` | the setting's selected index (null when MCM has no instance) |
| `Main/Features/AgentCapacity/AgentCapacityModule.cs` | the feature module: registrations and the main-menu phase |

## Dependencies

None in the plan: it takes strings, numbers and byte arrays. The generator needs capstone and the engine-method map that `tools/native_decompile.py --engine-method IMBAgent.GetMaximumNumberOfAgents` caches beside its Ghidra project; it does not need Ghidra to run after that.

## Tests

- `tools/tests/test_native_agent_capacity.py`: unit tests of each generator rule on synthetic PE images (needs capstone, skipped without it); the installed-DLL tests (identity at 2,040, group counts, every site's bytes equal the file) run with `TAOM_NATIVE_AGENT_IT=1` and skip when the DLL or the engine-method map is absent.
- `TAOM.Tests/Features/AgentCapacity/AgentCapacityApplyServiceTests.cs` (with `AgentCapacityWorld.cs`, a synthetic engine file, headers, list and fake adapters): every gate, every refusal, the retry counts, rollback, roll forward, poisoned, the breaker, the marker order and the managed check.
- `TAOM.Tests/Adapters/AgentCapacityAdapterTests.cs`: the marker file, module reads on a system library, and the writer's refusals before any window opens. The window itself suspends real threads and has no unit test; its pure parts are in `NativeBarrierRules` and are tested.
- `TAOM.Tests/Features/AgentCapacity/`: parser validation, plan values against golden generator output at 2,040 (identity), 4,080, 6,120, 8,160, 12,240, 16,320 and 20,400, preflight and every refusal.

## Setting and in-game check

MCM, TAOM page, group Battle Size: **Host Size Limit** (`TaomSettings.NativeAgentCapacity`), Off (2,040, default), 4,080, 6,120, 8,160, 12,240, 16,320 or 20,400. It needs a restart and is read once, at the first main menu, by `AgentCapacitySettingsProvider`. Its hint text and the notice texts are `{=KEY}default` strings (keys `taom_mcm_group_battle_size`, `taom_mcm_NativeAgentCapacity`, `taom_mcm_NativeAgentCapacity_hint`, `taom_agentcap_breaker_title`, `taom_agentcap_breaker_text`, `taom_agentcap_exit_title`, `taom_agentcap_exit_text`); their English rows go in `taom_module_strings.xml`.

`AgentCapacityModule` (in `FeatureModules.All` before `SkeletonBufferModule`) runs the service in `OnPhase(MainMenu)`. The log has one `[Check] id=taom.agentcap.apply` line per launch (pass: `n regions pages threads passes attempts ms managed`; skip or fail: `reason=`) and the `[AgentCapacity]` lines. Expected on a normal launch: `result=pass ... attempts=1`. There is no `tools/ingame_checks` manifest yet: the reader and its gates only take `<issue>.toml` with a `fixed_in` commit, and Luiz waived an issue. Add `<N>.toml` for `taom.agentcap.apply` when one exists (pass `attempts=1`, fail on `result=fail`).

For the `helmets_full_off` and `helmets_full` command trial steps (#1728), `ClientSubModule.OnSubModuleLoad` arms the trial before `OnBeforeInitialModuleScreenSetAsRoot`, and `CommandTrialRun.Arm` sets `AgentCapacitySettingsProvider.TrialSelectedIndex = 1` (4,080 slots) in memory for that process only. In any normal launch without `TAOM_COMMAND_TRIAL`, `TrialSelectedIndex` stays null and nothing changes.

Still to check in game: a Custom Battle above 2,048 soldiers, a battle at 20,400 (frame time, memory), a siege, save and load, five battle reopenings, ten launches with `attempts=1`, one launch with the Steam overlay on, and the Skeleton Buffer Watch line in a 3,000-soldier battle.

## How to regenerate after an engine update

1. Run `python tools/native_decompile.py --engine-method IMBAgent.GetMaximumNumberOfAgents` once, so the engine-method map for the new DLL is cached.
2. `python tools/native_agent_capacity/mission_sites.py --capacity 2040 --out <dir>`: the identity run must change nothing.
3. Run it for each offered N. Exit 3 lists undecided items in `review.txt`; read each, add a `patch` or `keep` row with its reason to `decisions.json` under the new hash.
4. `python tools/native_agent_capacity/emit_resource.py` and commit the resource; the C# known-builds test pins the new hash.
   4b. `python tools/native_agent_capacity/emit_resource.py --golden-dir TAOM.Tests/Features/AgentCapacity/Golden` rewrites the golden files (`generator-sites-<N>.txt`, one per capacity in `CHECK_CAPACITIES`: 2,040, 4,080, 6,120, 8,160, 12,240, 16,320 and 20,400) from the generator. Review the diff: it is the independent oracle of the plan tests. `emit_resource.py --check` verifies the resource against the same capacities.
5. Check in game before shipping the new hash.

## Unverified

- Agent-indexed fixed-size structures outside the Mission object in the engine (none found by constants or masks; not provable statically).
- Native per-agent resources with their own pools (physics, ragdolls, sounds, AI).
- Five other 11-bit compression rows (`0xAE27F8`, `0xAE4340`, `0xAE4428`, `0xAE4808`, `0xAE4870`): kept, meaning unknown, multiplayer only.
- Everything at runtime: no in-game test has run.
- Renderer skeleton pools do not depend on the slot count (phase 3, separate feature; see [skeleton-buffer-guard.md](skeleton-buffer-guard.md)).

## Changelog

- 2026-12-03: the native debugger check is gone (the engine's Watchdog made it refuse on every normal launch) and the notice after a failed launch no longer throws.
- 2026-12-03: the troop role tables cover every choice (they refused an agent index of 2,048 or more); the hint names the Skeleton Buffer Guard.
- 2026-11-30: review fixes: the two 8C agent buffers in 0x5b0440 grow with N (they overflowed above 2,040 matching agents); the generator refuses a `patch` it cannot write and sends 2C, 8C and non-flag 2048 sites in Mission code to review.
- 2026-11-29: three more choices, 12,240, 16,320 and 20,400, after 8,160 (saved indexes keep their N); the generator checks them and writes their golden files; the hint gives the memory per choice and warns about processor time.
- 2026-11-28: the module, the setting (Battle Size, Host Size Limit), its provider and the 6,120 golden file; the player texts are keys with rows in a patch for the strings file.
- 2026-11-28: the apply service and its log lines (gates, retries, rollback, roll forward, poisoned, breaker), tested with fakes; the module and the setting are not wired yet.
- 2026-11-28: the four adapters (image, writer with its thread barrier, environment, marker); nothing calls them yet.
- 2026-11-28: the batch builder, the capacity choice and the barrier's pure checks added (no writer yet).
- 2026-11-28: generator moved into `tools/native_agent_capacity/` with rule tests; resource format and the pure `AgentCapacityPlan` added.

- 2026-11-28: review fixes: the breaker marker stays on a poisoned exit; a ended no-GC region and an attached debugger are not retried and the debugger has its own reason; pages open for each region's whole byte range (137 on v1.5.7, unchanged); the unused plan members are gone; the setting is excluded from the co-op fingerprint (372 relevant); the generator refuses an ambiguous compression row, counts unmatched unrolled-count candidates and validates `decisions.json`; `emit_resource.py --golden-dir`.

## GitHub Issue

- **Issue:** none; Luiz waived a new issue for this work.
- **Status:** In progress (in game, untested)
