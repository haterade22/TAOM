# Lessons — GameModels & Services

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new GameModels & Services lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### A single SyncData string must stay at or under 32,763 UTF-8 bytes: chunk any unbounded or growing string payload
The engine's `ArchiveSerializer.SerializeEntry` (v1.4.6) writes each save-archive entry's byte length as `WriteShort((short)Data.Length)` (a signed int16 truncation), then writes the data in full. So **any single `SyncData` string whose UTF-8 payload exceeds 32,763 bytes (the entry stores 4 plus the UTF-8 bytes as a signed short; v1.5.5 `SaveContext.SaveStringTo`, `GetStringSizeInBytes`) is written with a wrong length and CORRUPTS THE SAVE at write time** (unloadable next launch: `ArgumentException: Source array was not long enough` inside `ArchiveDeserializer.LoadFrom` for >65,535 B, or `OverflowException` for the 32,768 to 65,535 B negative-int16 range). WarOfTheRingMomentum (#327) serialized its whole event log (up to 100 events/type × 6 types × 2 sides, each with a full localized description) as ONE `SyncData` string; it crossed 32 KB around day ~50 and every subsequent save was bricked. The fix (`MomentumSyncChunker`, since 2026-10-14 `SyncDataChunker.SyncChunks` in `Main/Core/Persistence`, shared with the War Chronicle) splits the JSON across N chunk keys ≤10,000 chars each; the per-chunk cap makes corruption impossible regardless of log size, with no data or gameplay change.
- **Why missed:** the #327 deep-review + Codex passes verified persistence *round-trip fidelity* (does the state survive save/load?) and never checked the *byte size* of any single synced string against the archive-entry limit. The single-string transport was itself a fix for a `Dictionary<string,string>` container that didn't round-trip `IDataStore` at ~1,000 entries — it was reviewed as a fix, not as a new risk, and traded a data-loss bug for a worse save-corruption bug. The limit is undocumented and only bites at scale, so nothing in the suite surfaced it.
- **Prevent:** never sync an unbounded or growing string via a single `SyncData` key. Chunk it (count key + `_{i}` chunk keys, each capped so worst-case UTF-8 ≤ 32,763 B: 10,000 UTF-16 chars × 3 B/char = 30,000 B), or use proper saveable containers of small entries (the engine handles many small entries fine; only a *single* string over 32,763 B is fatal). Add a test that builds the realistic MAX state, asserts it exceeds the limit as one string, and asserts every chunk stays under it. `SaveLoadDiagnostics` (Patch61) stamps `[SaveLoad] GraphFault kind=archiveParse` at this exact site; `tools/inspect_sav.py` / `repair_sav_strings.py` triage + recover already-bricked saves offline.
- **Source:** docs/reviews/rca-momentum-save-corruption-2026-07-07.md (multi-user v2.0.9 "A problem occured while trying to load the saved game."; engine `ArchiveSerializer.cs:27`).

### An MCM master-off / player-scope promise must be verified per ENGINE SEAM, not per service method
A feature whose "off = exact vanilla" and "applies to player caravans only" promises are spread across multiple Harmony/GameModel seams can hold the promise in every SERVICE method (each folds `Enabled` / the player flag) yet still break it, because the SEAMS differ in what they can do. CaravanTrade (Codex 2026-07-04) had three distinct failures the per-method toggle-coverage check missed: (C1) one lever MUTATED persistent engine state (`_*VeryFarCache`) once at session start, so a mid-session master-off did not revert it — "folds the toggle in its service call" ≠ "reverts live" when the effect is a cached write; (C2) the range-envelope lever is engine-GLOBAL (the ceiling getter has no per-caravan context) so `ApplyToPlayerCaravans` cannot scope it, yet the MCM hint promised "off = only NPC caravans change"; (C3) the war-gate's player detection is faction-level (`caravanFaction == Hero.MainHero.MapFaction`, matching vanilla's own marker) while the other levers are clan-level, so the same toggle means different things per lever.
- **Why missed:** the deep-review MCM-toggle-coverage agent enumerated every service method and confirmed each reads `Enabled` — a per-method check. It never asked (a) does the effect PERSIST past the toggle read (mutation vs per-call gate), or (b) can each engine SEAM actually honor the scope the MCM HINT advertises. A user-facing hint is a spec and needs the same coverage as behavior.
- **Prevent:** for any multi-seam feature with a master-off or per-entity-scope promise, build a per-SEAM table: {seam, gated-live-or-mutates-state, scope-granularity-it-can-support (global / faction / clan / per-entity), what the MCM hint claims}. Fix the seam to gate live (prefer patching a read-each-time getter over a write-once cache), or make the hint honest about what that seam can't scope. Live-toggle rule of thumb: scale on READ, never mutate the cached field.
- **Source:** docs/reviews/rca-caravan-trade-2026-07-04.md (Codex MED C1/C2/C3). Sibling: the culture-fallback for player-founded kingdoms (C4) reuses the "consult the sibling feature" lesson under Adapters & TaleWorlds API.

### Never dereference `Campaign.Current` in editor-mode code paths
In code that runs in editor mode (where `Campaign.Current` may be null), avoid TaleWorlds struct properties whose getters lazy-resolve via a global singleton — `CampaignVec2.Face` calls `Campaign.Current.MapSceneWrapper.GetFaceIndex(this)` and NREs when `Campaign.Current` is null. Prefer the raw scalar accessors (`ToVec2()`, `AsVec2`, `GetGroundVec3()`); for face/navmesh resolution route through the `Scene` reference the editor script holds, not through `Campaign.Current.MapSceneWrapper`.
- **Why missed:** EditorCacheRebuild Codex review #38 caught the P2 — `SettlementSnapshotStore.Save` read `s.GatePosition.Face.FaceIndex` for diff comparison, inheriting the pattern blindly from runtime-mode code. Vanilla's own editor cache builder (`SettlementPositionScriptNavigationCache`) never touches `.Face` on `CampaignVec2` — it uses `Scene` directly.
- **Prevent:** When accessing a TaleWorlds struct in editor-mode code, decompile the property getter body (not just the signature) before relying on it; if it dereferences `Campaign.Current` / `Mission.Current` / `Game.Current` or any global singleton, treat the property as runtime-only. Known offender: `CampaignVec2.Face`. Add new offenders to this list when found during a port.
- **Source:** memory/feedback_campaign_coupled_property_in_editor.md

### A "fall back to default" fail-safe must cover runtime-unresolvable inputs, not just load-invalid ones
When a config value is validated at the load boundary (reject empty/dup/unknown) but its *resolvability* is only knowable later (against the live `MBObjectManager` / engine), a value that passes load validation can still resolve to nothing at runtime. Trace the consumer's behavior for that case: an empty *resolved* result must hit the intended default, not whatever stale/global state the consumer held before. Validation-at-load ≠ produces-a-usable-result.
- **Why missed:** Codex review 2026-06-27 (custom-battle curated commanders). The "fall back to default" fail-safe was implemented only at the provider/load layer (empty/whitespace ids → faction not registered → default). A curated faction whose ids are all syntactically valid but unresolvable (typo / removed lord) kept `HasCuratedEntry == true`, `SideCommanderFilter` skipped every null, and the UI patch's `count==0` early-return left the dropdown on the global unfiltered list. The data-flow agent traced "unresolvable ids are warn+skipped" and marked it CONNECTED without asking what the consumer shows when *every* id is skipped.
- **Prevent:** For any "curated overrides default" feature, (1) filter the curated values by existence/resolvability before returning them and fall through to the default path when none survive; (2) add a test for the all-unresolvable case asserting the default path is taken; (3) add a shipped-data regression test cross-checking the real config against real id sources. Extend Agent-5 rule 2c reasoning from "is the collection populated?" to "does the collection's *resolved* form produce a usable result, and if not, is the fallback correct?"
- **Source:** docs/reviews/rca-custom-battle-lords-2026-06-27.md

### Push custom GameStates via `GameStateManager.CreateState<T>()`, never `new`
When pushing a custom `GameState` subclass onto `Game.Current.GameStateManager`, always use `manager.CreateState<MyState>()` then `manager.PushState(state)` — never `new MyState() + PushState`. `CreateState<T>` runs `HandleCreateState`, which assigns `state.GameStateManager = this` (else the state is orphaned) and notifies listeners including `GameStateScreenManager.OnCreateState` → `CreateScreen(state)`. `PushState` alone only activates an already-existing screen, so `new + PushState` skips screen creation entirely (and any `CreateScreen`-prefix screen substitution never fires) — the feature is a silent no-op.
- **Why missed:** Codex review #36 (FiefManagement port, 2026-05-06) — Claude wrote `Game.Current.GameStateManager.PushState(new FiefManagementGameState(fief))`; the entire feature would have been a silent no-op because the Patch36 screen-substitution prefix only fires through `CreateState`.
- **Prevent:** Give the GameState a parameterless ctor (required by the `new()` constraint on `CreateState<T>`) plus an `Initialize(...)` method; create via `CreateState<T>()`, call `Initialize`, then `PushState`. Vanilla precedents: `InventoryScreenHelper.OpenInventory` (`CreateState<InventoryState>()`), `CraftingHelper`. Before writing the consequence callback, decompile `GameStateManager.PushState`, `HandleCreateState`, and `OnCreateState` to confirm the creation pathway.
- **Source:** memory/feedback_gamestate_creation_pattern.md

### Validate input BEFORE a fallback-returning lookup, never after
When a lookup function MAY return a "default"/"fallback" value for invalid input (sentinel + warning log), the caller MUST validate the input's validity BEFORE the lookup whenever the result feeds an allow-list / security / correctness decision. The fallback is for logging-and-survival, not for acceptance — validating the lookup's OUTPUT (`is the returned name in the allowed list?`) doesn't catch the case where the allow-list happens to include the fallback default.
- **Why missed:** Codex review #33 (CharacterCreation race-filter, 2026-05-06) — `RaceManager.GetRaceNameFromId(int)` (`RaceManager.cs:111-132`) silently returns `"human"` for unknown IDs with only a warning. `SetPlayerRace` checked that fallback name against the culture's allow-list; for cultures allowing `"human"` (Mordor, Isengard, Gundabad, Dol Guldur, all vanilla cultures) it preserved the original junk integer. Claude trusted `GetRaceNameFromId` to return a meaningful string per ID without reading the fallback path.
- **Prevent:** For every `GetXxxFromId` / `LookupXxx` / `Resolve` call, read the body; if it logs-and-returns for invalid input, that value is fallback not validation. Pair every lookup with a validator on the same interface (`IRaceManager.IsValidRaceId(int)`, `IMBObjectManager.Contains*`) and run the validator BEFORE the lookup. For new services, expose both `Get*FromId` and `IsValid*Id`. Regression test: lookup returns the fallback → assert the caller rejects (`SetPlayerRace_InvalidFaceGenRaceId_DoesNotPreserve_FallsBackToCultureDefault`). Rule: `.claude/rules/csharp-architecture.md` "Lookup Functions With Fallbacks: Validate Before Lookup".
- **Source:** memory/feedback_validate_before_lookup_with_fallback.md (TAOM.Tests/Features/CharacterCreation/CharacterCreationContentServiceTests.cs)
- **Recurred 2026-10-14 (#792 Codex F1):** `KingdomWarSnapshotAdapter.FloorElapsedDays` turned an invalid clock into day 0, which the daily gate claimed and the load marker wrote; fixed in `5ba8d6c82` with `TryGetElapsedDay`.

### Settings/MCM Clamp helpers must NaN/Infinity-guard
The simple clamp ternary `value < min ? min : value > max ? max : value` returns NaN when `value=NaN` (both `NaN < min` and `NaN > max` are false). NaN then propagates through downstream math (`5f * (1f - NaN) = NaN`) and `comparisonValue < NaN` is always false, freezing whatever comparison gates the next state transition. Every settings-provider clamp must defensive-default on NaN/Infinity.
- **Why missed:** Codex adversarial review of SmartCavalryAI (2026-05-06). The 5-agent /deep-review mechanically verified the `[0..1]` range for `ChargeFormationStrictness` but never enumerated NaN as an input class. A corrupted MCM save / community config producing NaN would freeze cavalry in `Forming` or `Reforming` for the entire battle — no log, no recovery short of mission end. Loader-side validation doesn't help: `TaomSettings.Instance` is populated by MCM at runtime, not from a JSON file.
- **Prevent:** Replace `Clamp(float v, float min, float max)` with `SafeClamp(float? v, float defaultValue, float min, float max)`: `var x = v ?? defaultValue; if (float.IsNaN(x) || float.IsInfinity(x)) return defaultValue; return x < min ? min : x > max ? max : x;`. MCM/SettingsSingleton wrappers are providers too. Reference fix: `Main/Features/SmartCavalryAI/SmartCavalryAISettingsProvider.cs` `SafeClamp`.
- **Source:** memory/feedback_clamp_nan_infinity_propagates.md (docs/reviews/codex-adversarial-smartcavalryai-2026-05-06.md)

### Editor-visible fields on engine-discovered classes ARE config — validate them
Public user-tunable fields (with or without `[EditableScriptComponentVariable]`) on classes inheriting `ScriptComponentBehavior` / `GameModel` / `CampaignBehaviorBase` are functionally identical to JSON/XML config: user-editable, untrusted, flowing into comparisons and native engine calls. Apply the same validation — `TAOM.Core.Validation.FiniteFloatValidator.IsFinite*` BEFORE any range check, sign-flip rejection on directional fields, log + fallback on failure.
- **Why missed:** Codex review (scene-scripts CS_Road, 2026-05-13) caught `Width <= 0f` not rejecting NaN — NaN comparisons return false in IEEE-754, so NaN sneaks past every range check; same `ElevationOffset`/`RepeatU`/`RepeatV` flowed to native `Mesh.AddTriangle`. The `csharp-architecture.md` "Config Providers MUST Validate" rule had the countermeasure but its documented scope was JSON/XML providers only — editor-visible fields weren't classified as config. This was the THIRD shipment of the same NaN bug.
- **Prevent:** For every editor-visible `public float`/`double` field add `FiniteFloatValidator.IsFinite(field)` at the consumer entry point; for `int`/`bool` fields apply range/value-set validation if used as an index, enum lookup, or FSM selector; apply the same gates to `TaomSettings.*Action` boundary lambdas. Bug history: Career cooldown review #31, EditorCacheRebuild review #38, scene-scripts CS_Road 2026-05-13.
- **Source:** memory/feedback_editor_fields_are_config.md (docs/reviews/rca-scene-scripts-cs-road-2026-05-13.md)

### Every player-affecting feature needs an independent player MCM opt-out
Every feature that changes the player's experience must expose an MCM toggle the player can use to turn it off. When the feature gates both player and AI, ship INDEPENDENT "Apply To Player" and "Apply To AI Lords" toggles — not just a single AI toggle plus an all-or-nothing master. The player must be able to exempt themselves while leaving AI gated (and vice versa).
- **Why missed:** Standing instruction from the user, 2026-06-17, on AlignmentRecruitment — *"There should always be an option to turn this off in the MCM for the players also."* The feature had shipped with a master toggle (`EnableAlignmentRecruitment`) + an AI toggle (`EnableAlignmentRecruitmentAi`) but no player-only disable.
- **Prevent:** Default toggle set = a master enable plus per-side `ApplyToPlayer` / `ApplyToAi` bools (each default true). Wire each through the settings provider (`TaomSettings.Instance?.X ?? jsonDefault`) and gate independently in the pure service (`if (isPlayer && !ApplyToPlayer) return inert; if (!isPlayer && !ApplyToAi) return inert;`). The config-provider's field-by-field `sanitized` copy must include the new bool or the JSON value is silently dropped to default — pin it with a valid-JSON parse test. Mirror the committed AlignmentRecruitment pattern.
- **Source:** memory/feedback_player_mcm_optout_toggle.md

### The code path that DISABLES a feature must not sit behind the disable guard
A master toggle promising "off = feature gone" must be able to RETRACT already-applied state (a spawned UI layer, an injected model, a running effect), not just skip NEW work. The classic trap: the retract call lives inside the same tick/handler that early-returns on `!Enabled`, so once the toggle flips off the handler short-circuits before ever reaching the retract — the applied state persists forever. Every runtime read that reflects the feature's visibility/activeness must ALSO fold the master toggle, not just the feature-specific sub-toggle.
- **Why missed:** WotR-momentum (#327, 2026-07-03). `MomentumEnabled` off should hide the on-map meter, but the only `RemoveMapMeter()` caller (`RefreshMapMeter`) sat AFTER `OnDailyTick`'s `if (!MomentumEnabled) return`, so a mid-war disable never reached it; and the indicator VM's `IsIndicatorVisible` folded only `ShowMapMeter`, not `MomentumEnabled`. The meter stayed on screen. Same family as CombatMechanics 2026-07-02 (`GetHorseChargePenetration` returned the tuned value with the master off) — there an unfolded read, here an unreachable retract.
- **Prevent:** For any master toggle whose hint promises "off = no feature," (1) run the retract/teardown path BEFORE the enabled-guard (or on a handler the guard doesn't gate), so flipping off actively removes applied state; (2) fold the master toggle into EVERY runtime visibility/active read, not just the feature's own sub-toggles; (3) add a test/trace: "toggle off mid-run → applied state removed." Agent-5 master-toggle-fold check (rule 2b) must extend from "is the value read folded?" to "can the DISABLE actually execute, or is it behind the disable guard?"
- **Source:** docs/reviews/rca-wotr-momentum-2026-07-03.md finding #2

### No aspirational enum values or state fields
When designing an enum, status report, or per-element outcome type, do NOT add values "for future extensibility" unless there is a concrete caller in the same PR that produces or consumes them. Reserved-for-future names become dead code that either misleads (UI built around an always-zero count) or gets deleted, breaking the unstated future-extension promise. Both outcomes are bad.
- **Why missed:** Deep-review #5 (EquipPresets, 2026-05-06) flagged the data-flow inconsistency — `SlotApplyOutcome.SlotLocked` was declared, had a `case` arm in the service switch, and `PresetLoadResult.SkippedLockedSlots` was a result field, but across the entire codebase nothing returned `SlotLocked` (the adapter only returned Equipped/ItemMissing/ModifierMissing/HeroNotFound/Failed) and `SkippedLockedSlots` was always empty. Design-time reasoning was "future-extension hook for IsLocked enforcement." Caught by deep-review Data Flow Tracing (Agent 5).
- **Prevent:** Every enum value needs ≥1 producer AND ≥1 consumer in the same PR; every status/outcome field must be populated by some path AND read by some consumer; delete `// reserved for X` comments rather than writing them. Test is the gate — if you can't write a test exercising the value/field, it's not real yet. The OK counter-case: a future-tense value with a same-PR producer even if the consumer is just `_logger.LogDebug`. Siblings: `feedback_user_facing_promise_must_match_code.md` (MCM hint drift), `feedback_dont_defer_high_review_findings.md`.
- **Source:** memory/feedback_no_aspirational_enum_values.md

### TaleWorlds computed getters NRE before your `!= null` guard — route through one null-safe chokepoint
A TaleWorlds computed getter (`X => A.B`) dereferences the nested object inside its own body, so `if (party.Culture != null)` is useless — the getter throws the NRE before the comparison runs. `PartyBase.Culture` is `MapFaction.Culture` with no null guard (`PartyBase.cs:255`) and `MapFaction` returns null for a faction-less party. Guard the INNER object: write `party.MapFaction?.Culture`, never `party.Culture` then null-check. `Hero.Culture` and `Settlement.Culture` are plain `[SaveableField]` fields (safe once parent non-null); `PartyBase.Culture` / `PartyBase.BasicCulture` are computed (unsafe) — decompile the getter, don't assume.
- **Why missed:** RCA `docs/reviews/rca-culturefeat-partyculture-nre-2026-06-15.md` — campaign-map hard crash, faction-less Gordan party during `Army.OnSiegeStarted` strength calc. Three compounding factors: (1) TAOM copied vanilla `PartyBaseHelper.HasFeat`'s precedence verbatim, inheriting the unsafe `party.Culture` call; vanilla calls `HasFeat` rarely while TAOM calls party-culture resolution on EVERY party-size/morale/speed/food/upgrade calc (5+ GameModels), reaching faction-less parties vanilla never touches. (2) Fixing TAOM's own boundary does NOT protect the vanilla `base.X()` calls — `DefaultArmyManagementCalculationModel.DailyBeingAtArmyInfluenceAward`, `DefaultBattleRewardModel.CalculateRenownGain`, `DefaultPartySpeedCalculatingModel.CalculateFinalSpeed`, `DefaultPartyTroopUpgradeModel.GetGoldCostForUpgrade` all call the same throwing `PartyBaseHelper.HasFeat`, so the NRE fires inside the base call before TAOM code runs. A data-flow sweep scoped to `Main\` is blind to this. Codex caught the base-call exposure; the fix author + 7 review agents all missed it.
- **Prevent:** One null-safe chokepoint every model routes through — `CultureFeatAdapter.ResolvePartyCulture(PartyBase)` = `party.LeaderHero?.Culture ?? party.MapFaction?.Culture ?? party.Owner?.Culture ?? party.Settlement?.Culture` (preserves vanilla precedence, every step `?.`). When you copy a vanilla helper, list the entities vanilla calls it on vs the entities TAOM will. When you override a GameModel that calls `base`, decompile the base method and audit what it dereferences. For the vanilla-base-call exposure the root fix is a Harmony Prefix on the shared helper itself (`PartyBaseHelper_HasFeat_Patch` in `Patch18_CulturalFeats`: `__result = ResolvePartyCulture(party)?.HasFeat(feat) ?? false; return false;`) — one patch fixes every base + future caller instead of reimplementing N base methods. Deep-review Agent 2 (API compat) and Agent 5 (data flow) are positioned to catch this. In-game confirmed 2026-06-15, committed 0046eaf, #281. Related: `feedback_widening_settlement_type_gate_audit.md`, `feedback_ported_data_upstream_bugs_vanilla_baseline.md`.
- **Source:** memory/feedback_taleworlds_computed_getter_nre_route_through_chokepoint.md (docs/reviews/rca-culturefeat-partyculture-nre-2026-06-15.md)

### Cross-feature handshake when two features share an adapter and one writes back state
When feature A and feature B both patch the same `TaleWorlds.MountAndBlade.X` class via the same shared `IXxxAdapter` AND at least one writes back state (`SetX` / `SetPositioning` / `SetMovementOrder`), they silently fight each other every frame. /deep-review reviews features in isolation, so this cross-feature data-flow gap is invisible to per-feature audits. Default handshake rule: more-specific feature wins over more-general.
- **Why missed:** Codex adversarial review of SmartCavalryAI (2026-05-06). MixedFormations (Patch30) and SmartCavalryAI (Patch31) both attach to `Formation`. SmartCavalryAI's `ApplyChargeLine` calls `Formation.SetPositioning` for a wide cavalry line; MixedFormations' Prefix on `GetOrderPositionOfUnit` then runs per-unit and overrides those positions if the formation has a layout. Horse-archer cavalry (≥10 units, ≥20% ranged: Khuzait, Easterlings, Rohirrim) satisfies MixedFormations' is-mixed heuristic, so the cavalry line is silently undone for exactly the factions where it matters most. Tick order doesn't help — Patch30 fires per-unit on every position query, not at tick-start.
- **Prevent:** Before writing the second feature, inventory which TaleWorlds types it patches, which OTHER TAOM features patch them, which of those WRITE back state (read-only Postfixes don't conflict), and for each writer/other pair design the handshake — the "loser" excludes the "winner"'s domain (MixedFormations added `if (formation.RepresentativeIsCavalry) return false;` to its mixed-formation detector AND `ComputeUnitPlanePosition`). Document the handshake in both features' docs. Test: stub the adapter to return the second feature's state (`formation.RepresentativeIsCavalry.Returns(true)`) and verify the first feature excludes it. Reference fix: `Main/Features/MixedFormations/FormationLayoutService.cs`.
- **Source:** memory/feedback_cross_feature_handshake_via_shared_adapter.md (docs/reviews/codex-adversarial-smartcavalryai-2026-05-06.md)

### Overriding a per-party capability GameModel must mirror the engine's cross-party propagation
A per-party capability `GameModel` is NOT a per-party-isolated decision — the engine propagates and recomputes the result across the army attachment tree and the on-land/at-sea lifecycle, so a naive gate desyncs armies. For naval: `MobileParty.IsCurrentlyAtSea` setter loops `_attachedParties` (force-propagates), `NavigationCapability` getter recomputes each party from its OWN `HasNavalNavigationCapability`, and on transition `FinishNavigationTransitionInternal` re-paths each attached party via `ComputePath(MoveTargetPoint, NavigationCapability, ...)`. Mirror the donor's attached-to inheritance and encode the lifecycle (already-at-sea ⇒ capable regardless of toggles, to reach land).
- **Why missed:** Codex review 2026-06-24 (NavalTravel #296). `TaomPartyNavigationModel.HasNavalNavigationCapability` first keyed only on `mobileParty.IsMainParty`; with `ApplyToAi=false` a player-led army's attached AI parties reported non-naval, but the engine forced them to sea with `Default`-only navigation → couldn't path on water → stranded/desync. The donor (NavalDLC `NavalPartyNavigationModel`) encoded attached-to inheritance (a non-leader inherits its army leader's capability); the TAOM port dropped that limb when it swapped the ship-gate for a config-gate. Rewriting ONE method of an otherwise-faithful engine-model port consumed the audit budget and the method's OTHER behavioral limbs flew through unaudited (same shape as `feedback_native_port_hot_path_audit`). /deep-review missed it; Codex caught it.
- **Prevent:** Before overriding a per-party capability/navigation GameModel, decompile the engine consumer of the result and trace how it PROPAGATES (army/attached parties) and RECOMPUTES (per-party getters). Mirror the donor's attached-party inheritance (non-leader inherits `AttachedTo.HasNavalNavigationCapability`). Encode the lifecycle: unified rule `if (isAtSea) return true; if (!enabled) return false; if (CanSail) return true; return !isMain && attachedLeaderCanSail;`. When you keep N-1 limbs of a faithful port and rewrite limb N, re-audit limb N's ENTIRE behavior. Extract the decision to a pure service method (`HasNavalCapability(isMain, isAtSea, attachedLeaderCanSail)`) and pin with a decision-matrix test (GameModel boundary is in-game-only per ADR-008). RCA: `docs/reviews/rca-navaltravel-2026-06-24.md`.
- **Source:** memory/feedback_gamemodel_capability_engine_propagation.md (docs/reviews/rca-navaltravel-2026-06-24.md)

### Research the engine SCALE before modifying any `AgentDrivenProperties`
Before writing any `agentDrivenProperties.X += value` / `*= value`, decompile the vanilla code that CONSUMES that property to understand its scale, range, and gameplay effect. API existence checks pass while the modification fails at the semantic level.
- **Why missed:** Phase IV career abilities shipped with 3 critical unit-scale bugs — cavalry charge added raw 25 to a normalized 0.001-scale property (+25000% damage), infantry damage reduction modified `ArmorEncumbrance` (affects movement weight, not incoming damage), and tuning XML mixed decimal fractions with whole-number percentages. All passed API existence checks but failed semantically because the engine's use of the values was never checked.
- **Prevent:** After verifying a property EXISTS via `ilspycmd`, also decompile the vanilla GameModel/Mission code that READS it; inspect the baseline value range in-game before adding buffs; for damage-path effects trace through `ApplyDamageReductions` / `ApplyDamageAmplifications`, not stat properties; standardize all tuning XML as whole-number percentages and have executors always divide by 100.
- **Source:** memory/feedback_engine_scale_research.md

### Decompile the SETTER/METHOD BODY before mutating TaleWorlds VM or guarded engine state
Before assigning to any TaleWorlds VM property post-construction (`SelectedIndex`, `SelectedItem`, `Index`, `Current*`), decompile the setter body — not just the signature. Surface API verification is insufficient and vanilla-pattern mirroring is dangerous when the lifecycle context differs. The same extends to METHODS whose entire body is wrapped in a guard, and to every vanilla method that mutates the same state on the same code path (decompile the call chain, patch the LAST writer).
- **Why missed:** Three compounding instances. (1) Codex review #30 (CustomBattles filter+cap, 2026-05-04): `ItemList.Clear() + AddItem(*N) + SelectedIndex = 0`, but `SelectorVM<T>.SelectedIndex` setter has `if (value != _selectedIndex)` — vanilla inits player side `_selectedIndex = 0`, so the assignment was a no-op; `SelectedItem` kept pointing at a removed `CharacterItemVM` and the battle launched with the wrong commander. Vanilla `RefreshValues()` uses the same sequence but at construction time when `_selectedIndex == -1`. (2) CCBodyProperties 2026-05-06: `CharacterObject.UpdatePlayerCharacterBodyProperties` wraps its entire body in `if (IsPlayerCharacter && IsHero)` and doesn't call base, so a /deep-review agent quoted what was INSIDE the guard while omitting the guard itself — accurate snippet, wrong behavior. (3) Second CCBodyProperties iteration: `OnCultureSelection → InitializePlayersFaceKeyAccordingToCultureSelection` is a SECOND vanilla writer firing moments after ours, four hops downstream of the patched entry point, clobbering our body with the culture default.
- **Prevent:** Decompile the setter/method body and look for `if (value != _backingField)` early-returns, `_onChange?.Invoke`/`OnPropertyChanged` fired only inside the guard, and wrapping `if`/`try`/`lock`. Identify the lifecycle context — what value does the backing field hold when your code runs? Use the type's `Refresh()` escape hatch, or cache `AccessTools.Field` once and `field.SetValue(vm, sentinel)` before reassignment (never intermediate-value `prop = -1; prop = 0;` — many setters crash on the sentinel). For guarded engine methods, write the underlying state directly AS WELL as calling the high-level method. Map the entire call chain mutating the same state and patch the LAST writer (postfix the highest-level template method, e.g. `OnCultureSelection`). Cross-reference 1.2 vs 1.3 hook locations for refactored CC code (sealed `CharacterCreationContent` moved overwrite logic to stage VMs). Rule: `.claude/rules/gui-ui.md` "TaleWorlds VM property setters: verify no-op early returns". Reference: `Main/Features/CustomBattles/Hooks/CommanderSelectorRebuilder.cs`, `Main/Features/CharacterCreation/Hooks/CharacterCreationCultureStageVM_OnCultureSelection_Patch.cs`.
- **Source:** memory/feedback_taleworlds_vm_setter_decompile.md

### Overriding one getter in an engine derived=A op B family breaks every combination/read site
When you Harmony-patch / override ONE getter that is an operand of a TaleWorlds derived-value relationship (`derived = A op B`), grep every call site of the sibling operands AND every direct reader of the getter, and audit each — they live in unrelated files and a per-file review of your patch never sees them. The override looks correct in isolation; the breakage only appears at the combination/read site.
- **Why missed:** TroopWeight phantom-wounded bug (2026-06-07). The feature Postfix-weighted `PartyBase.NumberOfAllMembers` (correct for party-size budgeting) but left the sibling `PartyBase.NumberOfHealthyMembers` unweighted (it feeds gameplay — battle supply, casualty tracking, sacrifice limits). FOUR vanilla display surfaces compute `wounded = NumberOfAllMembers − NumberOfHealthyMembers` in three unrelated files (`CampaignUIHelper`, `GameMenuPartyItemVM`, `PartyBaseHelper`); the weight surplus rendered as phantom wounds ("62 troops / 16 wounded", no battle). The engine never stores "displayed wounded" — every consumer recomputes `all − healthy`. SECOND leak (SettlementFood, 2026-06-18): `DefaultSettlementFoodModel` reads `GarrisonParty.Party.NumberOfAllMembers / 20` DIRECTLY for garrison food (a direct read, not a combination); weighting is wrong for food (food is headcount) → elite garrisons ate 2-3× intended → chronic starvation. Same family as `feedback_review_blindspots` (files-in-isolation) and `feedback_cross_feature_handshake_via_shared_adapter`.
- **Prevent:** Before overriding a getter in a family like `{NumberOfAllMembers, NumberOfHealthyMembers, NumberOfWoundedTotalMembers}` (or any `total = healthy + wounded` / `net = gross − x` triple), decompile and grep the OTHER operands' call sites AND `grep -r "\.NumberOfAllMembers"` across decompiled vanilla for ALL direct readers; classify each (party-size-budget = intended vs food/AI-strength/capacity/wages = probably not). When display-only, add a display-only Postfix that rewrites the combined output — do NOT weight the gameplay-feeding sibling globally. Fix shape: `TaomSettlementFoodModel : DefaultSettlementFoodModel` adds back `(weighted − raw)/divisor` so the food term uses the RAW count while the global getter stays weighted. Cache note: prefer `ConditionalWeakTable<EngineObj, box>` over `Dictionary<int hashcode, ...>` for per-engine-object caches (reference-keyed, auto-evicting). RCAs: `docs/reviews/rca-troopweight-phantom-wounded-2026-06-07.md`, `docs/reviews/rca-settlement-food-2026-06-18.md`; feature: `docs/features/settlement-food.md`.
- **Source:** memory/feedback_weighted_getter_in_derived_family.md (docs/reviews/rca-troopweight-phantom-wounded-2026-06-07.md, docs/reviews/rca-settlement-food-2026-06-18.md)

---

### GameModel override bodies allow no inline decision logic — extract to a service
A GameModel override body is binary: either a single constant/expression (`MaxCharacterTier => 10`) OR boundary conversion (perk check, adapter wrap) plus a direct delegate to an injected service. Any `if` / `foreach` / `switch` / branching `yield return` / multi-line computation inline is a violation regardless of line count — the <150-line cap is a ceiling, not the test.
- **Why missed:** Codex flagged `TaomSiegeEventModel` (defender trebuchets, 2026-04-20 review) — a 6-line `yield return` with one conditional perk branch, rationalized as "trivial enough to skip the service" by pointing to `TaomCharacterStatsModel` (`MaxCharacterTier => 10`) as precedent. But that model is a literal constant, not decision logic; the deep-review Standards agent made the same error and passed the file.
- **Prevent:** If the override body has `if`/`foreach`/`switch`/branching `yield`/>1 computed expression, extract to a service — don't negotiate "trivial length." The only legal inline ops are perk checks, adapter wrapping, and a direct service call. A Standards reviewer must inspect the body, not accept "PASS — under 150 lines." Rule: `.claude/rules/gamemodels.md` Rule 4.
- **Source:** memory/feedback_gamemodel_inline_logic.md

### No service locator inside services / VMs / engines — constructor-inject
`IoC.Resolve<T>()` / `ResolveAll<T>()` inside a service, ViewModel, engine, helper, or hook violates the constructor-injection rule. Resolve only at boundaries: Harmony patch static methods, `ScreenBase` subclasses, UIExtenderEx `[ViewModelMixin]` constructors (the library builds each mixin with `Activator.CreateInstance(type, viewModel)`, so it cannot take constructor injection; a resolve in a mixin's `OnRefresh`, tick or command handler is still a violation), `CampaignBehaviorBase` ctors, `GameModel` ctors, `SubModule.cs`, and static `OpenXxx()` helpers. A `try { IoC.Resolve<T>() } catch {}` guard is worse than an exception: it silently returns null in production and hides test-time failures.
- **Why missed:** Review #26 (2026-04) — `CareerScreenVM` resolved `ICareerConfigProvider` inline and guarded `IModLogger` with try/catch; DryIoc isn't configured in unit tests, so 8 `CareerScreenVMTests` threw NRE past the "no career set" guard. The try/catch had been seeded as a "minor convenience," normalizing the anti-pattern. The rule existed in `csharp-architecture.md` but wasn't mechanized in the standards agent.
- **Prevent:** Add every dependency as a constructor parameter; resolve at the caller and pass down. Standards agent greps `IoC.Resolve<` outside boundary classes (Agent 1 rule #9). Never treat pre-existing test failures as "background noise" — investigate immediately.
- **Source:** memory/feedback_no_service_locator_in_services.md

### Don't mirror an existing standards violation into net-new code
When a sibling method already breaks a rule (inline `IoC.Resolve` + branch, inline decision logic, a wrong fallback order), copying its shape into a NEW method propagates the defect — and rule-4 / service-locator fire on the fresh code regardless of the pre-existing one. Treat an adjacent method as a *pattern to audit*, not a *pattern to clone*.
- **Why missed:** deep-review (2026-06-26, career phantom-passive wiring) — `TaomPartyHealingModel.GetDailyHealingHpForHeroes` was written by mirroring the file's pre-existing `GetSurvivalChance`, inheriting its inline `IoC.Resolve<ICareerPassiveService>()` + branch (a service-locator + rule-4 violation) AND a reversed `LeaderHero ?? Owner` vs `Owner ?? LeaderHero` resolution order. The sibling "looked canonical" because it shipped.
- **Prevent:** before copying an adjacent method, grep it against `gamemodels.md` rule 4 + the no-service-locator rule. If the sibling violates, write the new method to the *correct* pattern (ctor-inject + delegate to the service's `ApplyFactor`/`ApplyFlat`) and, when cheap, fix the sibling in the same pass to remove the inconsistency. Constructor-inject the dependency even if the registration is one extra `IoC.Resolve` at the `SubModule.cs` call site.
- **Source:** docs/reviews/rca-career-phantom-passives-2026-06-26.md

### A boundary class reading `TaomSettings.Instance` directly is NOT a service-locator/ADR-008 defect
The `*SettingsProvider`-injection pattern (~30 TAOM features wrap MCM reads in one) is for SERVICES and unit-tested classes. A boundary — GameModel, Harmony patch, runner/orchestrator, static IL-call target — reading `TaomSettings.Instance?.X ?? default` directly is fine and well-precedented: `TroopWeight/Hooks/*` (×8), `TaomSettlementFoodModel`, `PartyIconScaleConfig` all do it. Don't flag it as a violation — the consumer isn't unit-tested, so a provider adds an interface + class + IoC registration for **zero testability win** (`simplicity-criterion.md` reject: tiny win + added complexity).
- **Why missed:** deep-review Standards Agent 1 (2026-06-25) flagged `ShaderPrecompileRunner.Begin()`'s direct read as an ADR-008 violation, over-generalizing the service-only convention to a boundary. Claude disputed with grep evidence; Codex independently disputed the same suspect. The flag burned two reviewers' effort on a non-defect.
- **Prevent:** before flagging a direct `TaomSettings.Instance` read, classify the reader. Service / VM / engine / tested class → provider required (the existing rule). Boundary (GameModel / Harmony patch / runner / static IL target, per ADR-008, game-only) → direct read is acceptable; the runner declares its boundary status in its own header comment.
- **Source:** docs/reviews/rca-shader-precompile-phase0-2026-06-25.md

### `MissionBehavior` subclass must not declare `BehaviorType => Logic` unless it inherits `MissionLogic`
A class inheriting `MissionBehavior` (not `MissionLogic`) MUST return `MissionBehaviorType.Other`, never `Logic`. `Mission.AddMissionBehavior` does `MissionLogics.Add(behavior as MissionLogic)`; the cast yields null for a non-`MissionLogic` type, the null is appended, and `CheckMissionEnded` (10s cadence) NREs on the null slot ~10s into every battle. Only return `Logic` if the class actually inherits `MissionLogic`.
- **Why missed:** The original DLLs of the MixedFormations / SmartCavalryAI / SiegeDismount ports all declared `(MissionBehaviorType)1` = `Other` (correct); the 2026-05-07 port commits flipped them to `Logic` by cargo-culting a sibling template without checking the base class. A second wave shipped from the vendored `BehaviorTreeWrapper.dll`. RCA: `docs/reviews/rca-looter-battle-nre-2026-05-24.md`.
- **Prevent:** Default any `MissionBehavior` subclass to `BehaviorType => Other`; only `Logic` when it `: MissionLogic`. When porting, copy the original `BehaviorType` getter literally and resolve the numeric cast to a name by decompiling the **installed** enum (`Logic=0, Other=1` on both 1.3.15 and 1.4.5) — never infer the value from the bug story. Audit a source-grep of `BehaviorType` AND every vendored DLL under `Main/_Module/bin/...`. Regression test asserts `typeof(MissionLogic).IsAssignableFrom(typeof(BehaviorTreeMissionLogic))`.
- **Source:** memory/feedback_missionbehaviortype_logic_requires_missionlogic_inheritance.md

### Reconstructing a clamped value from its clamped result is impossible — cache the pre-clamp original
When a computation clamps/floors a value and a SECOND consumer later needs the pre-clamp original, it cannot be reverse-engineered from the clamped result — the clamp is lossy (many originals map to the same floored output). Cache the original at compute time and hand it to the second consumer.
- **Why missed:** the TroopWeight count→limit rework deflated the party-size limit by `ComputeSizePenalty = clamp(weighted−raw, 0, base−1)`, then the shed hook reconstructed `trueBase = deflated + surplus`. Correct in the UNCLAMPED branch; but when clamped, `deflated=1` regardless of the true base, so the reconstruction overshot (`121` vs true `100`) and the shed UNDER-trimmed exactly the elite-heavy post-upgrade parties it exists to police. The author reasoned the algebra from the unclamped case and never re-checked it against the clamp branch written 20 lines earlier. Data-flow deep-review agent caught it (2026-07-11).
- **Prevent:** any time a value is clamped/floored/saturated and something downstream needs the raw pre-clamp input, cache the input (a `ConditionalWeakTable<Entity,int>` for per-entity state) — do NOT recover it from the output. Fix: `ApplyPartySizeWeightPenalty` caches the pre-penalty base; the shed reads `GetTrueBaseSizeLimit`.
- **Source:** `docs/reviews/rca-troopweight-count-to-limit-2026-07-11.md` finding #1.

### Gating a feature OFF requires path enumeration, not layer gating
When adding a kill-switch, mission-type gate, or master toggle that must make a feature **inert**, enumerate every entry point the feature owns (Harmony patches, `MissionBehavior`s, `CampaignBehavior`s, GameModel overrides, UI handlers) and every path from each to an engine write. Gate at a point that dominates all of them, or gate each one. Gating the *service* and inferring the *feature* is covered is the trap: a boundary class doing "per-agent boundary work" with no service abstraction — a legitimate, documented TAOM pattern — is exactly the path that gets missed.
- **Why missed:** the siege-guard changeset (2026-07-16) gated `CavalryChargeService.HandleChargeOrder`/`Tick` on `IsFieldBattle`, because that was the path the crash hypothesis ran through (Patch31 postfix → native `SetPositioning`). But `SmartCavalryAIMissionBehavior.OnMissionTick` also calls `ApplyCollisionAvoidance`, which writes `agent.SetMovementDirection` per mounted unit per frame **bypassing the service entirely** — so with `AvoidFriendlies` (default `true`) the feature kept manipulating cavalry every frame in a siege, which is precisely what the change claimed to stop. An earlier research pass had even surfaced `ApplyCollisionAvoidance`, but only to refute a null-mount NRE theory; it was filed as "not a crash risk" and never re-examined as a *suppression* path. Only deep-review Agent 5 (Data Flow) caught it — Agents 1/3 are scoped to **changed files**, and the bypass lived in a file that was not in the diff.
- **Prevent:** grep the whole feature folder for direct engine writes (`Set*`/`Add*`/`Remove*` on `Agent`/`Formation`/`Team`) and confirm each is downstream of the gate. **Corollary: for a "turn this feature off" change, the diff is the wrong review scope** — brief the reviewer on the feature folder, not the changed files. This generalizes the deep-review Agent 5 "master-toggle fold check", whose scope covered *GameModel overrides* but not *behavior-class boundary work*.
- **Source:** `docs/reviews/rca-siege-guards-2026-07-16.md` finding #1.
### A GameModel override's disabled path must be `return base.<Method>(...)`, never a computed "off" value
Folding a master toggle inside the SERVICE is not the same as restoring vanilla. A `GameModel` is not "our feature" -- it is a policy oracle the ENGINE consults for every entity, including ones our feature never touched. BannerBearers (2026-07-16) folded `Enabled` correctly at the service layer (`GetDesiredBearerCount` returned 0 when off) and the model passed that 0 straight to the engine. Vanilla returns `1`. So with the feature "disabled", a formation bannered by vanilla's own hero-captain path (`GeneralsAndCaptainsAssignmentLogic`) or by the player's Order-of-Battle screen -- neither of which TAOM intercepted at the time; since #576 `TaomBattleInitializationModel` closes that screen for an enlisted soldier, and the banner model still defers -- kept its banner item and got **zero bearers**: strictly worse than vanilla, not equal to it. Three sibling overrides leaked the same way (a tuned troop-count threshold the engine's own `CanFormationDeployBannerBearers` reads, a race gate narrowing vanilla's eligible set, an equipment backstop).
- **Why missed:** the reviewer reasoned "our feature does nothing when off" and treated that as identical to "the engine behaves as it would without us". The existing master-toggle-fold rule's worked example (CombatMechanics `GetHorseChargePenetration`, 2026-07-02) is about a config value read WITHOUT folding the toggle -- so a reviewer checking "does this override read `IsEnabled`?" ticks the box. This instance reads the toggle and still leaks, by answering with a toggle-aware `0` instead of deferring. "Folded the toggle" and "restored vanilla" are different properties; only the second is what the hint promises. Also: an override shaped like `=> _service.Value` LOOKS like the rule's legal "single expression" form, so it draws no scrutiny.
- **Prevent:** for every `GameModel` override, write the disabled path as literally `return base.<Method>(...)`. If an override cannot express its disabled path as a base call, it does not belong in that slot. At review time, check the *disabled return value* against vanilla's *actual* return value -- not merely that `IsEnabled` is read somewhere on the path.
- **Source:** docs/reviews/rca-banner-bearers-2026-07-16.md (findings 2/3/5/6). Second instance of the master-toggle-fold class after docs/reviews/rca-combat-mechanics-2026-07-02.md.

### An absolute count subtracted from an `ExplainedNumber` must be scaled into the BASE frame first
`ExplainedNumber.Add(v)` does `BaseNumber += v`; `AddFactor(v)` does `SumOfFactors += v`; the result is `BaseNumber * (1 + SumOfFactors)`. So **an `Add` is always multiplied by `(1 + SumOfFactors)` no matter when it runs** — factors are summed, not sequenced, and call ORDER cannot clamp or scope an `Add`. Any value you derived from `limit.ResultNumber` (or that is an absolute body/gold/item count) is in the RESULT frame; subtracting it raw over-applies it by `value × SumOfFactors` for every factor-boosted entity. Divide by `(1 + SumOfFactors)` before the `Add` — gate the scale as a positive requirement (`if (!(scale > eps)) return;`) so NaN and factor-cancelled (`SumOfFactors <= -1`) frames skip rather than poison. Corollary: a result-frame clamp (`penalty <= baseLimit - 1` to keep the limit ≥ 1) only holds if the subtraction is frame-converted; applied raw, the floor silently breaks for factor-boosted entities.
- **Why missed:** TroopWeight's count→limit rework (2026-07-11) shipped `limit.Add(-penalty)` with a comment reasoning that it was "applied last so the surplus is clamped against the feat/career-boosted limit" — reasoning about call ORDER without reading `ExplainedNumber`'s arithmetic. Ordering is irrelevant; the comment was actively teaching the wrong model. The 2026-07-11 5-agent review + Codex pass both read the method and neither opened the struct. Every factor-boosted culture (Mordor +10% … Goblin +40%) was over-taxed for 6 days.
- **Prevent:** when mutating an `ExplainedNumber` you did not construct, state in a comment which FRAME your value is in before calling `Add`/`AddFactor`. Unit-test the factor case explicitly: construct `new ExplainedNumber(base)`, `AddFactor(f)`, apply, assert the exact `ResultNumber` (a no-factor-only test passes on the buggy code). That known live sibling, `CareerPassiveService.ApplyFlat` amplifying flat "+N party size" passives the same way (+6 reading as +8.4 at Goblin +40%), was FIXED on 2026-08-18 during the #461 review: it now divides the factor frame back out. See the "flat Add on a shared ExplainedNumber" entry below.
- **Source:** docs/reviews/rca-troopweight-result-frame-2026-07-17.md (finding 1). Signatures verified against installed v1.4.7 `TaleWorlds.CampaignSystem.ExplainedNumber` (`Add`:227, `AddFactor`:242, `_unclampedResultNumber`:149, `ResultNumber`:115).

### Guard the float→int CAST, not the integer arithmetic downstream of it
`(int)float.NaN` **and** `(int)float.PositiveInfinity` are both `int.MinValue` on net472/x64, and `int.MinValue - 1` underflows (unchecked — TAOM does not set `CheckForOverflowUnderflow`) to `int.MaxValue`. So a guard written as `int head = value - 1; if (head <= 0) return 0;` — intended to reject a degenerate value — reads a poisoned input as the LARGEST possible budget and returns a plausible-looking result. Verified on net472: `ComputeSizePenalty(10, 200, (int)float.NaN)` returned **190**, not 0. Validate finiteness at the cast (`FiniteFloatValidator.IsFinite`), and write the integer gate as a positive requirement on the value itself (`if (baseLimit < 2) return 0;`) so the subtraction is unreachable for degenerate inputs.
- **Why missed:** **5th instance of the NaN-gate class** (Career cooldown #31, EditorCacheRebuild #38, CS_Road 2026-05-13 — all CONFIG floats; CombatMechanics 2026-07-02 — ENGINE floats at decision gates; this — a float→int CAST). Each recurrence happened because the rule's scope was exactly one category narrower than the bug. Here the author applied the engine-float rule rigorously to the gate being *written* (`!(scale > MinFactorScale)`) and not at all to the pre-existing cast two lines above it in the same method. 4 of 5 deep-review agents structurally couldn't see it; the data-flow agent found it by tracing the float→int→guard path end to end.
- **Prevent:** the NaN-gate rule now covers three categories — config floats at load, engine floats at runtime decision gates, **and float→int casts feeding integer guards**. When touching ANY method, gate every float→decision path in it, not only the lines you added. Ask: "what int does this cast produce for NaN/±Inf, and does that value defeat any guard downstream?" Add one regression test per cast asserting the degenerate input yields the safe result. If a 6th instance appears in a category this list doesn't name, widen again rather than patch the instance.
- **Source:** docs/reviews/rca-troopweight-result-frame-2026-07-17.md (finding 3). Rule file: `.claude/rules/csharp-architecture.md` "Engine-Float Decision Gates".

---

### A cache key must capture everything the cached answer depends on
A memo keyed on a service method's *input* is only correct if that input determines the output. `MenuLinkStyleRewriter` cached (menu text -> rewritten text), but the rewrite depends on the linked objects' **culture**, reachable only through the lookup the cache exists to skip. Menu text is byte-identical before and after a culture conversion, and across a load of a different save — so the cache could return a stale faction colour with nothing to indicate it.
- **Why missed:** the key was chosen because it is what the function receives, not because it is what the answer depends on. The test asserted the cache *hit* (`ResolvesLookupOnlyOnce`), which pinned the defect as intended behaviour — a test written from the mechanism can only confirm the mechanism runs.
- **Prevent:** before adding a cache, write down what the output depends on and confirm the key covers all of it. A dependency outside the key needs an invalidation signal; with no cheap signal, do not cache. Then ask what the cache actually saves — if the guarded path runs once per UI interaction, delete it rather than fixing it. Any regression test must vary a *dependency* while holding the *key* constant.
- **Source:** MenuLinkColors deep review 2026-07-26 (HIGH). RCA: `docs/reviews/rca-menu-link-colors-2026-07-26.md`

---

### Clamp a cross-field invariant where the sources converge, not once per source
`WarOfTheRingService.GetEffectivePhaseDays` selects `(phase1Day, phase2Day)` from four sources — MCM sliders, JSON, JSON test-mode, compiled defaults. Only the JSON pair was validated, so an equal or inverted pair from any other source reached `CheckPhaseTransition`, whose two guards are sequential `if`s over an in-place `CurrentPhase` mutation: both transitions ran in one call and `IsengardWar` was never observable to the map meter, momentum service, or save. Per-source validation scales linearly with sources and drifts — N sources means N chances to forget the N+1th. Clamp once at the fan-in (`phase1 = max(1, phase1); phase2 = max(phase1+1, phase2)`), and keep per-source validation only for the job a silent clamp cannot do: **warning the author their input was wrong**.
- **Why missed:** **2nd instance of the dual-surface class** (CombatMechanics 2026-07-02 — JSON enforced `autoKnockdownWeightRatio >= neutralWeightRatio`, the MCM slider clamped to a bare `[2,30]` and recreated the exact state the JSON invariant prevented). Here the change was a four-constant retune, so it did not *present* as config-provider work and the validation rule never came to mind — even though all four constants are user-editable config and one is a live in-game slider. The validator's `<` also reads as correct in isolation; it is only wrong because of control flow in a different file. And every existing test pinned `IsAvailable = false` in `Setup()`, leaving the MCM branch at **zero** coverage behind a healthy-looking count of 25 tests.
- **Prevent:** (1) the config-validation rule is triggered by the **nature of the value**, not the size or shape of the diff — a one-line constant edit to a user-editable value carries it. (2) A guard whose correctness depends on control flow elsewhere must be reviewed with that file open. (3) Verify MCM min/max actually clamp — in MCM 5.12.1 `[SettingPropertyInteger]` bounds are UI-only metadata and `BaseSettingsJsonConverter.ReadJson` assigns with no range check, so a stale settings file bypasses them. (4) When a service selects among N sources, assert a test exercises each branch; test counts do not measure branch coverage.
- **Source:** WotR phase-day deep review 2026-07-30 (2 HIGH). RCA: `docs/reviews/rca-wotr-phase-ordering-2026-07-30.md`

---

### A doc comment citing a precedent is a claim, not evidence — open the file
`MomentumSettingsProvider` re-clamps every MCM value it exposes and documents itself as following the "TaomSettingsProvider precedent". `TaomSettingsProvider` implements no such thing — it is four raw pass-through properties. An author reading that comment would conclude the pattern was already established repo-wide and skip the check.
- **Why missed:** the comment was written by an author who assumed the sibling did what they were doing rather than reading it, and it then sat in the codebase asserting a false fact with the authority of a code comment. Nothing verifies comment claims.
- **Prevent:** when a comment, doc, or agent report cites a precedent, sibling, or "existing pattern" as justification, open the cited file before relying on it — the same evidence-over-claims discipline applied to review findings. When writing such a comment, cite the specific file and member you actually read.
- **Source:** WotR phase-day deep review 2026-07-30. RCA: `docs/reviews/rca-wotr-phase-ordering-2026-07-30.md`

### A campaign-only GameModel leaves Custom Battle on the vanilla model (2026-09-26)
`TaomBattleBannerBearersModel`, which keeps trolls from carrying standards, was added on the campaign starter only;
Custom Battle builds `CustomBattleBannerBearersModel` off a `BasicGameStarter`, so the vanilla gate alone ran there
and hill trolls raised banners in every troll smoke. The registration comment even said "Custom Battle ... is
unaffected", which was true of the density policy and false of the race gate.
- **Why missed:** the model was written for the campaign policy, and the race gate rode along without anyone asking
  which game types it had to cover.
- **Prevent:** for every model rule, ask whether it must hold in Custom Battle too; if it must, add a Custom Battle
  subclass in `SubModule.RegisterCustomBattleModels` (the morale, agent-stat and now banner models are the shape),
  carrying only that rule.
- **Source:** `docs/features/banner-bearers.md` "Race gate".

### A Custom Battle twin must be hand-wired, and must not extend the Sandbox model (#788, 2026-10-09)
The Combat Mechanics damage rules (crush-through, cleave, stagger, charge knockdown, Signature Strikes knockdown) lived only in `TaomCombatMechanicsModel`, so Custom Battle ran vanilla for all of them. The Custom Battle damage slot was already taken by a model a feature module declared, and the docs recorded the gap as a fact ("the rest of Combat Mechanics stays campaign-only") instead of a decision.
- **Why missed:** the module-declared model looked like the Custom Battle model, so nobody asked what the campaign model carried that it did not. Registering the campaign model there is not an option: it derives from `SandboxAgentApplyDamageModel`, which reads `Campaign.Current` on the first mounted hit and throws.
- **Prevent:** a Custom Battle twin extends the engine's Custom Battle base and is added in `RegisterCustomBattleModels`; a module may not declare a slot that method fills (the module step runs after it, the last model added wins, and a module fault drops the model for the session; `FeatureModulesTests` pins it). When you mirror a campaign model, pin the twin's hook call order against the campaign model's IL, and document each place the Custom Battle base answers differently from Sandbox's. A doc line that says a rule is campaign-only needs a named reason, or it is a gap. When a mode's behaviour changes, sweep the docs by the mode name ("Custom Battle") together with the mechanics' names, not only by type name.
- **Source:** `docs/features/combat-mechanics.md` "Custom Battle".

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/modding/balance-levers.md](../../modding/balance-levers.md)
- [docs/modding/troubleshooting.md](../../modding/troubleshooting.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/lessons/campaign-mechanics.md](./campaign-mechanics.md)
- [docs/reviews/rca-v1.5.2-bodydiff-2026-09-14.md](../rca-v1.5.2-bodydiff-2026-09-14.md)

<!-- backlinks-end -->
### Gate the rule, not the call site

When gating a behaviour on an environment flag (co-op presence, feature toggle), grep every caller
of the underlying service method and every input path that reaches it BEFORE deciding where the
gate goes. Hand-gating N sites is only correct if you proved N.

**Why missed:** #370 gated TAOM's diplomacy vetoes at the Harmony prefixes. The same three rules
(`IsWarAllowed` / `ShouldBlockPeace` / `IsAllianceDecisionAllowed`) were also consumed by
`TaomKingdomDecisionPermissionModel` (3 overrides, reached from `DeclareWarDecision.IsAllowed()`)
and `TaomDiplomacyModel.IsAtConstantWar` — both left enforcing. The deep-review data-flow agent
found the first and missed the second, because `TaomDiplomacyModel` was not in the changeset and the
agent's scope was the diff. Same changeset: the time-acceleration UI was suppressed while the
E / Space / Ctrl+Space keybinds driving the same service stayed live.

**Prevent:** a caller-enumerating test that scans the whole source tree rather than the diff —
`CoopVetoClassificationTests.EveryConsumerOfADivergenceProneDiplomacyRule_AlsoReadsTheCoopFlag`.
Verify it is non-vacuous by confirming it detects the known consumers. Corollary: suppressing a
widget is not disabling a feature — gate the service, since the UI is one input path among several.
Corollary 2: when a changeset gates a shared rule, scope at least one review agent to *the rule*,
not to the changed files.

**Source:** `docs/reviews/rca-coop-veto-surface-2026-08-01.md` (#370, 3 HIGH).

### Gating a behaviour host-only? Enumerate its player-facing ENTRY points, not just its processing

A host-only gate stops a client corrupting shared state. It does nothing about the prompt, menu
option, gold spend or quest offer that sits in front of it — so a client can begin a flow the gate
later refuses to complete. Nobody desyncs; the client silently gets nothing, and may have paid.

**Why missed:** #370's authority layer gated seven behaviours' tick handlers correctly, and every
audit — mine, five deep-review agents, and a seam agent — asked only *"can a client corrupt shared
state?"* Codex asked the other question. A co-op client could pay `MessengerGoldCost` and enqueue a
messenger whose processing is authority-only (gold lost, no arrival); be prompted to accept a siege
defence whose reward tick it never reaches; and be blocked from a career quest because the dedup
scanned the global `QuestManager` rather than filtering by owner. A `RegisterEvents` enumeration
structurally cannot find these, because the offending code is UI or a spend, not an event handler.

**Prevent:** for each host-only gate, list the feature's player-facing entry points and confirm each
is either suppressed on a client or completes locally. State which, in the gate's comment. Related:
per-player state that lives on a SHARED save-backed record is not per-player at join — a client's
baseline for any TAOM `SyncData` key is the host's save, which is how a "per-player" siege reward
came to be claimable by someone who never accepted it.

**Source:** `docs/reviews/rca-coop-veto-surface-2026-08-01.md` addendum (#370, Codex 3 P1 / 5 P2).

### A safety claim in a doc is a hypothesis with a citation owed

**Why missed:** `CareerQuestCampaignBehavior` was left ungated because it was "keyed entirely on
`Hero.MainHero`, a legitimately different hero per peer." That was false when written — its dedup
scanned every `CareerQuest` in the global `QuestManager`. The claim appeared in a code comment, then
in `coop-interop.md`, then as context in a review prompt, and each reader treated the previous
writing as evidence. It broke only because one prompt said *"verify that claim"* instead of
restating it.

**Prevent:** when a design doc explains why something is safe, carry the reason into review prompts
as a thing to attack, never as a premise. Rephrase "X is safe because Y" to "verify Y".

**Source:** same RCA addendum.

### Detect a foreign system's effect from engine state you already own — then enumerate what ELSE produces that state

Every multiplayer base discards the character-creation hero at the join hand-off and hands the player
a host-authored one, which is why TAOM's CC grants (`SetPlayerRace`, `AssignCareer`,
`GrantPlayerStartupGold`, the special-resource seed) all ran against a hero the player never controls
— field-confirmed by a Mirkwood player receiving the native 1000 gold instead of 1000+4000.
`PlayerPossession` detects the hand-off from **pure engine state**: record `Hero.MainHero.StringId` at
session launch and game load, and when it later differs, the switch happened. No co-op assembly is
referenced, so it behaves identically under BannerlordCoop, Bannerlord Together, or a base that does
not exist yet.

**The interesting half is the second question, not the first.** `Hero.MainHero` ALSO changes in
single-player, on HEIR SUCCESSION — so the naive version of this detector hands every heir a fresh
starting package. One observable, two causes, opposite required responses. Three independent guards
separate them: `ICoopPresenceProvider.IsCoopActive` (solo never reaches the re-grant at all), single
consumption (a co-op player's heir inheriting later finds the choices already consumed), and a
`SyncData`-persisted per-hero marker `_taom_possessionReconciledHeroes` (a reconnect cannot re-grant).
Each individual grant is independently try/catch'd, and the CC-CHOSEN culture drives the grants while
the LIVE hero's kingdom seeds the special resource — only the host knows the latter.

**Why this shape:** referencing a specific co-op assembly would have bought a precise signal at the
cost of a compile-time dependency on one mod, and would have gone stale the moment a second base
appeared. An engine-state signal is weaker — it cannot tell you WHY MainHero changed — and that
weakness is what forces the useful question.

**Prevent:** when detecting that a foreign system did something, prefer a signal derived from engine
state TAOM already owns over probing the foreign assembly. Then immediately enumerate every OTHER
cause of that same state and write a guard per cause, not a single "is the other thing running"
check. Reflex test: name a vanilla single-player path that produces the same observable — if you
cannot name one within a minute, look harder rather than concluding there isn't one.

**Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit 3c222e46;
feature doc `docs/features/player-possession.md`.

### Test the code that SPENDS a pure function's output, not just the function

**Why missed:** Enlistment's wage system (2026-08-05) split cleanly into a pure `WagePolicy.ComputeDaily`
(fully unit-tested, correct) and a ~20-line `ServiceRewardService.PayDailyWage` that spent its output.
All the tests followed the purity boundary; the orchestration had none. Two bugs lived there: it
inferred the payment channel from `Minted > 0` instead of the config flag that produced it — so in
mint mode it paid the arrears through BOTH the commander transfer and the mint (player got ~1.67× and
the lord was drained gold the config said not to touch) — and it patched the plan's fields after a
partial transfer, overstating the debt by the shortfall. A pure-function test suite can never see
either one.

**Prevent:** any service that MOVES value (gold, XP, items, troops) gets orchestration tests with
mocked adapters, even when its decision logic is a separately-tested pure function. Write the test
matrix over the *channels and failure modes* (which adapter was called, with what, how many times),
not over the arithmetic the pure function already covers. And prefer deriving state from conservation
(owed − delivered = new debt) over incrementally patching the fields that feed it — the conservation
form made both bugs unrepresentable.

**Source:** `docs/reviews/rca-enlistment-content-2026-08-05.md` findings 1-2 (deep-review data-flow agent).

### A career effect can have a live consumer and still be broken — check the LAYER, not the existence

**Trap:** `PassiveEffectConsumers` answers *"is anything reading this magnitude"*. That is necessary
and never sufficient, and it stayed green through two separate shipped bugs where the consumer
existed, the units were right, and the effect still did nothing the player could see:

| Effect | Sole consumer | What the pips promised | Reality |
|---|---|---|---|
| `Health` (165 pips) | `TaomAgentStatCalculateModel.GetEffectiveMaxHealth` | "+75 max health" | mission only — character sheet, `Hero.MaxHitPoints` and the daily heal cap all read `CharacterStatsModel.MaxHitpoints`, which nothing touched |
| `TroopDamage` (105 pips) | `TaomRaidModel.CalculateHitDamage` | "Your troops smash through enemy lines" | village raid tick speed — `(sqrt(TroopCount)+5)/900 * deltaHours` into `_nextSettlementDamage`. Inert in every battle |

**Why the first audit missed the second.** After fixing `Health` I audited the remaining types by
asking the same question the gate asks — does a read site exist, are the units right — and reported
all clear. Both checks passed for `TroopDamage`. The question that finds these is different: **read
the pip's own description, then read the consumer's method, and ask whether they describe the same
system.** Doing that across all 23 shipped types took one pass and found it immediately.

**Prevent:** when wiring a new `PassiveEffectType`, write down (a) the exact engine method the
consumer overrides, (b) what that method actually governs — decompile it, do not infer from the
model's name, and (c) the sentence the pip shows the player. If (b) and (c) are not the same system,
the pip lies. `TaomRaidModel` sounds like it governs troops raiding; it governs how fast a settlement's
hit points drain. An effect may legitimately need consumers on BOTH the mission and campaign layers
(`Health` needed campaign, and inherits mission for free through
`SandboxAgentStatCalculateModel`'s `agent.Character.MaxHitPoints()` hero branch — so adding it to both
would have double-counted it; check for that too).

**Also worth knowing:** `TroopDamage` deliberately keeps TWO consumers (raid speed + battle damage).
Two consumers is not automatically a double-count — these are separate systems that never compose on
one calculation, unlike the `Health` case where the mission path resolved through the campaign model.

**Source:** career effect layer audit, 2026-08-06.

### NaN-gate, sixth instance: a config value that feeds a DEADLINE (Enlistment grace window, 2026-08-08)

`record.GraceEndsAtDay = nowDays + config.CommanderGraceDays;` with no validation anywhere — not at
load (the provider is a stub that returns compiled defaults), not at use. A NaN there makes
`nowDays >= record.GraceEndsAtDay.Value` **false forever**, so the commander-unavailable grace window
never expires and the player sits in that state permanently with no auto-discharge. A negative value
is the mirror failure: grace expires instantly and discharges the player the moment their commander
blinks.

This is the sixth appearance of the class `csharp-architecture.md` documents, and it arrived through
a category the rule's existing three (config floats at load, engine floats at runtime gates,
float→int casts) do not quite name: **a finite-looking config value that becomes a future timestamp
by addition.** The poison is not compared directly — it is added to a clock first, and the comparison
that fails is against the sum.

**The rule:** when a config value is added to a clock to form a deadline, sanitise it AT THE POINT OF
USE with a positive requirement (`if (!(days > 0.0) || double.IsInfinity(days))`), fall back to the
compiled default, and log. Write the test as "does this still EXPIRE", not "is the number right" —
the failure is a window that never closes, not a wrong number.

Caught before shipping this time, by a review rather than a player.


### Inheriting an ADR violation is not licence to deepen it

A file already over the ADR-002 entry-point ceiling reads as pre-existing debt, so the check *am I
over the limit?* is already true before your edit and has stopped discriminating. The question that
still works is **is this file bigger than I found it?**

- **Why missed:** `EnlistmentContentBehavior` was 153 lines at HEAD, already past the 150 ceiling.
  Adding 43 lines of inline announcement code took it to 196 and tripped no new alarm, because the
  alarm was already ringing when the work started. The reviewing agent flagged it, but as pre-existing
  debt rather than as a regression.
- **Prevent:** for any entry point (Behavior / Model / Patch), compare against
  `git show HEAD:<file> | wc -l`, not against 150. Leave it no larger than you found it. When your
  addition is a distinct concern (player-facing wording, option registration, status text) extract it
  to `Presentation/` rather than inlining. That is the precedent `EnlistmentWaitMenuOptions` and
  `ServiceDailyAnnouncer` both document in their own summaries.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #4.

### Two gates on one condition must be written from each other, not from their own specs

A projection ("show what they will earn") and an action ("pay them") are naturally built as separate
features with separate specs. Each can be perfectly correct against its own spec while disagreeing
about *when*, and the disagreement is invisible to both test suites because neither knows the other
gate exists.

- **Why missed:** `ServiceRewardService.GetDailyWage()` gated on `IsEnlisted`, which spans five
  states; `EnlistmentDailyService.RunDailyTick` skips `PayDailyWage` in one of them
  (`CommanderUnavailable`), for a well-documented reason. The wallet therefore promised income on
 exactly the days none arrived, for a grace window up to a week, and the wallet tooltip is the one
  surface a player checks when they suspect they are not being paid. Same shape, same changeset:
  `TaomClanFinanceModel` overrode `CalculateClanGoldChange` but not `CalculateClanIncome`, which
  calls `CalculateClanIncomeInternal` directly and never routes through it, so the clan screen's
  Income tile and the expected-change tooltip beside it disagreed about the same income.
- **Prevent:** when adding a preview, projection, tooltip or estimate for an existing action, open
 the action and COPY its guard, never re-derive one from the same intent. For a GameModel, decompile
  the base class and check whether the sibling methods delegate to the one you overrode or compute
  independently. Then test in both directions: the state where the action is skipped must project
  nothing, AND every state where the action runs must still project, or the fix over-corrects into
  under-promising.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` findings #10 and #11.

### Two features writing to one `ExplainedNumber` can cancel each other out, and each reads correct alone

`TaomPartySizeModel.GetPartyMemberSizeLimit`
(`Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs:33`) hands one `ExplainedNumber` to three
writers in sequence: the culture party-size feat (`ApplyPartySizeFeats`, factor-based), career
passives (flat), then the TroopWeight "elite tax" (`ApplyPartySizeWeightPenalty`). The tax subtracts
the party's weight surplus, `weightedCount - rawCount`, clamped at 0 below and `baseLimit - 1` above
(`ComputeSizePenalty`, `Main/Features/TroopWeight/TroopWeightService.cs:172`).

The two populations overlap partially, which hides the interaction better than a clean match would.
Counted in `Main/_Module/ModuleData/TroopWeights/troop_weights.xml` on 2026-08-14: 87 live weighted ids
(an XML parse; a raw grep returns 88 because `cave_troll` at 4.0 sits inside a block commented out
2026-05-14), 75
of them at 2.0. Only 33 of that 75 are orc, uruk or warg; 39 are elven or dwarven (`imladris_*`,
`mirkwood_*`, `rivendell_*`, `noldorin_lancer`, `erebor_*`, `iron_hills_noble_*`), as are all 10 of
the weight-3.0 ids. (Re-counted 2026-09-13 after #585: 105 live rows, 52 at 2.0 and 51 at 3.0, the
3.0 band now being every listed troop at level 41 or above, which adds Khamul's line, Orthanc and the
Black Numenorean tips to the elven and dwarven set; the interaction below is unchanged.)
`ApplyPartySizeFeats` names 12 cultures (Mordor, Gundabad, Goblin, Blue Craig,
Misty Mountain Orcs, Dol Guldur, Isengard, Gondor, Dunland, Rhun, Harad, Khand) and no elven or
dwarven realm is among them. So the evil cultures take bonus and tax together, where a heavy roster's
surplus can subtract more than a small percentage bonus adds, and the elves and dwarves take the tax
with no bonus at all. Reading either feature's doc predicts neither outcome. The party-size tooltip
itemises both lines ("Culture" and "Heavy troops") and is the only surface where the interaction is
visible.

- **Why missed:** each writer is its own feature, with its own doc and its own green tests, and every
  one of those tests exercises a single writer against a base number. A per-feature test cannot see a
  second writer by construction, and the composed number has no owner.
- **Prevent:** before tuning any contributor to a shared `ExplainedNumber`, open the model and
  enumerate every writer, then work the case where they OPPOSE at realistic magnitudes rather than the
  case where they add. Where two writers key on overlapping populations, say so in both feature docs.
  Put at least one test at the MODEL level over the composed result, not only at each service. And
  when a field report says a bonus "does nothing", look for a second writer before doubting the bonus.
- **Open, deliberately:** whether the elite tax should apply at all to a culture whose entire roster
  is heavy is a design question rather than a defect, and it is unanswered as of 2026-08-14.
- **Status 2026-10-18 (#818):** the 20% floor was removed on purpose. The evil party-size feats are
  capped at 10% (orc realms +5%), so on a heavy orc roster the tax can cancel the bonus entirely. A
  report that the orc bonus "does nothing" is now expected behaviour, not a regression.
- **Source:** 2026-08-14 culture balance pass (Mordor party-size feat 0.10 to 0.20, new Blue Craig
  feat at 0.40). Companion lesson: "A ModuleData field's NAME is not its semantics" in
  [campaign-mechanics.md](./campaign-mechanics.md).

### Model the FUNCTION the engine calls, not the table that function reads from

Pricing a design-time balance table off `TroopCostService`'s T0-T10 wage dictionary looked like
measuring the wage. It was not. `GetCharacterWage` reads that table and then does two more things
before returning: multiplies by 1.3 when `character.IsMounted`, and truncates the result with
`(int)`. Skipping both understated every culture by 4.6% to 14.3%, and because the understatement
varied with each roster's cavalry share rather than being uniform, the normalising constant could
not absorb it. Erebor, Moria, Goblin-town and Blue Craig were charged a cavalry premium on rosters
that field no cavalry at all, while the 30-40% mounted elven realms under-collected.

- **Why missed:** the constant table is the part that looks like data, so it reads as the answer.
  The two transformations below it are three lines of ordinary code that do not announce themselves
  as balance-relevant. Two independent re-derivations reproduced the committed numbers exactly and
  neither caught it, because both faithfully implemented the *stated* method; reproducibility
  confirms arithmetic, never premise.
- **Prevent:** when a tool prices anything off an engine or service formula, read the whole function
  body to its `return` and mirror every transformation, including casts. Write the mirror next to a
  citation of the function it mirrors, and assert the inputs you deliberately did NOT model rather
  than assuming they are absent: this derivation now asserts no mercenary-occupation troop appears
  in any hero party template instead of quietly omitting the x1.5. A reproduction agent should be
  asked to question the method, not only to re-run it.
- **Source:** `docs/reviews/rca-faction-economy-2026-08-14.md` finding #5 (#459). Caught by the
  Codex pass and the engine-compatibility agent independently, after the derivation agent had
  reproduced all 22 values exactly.

### A workaround for an unconfirmed engine bug must ship OFF

CombatMechanics' shield penetration shipped a `runtimeShieldDamageCorrectionDivisor` of 0.3, a 3.33x
multiplier on javelin shield damage, described in its own comment as "config-gated pending 1.4.6
re-verify in a control battle". The re-verify never happened; the feature doc and the issue both
carried it as owed for six weeks. Meanwhile the workaround was the shipped default, so every player
ran the compensation for a bug nobody had confirmed. When it was finally checked against the engine,
the premise was wrong in the strongest possible way: `ComputeBlowDamageOnShield` selects the missile
shield multiplier by weapon CLASS first (`ThrowingAxe` 0.3f, `Javelin` 0.5f) and consults
`CanPenetrateShield`/`MultiplePenetration` only for classes matching neither. For `Javelin`, the only
class the config ever listed, the flags the workaround keyed on are never read. There was nothing to
correct.

- **Why missed:** the engine method was read for the branch that was expected (the flag check) rather
  than for its control flow. The flag check IS present in that method, so a targeted grep confirms
  the mental model instead of refuting it. Only reading the full ternary top to bottom shows the
  class comparisons short-circuit ahead of it.
- **The compounding that made it a player-visible bug rather than a rounding error:** the corrected
  value is not cosmetic. Shield damage becomes `attackCollisionData.InflictedDamage`, which the
  penetration gate in `Mission.HandleMissileCollisionReaction` tests against
  `ShieldPenetrationOffset + ShieldPenetrationFactor * shieldArmor`. Inflating shield damage silently
  inflates how often missiles pass THROUGH the shield. Ask of any damage-ish value you scale: what
  else reads this number downstream?
- **Prevent:** a compensation for an unverified external bug ships disabled, with the enabling change
  gated on the measurement. An owed control battle recorded in three docs is not a gate, it is a
  memo. And when a mechanic is disabled by default, empty its data lists too: a persisted MCM toggle
  outlives a JSON default flip, so the empty list is what actually protects existing players.
- **Source:** `docs/reviews/rca-javelin-shield-penetration-2026-08-17.md` (2026-08-17 javelin damage report, #320 item 4). Verified against the installed v1.4.8 DLLs:
  `MissionCombatMechanicsHelper.ComputeBlowDamageOnShield:531`, `:208`, `Mission.cs:5774-5788`,
  `managed_core_parameters.xml:232-236`.


### Excluding "the player" means enumerating ownership relations, not testing IsMainParty

A campaign feature scoped to "AI only" has at least four player-owned surfaces to consider: the
main party, parties owned by the player's CLAN, garrisons of player-owned settlements, and
player-owned caravans. `MobileParty.IsMainParty` covers exactly one of them.

- **Why missed:** #461 gated on `!isMainParty && isLordParty && hasLeaderHero` and the gating tests
  covered main-party versus non-main only. A party the player raises for a companion is a
  `LordPartyComponent`, so it is `IsLordParty` and is NOT `IsMainParty`: it collected a 10x size cap
  plus 90% food and wage relief. The engine says so plainly, in the very component being used:
  `LordPartyComponent.InitializeLordPartyProperties` branches on
  `mobileParty == MobileParty.MainParty || owner.Clan == Clan.PlayerClan`. Two conditions, and the
  gate implemented one.
- **Prevent:** when a predicate excludes the player, write each ownership relation as its own named
  parameter and its own named test. If the engine's own code ORs two player conditions together,
  that is the enumeration, already done for you. Five review agents missed this; the user found it
  by asking "this doesn't impact the player's party right?"
- **Source:** `docs/reviews/rca-ai-party-size-2026-08-18.md` finding 1. Verified against installed
  v1.4.8 `LordPartyComponent.cs:32,122` and `MobileParty.UpdatePartyComponentFlags`.

### A flat Add on a shared ExplainedNumber is amplified by every factor on it

`ExplainedNumber.ResultNumber` is `BaseNumber * (1 + SumOfFactors)`. Anything added in the BASE
frame is therefore multiplied by the total of every factor any contributor adds, whatever the call
order. Introducing a large new factor into an existing chain silently revalues every pre-existing
flat add on that same number.

- **Why missed:** #461 reasoned about exactly this hazard for its OWN flat knob, and wrote
  `AddResultFrameBonus` to divide the factors back out so "+300" means +300. It then never asked
  which other contributors add flats to the same `ExplainedNumber`.
  `CareerPassiveService.ApplyFlat` does a raw `result.Add(magnitude)` for `PassiveEffectType.PartySize`,
  so inside a player-owned garrison a +25 career passive became roughly +80 at the new 3x garrison
  factor.
- **Prevent:** before adding a factor to a shared `ExplainedNumber`, grep every other contributor to
  that number for base-frame `Add` calls and state what the new factor does to each. Getting the
  frame right for your own contribution is not the same as getting it right for the number.
- **Second lesson, about the deferral rather than the bug.** This was first written up as "documented,
  not fixed: `ApplyFlat` is shared with Health and other passives, so converting it has its own blast
  radius." That estimate was never checked. `ApplyFlat` has exactly TWO call sites, and the Health one
  runs on a factor-free number, so the real blast radius was nil and the fix was six lines. **Grep the
  call sites before pricing a deferral**; "shared helper, therefore risky" is a guess wearing the
  clothes of an assessment.
- **Source:** `docs/reviews/rca-ai-party-size-2026-08-18.md` finding 4; `CareerPassiveService.cs:170-176`
  versus `AiPartySizeService.AddResultFrameBonus`.

### When porting code that has never executed, treat the source as a hypothesis, not a specification

A port is normally validated by fidelity: does the new code do what the old code did. That argument
only holds if the old code ever ran. `CharacterTableauService` was registered in IoC and invoked by
nothing for months, so its per-race framing rules had never framed a single character. Porting it
faithfully carried its bug across intact: it selected the offset row by PLACE (which of the two
tableau positions an entity stood in) rather than by ENTITY, so swapping the character and mount
places handed the horse the rider's offsets.

**Why missed:** the commit message said "this is a faithful port of the deleted
CharacterTableauService" and offered that as evidence of correctness. For code with a runtime history
that is reasonable. For code that has never run it is circular, and the reviewing agent that was
explicitly told to assume the mapping was wrong still cleared it, because it verified the port
against the old service and against vanilla's frame selection rather than against the premise.

**Prevent:** validate a never-executed source against the DATA the feature ships, not against itself.
Here that was immediate: `cave_troll` ships a plain row at Zoom -4.0 and no `mount_` row, so
place-based selection pushes its horse four metres out of frame and leaves the troll unframed. One
look at the config answered a question no amount of code comparison could.

**Source:** `docs/reviews/rca-herorace-patch72-2026-08-21.md`.

### Builder briefs may point at source lines; they must not paraphrase load-bearing behaviour

Second occurrence of the fidelity class (first: the Patch72 place-vs-entity port). Two Phase-2/3
briefs asserted what source lines did (ambush "no battle start"; a "drifted enum" justification);
builders correctly implemented the paraphrase, and both assertions were wrong. **Prevent:** briefs
describe behaviour only as hypotheses tied to line ranges that the builder must verify and may
refute; and port reviews keep the no-narrative shape (reviewers get code and diff, never the port
story) plus a dedicated source-fidelity dimension, which is what caught both.

**Source:** docs/reviews/rca-yotthani-camps-2026-08-23.md Class 3; cross-ref the Patch72 lesson
above ("treat a never-executed source as a hypothesis").


### A guard that rejects an input class must be applied where the value is RENDERED, not only where it is DECIDED

`MemoryPressureVerdict.IsUnderPressure` delegates to `MemoryPressureSampler.IsLowHeadroom`, which
refuses to compute a verdict from a negative `sysCommitUsedMb`. `FormatHeadline` and `FormatDetail`
applied no such guard, so a negative reading rendered `commit -1/31646MB, headroom 31647MB (100%)` --
a headroom larger than the limit -- directly beside the "no memory pressure" label the guard had
correctly produced. The artefact contradicted its own verdict in front of the reader.
- **Why missed:** the guard was inherited for free by delegating the DECISION, which felt like
  single-sourcing it. Nothing prompted the question of whether the render path shared that
  protection; it is a separate code path that merely reads the same fields.
- **Prevent:** when a decision function rejects an input class as garbage, enumerate every function
  that formats, logs or displays the same input and confirm each rejects it too. A verdict and the
  numbers printed next to it must be computed from the same admissible set. One test per render
  path, not one per decision.
- **Source:** deep review of the memory-diagnostics changeset, 2026-09-01; RCA `docs/reviews/rca-memory-diagnostics-2026-09-01.md`.

### Moving a property read to a hotter call site is a performance change, not just a correctness one

The career ability key chip read `IAbilityInputAdapter.ActivationKeyName` once in the mixin constructor. Making the key rebindable meant the label had to follow a mid-mission rebind, so the read moved into `OnRefresh`. `MissionAgentStatusCareerMixin` is a `[ViewModelMixin("Tick")]`, so that is per frame, and the callee resolves localized text: `GameTextManager.TryGetText` ends in `text.CopyTextObject()` plus `AddIDToValue`, so every read allocated a fresh `TextObject` plus three strings (the enum name, its lowercase form, and the rendered result) for a value that changes only when the player rebinds.
- **Why missed:** the move was reasoned about purely as a correctness fix (stale label after a rebind). The cost of the callee was never asked about, because in its previous home, a constructor, the cost genuinely did not matter. The diff looked like relocating one line.
- **Prevent:** when relocating a read from a cold site to a per-frame or per-tick one, decompile the callee before the move. Anything that resolves localized text, formats a string, or returns a `TextObject` allocates. The fix is usually to cache against whatever the value actually depends on (here, the bound `InputKey`), which keeps the responsiveness the move was made for while taking the lookup off the frame budget.
- **Source:** #533 rebindable career ability key, 2026-09-03; RCA `docs/reviews/rca-career-keybind-2026-09-03.md` finding 1.

### Walk every numbered requirement of a multi-part rule, not the famous one

`.claude/rules/csharp-architecture.md` "Config Providers MUST Validate" is six numbered
requirements. MountDespawn's delay clamp implemented requirement 4 (reject NaN before the range
check) correctly and shipped into review missing requirement 5, log a warning and fall back, and 6,
report that a reversion happened. The setting fell back from an out-of-range value to 5s in silence,
so a player who hand-edited the json2 file to 100 would have seen 5 with nothing anywhere saying
why.
- **Why missed:** the NaN requirement leads that rule, carries the most prose, and names five prior
  shipped instances. That prominence consumed the attention the other five requirements needed, and
  the validation felt finished once NaN was handled. A correct fallback VALUE looks like a completed
  job, which is why the missing warning is the requirement that gets dropped.
- **Prevent:** when a rule is a numbered list, enumerate the numbers against the code rather than
  against your memory of the rule. For config validation specifically, the question that catches
  this is "if this value is rejected, how does the player find out?" A latch reset on the session
  boundary keeps the warning from repeating on a per-tick validator.
- **Source:** `docs/reviews/rca-mount-despawn-2026-09-03.md` finding 1.

### Ask what the engine does with every degenerate value your GameModel can return

`DefaultPartyTroopUpgradeModel.GetXpCostForUpgrade` returns 0 for any upgrade edge whose target does
not reach a higher tier, and `CampaignUIHelper.GetTroopXPTooltip` then evaluates `troop.Xp % cost`
with no guard. Vanilla never hits it because every Calradian upgrade climbs a tier bracket; TAOM
ships ten deliberate same-level lateral edges plus one off-ladder level, so hovering a `dg_uruk_foul`
stack on the party screen was a hard CTD. Two other consumers read the same zero as "free" and as "no
XP worth keeping".
- **Why missed:** the model was overridden for its gold cost only, and the XP method was left to
  vanilla precisely because it looked untouched and therefore safe. Inheriting a method is not
  neutral: it imports the base's whole return contract, including the values the base's own data can
  never produce. Nothing in the troop-authoring tools knew that `level=` fed a divisor.
- **Prevent:** when you subclass a `Default*Model`, list every value each inherited method can return
  and grep the engine for what reads it. Zero, negative and sentinel returns are where the mod's data
  differs from Calradia's. Where the degenerate value is reachable from data, override the method to
  floor it AND gate the data, because the override alone turns a crash into a silent oddity.
- **Source:** crash bundle a7dc3a20, 2026-09-03 (#537); `UPGRADE_TIER_COLLAPSE` validator gate; RCA `docs/reviews/rca-upgrade-tier-collapse-2026-09-03.md`.


### A data fix that moves a tier is a gameplay change, so enumerate what reads that tier

The zero-cost upgrade CTD had an obvious one-attribute data fix: drop `dg_uruk_foul` from level 11
to level 6 so its upgrade edge crossed a tier bracket. Levels feed `Tier`, and vanilla
`DefaultPrisonerRecruitmentCalculationModel.IsPrisonerRecruitable` opens with
`character.Tier < 2 -> false`, so that one edit would have made every captured Uruk Foul in every
existing save permanently unrecruitable. The line was re-laddered instead, which kept the entry
troop at tier 2.
- **Why missed:** the change was reasoned about entirely through the formula it was meant to
  satisfy, `ceil((level - 5) / 5)`, and the level was picked because 6 was on the canonical ladder
  and matched the modal basic-troop level. Both true, and neither has anything to do with what
  consumes the resulting tier. "On-ladder" felt like the whole correctness question because the bug
  being fixed was itself a ladder bug.
- **Prevent:** treat `level=` as an input to a fan-out, not as a label. Before moving one, grep the
  engine for `.Tier` comparisons and for the level brackets in TAOM's own `TroopCostService`, and
  list what each returns on both sides of the move. The cheap tell is a threshold: any engine gate
  written as `Tier < N` or `Tier > N` turns a one-tier move into a capability change, and prisoner
  recruitment, volunteer eligibility, mercenary spawn counts and wage all sit behind one.
- **Generalised 2026-09-06 (#554): the rule is not about `level` or `Tier`, it is about any troop
  attribute the ENGINE reads.** Five troops had `default_group` corrected from `Ranged` to
  `Infantry`, planned as "this fixes which line they stand in" with wage and auto-resolve asserted
  unaffected. Both halves of that were asserted from a plausible reading of one engine property
  rather than from an enumeration, and the deep review refuted them by decompiling:
  `DefaultMilitaryPowerModel.GetTroopPowerContext` turns `IsRanged` into a `PowerFlags` value that
  indexes a terrain-and-side modifier table applied to auto-resolve power, and TAOM's own
  `TaomMilitaryPowerModel` overrides only `GetDefaultTroopPower`, so it inherits that path. TAOM's
  `WageModifierService` and `BannerBearerService` read formation class too, the latter meaning the
  five troops silently became eligible to carry banners. The tell is identical to the tier case: the
  attribute was reasoned about through the one consumer the change was aimed at.
- **Source:** #537 review, 2026-09-03; RCA `docs/reviews/rca-upgrade-tier-collapse-2026-09-03.md`;
  generalised by #554, RCA `docs/reviews/rca-javelin-troop-misclassification-2026-09-06.md`.

### A cross-language constant needs a test that reads the other language

`taom_schema.Validator._MAX_CHARACTER_TIER = 10` mirrors `TaomCharacterStatsModel.MaxCharacterTier`,
and it shipped into review with a test asserting `10 == Validator._MAX_CHARACTER_TIER`. Both halves
of that comparison are python, so the test could not fail for the only reason it existed: someone
editing the C# override.
- **Why missed:** the test read as a pin because it named the right constant and carried a comment
  saying the two must move together. A comment is not a mechanism, and an assertion whose two sides
  come from the same file is a tautology no matter what it is named.
- **Prevent:** when a value is duplicated across languages, the test must READ the far side, by
  regex over the source file if nothing better exists, and fail loudly when the file or the pattern
  cannot be found. `CommitGateCoverageTests` is the shape to copy: it diffs the validator's codes
  against the hook script by parsing both. Ask of any pin: which file would I edit to break this,
  and does the test open it?
- **Recurred 2026-09-06, three days later (#554).** `RESPECIALIZATION_EXEMPT_EDGES` shipped into
  review hand-copied into `rebalance_troops.py`, `taom_schema.py` and
  `TroopUpgradeSkillMonotonicityTests.cs`, with a comment in all three saying they must agree and
  nothing reading any of the others. The comment was more emphatic than last time ("all three must
  agree or the writer, the validator and the C# gate judge the same edge differently") which if
  anything made it easier to mistake for a mechanism. **A stronger form of the rule: writing the
  words "must be kept in sync" is the trigger to write the test, in the same commit.** Note the
  drift is not symmetrical and the loud direction is the safe one: a Python-only addition gets
  blocked by the hook, while a C#-only addition just makes two gates disagree quietly. Fix:
  `RespecializationExemptionMirrorTests` in `tools/tests/test_rebalance_equipment.py`, which regexes
  the `.cs` dictionary and diffs it against both Python copies, asserts the file exists, and is
  proven against three simulated drifts rather than assumed to work.
- **Source:** #537 review, 2026-09-03; recurrence #554 deep review, 2026-09-06.

### Write generated files with the ENCODING THE FILE ALREADY HAS, not the one your reader used

Editing shipped XML and C# through `io.open(..., encoding='utf-8-sig')` added a UTF-8 BOM to five
files that had none in `HEAD`. `utf-8-sig` strips a BOM on read and WRITES one on write, so a
symmetrical-looking read/write pair silently changes the file's first three bytes.
- **Why missed:** `utf-8-sig` is the correct READ encoding for this repo, because some ModuleData
  files do carry a BOM, so reaching for it feels like following the convention rather than breaking
  it. The diff shows nothing: the BOM is invisible in every viewer, and the file still parses,
  builds and validates.
- **Prevent:** `tools/README.md`'s idiom A is not optional even for a two-attribute hand edit.
  Detect with `raw.startswith(b"\xef\xbb\xbf")` on the ORIGINAL bytes, then re-prepend only if it
  was there. When repairing a file you already wrote, take the flag from `git show HEAD:<path>`
  rather than from the working tree, or you will faithfully preserve your own mistake.
- **Source:** #537 review, 2026-09-03.

### A guard written for ONE surface silently redefines every other surface sharing the helper

`AiPartySizeService.ApplyRelief` serves both the wage bill (positive) and food consumption
(negative). Its gate, `1 + SumOfFactors - relief > 0.01`, was reasoned about entirely in wage terms:
a relief landing on an existing negative factor could cancel the bill and invert it into a rebate,
so skip. That reasoning is sound and the test name says so. On the FOOD surface the same skip meant
a culture with a food-SAVING feat received no relief at all and ate 8.5x an unperked lord of the same
culture. Nobody chose that; it fell out of a helper being shared.
- **Why missed:** the helper had six unit tests and every one of them was written from the wage
  side. The food tests present (`ApplyRelief_FoodConsumption_MovesTowardZeroAndKeepsItsSign`) used a
  BARE `ExplainedNumber` with no prior factors, which is the one input where the two surfaces agree.
  The divergence only appears when the frame already carries something, and on the food surface it
  always does: vanilla applies perks before we ever see the number.
- **Prevent:** when one helper serves two surfaces, every behavioural test gets a twin on the other
  surface, and the twin must carry that surface's REALISTIC prior state rather than a clean frame. If
  a guard's justification comment names one surface, that is the tell: write down what the guard does
  to the other one, in the same comment, or the answer is nobody's.
- **Source:** external AI-food-relief bug report, verified and reworked 2026-09-04.

### An `AddFactor` relief is a COMPETITOR to every perk in the frame, not a multiplier on the result

`ExplainedNumber` resolves as `BaseNumber * (1 + SumOfFactors)`, so `AddFactor(-0.9)` subtracts from
the shared sum rather than scaling the accumulated result. Vanilla perks and TAOM culture feats all
write into that same sum. A 90% relief therefore leaves a 0.10 residual that every ability then
leverages roughly 10x: a +0.20 feat tripled the final number, and a -0.15 feat drove the frame past
the gate and dropped the relief entirely. One setting produced a 9.2x spread across lords.
- **Why missed:** the arithmetic is correct and the tests asserted it correctly. The test
  `ApplyRelief_OnTopOfACultureWageFeat_StacksAdditivelyInTheFactorFrame` documented the defect as
  intended behaviour, in its name. Additive stacking is the right model for two peer modifiers; it is
  the wrong model for a global override that is supposed to dominate them.
- **Prevent:** before adding a factor, ask whether the new term is a PEER of what is already in the
  frame or a MULTIPLIER on it. A knob a player sets to mean "this is the outcome" is the second kind:
  read the frame, clamp it into a band, and target `(1 - knob) * clamped`. Sum-sharing is only right
  when everything in the sum has comparable authority.
- **Source:** external AI-food-relief bug report, verified and reworked 2026-09-04.

### A new input can invalidate an existing gate without touching the gate's line

`SettlementFoodService.ApplyFoodAdjustment` gated on `if (delta == 0f) return;`. That was correct when
written: every input to the delta was an int or a config float the provider had already validated
finite. Adding a prosperity-scaled production term introduced the first ENGINE-sourced float into the
calculation, and `NaN == 0f` is false, so a NaN delta would flow into `ExplainedNumber.Add`. The
consequence is not a wrong number for a day: `Town.Prosperity`'s setter only floors at zero (`NaN < 0f`
is false, so NaN is storable), `Town.DailyTick`'s `< 0f` and `> cap` clamps are BOTH false for NaN, and
`FoodStocks` is a `[SaveableProperty]`, so the settlement's food stock stays NaN permanently and is
written into the save.
- **Why missed:** the author reasoned about the float being ADDED (the config knob, validated finite by
  the provider) and not about the float being READ (`Town.Prosperity`, validated by nobody). The
  defective line was pre-existing and unmodified, so it never appeared in the diff under review. The
  rule as written says "when you write a gate on an engine float, make it a positive requirement"; it
  does not say "when you add an input, re-audit the gates downstream of it."
- **Prevent:** when introducing a new value into an existing calculation, ask what validation the OLD
  inputs enjoyed that the new one does not, and re-audit every downstream gate against the new
  provenance, not just the lines you wrote. Gate engine floats as a positive requirement
  (`if (FiniteFloatValidator.IsFinite(x))`), never as an equality or an inverted early-exit, and make
  the service refuse a non-finite result at its own exit so no future input can poison the engine's
  number. Note `float.IsFinite` does NOT exist on net472; use `TAOM.Core.Validation.FiniteFloatValidator`.
- **Source:** instance #6 of the NaN-gate class, deep-review of SettlementFood #546, 2026-09-06.
  `docs/reviews/rca-settlement-food-2026-09-06.md`.

### A cost row is not an upkeep row: when a table gains a new KIND of row, every reader that keyed on "has a row" is now wrong

`troop_resource_costs.xml` began as the list of troops that cost upkeep, and `GetTroopUpkeepFromParty`
collected every troop with a row, which was then the same set. The Elite Emissary added 50 merchant-only
rows (`merchant_cost`, no `daily_upkeep`) for ordinary tree troops, and `CalculateDesertion`, which
never read `DailyUpkeep`, began deserting Erebor Royal Wardens at 0 Gems though they cost nothing to
keep. The emissary diff touched no desertion line. Same shape as the NaN-provenance lesson above, with
a table instead of a float: the defective line predates the change and never appears in its review.
- **Why missed:** the row's meaning drifted from "costs upkeep" to "has some cost", and the consumers
  that assumed the old meaning were outside the diff that changed it. A presence check (`!= null`) reads
  as a type check when every row happens to carry the field.
- **Prevent:** when a config table gains a new kind of row, grep every reader of that table and ask
  what each one assumed a row MEANT. Gate on the field the consumer actually spends (`DailyUpkeep > 0`),
  never on the presence of the row, and put that predicate in the tested service rather than the
  engine-facing collector so the regression test needs no campaign.
- **Source:** #558 finding 5, 2026-09-11; `docs/features/special-resources.md` "Desertion Mechanics".

### A return value that names a request is not a receipt: measure a debit through the store that floors it

`ChargeRecruitCost` returned `recruit_cost * count` and `CommitSession` returned the pending amount,
both after a `_storage.Add` whose `Set` floors at zero. Behind a gate the two are equal; the party
screen's prisoner recruit has no gate, so a spider recruited at a balance of 2 debited 2 and the new
toast said 5. The value was right as a request and wrong as a receipt.
- **Why missed:** the return was added so the behavior could "say what was spent", and the author read
  the spend line, not the store below it. The tests used a substitute storage whose `Get` returns 0
  and asserted a `Received(Add, -12)`, which proves the request and nothing about the balance.
- **Prevent:** when a method reports an amount that went through a clamping store, return
  `before - after` read from that store, and test it against the REAL store with a balance below the
  nominal cost. A `Received(Add, x)` assertion is a request assertion; name it as one.
- **Source:** Codex review 95 (GPT-6-Astra, ultra) F1, 2026-09-11; follow-up #563 for the ungated path.
- **Throw after the debit (Settlement Services, 2026-10-23):** `GiveGoldAction` takes the gold first and raises
  `OnHeroOrPartyTradedGold` afterwards (v1.5.5 `GiveGoldAction.cs:13-14`, `:39`), so a charge that throws can still
  have taken the gold. Read the purse before the call and measure it again in the catch; refund what left it, and
  guard the refund too: it raises the same event after it credits, so the same listener can throw again. One
  shared charge helper owns this for every caller. Source: `docs/reviews/rca-settlement-services-2026-10-23.md`
  finding 1.

### A float-to-int cast overflows on FINITE input too: a divisor below the dividend's float resolution is the NaN of division

`DaysUntilDepleted` did `(int)Math.Ceiling(balance / -Net)`. Shipped data produces a net of minus
5.96e-8 (one town at +0.7 against 0.2 + 0.2 + 0.3), which never moves the stored float, and the
quotient is 1.68e10, so the unchecked cast rendered "Depleted in -2147483648 days". Every input was
finite; the finiteness gate the cast rule prescribes would have passed it.
- **Why missed:** the cast rule was read as a NaN rule. The two tests covered countdowns of 2 and 3
  days and never a net that the balance cannot feel.
- **Prevent:** before any float-to-int cast, ask what the largest FINITE value the expression can take
  is, not only whether it can be NaN. Refuse the calculation when its input could not change the stored
  value (`balance + net < balance` in the same precision the store uses), compute in double, and
  range-check against the target type before the cast. One test with a tiny divisor per cast.
- **Source:** Codex review 95 F2, 2026-09-11, reproduced on the CLR with the shipped cost rows;
  `csharp-architecture.md` "Engine-Float Decision Gates", third category, widened the same day.

### A flag you flipped for its first consumer has other consumers: enumerate them before flipping
The 2026-08-12 army join (#443) made `MapEvent.IsPlayerSergeant()` true so the commander's troops would share the player's team, and reasoned about the flag through the one consumer the change was aimed at, `Team.SetPlayerRole`. Its second consumer, `SandboxBattleInitializationModel.CanPlayerSideDeployWithOrderOfBattleAux`, opened the Order of Battle deployment screen at every rank, the sergeant-choice view auto-selected the player as captain, and `AssignSergeant` then set `Formation.PlayerOwner`, whose setter turns `IsAIControlled` off. With TAOM's `(false, false)` roles nobody could command that formation (#576). The feature doc predicted the consequence in writing as "a consequence to watch in-game"; the issue closed without that test; the prediction sat 900 lines away from a "do not re-derive" table that still said the screen was unreachable.
- **Why missed:** the flag was audited through the consumer being fixed. A "consequence to watch" is not an open item unless it has an issue; a "do not re-derive" banner outlives the premise it was written under.
- **Prevent:** before flipping any engine-read flag (`IsPlayerSergeant()`, `Army != null`, `IsActive`, a `MapEventSide`), grep the decompile cache for every reader (`IsPlayerSergeant()` has 8 in 4 files on 1.4.8), classify each as "intended", "harmless" or "needs a seam", and give every "needs a seam" its own issue before the flip ships. Delete "do not re-derive" banners when the premise they guard changes; state the premise in the table title instead.
- **Source:** #576, the deployment-screen captaincy; `docs/features/enlistment.md` "No rank holds a command".

### Before adding an engine side effect at an event, read the caller chain of the operation, not the layer you subscribed to
A heap release was built on `ScreenManager.OnPopScreen` for the inventory, party and character screens on the claim that "the engine only collects on a full screen teardown or a native timer, never on a plain PopScreen". True of `ScreenManager`. Those screens close through `GameStateManager.PopState`, and `GameStateManager.OnPopState` ends with `Common.MemoryCleanupGC()` (installed v1.4.8, `GameStateManager.cs:306`; `OnPushState` too at `:278`), so the release was a second full collection immediately before the engine's own, and the 2.6 GB it was meant to return had already survived two engine collections and was rooted. Removed the same day.
- **Why missed:** the callers of `MemoryCleanupGC` were grepped and the `GameStateManager` hits were in the list; only the `ScreenManager` one was opened because the class subscribed to a `ScreenManager` event. The review agents were briefed with the conclusion as a premise, so none opened the screens' close paths; Codex did (`InventoryManager.CloseInventoryPresentation`, `PartyScreenHelper.CloseScreen`, `GauntletCharacterDeveloperScreen.CloseCharacterDeveloperScreen`, all down to `PopState`).
- **Prevent:** for any side effect added at an engine event (a GC, a cache clear, a flush, a re-read), trace the concrete operation being reacted to from its user-facing entry point down through every manager layer, and list where the engine already performs the same side effect on that chain. Brief reviewers with the question, never the answer. A grep hit you did not open is not evidence.
- **Source:** Codex adversarial pass on the memory instruments, 2026-09-12, P2; `docs/reviews/rca-memory-instruments-2026-09-12.md` finding 3.

### A full-replacement GameModel override is a frozen copy of a vanilla body: name the copy, and diff it on every engine bump
`TaomPartyWageModel.GetTroopRecruitmentCost` replaces vanilla wholesale and re-implemented the v1.4.8 shape of the buyer-perk discounts (each on the BUYER's own perks, `Frugal` gated on `IsPartyLeader`). v1.5.2 moved the seven secondary-role discounts to `PerkHelper.AddPerkBonusForParty` on the buyer's party, where every one of them has `SecondaryRole PartyLeader`: the party LEADER's perks, none for a buyer without a party, no leader gate, and `LimitMin(1f)` outside the null check. The signature never moved, so the build, `HarmonyPatchBindingTests` and the API snapshot all stayed green through a body that no longer matched the engine.
- **Why missed:** every gate TAOM has compares signatures against the installed DLLs and re-derives on each run; a copied body has no equivalent. The entry that introduced the copy records the v1.4.5 body it was verified against and nothing marks it as a copy to be re-diffed. An additive override (`base.` first, TAOM layered on top) inherits an engine change for free; a replacement inherits nothing, and the two look the same to a signature gate.
- **Prevent:** an engine bump includes a member-level body diff of every bound member (`bodydiff.py` shape: decompile both versions, diff each bound method's body, rank full-replacement overrides first because they are the only ones that can drift silently). When writing a replacement override, say in its comment which vanilla body it copies and at which version, so the next diff can find it by grep. Prefer the additive shape wherever the engine's own terms are wanted: the 28 additive overrides in this pass needed no change against a `BattleEnvironment` rework and a new personality-trait system.
- **Source:** `docs/reviews/rca-v1.5.2-bodydiff-2026-09-14.md` finding 1; the v1.5.2 body-diff pass (2026-09-14), 62 members, one drift.

### A model slot registered from two starters gets every new rule in both, and a binding test pins both
`AgentStatCalculateModel` is added twice: `TaomAgentStatCalculateModel` from the campaign starter and `TaomCustomBattleAgentStatCalculateModel` from `RegisterCustomBattleModels`. #610 wired the charge multiplier into the campaign one only, so the cheapest smoke route (Custom Battle cavalry) would have shown nothing even after the lookup bug was fixed.
- **Why missed:** the feature was written against the slot it found first; the second registration had landed the same day from another feature and nobody enumerated `AddModel<AgentStatCalculateModel>` call sites.
- **Prevent:** before adding a rule to a `Taom*Model`, grep `AddModel<TheBaseModel>` in `SubModule.cs` and give every registration the rule (a shared static applier keeps the logic in one place); the binding test resolves both model types by name and asserts both call it. And place the rule per BASE model, not per copy: `SandboxAgentStatCalculateModel` rewrites `MountChargeDamage` on every `UpdateAgentStats` (:1280) while `CustomBattleAgentStatCalculateModel` writes it once in `InitializeAgentStats` (:48), so the same `*=` post-pass is idempotent in the campaign model and compounds in the Custom Battle one. Read the base's write site for the property before choosing the override that carries a multiply, and pin the placement (the Custom Battle test asserts `InitializeAgentStats` calls the applier and `UpdateAgentStats` does not).
- **Source:** `docs/reviews/rca-cavalry-charge-2026-09-17.md` findings 2 and 6, #610.

### A config list is validated entry by entry: a null or blank entry passes a count check (#645, 2026-09-23)

`SignatureStrikesConfigProvider` reverted a `null` identity list and dropped a signature whose three
lists were all empty ("matches nobody"), but it returned any non-null list as it was. `"heroIds":
[null]` or `[""]` therefore counted as one identity, the signature loaded as valid, and the registry
skipped the entry without a word, so it matched nobody while the log said Loaded. Codex found it with
a one-signature JSON input.

- **Why missed:** the provider's tests covered the list's two states (`null`, `[]`) and not its
  entries; the "matches nobody" rule read `Count`, which a null entry satisfies. The registry's own
  blank-entry skip hid the problem downstream instead of reporting it.
- **Prevent:** for every list a provider accepts, validate each entry as a field of its own (remove
  a null or blank entry with a warning, trim a padded one the way the provider's other names are
  trimmed) before any rule that reads the list's size, and give each entry rule its own test
  (`GetConfig_NullOrBlankIdentityEntries_AreRemovedAndWarned`,
  `GetConfig_PaddedIdentityEntry_IsTrimmedWithoutAWarning`,
  `GetConfig_IdentityOfOnlyBlankEntries_MatchesNobodyAndIsDropped`). Fix the class, not the input
  the reviewer sent: the first cut removed `[null]` and `[""]` and still let `" lord_1_17 "` match
  nobody.
- **Source:** Codex review 130 (O1); `docs/reviews/rca-nazgul-scream-2026-09-23.md` "Codex pass".
- **Recurred:** the same day, in the Review 130 follow-up. The three sibling providers (DreadAura,
  UncapturableHeroes, BannerBearers) had the same gap and were found by searching for the method name
  `ValidateList`; `CombatMechanicsConfigProvider.CleanIdList` and
  `FieldCommissionConfigProvider.SanitizeRaceNames` have the same shape under other names and only the
  design lens found them. Find siblings by shape (every provider method that returns a config
  `List<string>`), not by name.

### `Enum.TryParse` is not a name check: it takes padding, numbers and comma lists (2026-09-23)

`BannerBearerConfigProvider.ValidateFormationGroups` kept any `AllowedFormationGroups` entry
`Enum.TryParse<FormationClass>` accepted, as typed. That includes `" Infantry "`, `"2"` and
`"Infantry, Ranged"`, and `Enum.IsDefined` passes any defined number. `BannerBearerService` compares
the stored string with `FormationClass.ToString()`, so such an entry loaded clean, logged "Loaded",
and as the only entry switched every banner bearer off. SignatureStrikes had the same bug a week
earlier (Codex review 114 F2) and fixed it with a private name-only parser nobody else could find.

- **Why missed:** `TryParse` reads as "is this a member name", and the one test sent a typo
  (`Infntry`), which it does reject.
- **Prevent:** parse config enum strings with `TAOM.Core.Validation.EnumNames.TryParse` (declared
  names only, trimmed, case-insensitive), and when a consumer compares strings, store the value as
  the enum prints it: `FormationClass` declares three values twice. Test a padded name, a number and
  a comma list, not only a typo.
- **Source:** `docs/reviews/rca-nazgul-scream-2026-09-23.md` "Follow-ups to Review 130" F2;
  `rca-signature-strikes-2026-09-16.md` C2.
- **Recurred 2026-10-14 (#765 Batch B C18):** a private `TryEnum` in `ChronicleConfigValidator` accepted
  "+1" and " 1"; fixed in `7e8451555` by calling `EnumNames.TryParse`. Source:
  `docs/reviews/rca-war-chronicle-events-2026-10-14.md` C18.
- **Recurred 2026-10-21 (Fire and Tribute slice 1, #870):** the fourth private parser in this family, caught in
  `/deep-review`: the feature wrote three of its own exact-name `FactionSide` parsers (the console cheats, the config
  provider and the save codec). Fixed by calling `EnumNames.TryParse` at all three; the tests that expected case-sensitive
  rejection were flipped to accept any case and still refuse a number, a signed number and a comma list.

### A guard on a lazily parsed parameter is not the service-exit gate (plan 002, 2026-09-24)
Career mutation attributes are copied into a string dictionary at load (`CareerConfigProvider.ParseChoice`) and parsed only when an ability fires (`MutationParams.GetFloat`), so issue #128's loader-side NaN sweep never saw them. Plan 002 guarded `GetFloat` and called it "the single chokepoint", but a finite parameter still overflows inside a calculator (`multiply` by `1e38` gives +Infinity) and `MutationService.ApplyMutation` writes the result unchecked. The same plan ruled out the rule-5 warning because the accessor has no logger, without looking at the two layers that do.
- **Why missed:** the fix was judged at the accessor alone; "chokepoint" was true for the parse and false for the value finally written.
- **Prevent:** when a NaN sweep audits loaders, also grep for values stored raw and parsed at use (`Dictionary<string, string>` params, `GetFloat`-style accessors). Guard the parse, then gate the calculated result where the service writes it (`if (!FiniteFloatValidator.IsFinite(result)) { warn; keep current; }`, per `csharp-architecture.md` "gate the service's own EXIT"); the writer usually holds the logger and context the accessor lacks.
- **Source:** `docs/reviews/rca-nan-infinity-config-guards-2026-09-24.md` finding 5 and the root-cause pattern; the exit gate is open, awaiting Mike.

### Splitting a captured-once guard into per-call seams keeps its fail direction in every seam (plan 026, 2026-09-24)
The old `RefugeService.ReleasePeacePrisoners` read the refuge's faction once and returned before
the walk without one, so a missing faction released nobody. Plan 026 split it into a count seam
(0 rows without a faction) and a per-row war-check seam that re-read the faction and answered
`false`, which the service reads as "release", when it was missing. Unreachable today, but the rule
that protects an irreversible action then lived only in the start-of-walk guard, and a later edit
to that seam alone would have released every prisoner. The plan's maintenance note recorded the
flip and accepted it as unreachable.
- **Why missed:** parity was judged on the states the plan could reach; nobody asked which way each
  new seam's missing-input default fails.
- **Prevent:** when a refactor moves a guard that was checked once before a loop into a seam called
  per item, write down what the old early return meant (usually "do nothing") and make every new
  seam's missing-input answer mean the same thing to its caller. A predicate that gates an
  irreversible write answers the safe way (keep, skip) when its context is missing.
- **Source:** `docs/reviews/rca-seam-decision-logic-2026-09-24.md` S1 (Agents 1, 4 and 5).

### A sub-group under a master toggle inherits its promise: fold the master into every read, or make the group top-level (2026-09-28)
MCM splits a group path on `/`, so options in "Combat Mechanics/Creature Bandits" render inside Combat Mechanics,
whose master toggle's hint says "When off, everything below is inert". Every existing Combat Mechanics read folds
that switch through `CombatMechanicsSettingsProvider`; the 14 creature options were read by
`CreatureBanditTuning.Current` straight from `TaomSettings`, so with Combat Mechanics off the spiders kept their tuned
HP, strike caps and 50% missile damage.
- **Why missed:** the group path was picked for where the options read naturally, and a group path does not look
  like behaviour. It is: it places the option under a hint that promises something. Third instance of the
  master-toggle class (CombatMechanics `GetHorseChargePenetration` 2026-07-02, WotR Momentum 2026-07-03).
- **Prevent:** before adding a property under an existing group path, read that group's master hint. Either every
  read of the new property folds the master (through the group's settings provider), or the group moves to the top
  level. Pin the choice with a test that reads the `SettingPropertyGroupAttribute` by name
  (`CreatureBanditTuningTests.McmGroup_IsTopLevel_OutsideTheCombatMechanicsMasterToggle`).
- **Source:** `docs/reviews/rca-creature-bandits-2026-09-28.md`, finding 1.

### An index bounds check on an engine float is a NaN gate: write it positive (2026-09-30)
`ProvinceMap.ProvinceAt` checked `column < 0 || row < 0 || column >= Columns || row >= Rows`, the conventional
shape, and every comparison is false for NaN, so a NaN party position reached `(int)NaN` (`int.MinValue`) and an
out-of-range array index. The NaN rule in `csharp-architecture.md` already covers it; it was not recognised
because a bounds check does not look like a decision.
- **Why missed:** the rule was applied to decision gates, and the bounds check read as plumbing.
- **Prevent:** before indexing with a value derived from an engine float, write the check as a positive
  requirement (`if (!(c >= 0 && c < n)) return`), and add a NaN test per lookup.
- **Source:** `docs/reviews/rca-realm-borders-2026-09-30.md` finding 3.

### A second check on the same engine float uses the same positive polarity as the first (plan 030, 2026-10-02)
`MissionDiagnosticBehavior` gated its census window on `_actionSetWindowSecondsLeft > 0f` and closed it on `<= 0f` two lines later. A NaN frame time makes the remainder NaN, which fails both, so the window stopped without its "census closed" summary. Another instance of the NaN-gate class this file already counts.
- **Why missed:** the close check read as the natural "ran out" test and sat beside two correct positive checks on the same field.
- **Prevent:** when a field is gated positively in one place (`x > 0f`), write every other decision on it as the negation of that requirement (`!(x > 0f)`), never as the complementary comparison, and pin the NaN case in a test.
- **Source:** `docs/reviews/rca-mission-diagnostics-diet-2026-10-02.md` R3.

### A skip gate in front of a service call calls that service's own predicate, never a copy (2026-10-02)
Plan 037 let `TaomPartySpeedModel` skip the roster walk when `ICulturalFeatsService.NeedsMountedCount` says the
Rohan infantry penalty cannot apply, passing (0, 0) instead. `NeedsMountedCount` re-derived the penalty's feat
test rather than the penalty using it, so a second trigger feat added to the penalty alone would have left the
model skipping the walk for that culture and the penalty silently off; the parity test enumerated only
today's cultures. The same plan's desertion gate (`TryGetPurge`, one gate with two callers) was built right.
- **Why missed:** the skip-gate was written as a sibling of the decision it guards, and a parity matrix over
  the current data cannot see a predicate that drifts later.
- **Prevent:** when a caller skips work because a service would ignore it, the service's decision method
  calls the same predicate the skip uses (`if (totalCount <= 0 || !NeedsMountedCount(culture)) return;`), so
  the two cannot disagree. Review a new "needs X" member by finding the decision it mirrors and checking the
  decision calls it.
- **Source:** `docs/reviews/rca-campaign-hot-paths-2026-10-02.md` finding 3.

### Before scaling a GameModel answer, list every engine caller from the decompile, null-argument calls included (Tournament Rewards, 2026-10-04)
`TaomTournamentModel.GetRenownReward` scaled every answer by the winner's culture and the MCM multiplier, and the
feature doc said the model is asked twice: at the award and for the winner panel. The engine asks a third time, 500
times per new campaign: `TournamentCampaignBehavior.InitializeTournamentLeaderboard` seeds the leaderboard with
`GetRenownReward(hero, null)`, so the override quietly changed every clan's starting renown.
- **Why missed:** the callers were listed from the two code paths the feature touched, not from the decompile; a
  GameModel method has no Harmony-style "every caller" rule.
- **Prevent:** before an override changes what a model method returns, search the decompile for every caller of
  that method and write the list into the override's comment, with what each passes for each argument; decide the
  null and world-generation calls on purpose.
- **Source:** `docs/reviews/rca-tournament-rewards-2026-10-04.md` T4 (lenses 2, 3, 5, 6).

### Describe a vanilla model method from every branch, mode checks included (Arena, 2026-10-05)
`arena.md` and `tournament-armor-assignment.md` said vanilla `DefaultTournamentModel.GetParticipantArmor` dresses
every tournament fighter in the host culture's kit. It does that only when the campaign mission is not in
`MissionMode.Tournament`, which means arena practice fights; in a tournament match it returns the fighter's own
`RandomBattleEquipment`, because `TournamentBehavior.StartMatch` sets the mode before the armour is copied. The claim
stood from 2026-03-31 to 2026-10-05, became the feature's stated reason to exist, and was found only by the v1.5.4
compatibility check. Since TAOM's override drops the mode check, it also replaces every tournament fighter's own armour
with his culture's practice kit, a side effect nobody had chosen.
- **Why missed:** the first branch of the method was read as the whole method; the mode check sits in the `if` and
  the doc quoted only what the `if` returns. Later reviews checked TAOM's override against the doc, never the doc
  against the decompile.
- **Prevent:** when a doc states what a vanilla method returns, quote its branch conditions (mode, null and
  settlement checks) and name which callers reach which branch, with the mission mode each caller runs in. An
  override that removes a vanilla branch says so in its doc, with what it changes in each.
- **Source:** the v1.5.4 compatibility check, 2026-10-05 (tournament area, adversarially verified).
- **Recurrence (2026-10-09):** the formation presets doc said a class change makes "vanilla move the troops".
  `OrderOfBattleVM.OnFormationClassChanged` has two branches: all troops of the class move in only when no other
  formation has that class; otherwise the formation starts at 0 percent and stays empty. The claim came from the build
  brief's "vanilla's troop transfer" (`docs/reviews/rca-formation-presets-2026-10-09.md` finding 2).

### An override that rekeys a vanilla branch returns that branch's value; falling through to base re-applies base's condition (Arena, 2026-10-05)
To keep tournament fighters in their own armour, `TaomTournamentModel.GetParticipantArmor` was first keyed on the
tournament mission, because a skipped match never sets `MissionMode.Tournament`, and then returned
`base.GetParticipantArmor`. Base checks that same mode, so every skipped match still got the host faction's kit, the
opposite of the comment above it. The unit tests passed: they pinned the service's answer, not what base did with it.
- **Why missed:** the new key was chosen against base's condition, then base was called as if the condition were gone.
- **Prevent:** when an override decides which vanilla branch applies, return that branch's expression itself
  (`participant.RandomBattleEquipment`); keep `?? base` only for the fallback case. Walk every caller of the
  method with the state it runs in (here: played match, skipped match, practice fight).
- **Source:** `/deep-review` of the own-armour change, 2026-10-05 (lenses 1, 2, 4 and 5 independently).

### A damage-model stage value is not the final damage
- **Why missed:** the creature gate-blow log printed `hitPoint - scaled` from `ApplyDamageScaling`, but reductions, general modifiers (campaign damage bonuses, career buffs) and rounding run after that stage, so the logged "after" HP overstated what was left in the campaign while matching Custom Battle.
- **Prevent:** log only values the stage owns; read the outcome from the next observation (the following blow's "before" HP) and say in tuning docs which later stages change the number per game mode.
- **Source:** `docs/reviews/rca-siege-forces-2026-10-05.md` F6.

### A rule exception lives in a recorded catalogue, never only in a comment in the code it excuses (#737, 2026-10-05)
- **Why missed:** `TaomCombatMechanicsModel` kept two `if (IsHorseCharge)` routing guards, which gamemodels.md rule 4 forbids in an override body, because its own header called them "the parent's accepted idiom". No ADR and no `.ai/review-reference.md` "Intentional Patterns" entry records that idiom; the claim outlived several reviews and the #737 plan because each reader took the file's account of itself.
- **Prevent:** before keeping code a rule forbids, find its exception in `.ai/review-reference.md` "Intentional Patterns" or an ADR. With none, fix the code (here each facade declines the hits it does not own, so the override is a `??` chain) or record the exception with its reason; either way the excusing comment goes.
- **Source:** `docs/reviews/rca-combat-mechanics-model-split-2026-10-05.md` F1.

### A flat ApplyFlat term goes after the last AddFactor
`ApplyFlat` divides out only the factors already on the number. The career party-size count ran before
the AI lord scaling added its factor, so "+4 party size" became about +12 under a 3x host setting.
- **Why missed:** the helper's comment promised it worked whatever the call order.
- **Prevent:** call `ApplyFlat` after every `AddFactor` in the model, and pin the order with a
  call-token test.
- **Source:** `docs/reviews/rca-career-e1e3-2026-10-08.md` (WIRE-02).

### Validate a value derived from config, not only the attributes it is built from (2026-10-14)
The career retrain price is `retrain_gold_base + retrain_gold_per_level * level`. Each attribute was
checked for `>= 0`, but the sum ran in plain `int`, so a huge value wrapped negative. The switch read a
price of 0 or less as free and skipped its confirmation, and retrain became impossible.
- **Why missed:** the brief said "negative warns" and named no ceiling; "Config Providers MUST
  Validate" covers absurd values, but the check was written per attribute and nothing looked at the
  product. No `CheckForOverflowUnderflow` is set, so the wrap is silent.
- **Prevent:** when a value is computed from config, compute it in `long` (or `double` with a NaN
  gate) and clamp it to the range its consumers accept; test both huge inputs and the consumer's
  verdict at the clamped value.
- **Source:** `docs/reviews/rca-career-e4e7-2026-10-14.md` finding 1.

### Guard an action by the stored state it writes, not by a model-aware query (#772, 2026-10-08)
A TAOM `DiplomacyModel` override makes `Kingdom.IsAtWarWith` answer "at war" for pairs whose stance link is still neutral (`TaomDiplomacyModel.IsAtConstantWar`: every Hostile pair at Full War). A guard of the form `if (!AreAtWar(a, b)) DeclareWar(a, b)` then skips exactly the declarations the feature exists to make: Phase 2 of the War of the Ring declared none, so no `OnWarDeclared` fired and the stance links stayed neutral. `DeclareWarAction` itself consults only the shallow stance (`FactionManager.cs:121-122`, v1.5.4), so the guard added a refusal the engine never had. `Kingdom.GetStanceWith` is not a pure read either: it creates a missing link typed from `GetDefaultDiplomaticStance`, which is War whenever `IsAtConstantWar` is true.
- **Why missed:** every test faked `AreAtWar` as a constant, independent of the phase, so the feedback loop through the model could not show; the #764 Codex review found it by reading the engine, one change away from where it lived. The first M0b cut also left the phase flip after the declarations, and nobody asked what else listens to `OnWarDeclared` in between (F01).
- **Prevent:** guard a declaration with the stored link the action itself writes (`IAllianceAdapter.HasDeclaredWar`) and keep `AreAtWar` for questions about the model; document on the adapter member that it must not guard a declaration. Fake the model-aware query in tests the way the override answers it (following the phase), in every test of the path, not one. Count a war only after re-reading the stance, since the veto prefix and unknown ids make `DeclareWar` a silent no-op. Set the phase before declaring, so vanilla's `OnWarDeclared` listeners (call to war) already see the constant war.
- **Source:** `docs/reviews/rca-wotr-phase2-wars-2026-10-08.md` (#772), findings F01 to F04.

### A later stage gets the exact set an earlier stage completed, never a weaker live test (formation presets, 2026-10-09)
Preset Load runs a class pass, then places heroes. The hero plan took every formation that had a class
(`HasFormation`), not the formations whose saved class the pass had put in place, so a class change that vanilla
blocked still received that formation's saved captains and troops, now in a formation of the wrong type. The pass
loop knew which steps applied and returned only counts.
- **Why missed:** the build brief wrote the presence rule as "has a class", a test that holds for the intended case
  and for the blocked one; the unit tests covered each stage alone.
- **Prevent:** when one stage's success gates the next, return the completed items from the first stage and give
  that set to the second; test the composition with a blocked and an unmappable step (`FormationPresetLayout.PlanLoad`).
- **Source:** `docs/reviews/rca-formation-presets-2026-10-09.md` finding 1.

### A fallback reads the compiled default, never restates its literal (Dread Aura, 2026-10-15)
The Dread Aura's morale floor moved from 0 to 10 in the compiled `DreadProfileConfig`, the shipped JSON and the
tests, and `DreadAuraService.ComputeDrain` still fell back to `_config.Profile?.MoraleFloor ?? 0f`: a third copy of
the old default, and the one value that lets the aura rout troops by itself. The provider never returns a null
profile today, so nothing failed; a future path that did would have silently restored the behaviour the change
removed.
- **Why missed:** the plan named the default's homes (the compiled initializer, the JSON, the MCM initializer) and
  nobody searched for a literal fallback of the same field. The sibling getters in `DreadAuraSettingsProvider`
  already read `new DreadProfileConfig().X`.
- **Prevent:** a null-coalescing fallback for a config field reads the compiled default
  (`?? new XConfig().Field`), so one initializer holds the value. When a default moves, search the field name for
  `??` and for its old literal before calling the change done.
- **Source:** `docs/reviews/rca-dread-aura-local-2026-10-15.md` F2.

### A penalty on a shared engine limit reaches every party kind and every reader of that limit (garrisons, 2026-10-16)
The troop-weight penalty deflated `GetPartyMemberSizeLimit` for every party, garrisons and patrols included. Vanilla
desertion removes a quarter of a garrison's excess over that limit every day, its morale falls with the excess, and lords
refill garrisons to the unweighted `CalculateGarrisonPartySizeLimit`, so elite garrisons deserted without end (yotthani's
campaign run counted about 20.6 k deserters in the whole free block, 19.6 k of them in four elven realms; the cause is
yotthani's reading). Patrols, which nothing trims, sat over their deflated limit under vanilla's speed penalty. TAOM's doc
said vanilla never enforces the garrison limit; the shed's leaderless guard hid the gap. The first fix exempted the
penalty only, and the capacity displays kept showing the weighted count over the now unweighted limit.
- **Why missed:** the 2026-07-11 rework moved the penalty from the count to the limit and checked the readers TAOM
  owns (the shed, the tooltips), not the engine's own readers of `PartySizeLimit` per party kind.
- **Prevent:** before a model override changes a limit, list the party kinds its base branches on (in v1.5.5: garrison,
  patrol, a leader with a clan, caravan, villager; the rest take the flat 20) and the engine readers of the result
  (desertion, morale, recruitment room, AI transfers, speed), and exempt or test each kind. Put an exemption in one
  predicate that enforcement and every display read (`TroopWeightPenaltyScope`). A guard that keeps TAOM's own code
  away from a kind does not keep the engine away.
- **Source:** `docs/reviews/adopt-yotthani-2026-10-16.md`; `docs/reviews/rca-upstream-review-i3-2026-10-16.md` findings 13 and 14.

### Map TAOM ids onto vanilla data by measuring the data, and find every engine switch on the same id (Voice Accents, 2026-10-18)
The first voice accent map gave Dunland `battanian`, the dwarves `sturgian`, Umbar `aserai` and the orcs
`mountain_bandits`, chosen by what each accent is called. `GetAccentClass` was the only engine method read. But
`ConversationTagHelper.TribalVoiceGroup`, a second switch on the same culture id, picks the text variant, and vanilla
recorded the high and low register variants almost only in the imperial accents: Dunland would have dropped from 63
voiced variants to 3. `mountain_bandits` has recordings for 5 of SandBox's 226 voiced lines and `forest_bandits` for
none, so the orcs would have been silent while the doc promised a voice. Every unit test passed.
- **Why missed:** research stopped at the model being overridden. Nobody searched the engine for other readers of the
  culture id on the same path, and nobody counted the vanilla data behind each mapped value.
- **Prevent:** before mapping TAOM ids onto vanilla data (accents, voice groups, scene sets, templates), grep the engine
  for every switch on that id along the consumer path, and measure what each mapped value reaches in the shipped vanilla
  files. Pin the measured constraint in a shipped-data test, because the next row will not repeat the measurement
  (`ShippedVoiceAccentsConfigTests`: no tribal accent on a non-tribal culture, no imperial on a tribal one, no row on an
  accent with almost no recordings).
- **Source:** `docs/reviews/rca-voice-accents-2026-10-18.md` F1, F2.
### A hot-path override reads its own switch before any engine property another module may patch (#862, 2026-10-19)
`GetHeroesForEffectiveRelation` runs on every relation read. Personal Relations evaluated
`hero1.IsHumanPlayerCharacter || hero2.IsHumanPlayerCharacter` before reading its switch. The vanilla getter is a
reference compare, but the installed co-op module replaces it with a scan of every party plus allocations, so every
relation read paid it, with the feature off too.
- **Why missed:** the cost was judged from the vanilla body.
- **Prevent:** on a hot-path override, read the feature's cached switch first, return base's answer early when it is
  already final, and compare with `Hero.MainHero` instead of a patched property. Pin the call order with an
  `IlCallScanner` test.
- **Source:** `docs/reviews/rca-personal-relations-2026-10-19.md` finding 3.

### A score that predicts what a click does compares against the slot the click fills (Telchar's Mark, 2026-10-19)
Telchar's Mark first compared a weapon with the weakest equipped weapon of its type. Vanilla's one-click equip fills the
first empty weapon slot, else the first slot of the same item type (v1.5.5 `SPInventoryVM.cs:4053-4088`), and moves a
shield onto the first equipped shield (`:4151-4166`), so a green row could replace the stronger weapon.
- **Why missed:** the rule came from the design input; nobody read the vanilla code that runs when the player clicks.
- **Prevent:** when a verdict tells the player "do this", derive its comparison from the vanilla action it predicts, cite
  the lines, and test the case where the naive rule and vanilla's target disagree.
- **Source:** `docs/reviews/rca-telchars-mark-2026-10-19.md` row 3.

### A remembered observation is replaced by a contradicting one, not only by a better one

Hidden Hosts remembered each host's counted digits and kept the row until a reading with at least as many known
digits arrived. An 80-man party counted with two digits that grew into a 300-man army then showed "~80" beside a live
"3??", and a 123-man memory showed "~123" over a 7-man host, because a reading with fewer digits never touched the
row. A test pinned the second case as intended. The store now replaces a row whenever the live reading contradicts it
(a different number of digits, or different known leading digits), with an integer test on the per-frame path.
- **Why missed:** the design defined when a reading is better and never when it disagrees.
- **Prevent:** for any cache of an observed value, write both rules: what improves it and what invalidates it. A
  stale value that contradicts what the player can see is worse than no value.
- **Source:** `docs/reviews/rca-hidden-hosts-p23-2026-10-19.md` finding 2.

### A later phase's new adapter must not re-decide a policy the service already owns

Hidden Hosts phase 1 moved its exemptions (main party, player clan, player army, info-hidden, true sight) from the
adapter into the service after review. Phase 3 then added `HiddenHostsCampaignAdapter.Add`, which decided the same
exemptions again for the exact stamps, beside the service's `IsPartyExempt`, where no unit test reached them. The fix
reads plain snapshots and applies one shared predicate in the service.
- **Why missed:** the phase 1 lesson lived in that feature's RCA, not in the brief for the next phase.
- **Prevent:** an adapter returns facts; any `if` that decides who is included is a service decision. When a feature
  grows a second adapter, check it against the first one's review findings.
- **Source:** `docs/reviews/rca-hidden-hosts-p23-2026-10-19.md` finding 4.
### Fill a gap with the engine's own pick on a TAOM pool, never a copy of the pick (#933, 2026-10-19)
Twice on one day a fallback re-implemented the engine's random pick: Bard Town Guard's service copied
`GetRandomElementWithPredicate` over a flags array, and the vassal reward's `PickReward` copied `GetRandomElement`
with an index clamp that can never fire (`MBRandom.RandomInt(n)` is always below n). Each copy carried its own
tests, and neither did anything the engine call does not.
- **Why missed:** the habit of putting every decision in a pure service, even when the decision is "pick one at
  random", which the engine already does with the same single draw.
- **Prevent:** build the pool in TAOM (a service such as `LordBannerService.Allowed`), then call
  `GetRandomElement` or `GetRandomElementWithPredicate` on it at the boundary. Test the pool; pin the call order
  with an IL test.
- **Source:** `docs/reviews/rca-culture-fallback-followups-2026-10-19.md` F6; `rca-bard-town-guard-2026-10-19.md` F4.
### Verify an ordering constraint against `MbEvent` before you route a feature around a new listener (#864, 2026-10-20)
Good Deeds put its tournament step inside TournamentRewards' `TournamentFinished` listener, claiming a new listener
would disturb the load-bearing order. `MbEvent` inserts each new listener at the head and invokes from the head, so the
order is fixed by registration and a separate listener was safe. The shortcut coupled two modules: a parked Good Deeds
still paid, and a resolve failure in it would have dropped TournamentRewards' own behavior.
- **Why missed:** "listeners are order sensitive" was taken as a reason, and the event class was never read.
- **Prevent:** when a plan says a new listener would break an existing one, read `MbEvent.AddNonSerializedListener` and
  `Invoke` in the installed DLL and state the actual order. A feature owns its listener, registered in its own module and
  wrapped in a try; never hang a second feature's work inside another feature's listener to avoid an order question.
- **Source:** `docs/reviews/rca-good-deeds-2026-10-20.md` finding 4.

### A timed effect is re-armed only by an event that beats what it holds, in every writer

Far Watch's sight buff is a level with a hold clock. `End` (a ride called back) set the buff to
`Math.Max(reached, held)` with a fresh clock whenever the ride had reached anything, so a few minutes' ride renewed an
older full buff to a full new hold, and short rides repeated after each rest kept +50 % sight forever. After that fix,
`Complete` still set a fresh full buff on every return, so a weaker scout's return shortened a longer one.
- **Why missed:** "keep the larger" was applied to the level and not to the clock; the convergence pass then found the
  same class in the second writer, because the first fix looked only at the method the finding named.
- **Prevent:** a write to a timed effect replaces it only when the new effect is larger at every future hour (level and
  end); otherwise it keeps the held one. Grep every writer of the effect when you fix one. Test: an older, stronger
  effect plus a lesser event leaves the end hour where it was.
- **Source:** `docs/reviews/rca-far-watch-2026-10-20.md` finding 1 and C7.

### Raising a party's sight cap widens a per-frame engine search that has no cheap step

The Far Watch buff raised vanilla's 60-unit sight cap through `IPartySpottingContributor`. The visibility pass searches
the campaign's `LocatorGrid` (32 by 32 cells of 5 units, wrapped by modulo) around the main party every frame, and
`GetBoundaries` caps the span at 31 cells, so past a radius of 75 most positions walk every cell, which holds parties
from all over the map; the pass's `List.Remove` term grows with the parties inside the radius. The cost rises smoothly
with the radius. Vanilla's step-sound search (`MapScreen.TickStepSounds`, `seeingRange + 25`) already walks the whole
grid every frame. The composer clamps every contributor's cap bonus at 0.29 (a 77.4 cap) until an in-game A/B
measures the cost.
- **Why missed:** the design verified the cap (`LimitMax(60)`) and the arithmetic, not the consumer's cost; the review
  then reported a 77.5 "whole-grid threshold", and the orchestrating session put it to Mike as a decision premise
  without reading `GetBoundaries` (`evidence-over-claims.md` A.4).
- **Prevent:** before raising an engine cap, read the consumer of the capped value and state its cost as a function of
  the value, from the decompile; one clamp in the composer, named with its reason; an A/B before raising it further.
- **Source:** `docs/reviews/rca-far-watch-2026-10-20.md` finding 5 and C1.

### A new reader of a remembered value applies the value's validity predicate

Hidden Hosts introduced `HiddenHostsMath.Agrees` so that a contradicting live reading replaces a remembered count. Far
Watch's `RaiseByScout`, a new reader of the same rows, built on `row.Known` without it, so a stale memory could outrank
the scout's report.
- **Why missed:** the predicate lives in the math class, not on the row, so nothing makes a new reader use it.
- **Prevent:** a review of a new consumer of a cache lists the cache's validity predicates and checks each one is
  applied; a test row with a contradicting memory for every reader.
- **Source:** `docs/reviews/rca-far-watch-2026-10-20.md` finding 8.
### Code written into a fix brief is held to the same rules as the code (#918, 2026-10-20)
The #918 brief told the implementer to add `if (...BlocksAiRecruitAtCastle(...)) return -1;` to the top of
`TaomVolunteerModel.MaximumIndexHeroCanRecruitFromHero`. The implementer followed it, and the standards lens flagged an
inline `if` in a GameModel override body, which gamemodels.md rule 4 forbids and #737 already ruled a defect.
- **Why missed:** the brief was written as a recipe for a quick fix; nobody checked the snippet against the rules for
  the file it targets, and the implementer treats a pinned snippet as decided.
- **Prevent:** before a brief pins a snippet, check it against the path rules for the target file (gamemodels.md for a
  `Taom*Model`, csharp-architecture.md for a service). For a model override, compose the decisions in one expression with
  base fall-through (`a || b ? -1 : base(...)`), as `TaomMarriageModel` does.
- **Source:** `docs/reviews/rca-castle-recruitment-seam-2026-10-18.md` addendum, finding A1.

### A config value the engine adds to an int needs a range, not only a sign (#833, 2026-10-21)
Enlistment's desertion penalty values were validated as finite and at most 0, then cast to int. The
engine adds the delta to the current relation or trait XP before it clamps, so a hand-edited value near
int.MinValue made the engine's sum wrap to a large positive number (when the current relation or XP was
negative), and the penalty became a reward.
- **Why missed:** "validate the config value" was read as "check its sign".
- **Prevent:** a config value that reaches engine int arithmetic is an `int` with a range matched to the
  engine's own bounds (`RevertIfOutOfRange`); never a double cast without a range check.
- **Source:** `docs/reviews/rca-enlistment-desertion-cost-2026-10-21.md` F1.

### When a source that returned null starts returning an object, diff every reader's old fallback (B8, 2026-10-23)
B8 made `TaomSettings.Instance` and its three siblings return fresh compiled-default objects on a dedicated
server, where MCM had returned null. Every `X.Instance?.Prop ?? fallback` reader switched from its fallback to the
property initializer. One differed: the hitch probe's `?? false` against a compiled `true`, so Patch98 began
installing on every server boot, against the provider's own fail-closed contract. Config-backed fallbacks went
dead the same way.
- **Why missed:** the plan checked the readers that test for null, not the value every reader got before and after.
- **Prevent:** before a null source becomes an object, script a comparison of every `?? fallback`, clamp default and
  config-backed fallback against the new object's value (lens 5's `compare.py` did 285 rows in one run), and either
  match the old value in the new object or document each change.
- **Source:** [rca-b8-server-settings-2026-10-23.md](../rca-b8-server-settings-2026-10-23.md) findings 2 and 6.

### Cap what a model call returns, not what you send it; read the body before trusting its name (#834, 2026-10-23)
Enlistment's personal spoils first chose the three highest-value kills and then asked the loot model
for one item each. The model often returns nothing (it skips non-merchandise gear and accepts each
item with a chance of at most 0.325), and the highest-value kills (trolls) carry only non-merchandise
gear, so a battle full of kills could pay nothing. The same feature attributed kills to
`Mission.MainAgent`, which moves to a soldier the player takes control of after his hero falls.
- **Why missed:** "a loot roll" and "the main agent" were read as names, not as the decompiled bodies.
- **Prevent:** when a cap or a count governs what an engine call yields, apply it to the results that
  landed, not to the inputs. Identify the player's own actions by `CharacterObject.PlayerCharacter`, not
  by `Mission.MainAgent` or `IsMainAgent`.
- **Source:** `docs/reviews/rca-enlistment-personal-spoils-2026-10-23.md` F1, F2.
### An override that only narrows vanilla's answer short-circuits on base before it reads anything (#872, 2026-10-23)
Help Unlooked-For first wrote `ShouldConsiderAvoiding` as `Decide(base(...), Read(...))`, so the fact reader
walked the lord's army for every party pair the AI weighs, on the AI worker, even when vanilla had already said
no or the feature was off.
- **Why missed:** "vanilla first, then TAOM decides" was coded as evaluating both, not as a guard.
- **Prevent:** when the override can only turn vanilla's true into false, write `base(...) && Decide(Read(...))`;
  in the reader take expensive values only on the branch that uses them, and report unread values as NaN, never 0.
- **Source:** [rca-unlooked-for-aid-2026-10-23.md](../rca-unlooked-for-aid-2026-10-23.md) finding 2.

### A model's "may it exist" gate is not a gate on its other members: list each member's engine callers (#888, 2026-10-23)
Keep Wardens gated all three `SettlementPatrolModel` answers on its MCM switch. Vanilla's hourly refill
(`PatrolPartiesCampaignBehavior.ReplenishParty`) asks for a live patrol's template without asking whether the settlement
may have patrols, so with the switch off the castle fell through to base, base returned null, and the roster code threw.
TAOM's own size hook kept the refill reachable.
- **Why missed:** the design treated the model's members as one decision, reasoning from what TAOM overrides rather than
  from where the engine calls each member and what each caller has already checked.
- **Prevent:** for every overridden model member, grep the installed engine for its callers and note which ones skip the
  slot's "may it exist" check. A member such a caller can reach must keep answering for anything already alive (a live
  party, a built building) whatever a switch says; put the switch only on the member that creates new things.
- **Source:** `docs/reviews/rca-keep-wardens-2026-10-23.md` finding 1.
### A number shown to the player comes from the code that pays it, at the moment he decides (#839, 2026-10-24)
The retinue cost line first read the rank wage table beside the payout, so the board promised pay on days the
daily tick pays nothing, and it showed in a message after the oath, where the issue asked for the decision point.
- **Why missed:** the builder implemented the plan's words ("on the oath line", "service pays M") and never
  checked them against the reason the issue gave.
- **Prevent:** for any figure on a board, tooltip or dialog, read it through the service that moves the money
  (`IEnlistmentWagePreview`), not its table; put a cost the player weighs on the line where he can still decline,
  and quote a value the following step grants from the same method that grants it.
- **Source:** [rca-enlistment-retinue-cost-2026-10-24.md](../rca-enlistment-retinue-cost-2026-10-24.md) F1, F2.
### When a patch on a model's only caller decides every case, drop the model override (#873, 2026-10-24)
The Red Arrow overrode `CheckPartyEligibility` and also postfixed `ArmyManagementItemVM.UpdateEligibility`, the
method's only engine caller, because the screen had a second siege block no model controls. Whenever the feature
applied, the postfix overwrote both outputs, so the override never reached the screen; it still cost a
single-owner `SubModule.cs` edit, a cross-feature constructor argument and a duplicate check per row.
- **Why missed:** the plan took the model seam first as the preferred rung, then added the patch, and never asked
  again whether the model seam was still needed.
- **Prevent:** after the plan adds a patch, list the model method's engine callers (`taom-src`, dump grep); if the
  patch covers every caller in every applied case, keep only the patch, and pin the copied engine body instead.
- **Source:** [rca-red-arrow-2026-10-24.md](../rca-red-arrow-2026-10-24.md) finding 1.

### A "not a player" gate needs the unprobed-co-op answer too: AND it with `!ShouldDeferToHost` (#890, 2026-10-26)
Seasoned Hosts gave AI lords extra training and skill XP, and told AI from player through `IPlayerControlQuery`. That query
reads only BannerlordCoop's registry, so under a co-op mod TAOM detects but cannot probe (BannerlordTogether) every other
human player's clan read as AI and would have received the AI bonuses.
- **Why missed:** the plan asked "is this hero a player's?" of one query and never asked what that query answers under each
  co-op row (solo, BannerlordCoop host, client, unprobed mod).
- **Prevent:** a bonus or penalty that must reach AI only also requires `!ICoopSessionProvider.ShouldDeferToHost`, which is
  true on clients and on every peer under an unprobed co-op mod; pin the deferring case with a test.
- **Source:** `docs/reviews/rca-seasoned-hosts-2026-10-26.md` finding 1.
### A timed job re-checks every gate its start checks, on each step that writes (#860, 2026-10-26)
Camp work checked the master toggle and the single-player gate when the player picked a task. The wait then ticked,
rolled its injury and paid with the feature off or in a shared campaign, and a resume skipped every start block.
- **Why missed:** the gates were written where the player chooses; the tick, the roll and the payout were read as the
  same decision already made, though a wait runs for hours and a save can carry it into another session.
- **Prevent:** list every step that writes (tick, roll, payout, resume) and call the start's gate function from each,
  as `FarWatchService` ends its ride when the toggle goes off. A test per step drives the gate closed mid-job.
- **Source:** [rca-camp-work-2026-10-26.md](../rca-camp-work-2026-10-26.md) findings 2, 7, 8.
### A deletion is not done until nothing it orphaned is left, and a kept safety branch has a real caller (#844, 2026-10-26)
The enlistment dead-surface cleanup deleted each listed member after checking it had no reader, but left what
those deletions orphaned (an hour parameter through five signatures, a probe field, a counter, an adapter
method, a one-caller clamp class), and kept a petition rollback whose only caller could never reach it.
- **Why missed:** the check was per member ("does it have a reader?"), never per deletion ("what lost its last
  reader because of this?"), and the kept branch was justified by a note, not by tracing its caller.
- **Prevent:** after deleting a member, grep every value it read and every member that fed it, and delete what
  has no reader left; before keeping code "for safety", trace its callers and show one that reaches it.
- **Source:** [rca-enlistment-dead-surface-2026-10-26.md](../rca-enlistment-dead-surface-2026-10-26.md) F1, F4.
### A summary states an edge contract once, and the test pins that sentence (#769 E11, 2026-10-15)
`ICareerPassiveService.ScaleByPassive` said in one summary that a scale "not a finite number at or above zero"
comes back untouched and that a cut of "-1 or less floors at zero". The code and its test followed the first
sentence; two callers and two docs followed the second. So a TradePrices cut of -1.0 removed the trade penalty
and -1.01 restored it in full.
- **Why missed:** each sentence read correctly alone; nothing compared them, and the test pinned only one.
- **Prevent:** state each edge case (zero, negative, past a limit, NaN) once in the summary, and give it one
  test named for that sentence. A monotonic clamp is the default for a scale; a cliff needs a written reason.
- **Source:** `docs/reviews/rca-career-e11-2026-10-15.md` finding 1.

### Expose the domain's verdict to every consumer; never re-derive it from a subset of its inputs (Fords of War, 2026-10-31)
The Fords of War domain held the full answer each time, and a layer outside it computed a partial copy. The tower-hit
hook rebuilt a blow from the attacker's role and dropped the side the director already held, so a tower took damage
from its own garrison. The command panel enabled a hero button from gold alone, while the match also needs a free slot
and a running respawn timer. Row view models kept the hero id they were created with while the offer list could
shrink, so a row showed one hero and bought another.
- **Why missed:** each consumer was written in a different stage from a short description of the rule, and each
  test checked the consumer against its own copy of the rule.
- **Prevent:** when a consumer must decide what the domain decides (can this be bought, does this blow count), the
  domain exposes that verdict (`MatchView.HeroView.CanBuyback`, one `CheckBuyback` shared with `TryBuyback`), and the
  consumer reads it. A hook passes every identity attribute the rule could need (side as well as role). A list-row
  view model rebinds its identity on every refresh.
- **Source:** [rca-fords-of-war-2026-10-31.md](../rca-fords-of-war-2026-10-31.md) findings D1, D10, D15.

### A call's arguments run before its guards

`TaomPregnancyModel` moved its immortal and fertility guards into one service call, and the arguments of that call read `hero.Clan`. A clanless hero outside the window went from 0 to a throw. The extraction was described as behaviour-preserving, and its tests covered the service.
- **Why missed:** moving a guard behind a call looks like moving text, but the order of reads changes. A sealed-type model has no unit seam to show it.
- **Prevent:** when guards protect later reads of a sealed type, keep them in a call of their own (`CanConceive`) before the reads. Compare old and new for each input, the negative and null ones included, before you write "behaviour-preserving".
- **Source:** [rca-follow-ups-2026-11-04.md](../rca-follow-ups-2026-11-04.md) finding 7.

### A rule moved to a shared place keeps each consumer's numbers out of its comment (shield cover, 2026-11-06)

The shield facing rule moved from the dwarf attacks into `TAOM.Core.Combat.ShieldCover` for five features. Its comment, its test header and three changelog lines said every caller "halves" a blocked blow, the dwarf's value; the elephant-like attacks and the signature rings keep a quarter. The same review found a comment that stated native `act_none` behaviour nobody had traced.

- **Why missed:** the sentence was written from the case in hand and copied with the code.
- **Prevent:** before writing a shared rule's comment, list each consumer's value (grep its config) and say what differs, or say nothing about it; state engine behaviour only as far as it was traced.
- **Source:** [rca-shield-cover-2026-11-06.md](../rca-shield-cover-2026-11-06.md), S1 and S5.

### A damage rule in the model misses every blow written outside it (Fords pierce rule, 2026-11-07)

The Fords of War pierce rule against cavalry went into the Custom Battle damage model. Codex found that `CustomAttacksUtils.TakeDamage` (warg and spider bites, a signature strike's splash, the dwarf, troll and elephant-like attacks) writes `InflictedDamage` with `DamageCalculated = true`, so the engine registers those blows without the model; two lenses found that the engine runs the model on a shield-blocked blow too, where the damage is the shield's.

- **Why missed:** the rule was placed where the modelled blows pass, and nobody listed the other paths a blow's damage takes.
- **Prevent:** before a damage rule ships, grep every write of `InflictedDamage` and every `DamageCalculated = true`, and read the blocked case in `Mission.GetAttackCollisionResults`; say in the rule's doc which paths it covers.
- **Source:** [rca-fords-pierce-cavalry-2026-11-07.md](../rca-fords-pierce-cavalry-2026-11-07.md), findings 1 and 2.

### A quantity derived from a balance goes back through the purchase at the limits (#1108, 2026-11-09)

The emissary's gold offer held the purse in a `float` and multiplied price by quantity in an `int`. Above 16,777,216 gold the float rounds, so the offered maximum could be one too many, and at `int.MaxValue` gold the total wrapped negative. The affordability check passed, the troops were granted, the charge was refused and the result was `Success`.

- **Why missed:** the first pass saw the float and called it a display problem, because the purchase compares ints. Nobody multiplied the offered maximum by the price.
- **Prevent:** hold money in an integer type or a `double`, never a `float`. Compute an `int` price times an `int` quantity in `long` before comparing it. Test the round trip: build the offer at the largest balance and pass its maximum to the purchase.
- **Source:** [rca-gold-only-elite-troops-2026-11-09.md](../rca-gold-only-elite-troops-2026-11-09.md), row 8.

### Room in a party is its free slots divided by what one troop fills (#1108, 2026-11-09)

The gold-only emissary's first party cap was `PartySizeLimit - NumberOfAllMembers`, one troop per slot. TAOM's Troop Weight already deflates the main party's limit by its weight surplus (`TroopWeightService.ApplyPartySizeWeightPenalty`), so a free slot is a weighted slot, and 10 free slots took 10 weight-3 elites: 20 over the limit.

- **Why missed:** I read the engine's two numbers and not the TAOM model that writes the limit. The weights live in another feature's XML.
- **Prevent:** before a capacity check, list every writer of the limit, TAOM's models included (`csharp-architecture.md` "Writers before gates"), and ask what one unit fills. Test with a unit heavier than one slot.
- **Source:** [rca-emissary-party-coop-upgrades-2026-11-09.md](../rca-emissary-party-coop-upgrades-2026-11-09.md), row 1.

### An overridden model method is also read by the base model's own other methods (#1111, 2026-11-10)

`TaomDiplomacyModel` vetoed `GetScoreOfMercenaryToJoinKingdom` for opposed realms, with the barterables as the census of its callers. Vanilla's `DefaultDiplomacyModel.GetScoreOfMercenaryToLeaveKingdom` (v1.5.7 `:426`) subtracts the join score of the clan's current realm through a virtual self-call, so the veto pushed opposed mercenaries that already served out of their realm, and on a move into a second opposed realm the two vetoes cancelled.

- **Why missed:** the callers came from the plan, which listed the barterables only. Nobody grepped the base model for its own calls of the method it overrides.
- **Prevent:** before overriding a model method, grep the base model and the engine for every call of that method, the base class's own virtual self-calls included, and decide for each reader whether the override must answer it. Exempt the inputs a second reader asks about (here, the realm the clan already serves) and test that exemption.
- **Source:** [rca-kingdom-allegiance-2026-11-10.md](../rca-kingdom-allegiance-2026-11-10.md), row 1.

### A law derived from one branch of an engine method holds only on that branch (#1283, 2026-11-15)

The auto-resolve change stated that a side's strength goes as `N^1.6 x P^(2e)`, from the strike count `N^0.6` at `GetSimulationTicksForBattleRound` lines 258-261. The same method has a siege-assault branch (lines 247-251) where the attackers' strike count does not grow with their number, and a small-garrison branch that is linear. The docs, comments and test header carried the field law for every battle.

- **Why missed:** the derivation started from the line that the vanilla formula pointed at, and the rest of the method was not read. A simulation of the field loop agreed with the law, so nothing contradicted it.
- **Prevent:** before you write a law, a table or a ratio derived from engine code, read every branch of each method the derivation uses, and name the branch the law holds on beside it. A simulation proves only the branches it models: say which.
- **Source:** [rca-faction-balance-data-2026-11-14.md](../rca-faction-balance-data-2026-11-14.md), "#1283 batch 2 review", rows B2 and B4.

### A morale drain is an effect only where the morale model lets the agent panic (#1359, 2026-11-15)

**Why missed:** Gimli's fear was designed as a morale drain on the enemies near him, with the drain math and the gates read in the strike feature. The Long Defeat holds every attacker (`LongDefeatMorale.HoldsAttacker`, read by both TAOM morale models), and for an agent that cannot panic the engine sets morale to a floor and goes on (CommonAIComponent.cs:84-93). The drain was applied and counted, and changed nothing.

**Prevent:** for an effect that works through a model's decision (panic, retreat, a stat), read every TAOM override of that decision for the missions the effect is gated to, not only the code that writes the input. If a mode forbids the outcome, say so in the design and choose another effect there.

**Source:** [rca-hero-abilities-2026-11-15.md](../rca-hero-abilities-2026-11-15.md) finding 5.

### A setting that feeds a cached engine value invalidates that cache when it changes (cheat menu, 2026-11-16)

The cheat menu's "Unlimited party" switch adds +10,000 in `TaomPartySizeModel`, but `PartyBase.PartySizeLimit` caches
the model's answer until `MemberRoster.VersionNo` changes. Flipping the switch left the old limit in force until some
roster change: on, the party screen still capped and warned; off, the bonus stayed. A save loaded with it on had the same
window. This repeats the Eye of Sauron entry of 2026-10-14 in `adapters-taleworlds-api.md`.

- **Why missed:** the bonus was written and tested in the model; nobody asked which engine getter caches the model's
  answer, and the earlier lesson sits in another category file.
- **Prevent:** when a toggle, slider or saved flag feeds a GameModel whose result the engine caches, change the value and
  invalidate in the same method (`IPartySizeCacheInvalidator` for the party size limit), on every path that changes it:
  the setter, a load, and any automatic turn-off. Test that the invalidator is called, and not called when the change is
  refused.
- **Source:** [rca-cheat-unlimited-party-2026-11-16.md](../rca-cheat-unlimited-party-2026-11-16.md), rows 1 and 2.
### A grant keyed by the shooter needs the list of everything that shoots in his name (#1361, 2026-11-16)

**Why missed:** Legolas's shield pierce, his damage floor and his arrow's kill roll all ask one question: is the attacker a hero on the ranged roster. The Long Defeat's Elven Volley adds its arrows with `AddCustomMissile(owner, ...)`, and its owner rule took any live AI human defender, archers first and the one farthest from the attackers. That is Legolas late in a wave. The plan had read the volley only as a reader of his extra arrows.

**Prevent:** when a model or a callback grants something by `attackerAgent`, grep every `AddCustomMissile` and every blow built with an owner in the missions the grant is gated to, and decide for each whether its shooter can be the granted agent. Close it at the producer (the owner rule) and make the closed fact a required argument, so a new caller cannot leave it out.

**Source:** [rca-hero-ranged-kit-2026-11-16.md](../rca-hero-ranged-kit-2026-11-16.md) finding 1 and 6.

### A capped model value has readers that compare it differently: check each one (#1189, 2026-11-16)
The recruit cap holds the player's `MaximumIndexHeroCanRecruitFromHero` at `first - 1`. The unlock test reads it as `index <= max`, but the recruit VM's hint search reads it as `index < max(relation)`, so under the cap the slot just before the first deserter never found a relation and kept "You need 0". The first Patch157 fix named the cause only on slots at or after the deserter and missed that slot and empty slots.
- **Why missed:** the fix started from the symptom's slots, not from every reader of the capped value and the comparison each reader uses.
- **Prevent:** before a display fix for a model override, list every caller of the overridden method (game DLLs and TAOM), write each one's comparison, and test the boundary value for each (`DesertionRecruitCapTests.RequiredRelation_FindsTheSlotBeforeTheDeserter_AndNullWhenNoRelationOpensIt`).
- **Source:** the #1189 item 3 tier 1 review, Data flow flow 2 and Engine compatibility F1.

### Widening a shared predicate renames it, and each caller's counter or doc is re-read (plan 062, #594, 2026-11-19)
The spider's `IsSameSide` began to answer "does the bite spare this agent", which adds a loose mount of unknown side to "same side". It kept its name, so the creature diagnostics, which count `IsSameSide` hits as `alliesInArc`, began to count such mounts as allies while the comments on `StrikeArc` and its call site still said "allies". No strike changed; the count's meaning did.
- **Why missed:** the plan named the diagnostics caller and recorded the widened count in a maintenance note, but kept the old name and the "allies" comments, and nothing turned a recorded change of meaning into a rename.
- **Prevent:** when a predicate's body answers a wider question, rename it to that question (`IsSpared`) and grep every caller, counters and diagnostics included; write what each counts in its comment, and pin the new case with a test (`SpiderStrikeCapTests.CappedStrike_ALooseMountOfUnknownSide_IsCountedAmongTheSpared_NotAsAMiss`). The question test from `build-tooling-workflow.md` ("A rule reused by a second consumer answers the second consumer's question") still decides whether the caller needs its own predicate.
- **Source:** [rca-riderless-mount-bite-side-2026-11-19.md](../rca-riderless-mount-bite-side-2026-11-19.md) finding 1 (Data flow trace 6).

### A sum that only one call drains needs a drain on every path that skips the call (#1497, 2026-11-19)

**Why missed:** stamina's hit callbacks add the cost of a stopped blow to a per-soldier sum, and `StaminaService.Step` takes the sum. `Step` took it without condition, and its comment said the costs "cannot pile up". The caller then got conditions around `Step` (a forced band, an exempt people, an MCM opt-out, another peer's soldier), each added for its own reason, and each silently switched the drain off. The sum grew for as long as the soldier was not stepped and landed in one look when he was stepped again: a player who turned his opt-out off after two minutes was exhausted at once. The unit tests called `Step` directly, so none could see that the tick did not.

**Prevent:** when a producer and a consumer of an accumulator run on different schedules, write down every state in which the consumer does not run, and give each one a drain or a gate at the producer. Here both: the producer refuses a soldier that is not tracked, and the tick drops the sum on every look that does not step him (`StaminaService.Skip`). A comment that says "always" about a call is checked against the call's callers, not against its body. Pin the skip branch with a source-text test, since the tick needs the engine.

**Source:** [rca-stamina-phases-1-2-2026-11-19.md](../rca-stamina-phases-1-2-2026-11-19.md) row 1 (lenses 5 and 2).

### A lock on an agent's input does not stop an attack that TAOM code starts itself (#1497, 2026-11-19)

**Why missed:** stamina's Exhausted lock clears the attack, block, kick and jump bits of a soldier's input, for the player at the end of the controller's input build and for the AI in `OnAIInputSet`. Two TAOM features never touch that input: Dwarf Attacks and Troll Brute Force start their action from a behaviour tree with `Agent.SetActionChannel(..., ignorePriority: true)`. An Exhausted dwarf kept head-butting. The design was checked against the engine's paths and not against TAOM's own. A game log showed it: 512 kicks in a match where the AI does not kick.

**Prevent:** before a feature forbids an agent action by its input (a stun, a lock, a "cannot attack" state), grep `SetActionChannel(` and the `BehaviorTreeElements` folders in `Main` and `Client` for every starter of that action on a human agent, and give each starter's ready check a question to the locking feature's hook (`StaminaHooks.RefusesSpecialAttack`). A new feature that starts an attack from a tree asks the same hooks. Read the per-kind action counts of a first game run against what the AI can do: a count the AI cannot produce names a path the design did not know.

**Source:** [rca-stamina-phases-1-2-2026-11-19.md](../rca-stamina-phases-1-2-2026-11-19.md), addendum 2.

### A timer that counts from a War of the Ring phase counts from the day the phase really began (#1665, 2026-11-29)

**Why missed:** the minimum war length gate counted 168 days from `IWarOfTheRingService.GetEffectivePhaseDay(WarPhase.FullWar)`. That method returns the configured day, and its doc comment says it is not the day the phase was entered: a war switched on late, a lowered phase day or Test Mode starts the phase later. The War Chronicle fixed the same cause in October (C04), and Fire and Tribute anchors the same way, but the rule lived only in that doc comment. The author read the call and not the comment, and the lens brief repeated the author's anchor as a premise.

**Prevent:** a feature that waits a number of days after a phase saves the first day it saw the phase and counts from the later of that day and the configured day (`ChronicleService.PhaseDay`, `FireAndTributeService.ProjectedWarSeenDay`, `MomentumVictoryService.EarliestVictoryDay`). An old save without the saved day falls back to the configured day. Test a late start: the phase begins after its configured day, and the wait still runs in full.

**Source:** [rca-wotr-victory-min-days-2026-11-29.md](../rca-wotr-victory-min-days-2026-11-29.md) row G2 (Gemini, both runs).

### Validate a user-editable config's semantics at load, not only its syntax

Review #25 (RevoltTuning) found a HIGH bug where the provider logged "Loaded" success for any parseable file. A plausible user edit like a sign-flipped penalty `1.0` (should be `-1.0`) would silently flip the feature from "soften revolts" to "accelerate revolts" with no warning. Syntax-error tests (missing file, malformed JSON) did not cover this class of failure.

**Why missed:** the provider treated user-editable JSON as trusted input, and the defaults table in the docs was mistaken for a validation contract (`docs/reviews/REVIEW-LOG.md`, review 25, root-cause row 1).

**Prevent:** follow `.claude/rules/config-providers.md` "Config Providers MUST Validate": check ranges, ordering and sign after deserialization, fall back to the default with a warning, and test every value that parses and is still wrong.

**Source:** moved from the "Why" paragraph of `.claude/rules/config-providers.md` (2026-11-25); `docs/reviews/REVIEW-LOG.md` review 25.

### A rule that copies an engine exclusion is checked against the flags the real items carry (reach, #1652, 2026-11-29)

The `reach` trait lets a polearm tip thrust push a man back. Its hook copied the engine's own exclusions from `CanWeaponKnockback`, one of which refuses a weapon with `CanKnockDown`, so that the trait would never contradict the engine. Every spear in the game carries that flag, so the trait never fired in four game runs, with every unit test green: the tests built a weapon with no flags. **Why missed:** the exclusion was read from the engine method and never from the items; the brief and a researcher both said "a thrust knocks back only with WideGrip", which is one branch of that method and not the one that decided. **Prevent:** before a hook copies a condition from an engine rule, read that condition's input on the real data it will meet (here, the weapon flags of one shipped spear usage, in a game log or a tool); give the check line a count of the times the seam was asked beside the times the rule fired, so a rule that cannot fire reads as `asks=0` and not as a quiet pass; build at least one unit-test weapon from the flags a shipped item carries. **Source:** [troop-roles.md](../../features/troop-roles.md), "Why reach never fired, and the fix".

### A formation behaviour's weight is judged against the factors the tactics set, not against other weights (set-spears, 2026-11-29)

`BehaviorSetSpears` weighed 10 with the comment that ten wins whatever the tactic chose. `FormationAI.FindBestBehavior` multiplies a weight by the behaviour's factor, and `TacticCharge` sets `BehaviorCharge`'s factor to 10000 (`TacticCharge.cs:20-22`); a sally-out sets `BehaviorStop` to 1000. Read every `SetBehaviorWeight` call of the tactics before you pick a weight that must win, and put the engine lines in the comment. Record: [RCA](../rca-troop-roles-phase2-2026-11-29.md) E4.

### Before a trait goes on a new kind of troop, read every override of both damage models for that troop (beast charge, 2026-11-30)

The beast function got a `chargeImpact` row so that trolls and war beasts hit harder at a run. For a troll the damage did nothing: `ApplyDamageScaling` runs after `ApplyDamageAmplifications`, and there Troll Strikes replaces a listed troll's strike with its own fixed roll, while the role's `charge=` count still rose. The row's knockdown chance was worse than nothing: in `DecideAgentKnockedDownByBlow` a role charge answers before Troll Strikes' rule, so it could skip the heavy fall and floor a victim that is never floored. A dismount percent on the same row did nothing, because TAOM's own patch takes the dismount flag off every blow on the rider of a creature mount. **Why missed:** the builder sorted the troop's attacks into "through the model" and "written directly" and read only the override the trait uses; the comment on the knockdown chain ("each facade declines the others' hits") was true only while no troll had a role charge; both review lenses were told the intended effect as a fact. **Prevent:** before a trait row reaches a troop that another feature also serves (trolls, creature mounts and their riders, signature heroes), list every override of `TaomCombatMechanicsModel` and `TaomCustomBattleDamageModel` and every patch on `Agent.HandleBlowAux` that names that troop's monster or mount, in call order, and say for each whether it runs before or after the trait; a count on a check line is proof of an effect only where nothing later replaces the value. Put the intended effect into a review brief as a question. The same change then repeated the mistake one hour later: its hook for the trample added the charge in the task, and in a Fords of War match `FordsScriptedBlows` already sends that blow through the model, so the charge counted twice. Read a shared helper such as `CustomAttacksUtils.TakeDamage` to its end before you write "this blow never reaches the model". Record: [RCA](../rca-beast-charge-2026-11-30.md) 1 to 3 and 7.

### A value split across two driven properties is scaled by every later pass that scales one of them (longbow range, #1680, 2026-12-02)

The longbow range trait moves a share of `AiShooterError` into `AiShooterErrorWoRangeUpdate`: the native AI range reads only the first, the native shot adds both, so range grows and the shot stays. The race ability pass runs after the role pass in both agent stat models and multiplied `AiShooterError` alone, so under an aim bonus the moved share escaped it and a longbowman shot about 20 percent wider than an archer. Hero auras and Long Defeat effects go through the same applier. **Why missed:** the builder read the engine writers of the two values and the TAOM pass that ran before the role pass, not the passes after it. **Prevent:** when a hook moves an amount from one driven property into another, grep every TAOM writer of the first property in both stat models and check that each one after the hook treats the second the same way; test the sum after both passes. Found by two Claude lenses and both Gemini runs of the review.

### The race's knockdown resistance is in no stat model: a rule that wants it reads it itself (stun, #1690, 2026-12-02)

A role's stun asked `AgentStatCalculateModel.GetKnockDownResistance` for the victim's resistance and took the race's share to be part of the answer. Both TAOM stat models add the shares of an ability, a role and a leader there, and neither reads `raceModifiers.knockdownResistanceMultiplier` (dwarf 2.5, Sauron 3, trolls 4). The horse charge, the shield bash and the troll strike each read it from `IRaceCombatModifiersResolver`; the role's own charge does not. **Why missed:** the author read the overrides for the shares the feature already knew and inferred the race's from the config key's name; the unit tests used a fake resistance, so they could not show it. **Prevent:** before a rule reads a composed engine value, list every TAOM number that should be in it and quote the line that puts each one in; a number with no such line is the caller's to add. For a per-race number, grep its property in `Main` and copy what its other readers do. **Source:** [rca-role-effects-2026-12-02.md](../rca-role-effects-2026-12-02.md), row F2 (Engine lens, and Gemini run 2).

### A budget has a unit for each reader (garrison wage relief, #1688, 2026-12-02)

A wage relief of 45 percent was meant to let a fort keep 1.8 times the men for the same gold. Recruitment reads the fort's pay budget in gold (`GarrisonRecruitmentCampaignBehavior`, budget less the wage, divided by the wage of a man), so it filled the garrison. `GarrisonTroopsCampaignBehavior.CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage` reads the same budget as a number of men (`Round(budget x 1.5)`), and AI lords take the garrison down to it at each visit. The simulator gave 1.06 times the men with that second level, not 1.63. **Why missed:** the design listed both readers with file and line, and only the first was in the simulator; the second one's unit shows in no name, only in the comparison with a head count. **Prevent:** before a change to a price, a wage or a budget, list every engine reader of it and write the unit that each compares it with (gold, men, days, strength); put each reader that can undo the change into the simulator, and give the check a number that fails when one is left out. **Source:** [rca-garrison-strength-2026-12-02.md](../rca-garrison-strength-2026-12-02.md), F1 (Data flow and Tooling lenses).

**Also (siege storm, 2026-12-03):** a ratio has units too. The war ledger wrote a camp as strength and a garrison as men, and their quotient was read as "about 4 times the defenders". The key `dstr` now gives the defenders in the unit of the camp ([rca-siege-storm-2026-12-03.md](../rca-siege-storm-2026-12-03.md) F2).

### A fixed work share for each frame plus a maximum age can starve everybody (#1719, 2026-12-03)
The wheel sweep looked at two carts a frame and threw away a look whose last one was older than 1 s. With its limit of 64 carts at 30 frames a second each cart came round after 1.07 s, so every look would have been thrown away and no wheel would have floored anybody. The tests used three carts.
- **Why missed:** the share and the age were each right alone. No test ran the schedule at its own limit of carts and at a low frame rate.
- **Prevent:** when a schedule has a share for each frame and a freshness limit, give it the share that keeps the rate (`ceil(items * elapsed / period)`, with a minimum), and test it at the item limit and at 20 frames a second.
- **Source:** `TAOM.Tests/Features/TroopRoles/WheelsKnockdownTests.cs`; the Data flow lens of 2026-12-03.

### "One place for every X" is proved by a search for the engine's write, not for the wrapper (Unsteadied, #1719, 2026-12-03)
Every fear of TAOM was said to pass `CareerTroopHooks.ScaleFearDrain`, and a wiring test held it: each call of `CalculateMoraleChangeToCharacter` under `Main/Features` sits inside the wrapper. Two drains never ask that method. Winged Terror of The Long Defeat and the horn call of a Custom Battle write `ChangeMorale(-x)` with a fixed number, the first from `Main/Adapters`.
- **Why missed:** the search and the test looked for the calls that the wrapper wraps, so a road without the call was invisible to both.
- **Prevent:** before a text says "every", grep the engine member that does the effect (`ChangeMorale(-`, `.Morale =`) over all of `Main`, and name each road that stays outside.
- **Source:** the Data flow lens of 2026-12-03.

### A table that a reader guards with a version number never resets that number (Unsteadied, #1719, 2026-12-03)
`UnsteadyTable` and `EffectStackTable` let the damage thread read a slot without a lock: read the version, read the values, read the version again. `Clear` set the versions back to 0. A reader who took version 2 for one man, slept across `Clear` and the next man's write (version 2 again), got the next man's percent for the first. No battle showed it, because the v1.5.7 client never runs a hit beside the mission's end.
- **Why missed:** `Clear` emptied every array of the class, which reads as tidy. The concurrency test cleared the table after the reader had ended, and the reader could even start after the last write.
- **Prevent:** a version only grows. Clear the owner and the values, keep the number. A test of a lock-free reader waits for the reader's first read and clears between the writes.
- **Source:** `Main/Features/TroopRoles/Domain/UnsteadyTable.cs`, `RoleEffectStoreTests.UnsteadyTable_ConcurrentReadsAndWrites_NeverReturnGarbage`; the Codex review of 2026-12-03, F1 and F2.

### A damage-model call is not a landed blow (reckless, #1719, 2026-12-04)
The reckless check counted each `ApplyDamageScaling` call it raised for a raging beast. When a troll's swing crushes through, `Mission.MeleeHitCallback` asks the damage model again and again (v1.5.7 Mission.cs:5387) with `CombatCollisionResult.None`, and no blow follows (5422). One battle counted 38 blows while the trolls landed no strike through the model; four other troll battles counted 0 or 1. The check passed on calls that hurt nobody. The other counters of `TroopRoleHooks.ScaleDamage` count such calls too: hill and cave trolls carry a race `might`, and 197 of the 202 `might=` counts in the five battles came from calls that landed no blow (#1735).
- **Why missed:** the tests built a collision with the default result, `None`, and called it a melee strike. A unit test cannot show which calls the engine makes with no blow after them.
- **Prevent:** a counter or an effect in the damage model that stands for "a blow landed" requires `CollisionResult == StrikeAgent`, or counts in a hit callback. Before a check counts model calls, compare its count with the `[BlowDiag]` blow lines of one battle. A field whose meaning changes gets a new name, so the verdict tool does not count the old lines.
- **Source:** `Main/Features/TroopRoles/Hooks/TroopRoleHooks.Beasts.cs` (`IsMeleeBodyStrike`); the troll battles of the 2026-12-04 sessions 00-19-58, 00-26-08 and 04-18-27.

### A shortcut that skips an engine rebuild must prove the engine holds nothing (Hearten, #1760, 2026-12-05)
The first build of Hearten took a cancelled mount slow off the refresh list at once when its slot was marked unbuilt, to save one stat rebuild. But `SlowStacks.Add` marks a slot unbuilt whenever a new slow starts, also when the engine still holds an older slow whose end was not yet rebuilt. Cancelled again before the refresh reached it, that mount kept its slow speed with nothing left to restore it. Two outside reviewers found it blind; the unit tests passed.
- **Why missed:** the test built only the plain case, a slow never built, and read the mark as "the engine holds nothing". The mark meant "this stack's value was not built".
- **Prevent:** a path that skips an engine write (a stat rebuild, a morale or health write) proves from the engine side that nothing is owed, not from one flag of the store. When the saving is one call, keep the write.
- **Source:** `Main/Features/TroopRoles/Domain/SlowStacks.cs` (`Cancel`); the Codex and Grok reviews of 2026-12-05.

### A double in [0, 1) cast to float can be 1 (Hearten, #1760, 2026-12-05)
`_roll = () => (float)_random.NextDouble()` fed rules that take a roll in [0, 1) and return 0 for 1. `NextDouble` can return 1 - 2^-53, which rounds to 1.0f, so a won pulse could clear nothing after `Wins++`. The unit tests passed: they feed fixed rolls.
- **Why missed:** the range of the source was checked as a double, not after the cast.
- **Prevent:** draw a float in [0, 1) as `random.Next(1 << 24) * (1f / (1 << 24))`, or test the cast value against 1 before use.
- **Source:** `Main/Features/TroopRoles/Hooks/HeartenRunner.cs` (constructor); the Gemini pre-review of 2026-12-05.
