# Lessons — Harmony & IL (Patches, Transpilers, Prefixes, Patch Lifecycle)

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new Harmony & IL (Patches, Transpilers, Prefixes, Patch Lifecycle) lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### Blanket-patching infrastructure must cost its per-call overhead against the hottest conceivable target — exclude hot engine layers by default
A Harmony patch that binds `__originalMethod` makes the generated wrapper call `MethodBase.GetMethodFromHandle` on EVERY invocation (for a finalizer, inside the try/catch every finalizer adds; measured at about 63 ns per call and 241 bytes per call in isolation, plan 034; the earlier per-call figure was #331's 104 to 109 s tournament-exit stall divided by its estimated call count, not a measurement). Harmless on campaign-tick methods; catastrophic on anything called per-widget/per-frame. PatchShield (TAOM.Dependencies) attached exactly such a finalizer to *every patched method in the process* (`Harmony.GetAllPatchedMethods()`), which included UIExtenderEx's patches on `WidgetFactory.IsCustomType` + `WidgetTemplate.OnRelease` — methods the tournament UI's accumulated template tree calls ~10^6 times at release. Result: a milliseconds-scale teardown became a measured 104-109s frozen exit (#331), invariant +8,276 gen0 GCs per incident.
- **Why missed:** PatchShield was ported (DR3, 2026-05-27) as crash-tolerance infrastructure and reviewed for correctness/security, never for per-call cost × target frequency. TAOM's hot-path rules cover TAOM's own patch targets — nothing asked "what's the hottest method this will WRAP?" for infrastructure that wraps everything, including other mods' patches.
- **Prevent:** any component that patches methods it didn't choose (shields, loggers, profilers) ships with a target-namespace exclusion list covering hot engine layers (`TaleWorlds.GauntletUI`, `TaleWorlds.TwoDimension` at minimum) and documents the per-call wrapper cost. When adding args to a Harmony finalizer/prefix used at scale, know that `__originalMethod` is per-call reflection, not free metadata. Fix: `PatchShield.ExcludedTargetNamespacePrefixes` (moved to `PatchShieldPolicy.ExcludedTargetNamespacePrefixes` by plan 007).
- **Source:** docs/reviews/rca-tournament-exit-hang-2026-07-06.md (round 2), #331.

### When static analysis and reality disagree, sample the live stack — and treat identical GC deltas as a fixed-workload fingerprint
Two multi-agent rounds (22+ agents) "refuted" the true tournament-exit sink with arithmetic built on ASSUMED counts (widgets ~10^3, "scopes small") — while the decisive evidence sat unexploited in the logs: the gen0 delta was byte-identical (+8,276) across hangs with 4 vs 461 vs 745 agents in different towns, proving a deterministic fixed workload. One in-process stack sample (`ExitStallSampler`: background thread, `Thread.Suspend` + reflection-invoked `StackTrace(Thread,bool)` on net472) named the sink in a single repro after three days of modeling.
- **Why missed:** arithmetic refutations read as rigorous; nobody demanded measured counts, and the relocation fix (Patch60) shipped on an assumed cost budget ("release while renderer alive = milliseconds") that the first post-fix repro falsified — the cost moved WITH the relocated call, which itself proves the call is the sink.
- **Prevent:** (a) an adversarial refutation must cite MEASURED counts for any loop it bounds, or verdict at most PLAUSIBLE; (b) a fix that relocates work needs a measured cost budget before shipping; (c) compare GC/counter deltas across incidents early — invariance discriminates fixed-workload from scaling mechanisms and kills whole hypothesis families (crowd size, town) in one glance; (d) for a reproducible main-thread stall, in-process stack sampling is a one-repro root-causer — `ExitStallSampler` stays as standing diagnostics (thresholds +15/+30/+60s, above the healthy ~9.5s residual).
- **Source:** docs/reviews/rca-tournament-exit-hang-2026-07-06.md (round 2), #331.

### Register every Harmony patch in all three places or it's silent dead code
Every TAOM patch class needs ALL THREE or it never engages with no error/warning/log: (1) `[HarmonyPatch(typeof(X), "Method")]`, (2) `[HarmonyPatchCategory("PatchN_FeatureName")]`, and (3) a matching `TryPatchCategory("PatchN_FeatureName")` call in `Main/SubModule.cs` (the guarded helper; plan 009 replaced the bare `_harmony.PatchCategory` calls). TAOM uses category-based patching exclusively; `Harmony.PatchAll()` is never called.
- **Why missed:** `Patch39_BanditPartySize` shipped (Bandit Management, 2026-05-27) with the `[HarmonyPatch]` but no `[HarmonyPatchCategory]` → postfix was dead, bandits spawned at vanilla sizes regardless of the MCM curve. All 5 `/deep-review` Claude agents missed it (Standards checks thin-entry/ADR-002, Compatibility verifies the target signature, Data Flow traces XML/config — none grep `SubModule.cs` for the registration). Codex caught it HIGH.
- **Prevent:** Pre-commit grep gate: for every new patch class confirm `grep -l 'HarmonyPatchCategory'` on the file AND `grep "TryPatchCategory(\"PatchN_"` in `Main/SubModule.cs`. Add patch-to-registration tracing to `/deep-review` Agent 5's prompt as a permanent category.
- **Source:** memory/feedback_harmony_patch_category_registration_verification.md (sibling: `feedback_no_aspirational_enum_values.md`)

### Apply a patch's category at a lifecycle point that PRECEDES the earliest render of the screen it protects — "registered" ≠ "applied in time"
TAOM applies categories at two points: an early batch (`OnSubModuleLoad` + pre-menu `OnBeforeInitialModuleScreenSetAsRoot`) and a late batch (`OnGameInitializationFinished`, gated `_gameInitPatchesApplied`). The late batch is correct ONLY for patches protecting in-game / character-creation screens that appear after a campaign starts. A patch protecting a **main-menu / pre-campaign screen** (Save/Load, main menu, launcher) MUST be in the early batch — `OnGameInitializationFinished` fires on campaign init, which is AFTER the cold main menu has already rendered. Verifying the category is *registered* (string match in `SubModule.cs`) is necessary but NOT sufficient; verify the *lifecycle method* it's applied in runs before the patched target can first render.
- **Why missed:** Issue #299 (2026-06-24). The Save/Load hero-preview CTD guard (`Patch55_BasicTableauRaceGuard` on `BasicCharacterTableau.RefreshCharacterTableau`) originally reused `Patch2_RefreshTableau` (the sibling `CharacterTableau` patches' category) to avoid a `SubModule.cs` edit — but that category applies in `OnGameInitializationFinished`, so the prefix wasn't attached when the cold-menu save list renders (before any game-init). `/deep-review` PASSED: the Data Flow agent's init-ordering trace verified the guard *object* was set before the patch applied and even noted `BasicCharacterTableau` renders on the Load Game screen, then mis-placed `OnGameInitializationFinished` as firing before the menu (conflated "after module load" with "after game-init"); the Completeness agent treated "category registered in `SubModule.cs`" as sufficient ("no SubModule edit needed"). Codex caught it CRITICAL by decompiling `Module.SetInitialModuleScreenAsRootScreen` → `OnBeforeInitialModuleScreenSetAsRoot` → push `InitialState`.
- **Prevent:** For any patch whose target type is rendered on a main-menu / pre-campaign screen (decompile to find the instantiator — e.g. `SaveLoadHeroTableauTextureProvider` for `BasicCharacterTableau`), apply its category in `OnSubModuleLoad`/`OnBeforeInitialModuleScreenSetAsRoot`, not `OnGameInitializationFinished`, with a process-static one-shot guard. `/deep-review`'s Harmony-category check now asks not just "is it registered?" but "is the apply lifecycle point earlier than the protected screen's first render?"
- **Source:** docs/reviews/rca-savetableau-2026-06-24.md

### Apply Harmony patches exactly once per process, gated by a static bool
Harmony patch APPLICATION (`_harmony.PatchCategory(...)`, `_harmony.Patch(...)`) is process-global — it rewrites methods that persist for the whole process across games — so it must run exactly once per process. Applying it in a per-game callback (`SubModule.OnGameInitializationFinished`) with no guard re-applies on every 2nd+ game: duplicate prefix/postfix execution, re-chained transpilers, restarted background threads/watchdogs.
- **Why missed:** Issue #288 (2026-06-18). `OnGameInitializationFinished` applied ~26 categories + manual patches + `BattleLoadStallWatchdog.Start()` on every game-init. Invisible because single-campaign sessions only call it once; the re-application is only reachable by something starting >1 game per process (2nd campaign load, 2nd custom battle, or the shader-precompile walk that starts N games back-to-back — which made it deterministic on item 2).
- **Prevent:** Gate the per-game-init patch block with `private static bool _xxxApplied;` set on first entry (the `_missionTimePatchesApplied` pattern in `OnMissionBehaviorInitialize`). `base.OnGameInitializationFinished(game)` stays OUTSIDE the guard. Confirm the guarded body is 100% process-global wiring — `game` parameter unused inside it; genuine per-game registration (`campaignStarter.AddBehavior`/`AddModel`) must live in `OnGameStart`. A test/play path that loads one game per process will not catch this.
- **Source:** memory/feedback_patch_application_is_once_per_process.md, docs/reviews/rca-repatch-crash-2026-06-18.md

### Make IL-mutating transpilers soft-fail on a missing anchor, or gate their category once
A `[HarmonyTranspiler]` that mutates IL and `throw`s when it can't find its anchor instruction is a latent crash that detonates the first time anything re-applies its `PatchCategory`: re-application chains the transpiler twice in one wrapper rebuild, so the 2nd pass runs on already-mutated IL, can't find the (now-removed) anchor, and throws out of `PatchCategory` → `HarmonyException` → crash. Make it soft-fail (`LogTranspilerDegradation(...); return newInstructions.AsEnumerable();` — return the UNMODIFIED IL before any mutation loop), OR gate its category once for behavior-critical transpilers.
- **Why missed:** This shipped TWICE. `RefreshCharacterEntityAuxPatch` (`Late_Transpiler`) was converted throw→soft-fail in Phase 9b #160, but the sweep never reached `DeliverOffSpring_RaceAssert_Patch` (`Patch13_RaceAge`), which crashed the shader-precompile walk entering item 2/9 on 2026-06-18 (#288) when the walk re-applied its category on the 2nd game-init.
- **Prevent:** When you convert ONE throwing transpiler to soft-fail, SWEEP every sibling of the same shape — `grep` `Main/**/Hooks/**` + `Main/**/Patches/**` for `[HarmonyTranspiler]` + `throw`. Mirror `Main/Features/CharacterSelection/Patches/RefreshCharacterEntityAuxPatch.cs`. Verify idempotent-or-gated, not "it always finds its anchor in practice."
- **Source:** memory/feedback_transpiler_idempotency_or_gated_once.md, docs/reviews/rca-repatch-crash-2026-06-18.md

### Pin a single-occurrence transpiler swap to ordinal + a nearby anchor, and bail (never fall through)
When a transpiler must modify one specific occurrence of a call that appears N times (e.g. `Settlement.get_IsCastle` appears twice in `AiVisitSettlementBehavior.AiHourlyTick` — recruit gate ~line 269 AND reform-score gate ~line 317): (1) pin to ordinal position (FIRST/Nth), (2) additionally require a uniquely-named landmark method within a small window after it, (3) fail-safe by bailing (return the unmodified stream) if the ordinal occurrence lacks the landmark — NEVER fall through to scan later occurrences.
- **Why missed:** "First match WITH anchor" lets a future engine refactor that moves the landmark near the WRONG occurrence silently retarget the swap with no warning. Pinning to ordinal + requiring the anchor makes wrong-target structurally impossible; a refactor degrades to "patch not applied" (vanilla) instead. Caught HIGH (latent) + MED by deep-review Data-Flow + Compatibility agents on CastleRecruitment `CastleAiTranspiler` (2026-05-31).
- **Prevent:** Size the anchor window generously (24+, not 16) — a release-build optimizer can expand `!=` → two `get_X` + `ceq`, and a too-narrow window silently no-ops the patch. Use a stack-shape-preserving swap (mutate the existing `CodeInstruction` opcode+operand in place so labels stay attached; instance `callvirt get_X(T)->bool` → static `call Helper(T)->bool` is stack-identical). Always log a warning on the bail path.
- **Source:** memory/feedback_transpiler_ordinal_plus_anchor_failsafe.md, docs/reviews/rca-castle-recruitment-2026-05-31.md (findings #2, #3)

### Defer patches whose parameter types have Mission/Campaign-dependent cctors
When a Harmony patch's prefix/postfix parameter type is a TaleWorlds struct/class whose static initializer (`.cctor`) reads runtime engine state (`Mission.Current`, `Campaign.Current`, `MBObjectManager.Instance`, etc.), do NOT apply the patch category in `OnSubModuleLoad`/`OnGameInitializationFinished`. Compiling the Harmony detour wrapper fully loads the type, forcing its cctor to run while that state is null. Apply later from `SubModule.OnMissionBehaviorInitialize` behind a one-shot `static bool _missionTimePatchesApplied` guard, in a shared `[HarmonyPatchCategory("Patch_MissionTime_<MethodName>")]`.
- **Why missed:** TAOM 2026-05-07. `Patch31_FormationSetMovementOrder.Postfix(Formation, MovementOrder input)` crashed mod load with NRE inside `MovementOrder..ctor(MovementOrderEnum)`: v1.3.15 `MovementOrder` is a struct whose static fields run `new MovementOrder(MovementOrderEnum.Invalid)` → `new Timer(Mission.Current.CurrentTime, 0.5f)` → null deref (Mission.Current null in OnSubModuleLoad). Stack shows `MonoMod.Compile` + `Harmony.PatchCategory` frames.
- **Prevent:** Before patching, decompile the parameter type with `ilspycmd` and inspect its `.cctor`/static field initializers for any initialize-on-first-game-state read. Sibling patches on the same method that ALSO take the type must share the same deferred category. Do NOT try/catch "pre-warm" the cctor — once it throws, the runtime caches `TypeInitializationException` and the type is permanently broken for the process.
- **Source:** memory/feedback_movementorder_cctor_mission_current.md (plan troubleshoot-this-error-system-nullrefer-bright-dongarra.md, 2026-05-07)
- **Update 2026-11-13 (#1175):** siblings no longer share one deferred category. Harmony stops a category at its first failing class, so a shared one let one feature's failure turn off later classes of other features. Each feature now has its own `Patch_MissionTime_<Feature>` category (`SmartCavalryAI`, `CompanionTactics`, `MarshalsWord`); read "must share the same deferred category" above as "each feature's siblings share its own".

### Inject a Harmony private field with THREE underscores plus the field's literal name
Harmony private-field injection = `___` (exactly three underscores) + the field's LITERAL name. The trap: TaleWorlds fields are leading-underscore (`_match`, `_state`), so the parameter for field `_match` is `___` + `_match` = `____match` (FOUR underscores), not `___match`. Count from the field name: `field`→`___field`; `_field`→`____field`; `m_field`→`___m_field`. An off-by-one is a HARD CRASH at patch-application time, not a silent no-op.
- **Why missed:** Patch46_TournamentDwarfDismount (2026-06-09, issue #277). The deep-review Compatibility agent correctly decompiled the field as `_match` but asserted `___match` was correct ("`__` prefix + `_match`" — the prefix is `___`, not `__`), and the author trusted that confident verdict on the single item the patch hinged on. The 28 green unit tests couldn't catch it — Harmony patches are NOT applied in the MSTest host, so tests exercise service logic, never patch wiring. `PatchShield` doesn't catch it either: its Finalizers guard patch BODIES (runtime), not patch APPLICATION (the exception propagates out of `Harmony.PatchCategory`, unwrapped in `SubModule.cs`).
- **Prevent:** A Harmony patch is "verified" only after it is APPLIED (in-game or a dedicated patch-application smoke test); signature decompile is necessary but not sufficient. The inner `ArgumentException: Parameter name: <X>` shows exactly the stripped name Harmony searched — if `<X>` is missing its leading underscore, add one underscore. When injecting a `_`-prefixed field, write `____name` and comment the count so the next reader doesn't "fix" it back to three.
- **Source:** memory/feedback_harmony_private_field_injection_underscore_count.md, docs/reviews/rca-tournament-dwarf-dismount-2026-06-09.md ("POST-SHIP CRASH")

### When a Prefix returns false, decompile the FULL call chain and replicate every safety gate
A Harmony Prefix returning `false` drops EVERY line of vanilla — including the safety gates vanilla calls in helper methods the entry delegates to. Decompile the entry method AND every method it calls; replicate any navmesh validation, bounds/area checks, team/owner/season gates, and null-fallback paths before setting `__result` and returning `false`. If any gate fails, return `true` so vanilla runs its own fallback. (Generalizes to additive GameModel overrides that stack onto a vanilla `ExplainedNumber` — copy the modifier's full enclosing condition + the vanilla culture/entity-resolution precedence, not just the value.)
- **Why missed:** MixedFormations Codex review #36 (2026-05-06). Patch30 returned `false` on `Formation.GetOrderPositionOfUnit`; the Hold branch delegated to `GetOrderPositionOfUnitAux`, which had a navmesh availability gate (`IsFormationUnitPositionAvailable` → fallback `unit.GetWorldPosition()`). Skipping vanilla dropped the gate → units orderable onto cliffs/walls/siege props. `/deep-review` Agent 5 examined only the ENTRY method and concluded "essentially read-only — safe to skip"; Codex went one level into the helper and found the gate. The additive-GameModel variant produced two cultural-feats bugs (#248): Mordor night-speed feat ungated by `!IsCurrentlyAtSea` (granted +10% at sea where there's no penalty to offset), and culture resolved via `party.Owner?.Culture` instead of vanilla's `PartyBaseHelper.HasFeat` precedence (leader→party→owner→settlement), missing ownerless parties.
- **Prevent:** Anti-pattern to ban: "it just delegates to a helper, so it's read-only/safe to skip" — the helper IS the vanilla logic. For additive GameModel overrides, resolve the entity with the SAME precedence helper vanilla uses (`PartyBaseHelper.HasFeat`, `PerkHelper.*`), not an ad-hoc accessor. Sibling-model audit: when fixing a per-model boundary convention in ONE GameModel, grep `Main/Features/**/Models/Taom*Model.cs` and fix all siblings in the same commit — the culture-resolution gap was caught three consecutive reviews running (Codex 43 speed, deep-review size, Codex 44 troop-upgrade + 3 more siblings: `TaomFoodConsumptionModel`, `TaomPartyMoraleModel`, `TaomPartyHealingModel`).
- **Source:** memory/feedback_replicate_vanilla_safety_gates_in_prefix.md, docs/reviews/rca-cultural-feats-terrain-2026-05-28.md, docs/reviews/rca-cultural-feats-3pack-2026-05-31.md

### Re-enter vanilla via a thread-static bypass flag for "use vanilla" options
When a Harmony Prefix returns `false` to replace a vanilla method AND the replacement UI offers a "use the original/vanilla behavior" option, that option MUST re-enter the vanilla method via a `[ThreadStatic]` bypass flag — do not hand-roll an equivalent loop, even when "the filter looks simple." There is no "the filter is simple" carve-out: vanilla always does more than the filter.
- **Why missed:** QuickActions Codex review #36 (2026-05-06). "Sell All (Vanilla)" hand-rolled a per-row `ProcessSellItem` loop mirroring vanilla's filter triplet (`!IsFiltered && !IsLocked && IsTransferable`). Filter-correct, but vanilla `TransferAll` also does capacity-budget enforcement, settlement-mode handling (`TransferAllForSettlement` for low-gold), `RosterElementComparer` sort, full-stack `Amount` (not 1/row), and `ExecuteRemoveZeroCounts` cleanup — all dropped. The menu label promised vanilla parity; players got divergent behavior.
- **Prevent:** Flag must be `[ThreadStatic]` (concurrent missions don't interfere); reset via `try/finally` (an exception inside the vanilla call must not leave it stuck on). The Prefix early-returns `true` when the flag is set. The "use vanilla", "use feature", and disabled-toggle paths should all reach vanilla via the SAME early `return true`. Does NOT apply to pure-replacement Prefixes with no "use vanilla" option offered.
- **Source:** memory/feedback_vanilla_reentry_via_bypass_flag.md (siblings: `feedback_route_via_engine_command_when_ui_active.md`, `feedback_static_delegate_reads_param_state.md`)

### Call private engine methods from hot-path patches via a cached open delegate, never MethodInfo.Invoke
When a Harmony Prefix/Postfix on a hot method (per-tick, per-party-per-hour, per-frame, per-hit) calls a private TaleWorlds method, bind it ONCE in `Initialize()` to an open-instance delegate and call the delegate — never `MethodInfo.Invoke` (which allocates a fresh `object[]` argument array every call and dispatches reflectively). Open-instance delegate type = `Action<TDeclaringType, TArg1, ...>` for `void` (first type param is the instance), `Func<...>` if it returns; `Delegate.CreateDelegate(delegateType, methodInfo)` with no target makes it open.
- **Why missed:** The existing `harmony-patches.md` rule mandates caching the `AccessTools.Method` LOOKUP (the MethodInfo) but is silent on the per-call array + Invoke-vs-delegate — so "I cached the lookup" reads as compliant while the hot-path alloc survives. Caught HIGH by the deep-review Efficiency agent on CastleRecruitment `Patch42_HourlyTickParty_Postfix` (2026-05-31), which `Invoke`'d the private `CheckRecruiting(MobileParty, Settlement)` per-AI-party-per-hour.
- **Prevent:** Wrap `CreateDelegate` in try/catch and null-guard the delegate in the patch body (fail-safe if the signature drifts).
- **Source:** memory/feedback_hotpath_private_method_open_delegate.md, docs/reviews/rca-castle-recruitment-2026-05-31.md (finding #1)

### Treat patches on Formation/Mission/Scene/physics types as multi-threaded — detect via the _MT suffix
Bannerlord names worker-thread-safe helpers with an `_MT` suffix (`CreateNewOrderWorldPositionMT`, `IsFormationUnitPositionAvailableMT`, `GetNavMeshMT`) and guards shared state with `TWSharedMutexReadLock(Scene.PhysicsAndRayCastLock)` / `Formation.OrderPositionLock`. When you patch any method whose vanilla siblings carry these markers, the patch is invoked from worker threads — any TAOM service state it mutates must be lock-protected or immutable. Do NOT assume single-threaded just because Bannerlord is "a game engine"; engines parallelize physics/AI/formation hot paths aggressively.
- **Why missed:** MixedFormations Codex review #36 (2026-05-06). `FormationLayoutService` mutated `Dictionary<object,...>` from `Patch30_FormationGetOrderPositionOfUnit.Prefix`. `Formation.GetOrderPositionOfUnit` itself lacks the `_MT` suffix, but its callers (`CreateNewOrderWorldPositionMT`, `IsFormationUnitPositionAvailableMT`) carry it — the engine wraps the call in its own threading, so Patch30 fires from worker threads and the cache mutations could race against main-thread `OnMissionTick` work.
- **Prevent:** Before patching `Formation`/`Mission`/`Scene`/positioning types, `ilspycmd` the type and grep its body for `_MT` (case-sensitive), `TWSharedMutexReadLock`/`WriteLock`/`PhysicsAndRayCastLock`, and `OrderPositionLock`-style `*Lock { get; private set; }`. Any hit → make the patch + its service thread-safe (`lock (_lock)`, `ConcurrentDictionary`, or precompute on `OnMissionTick` and read an immutable snapshot). Keep critical sections small (read dict, copy value, exit lock, then pure math).
- **Source:** memory/feedback_detect_engine_threading_via_mt_suffix.md (sibling: `feedback_replicate_vanilla_safety_gates_in_prefix.md`), Codex review #36

### Add explicit identity-equality skips for undocumented TaleWorlds invariants
TaleWorlds engine invariants like `team.IsFriendOf(team) == true` (a team is its own friend) are folklore — usually true, not documented, and custom-battle/multi-team/spectator scenarios have produced violations. When you rely on such an invariant for correctness gating (friendly-fire, charge-target selection, alliance permissions), add an explicit identity-equality skip as belt-and-braces: after `if (team.IsFriendOf(myTeam)) continue;` add `if (team == myTeam) continue;`, and after per-formation iteration add `if (ReferenceEquals(formation, ownFormation)) continue;`.
- **Why missed:** Codex adversarial review of SmartCavalryAI (2026-05-06). `Patch31_FormationSetMovementOrder.NearestEnemyFormation` filtered teams via `team.IsFriendOf(own.Team)`; if a custom-battle scenario returned false for `own.Team.IsFriendOf(own.Team)`, the patch could pick a same-team formation and order a self-targeting charge. `/deep-review` verified the friendly check exists; nobody questioned the invariant itself.
- **Prevent:** When reviewing a correctness/security gate, ask "what TaleWorlds invariant am I relying on, and is it documented?" If "presumed true," add the explicit identity check (cost: one reference comparison per iteration). Documented invariants (`Hero.IsAlive`) don't need it.
- **Source:** memory/feedback_taleworlds_invariant_check_explicit.md, docs/reviews/codex-adversarial-smartcavalryai-2026-05-06.md (Main/Features/SmartCavalryAI/Hooks/Patch31_FormationSetMovementOrder.cs)

### Audit polling state machines for the sentinel-vs-terminal collision (observation state matrix)
When a patch/behavior holds static state across frames AND drives it from polling external values (engine counts, file sizes, MBObjectManager queries, VM properties), trace the observation state matrix, not just lifecycle: (1) sentinel/uninitialized (`-1`/`null`/`default`), (2) first real observation BEFORE any work (`0`/`false`/empty), (3) in-progress, (4) terminal (often the SAME encoding as state 2). The recurring bug: change-detection comparing `_lastValue == -1` against an observed `0` fires the terminal/completion branch even though the polled subsystem hadn't started.
- **Why missed:** Shipped HIGH 2026-05-04 (`2700f53`→`2ce453f`). `LoadingScreen_ShaderProgress_Patch._lastShaderCount = -1` (sentinel) collided with `GetNumberOfShaderCompilationsInProgress() == 0` on the first frame after a warm-cache load → completion branch fired, killed its own latch, blank loading screen for the whole compile. Both `/deep-review` (5 agents) and the Codex 2026-04-14 review missed it — both walked happy-path examples starting from `count=100`, never enumerated `count=0` as a first-frame state.
- **Prevent:** When writing such a state machine, add a separate `_hasObservedWork` bool set the first time you see a state-3 value; only fire terminal actions when `current == terminal && _hasObservedWork`. Encoded in `.claude/rules/harmony-patches.md` and the `/deep-review` Agent 5 prompt. Companion (different concern): the csharp-architecture "Entity State Matrix" covers WHEN an entity dies; this covers WHAT values a poll returns and in what order.
- **Source:** memory/feedback_observation_state_matrix.md, docs/reviews/rca-shader-precompilation-initial-zero-latch-2026-05-04.md

### Derive a Harmony owner allowlist from enumerated `new Harmony("X")` call sites in vendored DLLs, not namespace prefixes
When a TAOM defensive shield filters Harmony patch owners (allowlist to protect-from-unpatch, blocklist, or dedupe key), derive the filter from enumerated `new Harmony("X")` call sites in every vendored DLL we ship — NOT from architectural assumptions about namespace prefixes. Vendored BUTR/MCM code uses Harmony IDs that don't match TAOM conventions, so a `StartsWith("TAOM")` filter misses every vendored owner.
- **Why missed:** Codex review #42 (Dependencies/Foundation, 2026-05-27) found `PatchShield.TryUnpatchOffendingPatches` only protected `TAOM*` owners — so the first `MissingMethodException` in any ButterLib-patched method would have auto-unpatched ButterLib's entire patch set. Vendored IDs found via decompile include `Bannerlord.ButterLib.SubModuleWrappers2`, `Bannerlord.ButterLib.ExceptionHandler.BEW`, `butterlib.delayedsubmoduleloader.static`, `Bannerlord.ButterLib.SaveSystem`, `Bannerlord.ButterLib.ObjectSystem`, `Bannerlord.ButterLib.MBSubModuleBaseEx`, `MCM.UI.Adapter.MCMv5`, `bannerlord.mcm.ui.optionsgauntletscreenpatch`.
- **Prevent:** List every vendored runtime DLL in `Dependencies/_Module/bin/Win64_Shipping_Client/`; for each non-system DLL run `ilspycmd <dll> | grep -i "new Harmony("`; build the allowlist from that enumeration (StartsWith for a shared stem like `Bannerlord.ButterLib.*`, exact-match for one-offs). Mentally walk: "if a vendored patch on method X throws MissingMethodException, what's the owner string, and does my allowlist include it?"
- **Source:** memory/feedback_harmony_owner_allowlist_from_vendored_dll_enumeration.md (finding S1, HIGH), docs/reviews/rca-dependencies-foundation-2026-05-27.md (Dependencies/Foundation/PatchShield.cs:ProtectedOwnerPrefixes; sibling: `feedback_substring_keyword_matches_external_data.md`)

### Keep a static reflection-swap active for the screen's whole lifetime, not just construction
When a feature uses a reflection field-swap to fool a vanilla VM into building against a non-current entity (e.g. swap `MobileParty._currentSettlement` so `Settlement.CurrentSettlement` falls through to a remote fief, then `new TownManagementVM()`), the swap-construct-restore-immediately pattern is almost always wrong — vanilla VMs read the static "current X" not just at construction but at every user interaction. Audit ALL methods of the parent VM AND ALL child/sub-control VMs for runtime reads of the swapped static; if any reads it, keep the swap active for the entire screen lifetime (Swap in `OnInitialize` → Restore in `OnFinalize`).
- **Why missed:** Codex review #36 (FiefManagement port, 2026-05-06). Claude restored the swap immediately after `new TownManagementVM()`, missing that `TownManagementReserveControlVM.ExecuteConfirm`/`RefreshDailyDefault` and `SettlementGovernorSelectionItemVM.OnGovernorChosen` read `Settlement.CurrentSettlement.Town` at CLICK time (not cached at ctor) → every reserve confirmation would have null-deref'd or operated on the wrong settlement.
- **Prevent:** After auditing the ctor, `grep "Settlement.CurrentSettlement"` (or the swapped static) across the ENTIRE VM-family namespace — parent + every child/sub-control, every method not just ctors. A lifetime-long swap is safe only when the host GameState has `IsMenuState => true` (campaign time stopped, no AI/behavior ticks) AND no async/background work reads the field in that window — document the assumption in the screen's class comment.
- **Source:** memory/feedback_static_singleton_swap_runtime_audit.md, Codex review #36 (FiefManagement port, 2026-05-06)

### A non-vanilla creature mount needs TWO dismount guards (rider death + non-lethal CanDismount hit)
The engine's native mounted-dismount path is broken for non-vanilla creature mounts (spider, elephant) and is reached on TWO triggers — guarding only one leaves the other a live CTD. (1) Rider death while seated → `Agent.Die` AVs → Patch47 prefix on `Agent.Die` hard-dismounts via the private `SetMountAgent(null)` so the rider dies the proven on-foot death. (2) A non-lethal `CanDismount` melee hit on a SURVIVING mounted rider → `Agent.HandleBlowAux` AVs reading `0x3` → Patch48 prefix on `Agent.HandleBlowAux` strips `BlowFlags.CanDismount` when the victim's mount is the creature Monster (native dismount never fires, rider stays on the locked mount, damage still applies).
- **Why missed:** Patch47 (death) alone is insufficient — it only hard-dismounts before `Die`; a non-lethal dismountable hit still reaches the broken native path. Since 2026-11-08 both guards cover every creature mount (`CreatureMounts.IsCreatureMount`). The rider's own animations are NOT the cause (`as_goblin_warrior` inherits the full human death/fall surface via `base_set="as_human_warrior"`).
- **Prevent:** Any future ridden creature mount needs BOTH guards — add it to the `docs/ai-includes/creature-mount-authoring.md` recipe. Process lesson: don't over-fit a TRUNCATED native stack to a hypothesis — the first hit-crash report (only `TickMissionAux → Mission.Tick` + "bite flood before crash") was misdiagnosed as NaN geometry; the full frame chain + debugger Blow/victim state (finite blow, mounted rider, `CanDismount` flag) named the real path immediately.
- **Source:** memory/feedback_creature_mount_dismount_guards_death_and_hit.md, docs/reviews/rca-spider-dismount-on-hit-2026-06-15.md

### Tournament mount comes from the culture weapon template, not GetParticipantArmor — postfix PrepareForMatch to dismount
A tournament participant's `Equipment` is assembled by TWO methods on `TournamentFightMissionController`, and the mount is owned by the one NOT named for armor. `PrepareForMatch()` clones the culture tournament WEAPON template (`CultureObject.TournamentTeamTemplatesFor{One,Two,Four}Participant` / `tournament_template_empire_*_participant_set_v1` fallback) into each `participant.MatchEquipment` — carrying weapons (slots 0–4) AND a horse (slot 10 `EquipmentIndex.Horse`) + HorseHarness (11). `AddRandomClothes()` calls `TournamentModel.GetParticipantArmor` and copies only armor slots 5–9. So a `GetParticipantArmor` override (and the `gear_practice_dummy_<culture>` NPCs it resolves) can NEVER add/remove a horse.
- **Why missed:** Dwarves (custom-skeleton race) spawn inside the horse mesh (misaligned rider bone, same defect as the `EyeHeightAdjustmentHook` fix). The bug looked like it should live in "ParticipantArmor", but that override is provably slot-5–9 only.
- **Prevent:** Fix = Patch46_TournamentDwarfDismount (2026-06-09, issue #277): postfix the public `PrepareForMatch`, inject the private field via `TournamentMatch ____match` (FOUR underscores), iterate `____match.Teams → team.Participants`, and for any participant whose race must fight on foot clear `EquipmentIndex.Horse` + `HorseHarness` via `AddEquipmentToSlotWithoutAgent(slot, EquipmentElement.Invalid)` (`Invalid.Item == null`; `Mission.SpawnAgent` guards mount creation on `Item != null`). `PrepareForMatch` is the single chokepoint feeding both the visual spawn (`SpawnAgentWithRandomItems`) and AI `Simulate` (`GetSimulationAttackPower`). Key on RACE not culture (`ITournamentService.ShouldDismountInTournament(int raceId)`, validate-before-lookup via `IRaceManager.IsValidRaceId`→`GetRaceNameFromId`→`"dwarf"`). The town arena practice fight is already horse-free by vanilla `.NoHorses(true)`. Generalizes: when fixing a bug about an ASSEMBLED value (equipment/stats/visuals built by several methods), enumerate every producer and confirm which slot/field each owns — don't assume the concept-named method sets the offending field.
- **Source:** memory/feedback_tournament_horse_from_weapon_template_not_armor.md, docs/reviews/rca-tournament-dwarf-dismount-2026-06-09.md, docs/features/arena.md

### A fail-safe that falls back to a path re-executing the SAME failed operation contains nothing
When a guard catches an exception and "fail-safes to vanilla behavior", trace what the vanilla path actually does next — if vanilla later re-executes the operation that just failed (a deferred teardown, a retry loop, a second walker over the same structure), the catch only relocated the crash from a guarded call site to an unguarded one. The fail-safe must either guard the vanilla re-execution too, or prevent it from re-touching the poisoned state.
- **Why missed:** Issue #339 (2026-07-13, v2.0.12 player CTD). Patch60's tournament-exit release caught an `AccessViolationException` mid-`WidgetTemplate.OnRelease` walk and fell back to "today's vanilla leak" — but the vanilla leak means `GauntletLayer.ClearContext` re-walks the SAME corrupt template tree at `ScreenManager.PopScreen`, where the identical AV escaped uncaught and killed the session. The round-1/round-2 reviews all accepted "worst case = vanilla behavior" without asking what vanilla does with the state the failure leaves behind.
- **Prevent:** For every `catch → fall back to vanilla` in a patch, answer in the code comment: "does the vanilla path re-execute this operation on this same state later, and is THAT site guarded?" Fix here = Patch62_MovieReleaseAvGuard, an AV-only Finalizer on `GauntletMovie.Release` itself — the shared chokepoint both attempts flow through — so the first suppression also removes the movie from `_movieIdentifiers` and the re-walk never happens.
- **Source:** issue #339, crash signature 4698b4d4 (player report 2026-07-13), docs/reference/harmony-patch-registry.md § Patch62_MovieReleaseAvGuard
### A position/layout Prefix that returns `false` for EVERY unit silently overrides other features' unit placement
MixedFormations' `Patch30_FormationGetOrderPositionOfUnit` Prefixes `Formation.GetOrderPositionOfUnit` and returns `false` (suppressing vanilla) for every unit in an open-field battle, substituting its own computed position. When BannerBearers (2026-07-16) started giving formations banner bearers, the engine placed them via `SwitchUnitLocations` into its dedicated `RelativeFormationPosition[6]` banner slots -- and Patch30 then overrode where they actually stood, scattering the standards through the ranks. No crash; the bearers still carry banners and still grant the formation effect. Fixed by letting bearers fall through to vanilla: `if (unit?.Banner != null) return true;`, placed before the IoC resolve to keep the per-unit worker-thread path cheap (`Agent.Banner` is `Equipment?.GetBanner()` -- one `_weaponSlots[4]` read, no loop, no allocation).
- **Why missed:** this was a KNOWN UNKNOWN, not an unknown unknown -- the feature doc, the plan, and the deep-review Data Flow agent's brief all named "MixedFormations + banners = possible arrangement thrash" as the top untested interaction. It still went unresolved, because resolving it required reading a DIFFERENT feature's patch and reasoning about which one wins. Per-feature review scopes structurally exclude that. Codex, given the whole repo and no scope boundary, found it immediately.
- **Prevent:** when a feature starts producing a new KIND of unit/entity the engine positions specially (banner bearers, detached units, siege-engine crew), grep every TAOM Prefix on the relevant engine positioning method and check each for a blanket `return false`. A blanket-suppress Prefix is a silent monopoly on that decision -- every future feature that relies on the vanilla path breaks against it with no error. Conversely, when WRITING such a Prefix, prefer falling through (`return true`) for any unit the engine has special plans for. Flagging an interaction as "untested" in a doc is not the same as resolving it: schedule the cross-feature trace, or hand it to a whole-repo reviewer.
- **Source:** docs/reviews/rca-banner-bearers-2026-07-16.md (Codex C2, MED).

### The master-toggle fold applies to ANY engine-replacing patch, not just GameModel overrides — and a policy method that folds `!Enabled` into a denial is wrong for callers needing vanilla parity
Patch63's first cut gated reinforcement bearers on `IsFormationGroupAllowed`, which folds `!Enabled` into `false`. With the feature OFF, the prefix (which replaces the engine method unconditionally) therefore declined every bearer — permanently starving vanilla hero-captain formations of mid-battle replacement bearers, strictly worse than vanilla. Same regression class the 2026-07-16 review caught on the model layer (`return base(...)` when disabled), reintroduced through a Harmony prefix instead of a GameModel.
- **Why missed:** the toggle-fold lesson was scoped to GameModel overrides ("every override's disabled path must be `return base`"); a prefix-replacement patch is the same shape — TAOM code standing where engine code stood, still consulted when the feature is off — but no rule or agent prompt said so. The author reused an existing service gate without tracing its disabled-state branch.
- **Prevent:** any patch that REPLACES an engine method must answer "what does this do when the feature is disabled?" with "exactly what the engine did" — crash guards may stay, policy must not. Fold the toggle at a purpose-built decision method whose disabled branch encodes the caller's parity need (`IsReinforcementBearerAllowed`: disabled ⇒ allowed), never by reusing a policy getter whose `!Enabled` branch means "deny". Deep-review Agent 5's master-toggle-fold check now has a worked prefix-form example.
- **Source:** docs/reviews/rca-banner-bearers-reinforcement-av-2026-07-25.md (Flow-4, HIGH, fixed in-session).

### When two TAOM components can attach finalizers to the same method, one must yield

Harmony runs every finalizer on a method against ONE shared exception slot; each non-void return
overwrites it and the wrapper ends `if (ex is not null) throw ex`. So two TAOM-owned finalizers on
one method do not compose — the last one to run decides, and which one that is depends on Harmony's
ordering, not on either author's intent.
- **Why missed:** `PatchShield` (blanket, shields every patched method in the AppDomain) and
  `SaveShield` (10 named save/mission methods) had always overlapped harmlessly, because both
  unconditionally swallowed. The 2026-07-31 co-op work made SaveShield's return *conditional*
  (rethrow on the SAVE-LOAD category during a co-op session) — at which point PatchShield's
  unconditional swallow of the missing-API trinity silently overrode it on exactly those methods, and
  a partially deserialised campaign would load with no error. Both shields were reviewed as units;
  nothing asked what happens where they meet. TAOM now owns five distinct Harmony ids, so this is a
  class rather than an incident.
- **Prevent:** when adding or changing a finalizer, enumerate the other TAOM-owned Harmony ids and
  check target-set overlap. Where two overlap, the broader one skips (`PatchShield.Install` now
  consults `SaveShield.IsShielding`). Any change that makes a finalizer's return value conditional
  must re-check every co-located finalizer on the same targets — an unconditional neighbour defeats a
  conditional one every time.
- **Source:** `docs/reviews/rca-coop-interop-2026-07-31.md` finding #2 (found by the completeness
  critic, not by any of the 7 per-component review dimensions)

### Read every patch collection Harmony exposes, not the four you remember

Lib.Harmony 2.4.2's `Patches` has SIX `ReadOnlyCollection<Patch>` fields: `Prefixes`, `Postfixes`,
`Transpilers`, `Finalizers`, **`InnerPrefixes`, `InnerPostfixes`**.
- **Why missed:** the Harmony census was modelled on `HarmonyCorrelationCollector`, which reads four,
  and inherited the assumption. An owner whose only patch on a method is an inner prefix is then
  absent from the census entirely — and a missing owner is precisely the signal that report tells the
  reader to interpret as "two 0Harmony instances are loaded", sending them after a load-order problem
  that does not exist.
- **Prevent:** when enumerating Harmony patch info, decompile `HarmonyLib.Patches` against the pinned
  Lib.Harmony version rather than copying an existing call site. `HarmonyCorrelationCollector` still
  has this gap — under-reporting inner-patch owners in crash reports.
- **Source:** `docs/reviews/rca-coop-interop-2026-07-31.md` finding #9

### A sequence of unguarded `PatchCategory` calls fails as a group, and the log cannot tell you it did

- **Symptom:** `Main/SubModule.cs` applied the seven categories owning the entire character-preview
  path (`Patch1_FirstTimeInit` … `Late_ActionSetOverride`) as consecutive bare statements. Any one
  throwing would silently prevent every later one from applying, leaving the preview on vanilla
  resolution — a state that produces a prone/bind-pose character and is **indistinguishable, in every
  log we ship, from all seven applying correctly**.
- **Why missed:** nothing asserted the outcome. There was no success log, no failure log, and no
  binding test over the reflection sites those patches depend on, so "patches applied" was an
  assumption held for the life of the feature. Four `catch` blocks inside the same patches also
  swallowed exceptions with no trace, so a reflection failure against a drifted engine looked exactly
  like the patch never running.
- **Prevent:** when a batch of patch categories backs one user-visible feature, isolate each in its
  own try/catch and log the outcome per category — a failure must name itself. Treat any `catch` in a
  patch that exists "so the game keeps booting" as requiring a log line: silence there converts a
  diagnosable fault into an invisible one, on the machines you cannot reach.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md`

### A blanket "shield everything patched" mechanism costs what OTHER mods patch, not what you patch

PatchShield attaches a finalizer to every method Harmony has patched. Until plan 034 that finalizer
took `__originalMethod`, so Harmony's generated wrapper paid a `MethodBase.GetMethodFromHandle`
**per call** (measured at about 63 ns per call, 1,145 ns contended, plan 034). It now takes only
`__exception`; plan 034's benchmark put a stand-in finalizer of that shape at about 3.5 ns per call
more than a patched method with none in a Debug build (5.4 against 1.9 ns; 0.6 ns optimized), but any
per-call cost multiplies the same way. The population it wraps is therefore chosen by whatever else is
installed — the cost scales with the modlist, not with the mod that owns the shield.

- **Why missed:** #331 fixed this once, for the case that had bitten (the Gauntlet UI layer), with a
  hand-maintained `ExcludedTargetNamespacePrefixes` denylist. That framing treats the tax as a
  property of specific hot namespaces. It is not — it is a property of *how many methods anyone has
  patched*. BannerlordCoop's AutoSync transpiles every declared method and constructor of 43 campaign
  types, so installing TAOM alongside it multiplied the shielded population enormously without TAOM
  changing a line, and collapsed frame rate on the campaign hot path. A denylist cannot anticipate
  the next mod. TAOM's own deep review had raised the question and could not measure it; a player
  with a profiler answered it.
- **Prevent:** for any mechanism that instruments a set it does not control, gate on the SIZE or
  ORIGIN of that set, not on a curated list of members. Here: skip installation entirely when a mod
  known to patch broadly is present (`PatchShieldPolicy.ShouldInstall`). When adding such a
  mechanism, ask "who decides how many methods this wraps?" — if the answer is "other mods", it
  needs a budget or a presence-keyed opt-out from day one.
- **Source:** `docs/reviews/rca-tournament-exit-hang-2026-07-06.md` (round 2, the original) +
  player report 2026-08-02 (the recurrence under BannerlordCoop);
  `docs/reviews/rca-coop-authority-gating-2026-08-01.md` open question #2

### A mission's behavior list is not its `InitializeMissionBehaviorsDelegate`

`OpenTournamentFightMission` returns 13 behaviors. The live mission runs **65** — `MissionView`s are
registered by the view system, separately, and never appear in that delegate. Reasoning about what a
mission can and cannot do from the initializer alone will be wrong by a factor of five.

- **Why missed:** a player CTD logged `agent#0 'Musician' char='musician_dunland'` in a
  `TournamentFight`. Three independent analyses — two subagents and the orchestrator — each read the
  13-behavior delegate, confirmed it has no `MissionAgentHandler`, separately confirmed that
  `FightTournamentGame.GetParticipantCharacters` cannot select a musician, and concluded the agent
  had no code path. Every one of those facts is true. The agent is an arena **spectator**:
  `MissionAudienceHandler` (`SandBox.View`) draws the crowd from the settlement culture's location
  characters with `Culture.Musician` at weight 0.1. Three analyses agreeing did not make the
  conclusion less wrong — they shared one unexamined premise, which is what agreement between agents
  reasoning from the same starting document buys you.
  `MissionDiagnosticBehavior` had already dumped all 65 behaviors into **the same log file** being
  analysed.
- **Prevent:** when a mission-scoped question turns on "what is in this mission", read the live dump
  (`[MissionDiag] === Mission start: … behaviors=N ===`) before the engine source. If no dump exists,
  say the list is unknown rather than substituting the initializer for it. Corollary for
  orchestration: when parallel agents converge on a conclusion, check whether they were handed the
  same premise — convergence is only evidence when the paths were independent.
- **Source:** `docs/reviews/investigation-dunland-tournament-ctd-2026-08-02.md`

### Guard a vanilla crash by REPAIRING ITS PRECONDITION, not by reimplementing the method

`HeroSpawnCampaignBehavior.SpawnLordParty` throws `InvalidOperationException` at an unguarded
`Settlement.All.First(x => x.Culture == hero.Culture)` — reached only when the hero's faction has no
`InitialHomeSettlement`. The obvious guard is a prefix returning `false` that computes the spawn
settlement itself, and it would have had to carry the spawn position, the `isNewGame` roster fill and
`GiveInitialItemsToParty` forward by hand, then track them across every engine bump.
Patch65_LandlessCultureSpawnGuard's prefix instead gives the faction an `InitialHomeSettlement` so
vanilla takes the branch **above** the throwing line: every downstream side effect stays vanilla and
the patch owns exactly one property write. The repair also persists — `Clan.InitialHomeSettlement` is
`[SaveableProperty(114)]`, so it is one write per broken faction on existing saves, not a per-tick
patch-up. (`Clan.SetInitialHomeSettlement` is public; `Kingdom.InitialHomeSettlement` has a private
setter reached through a statically-cached `AccessTools.PropertySetter`, never per call.)
- **Why missed:** "vanilla throws on line N" routes by reflex to skip-original — the most expensive
  and most drift-prone shape, and the one whose full cost the sibling entry "When a Prefix returns
  false, decompile the FULL call chain and replicate every safety gate" exists to police. The cheaper
  question is which *input* put vanilla on the throwing branch, and whether a patch can supply it.
- **Prevent:** before writing a skip-original prefix, read the lines ABOVE the throw for a branch
  vanilla would rather have taken and ask what state would make it take it. Order the anchor search
  deterministically with no RNG (`hero.HomeSettlement` → `hero.BornSettlement` → clan leader's
  settlement → nearest non-hostile → nearest of any allegiance, lazily evaluated), and order the
  guard's gates by cost with a test pinning the order — `FactionHasInitialHomeSettlement` is one
  property read and clears every healthy faction, while the culture check walks all 988 settlements.
- **Source:** #374 + [lord-spawn-guard.md](../../features/lord-spawn-guard.md) +
  `docs/reference/harmony-patch-registry.md` § Patch65_LandlessCultureSpawnGuard

### Scope a backstop finalizer to the exception it was written for, and make it say what it suppressed

A finalizer that swallows broadly and silently converts a crash into an invisible bug — the game
keeps running and the defect now reports as "a lord never showed up", six months later, on a machine
you cannot reach. Patch65's finalizer sits under the prefix as a backstop and does three things
deliberately: it catches `InvalidOperationException` ONLY (everything else propagates untouched), it
nulls `__result` only because `ConsiderSpawningLordParties` already null-checks before
`GiveInitialItemsToParty` so the lord simply raises no party that day, and it names the hero it
suppressed for once per hero rather than swallowing quietly.
- **Why missed:** the swallow is written to keep the game booting and the log line feels like noise at
  the moment you type it, so it gets dropped — the same failure the sibling entry "A sequence of
  unguarded `PatchCategory` calls fails as a group" documents from the other direction. The narrowing
  is skipped for the same reason: a bare `catch` is shorter, and it looks identical to a scoped one
  right up until it eats an unrelated fault.
- **Prevent:** three questions before shipping any backstop finalizer — which exception TYPE is this
  written for (catch that, rethrow the rest); what does the caller do with the neutralized result
  (read the caller, and record the answer in the code comment); and what does the log say when it
  fires (name the subject, once per subject, not per tick).
- **Source:** #374 + [lord-spawn-guard.md](../../features/lord-spawn-guard.md)

### Injected-field parameters need FOUR underscores, and a field-resolution binding test cannot catch it

Harmony strips **exactly three** underscores from an injected parameter name and looks the remainder
up as a field. Engine fields carry a leading underscore, so binding `_race` requires `____race`.
Writing `___race` asks for a field literally named `race`, and Harmony throws
`ArgumentException("No such field defined in class …")` while applying the **whole category** — every
patch in it, not just the offending method.

- **The trap is that the obvious test does not cover it.** Per-patch binding tests assert
  `AccessTools.Field(type, "_race") != null`. That resolves identically whether the parameter is
  spelled with three underscores or four, so it exercises the *field name* and never the *parameter
  naming convention*. Patch67 shipped with three underscores, passed its own four binding tests and
  the full 5588-test suite, and failed only at runtime.
- **It fails silently in-game.** TAOM's isolated preview/patch batches catch a category failure and
  log it rather than crash, so the symptom is a patch that simply never runs. It was found only by
  reading the live `taom_debug_*.log` after an in-game repro — a green build proves nothing here.
- **Gate:** `TAOM.Tests/Migration/HarmonyFieldInjectionNamingTests.cs` now scans every
  `[HarmonyPatch]` class in the TAOM assembly, strips exactly three underscores from any `___`-prefixed
  parameter, and asserts the remainder resolves on the patch target — suggesting the four-underscore
  form when `_<name>` exists. It carries a non-zero-coverage assertion so a broken scan cannot go
  vacuously green. Verified red-then-green by reintroducing the defect.
- **Source:** #389 (Patch67 render census), 2026-08-06.

### Recurrence: a new patch on a shielded method also needs its loss noticed (2026-10-08)
- **Why missed:** Patch103 (the mission-start guard) shares `Mission.AfterStart` with Patch43 and PatchShield; from
  the second game start (from the first since 2026-11-13, #1176) a swallowed MissingMethod, MissingField or TypeLoad throw there strips TAOM's prefix and
  transpiler (owner `com.taom.mod` is not protected), and the module had logged "ON" once at install. The
  2026-10-03 lesson above already said to look again where each measurement starts; the builder brief did not
  carry it.
- **Prevent:** when the patch has a finalizer, use the cheaper canary: PatchShield never strips finalizers, so the
  finalizer can check that the same call's prefix ran (and that a transpiler's live swap count is whole) and warn
  once per process. Carry this lesson in every brief for a patch on a method PatchShield wraps.
- **Source:** `docs/reviews/rca-yotthani-adoption-2026-10-08.md` finding 2.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/crash-report.md](../../features/crash-report.md)
- [docs/features/namegiving.md](../../features/namegiving.md)
- [docs/features/return-to-army.md](../../features/return-to-army.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/lessons/testing-qa.md](./testing-qa.md)
- [docs/reviews/rca-castle-recruitment-2026-05-31.md](../rca-castle-recruitment-2026-05-31.md)
- [docs/reviews/rca-isengard-black-tableau-2026-08-06.md](../rca-isengard-black-tableau-2026-08-06.md)
- [docs/reviews/rca-tournament-dwarf-dismount-2026-06-09.md](../rca-tournament-dwarf-dismount-2026-06-09.md)

<!-- backlinks-end -->
### A containment finalizer must swallow only the exception class it exists for

**Symptom:** `Patch69_TournamentEndGuard` was written to contain a known `NullReferenceException` in
vanilla `TournamentVM.OnTournamentEnd`, but returned `null` (swallow) for *every* exception class once
logging succeeded.

**Why missed:** the patch was framed as "contain the crash" rather than "contain THIS crash", so the
question "what else can this method throw?" was never asked — even though the same triage had already
established that `OnTournamentEnd` opens with `Round4.Matches.Last(m => m.IsValid)`, and
`Last(predicate)` throws **InvalidOperationException**, not NRE, when nothing qualifies. A real
bracket-construction bug would have become a silently half-drawn screen with no crash bundle: strictly
worse than the crash, and invisible.

**Prevent:** enumerate the target method's throwable classes before writing a finalizer, then gate on
the specific one(s) and hand the rest back with `return RethrowStackPreserver.PreserveForRethrow(__exception, null);`
so they still reach the crash reporter with their throw site. A bare `return __exception` erases it, and
`FinalizerRethrowGateTests` fails on one (#1155).
TAOM's own `PatchShield.ShouldSwallow` is the reference implementation — it eats only
MissingMethod/MissingField/TypeLoad and rethrows everything else, deliberately.

**Source:** `docs/reviews/rca-patch69-tournament-guard-2026-08-07.md` finding 8 (Codex P3, #407).

### Before documenting when a patch runs, grep every call site of the patched method

**Symptom:** `Patch50_DropFlaggedItemGuard`'s doc-comment and registry entry both described
`Agent.CheckToDropFlaggedItem` as reached via `Mission.OnAgentHit`. The engine calls it from
**three** sites — `Agent.OnMount` (:12142), `Agent.OnDismount` (:12167) and `Mission.OnAgentHit`
(:57869), v1.4.8. A Prefix documented as "runs per creature bite" actually runs on every mount,
every dismount and every agent-hit in every battle. The efficiency review then costed it against
the wrong frequency.

**Why missed:** the patch was authored from a crash stack, which is read *backwards* from the throw.
That naturally answers "how did I get here" and never asks "who else arrives here". A patch target
is a fan-in point; a stack trace shows exactly one of its inbound edges.

**Prevent:** before writing any sentence about when a patch runs, grep the decompiled dump for the
target method name and enumerate every caller — `grep -n "MethodName" <dump>` takes seconds. Put the
full call-site list in the doc-comment, because the next reader will otherwise inherit the single
edge the original stack happened to show. This matters most for guards: the frequency claim drives
whether allocation, logging or reflection in the patch body is acceptable.

**Corollary — the same evidence bar applies to prose as to code.** In the same review, three further
findings were all unverified sentences about engine behavior ("mid-teardown", "both branches end in
no item dropped", an overstated Finalizer reach) written in a session where every *code* claim had
been checked against the installed decompile. `evidence-over-claims.md` §C names tool output, counts
and signatures — the artifacts of doing work — but not doc-comments and design rationale. Inaccurate
patch documentation is not cosmetic here: this very bug took eight weeks to diagnose because
Patch50's original comment confidently asserted the victim was a mount, and the live debugger later
showed it was not.

**Source:** `docs/reviews/rca-dropflaggeditem-guard-2026-08-10.md` findings 1–4.

### "Fall through to vanilla on error" is only safe when vanilla is a safe default at THAT call site
TAOM guard prefixes conventionally `return true` from their catch, handing control back to the engine. That is right almost everywhere, because vanilla is a working default and the guard is an enhancement. It inverts when the guarded method is itself the crash: `Patch71`'s catch returned `true`, so any internal fault re-raised the very NRE the patch existed to stop, on a hero `RemoveCompanionAction.ApplyInternal` had ALREADY de-clanned, de-partied and made a fugitive. The error path recreated the torn campaign state the fix was written for.
- **Why missed:** the shape was copied from `Late_ActionSetOverride`, where deferring genuinely is the safe outcome, and from `Patch8_SiegeCampGuard`, where it is not (its catch hands vanilla the empty frame array it then indexes; corrected by the plan 019 review, `rca-nullable-ratchet-2026-09-24.md`), without re-deriving whether vanilla was safe here. "Falls through to vanilla" describes control flow, not an outcome, so it reads as safe wherever it appears.
- **Prevent:** before writing a defer-on-error catch, state in one sentence what vanilla actually DOES at this call site. If the answer is "throws", or "throws after mutating shared state", the catch must skip the original instead, and the patch's registry entry must record the departure so nobody restores the convention. A prefix that cannot throw also removes the need for a Finalizer, which could only suppress a torn write, never repair it.
- **Source:** docs/reviews/rca-field-commission-reset-equipments-2026-08-20.md, #486.
- **Recurred:** plan 019 (2026-09-24). Patch8's new no-settlement branch was commented and documented as "the same outcome as before, now without throwing", a control-flow description of a defer into a vanilla that indexes an empty array. This lesson itself had named Patch8 as a safe defer, which is how the wording read as safe. The example is corrected above and the Patch8 registry entry now records both throwing defers (`rca-nullable-ratchet-2026-09-24.md` #2).

### A patch's own try/catch cannot survive a JIT-time member-resolution failure in its own body
`MissingMethodException`/`MissingFieldException`/`TypeLoadException` for a member referenced inside a prefix/postfix are raised when the CLR JITs that method, BEFORE its first instruction runs, so the method's own `try` block is never entered. The exception surfaces at the patched target instead, where `PatchShield.ShieldFinalizerWithResult` swallows it and the target returns `default(T)`. For a `bool`-returning gate that is `false`, which can invert the meaning of the whole feature. The shield then strips every unprotected owner's prefixes, postfixes and transpilers on that method, TAOM's own included: TAOM applies its patch categories under the owner `com.taom.mod`, which no entry of `PatchShieldPolicy.CompiledProtectedOwnerPrefixes` matches. Finalizers stay. The method then runs as vanilla for the rest of the session, with the `swallowed` and `unpatched owner` lines in diag.log as the only trace. Where no shield finalizer is on the method (an excluded or SaveShield target in any game, a first-mission or later patch in a process's first game, an `OnSubModuleLoad` patch before the first game start, co-op, or the flag file), the exception propagates. (Corrected 2026-11-13, #1155: this entry said the `"TAOM"` prefix made the shield refuse, so the broken state persisted. That prefix protects only ids that start with it: the shields, `TAOM.HarmonyGuard`, and the few feature patches that create their own Harmony instance; on a shielded target one of those would stay swallowed on every call. Decision D13, `plans/_audit/2026-10-02-perf/DECISIONS.md`, plans a strip of only the owner whose patch threw, then protection of `com.taom.mod`; that plan is owed.)
`MissingMethodException`/`MissingFieldException`/`TypeLoadException` for a member referenced inside a prefix/postfix are raised when the CLR JITs that method, BEFORE its first instruction runs, so the method's own `try` block is never entered. The exception surfaces at the patched target instead, where `PatchShield.ShieldFinalizerWithResult` swallows it and the target returns `default(T)`. For a `bool`-returning gate that is `false`, which can invert the meaning of the whole feature. The shield then strips every unprotected owner's prefixes, postfixes and transpilers on that method, TAOM's own included: TAOM applies its patch categories under the owner `com.taom.mod`, which no entry of `PatchShieldPolicy.CompiledProtectedOwnerPrefixes` matches (the crash guards of `CrashGuardHarmony` run under the protected `TAOM.CrashGuards` instead, and for that reason may name no TaleWorlds member in any patch method body). Finalizers stay. The method then runs as vanilla for the rest of the session, with the `swallowed` and `unpatched owner` lines in diag.log as the only trace. Where no shield finalizer is on the method (an excluded or SaveShield target in any game, a late-batch patch in a process's first game, an `OnSubModuleLoad` patch before the first game start, co-op, or the flag file), the exception propagates. (Corrected 2026-11-13, #1155: this entry said the `"TAOM"` prefix made the shield refuse, so the broken state persisted. That prefix protects only ids that start with it: the shields, `TAOM.HarmonyGuard`, `TAOM.CrashGuards`, and the few feature patches that create their own Harmony instance; on a shielded target one of those would stay swallowed on every call. Decision D13, `plans/_audit/2026-10-02-perf/DECISIONS.md`, plans a strip of only the owner whose patch threw, then protection of `com.taom.mod`; that plan is owed.)
- **Why missed:** the patch was written with a deliberate, documented try/catch and a comment reasoning correctly about fail-open behaviour for exceptions thrown *inside* the body. That reasoning is sound and complete for that class of exception, which is exactly why nobody asked about the other class. Uncapturable Heroes (2026-08-26) shipped one engine reference in a postfix body, `KillCharacterActionDetail.None`, that no binding test covered.
- **Prevent:** every engine member a patch body references needs a `BindingVerification` assertion, not just the patch TARGET. Enumerate the body's engine references (types, methods, properties, ENUM MEMBERS) and pin each. Treat "the try/catch makes this safe" as true only for runtime exceptions; ask separately what happens when the member cannot be resolved at all.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 1.
- **Correction (2026-10-20):** "the target returns `default(T)`" holds for a fault in a prefix or the original body. For
  a fault in a postfix, Harmony 2.4.2 (`MethodCreator.CreateReplacement`) has already stored the original's value in the
  result local before any postfix runs, and returns that local after PatchShield swallows, so the target returns
  vanilla's value: a `bool` gate keeps vanilla's answer and a `TextObject` getter keeps vanilla's text. The two
  exceptions: a prefix that skipped the original, or a patch that already wrote `__result`, leaves that value instead. Hidden party
  orders copied the broader sentence into its docs. Source: `docs/reviews/rca-hidden-orders-2026-10-20.md` finding 2.

### Harmony binds prefix/postfix parameters by NAME, so pin the names, not just the types
A binding test that resolves a target via `AccessTools.Method(type, name, new[]{ typeof(A), typeof(B) })` proves the method still exists with that shape. It does NOT prove the parameter NAMES are unchanged, and Harmony's injection binds by name. Parameter names are not part of a public API contract, so a rename is a legal, silent engine change; after one, the patch's parameters arrive as `null`/`default`, any null guard swallows every call, and the patch becomes a no-op that the type-resolving binding test and every behavioural test still pass.
- **Why missed:** TAOM's binding-test vocabulary was built to answer "does this member still exist", which is the right question for reflection sites and the wrong one for Harmony's name-injected parameters. Uncapturable Heroes (2026-08-26) had a passing type-based test over `TakePrisonerAction.Apply(PartyBase capturerParty, Hero prisonerCharacter)`.
- **Prevent:** for any patch whose prefix/postfix declares named engine parameters (not just `__instance`/`__result`), add a `CollectionAssert.AreEqual` over `method.GetParameters().Select(p => p.Name)`. Cheap, and it is the only assertion that can see this failure.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 2.

### A patch whose whole purpose is to be unconditional must declare its Harmony priority
An unprioritised postfix runs at `Priority.Normal` with no ordering guarantee against other mods patching the same method. For a feature whose entire point is that a verdict cannot be overridden (here: these heroes are never capturable), another mod's postfix running afterwards can silently re-grant what TAOM denied, with no error and no log line. Declare `[HarmonyPriority(Priority.Last)]` so the denial is the final word (postfixes run highest-priority first), and keep the guard one-directional so a third-party mod can still make a hero LESS capturable but never more.
- **Why missed:** the design reasoned exhaustively about vanilla's call sites and not at all about co-resident mods. Cross-mod ordering is not in any standing review agent's rule set.
- **Prevent:** when a patch expresses a hard invariant rather than a tunable adjustment, state the priority and say in a comment which direction is deliberately left open.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 3.

### Two seams that gate the same decision must carry the SAME guards, or they contradict each other
When a feature intercepts one decision at two points (here: a postfix on the capture gate and a prefix on the capture action), a guard added to one is a half-fix that reads as a whole one, because the reasoning written beside it is sound in isolation. TAOM's uncapturable-heroes postfix deliberately deferred to vanilla when `Hero.DeathMark != None`, to avoid stranding a hero the fugitive fall-through would not pick up. The prefix had no such guard, so vanilla answered `true`, `MapEvent.cs:1993` called `TakePrisonerAction.Apply`, and the second seam vetoed the capture the first seam had just decided not to veto.
- **Why missed:** the death-mark hazard WAS found by the first review round and the postfix guard was written for it, with a correct comment. Nobody asked the same question of the sibling seam. A review that confirms a guard exists is not the same as a review that enumerates every path reaching the guarded state.
- **Prevent:** when two patches gate one decision, list both guard sets side by side and diff them. Any guard present in one and absent in the other needs an explicit written reason. Add a test per guard on BOTH seams.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 5 (Codex P1).

### A mutation performed before a notification must not be undone by the notification throwing
A prefix that returns `false` to skip vanilla, after already mutating campaign state, has a narrow but real failure window: if anything between the mutation and the return throws, the prefix's own catch returns `true` and vanilla runs anyway, on top of the state the mutation just wrote. TAOM's capture veto made a hero a fugitive, then read config outside the announcement's try/catch; a faulted `Lazy<T>` (which rethrows its cached exception forever) would have produced a hero the world was told escaped and who was then captured.
- **Why missed:** the announce call itself WAS guarded. The config read that decides whether to announce sat one line above the try, which looks like a gate rather than like work that can fail.
- **Prevent:** in any method that mutates and then reports, put the ENTIRE reporting section inside the guard, including the reads that decide whether to report. Test it with a throwing provider, not just a throwing presenter.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 6 (Codex P2).

### A binding assertion on a NAME does not pin an enum comparison; pin the type and the numeric value
C# folds `x != SomeEnum.Member` to a constant at COMPILE time. A binding test asserting the enum type exists and contains a member of that name will still pass after the engine renumbers the member or changes the property's type, while the already-compiled guard silently compares against a stale literal and takes the wrong branch. Assert `property.PropertyType` identity and `Convert.ToInt32(Enum.Parse(t, "Member")) == expected`.
- **Why missed:** the assertion was added as the mitigation for a JIT-resolution hazard and was described as closing it. It closed the name half. Confidence attached to the artefact rather than to what the artefact actually checks.
- **Prevent:** for every engine enum a patch compares against, pin the declaring property's type AND the member's numeric value. More generally: when a test is offered as the mitigation for a named hazard, state the failure it can detect and check that it is the same failure.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 7 (Codex P2).

### An IL call-presence test does not pin control flow, and must not be described as if it does
`IlCallScanner.ExtractCalledMethods` yields the calls a method makes, unordered by branch. Asserting that two calls both appear proves neither the branch relationship between them nor that the state they depend on survives to the second one. TAOM pinned "denying capture yields an escape" this way and described the premise as guarded; a refactor keeping both calls while removing the hero from the roster on the gate's false branch would have passed.
- **Why missed:** the test was genuinely useful (it catches deletion), and its usefulness was generalised into a stronger claim than it supports.
- **Prevent:** call-presence tests may claim "has not obviously been deleted", never "the premise holds". Add ordering where cheap; state the residual limitation in the test body and the feature doc so the next engine bump gets a manual read instead of a green light.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 8 (Codex P2).

### When a patch body cannot be behaviourally tested, IL-assert that it still calls what it must
A Harmony patch taking sealed engine types cannot be unit-tested without a live campaign, which leaves whole mutation classes invisible: gutting a hook into a no-op, or deleting the engine call from an adapter that still returns success. `IlCallScanner` over the patch's own method body closes most of that gap cheaply, asserting the hook still calls its service and the adapter still calls the engine action. Also pin the patch-category LITERAL per hook, not merely that the hooks agree with each other.
- **Why missed:** ADR-008 exempts Harmony entry points from coverage, which is a reasonable rule that was read as "nothing here is testable" rather than "the usual technique does not apply here".
- **Prevent:** for every untestable entry point, ask what one-character change would break it silently, and pin that specific thing by whatever means is available. Inversion of a returned bool remains uncovered by this technique and belongs on the in-game smoke list.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md finding 9 (Codex P2).

### The decompile dump holds only core `TaleWorlds.*` assemblies, so "no call sites" there is not evidence of no callers

Grepping the whole of `E:\Decompiled_Bannerlord\_shipping_build_v1.4.8\` for `CharacterCreationManager.StartNarrativeStage` returned exactly one hit: its own definition. Read literally that says nothing in the game calls the method, which for a patch target is a reason to stop and rethink. The real caller, and the only one, is `SandBox.GauntletUI.CharacterCreation.CharacterCreationNarrativeStageView`'s constructor, in a MODULE assembly the dump does not contain at all. The dump's file list is `TaleWorlds.*.cs` plus a handful of third-party libraries; `SandBox.dll`, `SandBox.GauntletUI.dll`, `SandBox.ViewModelCollection.dll` and `StoryMode.dll` are absent. Every UI-adjacent engine method is therefore called from outside the dump.
- **Why missed:** the sibling lesson above ("grep every call site of the patched method") prescribes grepping the dump, and that technique is complete for engine-internal callers, so it looks sound right up until the target is reached from module UI. `taom-src` did not cover the gap either: it failed to resolve the view type by bare name, which reads as "this type does not exist" rather than "look somewhere else".
- **Prevent:** when a dump grep returns only the definition, treat the result as *unproven*, never as *no callers*, and decompile the module assemblies directly: `ilspycmd "<game>/Modules/SandBox/bin/Win64_Shipping_Client/SandBox.GauntletUI.dll" > out.cs`. Where the call sits inside its caller can be load-bearing, not just trivia: here it established that the call happens before the stage ViewModel and `LoadMovie`, which is the entire reason a postfix that walks six menus forward produces no visible flicker.
- **Source:** Patch78 player-switcher career fast path, 2026-09-03.

### Substituting for a vanilla method inherits every one of its responsibilities; deferring to one inherits every one of its branches

Reading a vanilla method is directed by a question. Enumerating it is not. Patch80 made both mistakes in one changeset, in opposite directions. Seam B chose NOT to call `DecisionItemBaseVM.ExecuteDone` (it NREs on a cancelled election's null `_chosenOutcome`) and wrote a replacement close path from the two lines that mattered to that decision, silently dropping `ExecuteDone`'s third responsibility, `CampaignEvents.KingdomDecisionConcluded.ClearListeners(this)`. `OnFinalize` does not do it either and the listener list holds a STRONG owner reference, so every window the seam closed leaked the item view model, its option list and its election for the session. Seam A did the inverse: its catch deferred to vanilla `RefreshWith`, reasoned from the `else` branch where the bug lives, and never enumerated the `IsSingleClanDecision()` branch, which calls `GetChosenOutcomeText()` on a null `_chosenOutcome` and throws outright. The error path turned a hang into a crash.
- **Why missed:** the sibling entry "When a Prefix returns false, decompile the FULL call chain and replicate every safety gate" covers skip-original prefixes, so neither of these tripped it: one is a method we chose not to call at all, the other is a method we deliberately hand control back to. The existing "fall through to vanilla on error is only safe when vanilla is a safe default at THAT call site" rule WAS read and quoted in the offending comment, then applied to one of the two branches at that call site. Quoting a rule is not applying it.
- **Prevent:** before replacing, skipping, or deferring to a vanilla method, write down its branches and its side effects as a list, and mark each one replicated or consciously dropped with a reason. "I read it" does not discharge this; the list does. For a method you chose not to call, the list is its responsibilities. For a method you hand control back to, the list is its branches. Where the body cannot be behaviourally tested, pin each retained responsibility with an `IlCallScanner` call-presence test.
- **Source:** docs/reviews/rca-kingdom-vote-deadlock-2026-09-06.md findings 1 and 2, #547.

### A symptom is not a mechanism: ask what else produces the same player-visible failure

Patch80 root-caused an unclosable kingdom-vote popup completely and correctly, from a player report that named one trigger ("one vote follows another"). A second, entirely independent mechanism produces the identical symptom: TAOM's Player Switcher lets the player take over a non-leader member of a ruling clan, which leaves `Clan.PlayerClan.Leader` as the AI king, so vanilla's `Supporter.IsPlayer => Clan.Leader.IsHumanPlayerCharacter` is permanently false and every decision resolves through `ReadyToAiChoose()` inside the view-model constructor. All three of the shipped seams gate on `ShouldBeCancelled()`/`IsCancelled`, and that path never sets `IsCancelled`, so none of them fire.
- **Why missed:** the investigation was scoped to the changeset, which is correct for a review and wrong for a symptom. Five review agents all reasoned about whether the fix was correct; none could ask whether it was complete, because completeness here is a question about code that is not in the diff. It surfaced only because a user volunteered a second report mid-review.
- **Prevent:** when closing out a player-reported bug, state explicitly what else in the codebase could produce the same observable failure, and either rule each out with evidence or file it. For a UI state that has become unreachable/unclosable, the cheap sweep is: enumerate every write to the field that gates the exit (here `IsActive`, and the widget latch that starts the auto-close timer), and ask which code paths reach each write. Cross-feature interactions with identity-changing features (Player Switcher, enlistment, co-op) deserve the question by default, because they invalidate `IsHumanPlayerCharacter`-style assumptions engine-wide.
- **Source:** docs/reviews/rca-kingdom-vote-deadlock-2026-09-06.md finding 5, #550.

### An edge-triggered UI latch that is never reset is already set the second time you meet it

`KingdomDecisionPopupWidget.IsKingsDecisionDone` starts the popup's auto-close timer on its false-to-true edge and nothing ever writes it back to false; the widget outlives the view models it is bound to, one per decision. So "the window closes itself when the vote is over" is true exactly once per screen visit for any view model that is ALREADY over when it binds, and false for every later one: no edge, no timer, no close. Patch80's #550 route hit this on the second decision of a visit, which is why the player report reads "sometimes". The fix reads the VIEW MODEL's state at the moment the window is built (`IsKingsDecisionOver` right after `RefreshWith`) and closes through vanilla's own path, never relying on the widget edge.
- **Why missed:** the widget was read for what it does on the happy path (bind false, flip true, timer) and not for what it does on the second binding. A change-gated setter with no reset is a one-shot, and a one-shot bound to a reused widget is a latch.
- **Prevent:** when a close, dismiss or advance depends on a bool edge inside a Gauntlet widget, ask three questions before trusting it: is the widget reused across data sources; is the backing field ever reset; can the view model arrive already-true. If any answer is the wrong one, gate on the view model's own state at the seam that constructs it, and treat the widget edge as a bonus rather than the mechanism.
- **Source:** #550, Patch80 seam D, 2026-09-15.

### Bypassing a vanilla TRIGGER inherits what the trigger's own firing resets, not only what its callee does

Seam D applied the #547 lesson to the letter: it enumerated `ExecuteDone`'s responsibilities and inherited all of them by calling it. What it replaced was not `ExecuteDone`, though; it was the popup widget's five-second timer that normally calls it. That timer's firing does two things, and only one of them is `ExecuteDone`: the other is `_kingDecisionDoneTime = -1`. Closing early left the timer armed, and five seconds later the widget fired `ExecuteDone` again at whatever item was bound by then, a closed one (duplicate inquiry, asserted away) or a live one (NRE on a null `_chosenOutcome`). Codex review 113 found it; five Claude agents and the author, all reading the VM side, did not.
- **Why missed:** the lesson names "a method you chose not to call". A timer, an event edge or a queued callback is not a method, so the responsibility list was never written for it, and the widget was read only for how it starts the timer, not for how it ends it.
- **Prevent:** when a seam fires something EARLY (a close, an advance, a completion) that vanilla would have fired from a timer, an edge or a callback, open the thing that would have fired it and list what its own firing resets, clears or dequeues; then either reproduce that reset or make the eventual firing harmless. Seam E chose the latter, a single-shot guard on the callee, because the widget is out of reach from a view-model patch.
- **Source:** docs/reviews/rca-player-switcher-clan-leadership-2026-09-15.md finding 3, Codex review 113 F1, #550.

### A private field read as a success signal must be the LAST thing the success path assigns

Probe B of Patch79 postfixes `GauntletInformationView.OnShowTooltip` and read `_dataSource != null` as "the tooltip was built". The method's try block assigns `_dataSource` at line 113 and then calls `LoadMovie` at line 114; a throw from `LoadMovie` lands in the same catch as a constructor throw, leaves `_dataSource` set, and was therefore reported as success. `_movie`, assigned only after `LoadMovie` returns, is the field that actually means built, and reading both names the failing stage for free.
- **Why missed:** the try block was read as one exit ("the catch") instead of one exit per fallible statement, and "both silent exits leave it null" was written into two doc comments, the registry and the CHANGELOG before the code was reviewed. A count stated in prose is not evidence; the decompiled statement order is.
- **Prevent:** when a postfix infers an outcome from state, list every statement inside the try that can throw and write down which fields are already assigned at each one. Read the field assigned by the LAST fallible statement, or read more than one and classify. Then check the method's own reset (here `OnHideTooltip()` at entry) to confirm every field you read starts null.
- **Source:** deep-review of Patch79, 2026-09-04, data-flow agent trace 3; RCA `docs/reviews/rca-tooltip-diagnostics-2026-09-04.md` finding F2.

### Static cache state inside a Harmony patch is untestable by construction, so extract the decision

`Patch81_MarriageClanDraw` carried its candidate-pool dictionary, its invalidation stamp and the
build loop as private statics in the patch class. The stamp is the part with real logic and real
risk (the sentinel-collision shape that produced the shader-precompilation RCA), and inside a patch
class no test could reach it. Extracting `MarriageClanPoolStamp` as a pure class taking
`(campaignId, clanCount, day)` made it eight tests, one of which pins the exact `-1` sentinel meeting
a first real observation of `0`. The extraction also dropped the patch from 188 to 147 lines, but the
line count was the symptom, not the reason.
- **Why missed:** the cache was written where it was used, and ADR-002's line ceiling did not read as a signal because most TAOM `Hooks/` files are far larger (445, 358, 354). "Under 150" is a proxy; "no algorithms in an entry point" is the rule, and a cache with an invalidation policy is an algorithm.
- **Prevent:** when a patch needs state that outlives one call, name the invalidation policy and give it its own file before writing the dictionary. If you cannot write a test that makes the policy return true and then false, it is in the wrong class. Writing the extracted type's doc comment is itself worth the move: doing so here exposed a comment claiming the stamp caught `CultureConversion` re-cultures, when that feature converts SETTLEMENT cultures and never touches `Clan.Culture`.
- **Source:** deep-review of MarriageAlignment (#542), 2026-09-06; RCA `docs/reviews/rca-marriage-alignment-2026-09-06.md` findings 1 and 5.

### If a prefix writes shared state conditionally, the finalizer must clear it conditionally too

`KillCharacterAction_ApplyInternal_Patch` snapshots the victim and executor into a thread-local
`ExecutionContext` so the relation pass can read identity the engine is about to destroy. The prefix
was written re-entrancy-aware: it branches on `actionDetail` and only sets the snapshot for a real
execution. The finalizer was not, and cleared unconditionally. `ApplyInternal` re-enters itself,
because destroying the victim's clan calls `KillCharacterAction.ApplyByRemove` for every other living
hero in it (`DestroyClanAction.cs:43`), and clan destruction happens at `KillCharacterAction.cs:137`,
before `OnHeroKilled` fires at line 144. So a nested kill's finalizer wiped the outer execution's
snapshot mid-flight, for any executed lord with a surviving spouse, child or companion.
- **Why missed:** a prefix looks like a decision and gets asked "is this call one of mine?"; a
  finalizer looks like cleanup, answers no question, and never gets asked. The asymmetry is invisible
  because the two halves read as different kinds of code. The order-of-operations hazard inside
  `ApplyInternal` was studied closely (it was the bug being fixed) without ever asking whether
  `ApplyInternal` could appear on its own stack twice.
- **Prevent:** before writing shared state from a patch, establish whether the target can re-enter,
  and make the write and the clear agree on ownership. Harmony's `__state` is per-invocation and is
  the right tool; a depth counter is not needed. `KillCharacterAction`, `DestroyClanAction`,
  `ChangeKingdomAction` and `DestroyKingdomAction` are a mutually recursive cluster, so assume
  re-entrancy for any of them. Beware the near-miss that hides this: a second, independent guard in
  the same changeset (here a culture fallback that survives clan destruction) can make the wiped
  state still produce the right answer, so nothing fails until the two guards stop agreeing.
- **Source:** deep-review of the alignment-aware execution fall-through (#556), 2026-09-06; RCA
  `docs/reviews/rca-execution-alignment-fallthrough-2026-09-06.md` finding 1.

### A patch comment's RATIONALE is prose, and prose is where unverified claims hide
Four false statements shipped into a patch comment, a feature doc, a registry entry and a test
docstring in one session: "it also fires on a new game and on the initial data load" (the target has
exactly one call site, reached only on a saved-game load), "SubModule's guarded loop logs it and
carries on" (that call site had no try/catch at all), "by then vanilla has fixed what it can" (the
type overrides neither load hook), and "the reading rule is identical" for a reused token pair whose
meaning inverts between emit sites. All four were falsifiable by one grep. Three separate review
agents independently falsified the same one.
- **Why missed:** they were written as *design reasoning* rather than as factual description, which
  bypasses the reflex that fires on a bare claim. "This is why the seam is right" feels like
  knowledge; it contained an empirical assertion nobody had checked.
- **Prevent:** treat every "it also fires on X", "by then Y has happened", "the loop catches it" and
  "the rule is the same" in a patch comment as a claim requiring the same evidence as a signature.
  For call-site frequency specifically, enumerate callers across the installed assemblies (a
  `MemberReference` metadata scan, not a text grep) rather than reasoning from where you found the
  method. If a comment describes a guard, open the call site and confirm the guard exists.
- **Source:** docs/reviews/rca-stale-character-repair-2026-09-06.md findings 3-5.
- **Repeat (plan 012, 2026-09-24):** "the engine calls `DisableGlobalLoadingWindow` on every frame of
  the main menu, the party screen and character creation" shipped in a patch comment, a test
  docstring, the feature doc and the CHANGELOG. The list came from the log's top callers, not a
  caller census; the installed DLLs add at least the inventory, clan, kingdom, quests, character,
  crafting, barber, face-generator and banner-editor ticks, and the review's own "full" list still
  missed the barber and face generator (convergence pass). A plan's own prose is a claim too: when a plan quotes a call frequency
  for the builder to copy, the census belongs in the plan's evidence, or the prose says "several
  screens". Source: `docs/reviews/rca-loading-window-trace-per-frame-2026-09-24.md` finding 2.

### Campaign-event listener dispatch is LIFO: the LAST behaviour registered runs FIRST
`MbEvent<T>.AddNonSerializedListener` (installed v1.4.8, :24-30) HEAD-INSERTS each listener into a singly-linked list, and `Invoke` :32-35 walks from the head. TAOM adds its campaign behaviours in `SubModule.OnGameStart`, deliberately after SandBox has added its own, so **every TAOM `CampaignEvents` handler runs BEFORE the vanilla handler for the same event.** Any TAOM handler that mutates shared engine state on a campaign event is therefore mutating it out from under vanilla's handler on that same dispatch. The intuition that "we load after them, so we run after them" is exactly backwards.
- **Why missed:** the Patch84 investigation (#557) needed to know whether TAOM's enlistment detach ran before or after vanilla's siege-aftermath handler. It inferred the order from module load order, never opened `MbEvent`, concluded vanilla ran first, and used that to RULE OUT TAOM's own detach as the cause. The conclusion was written into a code comment, two docs, the CHANGELOG and a GitHub issue before `/deep-review`'s data-flow agent decompiled `MbEvent` and inverted it. Four other agents could not have caught it: the changeset never calls `MbEvent`, so it was outside every "verify the APIs this code uses" scope.
- **Prevent:** never infer campaign-event dispatch order from module or registration order; it is inverted. When a TAOM handler and a vanilla handler share an event and one mutates state the other reads, assume TAOM's runs first and design for it. Concretely: `MainParty.AttachedTo = null` inside a `MapEventEnded` handler removes the party from `MapEventSide._battleParties` (via `SetAttachedToInternal` :1780-1783 -> `HandleMapEventEndForPartyInternal` -> `RemovePartyInternal`) before any vanilla `MapEventEnded` handler evaluates `IsMainPartyAmongParties()`. That is the #551 seam and it produced #557 too.
- **Source:** docs/reviews/rca-siege-aftermath-menu-guard-2026-09-07.md, #557.

### Draw a prefix's point of no return at the first statement that breaks a vanilla precondition, per statement, never at the top of the block
The two error-path lessons above say WHETHER a catch may defer to vanilla. They do not say WHERE the line goes when the replacement is several statements and only one of them breaks something vanilla reads. Patch87 (#566) replicates vanilla's five-statement Leave; only `PlayerEncounter.LeaveSettlement` breaks a precondition (it nulls `CurrentSettlement`, `LeaveSettlementAction.cs:27`, which vanilla's own body dereferences at :371). The first draft put the "no return" boundary at the top of the block, so a throw on the gate-position write, which changes nothing vanilla reads, would have skipped vanilla and logged "its body would now dereference a null", which is false for that statement.
- **Why missed:** the sequence was copied from vanilla as one unit and guarded as one unit. Skipping vanilla more often is the safe direction for crashes, so the over-wide boundary looked conservative. It is the wrong direction for the log: the next reader would hunt for a null that was never there.
- **Prevent:** before wrapping a replicated sequence, list each statement and write beside it which vanilla precondition, if any, it breaks. Put the deferrable statements (none broken yet) in the first block with a `return true` catch, and start the skip-vanilla block at the first statement that breaks one. Say in the comment WHICH statement that is and WHAT it breaks. A data-flow review question that catches the miss: "if statement N throws, is vanilla still safe?", asked once per statement.
- **Source:** `docs/reviews/rca-return-to-army-2026-09-12.md` finding 1 (deep-review data-flow agent, trace 9), #566.

### A postfix on an order setter sees the engine's housekeeping too; enumerate the callers before treating an order as intent
`Formation.SetMovementOrder` has 63 call sites in the installed v1.4.8 engine. Besides `OrderController` (the player) and the team-AI behaviours (gated on `IsAIControlled` in `FormationAI.TickOccasionally`, `FormationAI.cs:284-290`), the engine calls it to re-issue a formation's CURRENT order when a banner bearer dies (`BannerBearerLogic.FormationBannerController.RepositionFormation`, `BannerBearerLogic.cs:157`), to substitute a plain Charge when a `ChargeToTarget` target empties (`Formation.Tick`, `Formation.cs:2291-2295`), to convert an `Invalid` input into Stop (`Formation.cs:688-691`), and to route a whole side (`Team.Tick`). SmartCavalryAI v2's first cut read every non-charge order on a mid-cycle formation as the player displacing the machine and cancelled; a bearer death mid-line-up would have ended the cycle with no player intent behind it.
- **Why missed:** the design enumerated the player's order kinds and the AI's, which are the two callers a reviewer thinks of, and the sibling lesson "grep every call site" was applied to the player path only. The five deep-review agents that read the changeset could not see it; the compatibility agent found it because its brief asked "who ELSE calls the target" and it decompiled the whole assembly.
- **Prevent:** for any prefix/postfix on a setter the engine also drives, list every caller from a full-assembly decompile (`ilspycmd -p`), classify each as player, AI, or housekeeping, and write down what the patch does for each class. To tell a re-issue from a new order, capture the previous value in a prefix (`out T __state`) and compare with the engine's own equality (`MovementOrder.AreOrdersPracticallySame`) rather than by enum alone. Pin the captured member and the comparison method in the binding test.
- **Source:** docs/reviews/rca-smart-cavalry-2026-09-13.md, #586 (deep-review compatibility agent, caller enumeration (i)/(j)).

### A seam that lacks the actor has more than one caller: list them, with the actor each supplies, before writing "always"
`ExecutionCampaignBehavior.GetBloodFeudStartRelationPenaltyToOtherClan(Hero dyingHero, Clan otherClan)` (v1.5.2) carries no executor. The v1.5.x re-seam arrived at it from `OnPlayerExecutedHero`, which is player-only, and wrote "only the player executes through this path" into the patch, the registry and the feature doc. The method's other caller is the same loop in `OnBloodFeudStateChanged` on the `StartedByAIExecutePlayerRelative` detail, reached from `OnHeroKilled` -> `OnPlayerClanMemberExecuted` when an AI clan executes a member of the player's clan. There the hardcoded executor put the player's own side on both ends and the kinslaying multiplier fired against the bereaved.
- **Why missed:** the trap the 2026-09-06 entry above names ("reasoning from where you found the method"), one level up. The port enumerated the callers of the seam it was leaving (`OnLordExecuted`, one caller) and not of the seam it was moving to. The v1.4.8 design had recognised that `OnLordExecuted` lacked the actors and bridged them with a snapshot; the re-seam kept the conclusion and dropped the question. The claim was written as design reasoning, which does not trigger the reflex a bare fact does.
- **Prevent:** when a patch supplies an actor the target's signature does not carry, list every caller of the target from the installed assembly beside the claim, naming the actor each supplies, and make the path decision a hook method with tests (`IOnExecutionAction.IsPlayerTheBereaved`). `.claude/rules/harmony-patches.md` "Research First" now asks for the list. Two review agents with the decompile open found this in one pass; the doc had made the claim without it.
- **Source:** `docs/reviews/rca-v1.5.2-compile-2026-09-14.md` finding 1 (deep-review data-flow agent trace A and the Execution audit, independently).

### Cost a guard's failure path as the loop it is, not as the once it feels like

A guard is written for the case where it does nothing and is therefore costed for that case. Patch90's drain polled a set of body names with a 1 ms sleep for a 5 s budget and evaluated `pending.RemoveAll(name => Resolves(isResolved, name))` inside the loop; the lambda captures a parameter, so Roslyn allocates a delegate per evaluation, about five thousand across the budget on exactly the path the guard exists for. On the healthy path it is one allocation and invisible.
- **Why missed:** the failure path was reasoned about as "five seconds once" rather than as five thousand iterations of a loop body, and the closure rule in the efficiency checklist names per-frame loops, which a `Thread.Sleep(1)` polling loop is in everything but name.
- **Prevent:** when a patch has a bounded wait, write down the iteration count the budget implies at the sleep granularity, and read the loop body at that multiplier: delegates and closures hoisted before the loop, no allocation per pass, a try/catch per item only where a throw is expected and swallowing it is the design. The efficiency agent's per-frame closure check applies to any loop whose bound is time rather than count.
- **Source:** `docs/reviews/rca-preload-body-guard-2026-09-15.md` finding 1, #601.

### A caller-driven guard's coverage is the caller's coverage, so read each caller's gate before saying when the guard runs

Patch90 prefixes `PreloadHelper.WaitForMeshesToBeLoaded`, which has six callers. Five call it once per mission from `OnSceneRenderingStarted`; `GauntletEducationScreen` calls it from `OnFrameTick`, and the feature doc described that as a per-frame caller. The screen gates the call behind its own `_startedRendering` latch, so the wait runs once per screen instance, and the character sets that later option picks preload into the same helper are never waited on by vanilla and so never guarded. The doc implied a coverage the guard cannot have.
- **Why missed:** the caller list came from a grep of the decompile for the method name, answering "does the patch attach" and not "what does each caller do around the call". The lesson "grep every call site before documenting when a patch runs" was applied to the grep and not to the read.
- **Prevent:** for every caller of a patched method, read the statement that makes the call and the condition that gates it, and describe the guard's coverage in those terms (once per mission, once per screen, every frame). A prefix guards exactly the calls that would have reached vanilla; anything vanilla does not call is outside the guard by construction and the doc should say so.
- **Source:** `docs/reviews/rca-preload-body-guard-2026-09-15.md` finding 3, #601.

### A callback's thread is native's choice: a table row saying "main thread" is a claim until a log line backs it

The #595 audit classified `Mission.OnAgentRemoved` and `OnAgentDeleted` as main-thread callbacks because the thread-map row said so, and reviewed every TAOM `OnAgentRemoved` handler under that assumption. Both are `[MBCallback]`s with no managed caller, so no decompile can show their thread. A v1.4.8 player log from the guard that audit added caught `OnAgentRemoved`, `OnObjectUsed`, `OnObjectStoppedBeingUsed`, `OnAgentShootMissile`, `OnAgentDismount` and `OnAgentAlarmedStateChanged` on worker threads, leaving `BehaviorTreeAgentComponent.OnAgentRemoved` and `MountDespawnMissionBehavior.OnAgentRemoved` writing main-thread collections unsynchronised.
- **Why missed:** the row was written from reasoning ("native combat processing, on the main thread"), then treated as verified because it sat in a table titled "verified on v1.4.8". The one callback proven off-thread (`OnAgentPanicked`) was proven through a managed route; the absence of a managed route for the others was read as evidence of main-thread delivery instead of as "unknown".
- **Prevent:** for a native-raised callback, the thread column says "native decides" unless a runtime observation (a `MissionThreadGuard` report, a hang-dump stack) pins it. Any mission-time state an engine callback writes goes through `DeferredCallbackQueue.RunOrDefer` or a lock by default, not only when a route to a worker has been found. And when a tripwire is added, the first player log it produces gets read against the table it was meant to confirm. The correction states only what the evidence shows: the #634 fix first wrote "on a worker" (the thread ids cannot say which off-main thread) and "native serialises these with the agent tick" (an inference from unlocked vanilla handlers) as facts, in the same table it was correcting, and the deep review had to take both back out.
- **Source:** `docs/reviews/rca-offthread-agent-removed-2026-09-22.md`, #634.

### A value-returning finalizer that hands back its exception erases the throw site

When any finalizer on a method returns a value, Harmony 2.4.2's wrapper stores it in the one shared exception slot and ends with the `throw` opcode; only a method whose finalizers are ALL `void` gets `rethrow`, which keeps the trace (`MethodCreator.CreateReplacement` / `AddFinalizers`). Throwing an existing exception object replaces its stack trace with the frames from that point outward, so every frame between the real throw site and the patched method is gone by the time anything upstream reads it. PatchShield hands every non-trinity exception back this way on every patched method in the process (1,476 in player bundle `2d446100`), so a childbirth failure several calls inside the daily pregnancy tick reached the crash report as five frames ending at `MapState.OnTick_Patch2`, and the throw site could not be named. The same collapse merged distinct crashes: the signature hashes `new StackTrace(ex)`, which sees only the segment after the last throw, so three NullReferenceExceptions through that frame shared bundle `40de8e64` and two were suppressed unread.
- **Why missed:** the reset was known and written down twice (`PatchShield.cs` for #354, `SaveShield.cs` for its attribute-once rule), and both times it was fixed only for the case in hand: #354 stopped unwrapping `TargetInvocationException`, which rescues the INNER exception's stack and leaves a plain exception's own frames exactly as exposed as before. A limitation recorded as a comment reads as handled.
- **Prevent:** a finalizer that only observes should be `void`, which leaves Harmony on `rethrow`. One that returns an exception writes `return RethrowStackPreserver.PreserveForRethrow(__exception, site);`, where `site` is `__originalMethod` on a cold target (SaveShield binds it), `null` on a hot one (rather than binding `__originalMethod` per call; the marker then says "an unknown method"), or the method found only after the throw, as PatchShield's finalizers do since plan 034 (`PatchShield.ResolveShieldedOriginal`). The helper moves the trace into `_remoteStackTraceString` (what .NET's `InternalPreserveStackTrace` does), prints a marker line naming the rethrowing method, records the original frames under `Exception.Data["TAOM.ThrowSite"]` for frame-based consumers, returns the same instance, and is idempotent per rethrow. PatchShield and SaveShield do this. The crash reporter's shared `CrashReportPatchHelper.HandleAndSwallow` fallback paths and the Native2Managed bridge have done so since 2026-09-24 (#650), the NRE guards since 2026-10-27, and the last nine bare `return __exception;` sites since 2026-11-13 (#1155: four sites now call the preserver, and the other five went away when the four finalizers that only observed became `void`); `FinalizerRethrowGateTests` fails on that statement in Main, Client, Dependencies and CoopCompat. Until 2026-11-13 (#1176) PatchShield did not cover the late-batch ones on a process's first game (see the next entry). `RethrowStackPreserverTests` pins the premise with a real Harmony patch, so a Harmony upgrade that starts preserving turns it red instead of double-printing.
- **Source:** `docs/reviews/rca-shield-rethrow-stack-2026-09-22.md`, player bundle `2d446100`.

### A pass that enumerates "everything patched" covers only what was patched before it ran

PatchShield shields `Harmony.GetAllPatchedMethods()` at two moments: pass 1 in TAOM.Dependencies' `OnSubModuleLoad`, pass 2 in its `OnGameInitializationFinished`. The engine calls `OnGameInitializationFinished` per module in load order, and TAOM depends on TAOM.Dependencies, so TAOM's own late-batch categories (applied once per process in TAOM's `OnGameInitializationFinished`: `Patch65`, `Patch88`, `Patch69`, `Patch77`, `Patch56`, `Patch20`, `Patch50`, `Patch43`, `Patch13` and more) are patched AFTER pass 2 on the first game and stay unshielded for that whole game. Pass 2 has no once-guard, so the second game init of the process shields them. A statement like "PatchShield covers every patched method" is true only from the second game on.

**Later change (2026-11-13, #1176):** TAOM's own `OnGameInitializationFinished` now runs a PatchShield pass right after its once-per-process batch and its manual patches, so the late-batch categories above are shielded from the first game start. Patches applied later (the first mission's categories, installers that run per mission) are still shielded only from the next game start's pass 2. The entry above stays as the history of the gap.
- **Why missed:** the shield's coverage was reasoned from what it enumerates, not from when it enumerates relative to the patching it is meant to cover. The sibling entry "Apply a patch's category at a lifecycle point that PRECEDES the earliest render" is the same shape from the patch's side; this is it from the enumerator's side. It surfaced only because two deep-review lenses read `Dependencies/SubModule.cs` and the engine's module dispatch in one pass, and the player bundle then showed the shield on `MapState.OnTick_Patch2` in a session that had reloaded a save.
- **Prevent:** for any mechanism that acts on "all X that exist" (all patched methods, all loaded types, all registered behaviours), write down when it runs and list what is created after that moment on the first run, in the same sentence as the coverage claim. For PatchShield specifically: a crash in the first game of a process may still carry a truncated trace from a TAOM late-batch finalizer, and that was expected until those finalizers kept the trace themselves. Since #1155 (2026-11-13) they do: the ones that hand an exception back call the preserver, and the ones that only observe are `void`.
- **Source:** `docs/reviews/rca-shield-rethrow-stack-2026-09-22.md` (deep review findings 2 and 9).

### Hardening a defect class covers every member of the class, not only the members that could produce the symptom

The #634 audit listed `CareerPerkMissionBehavior.OnAgentRemoved` (clears a `List` the mission tick walks, recomputes other agents' stats) and set it aside because "a List cannot spin", the freeze's suspected mechanism. The deep review then found four more writers of the same class the change had not hardened: `SpatialGrid.Remove` from `OnAgentDeleted`, the SignatureStrikes roster, the Enlistment kill count, and the Warg dismount reset, the last on a callback the player's log had already proven off-thread. The RCA and CHANGELOG had shipped "three writers".
- **Why missed:** the census was filtered by the incident's mechanism (what could corrupt a `Dictionary` into a spin) instead of by the defect class the fix was defining (engine-callback state written off the main thread). And the census predated the thread-map change: once `OnAgentDeleted`, `OnAgentDismount` and `OnAgentHit` moved to "native decides", their handlers were never re-enumerated.
- **Prevent:** when a change defines a rule ("route engine-callback writes through `RunOrDefer`, a lock or a concurrent collection"; and before swapping a `Dictionary` for a `ConcurrentDictionary`, check whether any reader depends on insertion order, a stable sort's tie-break included), apply it to every handler the rule covers in the same change, or list the ones deferred with a reason. After moving any row of the thread map, re-run the handler census for every callback whose row moved: `override void On(Agent|Object|Score|Melee|Missile)` across `Main/`.
- **Source:** `docs/reviews/rca-offthread-agent-removed-2026-09-22.md` findings 1-2, #634.

### A stall probe brackets the caller that owns the whole frame, and keys its quiet period on engine state, not on a TAOM latch

Patch91 first bracketed `Mission.OnTick`, the managed tick TAOM knows. Its caller, `MissionState.TickMissionAux`, runs the native `Mission.Tick` first, and that is where `OnPreTick`'s wait and every native-raised agent callback execute on the main thread, so a handler spinning there would have produced no `[MissionStall]` line. And a mission's teardown runs inside `Mission.OnTick`, so the probe stood in flight through every exit; the stand-down was keyed on the exit-window latch, whose opener fires only for campaign missions with the master toggle on. Custom Battles and master-off campaigns would have logged a long exit as a frozen battle.
- **Why missed:** the probe site was chosen from the method name, without reading the caller that makes it one step of a frame; the quiet period reused the nearest existing latch without checking its opener coverage, the exact failure mode of the "Latches & Toggle Gates" rule's first point.
- **Prevent:** before bracketing a tick, open its caller and bracket the call that owns the whole unit of work; list what runs inside it that is not the tick itself (teardown, loading) and gate those out on the engine's own state (`CurrentState == Continuing`), which every mission type sets, rather than on a TAOM latch with a conditional opener.
- **Source:** `docs/reviews/rca-offthread-agent-removed-2026-09-22.md` findings 3-4, #634.

### A report delegate runs on the thread that raised the event: send it to the locked file log, never to an on-screen logger

`MissionThreadGuard.NoteCall` invokes its report synchronously, on the off-main thread it is reporting. `BehaviorTreeMissionLogic` passed `BTRegister.Logger.LogMessage`, and `BTRegister.Logger` is whichever logger won an initialisation race: `BehaviorTreeBannerlordWrapper.Instance` installs `BannerlordLogger` (`InformationManager.DisplayMessage`, a UI call) on first access, and only `WargMissionBehavior` and the creature behaviors install the file-backed `TaomBTLogger`. A battle without them would have posted a UI message from a worker thread for every parked callback site.
- **Why missed:** the reporter was chosen for where its text lands (the player's log in the sessions that were read), not for which thread calls it; the logger slot's value depends on behavior order, which no test pins.
- **Prevent:** any callback that can run off the main thread reports through `IModLogger` (`FileLogger` takes a lock) at WARNING, wrapped so a reporting failure can never throw into an engine callback. Never pass an on-screen or UI-backed logger as a report delegate.
- **Source:** `docs/reviews/rca-offthread-agent-removed-2026-09-22.md` finding 7, #634.

### When a postfix sees the same state after a real call and a no-op, capture the pre-call value in a Prefix through `__state`
`LoadingWindow.DisableGlobalLoadingWindow()` sets `IsLoadingWindowActive = false` whenever a
manager exists, whether or not the window was up, and the engine calls it every frame from most
full-screen menus. A postfix alone therefore sees `false` after both a real lower and a no-op, and
the v2.0.29 trace wrote one stack walk and one flushed line per rendered frame (84 MB in 35
minutes, 1.16 GB in three hours on the main menu).
- **Why missed:** the patch was written for "a handful" of transitions and assumed the target was
  called only on transitions; nobody enumerated its callers or read that the clear sits outside
  the `IsLoadingWindowActive` branch.
- **Prevent:** before logging from a postfix on an engine setter-like method, read whether the
  method writes its state unconditionally and list its per-frame callers. If it does, capture the
  pre-call value with `Prefix(out T __state)` and decide in the Postfix from (before, after). Keep
  the decision in a pure gate so the unreachable cells (a null manager, a skipped original) are
  unit-testable, and keep the trace call directly in the Postfix when a tracer skips frames.
- **Source:** plan 012, `docs/reviews/rca-loading-window-trace-per-frame-2026-09-24.md`, `LoadingWindowDisablePatchTests`, `LoadingWindowTraceGateTests`.
### `Harmony.PatchCategory` is neither atomic nor category-local (plan 009, 2026-09-24)
In Lib.Harmony 2.4.2, `PatchCategory(Assembly, string)` runs `CreateClassProcessor(type).Patch()` for each class of the category in turn with no catch and no rollback, so the classes before a failing one stay patched. Before that it builds the category index once per assembly (`BuildCategoryCache`), reading `GetCustomAttributes(inherit: true)` on every type; a throwing factory is never cached, so one attribute naming a type the engine no longer has makes every category call throw. Plan 009's summary told the player a failed group was off, and its docs said a failure costs one category.
- **Why missed:** the plan quoted the throw (`Undefined target method`) and not the loop around it or the index built before it.
- **Prevent:** say a failed category "stops at its failing class" and name the assembly-wide index case wherever a doc claims category isolation. Read the whole Harmony entry point, not the line that throws, before describing what a failure leaves behind.
- **Source:** `docs/reviews/rca-guarded-patch-category-apply-2026-09-24.md` findings 2 and 3.
- **Resolved (#653, 2026-09-24):** the maintainer chose to isolate the class. `Main/PatchCategoryIndex.cs` builds the category index class by class from Harmony's public API (`GetTypesFromAssembly`, `GetFromType`, `HarmonyMethod.Merge`, `CreateClassProcessor`), skips a class whose attributes cannot be read, and reports it through `PatchCategoryApplier.RecordSkippedClasses`; `PatchCategoryIndexTests` proves it on an emitted probe assembly. The category loop is still neither atomic nor rolled back.

### An attribute check reads every attribute on the class: keep it inside the per-type guard (ADR-013 B6a, 2026-10-23)
The B6a plan put `type.IsDefined(typeof(ClientOnlyAttribute), false)` in `PatchCategoryIndex.Build` before the per-type
try, on the claim that it resolves only the attribute asked about. It resolves the type of every custom attribute on
the class (it decodes no arguments), so on a dedicated server it threw for two unmarked core classes whose class-level
`[GameStateScreen]` comes from client-only TaleWorlds.MountAndBlade.View (`GauntletCareerScreen`,
`GauntletSupplyOrderScreen`), and that throw would have left `OnSubModuleLoad`. The spike boot's TAOM log already showed
both classes failing to read inside the old try
(`E:\CoopDS\stage-spike\engine\bin\Win64_Shipping_Server\Logs\taom_debug_2026-10-23_09-23-19.log:88` and `:720`). Two
Claude lenses found it; Codex disputed it. This is the #653 lesson again: Harmony's `BuildCategoryCache` failed every
category because it read `GetCustomAttributes` on every type with no per-type guard.
- **Why missed:** the plan reasoned about the one attribute it filtered on, not about what the reflection call loads
  to answer, and marked its own claim [Likely] without a test that could refute it.
- **Prevent:** any reflection over every type of an assembly (`IsDefined`, `GetCustomAttributes`,
  `CustomAttributeData`, Harmony's own attribute readers) runs inside the per-type try, and a test proves it with an
  attribute whose assembly is gone (`PatchCategoryIndexTests.Build_DedicatedServer_AnUnmarkedClassWithAnAttributeTypeThatCannotLoad_IsSkippedNotThrown`).
  `ServerLoadGateTests.CoreClassesWithAClientOnlyAttributeType_AreTheKnownList` names every core class with such an
  attribute.
- **Source:** `docs/reviews/rca-taom-client-b6a-2026-10-23.md` finding 1; the fix re-review prompt
  `docs/reviews/codex-adversarial-b6a-fixes-2026-10-23.prompt.md`; `Main/PatchCategoryIndex.cs:55-63`.

### A namespace-prefix exclusion excludes every type in the namespace: list the namespace in the installed DLLs, and every other patcher of it, before justifying the entry

Plan 007 added `"ManagedCallbacks"` to PatchShield's hot-layer exclusion list to skip the engine's three `*CallbacksGenerated` shims, which Native2Managed crash capture already wraps. The comment, the CHANGELOG, the maintenance doc and the plan's "Coverage given up" note all described three types. `ilspycmd -l c` on the three installed AutoGenerated DLLs lists 88 classes in that namespace: the 3 shims, 79 managed-to-native `ScriptingInterfaceOf*` wrappers, 3 `CallbackManager` and 3 `ScriptingInterfaceObjects`, none of which Native2Managed wraps. The same comment said the shims "carry only finalizers"; the vendored ButterLib's `BEWPatch.Enable` puts a blank transpiler on three of them.
- **Why missed:** the entry was justified from the types the plan was about. The reach of an ordinal prefix match is a property of the installed assemblies, and nobody listed them; the other patchers of the targets are a property of every loaded mod, and nobody grepped the vendored DLLs for the namespace.
- **Prevent:** before adding or widening a target-exclusion (or target-inclusion) prefix in any blanket-patching component, run `ilspycmd -l c` on every assembly that declares the namespace and count what it matches, and grep the vendored and installed mod DLLs for the namespace string to list who else patches it. Write the count and the other patchers into the comment beside the entry. If the prefix reaches more than the types the reasoning covers, either narrow it or state why the reasoning holds for the rest.
- **Source:** `docs/reviews/rca-patchshield-skip-callback-shims-2026-09-24.md` findings 2 and 4 (plan 007).

### Removing one of two finalizers on a method: the one that stays must cover every guarantee the removed one gave, on every return path, not only its normal one

Plan 007 stopped PatchShield shielding the callback shims because Native2Managed's finalizer "swallows every exception". `CrashReportPatchHelper.HandleAndSwallow` returns `null` only on its normal path; it hands the exception back when capture is off, on re-entry, and when the crash service is unresolved or throws. The bridge is non-void, so Harmony rethrows with `throw`, which resets the stack trace. PatchShield's finalizer on the same method had swallowed the missing-API trinity and preserved the stack on exactly those paths. Nothing on a shim does either now.
- **Why missed:** the redundancy argument read one `return` statement of the finalizer that stays. The 2026-09-22 RCA had listed these fallback paths as unpreserved; the plan did not cross-read it.
- **Prevent:** when a change removes a layer because "the other layer already covers it", list every return statement of the layer that stays and, for each, what the removed layer did on that path (swallow set, stack preservation, logging). State the uncovered paths in the change's coverage note, or close them in the same change.
- **Source:** `docs/reviews/rca-patchshield-skip-callback-shims-2026-09-24.md` finding 3 (plan 007); Codex P3 on the same branch.
### A finalizer on a base virtual never runs for an override: patch the non-virtual dispatcher
Four Patch37 crash finalizers sat on `MissionBehavior.OnMissionTick`, `MBSubModuleBase.OnSubModuleLoad`, `MissionView.OnMissionScreenTick` and `ScriptComponentBehavior.OnTick`, base virtuals with empty or assert-only bodies. Harmony rewrites the exact method it is given, and an override is a different method, so these ran only when an override called `base.X()`; they could never capture the throws they were written for. The old feature doc claimed Harmony "patches all overrides at JIT time".
- **Why missed:** the target list was borrowed from BetterExceptionWindow's design and never checked for virtuality; nothing enforced a shape on category targets.
- **Prevent:** a capture, timing or guard patch meant to cover every implementation targets the non-virtual caller that dispatches them (`Mission.OnTick`, `ManagedScriptHolder.TickComponents`, `ScreenManager.Tick`). `Patch37TargetShapeTests` refuses an overridable virtual in the crash category; copy it for any other category whose intent is "all overrides".
- **Source:** plan 006 (`plans/006-crash-capture-boot-cost.md`), `docs/reviews/deep-review-006-crash-capture-boot-cost-2026-09-24.md`.

### A hand-attached patch's priority is its own attribute's, not its category's
Plan 006 rewrote two docs to say every crash finalizer runs at priority 800. The five Patch37 finalizers carry `[HarmonyPriority(800)]`; the Native2Managed bridge is attached with `new HarmonyMethod(typeof(Native2ManagedBridge), nameof(Native2ManagedBridge.Finalizer))` and carries none, and Harmony 2.4.2's `HarmonyMethod` constructors import only that method's own attributes, so `Patch` maps its -1 to 400. `RethrowStackPreserver.cs` already said so; the docs contradicted it.
- **Why missed:** the sentence was carried over from the text describing the attribute-applied category, and both the plan and the implementation repeated it.
- **Prevent:** when a doc states a patch's priority or ordering, read the attribute on the exact patch method (or the `priority:` argument at the `harmony.Patch` call). A hand-attached patch never inherits a category's priority.
- **Source:** `docs/reviews/rca-crash-capture-boot-cost-2026-09-24.md` F7 (Codex finding 3 and lenses 1, 2, 4, 5).

### Carry a thread-safety verdict as a parameter the service must receive, never as a best-effort mark on the exception
Plan 006's D43 and D47 made the Native2Managed bridge tell `CrashReportService` about an off-main-thread capture the way the AppDomain hook already did: by writing `ex.Data["TAOM.CrashReport.OffMainThread"] = true` inside `try { } catch { }`. The service read an absent or unreadable mark as "main thread". `Exception.Data` is virtual, and the runtime's preallocated agile exceptions (out of memory, stack overflow) return a read-only dictionary from it (installed mscorlib), so for exactly those exceptions the write failed silently and a worker-thread capture ran the Mission and Campaign collectors and `InformationManager.ShowInquiry` on the worker. The verdict now travels as `ICrashReportService.HandleException(..., bool offMainThread)` from both the bridge and the hook, through one `AppDomainExceptionHook.IsOffMainThread`.
- **Why missed:** the new capture source copied the existing source's mechanism, and the catch around the write was read as "tolerating" a read-only `Data` rather than as the place the safety decision was lost. Every test used a writable `Data` and an unreachable service, so none observed what the service was told.
- **Prevent:** when a caller decides something the callee must obey for safety (thread, authority, reduced mode), pass it as a parameter the callee cannot miss; an annotation on a shared object is diagnostic only. A catch that swallows the failure to record a safety decision fails in the unsafe direction by construction: make the fallback the safe path or remove the side channel. Every capture source that can run off the main thread passes the verdict (`BattleLoadStallWatchdog` still does not: follow-up).
- **Source:** `docs/reviews/rca-crash-capture-boot-cost-decisions-2026-09-24.md` F1 (Codex P2, 2026-09-24; the mark dates from Codex review #46 MED-03, `rca-crash-report-codex-2026-05-25.md` C-M3).

### PatchShield wraps TAOM's own patch on an engine method: exclude a hot target in the same change (2026-09-26)
Patch92 patches `Formation.get_UnitDiameter`, which runs per unit per formation-positioning query (the AI thread and
the TWParallel workers included), and the layout calls `GetUnitPositionWithIndexAccordingToNewOrder` (three overloads)
and `GetUnitSpawnFrameWithIndex`, which walk every unit of a formation. PatchShield's second pass
(`OnGameInitializationFinished`) attaches a finalizer to every method patched by then, and its "don't shield our own
methods" skip reads the declaring assembly of the TARGET, here `TaleWorlds.MountAndBlade`, not the patch's owner. So
on any run where PatchShield installs, all five TAOM-patched members (the getter, the three overloads, the spawn-frame
method) took its finalizer, which binds `__originalMethod`: a `MethodBase.GetMethodFromHandle` plus a try/catch on
every call. The 2026-09-26 review found it; `PatchShieldPolicy.ExcludedTargetMethods` now lists
the three names and `PatchShield.IsExcludedTarget` checks it beside the namespace list.
- **Why missed:** a recurrence of the #331 per-call tax (this file's first lesson, "Blanket-patching infrastructure must
  cost its per-call overhead against the hottest conceivable target", and its co-op sequel), and the second time on a TAOM
  patch's own target: Patch38's `SettlementNameplateWidget.DetermineTargetAlphaValue` paid it every frame until the
  2026-07-10 compat review, which fixed it by namespace and recorded it only in a `PatchShieldPolicy` comment, so no
  lesson reached the next patch author. Both of those lessons frame the tax as other mods' patches or hot
  namespaces; `TaleWorlds.MountAndBlade` is far too broad to exclude by namespace.
- **Prevent:** when a TAOM patch targets an engine method called per unit or per agent (many times a frame, on the AI
  thread or the TWParallel workers), add `<FullTypeName>.<MethodName>` to `PatchShieldPolicy.ExcludedTargetMethods` in
  the same change (one entry covers every overload) and a `BindingVerification` test that walks the patch's real
  targets through `IsExcludedTargetMethod`, so a renamed or added target cannot slip off the list; exclude by namespace
  only when the whole namespace is hot. A method called once per frame or once per spawn on the main thread stays
  shielded (decision D13, 2026-10-03: one finalizer call a frame, cheap since plan 034, against the shield's rescue)
  unless a swallow there is unsafe, as on `Mission.WaitTickCompletion`, whose wait loop orders the frame (the agent
  tick, `Mission.TickAgentsAndTeamsImp`, stays off too: its body sets the completion flag, though at normal speed it
  runs on the asynchronous AI thread), or only a default-off diagnostic patches it, as on `Campaign.Tick` and
  `CampaignEvents.Tick`. Walk the targets in both
  directions: a target that stays shielded gets the reverse pin, `IsExcludedTargetMethod` and
  `IsExcludedTargetNamespace` both false for it (`MapFrameProfilerBindingTests.SharedMapTargets_StayUnderPatchShield`),
  because PatchShield skips a target on its namespace as well as on its name.
- **Later change (2026-10-03, maintainer decision D13):** this Prevent first said "per unit, per agent or per frame".
  The once-per-frame, main-thread targets that other TAOM patches use for every player went back under the shield
  (`Mission.OnTick`, `MapState.OnTick`, `Campaign.RealTick`, `MapScreen.OnFrameTick`), and so did `Mission.OnPreTick`
  (patched by Patch97 alone, with the profiler on, until plan 041's Patch98 began patching it for every player by
  default) and `Mission.SpawnAgent`. What stays on the list: the per-unit and per-agent entries (Formation, Agent,
  `Mission.CanAgentRout`) until they are re-measured; `Mission.TickAgentsAndTeamsImp`, `Mission.WaitTickCompletion` and
  `ManagedScriptHolder.TickComponents`, where a swallow would break the frame or the entry stays as built; and the two
  map and menu targets only the Patch101 profiler patches (`Campaign.Tick`, `CampaignEvents.Tick`,
  `GameMenuVM.OnFrameTick`); and plan 040's seven
  load-time stamps, which are not hot but where a shield finalizer would change what an observe-only patch promises to
  leave alone. An entry kept for cost states its call rate beside it; the shield's per-call cost is stated once, in
  `PatchShieldPolicy`'s `ExcludedTargetNamespacePrefixes` comment. See the 2026-10-03 lesson "A shield exclusion kept
  for an unmeasured cost loses the rescue for nothing" below.
- **Source:** `Dependencies/Foundation/PatchShieldPolicy.cs` `ExcludedTargetMethods`; `Dependencies/Foundation/PatchShield.cs`
  `Install`; `Patch92BindingTests.EveryPatch92Target_IsOnPatchShieldsHotMethodList`.

### The PatchShield exclusion covers every per-agent target of a patch category, not only the obvious ones (2026-09-28)
Patch93 excluded its three weapon guards (`Agent.GetPrimaryWieldedItemIndex` and its two siblings) from PatchShield,
as the 2026-09-26 lesson above says, but not its rout postfix on `Mission.CanAgentRout`, which
`CommonAIComponent.OnTickParallel` calls for every AI agent, horses included, every 0.5 to 0.6 s on the TWParallel
workers. Each call paid the `__originalMethod` finalizer's reflection-cache lock, about 700 calls a second at 400
agents.
- **Why missed:** the guards were known hot (they sit under `WieldedWeapon`), so they were excluded; the rout
  postfix looked like a rare event and nobody read its caller. Third instance of the per-call tax on TAOM's own
  targets (Patch38 2026-07-10, Patch92 2026-09-26).
- **Prevent:** for every target in a new patch category, read the engine caller (not the method name) and write its
  call rate down; any target reached from an agent tick, a parallel tick or a per-frame path goes on
  `ExcludedTargetMethods`, and the category's binding test walks all of them
  (`CreatureBanditsWiringTests.HotCreatureTargets_AreOnPatchShieldsExclusionList`).
- **Later change (2026-10-03, maintainer decision D13):** "or a per-frame path" no longer sends a target to the list:
  see the 2026-10-03 lesson "A shield exclusion kept for an unmeasured cost loses the rescue for nothing". Targets
  reached from an agent tick or a worker-thread parallel
  tick stay on it until re-measured.
- **Source:** `docs/reviews/rca-creature-bandits-2026-09-28.md`, finding 6.

### A patch on `GauntletLayer.ReleaseMovie` never sees a screen close: track a movie's lifetime by polling `IsReleased` (2026-10-01)
FactionUI's load-on-demand images were released by a prefix on `GauntletLayer.ReleaseMovie`. On v1.5.3 a closing screen releases its layer's movies through `GauntletLayer.OnFinalize` -> `ClearContext` -> `movie.Release()`, reached from `ScreenBase.RemoveLayer` or a screen pop. Vanilla calls the public `ReleaseMovie` only for sub-movies (the escape menu, the brightness popups), and a resource refresh calls it just before reloading the same identifier. So the hold never came back: 47.5 MB of chrome and every viewed portrait stayed for the process, and the held identifiers pinned each screen's view model and widget tree. Mike's first session log had one `images loaded` line and no `released` line.
- **Why missed:** the port kept Kysaro's seam, and the patch comment asserted a firing set ("reached from every view's teardown") without a caller list. The unit tests called the service's `OnReleased` directly, proving the bookkeeping, not the hook, and an in-game look cannot show a release that never happens.
- **Prevent:** a lifecycle hook (release, finalize, close) gets a written list of every engine path that tears the object down, with line cites, in the patch doc. When the engine keeps a state flag that every path sets (`IGauntletMovie.IsReleased`), poll it from a tick instead of intercepting one of several calls; a resource refresh, which releases and reloads inside one call, is then invisible, as it should be.
- **Source:** `docs/reviews/rca-faction-ui-2026-10-01.md` row A1; `FrontEndMovieService.Tick`, `IFrontEndStateAdapter.IsMovieReleased`.

### A Gauntlet build that throws cannot be released by the code that recovers from it: never retry that prefab (2026-10-01)
FactionUI's movie-swap finalizer recovered from a themed prefab that throws while building: it removed the root widget the failed build had attached and loaded vanilla's movie instead. Codex showed the movie object itself survives. `GauntletMovie`'s constructor subscribes it to the widget and brush factories (`WidgetFactory.PrefabChange`, `BrushFactory.BrushChange`, v1.5.3 `GauntletMovie.cs:52-53`) before the prefab is instantiated, only `Release` unsubscribes, and a throw in `Instantiate` (`:100`) loses the object to every caller. The factories then keep it, with its view model and widget tree, for the process, and a screen that retried its broken prefab on every open would retain one more each time.
- **Why missed:** the recovery was designed from what the failed build visibly left behind (an orphan root, found by the engine lens), not from every reference the engine creates before the throw.
- **Prevent:** when recovering from a throwing engine build, list what the constructor registered before the throw (events, statics, factories) and who can still undo it. When nothing can, bound the damage: stop retrying that input for the process (`FrontEndMovieService.LoadFailed`, `LoadFailed_TheSameScreenLater_StaysVanillaUntilRestart`).
- **Source:** `docs/reviews/rca-faction-ui-2026-10-01.md`, Codex F2.

### A postfix's result has every caller of the patched method as a consumer, and the one that ignores a bad value is not the one that crashes (2026-10-02)
The Custom Battle troop postfix was narrowed to return only a troop vanilla's slot list can show, reasoned from `ArmyCompositionItemVM.GetDefaultCharacters`, which ignores a troop outside the list. The patched `GetDefaultTroopOfFormationForFaction` has a second caller, `CustomBattleHelper.PopulateListsWithDefaults`, which spawns the result unchecked for an empty slot at Start. A slot is empty exactly when nothing passes the check the filter copied, so for two cultures with no soldiers of their own the narrowing returned null in the only case where it mattered, and Start would have thrown.
- **Why missed:** the filter was designed against the consumer that motivated it; the second caller sat in the same decompiled file and was never asked what it does with null.
- **Prevent:** before changing what a postfix returns, list every caller of the patched method with what it does on each value you now return (null included), and write the narrowing as a function of the caller's state when they differ (here `vanillaHasPick`). One test per caller shape.
- **Source:** `docs/reviews/rca-custom-battle-bannerless-factions-2026-10-02.md` part B (convergence pass).

### Name every patch target a shield or gate skips, and list every per-frame target before claiming a frame is free of a cost (2026-10-02)
Plan 028 put `Mission.OnTick`, `Mission.OnPreTick` and `Mission.TickAgentsAndTeamsImp` on PatchShield's
`ExcludedTargetMethods` for every player. PatchShield recorded the skip as one more `skipped` count, so no log said a
patch on those methods ran unshielded. The docs then claimed no shield finalizer ran inside a frame, while
`Mission.Tick` (Patch37), `MissionState.TickMissionAux` (Patch91) and `MissionState.OnTick` (Patch43) still carried one
per frame, and that any throwing patch lost its rescue, while PatchShield only ever swallowed the missing-API trinity.
The first correction then overstated the remaining cover: a throw from `Mission.OnTick` is swallowed one frame up only
from a process's first game start since 2026-11-13 (#1176; from the second before, when pass 2 shielded Patch91's `TickMissionAux`), and that rescue strips
Patch91's own prefix; before #1176, in a process's first game it reached Patch37's crash-report finalizer on `Module.OnApplicationTick`.
The second convergence round found that still too narrow: the throw unwinds the whole application tick (every module's
`OnApplicationTick`, `JobManager.OnTick` and the game handlers are skipped that frame), and a postfix that throws after
`Mission.OnTick` has ended the mission stops `MissionState.OnTick` from popping it every frame, so the battle never closes.
- **Why missed:** the skip lives in `PatchShield.cs`, outside the diff, and the claim was written from the three methods
  the plan touched; the comment tied all three entries to the profiler, though two serve Patch35 and Patch91.
- **Prevent:** a skip list writes one log line per skipped target, once, naming it, its owners and what is given up
  (`PatchShieldPolicy.FormatHotMethodSkip`). Before writing "no X runs inside a frame", list every per-frame target that
  carries X (the frame's whole call chain, not the methods you patch). A list entry's comment names every consumer.
  Before claiming a caller's shield still covers a skipped method, check when that shield is attached (which
  PatchShield pass, first or second game start), not only that it exists. When a change removes or narrows a catch,
  follow the exception to its next catch and read each unwound caller's code after the call: list what one throw
  skips, including transitions that run only after a call returns (a state pop, a completion flag, a save).
- **Later change (2026-10-03, maintainer decision D13):** `Mission.OnTick` and `Mission.OnPreTick` came off
  `ExcludedTargetMethods`; only `Mission.TickAgentsAndTeamsImp` stays, so that a swallow at the agent tick cannot skip
  `tickCompleted = true`. Plan 034 takes the per-call lookup off the shield's no-exception path, and left unshielded a
  foreign patch's missing-API throw on `Mission.OnTick` unwound the application tick in a process's first game until 2026-11-13 (#1176). The cost
  is that a strip on `Mission.OnTick` is not culprit-only and takes TAOM's own Patch35 and Patch97 with it (FOLLOW-UP L1
  in the review record; plan 030 later removed Patch35's postfix and plan 041 added Patch98's prefix, so it is Patch97
  and Patch98 now). The per-frame trigger in the two Prevent lines of the 2026-09-26 and 2026-09-28 lessons is
  narrowed to match. TAOM patched `Mission.OnPreTick` only through Patch97 then; plan 041's Patch98 patches it for every
  player by default, and any patch on it attaches the shield.
- **A hazard no exclusion fixes (Codex review, 2026-10-03; older than the profiler):** `Mission.OnTick` clears
  `tickCompleted` (`Mission.cs:3756`) before its `OnMissionTick` loop and only `TickAgentsAndTeamsImp` sets it again
  (`:3629`). An exception that escapes between the two and is swallowed above it, by PatchShield's finalizer on
  `Mission.OnTick` or by Patch37's crash capture on `Module.OnApplicationTick`, leaves the next `WaitTickCompletion`
  spinning forever, whether `Mission.OnTick` is shielded or not. The `TickAgentsAndTeamsImp` exclusion does not change
  that for the inline call (fast-forward), which reaches `Mission.OnTick`; the texts that called it "a fix for the
  hang" said more than it does. The PatchShield follow-up plan takes it, and takes a second hazard of the same kind: a
  swallowed foreign prefix throw on `Mission.OnPreTick` skips the whole body, whose first call is `WaitTickCompletion`,
  so that frame's `OnTick` can run while the previous agent tick still runs (consequence UNVERIFIED; trunk shields a
  foreign patch on it the same way). **Prevent:** before claiming a shield, or its
  absence, keeps a flow alive, list the completion flag the flow depends on and every write to it, then place each throw
  position (before the clear, between the clear and the launch, after the launch) against them.
- **Source:** `docs/reviews/rca-mission-tick-profiler-2026-10-02.md` rows R2 and R3; convergence rounds 1 and 2 in
  `docs/reviews/deep-review-028-mission-tick-profiler-2026-10-02.md`.

### An install flag is a startup fact: read the health of patches that can change where they are used (2026-10-03)
Plan 028's tick profiler set `Installed` once at game start (the category applied and both `Mission.OnTick` calls swapped)
and every mission gated on it. Harmony patches change after that. Another mod's transpiler that runs earlier can take an
anchor, after which Patch97's rewrite finds none, returns its input and lowers `OnTickSites` while its warning says no
mission is measured; PatchShield strips every unprotected owner's patches on a method it rescues, TAOM's own included;
the strip removes Patch97's transpiler, so nothing rewrites `OnTickSites` afterwards and even the counter stays stale.
The profiler kept measuring: behaviour time vanished into `otherMs`,
and a stripped frame-boundary prefix left empty windows. The first fix (RCA R7) printed the live counts in the mission
header, which only reports.
- **Why missed:** `Installed` was reviewed as the right gate for a once-per-process install, and the transpiler's own
  warning was read as the safety net. Neither is checked where the data is produced, and the tests covered the install
  decision and the status lines, not an install followed by a change.
- **Prevent:** a gate on patches that can change is evaluated where it is used: at each mission start, from
  `Harmony.GetPatchInfo` for the patch methods the feature needs plus the transpiler's own site counts, and on every tick
  for what costs nothing to read (the site count). Price a read before putting it on a cadence: `GetPatchInfo`
  deserializes on every call and each `Patch.PatchMethod` resolves by scanning the loaded assemblies, so patch info
  stays at the mission start, off the clock of the measurement. A loss is one aggregated reason line and a stop, never
  a counter left to be read. Test it as install, then change: a zero-site rewrite, then each required patch removed by
  the call PatchShield makes (`Unpatch` by type, and by method for a finalizer).
- **Source:** `docs/reviews/deep-review-028-mission-tick-profiler-2026-10-02.md`, fix pass 3 (Codex finding 2);
  `HookHealth`, `MissionTickProfilerHealth`, `HookHealthTests`.

### Follow an escaping exception through every return branch of each finalizer at its next catch, as a per-target table (repeat, 2026-10-02)
Plan 039 put five campaign-map methods on PatchShield's `ExcludedTargetMethods` and wrote the trade-off the maintainer
decides from. It followed an escaping MissingMethod exception to Patch37's crash-capture finalizer on
`Module.OnApplicationTick` and stopped there, calling the order of the two finalizers on that method UNVERIFIED. Patch37
(priority 800) runs before PatchShield's finalizer (no attribute, filed as 400; Harmony 2.4.2 runs finalizers highest
priority first against one shared exception slot), and it hands the exception back when crash capture is off, on
re-entry or with its service unresolved; PatchShield's finalizer there then swallows it and strips the outer method's
non-protected patches, TAOM's own included, never the culprit. The text also listed the unwound calls by name without
reading them: the skipped `MapScreen.OnPostFrameTick` is what starts the party AI task. It also repeated plan 028's
"no finalizer runs inside the measured phases", though Harmony emits finalizers after postfixes, so a finalizer always
runs in the bracket that encloses its method.
- **Why missed:** the 2026-10-02 rule above ("follow the exception to its next catch and read each unwound caller")
  existed as prose; the executor of the next plan, a day later, produced none of the evidence it asks for.
- **Prevent:** any change that adds or removes a shield, catch or finalizer carries a per-target table in its feature
  doc: target, from which PatchShield pass it is shielded today, what a swallow does there, what an escape skips per
  throw position (before and after the method's first state change), the next catcher, and that catcher's finalizers
  in Harmony order (priority, then registration) with what each returns on every branch. Read the priority from the
  attribute and the order from `PatchInfoSerialization.PriorityComparer`, never mark it UNVERIFIED when the Harmony
  DLL is on disk. For each skipped call, read its body for what it starts or completes (a task, a pop, a save).
- **Source:** `docs/reviews/rca-campaign-map-frame-profiler-2026-10-02.md` rows R1, R2 and R4.
- **Update (2026-10-03):** the maintainer chose option B (decision D13): `MapState.OnTick`, `Campaign.RealTick` and
  `MapScreen.OnFrameTick` stay shielded and only `Campaign.Tick` and `CampaignEvents.Tick` are excluded. The first
  paragraph describes the first build (option A); the per-target table this lesson asks for is now in
  `docs/features/map-perf-profiler.md`.
- **Update (2026-10-03, review follow-up):** the D13 text called the `Mission.TickAgentsAndTeamsImp` exclusion "a fix"
  for the freeze that a swallowed throw leaves (`tickCompleted` never set). It holds for the asynchronous agent tick
  only. In fast-forward `MissionState` passes `asyncAITick: false`, `Mission.OnTick` runs the agent tick inline, and the
  exception lands in `Mission.OnTick`, where PatchShield's finalizer (a missing-API exception, from a process's first
  game start since 2026-11-13, #1176; the second before) or, above it, Patch37's crash capture on `Module.OnApplicationTick` (any exception, while capture is on)
  or, for what Patch37 hands back, PatchShield's own finalizer there (a missing-API exception, from the first game
  start) swallows it: flag still false, same freeze. A claim that an exclusion prevents a hang follows the throw from
  every path that can run the method (asynchronous, inline) to its next catch, and says which path it covers.
- **Update (2026-10-03, convergence round):** that follow-up named the shield as the only swallower of the
  `tickCompleted` hazard and sent it to a PatchShield plan. Patch37's finalizer on `Module.OnApplicationTick` swallows
  any exception while crash capture is on (the default), and no vanilla frame between `Mission.OnTick` and it catches,
  so an ordinary exception after `Mission.cs:3756` freezes the next frame in any game, and a missing-API throw in a
  process's first game does too. With capture off, on re-entry or with the service unresolved or throwing, Patch37
  hands the exception back and PatchShield's own finalizer on that method, attached by the first game start's pass 2,
  swallows a missing-API throw (the residual review of 2026-10-04 found this third catcher missing from the first
  rewrite). A plan built on PatchShield's culprit-only strip changes neither path; a completion-aware recovery on
  `Mission.OnTick` does, and its tests carry a crash-capture-off case. Name every catcher between the throw and the
  engine, the default-on crash capture included, and follow each one's hand-back branches to the next finalizer on the
  same method, before sizing the follow-up.
- **Update (2026-11-29):** the completion-aware recovery is Patch91b ([mission-tick-guard.md](../../features/mission-tick-guard.md)), ported from the 1.4.x line and re-verified on v1.5.7. It runs as a `Priority.First` finalizer so it sees the exception before PatchShield's, tells "launched" from "not launched" with a finalizer on `TickAgentsAndTeamsAsync`, and arms only when both patches and the field are verified at game start.

### A hook verified once at install can be stripped later by PatchShield: look again where each measurement starts (2026-10-03)
Plan 039's installer checked at the first game start that all six Patch101 targets carried a profiler patch, then trusted
that for the process. PatchShield strips by owner: after a swallowed MissingMethod, MissingField or TypeLoad throw on a
shielded method it unpatches every non-protected owner's prefixes, postfixes and transpilers on that method, and
`com.taom.mod` is not protected, so Patch101's pair on `Campaign.RealTick`, `MapScreen.OnFrameTick` or `MapState.OnTick`
goes with the rest and nothing reinstalls it. The profiler kept writing windows whose `realTickMs` read 0.00 and looked
measured (Codex adversarial review, 2026-10-03). The first docs called that "silently ends that measurement" and
accepted it as a cost of option B.
- **Why missed:** the install check answered "did the apply work", and the shield's strip was analysed for what it does
  to the swallowed method's callers, not to the profiler's own patches sharing that method. Accepting a silent end of
  the measurement skipped the cheaper question of whether the profiler could notice it.
- **Prevent:** a diagnostic whose patches share a method with a shield re-runs its installed check at its natural
  cadence (a session start, a window start, a session end; never per call or per frame) and on a loss stops behind one
  aggregated warning that names every lost hook, keeping what it already measured (D6). It never reinstalls what the
  shield removed. List which of its hooks the shield can reach (the declaring assembly decides: TAOM's own methods are
  never shielded) and which hook carries the check: a strip of the hook that runs the check cannot be reported by it, so
  say so, and let the end of the run, which a TAOM method drives, look once more before it writes its summary. Say where
  each look's cost lands: one at a window or session start runs after the boundary's stamp, so its time and allocation
  fall in the next frame (`otherMs`, `maxFrameMs`, `allocKB`), and the feature doc names it beside the line write. A
  patch-info read is a `BinaryFormatter` deserialization plus a scan of the loaded modules for each patch inspected, and
  stays UNVERIFIED until timed; plan 028 ran its check at a mission start, off its measurement's clock, for that reason.
- **Update (2026-10-03, convergence round):** the first fix looked at each start and not before the summary the session
  ends with, so a strip after the last window start put frames with a zero phase into that summary unflagged, and a
  strip on `MapState.OnTick` left the other hooks measuring with nothing in the output to say so. A measuring session's
  end (`SubModule.OnGameEnd`, or a new campaign) now looks first, and a lost hook turns the summary into
  `reason=hooksLost`.
- **Source:** `docs/reviews/deep-review-039-campaign-map-frame-profiler-2026-10-02.md` (review follow-up);
  `MapSessionHooks.LostHooks`, `MapFrameProfilerHooksTests.Step_HooksLostAtWindowStart_WritesTheWindowThenOneWarningThenTheSummaryAndStops`,
  `MapFrameProfilerHooksTests.EndSession_HooksLostSinceTheLastLook_WarnsForThatSessionAndWritesTheSummaryAsHooksLost`,
  `MapFrameProfilerInstallerTests.IsPatchedByThisProfiler_AfterThePatchShieldStripCalls_False`.

### "No shield finalizer inside the bracket" covers the bracketed methods only: list the shielded methods they call (2026-10-02)
A recurrence of the plan 028 rule above. Plan 041 put `Mission.WaitTickCompletion`, `Mission.SpawnAgent` and
`ManagedScriptHolder.TickComponents` on `ExcludedTargetMethods` and wrote that no shield finalizer sits inside the
measurement. `SpawnAgent` calls `BuildAgent`, which calls `Agent.EquipItemsFromSpawnEquipment`, patched by Patch43 (and
by Patch23 until plan 030 removed that prefix) and still shielded, so a shield finalizer runs inside every spawn
bracket.
- **Why missed:** the claim was written from the five bracketed methods, as plan 028's was from its three.
- **Prevent:** before writing that a cost is absent from a bracket, list the patched methods the bracketed method calls
  (the decompile's call graph, one level per patched callee) and state the claim for the bracketed methods only.
- **Source:** `docs/reviews/rca-profiler-extensions-and-hitch-probe-2026-10-02.md` row R12; the plan 028 lesson above.

### A shield exclusion kept for an unmeasured cost loses the rescue for nothing, and a bracket must survive its prefix being stripped (2026-10-03)
Plans 028 and 041 put `Mission.OnTick`, `Mission.OnPreTick` and `Mission.SpawnAgent` on PatchShield's
`ExcludedTargetMethods` under the per-agent house rule of the 2026-09-26 and 2026-09-28 lessons, on a per-call price that
plan 034 found was never measured (#331's whole stall divided by an estimated call count). Plan 034 removed the
`__originalMethod` binding and found the shield's finalizer cheap without it (the figures are in `PatchShieldPolicy`'s `ExcludedTargetNamespacePrefixes` comment),
and maintainer decision D13 (2026-10-03) took the three entries off. What the exclusion had given up was the rescue from a broken patch on those methods. The rescue classifies by
exception type only, so it also swallows a mission behaviour's missing-API exception, and it strips every unprotected
owner's patches on the method, TAOM's own included. The entries that stay (`TickAgentsAndTeamsImp`,
`WaitTickCompletion`) are there because a swallow would skip a body the frame needs, but they stop a swallow only at
their own method: both callers are shielded, so the exception is swallowed one level up, and the `tickCompleted` hang is
not prevented by shielding `Mission.OnTick` (the feature doc says so; the remedy belongs to the PatchShield follow-up
plan). `TickComponents` stays as built.
Shielding the methods again exposed a second gap: the rescue strips the prefixes, postfixes and transpilers of every
unprotected owner on the method, and TAOM's `com.taom.mod` is unprotected (FOLLOW-UP L1), so Patch98's prefix can go
while its finalizer, which the rescue never strips, stays. The first guard counted prefixes in per thread and let a
finalizer that found no count warn once. Its review found that it answered "is some prefix outstanding on this thread",
not "did this call's prefix run": a nested call that lost its prefix consumed the outer call's count and closed the
outer bracket early, because the rescue strips from inside the call that threw while the outer call keeps running its
old replacement, and Harmony's rerun of every finalizer after a later one throws read as a missing prefix. Each call now
carries its own state in Harmony's `__state` (one local per call, started at 0), and the lone finalizers are counted and
reported at each mission's end, not only warned about once.
- **Why missed:** a cost figure that was a derived average was carried into per-frame targets as if measured, and the
  deep review of plan 028 named the exclusion "a cost for the maintainer to weigh" without a number to weigh it with. A
  prefix and finalizer pair was reviewed as a pair, not as a finalizer that can run alone; and the guard was tested with
  hand-called enters and exits and a strip between top-level calls, never a strip inside a running outer call or a
  finalizer rerun, which only real Harmony produces.
- **Prevent:** write the call rate beside any `ExcludedTargetMethods` entry kept for cost and point to the one
  statement of the shield's per-call cost (`PatchShieldPolicy`'s `ExcludedTargetNamespacePrefixes` comment) instead of
  restating it: a copied figure drifts, and goes stale when the change it depends on merges. Say what a swallow would
  break beside any entry kept for correctness, including the callers that stay shielded. Pair a prefix with its finalizer through Harmony's
  `__state` (one local per call, default 0, set by the prefix before any code that can throw or return early, closed by the finalizer), never a
  count, a depth or a thread-keyed flag, and test the guard through real Harmony: the prefix stripped inside an outer call
  and a later finalizer that throws. PatchShield strips prefixes and never finalizers. This lesson replaced the
  per-frame half of the 2026-09-26 and 2026-09-28 Prevent lines; which per-frame and per-spawn targets stay shielded is
  now the 2026-09-26 Prevent's rule, and the per-unit and worker-thread per-agent entries stay until they are
  re-measured.
- **Source:** maintainer decision D13 (2026-10-03); `plans/034-patchshield-per-call-cost.md`;
  `docs/reviews/deep-review-028-mission-tick-profiler-2026-10-02.md` ("A cost for the maintainer to weigh");
  `HitchProbeHooksTests.StrippedPrefix_FinalizerRunsAlone_WarnsOnceAndRecordsNothing`;
  `HitchProbePrefixGuardTests` and the fix pass in `docs/reviews/deep-review-041-profiler-extensions-and-hitch-probe-2026-10-02.md`.
- **Recurrence (2026-10-08):** Patch103's canary kept "this call's prefix ran" in a process-wide flag, five days after
  this lesson; a finalizer rerun would have faked a lost guard and spent its once-per-process warning. It now uses
  `__state`, tested through real Harmony, and the rule is one line in `.claude/rules/harmony-patches.md`, which loads
  with every patch file (`docs/reviews/rca-yotthani-adoption-2026-10-08.md` finding 21).

### A new patch on an engine method also gets PatchShield's finalizer: describe the target's whole finalizer set (2026-10-02)
Patch99's comment, feature doc and registry row said its `void` finalizer keeps Harmony on `rethrow`. PatchShield's
second pass (at the first game init) gives every patched method declared outside TAOM, and not on its exclusion lists,
a value-returning finalizer, so `CreateMergedXmlFile` ends in `throw` from then on; only `RethrowStackPreserver` keeps
the engine's trace. The same finalizer swallows the missing-API trinity into a null result, which a method that was
never patched before did not do.
- **Why missed:** the 2026-09-22 Prevent line above ("a finalizer that only observes should be void, which leaves
  Harmony on rethrow") reads as unconditional, and nobody asked which other finalizers the new patch would bring onto
  the target.
- **Prevent:** when a patch targets an engine method that had no patch before, write down the target's full finalizer
  list after PatchShield's pass 2 (`PatchShieldPolicy` exclusions decide it) and word any rethrow or swallow claim for
  that list, not for TAOM's own finalizer alone.
- **Source:** `docs/reviews/rca-xml-merge-load-time-2026-10-02.md` finding 5.
- **Repeat (#1429, 2026-11-17):** Patch160 patched `SandBoxGameManager.DoLoadingForGameManager`, whose first line sets
  `nextStep = None`, a value the caller reads from step 5 as "loading finished". A shield swallow there would have
  returned that sentinel and opened a half-loaded campaign. When the target pre-sets an out parameter or a return
  value before its work, a swallow returns that early value: put the target on `ExcludedTargetMethods` with a test
  that walks it, or show that the early value is safe. Source: `docs/reviews/rca-engine-bug-guards-2026-11-17.md` finding 1.

### A per-call cost needs a per-call measurement; an incident's average is not one (2026-10)
From #331's round-2 fix (July 2026) until plan 034, PatchShield's comments, two lessons and three docs priced binding `__originalMethod` at about fifty microseconds per call. That figure was #331's 104 to 109 s tournament-exit stall divided by an estimated call count, on a workload that also ran 8,276 gen0 collections. A benchmark on .NET Framework 4.8.1 with Harmony 2.4.2 (plan 034) measured the binding at about 63 ns per call over a finalizer that takes only `__exception`, 1,145 ns with 8 threads contending, and 241 bytes per call (5,355 gen0 collections over 140 million calls). At the isolated single-threaded cost two million calls take about 0.13 s, so the stall's size came from something the average hid; the allocation is the likelier multiplier, unmeasured in game. PatchShield's finalizers now take only `__exception` and find the shielded method from the stack after a throw (`PatchShield.ResolveShieldedOriginal`). A stand-in finalizer of that shape added about 3.5 ns per call in the Debug benchmark (5.4 against 1.9 ns for a postfix-only patched method; 0.6 ns optimized); the shipped finalizers were not benchmarked themselves.
- **Why missed:** the number came from the RCA that found the mechanism, and every later document copied it as a per-call constant.
- **Prevent:** a cost figure that justifies a design choice says how it was measured. A Harmony patch that needs the original method only on a rare path finds it there with `Harmony.GetOriginalMethodFromStackframe`, judging only the frame that called the patch method and never climbing to an outer one, instead of binding `__originalMethod` for every call. Measure contended as well as single-threaded: the reflection lookup cost 18 times more with 8 threads calling at once.
- **Source:** plan 034 (benchmark in its commit body); `PatchShieldFinalizerTests`.

### A lookup that derives the original method from the stack must skip a patched patch method and let Harmony judge frames with no method (2026-10-02)
Plan 034 replaced PatchShield's injected `__originalMethod` with `PatchShield.ResolveShieldedOriginal`, which skips the finalizer's frames by declaring type and maps the next frame through `Harmony.GetOriginalMethodFromStackframe`. Two cases the injected value never got wrong slipped through. When another owner Harmony-patches the finalizer, its body runs in a dynamic method with no declaring type that Harmony maps back to the finalizer, so the lookup named PatchShield's own finalizer as the shielded method, and the swallow path would have stripped that owner's patch from PatchShield while leaving the real offender patched (proven by a test that failed on the reviewed code). And the lookup stopped on a frame whose `GetMethod()` is null before asking Harmony, whose `GetStackFrameMethod` maps exactly such frames by address on Mono.
- **Why missed:** the frames above the finalizer were enumerated (outer shielded methods, recursion, inlining, unknown dynamic methods), but not the finalizer itself being patched; and the Harmony call was read as a map lookup on `frame.GetMethod()`, not through to its Mono branch.
- **Prevent:** when a change derives from runtime state a value Harmony used to inject, list the ways the runtime state differs from the injection: the patch method detoured by another owner, frames reported without a method, a replacement from another Harmony copy, an unmapped window. Skip any frame whose Harmony original is the patch method's own type, and hand every frame to Harmony rather than pre-filtering it.
- **Source:** `docs/reviews/rca-patchshield-per-call-cost-2026-10-02.md` rows 1 and 2.

### Quote a per-call cost for the build players run: TAOM ships Debug (2026-10-02)
Plan 034's benchmark gave a stand-in for PatchShield's new finalizer 1.3 ns for the whole patched call, and ten comments and docs repeated it as the finalizer's cost. The benchmark was a Release build; the deployed TAOM.Dependencies.dll has the JIT optimizer disabled (`build.ps1` defaults to Debug, on purpose). The same harness built Debug measured 5.37 ns, against 1.85 ns for a postfix-only patched method; the 63 ns saving held either way.
- **Why missed:** the benchmark's header printed "JIT optimizer disabled: False" and every reader took it as the cost, without asking which configuration ships.
- **Prevent:** a benchmark quoted for TAOM.Dependencies or Main runs in the shipped configuration, or quotes both and says which is which. Check the deployed DLL's `DebuggableAttribute.IsJITOptimizerDisabled` when in doubt.
- **Source:** `docs/reviews/rca-patchshield-per-call-cost-2026-10-02.md` row 3.

### A helper type a patch needs lives in its own file; a comment pinning where code must sit to satisfy a source scan is the tell (plan 031, 2026-10-02)
Plan 031 keyed the English override table by a string slice and nested the slice struct and its FNV-1a comparer inside `MBTextManager_GetLocalizedText_Patch`. The plan review then found that `CoopVetoClassificationTests` names a bool prefix's owner after the last class declared above it, so a nested class above `Prefix` would take it over, and fixed that by keeping both types below `Prefix` with a comment saying so. The hash and equality were an algorithm in an entry point (ADR-002), and the comment was a rule nobody could see from the type.
- **Why missed:** the scan collision was solved where it surfaced (placement) instead of asking why a patch file held a second class at all.
- **Prevent:** give a key type, comparer or other helper a patch needs its own file beside the feature (`Main/Features/LocalizationOverride/IdSlice.cs`) with its own tests; prefer one `IEquatable<T>` struct over a struct plus a comparer class. When a source-scan gate forces where code must sit, move the code out rather than documenting the position.
- **Source:** `docs/reviews/rca-settings-reads-off-hot-paths-2026-10-02.md` C1.

### A patch's fallback log is a sample plus a count, owned by a service that resets per mission (2026-10-02)
Patch30's catch, added to satisfy the D6 logging rule, logged its first throw through a `static int` latch commented "once per session" and dropped every later throw. The latch never re-armed, so it was once per process: a different fault in the next battle wrote nothing, and the log could not tell one failed unit from every unit for the rest of the session.
- **Why missed:** the line was written as logging, not as state, so the static-latch lesson in `lessons/state-lifecycle-save.md` (four earlier recurrences) was not read; the sample alone was taken to meet "aggregate or sample, never drop".
- **Prevent:** a catch on a hot or worker-thread patch hands the exception to its service (`FormationLayoutService.NoteFallback`): count every throw with `Interlocked.Increment` on the exception path only, log the first per mission in full, write the count at mission end and re-arm there. Pin both lines literally, and pin that the prefix calls the service with an IL presence check (`Prefix_ReportsAThrowToTheService`). A presence check does not show that the call sits in the catch, so verify that in game, or assert that the call's IL offset falls inside a `MethodBody.ExceptionHandlingClauses` handler range (`IlCallScanner` returns no offsets, so that needs a scanner that does).
- **Source:** `docs/reviews/rca-worker-thread-formation-patch-2026-10-02.md` finding 1.

### A patch's class doc states its claim and points to the registry; it never copies the caller list (2026-10-05)
Patch69's class doc and its registry entry each carried their own list of the target's callers. They drifted to
different wrong counts (four and three; there are six), and a rewrite that copied the corrected list back into the
comment was incomplete again within the hour.
- **Why missed:** a long class summary looked like the place to record the patch's reasoning, though
  `harmony-patches.md` makes the registry entry that place and requires reading it before editing the patch.
- **Prevent:** keep the class doc to the claim a reader needs at the call site and one pointer to the registry
  section; the caller list, history and accepted consequences live only in the registry. Quote engine text only with
  its `{=key}`.
- **Source:** `docs/reviews/rca-patch69-comment-2026-10-05.md` findings 1 and 2.

### When one patch compensates for another's effect, apply the compensator first and gate the other on it
- **Why missed:** the Siege Forces design treated its two prefixes as one unit. `PatchCategoryIndex` applies a category's classes in assembly order, and a class that throws stops the category while earlier classes stay patched, so the picker (declared first) could be live with the spawn-total fit absent, which stalls deployment.
- **Prevent:** declare the compensating patch class first and pin the order in a wiring test against `PatchCategoryIndex`'s own enumeration; before the dependent patch acts, confirm the compensator is attached (`Harmony.GetPatchInfo` owner check through the adapter) and refuse the behaviour if it is not.
- **Source:** `docs/reviews/rca-siege-forces-2026-10-05.md` F1.

### An invariant lives in the feature's pure rule, never only in a prefix that falls through to vanilla (#742, 2026-10-06)
- **Why missed:** creature bandits are enemies at all times, but the only thing enforcing it was `Patch93_CreatureBanditSpawn` declining the player's side, and a declined troop falls through to the vanilla `SpawnTroop`. `taom.spawn_troops <creature> <n> ally` named the side itself, so the creature landed on the player's team as a husk on its mount.
- **Prevent:** state the invariant as a pure rule in the owning feature (`CreatureBanditRules.SpawnsOnPlayerSide`) and audit every path that can name the state, console commands included, so each asks the rule before it acts. A prefix that declines and falls through enforces nothing for the case it declines.
- **Source:** `docs/reviews/rca-refuge-crews-creature-allies-2026-10-06.md` (#742, "An invariant lived in a fall-through prefix").

### A Harmony patch method never lives on a closed generic type or in a `DynamicMethod` (yotthani, 2026-10-04)
yotthani's PerfProbe gave each timing probe its own closed generic class (`Slot<T>`, the type argument spelling the probe id). Harmony 2.4.2 records a patch method as module plus metadata token and re-resolves it whenever another patch lands on the same target; the token carries no type arguments, so it came back as the open generic type's method, and every later patch on a probed method threw `InvalidProgramException` in `PatchFunctions.UpdateWrapper`. In game three of yotthani's patches switched themselves off for the session (each logged only as "OFF after error: InvalidProgramException" in yotthani's own log), the map measurement never started, and yotthani's watchdog ended the game after 12.5 minutes.
- **Why missed:** the bench test put one patch on each target, so the re-resolution that a second patch triggers never ran.
- **Prevent:** declare patch methods on ordinary non-generic types (a generated class per probe works; a closed generic or a `DynamicMethod` does not), and test a patch together with a foreign patch on the same target, in both orders. Rule text: [submodule-lifecycle-and-harmony.md](../../reference/engine/submodule-lifecycle-and-harmony.md) "Harmony mechanics".
- **Source:** yotthani, MithrilForge `docs/engine/perf.md`, PerfProbe section of 2026-10-04 (in game on v1.5.3, Harmony 2.4.2; v1.5.4: not re-checked).

### A guard that turns a throw into survival keeps the code after the throw that cannot be skipped (2026-10-08)
- **Why missed:** Patch103 wraps every submodule's `OnMissionBehaviorInitialize`, TAOM's own included. A throw in
  TAOM's registrations used to loop the load; survived, it skipped the BattleLoad loading window's only closer,
  registered near the end, so the window stayed open for the battle and the stall watchdog would bundle a running
  battle. The design took "TAOM's behaviours guard themselves" (#699) as given and never asked what the cut-short
  method still had to do.
- **Prevent:** when a change makes a throw survivable, list what the code after each wrapped call is responsible for
  (closers, counters, registrations) and put the part that cannot be skipped in a `finally` around all of that work;
  pin it with a source test. Moving it ahead of the registrations was the first fix here, and it fell short twice: a
  throw in the work before it still skipped it (Codex), and the move reversed its tick order (a convergence lens).
- **Source:** `docs/reviews/rca-yotthani-adoption-2026-10-08.md` finding 20.

### An install line claims only what was checked (2026-10-08)
- **Why missed:** `ModuleRunner.RunPhase` calls a module's `OnPhase` whether or not its patch category applied, and
  Patch103's and Patch104's ON lines were written there; Patch103's swap count is set by its transpiler, which runs
  before Harmony can still fail and register nothing.
- **Prevent:** derive an ON line from the applied state: `Harmony.GetPatchInfo` lists the patch (the
  `MapFrameProfilerInstaller` precedent), or a `[HarmonyCleanup]` method resets a transpiler's count when the apply
  fails.
- **Source:** `docs/reviews/rca-yotthani-adoption-2026-10-08.md` finding 22.
- **Recurrence (2026-10-15):** once the camera bracket became its own category, the hitch probe's install line still
  named `MissionScreen.UpdateCamera` when that category failed, and `cameraMs=0.00` read as zero camera time. The line
  now leaves the camera target out when its category did not apply, and `CameraNotInstalledLine` reports the gap
  (`docs/reviews/rca-yotthani-review-2026-10-15.md` finding 2).
- **Second instance (2026-10-15, the second review):** "applied" is not "patched" either. `PatchCategoryIndex` skips a
  class whose attributes cannot be read (a `typeof` the engine no longer has), and a category left with no class
  applies nothing and returns true, so the line still named the camera. Before an ON line trusts a category's
  result, check whether the category can be empty (same RCA, second review S7; documented, since the skip writes its
  own ERROR into the startup notice).

### A patch category fails as one unit: read what its caller turns off before you add a class (2026-10-15)
- **Why missed:** the camera bracket went in as the last class of `Patch98_HitchProbe`, on the reasoning that Harmony
  keeps the classes it already patched. That is true, but `PatchCategoryIndex.Apply` throws at the first class that
  fails, `SubModule.TryPatchCategory` returns false, and `HitchProbeInstaller` reads false as "no probe": it switches
  off the probe and the full tick profiler for the session. The design traced Harmony, not the installer's flags.
- **Prevent:** before you add a class to an existing category, read what the category's caller does with a failed
  apply. An optional target that must not take the category down goes in a category of its own, applied after the one
  it extends, with its own status line. The same check applies to a guard in a tool: list what it protects before it
  ships (the same review's `perf_runs.py compare` refusal protected no metric that `compare` prints).
- **Source:** `docs/reviews/rca-yotthani-review-2026-10-15.md` findings 1 and 3.

### A check over a cached engine field sees only the writers that update the cache (2026-10-17)
- **Why missed:** the main-roster loss watchdog compared `TroopRoster.TotalRegulars` to catch the writes that bypass
  `AddToCountsAtIndex`. `TotalRegulars` reads `_totalRegulars`, which only `AddToCountsAtIndex` and the load-time
  recompute write; `SetElementNumber` changes the slot and leaves the cache alone. The plan listed the bypassing
  METHODS and never listed the writers of the FIELD it compared.
- **Prevent:** before a diagnostic or gate claims to detect a write through a derived or cached value, list every
  writer of the backing field (`stfld` in the installed IL, or a grep of the decompile for the field name) and check
  that each one the claim covers updates it. Prefer patching the bypassing method itself.
- **Source:** `docs/reviews/rca-main-roster-loss-diag-2026-10-17.md` finding 1.

### An observe-only removal log on a live roster must expect rebuild in place (2026-10-17)
- **Why missed:** the diagnostic raised LARGE LOSS when one campaign hour removed 10 regulars. Vanilla's party screen
  binds the live main roster, and every Esc/Cancel runs `PartyScreenData.ResetUsing` (Clear, then re-add every row);
  `PartyScreenLogic.UpgradeTroop` removes before it adds. Each produced "every regular removed, heroes kept", the
  exact shape of the report, and campaign time is frozen on that screen, so the hourly latch could hide a real loss.
- **Prevent:** before judging "loss" at removal time, read what vanilla does to the same object when nothing is lost
  (screens that edit the live roster, upgrades, battles). Judge on the net change once it is known, or record facts
  with their caller and leave the judgement to the reader with a list of the benign sources. Never filter a vanilla
  rebuild by caller name: a rebuild from a stale snapshot is itself a candidate cause.
- **Source:** `docs/reviews/rca-main-roster-loss-diag-2026-10-17.md` finding 3.

### Caller-chain frames use `DeclaringType.FullName` (2026-10-17, second occurrence)
- **Why missed:** the roster-loss diagnostic formatted frames as `DeclaringType.Name + "." + Name`, which drops the
  namespace, so its `System.` filter never matched and the chain could not say whether TaleWorlds, TAOM or another mod
  made the call. Its test fed namespaced strings production never produces. The same defect is recorded in
  `SpawnOriginFormatter.cs` and the #372 changelog entry, but not in a lesson, so nothing loaded it.
- **Prevent:** format a frame as `DeclaringType?.FullName + "." + Name` (fall back to `Name` when the type is null, as
  for Harmony's replacement method), filter by namespace prefix, and feed tests the production shape.
- **Source:** `docs/reviews/rca-main-roster-loss-diag-2026-10-17.md` finding 6.

### Deleting a patch drops its engine-bump tracking: pin the vanilla logic you still copy (#886, 2026-10-18)
The castle recruitment postfix on `RecruitmentCampaignBehavior.HourlyTickParty` became an event listener. Its
`patch-targets.md` row went with it, and that row was how `engine_body_diff.py` diffed `HourlyTickParty` at a bump. The
new dispatcher still copies that method's guards, and its "no double recruit" claim depends on vanilla still skipping
castles there. The scan's slot count mirrors a private estimate that was never tracked at all.
- **Why missed:** the deletion was read as pure removal. Nobody listed what the snapshot row protected.
- **Prevent:** when you delete a patch or reflection site but keep code that copies or depends on the vanilla method,
  add an IL pin in `TAOM.Tests/Migration/` (`RequiresGameIL`, `BindingVerification`) that asserts the property you rely
  on: the call it must not make, the constant it must load, the delegate shape it must bind. Prove it can fail by
  flipping the assertion once.
- **Source:** `docs/reviews/rca-castle-recruitment-seam-2026-10-18.md` finding 2;
  `TAOM.Tests/Migration/CastleRecruitmentEngineMirrorTests.cs`.

### To show a different value for one engine call, save and restore around that call

Hidden Hosts phase 1 first masked a nameplate count by writing the mask into `PartyNameplateVM`'s
bind fields and leaving it there between frames. Vanilla rewrites those fields only when the number
behind them changes, so the mask had to be lifted by hand later, and the code detected vanilla's own
writes by comparing the field's text with the last mask. That state machine needed a sentinel no
vanilla value could equal (a one-digit "?" mask equalled vanilla's info-hidden "?"), left a mask on
screen when the hook threw, and kept running per plate per frame with the feature off. The engine had
one reader of those fields, `RefreshBinding`, so the mask only ever needed to exist during that call:
a prefix now saves the three values in Harmony's `__state`, lays the mask, and a `[HarmonyFinalizer]`
puts them back. Property setters that return early on an equal value keep it free of extra
notifications.
- **Why missed:** the plan reasoned from "vanilla will not rewrite the field" to "the hook must
  remember and restore", without asking how long the mask had to live. The save-and-restore shape
  already existed in Patch88 and Patch92.
- **Prevent:** before keeping TAOM state inside an engine object between calls, find every reader of
  that state (`taom-src`, grep the decompile). When one call reads it, lay the change in a prefix and
  undo it in a finalizer, so a fault, a toggle or a skipped original can never leave it behind. Pin
  the single-reader fact with an IL test (`HiddenHostsBindingTests`).
- **Source:** `docs/reviews/rca-hidden-hosts-2026-10-19.md` finding 6.

### A postfix on SPInventoryVM.AfterTransfer runs once per transfer command: gate on IsRefreshed (Telchar's Mark, 2026-10-19)
`InventoryLogic.AddTransferCommands` processes each command and raises `OnAfterTransfer` for it (v1.5.5
`InventoryLogic.cs:849-871`), so Take all over N stacks raises `AfterTransfer` N times and a sell-all to a town once per
unit. Every vanilla handler brackets its commands with `IsRefreshed = false ... RefreshInformationValues(); IsRefreshed =
true` (`SPInventoryVM.cs:3480-3484`, `:4751-4840` and the other handlers). Telchar's Mark's postfix rescored the whole
screen on each one.
- **Why missed:** the event was treated as once per player action.
- **Prevent:** count the callers of an engine event before doing per-call work in its postfix. For inventory work, put the
  per-action work on `RefreshInformationValues` and return from the `AfterTransfer` postfix while `IsRefreshed` is false.
- **Source:** `docs/reviews/rca-telchars-mark-2026-10-19.md` row 2.

### To fill what vanilla sets only for some cases, pre-set it in a prefix and let vanilla overwrite (#937, 2026-10-19)
The tavern maid's condition sets the `DRINK` and `FOOD` text variables for seven culture ids and returns true for
all, so TAOM-culture towns showed stale dishes. The first fix was a postfix that tested the culture against a copy
of vanilla's seven ids, with a rule class, rule tests and an IL test to keep the copy honest. Every one of vanilla's
branches sets both variables, so a void prefix that sets the TAOM defaults first gets overwritten for exactly
vanilla's ids and needs no list at all.
- **Why missed:** the plan read the method's culture checks and wrote their complement, without asking whether
  vanilla overwrites what a prefix sets.
- **Prevent:** before copying vanilla's case list into a postfix, check in the installed IL whether every case
  writes the value. If it does, pre-set the fallback in a prefix. A copied list drifts on the next engine update.
- **Source:** `docs/reviews/rca-culture-fallback-followups-2026-10-19.md` F1.

### A mixin whose target declares no OnFinalize stacks a hook on every view model's OnFinalize

UIExtenderEx 2.13.3 patches the target's own `OnFinalize` for its mixin teardown; when the target declares none,
it patches the base `ViewModel.OnFinalize` instead (`ViewModelWithMixinPatch`). Harmony keeps every such patch, so
each target of this kind adds one more hook that runs on every view model teardown in the game, builds a runtime
list and does a table lookup; a mixin that overrides `OnFinalize` then runs once more per stacked hook. TAOM has
three such targets (`MapInfoVM`, `EncyclopediaUnitVM`, `TownManagementReserveControlVM`), and since #1722 also
`MissionFormationMarkerTargetVM` and `SPGeneralKillNotificationVM`, both accepted knowingly (their summaries say why).
- **Why missed:** the hook is invisible in the mixin's code; it shows only in the UIExtenderEx decompile.
- **Prevent:** before adding a mixin, check whether its target declares `OnFinalize`; if not, prefer a target that
  does, or accept the stacked hook knowingly and keep mixin `OnFinalize` overrides empty or idempotent.
- **Source:** `docs/reviews/rca-reeves-ledger-2026-10-19.md` "Not applied".

### A patch doc's caller list and trigger come from the IL and the raising gate (#825, 2026-10-20)
The Crown Guard docs said its target had one caller and that the scene shows when "a player or lord" wins. The
installed IL has a second caller (a Story Mode scene) and the raising behaviour shows the scene only when the player
wins. The plan had read both facts; the docs kept a shorter version. The rule covers any doc that states how an engine
hook is called (a provider, a scene path, a model), not only a Harmony patch: Hall of Fire #826 said its provider ran
per tick, where the IL calls it once per conversation and again after the partner's equipment changes.
- **Why missed:** the docs were written from the plan's summary, not from the engine lines it cited.
- **Prevent:** before writing how an engine hook is called (a patch's "Callers and thread" line, a provider's or a
  model's call rate), list the call sites from the installed IL
  (`ilspycmd -il` or `taom-src`) and quote the condition that raises the caller; name an unreachable caller with the
  reason it is unreachable rather than leaving it out.
- **Source:** `docs/reviews/rca-crown-guard-2026-10-20.md` F2, F3; `docs/reviews/rca-hall-of-fire-2026-10-20.md` H2.

### Before a swallow becomes a rethrow, follow the exception to its next catcher and name the frame it leaves (co-op safety nets, 2026-10-21)
Batch A of #965 turned two co-op swallows into rethrows to make failures visible: SaveShield's `SpawnTroop` and
`SetMissionMode` targets, and Patch69 on `TournamentVM.OnTournamentEnd`. Both can run inside `OnMissionTick`, after
`Mission.OnTick` has set `tickCompleted = false` (v1.5.5 `Mission.cs:3749`). The next catcher was Patch37 on
`Module.OnApplicationTick`, which swallows, so the next frame's `WaitTickCompletion` (`:3594-3599`) would wait forever.
A cosmetic fault (a half-drawn winner panel, one missing agent) became a hang.
- **Why missed:** the `tickCompleted` hazard was already recorded above, but phrased for swallows and exclusions. The
  change was specified as "rethrow under co-op" and nobody traced where the rethrow would land.
- **Prevent:** before a finalizer or shield hands back an exception it used to swallow, list every frame between the
  throw and the next catcher, from the installed IL, and say what each one leaves half done. Inside a mission tick, a
  rethrow is never safer than a swallow.
- **Source:** [rca-coop-safety-nets-2026-10-21.md](../rca-coop-safety-nets-2026-10-21.md) finding 1.

### Patch the method that writes the value, not one of its callers (Banner Color Persistence, #973, 2026-10-23)
The inventory doll's clan colours lived in a postfix on `SPInventoryVM.UpdateCurrentCharacterIfPossible`, one of
five callers of `UpdateRightCharacter`, which reaches the private colour writer `UpdateCharacterArmorColor` (v1.5.5
`:4381`, `:4421-4433`). Opening the screen, the outfit toggle, Reset, and TAOM's own panel refresh (#917, #924) all
repainted the doll in the map faction's colours, so a vassal saw the kingdom's colours after nearly every refresh.
The same postfix also wrote clan colours over vanilla's fixed stealth colour after a character switch, because
the caller it hooked had no stealth check. Moving it onto `UpdateCharacterArmorColor` covers every caller and lets
the guard mirror vanilla's own branch.
- **Why missed:** the patch was written for the one trigger the author tested (a character switch); nobody listed
  the callers of the method that actually writes `ArmorColor1/2`. Two later TAOM features then added callers.
- **Prevent:** when a patch overrides a value the engine writes, find the writer first (grep the decompile for the
  assignment), list every caller of the writer, and patch the writer unless a caller needs different behaviour.
  Copy the writer's own branches (here, stealth) into the postfix guard.
- **Source:** issue #973; found by the Data flow review of #924.

### Pick a new patch number against every open worktree, not only trunk (#887, 2026-10-23)
#887 took Patch114 as "highest on trunk plus one". The uncommitted B08 worktree had already claimed Patch114 for
Messengers. `PatchCategoryNumberTests` passes on each branch alone and fails on whichever merges second. The batch notes
record the same clash for Patch105 and Patch106.
- **Why missed:** the check read trunk and the registry; parallel batch sessions write their numbers into uncommitted
  worktrees that neither shows.
- **Prevent:** before you choose a number, grep every worktree (`git worktree list`, then `grep -rhoE "Patch1[0-9]{2}_"`
  in each `Main/`) and every remote branch, and take the next number free in all of them. Keep the number out of test
  method names so a renumber at merge stays small, and run `PatchCategoryNumberTests` after every rebase.
- **Source:** `docs/reviews/rca-alignment-scoring-2026-10-23.md` finding 1. Resolved at the B08 rebase: Messengers
  became Patch117, after a grep of every worktree and remote branch found no number above 116.

### Patch the pose the engine consumes, not the object it built from it (Patch132, 2026-10-26)
Patch132 first moved the entity `ItemThumbnailCache.CreateItemBaseEntity` returned. For gloves vanilla had already
ticked a skeleton with the original frame inside that method, so a later `SetFrame` could leave the bones behind,
and the 45-byte target was an inlining candidate.
- **Why missed:** the shape was copied from Patch72 (adjust the finished thing) without reading what the method does
  with its input before it returns.
- **Prevent:** before a postfix edits an engine-built object, read every use of the input between where it is chosen
  and where the method returns. If the engine consumes it (skeleton tick, native placement, bounding box), patch the
  method that chooses it, through its `ref` parameter, and pin that parameter as by-ref in the binding test.
- **Source:** `docs/reviews/rca-item-icon-race-2026-10-26.md` finding 1.
### A postfix that edits a view model's list or selection re-establishes every invariant its caller relies on next (#911, 2026-10-26)
Many Hammers' `RefreshList` postfix removed locked rows from the smelting list. Vanilla's `RefreshList` clears the
selection only when its own list is empty (`SmeltingVM.cs:207-210`), before the postfix runs, so smelting the last
unlocked weapon left a gone row selected in a now empty list. `SmeltSelectedItems` then picked `FirstOrDefault()` and
`OnItemSelection(null)` threw at `:222`, inside vanilla, past every TAOM catch, after the weapon was consumed. The same
throw ran on a co-op guest through BannerlordCoop's refresh handler.
- **Why missed:** the rule was written as "move a locked selection"; nobody read what the caller does with the list
  after the postfix returns.
- **Prevent:** before a postfix changes a list, a selection or a flag, read every caller's lines after the call (here
  `SmeltingVM.cs:273-279`, `CraftingVM.ExecuteSwitchToSmelting`, the co-op handler) and restore the invariant they
  assume; test the state at that point on real view models (`SmeltingListFilterTests`).
- **Source:** [rca-many-hammers-2026-10-26.md](../rca-many-hammers-2026-10-26.md) finding 1.

### A UIExtenderEx mixin compiles vanilla code at Register: register after a game exists
`UIExtender.Register` patches each mixin target's constructors, `OnFinalize` and refresh method at once
(UIExtenderEx 2.13.3 `ViewModelWithMixinPatch.Patch`), and the patch compiles the vanilla IL. The .NET Framework
JIT may then run the static initializer of a `beforefieldinit` type whose static field that IL reads, directly
or through a small method it inlines; on this machine it did. `ClanLordItemVM.UpdateProperties` and
`EncyclopediaHeroPageVM.Refresh` read `CampaignUIHelper.SkillObjectComparerInstance`, and `CampaignUIHelper`'s
initializer calls `GameTexts.FindText` (`CampaignUIHelper.cs:210`, the same since v1.4.8). `GameTexts` is null
until `Game.Initialize` sets it (`Game.cs:300`), so registered from `OnSubModuleLoad` the initializer threw. The
runtime swallows the throw at JIT time and keeps the type failed: a net472 console repro showed every later use
throwing `TypeInitializationException`. The symptom varied between two launches of one build: at 16:37
`Patch17_TroopWeight`, `Patch23_BannerColorPersistence` and `Patch105_HiddenHosts` failed to apply, while at
16:34 every patch category applied (`failed=0`). Both launches crashed when character creation opened the first
narrative stage.
- **Why missed:** the registration point predated the mixins that read `CampaignUIHelper` statics (Lines of
  Descent and Hearth Roll on 2026-10-23, Encyclopedia on 2026-10-26). Nothing failed loudly: the NRE was
  first-chance and swallowed, the debugger showed it only with "break when thrown" on, and failed patch
  categories are not a reliable sign. The `MovementOrder` lesson above has the same mechanism, but it was
  written for TAOM's own patch categories, not for UIExtenderEx's.
- **Prevent:** `ClientSubModule` registers in its first `OnGameStart`. Every game type calls it from inside
  `Game.Initialize`, after `GameTexts.Initialize` (`Game.cs:300-301`, `Campaign.cs:1410`, `CustomGame.cs:43`),
  but before the models (`Campaign.cs:1412`) and default objects such as `DefaultSkills` (`Game.cs:425-433`)
  exist. A mixin whose target IL reaches an initializer that reads those needs a later hook.
  `ClientSubModuleTests` pins the only caller of `UIExtender.Create` and `ClientUiExtensions.Register` to that
  method. Before you add a mixin target or move any Harmony or UIExtenderEx registration earlier, read the
  initializers of every type whose static field the patched methods read, directly or through a small method
  the JIT can inline (a static getter such as `Campaign.Current`).
- **Source:** [rca-uiextender-ongamestart-2026-10-26.md](../rca-uiextender-ongamestart-2026-10-26.md); TAOM logs
  `taom_debug_2026-10-26_16-34-58.log` (lines 201, 394-411) and `taom_debug_2026-10-26_16-37-09.log` (lines 197,
  209, 226, 436-455).

- **Repeat, 2026-11-18:** #1444's Patch163 and Patch165 (ported from Silas He's package) patched
  `CampaignUIHelper` from `OnSubModuleLoad`; Mike's debugger caught the NRE in `GameTexts.FindText` while
  `TryPatchCategory("Patch165_ArmyFoodDays")` ran. Two review lenses and the full suite missed it: no test ran the
  category at its real apply point. Gate now: `EarlyPatchStaticInitializerGateTests` fails when `OnSubModuleLoad`
  applies a category that patches a type in its `NeedsAGame` list.

### A finalizer cannot tell a vanilla NRE from a foreign one: guard the read with a prefix (Patch123, 2026-10-26)
Patch123 first contained vanilla `HeroHelper.GetLastSeenText`'s missing-leader `NullReferenceException` with a
finalizer that judged by exception type. Codex proved it swallowed an NRE from another owner's throwing prefix. The
fix added an origin check (frame 0 of the exception maps to the target through
`Harmony.GetOriginalMethodFromStackframe`) plus a hero-state check, and Codex proved that one wrong too: a small
dereferencing foreign prefix the JIT inlined, a foreign transpiler's inserted throw and an NRE inside the inlined
`GameTexts.FindText` all threw in the same replacement frame and passed. Exception type, frame and coincident state
cannot name the failing instruction. The shipped guard is a prefix: it reads the state that reaches the unguarded
read, returns the safe result and skips the original only there, and swallows nothing.
- **Why missed:** the "swallow only the exception class it exists for" entry above was followed to the letter. For
  a class as generic as `NullReferenceException`, on a method another mod can patch, the class identifies nothing,
  and the first fix narrowed the check without asking what else shares the replacement frame.
- **Prevent:** to contain a vanilla NRE from a known unguarded read, write a prefix on the state that reaches the
  read (repeat any vanilla write the skipped body makes before it, and classify the bool prefix in
  `CoopVetoClassificationTests`). Keep a finalizer only for an exception no prefix can predict, scope it to the
  narrowest type, and write down what else can throw it inside the replacement: other owners' prefixes, postfixes
  and transpilers, and every callee the JIT can inline.
- **Source:** [rca-lastseen-guard-2026-10-26.md](../rca-lastseen-guard-2026-10-26.md); Codex outputs
  `docs/reviews/raw/codex-prereview-lastseen-guard-2026-10-26.md` and `codex-fixreview-lastseen-guard-2026-10-26.md`.
### When a shield exclusion is justified, trace where the unshielded exception lands (#1019, 2026-10-27)
The map profiler's menu probe on `GameMenuVM.OnFrameTick` was excluded from PatchShield with the reason "a swallowed exception would skip the rest of the tick and the probe would vanish". The exclusion does the opposite: a missing-API error inside the method is no longer caught there, and it leaves through `GauntletMenuBaseView.OnFrameTick` and `MenuViewContext.OnFrameTick` (neither catches) into `MapScreen.OnFrameTick`, which is shielded. That catch skips the rest of the map screen frame and strips Patch36, Patch89 and Patch101, so profiling stops. The honest reason is parity: with the profiler off nothing TAOM patches the method, so the same escape happens. Another mod's patch on it loses the shield either way.
- **Why missed:** the exclusion was copied from the earlier profiler-only targets, and its stated reason was never checked against the callers.
- **Prevent:** when a shield exclusion is justified, trace where an unshielded exception lands, and write that path and the parity reason in the feature doc's per-target table (the 2026-10-02 per-target table rule). A method that stays shielded beside it gets its own row, naming which patches a strip removes.
- **Source:** #1019; [rca-enlistment-board-render-and-probes-2026-10-26.md](../rca-enlistment-board-render-and-probes-2026-10-26.md).
### Before patching a menu's private init, use GameMenuOpened (#903, 2026-10-28)
Warden's Tally first shipped as a Harmony postfix on the private `PlayerTownVisitCampaignBehavior.town_keep_dungeon_on_init`.
`GameMenu.RunOnInit` (v1.5.6) runs the menu's init, copies its `MenuTitle`, and then raises the public
`CampaignEvents.GameMenuOpened` on the same `MenuCallbackArgs`, so a listener sees everything the init wrote, with no patch
on a private method that an engine bump can rename.
- **Why missed:** the plan copied the patch target from the spec and went straight to rung 4 of the reuse ladder; nobody
  read `RunOnInit` to see what fires around the init.
- **Prevent:** before a patch on any menu init or menu consequence, read `GameMenu.RunOnInit` and the option runners for the
  campaign event they raise; prefer that event, and pin the order with an IL binding test
  (`WardensTallyBindingTests`). Also: a menu text with no attributes is re-rendered every frame by
  `GameMenuVM.IsMenuTextChanged`, so set a menu text variable as a rendered string, not a nested `TextObject`.
- **Source:** [rca-wardens-tally-2026-10-28.md](../rca-wardens-tally-2026-10-28.md).

### A pair that must load together across modules or a save needs a guard on every engine lookup between them (#1063, 2026-10-29)
A TAOM bandit clan lives in TAOM's `clans.xml` and the hideouts of its culture in TAOM_Map's `settlements.xml`; a saved
campaign reloads settlements but not clans (`SandBoxManager.InitializeSandboxXMLs`). So the pair can arrive half: a clan
with no dens (TAOM with an older map) and vanilla `GetInfestedHideoutCount` throws on every new game; dens with no clan
(a save made before the clan) and `AddBanditToHideout` dereferences a null clan from the Gold Rush incident.
- **Why missed:** "author the dens before the clan" was written as an authoring order on one machine, never as a load
  invariant. Every earlier bandit faction had the same exposure; the Feral Orcs were the first pair added after a release.
  The data-flow lens traced the load to "no crash on load" and stopped one class short of the incident caller.
- **Prevent:** when a feature adds an object whose engine consumer looks up a partner in another module or across the
  save boundary, list each lookup and guard the missing-partner state at the engine seam (`Patch125_HideoutClanGuard`,
  as Patch65 does for a lord's landless culture), and add a release check in both directions. For a saved campaign, read
  which XML the load path re-reads before writing "new campaigns only".
- **Source:** [rca-feral-orcs-2026-10-29.md](../rca-feral-orcs-2026-10-29.md).

### Never write engine AI or mission state from a console command: queue it for OnMissionTick (#1054, 2026-10-29)
A console command can run while the async AI tick is in flight (docs/features/culture-doctrine.md:923), and that tick
iterates `FormationAI._behaviors`. Staged Siege's stage, open-gates and show commands added behaviors, reset tactics,
toggled AI control, opened gates and spawned mission objects straight from the console callback.
- **Why missed:** the fact lived in one feature doc, not in a rule or lesson a builder reads.
- **Prevent:** a console command only reads, or enqueues; the feature's mission behavior drains the queue on the main
  thread at the start of `OnMissionTick` (`StagedSiegeCommandQueue` is the model, and it works with no feature armed).
- **Source:** [rca-staged-siege-2026-10-29.md](../rca-staged-siege-2026-10-29.md) finding 5.
- **Recurrence 2026-12-04 (#1721):** a Gauntlet command in place of the console. The board's muster exchange and deploy-time redeploy went from a VM command and a view tick through `BoardSession` and `BoardDirector` to the stage adapter that fades, spawns and places agents. The same queue fixed it: `BoardDirector._staging`, drained at the start of `Tick` from `OnMissionTick`. A session method that a VM or view calls only records; [rca-board-is-set-2026-12-04.md](../rca-board-is-set-2026-12-04.md) F3.
### A bool prefix that returns false does not stop the postfixes (Shadowfax Screens 2026-10-19)
The clan fast path skipped `ClanPartiesVM.RefreshPartiesList` with a false prefix, and its comment,
registry entry and feature doc said Refuge's postfix on that method therefore "runs only for a build
that runs". Harmony 2.4.2 emits the postfixes after the skip label (`MethodCreator`), so every
postfix ran on every skipped call too. It was harmless only because Refuge skips a party it already
listed.
- **Why missed:** the claim was reasoned from what the prefix intends, not from Harmony's emitted IL.
- **Prevent:** when a prefix skips a method that other patches postfix, assume every postfix still runs
  and check each one is idempotent over the unchanged state; to skip one call site without running the
  method's postfixes, swap that call site with a transpiler instead (the fix here). Add a real-Harmony
  test with a counting postfix on the skipped method.
- **Source:** `docs/reviews/rca-shadowfax-screens-speed-2026-10-19.md` finding 8.

### Find one real producer before you build a guard for a path

A Marshal's Word patch guarded `SetOrderWithOrderableObject` on the belief that a click on a siege wall reaches it. A wall click is a plain line order, and a decompile grep over the whole game found no caller on that route, so the patch, its static, its tests and its registry bullet were all deleted. The belief came from the contract's author, not the builder.
- **Why missed:** the guard looked like caution, and a guard that never fires fails no test. The builder built what the contract said, and the unit tests drove the guard directly.
- **Prevent:** before a patch or a guard is written for a route, quote one line that reaches it in the installed engine, or a log line that shows it. No producer means a named limit in the doc, not code. Search the bare name as well as the call shape.
- **Source:** [rca-marshals-word-m1-m2-2026-11-04.md](../rca-marshals-word-m1-m2-2026-11-04.md), row 16.
### A skip prefix on a tick also skips what the tick clears

`MissionGauntletMainAgentEquipmentControllerView.OnMissionScreenTick` clears its press fields only in its else branch, and the Seat of Seeing's skip prefixes sit on the two methods inside the true branch. A short press of the drop key just before entering stayed set through the whole stay, and the first tick after the Seat ran the quick-release drop, so the hero dropped a weapon. On a client that also sends a network message.
- **Why missed:** the contract said "skip while seated", the tests call the prefix for its return value, and the data flow lens followed the open wheels and not the press state.
- **Prevent:** before a skip prefix on a method that a tick calls, read the whole tick and list what the skipped body and its sibling branches clear. A prefix that skips while a mode holds takes those fields by injection and clears them itself, and a test calls it with the refs.
- **Source:** [rca-seat-of-seeing-s2-s3-2026-11-04.md](../rca-seat-of-seeing-s2-s3-2026-11-04.md), row 2.

### A hand-back to vanilla inherits the state vanilla keeps between calls, and the bound on its refresh (Marshal's Word, 2026-11-05)

Throwers on an advance patches the position answer of `MovementOrder` with a postfix, so vanilla's Advance runs first and the stand only changes what it returns. The contract concluded that vanilla's melee point therefore stays current at the release. It does not: vanilla keeps the point in `_engageTargetPositionCache` and replaces it only when the new point lies within `MovementSpeedMaximum^2 * 9 * Depth` of the company (`MovementOrder.cs:1185`), about 29 m at speed 4 and depth 6. A stand holds 24 to 32 m off, so an enemy that drew off during the stand left the cache behind and the release walked the company back to it. Codex reproduced it by compiling the cache block in memory beside the production `ThrowerRun` class (no game run): the direction after the release was -64.

- **Why missed:** the design went from "vanilla runs underneath" to "vanilla's state is current". The lessons on substituting for or deferring to a vanilla method list its branches and side effects, not the state it carries from one call to the next. The Engine compatibility lens read the cache lines and marked the premise VERIFIED.
- **Prevent:** when a patch overrides an answer for a while and then hands back, list each field the vanilla method reads on its next call and the rule that refreshes it, and ask whether the override can outlast that rule's bound. Make vanilla recompute at the hand-back (here, the cache set invalid so the next answer re-seeds it) instead of relying on it, say which thread the write runs on (here the engine thread, inside vanilla's lock), and test the case where the world moved during the override (a retreating enemy) with a mutation that makes the write a no-op.
- **Source:** [rca-marshals-word-throwers-2026-11-05.md](../rca-marshals-word-throwers-2026-11-05.md) row 4. Related: [rca-fords-of-war-2026-11-05.md](../rca-fords-of-war-2026-11-05.md) row 2 and [rca-kingdom-vote-deadlock-2026-09-06.md](../rca-kingdom-vote-deadlock-2026-09-06.md) finding 1.
### A guard placed before an engine call must predict the state after that call (#1099, 2026-11-08)
A prefix on `CheckSallyOut` asked vanilla's own lookup who would speak, and a besieger leader marked `DiedInBattle` passed: he still led the party, and `Finish`, inside the call being guarded, killed him. The first fix repeated the slip by reading `AttachedTo` before `Finish` to predict the partner `SetupFields` reads after it. The skip also removed the only `Finish` closing the player's battle.
- **Why missed:** the comment "the same lookup, so the two cannot disagree" treated one function as one moment. Repeats "A skip prefix on a tick also skips what the tick clears" and "Find one real producer before you build a guard for a path".
- **Prevent:** before a skip prefix, list what the skipped call does after the point the guard reads, and which inputs that changes. Test those inputs with the state they will hold afterwards.
- **Source:** [rca-sally-empty-party-2026-11-08.md](../rca-sally-empty-party-2026-11-08.md), rows 1, 2 and 7.

### Widening a guard: grep its category name across the whole tree, and pin the reflection it calls (Patch47, 2026-11-08)
Patch47 went from the spider to every creature mount. Its scope was stated in six places outside the patch (a skill step, a sibling patch's comment, two feature docs, a lesson, the review reference), and on the 1.4.x line one of them, `/new-creature-mount` step 6, became an instruction that would switch the guard off for the next creature. The private `Agent.SetMountAgent` lookup it depends on was unpinned and failed silent, now for every non-vanilla mount instead of one creature.
- **Why missed:** the scope sweep covered docs/features and the registry, not `.claude/skills`, `.ai/` or sibling patches; a predicate edit did not read as raising the stakes of the binding it calls.
- **Prevent:** when a guard's scope changes, `git grep -n '<category name>'` the whole tree and fix every scope claim in the same change; if the guard calls reflection, add its `ReflectionSiteBindingTests` row and snapshot row.
- **Source:** `docs/reviews/rca-creature-mount-death-dismount-2026-11-08.md`.

### A route-around guard skips a whole native branch: list what that branch did for each agent it touches (Patch47, 2026-11-08)
Patch47's sever makes native die skip its two mounted branches. Those branches also give a rider who survives a dying creature a fall action, timers and a re-check of the wielded usage, and give a creature whose rider died a move-away goal. The port review found this; the guard's documents named only the fault it avoids.
- **Why missed:** the review proved the branch was skipped and treated that as only a benefit, and the owed in-game list named the dying agent and not the one who lives. Docs that justify a mounted-death test by the native path do not all say Patch47, so a category grep cannot find them.
- **Prevent:** before a guard routes around an engine branch, read the whole branch and write down what it does for every agent it touches. Name that cost at the guard and add an in-game check for the agent who survives. When a guard's scope changes, also grep the behaviour's words (`mounted-death`), not only the category name.
- **Source:** `docs/reviews/rca-creature-mount-death-dismount-2026-11-08.md`.

### A log line in a catch reports the state after the failure: capture what it names before the call (Patch48 review, 2026-11-08)
The new `HandleWargTargetHit` log read the victim's mount in its `catch`. Patch47 clears that link inside `Agent.Die`, so the case the line exists for, a creature rider who faults in native die, would log `mount=none`.
- **Why missed:** the tests stubbed a mount that never changed, so they passed. The port review had already recorded the same hazard for the `blow` diagnostic line.
- **Prevent:** in a catch around a call that mutates its subject, read the fields you will log before the call, and write a test that changes the field during the call. When a guard's scope changes, grep the effect's words (`dismounted`, `unhorse`) as well as the patch name.
- **Source:** `docs/reviews/rca-creature-mount-death-dismount-2026-11-08.md`.

### A prefix inside `PlayerEncounter.Init` must leave the encounter open (Patch73, #1104, 2026-11-09)
`SupplyCaravanEncounterPatch` called `PlayerEncounter.Finish()` from a `DoMeeting` prefix. `DoMeeting` runs inside `Init`, and `RestartPlayerEncounter` reads `PlayerEncounter.Current` on the line after `Init` (v1.5.6 `EncounterManager.cs:339-340`), so that read throws after the prefix has returned and its catch cannot see it.
- **Why missed:** the patch copied the teardown from vanilla's own menu init and checked that the calls matched. Vanilla runs that teardown only on its leave branch, and nobody read the caller above the menu.
- **Prevent:** before a prefix ends or replaces shared state, read the callers up the stack to the frame that owns that state, and read what each does after the call returns. In a meeting prefix, open a menu and end the encounter from its Leave option, as Patch73, Patch75 and Patch143 do.
- **Source:** `docs/reviews/rca-sally-empty-party-2026-11-08.md`.

### A patch on another mod's method needs a live-install shape test, and its docs cite the installed build (Patch144, #967, 2026-11-09)

`HarmonyPatchBindingTests` passes a `ThirdPartyTargetPatches` class whenever `Prepare` returns false, which is always in a test host without that mod. Patch144's postfix reads Coop's `__0` and `__1` by position, so a Coop change to the parameters that kept the method name would have passed every test. The registry also said the handler checks the sender, which only the Coop source checkout does; the installed `GameInterface.dll` predates that commit.

- **Why missed:** I took the `ThirdPartyTargetPatches` row for a shape gate. It only proves that `Prepare` fails closed. I read the mod's source checkout, not the DLL the game loads.
- **Prevent:** add a `BindingVerification` row that loads the installed mod DLL (`CoopMissionBindingTests` does this for Coop) and compares the target's parameter types with the patch method's. Write behaviour claims from the installed build, and name the source commit when the two differ.
- **Source:** [rca-emissary-party-coop-upgrades-2026-11-09.md](../rca-emissary-party-coop-upgrades-2026-11-09.md), rows 2 and 3.

### Detect a "Collection was modified" throw with the enumerator's own check, not a size compare (Patch103 list check, #1028, 2026-11-11)

- **Why missed:** I took "a behavior was added or removed" from the #1028 hypothesis and used the list's size as the signal. `List<T>.Enumerator.MoveNext` throws on any `_version` change, and an indexer write, `Sort`, `Reverse` or an add paired with a remove keep the size. I also wrote that the call whose size differs "is the culprit"; it proves only where the change happened.
- **Prevent:** to see what the engine's enumerator will see, take `list.GetEnumerator()` before the call and step a copy of the struct after it (`Watch<T>` in `MissionStartGuardCalls`). Test the size-equal cases. A diagnostic's text says what it proves ("during AfterStart of X"), not who to blame.
- **Source:** [rca-mission-list-check-2026-11-11.md](../rca-mission-list-check-2026-11-11.md), rows 1 and 4.

### Take the cause from the owner the evidence names, and a caller list from an IL scan, never from a partial decompile cache (2026-11-12)

The #1028 fix queues a `Mission.AddMissionBehavior` made while `Mission.AfterStart` walks `MissionBehaviors`. Its first docs said the
fighters spawn inside `ArenaPracticeFightMissionController.AfterStart` and listed three callers of `AddMissionBehavior`. Both were
wrong. The guard's log line named `CampaignMissionComponent`, whose `AfterStart` raises `CampaignEvents.AfterMissionStarted`; the
menu path's listener spawns the fighters. The caller list came from a grep over a decompile cache that holds a subset of the engine's
types, and missed four `OnMissionStarted` listeners that add inside `AfterStart`.
- **Why missed:** the first file that matched the mission's name became the cause, although the evidence had already named another owner.
  The cache's size was known and the doc named "decompile, three types" as the scope, but a short result was still read as a full list
  (`evidence-over-claims.md` C4).
- **Prevent:** (1) start a causal chain at the owner the log or the guard names, and read each hop (event, listener, caller) before the
  doc says "spawns inside X". (2) A "callers of the patched method" list comes from an IL scan of every assembly that references it
  (`ilspycmd -il`, or the byte scan the registry already uses for foreign patchers), and the doc states which assemblies were swept
  whole. (3) A new class in an existing patch category binds the engine's parameters by position (`__0`) when the name is not the point,
  because `PatchCategoryIndex.Apply` stops at the first class that throws and would take the older patches of the category with it.
- **Source:** [rca-mission-start-defer-2026-11-12.md](../rca-mission-start-defer-2026-11-12.md), `/deep-review` Agents 2 and 5.

### A guard that mirrors a vanilla predicate judges every entry the engine judges, and its composition is tested, not only its parts (Patch147, 2026-11-13)
Patch147's rework skips vanilla `SpawnCaravan` when vanilla's own template pick would fail. Its first form read a null list entry, and a template whose `ShipHulls` was never filled, as a land template, so in a land town it let vanilla run into the crash it exists to stop: `GetRandomElementWithPredicate` runs the predicate on every entry, not only on the one it returns. The same form kept "which list, and when to skip" in the prefix, where the only test passed a null hero, so inverting the decision passed the whole suite.
- **Why missed:** the builder read the grep hit `ShipHulls = new MBList<...>()` as a constructor line and wrote "never null"; the line is inside `Deserialize`, which a template with an undefined id never reaches. The predicate had been extracted into a pure rule, which felt like the lesson "extract the decision" was met, while the composition around it stayed untested.
- **Prevent:** (1) before a field is called never null, open the method that assigns it and ask which objects never run that method (a null list entry, a placeholder for an undefined id). (2) Mirror the helper, not only the lambda: state on which elements the engine runs the predicate. (3) Put the whole decision in the pure rule, so the patch only gathers inputs, and add one test that runs the patch method on staged engine objects. Prove it with a mutation: invert the decision and swap two inputs, and the tests must fail.
- **Source:** [rca-caravan-template-guard-2026-11-13.md](../rca-caravan-template-guard-2026-11-13.md) rows 5 and 6, `/deep-review` Agents 5 and 2.

### `hero.RandomFloat()` is a saved value, not a roll: open a helper's body before you call a branch random (Patch147, 2026-11-13)
The first Patch147 design said the list `SpawnCaravan` reads "is a random roll inside the method", so it guarded both lists and contained any `NullReferenceException` on a call where either could fail. `RandomOwnerExtensions.RandomFloat` returns the owner's saved `RandomValue` divided by 2^31, and the caravan model reads only `hero.Power`, so the choice is fixed for a hero at a given power. A prefix could therefore predict the pick exactly, and the wide containment could swallow an unrelated NRE after the party existed.
- **Why missed:** the name reads as a fresh roll and the extension's two-line body was not opened. Repeats AGENTS.md "Effects: quote the line that produces the effect, never infer it from a name".
- **Prevent:** when a guard's design depends on "this branch is random", quote the line that draws the number. `MBRandom` draws; `IRandomOwner.RandomFloat`, `RandomInt` and their siblings replay a saved per-object value. If the branch is replayable, mirror it in a prefix and drop the containment.
- **Source:** [rca-caravan-template-guard-2026-11-13.md](../rca-caravan-template-guard-2026-11-13.md) row 2, `/deep-review` Agent 2.

### A second measurement of the `__originalMethod` cost, and the two TAOM classes that still pay it (yotthani, 2026-10-04; TAOM check 2026-11-13)
yotthani measured 85 ns and 241 bytes per probed call in game for a patch that takes `__originalMethod` (PerfProbe's PatchCost, prefix and postfix shape, 04.10.2026, game version not stated, 1.5.3 by date) and removed the parameter from PerfProbe by emitting one patch class per probe; the cost was enough to "double the time of a save with its millions of probed calls" (`yotthani/bannerlord` `HoN/PerfProbe/Integration/ProbeSlots.cs`@c45d8374 lines 9-20). It sits beside TAOM's isolated finalizer benchmark (63 ns, 241 bytes); neither was taken inside a TAOM game session. TAOM's check of the 0Harmony 2.4.2.0 it ships found the same inline lookup for prefixes, postfixes and finalizers, and two hot save-load diagnostics that pay it; the Harmony lines, the classes and the fix shape are in [submodule-lifecycle-and-harmony.md](../../reference/engine/submodule-lifecycle-and-harmony.md) (the `__originalMethod` bullet). The load-side call count and the cost in a TAOM save are unmeasured, and the fix is not made.
- **Why missed:** the earlier entries priced the parameter for patches that wrap every method in the process; nothing asked how often a save-load target runs.
- **Prevent:** when a patch takes `__originalMethod`, write the call count of its target in the patch header; above a few thousand calls per session give each target its own patch class and a string constant instead. Count the calls in one load before changing code. Do not generate the per-target classes as closed generic types (see the `Slot<T>` entry above).
- **Source:** yotthani, `ProbeSlots.cs`@c45d8374 lines 9-20; Harmony 2.4.2.0 code read; [submodule-lifecycle-and-harmony.md](../../reference/engine/submodule-lifecycle-and-harmony.md) "Harmony mechanics".

### A `ConditionalWeakTable` lookup takes a lock on .NET Framework: keep it out of a per-frame parallel loop (yotthani, 2026-10-03)
yotthani's first nameplate-cull used a `ConditionalWeakTable` inside the game's own `TWParallel.For` over the campaign nameplates. 845 nameplates on about 18 threads cost 7.5 ms of CPU per frame, because "every lookup locks on .NET Framework" (`HoN/VanillaTuning/Integration/NameplateCullPatch.cs`@c45d8374 lines 24-29, measured in game 03.10.2026, game 1.5.3; the shipped form decides which nameplates to skip on the main thread before the parallel step). TAOM has not re-measured it. TAOM code that holds a `ConditionalWeakTable` and might sit on a hot or parallel path, call frequency not checked: `TroopWeightService` and `CampNameplateIconPresenter`.
- **Why missed:** a weak table reads as a cheap cache because it needs no cleanup code.
- **Prevent:** keep a per-object lookup out of worker threads and out of a per-frame loop over hundreds of objects; a plain field or a per-thread cache avoids the lock. Measure before moving an existing table.
- **Source:** yotthani, `NameplateCullPatch.cs`@c45d8374 lines 24-29.

### Patching a mission-layer method outside a mission can run a static initialiser: scan the IL first (yotthani, 2026-10-02)
yotthani patched `Team.Tick` at game start; compiling the Harmony wrapper ran `MovementOrder`'s static initialiser while no mission existed, and "no mission could start any more" (seen in game 02.10.2026, game 1.5.3; `HoN/PerfProbe/Core/PerfProbeConfig.cs`@c45d8374 line 19 and the comment above the first `late="true"` target in `perfprobe.xml`). PerfProbe's `TargetResolver.TouchesMissionStatics` scans a target's IL for `ldsfld`, `ldsflda` and `stsfld` on `TaleWorlds.MountAndBlade*` types that have a type initialiser and refuses to patch such a method outside a mission; VanillaTuning applies its mission patches when a mission starts and its map patches at the first map frame. This is the class of "Defer patches whose parameter types have Mission/Campaign-dependent cctors" above, reached through the method body instead of a parameter type. The scan is not in TAOM and was not re-checked.
- **Why missed:** the TAOM rule looks at a patch's parameter types, so a body that reads such a static is not covered.
- **Prevent:** for a patch applied at game start on a mission-layer method, list the statics its IL reads (`ilspycmd -il`, search `ldsfld`) and defer the patch if one belongs to a type whose `.cctor` reads `Mission.Current` or `Campaign.Current`. Build the scan only if TAOM starts patching many mission methods at launch.
- **Source:** yotthani, `PerfProbeConfig.cs`@c45d8374 line 19 and `TargetResolver.cs`; TAOM's own instance of 2026-05-07 above.

### A decompiled early-out is not evidence of a native effect: read the engine log (yotthani, 2026-10-05)
The decompiled `Module.SetInitialModuleScreenAsRootScreen` checks for `TWLogo_and_Partners.ogg`, which does not exist on disk, yet the logo video played and cost 13.4 s at every start when nobody pressed a key. yotthani's note calls the decompile "not authoritative here"; the engine log timestamps showed the effect (MithrilForge `docs/engine/perf.md`@ea7a7bfb lines 1539 and 1554-1555, game 1.5.3; not re-checked by TAOM). TAOM shows its own splash at that point (#704), so a reader of that method should expect the same gap.
- **Why missed:** the managed method looked like a complete account of the behaviour, and the video came from a native path outside the decompile.
- **Prevent:** before concluding from decompiled managed code that something cannot happen, look for the effect in the engine log or on screen; if the log shows it, the native side owns it and `native_decompile.py` is the next tool.
- **Source:** yotthani, MithrilForge `docs/engine/perf.md`@ea7a7bfb lines 1539 and 1554-1555.

### `Optional="true"` changes whether a module loads, not whether a hard type reference resolves (yotthani, source not dated)
A model wrapper that inherits from a base class owned by a campaign-only or dependency module throws at JIT time when that module is absent, even if the `SubModule.xml` dependency is marked `Optional`; yotthani lists two failure points that each need a guard (MithrilForge `docs/engine/hooks.md`@ea7a7bfb lines 138-146; the source names no game version or test, and the reasoning comes from the ThemeSwitcher and TAOM model wrappers). Not re-checked by TAOM; `module-dependencies.md` documents the `Optional` rows but not this consequence.
- **Why missed:** the dependency flag reads as a load-order switch for the whole module, while the JIT resolves types per method on first call.
- **Prevent:** a class that inherits from, or is typed with, another module's type needs a guard on both its creation and its first use when its module lists that dependency as optional. Confirm with a run that lacks the dependency before relying on this entry.
- **Source:** yotthani, MithrilForge `docs/engine/hooks.md`@ea7a7bfb lines 138-146.

### A veto prefix on a method another mod also prefixes must run first, and must say so
BannerlordCoop prefixes `AllianceCampaignBehavior.StartCallToWarAgreement` at the default priority; on the server its prefix does the agreement itself (gold, agreement, war) and returns false. Harmony 2.4.2 runs a bool prefix only while no earlier prefix returned false (`MethodCreator.AddPrefixes`), and equal priorities run in the order they were added. When the co-op session is the first game in the process, Coop adds its patches before TAOM's `Patch11_Diplomacy`, so TAOM's unprioritised veto did not run on the host (read from source; not seen in a live session). The `DeclareWarAction` and `MakePeaceAction` prefixes already carried `Priority.High`; this one, added later, did not.
- **Why missed:** the new prefix was reviewed against vanilla's call chain only. Nobody listed which other loaded mods prefix the same method.
- **Prevent:** a TAOM prefix on a method another loaded mod also prefixes carries an explicit `HarmonyPriority` when it returns bool or takes a by-ref, out or reference-type argument: Harmony 2.4.2 skips all of these after an earlier false (`MethodCreatorTools.AffectsOriginal`). Before adding one, grep the Coop source for the target method. A priority orders prefixes only: Harmony still runs every postfix after a veto, so another mod's postfix can still act on a call TAOM refused. `DiplomacyWarPrefixBindingTests.WarVetoPrefixes_RunBeforeCoopsDefaultPriorityPrefixes` pins the three war prefixes. Patch70's by-ref `Kingdom.AddDecision` prefix was a second case of the same miss, against Coop's `AddDecisionPrefix`.
- **Source:** #1343; #1346 (Patch70).
### A tiny private target can be inlined into a caller another mod compiled first: patch the larger callee (#1189, 2026-11-16)
Patch158's first AI prefix sat on `RecruitmentCampaignBehavior.ApplyRecruitMercenary`, 15 bytes of IL. Coop patches its caller `CheckRecruiting` before the save loads, and Harmony compiles the patched copy then; Harmony disables inlining of a method only when it patches that method, so a copy compiled earlier can keep the small method inlined and never reach a later TAOM prefix. The fix moved the prefix to `ApplyInternal` (267 bytes), filtered on `RecruitingDetail.MercenaryFromTavern`.
- **Why missed:** the target was picked as the narrowest method, with no look at its size or at who compiles its callers first.
- **Prevent:** before patching a small private method (under about 32 bytes of IL, `ilspycmd -il` prints the code size), check whether Coop or another mod patches a caller; if so, patch a larger method on the same path and filter by argument.
- **Source:** the #1189 item 1 tier 1 review, Engine compatibility F1 and Data flow trace 7 (both UNVERIFIED on a live server).
### A value a transpiler hands back into vanilla's control flow can hit vanilla's sentinel (#1430, 2026-11-17)
The Transfer All transpiler replaced vanilla's headcount budget `num` with a weighted one. Vanilla reads `num <= 0` as "the target is full, move everything" (v1.5.7 PartyScreenLogic.cs:1015-1018). The weighted planner returned 0 both for "no room" and for "some room, but the first eligible troop is too heavy", so a near-full party moved its whole roster. The fix returns at least 1 when there is room.
- **Why missed:** the builder checked that 0 matches vanilla's full-party press and wrote a test that fixed 0 as intended, but did not list every input that produces 0. The ported original had the same case.
- **Prevent:** when a transpiler or prefix substitutes a value that vanilla's code then branches on, list vanilla's special values for it (0, -1, null, empty) and, for each, every input that makes your code produce it. Test each input.
- **Source:** RCA `docs/reviews/rca-troop-weight-transfer-2026-11-17.md` finding 1 (Lens 5 and Lens 2 independently).

### A cap or clamp on a vanilla input can push it below the range vanilla produces: run each new edge value through vanilla's downstream formula (#1644, 2026-11-28)
Wreckage Recovery capped vanilla's rolled survivors-found count at the recoverable wounded. The cap could give 1; vanilla's smallest roll is 2, and `GetEffectiveTroopCountToRecover(1)` saves nobody below Medicine 75 (`Round(0.4)` is 0, and `MathF.Round` rounds half to even). The reward then drew nothing and still reported "some wounded troops".
- **Why missed:** the cap was tested against its own contract (never above the pool), not against the vanilla code that reads its result. The #1430 entry above lists special values (0, -1, null, empty) but not the low end of a range vanilla never reaches.
- **Prevent:** when a patch narrows a value vanilla computes (a cap, a clamp, a filter that can empty a list), write down the range vanilla's own code produces, then pass each new edge value (the smallest, 1, 0, empty) through every vanilla reader of it and quote what that reader returns. Gate the result where it is offered, not where it is paid.
- **Source:** [rca-wreckage-recovery-2026-11-28.md](../rca-wreckage-recovery-2026-11-28.md) findings 1 and 2 (Gemini, Lens 5 and Lens 2 independently).

### A new catch beside an existing guard copies that guard's exclusions (#785, 2026-11-19)
Plan 058 put a `catch (Exception)` around each TAOM mission behaviour build, inside the call the mission-start guard already wraps. The guard never swallows an `OutOfMemoryException` (`MissionStartGuardService.ShouldSurvive`), so before the change an OOM while building a behaviour reached the engine; after it, the new catch contained it. The fix added `when (!(ex is OutOfMemoryException))`.
- **Why missed:** the plan read the guard for the method the new code calls (`Report`) and not for the policy the guard applies before it catches (`ShouldSurvive`), where its exclusions live.
- **Prevent:** when a new catch sits inside, or beside, a call an existing guard already wraps, read that guard's catch filter and copy its exclusions (exception types, toggles it honours on purpose or not), and test each one. A difference that remains is a design decision written in the plan.
- **Source:** RCA `docs/reviews/rca-isolate-mission-behaviour-registrations-2026-11-19.md` finding F1 (Lens 5 trace 8).
### A transpiler on a method another mod transpiles keeps every instruction that mod matches: insert, never replace (Patch169, #1475, 2026-11-18)
The first Patch169 draft swapped the operand of the one `WhereQ<TroopRosterElement>` call in `MapEventSide.HandleMapEventEndForPartyInternal`. Coop transpiles the same method: it finds that call by name, inserts `ToArray` after it, and throws when it is gone, which abandons a co-op join or host. Harmony runs transpilers in priority and then registration order, so the break appears only when TAOM registers first (a campaign loaded in the same process before a co-op session).
- **Why missed:** the patch was checked against vanilla IL only. The prefix lesson above says to grep the Coop source for the target, but it is worded for prefixes, and the path rule that loads on hook edits did not carry it.
- **Prevent:** before any patch on an engine method, grep the Coop source for the method name. A transpiler inserts its own call beside the instructions another mod matches and leaves them in place. Its binding test runs that mod's matcher over the installed IL in both orders (`TheTranspiler_AndCoopsTranspiler_BothApply_InEitherOrder`). Each transpiler that inserts right after one anchor puts its call first when it runs later.
- **Source:** [rca-retinue-disband-roster-2026-11-18.md](../rca-retinue-disband-roster-2026-11-18.md) F1.

### A patch that skips a screen's load skips its save too (Patch179, #1649, 2026-11-29)

Patch179 kept the Order of Battle screen from loading the player's saved layout in a battle with role formations. The screen still saved on the way out: `SPOrderOfBattleVM.SaveConfiguration` runs whenever the player is general. One role battle replaced the saved layout, and `SandboxBattleSpawnModel` applies the saved layout to every side of the next battle. The builder had seen that the save reads a private field the skipped load would have set, and set the field so the save would not crash, which is what made the overwrite work. **Why missed:** the design question was "what undoes the role split", and it named the load and the re-deal; nobody listed what the screen writes when it closes. **Prevent:** before a prefix skips a method that reads stored state, list every writer of that state in the same class and decide each one; a field you must set by reflection to keep a later method alive is a sign that the later method should be skipped as well. Prefixes that share one decision read it from one place (`RoleScreenDecision`), so a fault in one cannot leave the others skipping. **Source:** [RCA](../rca-troop-roles-2026-11-29.md) F3.

### A transpiler on a method another mod replaces changes a body that never runs (Patch182 and Patch184, #1688, 2026-12-02)

The siege clock transpiles `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical`. BannerlordCoop has a prefix on that method that returns false and answers from its own class, so in a co-op campaign the clock did nothing, with the patch applied and its check green. The docs said Coop "patches neither target". **Why missed:** the design agent did search the Coop source, with ten names in one pattern and `| head -30`; the cap cut the list before the one hit that mattered, and the empty result became a sentence in two docs. `evidence-over-claims.md` C4 already says that a capped result proves nothing. This is the fourth recorded case of a method shared with Coop (#1141, #1343, #1475). **Prevent:** `CoopReplacedTranspilerTargetTests` compares every TAOM transpiler target with every bool prefix in the installed Coop DLLs and fails on a shared method without a reviewed line. For the other patch shapes the rule stands: one uncapped search per target name. **Source:** [RCA](../rca-siege-ai-2026-12-02.md) F1.
