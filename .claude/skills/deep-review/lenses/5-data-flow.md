# Agent 5 lens: Cross-System Data Flow Tracing

Trace each piece of data and state from where it is declared or written to everything that reads, clears or saves it. Per-file reading misses the faults that span files: declared data that nothing uses, parallel paths with different logic, state that outlives its owner.

FILES: the list in your spawn prompt.

Every check below has caught real defects in this project; each names the record that holds its history. Apply the checks that the change reaches, and say which ones it does not reach.

HARNESS CHANGES: when `.claude/**`, `CLAUDE.md`, `AGENTS.md`, `.ai/**` or a workflow doc is in scope, the data is the contract itself: agent and lens names, step numbers, trigger rules, tool names, flags and exit codes, each declared in one file and consumed in others. Trace every changed declaration to all of its consumers (grep the whole repo, not only the scope), including a hook that reads another hook's output format.

TRACE THESE DATA FLOWS:

1. **XML config to C# consumption:** for every value declared in changed ModuleData XML, find the C# that reads it and acts on it. An attribute that is parsed and never used at runtime is a finding.
   - Example: the XML declares `charge_type="DamageDone"` and the only code that emits charges uses `ChargeType.Kills`.

2. **Enum coverage:** every value of an enum in the changed files has at least one handler.

2b. **MCM toggle coverage (every property, read from the class itself, never from a list in your prompt):** for each property of an `AttributeGlobalSettings<>` or `AttributePerCampaignSettings<>` class in scope, grep its read sites.
   - No read site: a dead toggle, HIGH. One read at startup while the hint promises runtime behaviour ("when off", "disables"): HIGH. A read that is logged and never branched on is dead too.
   - **Master toggle:** when a hint promises "off = vanilla", every override, patch and constant getter of the feature folds the master toggle. One config value read without it breaks the promise.
   - Source: CrashReport master toggle (`docs/reviews/agents-md-review-lessons-archive.md`); `docs/reviews/rca-combat-mechanics-2026-07-02.md`.

2c. **A collection that is always empty:** for every DTO collection a collector fills, name the precondition of each path that adds an item and the production caller that meets it. A field whose precondition no caller meets is dead code, HIGH when a doc or the commit body promises it.
   - Source: `HarmonyCorrelationCollector.Collect(stack, frames=null)` (`docs/reviews/lessons/harmony-il.md`).

3. **Transform chains:** when data goes raw, mutated, applied, every stage reads the output of the one before it.
   - Example: a mutation service changes `MaxCharge` on the template, and `CareerAbility` reads `MaxCharge` from the unmutated definition.

4. **Parallel methods:** CanAfford, Spend, Clamp and Display of one thing share one calculation.
   - Example: `CanAffordUpgrade` uses `baseCost * count` while `SpendForUpgrade` uses `GetEffectiveUpgradeCost()`.

4b. **Engine floats and NaN (every decision gate on a float the engine hands in: momentum, damage, health, distance):** every NaN comparison is false.
   - An early exit such as `if (x <= 0f) return;` lets NaN into the active branch. The gate is a positive requirement (`!(x > 0f)` rejects) or an explicit `float.IsNaN`.
   - An owned-verdict service (`bool?`) answers `null` for NaN, so vanilla decides.
   - `(int)` of NaN or infinity is `int.MinValue` on net472, and `int.MinValue - 1` becomes `int.MaxValue`: require finiteness at the cast. Check every float decision path in a touched method, not only the added lines.
   - Rule: `.claude/rules/csharp-architecture.md` "Engine-Float Decision Gates".

5. **Lifecycle (every set has a clear):** for every static, cached field, singleton field, reused buffer and dictionary the change adds or reaches, name each path that clears it.
   - **Entity states:** alive, killed, unconscious, removed, prisoner, disbanded, mission end, screen close, session end.
   - **Campaign state in an object that lives for the process** (a `Reuse.Singleton` service or adapter, a static): walk a second campaign in one process, and a load with the same ids. Name the reset and every reader that runs before it: `OnGameStart` precedes `LoadBehaviorData`, and listeners run newest first. A reset after a reader is a finding (`csharp-architecture.md` "Singleton Services"; `docs/reviews/rca-wotr-session-reset-2026-10-08.md`).
   - **Mission state:** a mission ends through `EndMission`, through `MissionState.OnFinalize` without it, through `OnMissionScreenFinalize` and through `OnRemoveBehavior`. One safe-to-repeat method clears the state from each. After `EndMission` the engine has already zeroed every agent (`Agent.Clear`, which raises no `OnAgentDeleted`), so code reached from `OnRemoveBehavior` reads no `Agent` member (`docs/reviews/rca-stamina-phase0-2026-11-19.md`). Each producer into a queue stops with the same latch as its consumer.
   - **What it keeps alive:** a held `Hero`, `Agent`, `Team` or `CampaignGameStarter` keeps its whole campaign or mission in memory.

5b. **Polled state (a static that watches an external value):** list the four states: not set, first value before any work, values in progress, end value. When "not set to first value" and "in progress to end" take the same branch, the code completes before it starts; the fix is a flag set only after a value in progress was seen (`.claude/rules/harmony-patches.md` "Static State Machines").

5c. **GameModel value per entity (a `Taom*Model` override that returns a value for a party, hero or settlement):** read the engine consumer. A value that the engine pushes to attached parties, bound villages or family, or recomputes over a group, is mirrored in the override; a missing limb is HIGH. An entity in a transition keeps the ability to finish it. For a port of a donor model, compare the donor's method limb by limb (`docs/reviews/rca-navaltravel-2026-06-24.md`).

5d. **Latches that open in one hook and close in another:** every path that opens one has a closer, or the opener is limited to the paths the closers cover. The state changes first, then the toggle gate, then the log. Grep every caller of a method whose state change must be unconditional for an early exit (`harmony-patches.md` "Latches & Toggle Gates"; `docs/reviews/rca-tournament-exit-hang-2026-07-06.md`).

5e. **Agent handles and threads (every mission change), both answered from the decompile:**
   - **Who holds an `Agent`, an `IAgentAdapter` or an `Agent.Index` past its frame?** List each field, key, closure and shadow list. Each is dropped in `OnAgentDeleted` (the engine reuses the index from there) and at the mission ends of check 5, and each use is gated by `AgentSlotIdentity.IsCurrentOccupant`, not by `IsActive()`, which answers for the slot's new tenant.
   - **Which thread runs this?** `OnMissionTick` is the main thread. `AgentComponent.OnTick` and `OnTickParallel`, `TickAsAI`, `Team.Tick`, `TeamAI`, AI orders through `Formation.SetMovementOrder`, `Formation.GetOrderPositionOfUnit` and `AfterAsyncTickTick` are not, and an agent callback is not by contract (`harmony-patches.md` "Which thread runs your target"). A console command, a key press and a screen tick run beside the agent tick. Code off the main thread that registers a blow, plays an action, spawns or fades an agent, or touches a collection that a main-thread callback writes is HIGH. A team filter is no thread filter.
   - Source: #592, #595 (`docs/reviews/rca-warg-clip-on-horse-2026-09-13.md`).

5f. **Guards (every new or changed patch, handler, menu callback and subscriber):**
   - **A claim is no evidence:** a comment or a name that says "validated upstream", "never null here" or `Safe...` is checked in the code or the engine source.
   - **Compare with the siblings:** when the neighbours check main thread, hero alive, settlement not null, co-op authority or `IsEnabled` and the new one does not, the missing check is the finding. For co-op, name the row of `docs/features/coop-interop.md` "Which predicate to use" and why it fits this decision: "the neighbour uses it" has been wrong.
   - **The guard sits on the write.** State the harm as one sentence about one write ("the controller turns on while the seat holds it"). List every route to that write. A guard on one caller needs the reason why no other route exists. A fix is read the same way: it answers the harm, not the example in the finding (`docs/reviews/rca-seat-of-seeing-s1-2026-11-04.md`).
   - **A copied pattern:** for code copied from a sibling or from vanilla, and for parked code that is turned on again, name the condition that made it safe there and quote the line that keeps it true here (a menu exit copied into a settlement left the party unable to move).

5g. **The save contract (any change to a `SyncData` key, a `[SaveableField]`, an id that a save can hold, a shipped quest, or XML that a save does not read again):** answer these, each with a line:
   - What does a save from before this change hold, and what does the load do with it? Which XML does a load read again? (`SandBoxManager.InitializeSandboxXMLs` skips heroes, kingdoms and factions; settlements are read again, so a new row goes at the end.)
   - Does a migration or a repair run for every record the save restores, or only for the player?
   - Are "no record", "a record without this key" and "an older version" three separate answers?
   - Who else writes this field at load, and in what order?
   - A removed or renamed id: `TROOP_ID_REMOVED` holds troops; for every other kind name the old save case and its test.
   - Source: `docs/reviews/lessons/state-lifecycle-save.md` (grep "save").

6. **Events and other paths:** every event a behavior needs is hooked, and every rule worded "never", "only" or "protected" has its other paths listed: what else in the engine raises, writes, prices or offers the same state (other raisers, roster transfers, menu options, AI scores, the hotkey beside the button). An unguarded path is a finding.
   - Examples: kill charges were emitted and no hook existed for damage; a recruit gate greyed the button while the Confirm hotkey still recruited.

8. **Vanilla interaction safety:** for every UIExtenderEx `PrefabExtension` that injects into a vanilla prefab, search the decompiled vanilla code for how the target's children are used (a fixed index, a typed cast, a count). Example: an item added to `SecondaryInfoItems` breaks `HandlePanelSwitchingInput`, which indexes by position.

8b. **Prefab commands (every TAOM prefab or PrefabExtension in scope, changed or not):** resolve each `Command.*` to a TAOM `[DataSourceMethod]` or VM method, trace it to the mod-owned write it exists for, and match its parameter count with the prefab's (`ViewModel.ExecuteCommand` skips a mismatch in silence). A TAOM control bound straight to a vanilla method is HIGH (#574, `docs/reviews/rca-time-acceleration-button-2026-09-12.md`).

9. **Patch category timing.** `PatchCategoryApplicationTests` proves that each patch class has a category and that something applies it; do not check that by hand. Check the phase: the `ApplyPhase` in the feature's module, or the `SubModule` method, runs before the target can first run. `GameInit` is the first `OnGameInitializationFinished` of the process, Custom Battle included; a type drawn on the main menu or the Load Game screen needs `ProcessLoad` or `MainMenu` (`docs/reviews/rca-savetableau-2026-06-24.md`). `FirstMission` is late: it runs after `Mission.Initialize`, so it is only for a patch with `MovementOrder` in its target or signature, whose static constructor reads `Mission.Current` (`.claude/rules/harmony-patches.md`).

10. **Cross-module XML references:** for each culture, troop, template, settlement and item id in changed XML, the producing module defines it: run `python tools/validate_moduledata.py` (on the laptop, missing live installs are environment gaps). The consumer survives the producer's absence: a lookup by name with a logged error. Never report a missing `<DependedModule>` row between TAOM content modules (Mike, 2026-09-21).

13. **Test oracle (every new or changed test and C# gate in scope; judge by the two-edit test of `4-completeness.md` item 9).** Report:
   - a test that cannot fail: its expected value comes from the code under test, it reads only data the test built, nothing changes between arrange and act, or new wiring has no assertion;
   - **a fake that is kinder than the engine:** name one real shape the fake cannot return (a call that fails, an inactive agent, a price that rises, a queue that drops, a second owner of the same state, an event argument that is null) and the test of the production line that handles it. One test builds its input the way the real producer builds it: the raise site, another mod's client, the party screen;
   - **a check that shares its subject's premise:** its candidates or its expected values come from the producer's own list, mapping or intervals, or from the file it judges;
   - **a scan that reads less than the engine reads:** another spelling, file kind, element text, an XML comment, a second block of one id, a call inside an interpolated string. Its floor is a count that the scan itself did not produce.
   Then the other way: for each guard, early return or swapped read the change adds, name the test that fails when that line is deleted or inverted, and report a guard that has none.

14. **Old claims:** for each value, default, scope, name or behaviour the change alters, grep the OLD value and the old claim's own words in `Main/`, `Client/`, `docs/`, tests, hints and language files. Deleted names: `python tools/stale_names.py --base <base>` lists them, except a moved file, an interface or enum member, a JSON key and a short or one-word name: grep those. A hit that is not dated history is a finding, HIGH when it is a number or a promise that a player reads.

Check 12 (a clan for each bandit culture) is a machine gate now, `BanditClanCoverageTests`, and so are the sprite names in prefabs and brushes and in a C# `GetSprite("X")` (`PrefabSpriteTests`). By hand: a sprite name that C# holds in a constant or binds from a view model.

OUTPUT FORMAT:

For each trace:
- DATA FLOW: [source] → [transform] → [consumer]
- STATUS: ✅ CONNECTED / ❌ GAP FOUND / ⚠️ INCONSISTENT
- For a gap or an inconsistency: what is missing, the files, the path on which a player or the server meets it, and the severity

Summary: N flows traced, X gaps found, Y inconsistencies found; the checks the change does not reach
