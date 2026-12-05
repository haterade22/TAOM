# Lessons — State, Lifecycle & Save

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new State, Lifecycle & Save lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### A process-singleton per-campaign cache must clear on `OnSessionLaunchedEvent` — "no SyncData / ephemeral" ≠ "reset between campaigns"
A DryIoc `Reuse.Singleton` service is created once in `OnSubModuleLoad` and lives for the whole game process — it is shared by EVERY campaign in that session. "No SyncData — ephemeral, rebuilds as it goes" correctly means *not written to the save*, but it does NOT mean *reset between campaigns*. CaravanTrade's `CaravanVisitMemory` (a singleton keyed by `MobileParty.StringId`) was never cleared on new-game/load, so a stale ring from campaign A survived an in-process switch and — because `MobileParty.StringId` is reused across campaigns — mis-penalized a fresh caravan's first hops in campaign B (self-heals within 4 town visits; Codex MED, #335).
- **Why missed:** the design reasoned about the *within-campaign* rebuild and the *save-load one-hop* cost, but never enumerated the *new/loaded campaign in the SAME process* state. Two deep-review agents (Completeness, Data Flow) both read "no SyncData — ephemeral" and accepted it; the data-flow "Lifecycle State Matrix" check lists entity states (alive/killed/removed/session-end) for entity mutations but doesn't name "process-singleton survives a campaign switch" as a state to enumerate for a shared cache.
- **Prevent:** any behavior fronting a process-singleton runtime cache subscribes `CampaignEvents.OnSessionLaunchedEvent` (fires on both new game and load) → `ClearAll()`, so no state leaks from campaign A into campaign B. Whenever a cache is a `Reuse.Singleton` keyed by a campaign-reused id (`*.StringId`), enumerate the cross-campaign-same-process state, not only the within-campaign and save-load states. Distinct from the `OnGameLoaded` entity-mutation matrix — this is about a shared cache outliving the campaign, not about mutating a loaded entity. **Carve-out — cross-campaign hand-off is a legitimate use:** the rule targets caches keyed on a campaign-reused `StringId`, not every singleton. `PlayerPossession` registers both its services `Reuse.Singleton` precisely so the character-creation choices survive into the campaign that REPLACES the one that recorded them (a multiplayer join discards the CC hero), and its `ResetForNewCampaign` deliberately clears the baseline hero id while keeping `_choices`. Before applying the clear-on-session-launch reflex, ask whether the state is a per-campaign cache or a payload the next campaign is meant to consume.
- **Source:** docs/reviews/rca-caravan-trade-recency-2026-07-11.md (#335; Codex adversarial pass).
- **Update 2026-10-08 (#764):** an `OnSessionLaunched` reset is safe only when nothing reads the singleton before your listener runs, and listeners run newest-first. For persisted per-campaign state, use the constructor reset in "Reset a per-campaign singleton in the constructor of a behavior built per campaign, not in a campaign event" (#764) near the end of this file.

### An engine bump can regress a feature whose managed bindings are unchanged — behavior-only changes in an engine method the feature drives unusually
Binding-test-green (`ilspycmd` confirms the method still exists with the same signature) does NOT mean the method's *body* is unchanged. 1.4.7 added an **unconditional** `Mission.InitialPlayerAgent` deref inside `DeploymentMissionController.SetupTeams()`/`FinishDeployment()` — invisible to binding tests, invisible to the category-tree decompile ("unaffected"), and harmless to every *normal* battle (which always has a player-controlled agent → non-null). It only NREs TAOM's **headless** shader-precompile battle, the one place that opens a battle with no human. The bump had dispositioned shader-precompile "unaffected" on the strength of the passing binding tests; the regression was invisible until the feature ran in-game.
- **Why missed:** the engine-bump verification gates (binding tests, managed-diff, parity audits) all check *surface*, not *behavior*, and the affected path is a headless one no offline gate exercises. The line-level regression is only visible in a diff of `SetupTeams` against the preserved 1.4.6 baseline — which nobody diffs unless a symptom points at it.
- **Prevent:** an engine bump's "binding tests pass" covers signature drift, not behavior drift. **In-game-exercise every headless / unusual-code-path feature after a bump** (shader precompile, any `MBGameManager.StartNewGame` headless battle, editor-mode tools) — not just the campaign/battle happy paths already on the `/engine-bump` control-battle list. When a symptom does point at an engine method, line-diff its body against the preserved prior-version baseline (`E:\Decompiled_Bannerlord\_categories_v<prev>\`), don't just confirm the signature.
- **Source:** docs/reviews/rca-shader-precompile-1.4.7-2026-07-11.md (#336; 1.4.7 `DeploymentMissionController` NRE, user-caught in-game)

### A rate integrated over elapsed time must bound its catch-up: a skip path is a state, not a filter
Any feature that accumulates `rate x (now - lastAppliedTime)` and can be *skipped* (a master toggle, an eligibility gate, a stall, an alt-tab) freezes `lastAppliedTime` while the clock keeps running, and then delivers the whole skipped window as one application when it resumes. DreadAura's morale drain shipped this way: toggling the MCM off and back on mid-battle handed the scheduler a 40-second elapsed, and one pulse took every enemy in radius from full morale to zero, an instant army-wide rout from a settings click. The per-source elapsed integration itself was correct and deliberate (it keeps the drain rate-exact while sources are round-robined across frames); what was missing was an upper bound distinguishing "this source was rescheduled" from "this feature was stopped."
- **Why missed:** the design reasoned about the *reschedule* case, which is the one the elapsed integration exists for, and never enumerated the *skip* case. Both existing tests fed a plausible elapsed (0.25s, 6s) and asserted unbounded pass-through, so they pinned the defect as intended behaviour. Four of five deep-review agents were structurally blind to it: it is not a signature question, not an allocation question, and not a coverage question. The Data Flow agent reached it from its NaN-polarity check on engine-sourced floats, because `Mission.CurrentTime` is one.
- **Prevent:** for every `now - lastX` that feeds a magnitude, ask what the largest reachable gap is and clamp to `max(interval, <one sensible ceiling>)`. Enumerate the skip paths explicitly: every `return` above the point where the stamp is written is one. Test the clamp with a gap far larger than any real frame time (DreadAura uses 40s against a 1s ceiling), and keep one test asserting a *sub*-ceiling gap still passes through exactly, or the clamp silently becomes a fixed-step integrator. Companion to the latch rules below: that family is about flags that leak, this one is about time that accumulates.
- **Source:** docs/reviews/rca-dread-aura-2026-08-13.md finding 1 (HIGH, pre-commit deep review).

### "Toggles gate I/O, never state transitions" covers IDENTITY and ELIGIBILITY predicates too, not just latch flags
The existing latch rule (below, from the tournament-exit hang) is written in terms of window flags, so it does not pattern-match when the toggle is folded into a *lookup* whose answer happens to gate a state transition somewhere else. DreadAura's `IDreadRegistry.ResolveSource` folded the master toggle and answered "is this agent a dread source?"; `DreadSourceTracker` used that answer to decide whether to add the agent to its tracked list. Net effect: a wraith spawning while the feature was toggled off was never registered, and re-enabling did not rearm the one-shot mission scan, so it projected nothing for the rest of the battle: silent, no log line, and a unit test pinned it as intended.
- **Why missed:** the rule's text and both its worked examples are about latches (`_windowActive`, `_inflight`). The author folded the toggle into the registry for master-toggle-completeness reasons (the Data Flow agent's own "enumerate every member and confirm each folds `IsEnabled`" check *encourages* this), not realising the fold had moved onto the registration path. Two review checks pulled in opposite directions here.
- **Prevent:** when folding a master toggle into a service member, trace what the CALLER does with the answer. If the caller writes state on the strength of it, the fold belongs downstream of the write, not upstream. Identity ("is this X?") and eligibility ("does this qualify?") should be toggle-independent by construction; the cleanest form is for the class to hold no settings reference at all, so it cannot consult the toggle even by accident. Gate the EFFECT instead. Where a fold is genuinely needed on a state-writing path, pair it with a re-arm on the false-to-true edge.
- **Source:** docs/reviews/rca-dread-aura-2026-08-13.md finding 2 (MED-HIGH); first instance docs/reviews/rca-tournament-exit-hang-2026-07-06.md.

### A progress-based gate needs an absolute cap, or its failure mode is unbounded silence
A gate that suppresses an alarm "while the subsystem is still making progress" must pair its
no-progress timeout with an ABSOLUTE cap on total suppression. Progress detected as "the counter
changed" is not the same as "the work is finishing": a counter that thrashes among positive values
(items completing while new ones arrive) refreshes the progress clock on every poll and suppresses
the alarm forever. The bug is then worse than the false positive the gate was added to fix, because a
false alarm is visible and permanent silence is not. `BattleLoadStallWatchdog.ShouldDeferForShaderCompile`
shipped into review with only the no-progress term (2026-09-04): an oscillating shader-compile count
would have deferred the crash bundle for the rest of the session on a load that never finished.
- **Why missed:** the predicate was written from one artifact (player bundle b18f3441) in which the
  queue genuinely WAS draining, so "changing" and "draining" were indistinguishable in the evidence
  and the author never enumerated the neighbouring case. The four non-data-flow review agents all
  passed it: standards and API compatibility do not ask liveness questions, and efficiency treats a
  gate as a cost, not as a duration. Only the data-flow agent framed the count TEMPORALLY, asking what
  repeated polls do rather than what one poll returns.
- **Prevent:** whenever you write a gate as "proceed while X looks fine", add "and never for longer
  than Y" in the same commit, and test the neighbouring case over many polls rather than one call.
  Distinguish the two exit reasons in whatever artifact the gate eventually produces, because they
  call for opposite responses. The canonical shape already exists in this repo:
  `ShaderPrecompileDecider` carries THREE independent stops for the same engine counter, a
  no-progress timeout, a `ChurnTimeout` churn backstop, and an absolute per-item cap, added after the
  1.4.7 precompile hang. **Read the sibling that already polls your counter before writing a new
  gate on it**. This failure was a lesson already in the codebase, in the same subsystem, about the
  same `GetNumberOfShaderCompilationsInProgress()` call, that was simply not consulted.
- **Source:** docs/reviews/rca-battle-load-render-wait-2026-09-04.md finding 1 (HIGH), issue #539;
  prior art `Main/Features/ShaderPrecompilation/ShaderPrecompileDecider.cs` (`PrecompileAbortReason.ChurnTimeout`).

### Diagnostics latches: state transitions unconditional, closers enumerated per opener path
A latch/window flag in a toggleable diagnostics feature (e.g. `BattleLoadDiagnostics._exitWindowActive`) has two failure classes the happy path hides. (1) **Toggle-gated transitions:** copying the sibling methods' `if (!IsEnabled) return;` early-out onto the method that CLOSES the latch means a mid-window MCM toggle-off latches it forever; re-enabling later emits spurious stamps with huge `t=+` values — misleading forensics from a forensics feature. (2) **Closer-path coverage:** the window opened on ANY `Mission.EndMission` but every closer was campaign-only (`FirstMapTick` needs `MapState`; `ResetLifecycle`'s sole caller was the campaign-only `PlayerEncounter_Start_Patch`), so custom-battle exits and chained missions leaked it — while the feature doc asserted the opposite, a safety claim written from intention rather than a caller trace. (Tournament-exit-hang deep review, 2026-07-06 — both caught by the Data Flow agent, invisible to the four per-file agents.)
- **Why missed:** the `IsEnabled` gate was copied wholesale from sibling logging methods without classifying which lines are I/O (gate) vs state transitions (never gate); the closer set was designed from the one path under investigation (campaign tournament exit).
- **Prevent:** in toggleable features, toggles gate I/O only — state-machine transitions run unconditionally, **verified at the OUTERMOST gate**: after making a method's state transition unconditional, grep every CALLER for `IsEnabled`-style guards that re-condition it (Codex caught exactly this one review later — the service closes were fixed but two hooks still gated the calls; the regression tests exercised the service directly and were structurally blind to hook-level early-outs). For every latch: enumerate every path that OPENS it and verify a closer exists on each (or gate the opener to the paths the closers cover, e.g. `Campaign.Current != null`). Never write a doc safety claim naming a mechanism ("closes on X") without grepping X's actual callers. Companion to `.claude/rules/harmony-patches.md` "Static State Machines" (that rule covers sentinel collisions; this covers closer coverage + toggle gating).
- **Source:** docs/reviews/rca-tournament-exit-hang-2026-07-06.md, issue #331.

### A flag that gates a custom `"start"`-token dialog line must be cleared on `ConversationEnded`, not only in its own consequence
When a CampaignBehavior opens a conversation from a menu (`CampaignMapConversation.OpenConversation`) and gates a custom greeting line at the `"start"` token on a one-shot flag (set in the menu consequence, cleared in the greeting's consequence), the flag **leaks** whenever the greeting line does NOT win the `"start"` token — because a higher-priority vanilla `"start"` line (e.g. `issue_counter_offer` at `int.MaxValue`, gated on the *partner* notable having an active issue) won the conversation instead. The greeting's consequence never fires, the flag stays set, and the emissary greeting then leaks into the next *normal* chat with that same notable. Clearing only in the consequence assumes your line always wins; it doesn't. (EliteEmissary `_pendingEmissaryHeroId`, deep-review 2026-06-25.)
- **Why missed:** the original design reasoned "our greeting fires → consequence clears the flag" without enumerating the path where a higher-priority engine line preempts our greeting. The two adversarial verifiers split (one MED-real, one NOT_A_BUG-because-rare) — the trigger is rare + cosmetic + self-healing, but real.
- **Prevent:** any one-shot flag that gates a `"start"`-rooted dialog line must be cleared on `CampaignEvents.ConversationEnded` (fires after EVERY conversation regardless of which line won), in addition to the line's own consequence. The consequence is the fast path; `ConversationEnded` is the guarantee. More generally: a flag cleared "when my code runs" leaks whenever a higher-priority external handler runs instead — clear it on the lifecycle-end event, not the success path.
- **Source:** docs/features/elite-emissary.md (Design Decisions) + CHANGELOG 2026-06-25 EliteEmissary.

### Read the player's CULTURE/KINGDOM only AFTER `OnCharacterCreationIsOver` — `OnNewGameCreated` / `OnSessionLaunched` run on the CC PLACEHOLDER culture
At `OnNewGameCreatedEvent` and `OnSessionLaunchedEvent` (new game), `Hero.MainHero.Culture` is still the character-creation DEFAULT/placeholder culture, not the player's chosen one — TAOM's culture-setting (Patch29 `SetSelectedCulture` / `FactionMap.CultureSettingService`) applies the chosen culture DURING the culture stage, which only completes at `OnCharacterCreationIsOverEvent`. SpecialResources seeded the starting resource at `OnNewGameCreated`+`OnSessionLaunched`, so a Gondor pick was seeded the PLACEHOLDER culture's resource (`battania` → Tribal Relics=20) and the chosen culture's resource (Castar) stayed 0. Found 2026-06-25 by an in-game test of EliteEmissary — the emissary correctly displayed `balance=0`; the bug was upstream.
- **Why missed:** the seed was wired to the obvious "new game / session start" hooks; nobody verified `Hero.MainHero.Culture` was the FINAL culture at that instant. The log proved it: `[SpecRes] InitializeHero: main_hero → Tribal Relics = 20` at new-game, then `Resolved resource 'caster' via culture 'gondor'` ~30s later.
- **Prevent:** any feature that seeds / snapshots / branches on the player's CULTURE or KINGDOM at game start must do so at `OnCharacterCreationIsOverEvent` (new game) + `OnGameLoadedEvent` (existing/legacy save), NEVER at `OnNewGameCreatedEvent` / `OnSessionLaunchedEvent` — those fire while CC is still mutating the player's culture. `OnGameLoaded` fires only on load (not new game), so the pair covers both entry points exactly once, each after culture-finalize. Contains-gate the load path so it never re-seeds an earned/spent balance.
- **Source:** CHANGELOG 2026-06-25 SpecialResources seeding fix + `docs/features/special-resources.md`.

### Audit what vanilla auto-UNDOES the engine state you create
When a TAOM feature *creates* persistent engine state — an alliance, a `StanceLink`, a `Settlement.Culture` override, a relation, a kingdom decision — don't stop at the creation path. Audit the full lifecycle: enumerate every vanilla system that can auto-UNDO that state, and confirm whether an existing TAOM guard actually covers the NEW instances. A new mechanism inherits the durability of the **least-protected existing category**, NOT the one you mentally file it under — a player-formed alliance defaults to `Neutral` tier, so TAOM's `AllianceCampaignBehavior_EndAlliance_Patch` (which hardens only `Permanent`-tier) leaves it unprotected and vanilla `AllianceCampaignBehavior.OnWarDeclared` (`AllianceCampaignBehavior.cs:678-681`) silently dissolves it via `EndAlliance` the instant war is declared.
- **Why missed:** Neither `/deep-review` (5 agents) nor Codex caught it — both scoped to the *forming* path and never traced "alliance forms; now what ends it?" A change-scoped review can't reach the fix's path (`IsWarAllowed`/`OnWarDeclared`) because it wasn't in the feature's original diff.
- **Prevent:** After writing a state-creating feature, ask three questions before "done": (1) What vanilla events/ticks/decisions can remove or invalidate this state? — grep vanilla for `End*`/`Remove*`/`Reset*`/`Clear*` on the type plus its `OnXxx` handlers. (2) Does any TAOM guard already protect a SIBLING category, and is my new instance inside or outside that guard's scope (guards are usually scoped to one lore tier / culture / flag)? (3) Block the trigger or the sink? — block the trigger when the player still needs the sink.
- **Source:** memory/feedback_new_engine_state_audit_what_undoes_it.md + docs/reviews/rca-player-alliance-freedom-2026-06-16.md

### When you block a state transition to PROTECT state, confirm a deliberate exit survives
Blocking a transition to keep state alive can turn protection into a cage. The first-pass alliance fix ("block the involuntary war via `IsWarAllowed` → false for player+ally") was reverted because `/review-codex` proved it soft-locks the player: v1.4.6 has **no "break alliance" UI**, so the player's ONLY exit from an alliance is to declare war on the ally (which triggers `OnWarDeclared → EndAlliance`). Blocking that war removed the only exit → the player is trapped for ~100 years. Also: don't ship a behavioral fix for an UNCONFIRMED root cause — the war-block targeted a hypothesis (form-then-broken vs never-persists) that in-game diagnostics hadn't confirmed; outcome was reverted to diagnostics-only.
- **Why missed:** The deep-review data-flow agent *asserted* "the player can break the alliance via the vanilla Break Alliance UI" — false (`KingdomDiplomacyVM` had no break-alliance action); relaying that unverified is the evidence-over-claims §A.4 trap.
- **Prevent:** When you block a state transition to protect state, enumerate every exit the entity had and confirm at least one DELIBERATE exit survives — decompile the UI/VM to see what actions actually exist, don't assume one does. Diagnose the confirmed cause first (Iron Law), then fix.
- **Source:** memory/feedback_new_engine_state_audit_what_undoes_it.md + docs/reviews/rca-player-alliance-freedom-2026-06-16.md

### Decompile vanilla setters before deserialize-then-mutate
When a feature deserializes a vanilla cache/dict structure and then re-mutates it via vanilla "Set" APIs, decompile the setter body to confirm Add-only vs Set-or-replace semantics — vanilla `Set...` method names often hide `Dictionary.Add` (throws `ArgumentException` on duplicate key). EditorCacheRebuild's incremental rebuild deserialized the full prior `_settlementToSettlementDistanceWithLandRatio` dict, then Phase 1 called vanilla `SetSettlementToSettlementDistanceWithLandRatio` — which ends in `value.Add(key, ...)` — so every recomputed pair touching a changed settlement threw. Same pattern hit Phase 0's `SetClosestSettlementToFaceIndex` → `_closestSettlementsToFaceIndices.Add(faceId, settlement)`.
- **Why missed:** Codex review #38 (2026-05-12) caught two P1 bugs from this exact gap — the "Set" prefix in the method name was misleading.
- **Prevent:** Before shipping a feature that (1) calls `DeserializeCache(...)` to restore prior cache state AND (2) then calls any vanilla `Set/Add/Register` API onto that state, decompile EVERY write API used. If any ends in `Dictionary.Add`/`List.Add` without a prior `Remove`, you have a dup-key crash. Fix with a pre-clean `Remove` step (added `INavigationCacheAdapter.RemoveDistanceEntriesFor`) OR skip the deserialize and do a fresh full rebuild. Also: if your feature pre-populates a subcache that deserialize then replaces, either run that pre-pop ONLY when not deserializing or make it idempotent.
- **Source:** memory/feedback_decompile_vanilla_setter_before_deserialize_mutate.md

### Standalone QuestBase subclass needs a non-empty SpecialQuestType or it's auto-cancelled on save-load
A custom `TaleWorlds.CampaignSystem.QuestBase` subclass NOT created by an `IssueBase` (e.g. a career/story quest you `StartQuest()` directly) is silently `CompleteQuestWithCancel`'d by `QuestManager.OnGameLoaded` on the first save-load unless `IsSpecialQuest` is true. `IsSpecialQuest => !string.IsNullOrEmpty(SpecialQuestType)` and `SpecialQuestType` defaults to `string.Empty`, so you MUST override it: `public override string SpecialQuestType => "taom_my_quest";` (any non-empty string). Without it, `QuestManager.OnGameLoaded` finds no owning `IssueBase`, `IsSpecialQuest` is false, the quest is added to a cancel list, and `InitializeQuestOnLoadWithQuestManager()` (which runs `RegisterEvents()` + `InitializeQuestOnGameLoad()`) is never reached. The quest works perfectly until the player saves and reloads, then vanishes.
- **Why missed:** TAOM career-quest system, deep-review API-compat agent, 2026-06-01. The 4-cluster 1.4.5 verification pass confirmed every `QuestBase` member *signature* compiled — but "the API exists" ≠ "the engine keeps my object alive across save-load." The cancellation contract lives in `QuestManager.OnGameLoaded`, invisible from `QuestBase`'s own signatures; the bug compiled clean, passed all unit tests (entry point, not unit-tested), and surfaces only in-game after a save-load.
- **Prevent:** Add `public override string SpecialQuestType => "<unique>";` to every standalone `QuestBase` subclass. Generalise — engine-managed-subclass lifecycle check: when you subclass a TaleWorlds type owned/driven by a *manager* (`QuestBase`←`QuestManager`, `IssueBase`←`IssueManager`, `MissionBehavior`←`Mission`, `CampaignBehaviorBase`←`CampaignEventDispatcher`), decompile the manager's `OnGameLoaded`/`OnSessionLaunched`/cleanup path and verify how it treats YOUR subclass — not just the base type's member signatures. Add "trace the manager's load/cleanup path" to the engine-API verification checklist.
- **Source:** memory/feedback_questbase_subclass_special_or_issue.md + docs/reviews/rca-career-quest-system-2026-06-01.md + docs/features/career-quest-system.md

### SaveableTypeDefiner global id is base+localId — start localId at 101, not 1
The engine global type id for a `SaveableTypeDefiner` class is `_saveBaseId + saveId` (decompiled `SaveableTypeDefiner.AddClassDefinition`, verified 1.4.5 — `new TypeDefinition(type, _saveBaseId + saveId, ...)`; same `+ localId` math for `AddStructDefinition`/`AddEnumDefinition`/`AddBasicTypeDefinition`). TAOM's definer bases step by 100 (EquipPresets `726900501`, FormationPreset `726900601`, CareerQuest `726900701`) and register classes at localId **101+** so the computed id lands in the base+100 century block clear of the previous definer. The trap: base-step (100) < the conventional localId (101), so `baseN + 101 == base(N+100) + 1`. `CareerQuestSaveableTypeDefiner` used localId **1** → `726900701 + 1 = 726900702`, which collided with FormationPreset's `726900601 + 101 = 726900702` → `System.ArgumentException: An item with the same key has already been added` in `SaveableTypeDefiner.AddClassDefinition` → `SaveManager.InitializeGlobalDefinitionContext` → `Module.Initialize` hard crash, before any save is loaded.
- **Why missed:** It's a Module-init-time crash, not save-time — no unit test exercises it, and both the deep-review and Codex passes reviewed save *correctness* (field graph, special-quest lifecycle), not the *id arithmetic across definers*. The "next in the 7269007xx series" comment looked sufficient but ignored the base-step/localId interaction.
- **Prevent:** For every new `SaveableTypeDefiner`: (1) pick the next base in the `7269xxx` series stepping by 100 (`...801`, `...901`); (2) start per-class `localId` at **101** (not 1); (3) compute `base + localId` for every class and confirm it's not in the existing key set (current TAOM keys: `726900602`, `726900603` EquipPresets, `726900702` FormationPreset, `726900802` CareerQuest); (4) multiple classes in one definer use `101, 102, 103…` (stay < 200 so you don't bleed into the next base's block).
- **Source:** memory/feedback_saveable_typedefiner_localid_offset.md + docs/reviews/rca-career-quest-system-2026-06-01.md

### Singleton controllers spawned from a per-mission MissionBehavior have asymmetric lifetime
When refactoring a per-mission `MissionBehavior` by extracting state machines into `Reuse.Singleton` controllers, every controller field becomes cross-mission state with no automatic disposal at mission boundary. The entry-point `MissionBehavior` is constructed fresh per mission via `mission.AddMissionBehavior(new XBehavior(...))` (e.g. `SubModule.cs:683`) — all its instance fields are discarded with `this` at mission end (the implicit "fresh per mission" guarantee). Singleton controllers do NOT get that guarantee: their fields persist for the whole process lifetime, cleared only by explicit `Reset()`/`Cleanup()`/`ClearAll()`. If `OnEndMission` runs cleanup ops in straight-line order and one throws (e.g. `_hudController.Cleanup` → vanilla `ScreenBase.RemoveLayer` calls `HandleFinalize` unconditionally, which can throw on Gauntlet teardown), the remaining ops silently skip — the next mission starts with stale singleton state (most visibly a `_hudInitialized=true` Singleton whose `TryInitialize` early-returns, killing the HUD for the rest of the session).
- **Why missed:** Deep-review fan-out on issue #102 surfaced this as a MED-severity systemic finding ("Systemic singleton-controller-per-mission-behavior lifetime asymmetry — root cause of HIGH#7 not named in findings"); verdict confirmed, applied 2026-06-02. Rejected alternative: downgrading controllers to `Reuse.Transient` — rejected because existing CareerSystem services are also Singleton with an established `ClearAll()` pattern, and Transient would break any future cross-mission state (e.g. an achievement counter).
- **Prevent:** When you spawn `Reuse.Singleton` controllers from a per-mission entry point: (1) wrap each cleanup op in its own try/catch in `OnEndMission` (LogWarning with op name + exception) so a throw in one cannot abort the others — this per-step try/catch IS the compensating control, auditable in one place; (2) inside controllers owning engine resources (GauntletLayer, ScreenBase), wrap engine-touching teardown in `try {...} catch {...} finally { /* field-reset */ }` so a throw can't leave the flag stuck; (3) capture screen ownership at attach time (`_attachedScreen`) — `ScreenManager.TopScreen` at mission end may not be the screen you attached to. Audit Messengers, QuickActions, SmartCavalryAI for the same shape if symptoms surface.
- **Source:** memory/feedback_singleton_controller_per_mission_behavior_lifetime_asymmetry.md (issue #102, applies to `CareerPerkMissionBehavior` → `IAbilityActivationController`/`IAbilityHudController`/`IAbilityEffectExecutor`)

### Enumerate every clear path in a state matrix before writing the set path
For any system that sets timed/stateful data (buffs, tracked dictionaries, scheduled callbacks), enumerate ALL clear paths in a state matrix BEFORE writing the set code. Phase IV had 3 lifecycle bugs — hero buff expiry unconditionally cleared reactivated buffs, hero death orphaned ally buff restore callbacks, and ally buff restore didn't trigger stat refresh — all "set" paths written without tracing "clear" paths.
- **Prevent:** For every `SetBuff`/`ScheduleRestore`/dictionary write, verify these clear paths exist and work: (1) normal expiry (timer fires) — guards against replacement? refreshes stats? (2) reactivation (new buff overwrites old) — does the old timer's restore guard against clearing the new buff? (3) entity death (hero/agent dies) — are all tracked entries for that entity cleaned up? (4) mission end — are all static dictionaries and pending callbacks cleared? (5) screen/state change — are UI-bound references released? Each "set" line needs a traceable "clear" for every exit path; if the clear is delegated to a scheduled callback, verify the callback survives context clearing (e.g. `_activeContexts.Clear()` dropping pending restores).
- **Source:** memory/feedback_lifecycle_state_matrix.md

### CampaignBehaviorBase has no OnGameEnd, and a static engine event outlives the campaign
`CampaignBehaviorBase` in v1.3.15 (verified via `ilspycmd ... -t TaleWorlds.CampaignSystem.CampaignBehaviorBase`) exposes only `RegisterEvents()` + `SyncData(IDataStore)`: no `OnFinalize`, no `OnGameEnd` virtual. A static engine event such as `ScreenManager.OnPushScreen` outlives every campaign and keeps each subscribed handler's target alive, so a campaign behavior that subscribes leaves one handler per save load behind. Nothing makes the orphan collectable, and an `OnGameOverEvent` unsubscribe does not run on a main-menu exit or a load over a live campaign.
- **Why missed:** Codex audit (Phase 9b #133, 2026-05-13) recommended an `OnGameEnd()` override that does not exist; the fix unsubscribed on Game Over and documented the limitation, claiming the orphan became GC-eligible. It never did: after N loads each party-screen open ran N handlers and wrote N `[SpecRes] PartyScreen session BEGUN` lines (#771). `TroopCountDiagnosticsBehavior` had the same shape.
- **Prevent:** (1) A campaign behavior subscribing to a static event keeps exactly one live handler per process: store the handler in a private static field, and in `RegisterEvents` remove the previous one, then store and add this instance's; Game Over removes it and clears the field. Or subscribe from a process-lifetime object (a `Reuse.Singleton` service) and add the handler once, removing before adding. Never write that the orphan is collectable. (2) `OnGameOverEvent.AddNonSerializedListener(this, ...)` is only a best-effort cleanup and does not cover main-menu exit. (3) For `Reuse.Singleton` service teardown needing campaign-2-in-same-process safety, use `OnNewGameCreatedEvent` on the ENTERING campaign (not OnGameOver on the exiting one), so reset happens just before fresh state is built: shipped in #124 (BannerInjection), #128 (CareerSystem), #130 (HeroRace), #131 (RaceAge), #132 (Siege).
- **Source:** #771 (static `ScreenManager.OnPushScreen` handlers stacked once per save load); earlier memory/feedback_campaignbehavior_no_ongameend.md (Phase 9b #133)

### Pick a lifecycle hook by locating the engine call it must precede — never by copying a neighbour

Startup work with an ordering requirement ("this must run before the engine does X") gets its hook by
decompiling the engine and finding where X happens, not by matching whatever hook an adjacent guard
uses. Also establish whether the chosen hook is a one-shot: `OnBeforeInitialModuleScreenSetAsRoot`
fires on **every** return to the main menu (`Module.OnApplicationTick` → `SetInitialModuleScreenAsRootScreen`,
installed v1.4.7 line 509 → 758), which is why `_basicTableauGuardApplied` exists; `OnSubModuleLoad`
runs once per process.
- **Why missed:** the save-definer collision preflight was wired into `OnBeforeInitialModuleScreenSetAsRoot`
  by analogy with the `Patch55_BasicTableauRaceGuard` block 18 lines above it. But `Module.Initialize`
  calls `SaveManager.InitializeGlobalDefinitionContext()` at line 285 — right after `LoadSubModules`
  (267, which is where every `OnSubModuleLoad` fires) and long before line 758. On the one boot where
  a definer collision existed the engine had already thrown, so the preflight could only ever run on
  boots where it had nothing to report. It was also unguarded, so it re-walked every loaded assembly
  and re-instantiated every `SaveableTypeDefiner` on each quit-to-menu.
- **Prevent:** this is the non-Harmony sibling of the apply-timing rule the `/deep-review` skill
  already carries for `_harmony.PatchCategory` (issue #299, `rca-savetableau-2026-06-24.md`).
  Generalise it: for ANY startup work with an ordering requirement, cite the engine file:line of the
  call you must precede in a comment at the call site, and state whether the hook is re-entrant. Do
  not accept "it's registered early" as evidence it runs in time.
- **Source:** `docs/reviews/rca-coop-interop-2026-07-31.md` findings #1 + #10

### Persisted data is only as trustworthy as the ENVIRONMENT that captured it — validate the SHAPE of the source, not just each value

`RacePersistenceService.CaptureHeroRaces` used to snapshot every hero's FaceGen race index
unconditionally. A co-op host running WITHOUT TAOM's modules has exactly one race ("human") in its
FaceGen table, so on that host every hero reads back as **0** — and the capture wrote
`legend="human"` plus `{every hero: 0}`. That map rode the host→client save transfer, and
`RestoreHeroRaces` on a full 15-race client resolved "human" to a genuinely valid id 0 and force-set
every hero in the world to human. The guard now refuses to capture below
`MinimumTrustworthyRaceCount = 2` (`_raceManager.GetOrderedRaceNames().Count`), keeping the existing
map and legend rather than clearing them, so a good capture already in memory survives the bad host.
- **Why missed:** per-value validation is structurally incapable of catching this. Every entry was
  individually well-formed — a valid hero id mapped to a valid race index, translated through a
  legend naming a race that really exists — and the existing validators (`IsValidRaceId`,
  `IsValidRaceName`, the legend range check) all pass on it. The corruption lives in the
  RELATIONSHIP between the capture environment and the restore environment, which no single value
  encodes. Two is the smallest count that can express "human and something else", so the race COUNT
  is the only tell available.
- **Prevent:** when a snapshot is taken in one process and applied in another (save transfer, save
  file, config export), the capture side needs a plausibility check on the SHAPE of the source it is
  reading — table size, expected id set, module presence — not only per-field validation. Skip the
  capture rather than clearing on failure: an empty state at least degrades to "no saved data" and
  lets entities keep their authored values, whereas a written-but-degenerate state overwrites them.
- **Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit 7cf5be28

### Two operations on one lifecycle event where one consumes the other's output: pin the ORDER with a test

`RacePersistenceBehavior.OnSessionLaunched()` runs `RestoreHeroRaces()` and then
`CaptureHeroRaces()`. The capture half is there because a host→client save transfer never raises
`OnBeforeSaveEvent`, which was the only capture trigger — so a joining player received a world with
no race data at all. But putting capture FIRST would snapshot the pre-restore state (every hero at
whatever race the raw XML gave them) and write it over the good map the restore is about to apply,
which is a worse bug than the one being fixed and leaves no trace. Two tests pin the ordering:
`OnSessionLaunched_RestoresThenCaptures` (NSubstitute `Received.InOrder`) and
`OnSessionLaunched_DoesNotCaptureBeforeRestoring` (explicit call-order list).
- **Why missed:** nothing about the ordering is visible in either method's own behaviour — each is
  correct in isolation and the wrong order still produces a green suite of per-method tests. The
  existing lifecycle rules in this file cover which EVENT to subscribe and which CLEAR paths exist;
  neither asks about the relative order of two handlers sharing one event.
- **Prevent:** whenever two operations run on a single lifecycle event and one consumes what the
  other produces, state the dependency in a comment at the call site and pin it with an order-asserting
  test. Ordering that only exists as the sequence of two statements is one careless reorder from
  silently inverting, and the failure mode is data loss rather than an exception.
- **Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit 7cf5be28

---

---

### Never write a `Save-compat:` claim from memory — a bare public field may or may not persist
`[SaveableField]` / `[SaveableProperty]` is not the whole story: Bannerlord also persists members through `AutoGeneratedSaveManager`'s generated accessors. `Hero.Culture` and `Settlement.Culture` are BOTH bare `public CultureObject Culture;` fields with no attribute — and `Hero.Culture` persists (it has an `AutoGeneratedGetMemberValueCulture` entry) while `Settlement.Culture` does not (zero entries; `Settlement.cs:961` re-reads it from XML on every load). Reasoning from the declaration alone gives you a 50/50 answer that reads as certain.
- **Why missed:** #374's Khand retag (2026-08-04) shipped "Save-compat: `Settlement.Culture` is persisted, so existing saves keep Easterling Khand. New campaigns only" into a docstring, the CHANGELOG, the feature doc and an RCA. It is the exact reverse — the retag lands on every existing save. Worse, the correct fact was already in the repo twice (`SettlementConversionRecord.cs`, `ICultureConversionService.cs`): TAOM's whole CultureConversion re-apply-on-load mechanism exists *because* settlement culture is not engine-saved. `evidence-over-claims.md` §C did not fire because a `Save-compat:` line reads as boilerplate rather than as a factual assertion about engine behaviour.
- **Prevent:** before writing any `Save-compat:` trailer, docstring or CHANGELOG line about a field's persistence — (a) grep the repo for an existing statement about that field, since a feature that works around the behaviour is the strongest possible evidence; (b) confirm against BOTH the attribute AND `AutoGeneratedSaveManager`'s member list for that type. Treat a persistence claim as a verifiable API fact, not as a formality.
- **Source:** `docs/reviews/rca-landless-culture-spawn-2026-08-04.md` (deep-review M3, 2026-08-04)

---

### Name the driving event for every state-machine edge — or explicitly accept polling latency

**Why missed:** The Enlistment core (2026-08-04) designed its 8-state machine first-principles but inherited its *drivers* from the donor mod, which was 100% poll-shaped (4 Hz tick). The `EnlistedPlayerCaptive` state existed with legal edges and full reconciler handling — but nothing subscribed `HeroPrisonerTaken`, so the edge only fired on the hourly tick, leaving up to an hour where the wait menu ticked against a party vanilla considered captive. A state without a named driving event looks complete in every per-file review; only the data-flow trace ("which event moves EnlistedBattle→Captive?") exposed it.

**Prevent:** When adding a state or edge to any persisted state machine, write down in the same commit WHICH campaign/mission event drives the transition — or an explicit "polled hourly, latency accepted because X" note. An edge with neither is a finding. Grep `CampaignEvents` for an event before settling for polling; the engine usually has one (`HeroPrisonerTaken/Released` existed all along, already used by CareerQuest and SpecialResources).

**Source:** `docs/reviews/rca-enlistment-core-2026-08-04.md` finding #6 (deep-review data-flow agent, event-coverage trace).

---

### Clearing cached agent-stat state is NOT an engine-side refresh — recompute every agent that baked it in, on EVERY clear path

**Why missed:** The #377 buff-lifecycle rework asked "when does the tracker ENTRY die?" and covered every clear path (expiry, death, agent delete, mission end). But the entry's side effect — buff values baked into `AgentDrivenProperties` — lives engine-side, and `Agent.UpdateAgentProperties()` is event-triggered (ammo/weapon/mount changes), never per-tick (decompile-verified). The expiry restores refreshed their agents; the hero-DEATH path cleared the dictionary AND `_activeContexts` (killing those restores) without refreshing anyone, so allies kept the buffed stats for the rest of the mission. A state matrix that only tracks the CACHE misses the CONSUMER.

**Prevent:** for every cached value that flows into `AgentDrivenProperties` (or any engine-side recomputed stat), every clear path must either (a) call `UpdateAgentProperties()` on each affected agent, or (b) provably leave the scheduled refresh alive. Snapshot the affected agent set BEFORE the clear (`GetBuffedAllyIndices()` pattern) — a cleared dictionary can't tell you who to refresh.

**Source:** `docs/reviews/rca-career-ux-arc-2026-08-05.md` finding #1 (deep-review data-flow agent, lifecycle trace).

### A sibling tracker's scan is a limb, not a redundancy: carry it or write down why the callback set is complete
`SignatureStrikesMissionLogic` (#605) was modelled on `DreadAuraMissionLogic` and `WargMissionBehavior` and registered agents through `OnAgentBuild` alone; both siblings also scan the agents already on the field once, for an agent built before the behavior could see it. The scan was dropped as redundant on the reasoning that behaviors initialize before spawns. That reasoning was never written down or proven, and the failure it guards against is silent: the one hero the feature exists for is simply never on the roster, and no log line says so.
- **Why missed:** the sibling was copied for its structure, and the limb whose purpose was not obvious was the one left out. `/deep-review` Agent 5's lifecycle matrix caught it; nothing before the review asked "which callbacks can miss an agent".
- **Prevent:** when a mission-scope tracker mirrors an existing one, keep every registration path the sibling has (build callback AND one-shot scan) unless the dropped path's safety is proven from the engine and stated in the class comment. A scan is one loop per mission; the proof costs more than the loop.
- **Source:** `docs/reviews/rca-signature-strikes-2026-09-16.md` finding 1.

### A stand-down must blind every consumer of the state it stops maintaining, not only its own callbacks
`SignatureStrikesMissionLogic.StandDown` (#605) set its disabled flag and cleared its queue, and left the agent roster populated. `TaomCombatMechanicsModel` probes that same singleton from inside `CreateMeleeBlow` for the primary-victim verdicts and reads the cooldown stamps the logic writes; with the logic no longer stamping, every overhead past the old stamp was granted a knockdown with no ring and no renewed cooldown, for the rest of the battle, after one caught exception. The five deep-review agents traced the roster's lifecycle through the logic's callbacks and found it clean; Codex asked what else reads it.
- **Why missed:** the disable was written from the owner's point of view. Shared state has more than one reader, and a disable that stops the WRITER while the READER keeps consuming the last written values is the same class as the tournament-exit "outermost gate" bypass, seen from the other side.
- **Prevent:** for any self-disable, stand-down or kill switch, list every consumer of the state the disabled component maintains (grep the singleton's interface for readers) and make the disable observable to each: clear the shared store, or expose the disabled flag on it. A store the owner stops updating is stale data to everyone else.
- **Source:** Codex review 114 F1, `docs/reviews/rca-signature-strikes-2026-09-16.md` C1.

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/modding/load-order-and-dependencies.md](../../modding/load-order-and-dependencies.md)
- [docs/modding/recipe-retire-content.md](../../modding/recipe-retire-content.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/lessons/build-tooling-workflow.md](./build-tooling-workflow.md)

<!-- backlinks-end -->
### Un-persisted state on a `Reuse.Singleton` service outlives the campaign — clear it at the session boundary

TAOM services are registered `Reuse.Singleton`, and `IoC.Configure()` runs once in `OnSubModuleLoad`,
so a service field lives for the whole Bannerlord PROCESS. Any field that is neither persisted by
`SyncData` nor cleared on a session boundary therefore survives quit-to-menu and reappears in the next
campaign loaded without restarting. FieldCommission's pending-offer queue did exactly that: an offer
earned in one save popped in the next, proposing a soldier the player did not have. Its sibling latch
(`IsShowingOffer`), lowered only from inside an inquiry callback, could stay raised for the rest of
the process and silently suppress every later offer.

**Why missed:** `ClearState()` was written against the fields that appear in `SyncData` — the mental
model was "reset what we persist". Transient state is invisible to that framing precisely because it
is not in the save file.

**Prevent:** enumerate EVERY instance field on a singleton service and classify each as save-scoped or
process-scoped. Save-scoped clears on a new campaign only; process-scoped clears on EVERY session
boundary, unconditionally and ahead of any `justLoadedFromSave` guard — gating it on the load flag is
what lets the previous campaign's state through. Naming the split in code (TAOM uses
`FieldCommissionSessionReset.ClearAll` vs `.ClearCarriedOverOffers`) makes the next edit pick a side.

**Source:** `docs/reviews/rca-field-commission-2026-08-07.md` findings 2 and 14.

**Update 2026-10-08 (#764):** "clear it at the session boundary" must still come before every reader. For persisted per-campaign state, use the constructor reset in "Reset a per-campaign singleton in the constructor of a behavior built per campaign, not in a campaign event" (#764) near the end of this file.

### A hand-back that reads only the OTHER actor's position will strand the player (Enlistment, 2026-08-08)

`DischargeService.RestoreCampaignContext` decided where to put the player entirely from
`CommanderSnapshot.SettlementId` — and never asked where the **player** was. When the commander had
no settlement (dead, marching, in a hideout) while the player stood inside one, the whole settlement
branch was skipped and the wait menu was then closed. Result: `CurrentSettlement` set, no menu.

That is terminal, and the engine offers no way out:
`MobileParty.DoUpdatePosition` returns early for any party with `CurrentSettlement != null`;
`CheckExitingSettlementParallel` explicitly skips `IsMainParty`; the menu the engine re-pushes for a
fortification is `town_outside`. For a village it pushes nothing at all.

*(Correction, 2026-08-24, #510 Codex round: this entry used to add that `town_outside`'s Leave
option calls `PlayerEncounter.Finish()` and no-ops on a null `Current`. The player never reaches
that option. `game_menu_town_outside_on_init` opens with
`args.MenuTitle = PlayerEncounter.EncounterSettlement.Name`, and `EncounterSettlement` is
`Current?.EncounterSettlementAux`, so the menu NREs at init inside the unguarded
`GameMenu.RunOnInit`. The failure is a CTD, not a stuck menu. The lesson below is unchanged;
only the engine detail was wrong, and it had been copied into three other artifacts before
anyone decompiled the init.)* And it survives save/reload, because the record now reads `NotEnlisted` and
every recovery loop early-returns on that.

**The rule:** a placement/cleanup step must be driven by the state of the actor it is placing, not
by the state of whatever it is placing them relative to. Ask "where is the player *now*" before
"where should they go". Where a teardown can leave an actor in a container, exiting that container
belongs on EVERY path, not inside the success branch of the happy path.

### Coercing a transient state at save time silently breaks its own re-derivation contract (Enlistment, 2026-08-08)

`EnlistmentRecord.ToPersistedState` coerces `EnlistedBattle` to `EnlistedAttached`, on the stated
grounds that "battle reality is re-derived from the engine at load". That re-derivation was never
implemented: `Assess` returns `Attached` when both parties are already in the map event, and nothing
else produces `EnlistedBattle`.

The consequence was worse than a wrong enum. On reload the engine restores
`MapStateData.GameMenuId = "encounter"`, and the menu redirect — gated on `EnlistedAttached`, which
the coercion had just made true — swallowed it. `MapEventManager.Tick` deliberately SKIPS
`MainParty.MapEvent`; the player's own event advances only via `PlayerEncounter.Update`, driven from
that menu. The battle could never resolve, and the wait menu has no `isLeave` option to escape by.

**The rule:** if you coerce a state on save because "it will be re-derived on load", write the
re-derivation in the same change and test the round trip. A coercion whose counterpart does not
exist is a silent data-loss bug that only manifests through a third system.

### A latch check placed above its own reset can never recover (Enlistment, 2026-08-08)

`ServiceMaintenanceService.EnsureServiceMenu` returned early on `_menuFailures >= MaxMenuFailures`
**before** the two lines that reset the counter to zero. Three transient failures therefore disabled
the wait-menu invariant for the rest of the process — on a `Reuse.Singleton`, so across
re-enlistment and across campaigns. The existing test pinned the back-off and stopped there; it
never asserted recovery.

This is `harmony-patches.md` "Latches & Toggle Gates" rule 2 in a new costume: **state transitions
come first, gates second.** When you add a back-off, add the test that proves it un-backs-off.

### Enumerate what runs BEFORE an event dispatch, not only the teardown after it

When reading engine state inside an event handler, verifying "the teardown runs later, so the data
is intact" is a half-audit. Decompile the dispatch site and walk *upward* through every path that
reaches it.

**Why missed:** AutoResolveDiagnostics (2026-08-08) confirmed `MapEventSide.HandleMapEventEnd()`
runs at `MapEvent.cs:2147`, after the `:2068` dispatch, and concluded `Party.MemberRoster` was
intact. It is not: `CaptureDefeatedPartyMembers` (`:2018`) strips captured troops from the defeated
parties and `MapEventSide.Route()` (`:1250`) empties the roster on a rout — both reached from the
`BattleState` setter at `:301`, well before the dispatch. Result: every composition measurement was
taken on winners only, a silent survivorship bias in the one thing the feature existed to measure.

**Prevent:** confirming the absence of one mutation is not confirming the absence of all mutations —
and do not stop at the second one either. The first fix swapped `MemberRoster` for
`MapEventParty.Troops`, which only flips per-descriptor state in its own mutators and looked safe.
It was not: `MapEventSide.MakeReadyParty` calls `MapEventParty.Update()`, which does
`_roster.Clear()` and rebuilds from the already-stripped `MemberRoster`. Measured over 4,380 live
battles, losing sides read a median 55% short and winners 1%.

**The general rule: the only reliable record of a pre-event state is one captured before the event.**
If a measurement must reflect state at time T, snapshot at time T; do not hunt for a field that
survives to time T+1. Sibling of "GameModel Cross-Entity Propagation" in `csharp-architecture.md`:
open the engine code, do not reason from the shape of the API.

**Source:** `docs/reviews/rca-autoresolve-diagnostics-2026-08-08.md` (P1, found independently by
Codex and the data-flow agent).

### Resetting the sibling fields is not the same as resetting the field

`AutoResolveDiagnosticsBehavior`'s session-launch handler cleared `_pending` and `_sequence`, under a
comment that named the exact hazard: "A second campaign in the same process must not inherit the
first one's tracking." The third field on the same class, `_censusWritten`, was not cleared. So the
troop census ran once per **process** rather than once per session, and a player who returned to the
main menu and started a second campaign got a log with no engine ground truth at all — silently, and
the census is what validates every tier and power figure the offline analysis rests on.

The adjacent correct code is what makes this hard to see: a reviewer reading the handler sees a reset
block with a rationale and moves on. Two agents plus an adversarial pass all found it only by
enumerating the class's fields rather than by reading the handler.

Second defect in the same method, same shape: the latch was set **before** the work it guards, so one
exception mid-write foreclosed the census permanently instead of leaving it retryable.

**How to apply:** at a session/campaign boundary, enumerate every instance field on the type and
decide for each whether it is session-scoped — do not review the reset block, review the field list.
Set an idempotence latch *after* the successful pass, never before, unless the retry itself is the
hazard.

**Source:** review wave on #430, 2026-08-08.

### A singleton holding an ENGINE OBJECT REFERENCE needs a load-time reset, not just an id

TAOM's DryIoc container is process-scoped, so a `Reuse.Singleton` outlives the campaign. A cached
*id* that survives a reload is the familiar hazard (a lord-party StringId is identical across a
reload of the same campaign, so a stale handle HITS the cache test). A cached engine **object
reference** is worse in the opposite direction: after a reload it can never match anything again, so
every identity check against it silently fails forever.

- **Why missed:** `ArmyMembershipAdapter._createdArmy` holds a live `Army`. The load hook already
  called `_maintenance.ResetSessionCaches()`, and the presence of one reset made the load path look
 handled; nobody asked which OTHER singletons hold campaign-scoped state. Left stale, the identity
 test in `LeaveArmy` could never match, so the army raised for a battle would never be disbanded,
  and a bare-ctor army carries a null `AiBehaviorObject` that crashes the map UI permanently.
- **Prevent:** at a load/session boundary, enumerate every instance field on every singleton the
 feature registers and classify each as campaign-scoped or process-scoped, review the FIELD LIST,
  not the reset block. Put the reset in the ONE service that owns per-session cache lifetime rather
  than wiring each collaborator separately into the load hook; that keeps the enumeration in one
  place and keeps the thin lifecycle behavior from accreting a dependency per cache.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #8.

### Enumerate the paths that end the SERVICE, not just the ones that end the EPISODE

A feature that acquires a resource for the duration of an episode (a battle, a mission, a quest) gets
its teardown reviewed in the vocabulary the feature is written in, "where does the battle end?" The
paths that end the whole SERVICE are a different question, they usually live in files the changeset
never touched, and they are where the leak is.

- **Why missed:** the transient army merge is acquired in `ServiceBattleService.TryJoin` and released
  in `OnCommanderBattleEnded`. Two review passes enumerated battle exits and one of them added a
  release to the reconciler's stale-battle self-heal. Nobody opened `DischargeService`, which is how
 service ENDS; it calls `ClearArmyAttachment()`, which detaches the player but knows nothing about
 the army, and discharge fires mid-battle whenever the MCM master switch is turned off or
  `CommanderDead` is raised from `EnlistedBattle`. Found by the Codex pass after ten agent-passes
  missed it.
- **Prevent:** for any resource acquired for an episode, list the exits in BOTH vocabularies before
 reviewing the teardown ("the episode ended" and "the feature stopped running") and include the
  MCM master switch, every discharge/cancel reason, captivity, death, and save/load in the second
  list. Then test the second list exhaustively (a `foreach` over the reason enum is cheap).
- **Second half of the same finding: a state-keyed guard is defeated by a state coercion.**
  `EnlistmentRecord.ToPersistedState` coerces `EnlistedBattle` to `EnlistedAttached` on save, so any
  `if (State == EnlistedBattle)` self-heal is structurally blind after a reload. Re-key such guards
  on the OBSERVABLE world (`IsInArmy`, "no map event anywhere") rather than on persisted state whose
  own serializer rewrites it. Grep the record's persist path for coercions before writing any guard
  that keys on a state value.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #12.

### "Is the sequence right?" and "is it still the same actor?" are different review questions

A two-phase operation (acquire now, release later) gets its ORDERING reviewed carefully, because
ordering bugs are the famous ones. The identity of the actor performing each phase is a separate
question, and a passing ordering test makes the whole area feel covered.

- **Why missed:** TAOM's service-war mirror has a dedicated, well-commented test asserting the
 pre-oath enemy set is snapshotted BEFORE any declaration, the ordering safeguard, and it is
  correct. But both the declare and the unwind resolve `Hero.MapFaction` LIVE, and `MapFaction` is
  `Clan.Kingdom ?? Clan`, so a player whose clan joins a kingdom mid-service declares as his clan and
 makes peace as the KINGDOM, ending a war for every vassal in it because one soldier was
  discharged, with nothing on screen connecting the two.
- **Prevent:** for any acquire-then-release pair, ask who the actor is at each end and whether the
  engine can change it in between. Player faction, clan, kingdom, party, army and settlement
  ownership are all live-resolved in Bannerlord and all mutable mid-campaign. Pin the identity in the
 persisted record at acquire time and refuse to release under a different one, refusing is almost
  always safer than acting, because the release is a mutation someone else now owns.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #14.

### A `static bool` diagnostic latch is process-scoped, and "once per session" is almost never what it delivers

`private static bool _faultReported` with a comment saying "once per session" is a process-lifetime
latch. Load campaign A, hit the fault, log once; quit to menu, load campaign B, hit a genuinely new
fault, and it is swallowed with no log at all. Campaign B then runs on the fallback path for its whole
life with nothing to explain why. Key the latch off `Campaign.Current` identity instead, or reset it on
a campaign-boundary event.

Second half, from the same finding: the latch was set BEFORE the log call, so a throwing logger would
have destroyed the one and only report. Latch AFTER the successful pass.

- **Why missed:** fourth instance of once-per-process where once-per-session was meant, and this file
  already contained both halves of the rule when the code was written. Writing a fault reporter feels
  like plumbing rather than state, so the state-lifecycle rules were not consulted.
- **Prevent:** for every `static` field in a Harmony patch or diagnostic helper, state which lifetime
  it is scoped to and how it is reset. If the answer is "it isn't", it is process-scoped, and say so in
  the comment rather than writing "session".
- **Source:** `docs/reviews/rca-fiefgranting-2026-08-14.md` finding #2.

### A patch class that caches a service in a static MUST be called from the unload sweep, and that is now gated
`SubModule.OnSubModuleUnloaded` disposes the IoC container, so any patch holding `_logger ??= IoC.Resolve<IModLogger>()` (or any other cached service) in a static field keeps a reference into a DISPOSED container across a reload-in-process, and silently drops everything it was meant to log. The .NET type stays loaded, so `_harmony.UnpatchAll` does not help: only an explicit `ResetForUnload()` clears it. Codex review #46 found this and fixed it by hand for four classes. Patch71 then shipped the fifth with the same omission (#486), because "add yourself to the sweep" lived only in those four files.
- **Why missed:** the sweep is four consecutive lines near the bottom of a 1,600-line single-owner file. Nothing connected "I added a static service cache" to "there is a list I must join", and no reviewer grepped for the pattern. Standards, compatibility and efficiency review all pass a class that simply omits a call.
- **Prevent:** `ResetForUnloadSweepTests.EveryResetForUnload_IsCalledFromOnSubModuleUnloaded` now scans `Main/` for every `public static void ResetForUnload()` and fails the build unless `OnSubModuleUnloaded` calls it. When you add a static service cache to a patch, add `ResetForUnload()` and the gate will tell you if you forget to wire it. **Verify a new gate actually fires** by breaking the thing it guards and watching it go red before trusting it (this one was: the Patch71 call was deleted, the test failed naming that class, and the call was restored).
- **Source:** docs/reviews/rca-field-commission-reset-equipments-2026-08-20.md (finding 8, second pass), #486; sibling Codex review #46.

### A process singleton holding per-campaign state needs a session-reset story, or campaign B inherits campaign A

SyncData only fires when a save RECORD exists; a brand-new campaign never calls LoadFrom, so a
process-lifetime service keeps the previous campaign's dictionaries and can then SAVE them into
the new campaign. Transient caches (party trackers, scan clocks, guard latches, visual shown-maps)
are worse: they survive a save LOAD too, and a loaded save has NEW engine objects under the old
ids, so a stale tracker drives a ghost party.

**Why missed:** the singleton-service precedent (RacePositionStore) is config, where process
lifetime is correct; the contracts specified LoadFrom/SaveInto and nobody asked the no-record
question. **Prevent:** ResetForNewSession() called from the behavior's OnSessionLaunched when no
SyncData load happened this session, PLUS every transient cache cleared inside LoadFrom; pin both
paths with SessionReset tests. Review lifecycle passes must walk a second campaign in one process
and a load-with-same-ids.

**Source:** docs/reviews/rca-yotthani-camps-2026-08-23.md Class 1 (2 CRITICAL, found independently
by the unbiased round-A review and Codex).

**Update 2026-10-08 (#764):** the `OnSessionLaunched` reset above ran too late for the War of the Ring
service, because a behavior added later read the singleton first. See "Reset a per-campaign singleton in the constructor of a behavior built per campaign, not in a campaign event" (#764) near the end of this file.

### A redirect list is a MASK over an invalid state, and every mask is one un-masking away from the crash

Enlistment walked the player into a settlement with `EnterSettlementAction.ApplyForParty` alone,
which creates no `PlayerEncounter` and no `LocationEncounter`. That state is unreachable in vanilla:
`EncounterManager.StartSettlementEncounter` always builds both. It looked safe only because
`RedirectMenuIds` swallowed `town`/`castle`/`village` and showed a TAOM menu instead. Then two
paths removed the mask, a month apart, and both crashed identically on
`game_menu_settlement_wait_on_init`'s unguarded `PlayerEncounter.EncounterSettlement.IsVillage`:
discharge, by clearing the record to `NotEnlisted` (which the redirect is gated on) before placing
the player, and shore leave, by releasing the settlement menus on purpose.

**Why missed:** the hazard WAS documented, twice, in exactly the right places. The follow path's own
doc comment named the crash, and the feature doc said letting the player use the town needed the
`LocationEncounter` work first. Shore leave was then written against that same feature doc and
shipped without it. Review passes read the mask as the mechanism and never asked what state the
mask was hiding.

**Prevent:** when you find yourself suppressing vanilla UI to keep a state survivable, name the
invalid state out loud and fix IT, or accept that you have set a trap for whoever removes the
suppression. Route the state change through one adapter chokepoint, and pin the chokepoint with an
IL-scanning ban test on the unsafe primitive (`SettlementEncounterInvariantTests`, built on the
shared `IlCallScanner`). Prose in a doc comment demonstrably does not hold the line. An allow-list
entry must state how that caller keeps the vanilla UI unreachable.

**Source:** issue #510, player crash bundle `d7d9f7d3` (TAOM v2.0.20 on Bannerlord v1.4.8); site B
shipped in v2.0.21 and v2.0.22. `docs/features/enlistment.md` "The settlement-encounter invariant".

### A flag that gates the UI must also gate the LOGIC the UI is describing, or the feature is inert

Shore leave set `record.OnTownLeave`, and that flag reached exactly two places: the menu redirect and
the wait-menu re-assertion. It never reached the attachment layer. `grep OnTownLeave` over
`EnlistmentReconciler.cs` and `ServiceAttachmentService.cs` returned nothing, so `Assess` went on
returning `SettlementExitRequired` the instant the commander's settlement differed and the hourly
reconciler dragged the player straight back out of the town the pass had just unlocked. A second
mechanism, the pump's 4 Hz position sync, pulled in the same direction. The feature shipped, read
correctly at every individual call site, and did nothing at all for two releases.

The tell is a state flag whose every consumer lives in the presentation or menu layer. A flag that
changes what the player may DO has to reach the code that decides what happens TO them.

**Why missed:** the feature was specified and reviewed as a menu-routing change, which is what it
literally was, and the menu routing worked. Nothing asked the second question: what else acts on the
player while the flag is set? Unit tests passed because they exercised the redirect, which was right.

**Prevent:** when adding a state flag, grep for it across the whole feature and list every layer it
reaches; if it reaches only presentation, say out loud why no service needs it. And measure the
feature end to end at least once, because a two second window is invisible to every test and obvious
in one log line. The live log here read `FOLLOW 08:22:59` / `EXIT 08:23:01`.

**Related but distinct** from the mask lesson above: that one is about suppressing vanilla UI to hide
an invalid state; this one is about a flag that changes the UI without changing the state at all.

**Source:** issue #512, live log 2026-08-25, `docs/features/enlistment.md` "Shore leave holds the
settlement (#512)".

### Enumerate every exit from the scope that SETS a latch, not just the one that clears it

A flag that gates other code's behaviour was set at the top of a `try` in `ApplyPreview` and cleared in a `finally` in the matching `RestoreDefault`. The pair looked symmetrical, so nobody enumerated the setter's own exits: a parse-failure `return` and a broad `catch` both left it set. The flag suppressed `Patch9_RaceFilter`, so a failed preview silently disabled the culture race filter for the rest of that face-generator visit, for a player who was by then editing their own face again. Codex found a third path the Claude agents missed, and it is the subtlest: `RestoreDefault` cleared the flag AFTER calling `SetBodyProperties`, and that call is the only thing that rebuilds the filtered selector, so the one refresh that would have restored the filter was itself suppressed.
- **Why missed:** reviewing the closer is not reviewing the latch. `.claude/rules/harmony-patches.md` "Latches & Toggle Gates" already states the closer-per-opener rule, but its stated scope is Harmony patch latches and this latch lives in a Hook class, so it never pattern-matched. Scope gap, not a missing rule.
- **Prevent:** acquire a cross-cutting flag in a `try`/`finally`, or clear it on every early return. Then ask separately whether the clear happens at the right MOMENT: if lifting the suppression is what allows some refresh to run, clear before that refresh, not after it.
- **Source:** docs/reviews/rca-player-switcher-2026-08-27.md findings 1 and 10 (#514).

### There is no rollback past `ChangePlayerCharacterAction`; report a post-commit failure as such

The handover wrapped its whole sequence in one catch that reported "continuing as the created character". That message is true only before `ChangePlayerCharacterAction.Apply` runs. After it, `Game.Current.PlayerTroop` has changed and the player-character-changed events have been dispatched to every listener; the engine offers no transaction and no rollback, so the player IS the new hero and the message is a lie about their own identity.
- **Why missed:** the test covering the catch threw at the ENTRY to `ApplyPlayerCharacter`, before any mutation. It validated the one scenario where the message is accurate and looked like it validated the general case. A test proves the scenario it constructs and nothing more.
- **Prevent:** when a sequence contains an irreversible step, track whether it ran and report post-commit failures with a distinct outcome and a distinct message. Write the failure test to throw AFTER the irreversible step, not before it.
- **Source:** docs/reviews/rca-player-switcher-2026-08-27.md finding 6 (#514; Codex P1).

### A guard that silently disables a feature needs a log line or a test that fails without it

`AiPartySizeSettingsWatcher.EnsureSubscribed(null)` returned quietly when MCM had not registered its settings yet. Correct and safe, and undiagnosable: the symptom of a real occurrence (an MCM change not taking effect until a reload) is exactly the symptom of the bug the watcher exists to fix, so it would have been misdiagnosed as the original defect and the guard never suspected. The same review found the paired shape in its own test, `EnsureSubscribed_RepeatedAndNullCalls_AreSafe`, whose stated subject was idempotence and whose assertion was `Assert.IsTrue(true)`: it passed with the `ReferenceEquals` guard deleted.
- **Why missed:** both were written as fail-safe and reviewed as correct. The question asked was "is this safe?", which they were. The question not asked was "if this safe path fires wrongly, how would anyone ever know?"
- **Prevent:** for every early-return that turns a feature OFF rather than throwing, require one of: a warning log naming the feature, or a unit test that fails when the guard is deleted. "No exception thrown" is not a passing condition for a test about behaviour. Applies hardest at optional-dependency attach points (MCM, a co-op host, an absent config file), where the guard is expected to fire in legitimate setups and so never looks suspicious.
- **Source:** docs/reviews/rca-ai-party-size-player-clan-2026-09-01.md findings 1 and 3.


### "Same shape as the sibling" is a design statement, not a correctness one -- audit the sibling before mirroring it

`MemoryStationSampler` was written as a deliberate mirror of `MemoryPressureSampler` ("Singleton like
its sibling") and inherited its un-reset state along with its shape: `_emitted` and `_capReported`
were never cleared, so a cap documented and named as per-SESSION was really per-PROCESS. A second
campaign in one process would inherit an exhausted budget, emit nothing at all, and leave its only
cap-reached warning sitting in a previous campaign's log.
- **Why missed:** mirroring an established sibling reads as the conservative choice, and the review
  attention went to what was NEW rather than to what was copied. The sibling's own latches
  (`_sessionLineEmitted`, `_warnLatched`, `_readFailureWarned`) still carry the same defect, so the
  pattern being copied was already an unfixed instance of this file's own rule.
- **Prevent:** before mirroring a class, run this file's checklist against the CLASS BEING COPIED and
  fix or explicitly inherit-with-reason. For any process-lifetime singleton, name the boundary that
  clears each field: the hook that fires on it (here `OnBeforeInitialModuleScreenSetAsRoot`, which
  re-fires on every main-menu return) and a test that a second session starts clean.
- **Source:** deep review of the memory-diagnostics changeset, 2026-09-01; RCA `docs/reviews/rca-memory-diagnostics-2026-09-01.md`.

### A "does the entity have X yet" test is not a new-game-vs-loaded-save discriminator
A legacy-data fallback gated on `!HasCareer(hero.StringId)` reads as "this is an old save", but on a
brand-new campaign it is equally true, because `OnSessionLaunched` fires before character creation
has even started: v1.4.8 `Campaign.DoLoadingForGameType` raises `OnSessionStart` at line 1695 and CC
is only pushed afterwards by `SandBoxGameManager.OnLoadFinished`. `Hero.MainHero` is still the
vanilla `main_hero` template there, culture `battania`, name Eren. So CareerSystem handed every new
player a Khand career plus its root choice about a minute before they picked their own, and because
`SetCareer` overwrites the career id without touching `ChoiceIds`, the ghost survived into the save
and permanently consumed the level-1 career point. Players reported it as "levelling grants no
career points"; the workaround they found, switching career at a lord and back, worked only because
`CareerSwitchService` is the single code path that calls `ClearCareer`.
- **Why missed:** the gate encodes an inference about lifecycle rather than reading it, and the
  comment beside it ("New games get career assigned during CC finalization") asserted the ordering
  the code depended on without anyone checking it. The test file had pasted a private copy of the
  fallback algorithm and asserted against that copy, so "should this run at all, and when" was not a
  question any test could fail. Two prior fixes in this same feature, the Phase 9b #128 ability-cache
  reset and #130 `RacePersistenceBehavior`, had already met the sibling half of this bug class.
- **Prevent:** when a handler must distinguish a new campaign from a loaded save, subscribe the event
  that IS that distinction. `OnGameLoadedEvent` fires only for saved campaigns and only before
  `OnSessionStart`; `OnNewGameCreatedEvent` fires only for new ones, and only after
  `CampaignBehaviorManager.RegisterEvents()` runs, so a listener added in `RegisterEvents` still
  receives it (`Campaign.cs`: 1583 calls `OnNewGameCreatedInternal`, which ends with
  `RegisterEvents()` at 1624; the dispatcher then fires at 1585). Never infer the phase from entity
  state. Companion rule for anything a wrongly-timed write already persisted: ship a repair pass that
  drops the bad rows on load, because the save keeps the defect long after the code stops making it.
  And when a test extracts an algorithm into its own copy to avoid an engine dependency, that copy
  can never cover WHEN the algorithm runs, which is the half that ships broken.
- **Source:** the 2026-09-02 career-points investigation; player logs `taom_debug_2026-09-02_09-50-33.log`
  and `_11-48-55.log` both show the fallback granting `blademaster_of_ren` 58 seconds before the real pick.

### A destructive repair deletes only on positive proof; a lookup's fallback is never that proof
A repair pass that prunes stored state must be written so that failing to prove an item BELONGS is
not the same as proving it is FOREIGN. The career-points repair originally built an allow-list from
the hero's career groups and deleted everything outside it. That reads identically on a healthy
install and is ruinous on a broken one: `CareerConfigProvider.EnsureLoaded` loads `taom_careers.xml`
and `taom_career_choices.xml` under SEPARATE try/catch blocks, so a malformed choices file leaves
every career resolvable and every group empty, the allow-list collapses to the root choice, and the
pass deletes the player's entire career tree, permanently, at the next save. Pre-fix, a broken
choices file was survivable and self-correcting.
- **Why missed:** the guard written was `if (career == null) return 0`, which covers the career being
  missing, not the CHOICES being missing, and every review question asked was about the career. This
  is a second instance of `csharp-architecture.md`'s "Lookup Functions With Fallbacks: Validate Before
  Lookup" (`GetChoicesForGroup` returns `EmptyChoices` as a survival fallback and that fallback was
  consumed as an acceptance criterion for a delete) and a set-shaped instance of the same file's
  NaN-gate polarity rule, which is scoped to floats and therefore did not fire. Both rules existed.
  An adversarial agent aimed squarely at this question read the provider, saw the collections were
  "possibly empty, never null", and concluded a load failure "degrades to keeps-everything", true
  only if both files fail together.
- **Prevent:** for any operation that DELETES persisted state, require an affirmative reason per
  item and treat every unresolvable answer as keep. Name the degenerate inputs explicitly (empty
  collection, null id, empty-string id) and assert each keeps everything. Ask of any allow-list: what
  does this contain when its data source failed to load, and what does the code then do? A repair
  that repairs nothing is always recoverable; one that deletes everything is not.
- **Source:** `docs/reviews/rca-career-points-2026-09-02.md` findings 1 and 4.

### A test that stubs the collaborator it is pinning behaviour against pins nothing
The career-points repair identified a choice's owning career through the choice's group. Every root
choice in `taom_career_choices.xml` carries `group_id=""`, so the real registry returns no owner for
any root, the ghost root would have survived, and the fix would not have fixed the reported bug. The
suite was green: the lifecycle tests stubbed `GetOwningCareerId("blademaster_of_ren_root")` to return
a career id that the real `CareerRegistry` never returns for a root choice.
- **Why missed:** the substitute encoded the author's belief about the collaborator rather than its
  behaviour, so the test asserted that belief back. All six review agents passed it, because the
  fiction was internally consistent and the production code matched it exactly.
- **Prevent:** when a test exists to pin how a collaborator RESOLVES something (ids, ownership,
  lookup semantics) rather than how the unit reacts to a resolution, drive it with the real
  collaborator over synthetic config. Keep substitutes for the unit's own branching. The tell:
  a `.Returns(...)` whose value you would have to check the data files to justify.
- **Source:** `docs/reviews/rca-career-points-2026-09-02.md` finding 2;
  `CareerRegistryTests.GetOwningCareerId_RootChoiceWithEmptyGroupId_ResolvesToItsCareer`.

### A comment asserting an invariant is not enforcement of it

`DeadMountDespawnService.CollectDue` returns `_dueBuffer`, its own reused `List<int>`, and the
caller's fade loop iterated it directly while calling `Agent.FadeOut`, which can drive
`Mission.OnAgentDeleted` synchronously. The behavior carried a comment saying the loop was safe
"precisely so" it never enumerated a mutable collection. The reasoning behind that was correct
(`Forget` touches `_deathTimes` alone, and nothing reachable re-enters `CollectDue`), but nothing
enforced it: a later `CollectDue` call anywhere in that call graph would hit `_dueBuffer.Clear()`
mid-iteration, and the comment would still read as true.
- **Why missed:** the comment recorded a conclusion the author had actually reached, so re-reading
  it confirmed the reasoning instead of testing whether anything held it in place. Only the
  data-flow agent, which opens both files at once and checks the identity of a returned collection,
  could see that the safety was a property of today's call graph rather than of the code.
- **Prevent:** when writing a comment that asserts a safety property, name what enforces it. If the
  honest answer is "nothing, but no current caller violates it", either write it that way ("safe
  today because X") or spend the few lines to make it structural. Here the fix was three lines: the
  caller copies into its own scratch list, so the invariant is local to one method instead of spread
  across two files. Watch for the words "structurally", "cannot", and "precisely so" in a comment
  about concurrency, re-entrancy, or ownership.
- **Source:** `docs/reviews/rca-mount-despawn-2026-09-03.md` finding 2.


### Two independent self-heals can become each other's precondition, and neither will ever fire
Enlistment had two recovery mechanisms written months apart. One was the only exit from a latched
battle state and refused to act while a `PlayerEncounter` was open; the other was the only thing that
closes a stranded `PlayerEncounter` and refused to act unless the state was already unlatched. Each
was the other's precondition, so the pair was a permanent deadlock: the player could not move, could
not open any encounter, and lost the feature's menu, with no path out short of a seven-day discharge
timer on a different code path.
- **Why missed:** each guard is locally correct and defensible, and neither file mentions the other. Unit tests covered each mechanism in isolation and both passed. The failure only exists in the product of the two, which nothing in the suite or the review checklist looked at.
- **Prevent:** when adding a recovery path, enumerate every OTHER recovery path for the same subsystem and ask what each one waits on. If A waits on a condition that only B clears, and B waits on a condition that only A clears, that is a deadlock regardless of how reasonable each guard reads alone. Prefer guards that name the real hazard (is this encounter part of a battle?) over guards that proxy it with a state or a flag that something else owns; a proxy is what lets two mechanisms disagree about what they are protecting.
- **Source:** docs/reviews/rca-enlistment-strand-2026-09-04.md (#538).

### A guard you delete because "it was never the real guard" may be load-bearing for a case you have not named
Superseded (#796): the gate was not needed; see campaign-mechanics.md ("A guard justified by engine ordering cites the decompiled lines"). The advice below is kept only as history and should not be followed: it produced R1b.

Removing a state gate from a self-heal, on the reasoning that the other guards expressed the real
condition, was believed to keep the sweep out of the battle loot window. It did not need to: the main
party stays in its map event through the loot screens, so the map-event guard already did.
- **Why missed:** the reasoning was symmetrical and sounded principled ("the state is a proxy, the map-event checks are the real condition"), and two other places in the same feature already documented the aftermath window in comments the author had read for other purposes without connecting them.
- **Prevent:** before deleting a guard, state what it currently excludes and find at least one concrete case in that excluded set. If the codebase contains another predicate over the same subsystem, diff yours against it term by term and account for every term you do not have: here the sweep's guards were exactly `noBattleAnywhere` minus its `!HasCurrent` term, which is the whole finding in one line. Then replace the proxy with a guard that names the hazard directly, so the protection survives in states nobody enumerated.
- **Source:** docs/reviews/rca-enlistment-strand-2026-09-04.md (#538), caught by the deep-review data-flow pass, not by the author or the tests.

### A cross-campaign identity guard must key on a VALUE, not on the campaign object

`Patch81_MarriageClanDraw`'s pool cache proved it was not serving campaign A's data to campaign B by
holding `Campaign.Current` in a static field and comparing with `ReferenceEquals`. That is a correct
staleness check and a memory leak at the same time: the static field pins the finished campaign's
entire object graph until the next campaign's first daily clan tick replaces it. Keying on
`Campaign.UniqueGameId` (a string, generated once per campaign by `MiscHelper.GenerateCampaignId`)
gives the identical discrimination and retains nothing.
- **Why missed:** every rule we had about cross-campaign statics, including `plans/001-cross-campaign-singleton-resets.md` and the architecture rule's "Session-Reset Story", is phrased as a CORRECTNESS question: does stale state leak forward. The field passes that question. All five deep-review agents ran it and agreed; the data-flow agent explicitly traced the reset and marked it CONNECTED. Nothing asked what the guard itself keeps alive, and the efficiency agent's remit is allocation and GC pressure, not retention, so a single long-lived reference is invisible to it.
- **Prevent:** when a static field exists to distinguish "which campaign/session/mission is this", store a value that identifies it (a string id, an int counter, a `CampaignTime`), never the engine object. If only the object will do, hold it in a `WeakReference`. Ask the retention question explicitly for every static that survives a campaign: not "does it reset?" but "what does it keep alive until it does?"
- **Source:** deep-review of MarriageAlignment (#542), 2026-09-06; found during triage of an unrelated finding, reported by no agent. RCA `docs/reviews/rca-marriage-alignment-2026-09-06.md` finding 2.

### A singleton holding an ABSOLUTE campaign timestamp is worse than a stale cache: it fires immediately, it does not self-heal
Second instance of the process-singleton lesson above, and the failure mode is a step harder. A stale keyed cache mis-scores a few entities and heals as it is overwritten (CaravanTrade, #335). A stale absolute campaign DAY does not heal: campaign days are absolute, so a leftover anchor from a campaign that ended at day 5 makes `nowDays - anchor` enormous the moment a later save loads, and any `elapsed >= threshold` gate built on it passes on the FIRST tick. Enlistment's `_staleBattleLatchSinceDays` (#551) gated a destructive `PlayerEncounter.Finish`, so the leak would have finished an encounter with no waiting at all, defeating the margin the threshold exists to give (the R1b premise about a loot screen was later corrected in #796).
- **Why missed:** the field is cleared on every tick where the tracked shape is absent, which makes it look self-managing, and the author's own doc comment asserted "a save/load restarts the clock" without checking the registration lifetime. All 5 deep-review agents passed it; the Standards agent explicitly evaluated the singleton-reset rule and concluded no reset was needed, reasoning from the in-session clearing. Only the data-flow agent traced the field out of the class into `EnlistmentIoC` and the load hook.
- **Prevent:** for any singleton field holding a campaign timestamp, ask BOTH questions separately: "is it cleared within a session?" and "what is its value on the first tick of the NEXT campaign?" Wire a reset, and add a second, self-contained guard for the path the reset does not reach. A backwards-running clock can only mean a different campaign or save, never a continuous episode, so re-anchor on it. Note that `ResetSessionCaches`-style hooks wired to `OnGameLoadedEvent` do NOT fire for a brand-new campaign; that path needs the intrinsic guard.
- **Source:** docs/reviews/rca-map-event-observer-2026-09-06.md, #551.

### Repair the OBJECT's state, not the field named in the stack trace
A save restores objects with `FormatterServices.GetUninitializedObject`: no constructor, no field
initializers. ModuleData XML then upgrades those registered instances in place, so an object whose
id was removed from ModuleData keeps EVERY field that `Deserialize` would have set at default,
including auto-property initializers. `CharacterObject` persists exactly two fields
(`_heroObject`, `_originCharacter`), so a stale one is null in at least four places at once. The
crash you got is simply the first null the load path reached, and repairing only that field moves
the crash to a later, less diagnosable site.
- **Why missed:** the crash report named `GetSkillValue`, so the repair filled the field
  `GetSkillValue` reads. `.claude/rules/csharp-architecture.md` "Entity State Matrix" is the rule
  that should have fired and did not, because it is scoped to `CampaignBehaviorBase` OnGameLoaded
  handlers and this was a Harmony postfix. Third consecutive instance of a rule missing a defect by
  one category.
- **Prevent:** before repairing any save-restored object, enumerate its `[SaveableField]` /
  `[SaveableProperty]` set and treat EVERY other field as suspect. For each one, grep the engine for
  an unguarded dereference and name the next crash. If the answer is "several", the repair must
  cover them all or the report must say plainly which crash it is deferring. Note that an
  auto-property initializer (`public T[] X { get; private set; } = new T[0];`) is constructor state
  and is therefore ALSO null on a save-restored object; it looks initialized in the source.
- **Source:** docs/reviews/rca-stale-character-repair-2026-09-06.md finding 1; bundle 065939b6.

### A persisted MCM default cannot be flipped: rename the property
`TaomSettings` persists as json2, and MCM populates the settings object from that file over the compiled default on every launch. So changing `= true` to `= false` on a property that has ever been live reaches fresh installs only; every install that launched TAOM while the attribute was visible keeps `true` forever. This is the trap that defeated the 2026-08-20 park of ShaderPrecompilation (it had to comment out the attributes instead), and it would have defeated shipping scene passes off by default on the way back.
- **Why missed:** a compiled default looks like the single source of truth, and the test suite reads the compiled class, so nothing red says the file wins. The park entry had written the trap down in the CHANGELOG and the feature doc; the fix pattern (rename) was not written anywhere.
- **Prevent:** to change the effective default of a shipped MCM setting for everyone, give the property a NEW name with the new default and drop the old one (the orphaned key in `TAOM.json` is ignored by MCM's `PopulateObject` load), update the co-op exclusion list, and keep the pinned settable-property count. Say in the C# comment why it was renamed, so the next reader does not "simplify" it back.
- **Source:** #560 (`EnableScenePassPrecompilation` to `EnableShaderPrecompileScenePasses`), 2026-09-11; `.claude/rules/csharp-architecture.md` MCM hint rule added the same day by #559.

### A step that defines the plan needs a terminal state for never having run
When a walk or pipeline discovers its own plan mid-flight (the shader walk's batch 1 reads the roster and re-plans the batches, because `MBObjectManager` does not exist at the main menu), every way that step can fail to complete (timeout, throw, empty result, stale callback) must map to an explicit outcome the rest of the machine reports. The first cut handled each of those for the ITEM and none for the PLAN: on a start timeout the placeholder plan stayed in place, `_index++` walked off its end, and `Finish()` said COMPLETE with nothing compiled.
- **Why missed:** the state machine was traced item by item, which is how the existing guards are written; nobody asked "what does completion mean if the step that defines the plan never ran". The 120-second start bound was inherited from a scene-pass load and never re-costed against a load that now includes the full CustomGame XML pass. A counter added in the same change (`_abortedItems`) missed one of four skip paths for the same reason: the paths were listed from memory.
- **Prevent:** for any new step the rest of the machine depends on, write the list of its non-completion outcomes and the report line for each BEFORE wiring it; make "never ran" a first-class terminal state (here `_rosterDiscovered` and an INCOMPLETE status). For any new counter, grep every call site of the method it counts (`BeginEnd()` had four) rather than the three you remember. Re-cost every inherited timeout when the work behind it changes.
- **Source:** `docs/reviews/rca-shader-precompile-reenable-2026-09-11.md` findings 1 and 2 (#560); caught by the deep-review data-flow agent tracing both orderings of "renders first" versus "times out first".

### A requested engine teardown is not done until the engine says so
The shader walk's runner treated its own state as the truth about the engine: `Ending` meant "we asked for a teardown", `Running` meant "we started a mission". Three real defects followed. `MBGameManager.EndGame()` is `async void` and dereferences `Game.Current` once no manager is current, so calling it with no game (a cancel in the settle window after the game was already gone, or after `StartNewGame` threw) throws past the caller's catch. Advancing on a teardown TIMEOUT started the next game while the old one could still be loading (`EndGame` waits on `IsLoaded`; the old `GameLoadingState.OnTick` can still fire `OnLoadFinished`). And a player who exited the shader battle from the scoreboard kept the game alive, started a normal custom battle, and received the walk's mission guard and, later, the runner's `EndGame()`.
- **Why missed:** five review agents traced the runner's state machine; none opened `EndGame`'s body, none asked what the engine does when the timeout fires with the game still present, and the "what if the player starts another mission" route was assumed impossible because the runner "owned the game" (it owns a game, not the missions started inside it).
- **Prevent:** every engine transition a state machine relies on gets a check on the ENGINE's side before the next action: `Game.Current != null` before `EndGame()`, a resolved teardown (menu reached) before starting anything, and an explicit claim of the mission you act on (`TryClaimMission` from `OnMissionBehaviorInitialize`), with a stand-down, not a teardown, when it is not yours. A cancel is a request that finishes through the normal teardown path, idempotent, never a second engine call. A timeout on a teardown is a failure to report, not a permission to proceed.
- **Source:** Codex adversarial pass on #560 (GPT-6-Astra, ultra), findings 1, 3 and 4; `docs/reviews/rca-shader-precompile-reenable-2026-09-11.md`.

### A singleton CampaignBehaviorBase re-added each campaign does not accumulate listeners or dialogue lines
`CampaignEvents` exposes static accessors, but `CampaignEvents.Instance => Campaign.Current.CampaignEvents` (installed v1.4.8, `CampaignEvents.cs:589`) and that object is constructed per campaign (`Campaign.cs:1368`), as is `ConversationManager` (`:1576`). `AddNonSerializedListener` in `RegisterEvents` and `AddDialogLine` in `OnSessionLaunched` therefore register into objects that die with the campaign; a `Reuse.Singleton` behavior that `SubModule.OnGameStart` re-adds is the established shape (FieldCommission, Enlistment, WandererAllegiance) and needs no session reset for that reason. Per-campaign STATE held in the singleton's fields is a different question and still needs the reset story in `.claude/rules/csharp-architecture.md`.
- **Why missed:** the review-time efficiency agent read `ReferenceMBEvent.AddNonSerializedListener` (no dedupe) and the static accessor, assumed the event object was process-static, and rated it HIGH; nothing written down said the accessor is a per-campaign indirection.
- **Prevent:** before rating a listener-accumulation finding, open `CampaignEvents.Instance` and the `Campaign` constructor; the question is who owns the event object, not whether the add call dedupes.
- **Source:** deep review of #575 (2026-09-12), efficiency agent HIGH, disputed; `docs/reviews/REVIEW-LOG.md` Review 100.

### An engine lifecycle virtual's firing set is read from its caller, not its name
`MBSubModuleBase.OnGameLoaded` sounds like "the game finished loading". On the installed v1.4.8 it is called from `Campaign.OnInitialize` only in the `SavedCampaign` branch (`Campaign.cs:1420-1427`), never for a new campaign, and BEFORE `LoadBehaviorData`; `OnGameInitializationFinished` (`:1452`) is the one that runs after `AllBehaviorDataLoaded` and on every loading type. A `[SaveLoad]` memory stamp was wired on both with comments, a feature doc and a CHANGELOG entry all asserting the wrong order and the wrong coverage; the code was fine, the three documents were not.
- **Why missed:** the seam was chosen from the virtual's name and the measurement's need. The API agent verified the signature existed, which is what its prompt asks; the call order was only checked because the data-flow prompt named the question. Same shape as the NavalTravel finding (open the engine CONSUMER, not just the override) applied to a lifecycle hook.
- **Prevent:** before wiring any `MBSubModuleBase` / `GameManager` virtual as a phase marker, open its caller in `Campaign` / `Game` / `Module`, and write into the comment at the seam WHICH `GameLoadingType`s reach it and where it sits relative to the engine step it is meant to bracket. A stamp whose documented position is wrong is worse than no stamp: the next reader bisects the wrong window.
- **Source:** deep review of the memory instruments (2026-09-12), data-flow agent; `docs/reviews/rca-memory-instruments-2026-09-12.md` finding 1.
- **Second occurrence, four days later (#606, 2026-09-16):** `MissionBehavior.OnBehaviorInitialize` sounds like "the behavior is being initialized". On v1.5.3 `Mission.AfterStart` dispatches it to the behaviors already in the list (`Mission.cs:3827`) BEFORE it calls `SubModule.OnMissionBehaviorInitialize` (`:3831`), where TAOM adds every one of its behaviors, and `AddMissionBehavior` calls only `OnCreated` (`:4699`). SignatureStrikes evaluated its mission gate there and was inert in Mike's first battle with no log line; the grep for other overriders found SmartCavalryAI, MixedFormations and SiegeDismount doing per-mission setup in the same dead callback, and none of their init log lines exists in any log on disk. Five deep-review agents and a Codex ultra pass read the file and never asked whether the callback fires for a behavior added the way TAOM adds them; the DreadAura precedent avoids the trap by reading its gate every tick, and the copy "improved" on it by caching at init. Stronger prevention this time: `MissionBehaviorLifecycleTests` fails on any new TAOM override of `OnBehaviorInitialize` not on its allowlist, `harmony-patches.md` (the rule that loads on `Hooks/**`) states the firing set, and the deep-review compatibility prompt now asks for the caller of every overridden lifecycle virtual.

### An evicted slot goes back to its allocator, or eviction becomes growth
`FormationLayoutService.ForgetAgent` removed a deleted unit's `(row, file)` from the slot map and stopped. `AssignNextSlot` hands a newcomer `NextMeleeIndex++`, so every replacement took a row deeper than the last, and in the front/back layouts row `ceil(melee / files)` is the other class's first row: ten melee, ten ranged, one melee death, and the replacement stands on the first archer. Codex (review 109) compiled the allocator and printed the collision; the unit test that shipped with the eviction asserted only that the recycled index got a different coordinate, which the defect satisfies.
- **Why missed:** the fix answered the stale-handle question (never seat a newcomer by index) and never asked the allocator question (where does the newcomer go). The oracle was written from the fix's intent, not from the invariant (unique slots inside the footprint).
- **Prevent:** when a change evicts from a store that also allocates, write down what the next allocation returns, and test the invariant over turnover (N deaths and replacements at a fixed population: uniqueness, class placement, bounded footprint), not the single step. `SlotAssignment.Forget` plus `TryReclaim` is the shape: the vacated slot waits for the next unit of its class.
- **Source:** `docs/reviews/raw/codex-adversarial-creature-handles-2026-09-13.md` F1; `docs/reviews/rca-warg-clip-on-horse-2026-09-13.md`; #595.

### Say what an existing save holds from the last released data, not from the working tree (#646, 2026-09-23)
The rider docs said an older campaign keeps Thranduil and the lords on the great elk. A hero's battle equipment is
saved, but the great elk's lord wiring never shipped in a release, so every player's save has them on a `charger`.
- **Why missed:** "before this change" was read from the working tree, which held another session's unreleased edit.
- **Prevent:** when you describe what existing saves contain, read the value at the last release tag
  (`git show <tag>:<path>`) and name both cases if an unreleased build could have written something else.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` row 5.
### A fail-closed rule is checked on every exit path, and traced through TAOM's own finalizers
`ModuleRunner.Run` had two correct rules on the same state: a faulted module is skipped for the session, and a module that owns save data throws in the steps that decide whether its `SyncData` runs. The skip came first (`if (_faulted.Contains(module.Id)) continue;`), so a save owner that faulted in a fail-open step (a main-menu phase, a mission start) or on a retried campaign start was skipped silently, and the campaign's next save would have dropped its data (`CampaignBehaviorManager` saves only the behaviors present). Each rule had its own test; the only test of the campaign-start step passed `failClosed: false`, which production never does. A second layer changes what the throw does: TAOM's `Patch37_CrashReport` finalizer on `Module.OnApplicationTick` swallows it while crash capture is on, and `GameLoadingState` re-runs the loading step on the next tick. With the fix, the save owner throws on every retry, so the load never finishes (stuck on the loading screen, save data kept); with crash capture off, the exception reaches the engine. Traced through the code, not seen in game.
- **Why missed:** the rules were written and tested one at a time, and the rethrow was traced up the engine's call chain to "no managed catch" without asking whether TAOM patches a frame on that chain.
- **Prevent:** when a guard can both skip and throw, test the SEQUENCE where both apply (fault in step A, then the fail-closed step B, then a retry of B), and let the class that documents the rule own the flag rather than a literal at the call site. Before relying on an exception to stop the game, grep `harmony-patch-registry.md` for a finalizer on every TAOM-reachable frame above the throw (`Module.OnApplicationTick`, `ScriptComponentBehavior.OnTick`, `MissionView.OnMissionScreenTick`).
- **Source:** `docs/reviews/rca-composition-root-first-steps-2026-09-24.md` findings 1, 2 and 12; Codex P2 and lenses 2, 5 and 6 (plan 018).
### "Every per-session value is reset" is an enumeration: sweep the singletons' mutable fields before writing it (plan 014, 2026-09-24)

Plan 014 reset three campaign-clock latches, and its CHANGELOG said "Both paths now clear every
per-session value". `EnlistmentReconciler._lossAnnouncedFor`, a shown-flag on the same singleton, is
per-session and no reset clears it (so a reloaded or repeated loss of the same commander can go
unannounced), and `FieldDutyRuntime` keeps a real-time pace estimate. The feature doc's bold claim
("on both lifecycle edges") sat one line below its own note that a co-op client's load skips the
reset.

- **Why missed:** the summary was written from the plan's list of three latches, not from the code.
  The architecture rule names shown-flags explicitly, but nobody swept for them.
- **Prevent:** before writing "every" about session state, list the fields not marked `readonly` on
  every `Reuse.Singleton` the feature and its adapters register, and mark each reset or not. Write the claim from that list, and name the values left out. State
  the edges exactly: a load gated on co-op authority is "a host's load".
- **Source:** `docs/reviews/rca-enlistment-session-scope-2026-09-24.md` findings 2 and 3.

### A state that ends "when the stop ends" is cleared on the stop's own edge, not on one way the player leaves (plan 014 decisions, 2026-09-24)

Decision 6 said the shore-leave offer's settlement latch clears when the column's stop ends. The
code cleared it in `ServiceAttachmentService.ExitSettlementForService`, the sweep that walks the
player out when the commander has gone. The offer grants a pass, and a pass suspends that sweep
(#512), so the route every accepted offer takes (the player walks out later through vanilla's Leave
option) never cleared it, and the next stop in the same town stayed silent. The feature doc called
"once per stop" literal. Four review lenses and Codex found it.

- **Why missed:** the stop's end was identified with one of the player's exits instead of with the
  event that ends a stop (the commander leaving the town). The `TownLeavePolicy` class doc still
  said a pass dies when the commander leaves, and the new tests called the handler directly, so no
  test went through a real route.
- **Prevent:** before wiring an "X ended" clear, list every way X can end and every way the player
  can leave it (sweep, pass, discharge, battle, load), and prefer the edge owned by X itself (here
  the commander's `OnSettlementLeft`, already routed and filtered) over any one exit. Test through
  the edge that raises the clear, not the handler it calls.
- **Source:** `docs/reviews/rca-enlistment-session-scope-decisions-2026-09-24.md` finding 1.

### "Released at game end" is a reachability claim, and "runs after X" is an ordering claim: trace both before writing them (plan 014 decisions, 2026-09-24)

`SubModule.OnGameEnd` was made to call Enlistment's session reset, and the CHANGELOG said the
finished campaign's commander party and army "are released at the main menu". The reset nulls two
handles, but `EnlistmentBehavior._lastSessionStarter` (a singleton field holding the finished
`CampaignGameStarter`, with every behavior and model) and `CommanderLordAdapter._lastSeenMapEvent`
still reference that campaign. The same change's comment said the reset runs "after the Game is
gone"; `Game.Destroy` calls `GameManager.OnGameEnd` before `GameType.OnDestroy` and before
`Game.Current = null`. A source-level test named `..._SoTheDeadCampaignsObjectsAreReleased` passed
on a commented-out call.

- **Why missed:** the outcome the call was meant to have was written down as the outcome it has.
  No one listed the other roots, and the teardown order was assumed rather than read (a recurrence
  of the "open its caller" lesson on `MBSubModuleBase` virtuals above).
- **Prevent:** a release claim names every root the feature's singletons hold into the object graph
  (grep the fields that are not `readonly` on every `Reuse.Singleton`, behaviors included) or says
  "handles dropped, heap effect unmeasured"; only a heap snapshot supports "released". Read the
  caller of a teardown virtual before writing when it runs. Name a source-presence test for what it
  proves, and make it ignore comment lines.
- **Source:** `docs/reviews/rca-enlistment-session-scope-decisions-2026-09-24.md` findings 2 to 4.

### Cache an MCM settings reference lazily, never in a constructor (plan 003, 2026-09-24)
`BattleBalanceSettingsProvider` took `TaomSettings.Instance` once in its constructor. MCM sets
`BaseSettingsProvider.Instance` only in `MCMSubModule.OnBeforeInitialModuleScreenSetAsRoot`, so a
resolve during `OnSubModuleLoad` (the `IoC.Configure` eager block, a patch hook `Initialize`) caches
null and pins every setting in the group to its compiled default for the session, with no log line.
It was safe only because its one resolve sits under `OnGameStart`, a fact recorded in the CHANGELOG.
- **Why missed:** the June code copied `NameplateFadeSettingsProvider`, the older constructor-read
  exemplar; the trap was documented only as a class comment in `NameplateRelationSettingsProvider`,
  never as a lesson, and a port verifies the commit it is given rather than re-designing it.
- **Prevent:** cache with `private TaomSettings? Settings => _settings ??= TaomSettings.Instance;`
  and read every value through it (MCM edits its one registered instance in place, so this stays
  live). Pin it with an IL rule that no constructor and no public getter calls `get_Instance`. A
  correctness precondition on WHEN a singleton is first resolved belongs in code, never in a
  CHANGELOG sentence.
- **Source:** `docs/reviews/rca-hot-path-resolve-and-grid-caching-2026-09-24.md` row 1;
  `NameplateRelationSettingsProvider.cs:14-17` (first occurrence, 2026-09-13).

### A SyncData key-miss guard is not a no-record guard, and the reset goes before an OnGameLoaded seed (plan 001, 2026-09-24)
Plan 001 made `SpecialResourcesBehavior.SyncData` load into a null local so a missing key cannot hand
back the live singleton's dictionary, and described it as covering "a save predating the feature". It
does not: v1.5.3 `CampaignBehaviorDataStore.LoadBehaviorData` calls `SyncData` only when a record
matches the behavior's StringId or type name, so a save older than the behavior never reaches the
guard, keeps the previous campaign's balances, and its `Contains`-gated legacy seed is skipped.
- **Why missed:** the plan predates this file's session-reset rule and stated the engine path from
  memory; the executor checked the plan's TAOM excerpts for drift but not its engine premises.
- **Prevent:** for every per-campaign singleton, name both load cases separately: a record without the
  key (the null-local guard) and no record at all (a `_syncedThisSession` flag the loading `SyncData`
  sets, as in `FiefGrantingCampaignBehavior` and `FieldCampCampaignBehavior`). Where the behavior seeds
  in `OnGameLoaded`, run the no-record reset as the first statement of `OnGameLoaded`, not in
  `OnSessionLaunched`: `Campaign.cs:1685-1686` raises `OnGameLoaded` before `OnSessionStart`, so a
  later reset would wipe the seed.
- **Source:** `docs/reviews/rca-cross-campaign-singleton-resets-2026-09-24.md` F1, F2.
- **Update 2026-10-08 (#764):** the `_syncedThisSession` latch answers "did a record load", but not "who read the singleton first". Prefer the constructor reset in "Reset a per-campaign singleton in the constructor of a behavior built per campaign, not in a campaign event" (#764) near the end of this file, which needs no latch.

### "No save data" means no TAOM save data; say what vanilla persists of what the feature changed (plan 022, 2026-09-24)
`companion-tactics.md` said OOB Auto-Assign changes "nothing campaign-side or save-backed" and used that as the reason
for no co-op gate. The accept path writes `Formation.Captain`, `agent.Formation` and the banner, and at deployment end
`SPOrderOfBattleVM.SaveConfiguration` persists the captains through `OrderOfBattleCampaignBehavior.SetFormationInfos`,
which writes one of four saved lists chosen by siege and army (a siege without an army writes `_siegeFormationInfos`).
- **Why missed:** the plan stated it, and "TAOM adds no `[SaveableField]`" was read as "nothing is saved".
- **Prevent:** a feature that drives a vanilla handler traces that handler to the end of its lifecycle (mission end,
  save) before a doc says what is or is not persisted, and a gating decision cites that trace, not the absence of
  TAOM fields.
- **Source:** `docs/reviews/rca-order-of-battle-auto-assign-2026-09-24.md` row 2 (Engine, Data flow, Codex P3).

### A loop guard withholds output only; the state cleanup still runs (plan 011, 2026-09-25)
The four Stop reminders exited at the top when `stop_hook_active` was true, the Stop that follows
Claude's answer to a reminder. That answer is usually what ends the streak: a build, a CHANGELOG
entry, a tag. The early exit skipped the "condition cleared, remove the marker" branch, so the
marker outlived its streak and muted the next one: block, build, continuation Stop, fresh C# edit,
and no reminder.
- **Why missed:** the plan prescribed the early return as the loop guard and kept the marker logic
  unchanged. The tests checked trigger, loop silence and mute, but never clear or re-arm, and never
  a condition that clears during the continuation.
- **Prevent:** place a loop or re-entry guard right before the emission it suppresses, never above
  the state bookkeeping. For every one-shot marker, test the full cycle: trigger, mute, clear,
  re-arm, and a clear that happens on the guarded path. Ask what the marker holds after an upgrade
  from an older writer, too.
- **Source:** `docs/reviews/rca-stop-reminders-and-trunk-guard-2026-09-24.md` F2, F10 (Codex P2).

### Enforce an invariant a daily process can break with an idempotent periodic pass, not a one-time latch
The armour gate's market sweep ran once per save behind a `StockSwept` flag. Gated stock then came back through
channels the latch could not see: a visiting armourer's bonus ending, AI lords selling old loot, the player selling a
piece. A daily per-town pass (`DailyTickSettlementEvent`) is idempotent, needs no saved flag and closes all of them.
Likewise the Lord's Harness stored a "running" stage and matched completion to the current main hero, so a Player
Switcher change or a throwing start stranded it for good.
- **Why missed:** both designs assumed nothing changes after the state is set.
- **Prevent:** when a feature keeps a world invariant ("no gated piece in a market that may not stock it"), ask what
  else writes that world; if anything does, enforce it periodically. Derive "is it running" from the engine's own
  list (`QuestManager.Quests`) and key completion on the quest's owner, not `Hero.MainHero`.
- **Source:** `docs/reviews/rca-armour-acquisition-2026-09-27.md` rows 7 and 10 (Design, Data flow B).

### Scope a running-quest check the way the state it guards is scoped
The ladder's rungs are per hero, but taking one up checked for anyone's running quest on it, while crediting and
the hand-in looked only at the main hero's. A CareerQuest is a special quest, which `QuestManager.OnPlayerCharacterChanged`
never cancels, so after an heir took over the old hero's rung quest blocked the new hero for good. (Correction,
2026-10-27: this entry first said "after a Player Switcher change"; Player Switcher runs only in a new campaign's
character creation, so mid-campaign only heir succession changes the player hero.)
- **Why missed:** the check came from the one-quest Lord's Harness ("a second would share the first's quest id"),
  and that premise was never re-derived: the quest list is a plain list. (Correction, 2026-10-27: the engine keys
  map markers and the journal record by quest StringId, `JournalLogEntry.IsRelatedTo`, so same-id quests share one
  journal entry.)
- **Prevent:** when state is per hero, every "is it running" check filters on the same owner; test the start, the
  credit and the hand-in with two owners. A repeat of the career-quest dedup fix (Codex P2, 2026-08-01).
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` row 2 (Data flow A).

### Never delete a shipped CareerQuest definition
A running `CareerQuest` whose definition is gone from `taom_career_quests.xml` at load becomes a silent zombie:
`InitializeQuestOnGameLoad` finds no definition, `RegisterEvents` returns early, nothing logs, and the quest sits in
the journal for good. The one-quest Lord's Harness could be removed outright only because no deployed build had carried it.
- **Why missed:** not missed; found by the ladder's engine research before the old quest was removed.
- **Prevent:** keep a shipped quest's definition (stop offering it instead), or cancel running instances at load
  with a message before deleting it; check the deployed `TAOM.dll` before calling a quest unshipped.
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` (engine research, Q4).

### The method that forgets drawn state also asks for a new drawing (2026-09-30)
Realm Borders cleared its tiles in `ForgetDrawn`, and five of its six callers set the repaint flag on the next
line. The sixth, switching the feature off, did not, so switching it back on left the map blank until an
unrelated capture.
- **Why missed:** the re-arm lived beside each call instead of inside the method, and the toggle was tested in
  one direction only.
- **Prevent:** put the re-arm inside the forgetting method, and test every toggle off and back on.
- **Source:** `docs/reviews/rca-realm-borders-2026-09-30.md` finding 2.

### A config object that hands out values in play is per-campaign state (2026-09-30)
The realm palette was loaded once per process like any config, but it removed each reserve colour as it gave
one to a realm created in play, so a second campaign in the same process inherited the first's colours and
drained the reserve. Handing out is state.
- **Why missed:** the palette was classed as config because it is read from a file.
- **Prevent:** keep the file read per process, and build the handing-out object per campaign (reset in the
  session-start path the singleton rule already requires); test a second campaign in one process.
- **Source:** `docs/reviews/rca-realm-borders-2026-09-30.md` finding 5.

### State that describes a per-campaign object lives in that object (2026-09-30)
Realm Borders kept the player's applied Your Realm colour in a service tuple beside the per-campaign palette and
cleared it by hand when a fresh palette was built. Every kingdomless player's realm key is `clan:player_faction`,
so without that one line a second campaign or a load in the same process matched the stale tuple and never
coloured the player's land, and no test pinned the line. The same feature had fixed the mirror case that morning.
- **Why missed:** the tuple read as a memo of the last call, not as campaign state, and every test ran one
  session.
- **Prevent:** put state that shares an object's lifetime inside that object, so its rebuild resets it by
  construction. A field that must stay outside names what resets it and the test that proves it, with a second
  campaign whose ids repeat the first's.
- **Source:** `docs/reviews/rca-realm-borders-2026-09-30.md` "Your Realm colour review", finding Y1.

### State opened in a UI flow needs a closer on every exit, not only a reset on every entry (2026-10-01)
FactionUI's hero picker reset its pick when a character creation started and passed a second-campaign test, yet five exits left state behind. Backing out of a picked hero and choosing Custom Character kept the hero's whole skill sheet, written when the face generator opened. TAOM's race filter (Patch9) re-snapped the pick's race. Quitting to the main menu from the faction screen pops the character-creation state without finalizing the culture stage's view, so the screen, its heroes and the pick stayed alive. The screen switched Player Switcher off through that feature's process-lifetime failure latch, so it stayed off after the picker itself was turned off. And an image hold leaked when a load threw after the count was taken.
- **Why missed:** the session-reset rule is phrased around campaign data (a new campaign, a load), and the latches rule's "closer coverage per opener path" read as a mission-diagnostics rule. Nobody listed the exits of a character-creation flow.
- **Prevent:** for any state a UI flow opens, list every way out (confirm, back, un-pick or the default choice, quit to the main menu or Esc, a setting turned off mid-flow, a throw) and give each a closer, or write nothing until the flow commits (the fix here: the face generator copies only the look and gear, the name and skills only at finalize). `SubModule.OnGameEnd` is the closer for state whose view is popped without being finalized. Never borrow another feature's failure latch for a per-flow decision; give the flow its own flag with its own resets.
- **Source:** `docs/reviews/rca-faction-ui-2026-10-01.md` class B.

### A flow that writes another feature's state clears it on every exit, whatever it recorded (2026-10-01)
The faction-screen takeover (#704) writes Player Switcher's session selection and kept its own record of the takeover. It wrote the selection before its record and cleared the selection only when its record said it had set one, so a throw between the two writes would have left a selection the 1100 handover still acts on, behind a flow that believed it held nothing. The comments on Player Switcher's writer, store and registration still named only its own picker and patch as writers.
- **Why missed:** "clear only what I set" reads as careful ownership, but the record and the state it describes can disagree, and only the other feature acts on the state.
- **Prevent:** write your record before the other feature's state, and on every exit clear the other feature's state unconditionally when nothing else can have set it in that flow (here: while the faction screen is the picker, Player Switcher's panel is hidden). When you add a writer to a split read/write interface, update the comments that list its writers.
- **Source:** `docs/reviews/rca-faction-ui-takeover-2026-10-01.md` T7, T10.

### Per-creation state is reset where every creation passes, not in a callback that may not exist (2026-10-02)
Player Switcher's handover record was reset in its character-creation handler's `InitializeContent`. That handler exists only when its registration succeeds; the registration is wrapped because a duplicate priority throws. New readers of the record after character creation (StartupResources and the treasury restore) do not check whether Player Switcher is enabled, so a failed registration would have left them an earlier campaign's lord id and gold, and the gold write accepted any hero.
- **Why missed:** the reset was inherited from the selection, whose every reader sat behind the same registration.
- **Prevent:** reset per-creation state in the event every creation raises (here `OnCharacterCreationInitialized`, before the registration that can throw), and make a write that targets "the player" check that it is the player. A new reader of old state re-audits where that state is reset.
- **Source:** `docs/reviews/rca-takeover-treasury-2026-10-02.md` G2.

### An engine bump that adds a write re-audits every claim about that field (2026-10-02)
v1.5.0 added `Hero.MainHero.Gold = 1000` to `CharacterCreationState.FinalizeCharacterCreationState`, after every character-creation handler. StartupResources' player gold was repaired for it, but Player Switcher kept two claims the assignment broke: "Carry Over Starting Gold" moved the created character's gold onto the lord, and an adopted wanderer received that purse through `KillCharacterAction`. Both values were overwritten moments later, so the knob changed nothing and the doc described a purse nobody kept.
- **Why missed:** the migration repaired the consumer whose symptom was reported, and nothing listed the other features that set the main hero's gold during character creation.
- **Prevent:** when an engine bump adds or moves a write to a field, grep TAOM for every writer of that field in the affected window and every doc or hint that states its value, before the migration is called done.
- **Source:** `docs/reviews/rca-takeover-treasury-2026-10-02.md` G10.

### A reading taken from a lifecycle event follows only the work that ran before that event (2026-10-02)
The 2026-09-12 memory run read the inventory's `[MemStation] enter` line as the heap after two engine collections (the previous close and this open) and concluded that the 2.6 GB still there was rooted state. In v1.5.3 the line is written from `ScreenManager.OnPushScreen`, which `GameStateManager.OnPushState` reaches through its listeners before its own `Common.MemoryCleanupGC()` (`GameStateManager.cs:281-288`), so the reading followed one collection, the pop's, taken while the closing screen was still on the stack. A screen-close heap release was removed as redundant on that reading; a release one frame after the pop was never tried.
- **Why missed:** the review checked that both state transitions collect, not where in each transition the sampler's event fires relative to the collection.
- **Prevent:** before inferring how many collections, cache clears or flushes a reading follows, read the order of the event that writes it against the side effects in the same method, and state that order next to the conclusion.
- **Source:** `plans/_audit/2026-10-02-perf/evidence/memory/inventory-open-alloc.md`; `docs/reviews/rca-memory-instruments-2026-09-12.md` finding 3.

### A per-mission summary is written on every teardown path, and a gate is read with its else branch (2026-10-02)
The `[AnimMem]` probe wrote its mission summary only from `OnEndMission`, whose caller is `Mission.EndMissionInternal`. A teardown that never calls `Mission.EndMission` (a mission state finalized without it: `MissionState.OnFinalize` calls `OnMissionStateFinalize` unconditionally, `MissionState.cs:49-52`) skips `EndMissionInternal` and reaches only `OnRemoveBehavior`, which `OnMissionStateFinalize` calls on every behaviour (`Mission.cs:2228`, `:4716`). The review then justified the fix with a false premise: that a network client never reaches `EndMissionInternal` because `CheckMissionEnd` is gated on `!GameNetwork.IsClient` (`:4852`). That gate covers only the first branch; a client that calls `EndMission` takes `else if (CurrentState != State.Continuing && currentTime > NextCheckTimeEndMission)` (`:4885-4888`) and runs `EndMissionInternal` on the next frame. The convergence pass caught it after the premise had reached the code comment, the RCA and the commit body.
- **Why missed:** the review read the condition on the first branch of `CheckMissionEnd` and stopped; the `else if` that a client takes was a few lines below.
- **Prevent:** for any end-of-mission output (summary, flush, release), write it from `OnRemoveBehavior` too, with a null-after-use latch so the normal path does not log twice. Before stating that a path never reaches a method, read every branch of the gating method, the `else` included, and quote the line that excludes it. Second occurrence of "An engine lifecycle virtual's firing set is read from its caller".
- **Source:** `docs/reviews/rca-anim-memory-probe-2026-10-02.md` C3; convergence round 1 in `docs/reviews/deep-review-036-anim-memory-probe-2026-10-02.md`.

### A buffer moved from a local to a field takes its owner's lifetime: empty it after use in a singleton (plan 033, 2026-10-02)
`SpatialGridDebugService` began scanning into a reused `List<Agent>` field. The service is a `Reuse.Singleton`, so the list kept the last overlay frame's agents, and through `Agent.Team` their finished mission, reachable into later battles; as a local it died with the frame.
- **Why missed:** the allocation fix was judged per call; nobody looked up the registration that sets the field's lifetime.
- **Prevent:** when hoisting a buffer into a field, read the owner's registration or construction site; if the owner outlives the data (an IoC singleton, a static), clear the buffer after each use and pin the clear with a test.
- **Source:** `docs/reviews/rca-creature-battle-allocations-2026-10-02.md` finding R9.

### Append new settlement rows at the end of the live settlements.xml, a town first (Arthedain, 2026-10-07)
A save made before a batch still loads `settlements.xml` (`SandBoxManager.InitializeSandboxXMLs` skips Heroes, Kingdoms and Factions on a saved game, not Settlements). For a town or village the save has never seen, `Settlement.Deserialize` runs `Alleys[num].Initialize` on an empty list and throws (`Settlement.cs:1034-1050`, v1.5.4); `MBObjectManager.LoadXML` wraps the whole file in an empty `catch` (`:786-797`), so the load stops without failing; no later row is marked ready, and the load unregisters every non-ready object (`Campaign.cs:1457`), so those settlements vanish from that save while its parties and heroes still point at them. Blue Craig's Luinkrag landed 34 rows from the end, ahead of 34 existing rows. Rows at the end are dropped cleanly instead: `IsReady` is set only after `Deserialize` returns and the load unregisters non-ready objects (`Campaign.cs:1457`). A castle has no `<CommonAreas>`, does not throw and would load ownerless, so a town heads the tail.
- **Why missed:** the map tools inserted after a region anchor to keep the file readable, a choice nobody had weighed against saves, and `docs/modding/settlements.md` predicted a crash from a v1.4.8 reading that missed the `catch`. Earlier mid-file batches had shipped as "new campaign only", so the order looked harmless.
- **Prevent:** both map tools append (`add_map_villages.append_settlements`), and `add_map_fortifications.py --check` fails unless the unreleased batch is the file's tail under a town (`save_order_findings`). Any hand edit to the live file follows the same rule.
- **Source:** `docs/reviews/rca-arthedain-2026-10-07.md` finding 1.

### A saved version marker has one writer, and that writer replaces the old marker (2026-10-14)
The career tree version is saved per hero as a `career_tree_vN` flag, and the migration reads the
highest one. Character creation, a career switch and the migration each only added a flag, so a flag
left by an earlier career could hide a later bump of the new career and certify picks made on another
tree.
- **Why missed:** the version belongs to a career but is stored per hero; the brief described adding
  the marker and never replacing it. The paths that could hit it were not proven reachable, which made
  it look harmless.
- **Prevent:** give a saved marker exactly one writer (`CareerTreeVersion.Stamp`) that removes every
  older marker of its kind before it writes; test it over a stale marker from another owner.
- **Source:** `docs/reviews/rca-career-e4e7-2026-10-14.md` finding 4.

### Reset a per-campaign singleton in the constructor of a behavior built per campaign, not in a campaign event (#764, 2026-10-08)
A process-lifetime singleton that holds persisted per-campaign state must be reset before anything can read it. The one point TAOM owns that precedes every campaign event on both paths is the constructor of a behavior built with `new` in `SubModule.OnGameStart`: `Campaign.cs:1410` runs before `LoadBehaviorData` (`:1448`) on a load and before `OnNewGameCreated` (`:1709`) on a new game, and a load's `SyncData` then restores the saved record over the reset (v1.5.4). `OnSessionLaunched` is too late whenever another reader gets there first: listeners run newest-first (see "Campaign-event listener dispatch is LIFO" in `harmony-il.md`), so a behavior added later runs its handler before yours, and vanilla's `OnNewGameCreated` handlers run before any session event. `RegisterEvents` is wrong too: on a load it runs after `LoadBehaviorData` and would wipe the restored record.
- **Why missed:** #764's first cut followed the session-reset rule in `csharp-architecture.md` and the earlier lessons in this file, which prescribe an `OnSessionLaunched` reset behind a `_syncedThisSession` latch. `WarOfTheRingMomentumBehavior`, added two lines later in `SubModule.cs`, read the stale FullWar in its own `OnSessionLaunched` and started the momentum war on day 0, and vanilla's `CampaignFactionManagerBehaviour` cached the stale "constant war" in `OnNewGameCreated`. The LIFO lesson had existed since #557, but it was filed under Harmony, not under resets.
- **Prevent:** put the reset in the constructor of a per-campaign behavior, and pin with a source-text test that `SubModule.cs` builds it with `new`: a container-singleton behavior is constructed once per process, so its constructor reset would run once. A behavior that is itself a container singleton must become per-campaign first. Before choosing any other reset point, list every reader of the singleton and the event it reads in.
- **Source:** `docs/reviews/rca-wotr-session-reset-2026-10-08.md` (#764).


### A session-launch write that raises a campaign event runs before vanilla's managers register their listeners (#772, 2026-10-08)
`OnSessionLaunched` listeners run inside `Campaign.OnSessionStart`'s event dispatch. The campaign's own managers register afterwards (v1.5.4 `Campaign.cs`): `KingdomManager.RegisterEvents` (its `WarDeclared` listener, `KingdomManager.cs:61-66`, `:90-100`) and `CampaignInformationManager.RegisterEvents` (which sets `_isSessionLaunched`, so chat notices stay silent until then, `CampaignInformationManager.cs:61-70`, `:79-83`). `ReconcileDeclaredWars` repaired saves in `OnSessionLaunched`, so its `DeclareWarAction`s reached the other campaign-event listeners (History entries, map notices) but not those two. Moving to `OnAfterSessionLaunched` does not help: it also precedes both registrations.
- **Why missed:** the call was placed where the phase check already lived, and the question "which listeners of the event I raise exist yet" is not one the session-reset lessons ask. The Engine lens (F26) and Codex (R1) reached the mechanism separately; the loss turned out harmless (faction Aggressiveness is written and never read in the v1.5.4 decompile; only the chat line is lost).
- **Prevent:** before raising a campaign event from a session event, list the listeners that matter and where each registers; if one is registered later, either defer the write to a first tick or prove and document the loss. Here a delayed repair was rejected (a tick handler, a flag, up to about 67 chat lines at once) and `docs/features/war-of-the-ring.md` states the behavior. The same limit applies to a phase transition fired at launch.
- **Source:** `docs/reviews/rca-wotr-phase2-wars-2026-10-08.md` (#772), Codex R1 and review finding F26.

### Every engine callback path re-checks the terminal state, not only the daily tick (2026-10-14)
`ChronicleService` skipped every Pending and Active event once the War of the Ring ended, and said so in the
feature doc, but only the launch and the daily step made the check. `OnSettlementOwnerChanged` and the siege-start
callback reached the same resolve method around it, so a conquest between War Ended and the next daily step paid
an Active siege and left a stale army focus (Codex F1, #765 Batch B).
- **Why missed:** the guard was written where the contract was read, the daily path; the engine-callback entry
  points were added afterwards, and no test fired a callback after the terminal state.
- **Prevent:** when a feature has a terminal state (war ended, feature off, campaign over), list every entry
  point that can resolve or pay (daily tick, each engine event, each console command) and put the check where they
  converge, here the shared callback wrapper. Add one test per entry point that fires after the terminal state.
- **Source:** `docs/reviews/rca-war-chronicle-events-2026-10-14.md` F1 (Codex), fixed in `8f2c9e458`.

### A migration over saved data runs for every record the save restores, not only the player's (2026-10-14)
The career tree-version migration ran at session launch for `Hero.MainHero` only, while persistence restores
career data for every saved hero and the passive cache walks them all. A co-op hero, or one the player takes over
later, is never the main hero at launch, and the possession path skips a hero reconciled in an earlier session, so
such a hero kept its old-tree picks after a tree update.
- **Why missed:** the call was placed beside the existing repair pass, which runs for the main hero only, and took
  its scope; the review traced the load order and every assignment path, not which records exist at load.
- **Prevent:** before writing a load-time migration, list where the records come from (`SyncData` restores the whole
  dictionary) and migrate each one; tell only the player. Test it with two records, the player and another.
- **Source:** `docs/reviews/rca-career-e4e7-2026-10-14.md` X1 (Codex), fixed in `59c1803d2`.

### After a load, the daily tick can repeat the save's own day: guard once-a-day work by day (#793, 2026-10-14)
On every load, v1.5.5 `Campaign.CreateCampaignEvents` (`Campaign.cs:1022-1030`) sets the daily event's first wait
to the part of the current day already elapsed, and `MBCampaignEvent` schedules it at now plus that wait
(`MBCampaignEvent.cs:32`). A save made a fraction f into elapsed day S next ticks at S + 2f. So a save in the
first half of an elapsed day (09:00 to 21:00 on vanilla's calendar clock, since elapsed days start at
`CampaignStartTime`) runs day S's daily handlers twice, and repeated reloads can skip a day.
- **Why missed:** `rca-wotr-phase-ordering-2026-07-30.md`, checked against v1.4.7, said the event re-aligns on
  load (corrected 2026-10-14). The #792 review found the war ledger's reload rule resting on that premise.
- **Prevent:** a daily handler that must not run twice records the last day it ran, saves it with its state and
  skips a repeat (`WarChronicleDailyGate`). Describe the boundary in elapsed days, never in calendar hours.
  TAOM's other daily listeners are not audited yet (#793).
- **Source:** #793; `docs/reviews/rca-review-followups-2026-10-14.md`; `docs/features/war-chronicle.md` "Once
  per day".

### Rebuild a feature's owned effects from the current state on every refresh, not only on a transition (2026-10-09)
The rally removed a kingdom's war effects only when its tier changed. A saved effect whose kind `rally.json` now
sets to 0 survived a same-tier refresh, because `Apply` skips a zero magnitude and the kept source was never
rebuilt (Codex F3). The tier-drop fix in the same batch had the same shape.
- **Why missed:** cleanup was tied to the change the author pictured, so a same-tier refresh after a config
  change or a reload looked covered.
- **Prevent:** on every eligible refresh, remove everything the feature owns, then apply the current state's
  nonzero entries. Test a same-state refresh after the config changes under a loaded save.
- **Source:** `docs/reviews/rca-war-chronicle-batch-a-2026-10-09.md` F3, fixed in `2ee36e1fa`.

### Do not make peace or war in `OnSessionLaunched` on a load (#818, 2026-10-18)
The first version of the War of the Ring sweep made peace from `OnSessionLaunched`. On a load that event runs before
`MapEventManager.OnAfterLoad` and `SiegeEventManager.OnAfterLoad` (`Campaign.cs:754` against `:765-766`), and each peace
raises `OnMapEventContinuityNeedsUpdate`, which can pull parties out of battles and sieges and open a menu its own
behavior has not registered yet.
- **Why missed:** session launch was chosen to act early on new games; the load order of the map event managers was not
  traced.
- **Prevent:** run stance changes on the first daily tick, or from an event that fires after the managers are restored.
  `EnforcePermanentAlliances` has the same shape and rarely acts.
- **Source:** `docs/reviews/rca-wotr-war-rule-2026-10-18.md` finding 8.

### A two-sample falling `shaders=` count is not "draining" when the 1 Hz stream went silent (2026-10-18)
The battle-load triage tool called a player bundle (public 1.4.8 build, 2026-10-18) a cold shader cache that was
DRAINING: two `WaitingForRender` samples read 3128 then 3066. But the line is written once per second on every
render-wait frame, and the log held nothing after +11.7 s while the watchdog fired about 290 s later. The watchdog
fires only when the published count is unchanged for 60 s, so the count was frozen and the main thread had gone
silent. Slow compile and wedge cannot be told apart from that log.
- **Why missed:** the tool compared the first and last sample and never asked how long after the last sample the
  watchdog line came.
- **Prevent:** judge a periodic stream by its cadence as well as its values. `triage_battle_load.py` now reports
  the frozen case when the gap to the watchdog line is 30 s or more
  (`RENDER_WAIT_SILENCE_THRESHOLD_S`), and names the next evidence: `compile_shader` lines in the full
  `rgl_log_<pid>.txt`, then a hang dump.
- **Outcome:** it was a wedge. The player found that every large battle loaded again once their hero's Warg
  mount was swapped for a horse (elf hero, public 1.4.8 build, 2026-10-19). The old verdict would have sent them to
  wait out a shader compile that was not the cause.
- **Source:** player bundle `taom_crash_20261018_184529_b18f3441`; fix in `tools/triage_battle_load.py`.

### The end of the log is a second silence anchor when no watchdog line follows the last sample (2026-10-26)
A player log from 2026-10-25 again got the DRAINING verdict: three `WaitingForRender` samples (2771, 2737, 2704),
then 117 s of `[MemSample]` lines and no watchdog line, because the game ended about 2 minutes into the wait
(the player probably closed it; the log cannot tell). The 2026-10-18 fix measured the silence only up to the
watchdog line, so with no watchdog it measured nothing and fell back to "draining". The first cut of this fix then
chose its anchor by asking whether the log held any watchdog line at all. The watchdog fires once per loading
window, so the newest watchdog line can belong to an earlier load, or to a long scene load earlier in the same window, and
both shapes still read as draining (deep review, 2026-10-26).
- **Why missed:** the fix assumed every frozen load lasts until the 300 s watchdog, and that a watchdog line in the
  log belongs to the wait being judged. Neither holds.
- **Prevent:** a silence check needs a second anchor, and an anchor counts only when it was written at or after the
  last sample. `[MemSample]` runs on a timer thread, so its lines keep coming while the game thread is frozen (with
  the memory sampler on, its default). `_render_silence` uses the watchdog line when it is not older than the last
  sample, else the newest stamped line of any kind (`Timeline.last_ts`), and the report names the anchor.
- **Source:** player log `taom_debug_2026-10-25_17-36-25.log` (TAOM `84f0459bc`, #1025); fix in
  `tools/triage_battle_load.py`; tests in `RenderWaitSilenceTests`; RCA
  `docs/reviews/rca-triage-render-silence-2026-10-26.md`.

### A feature that reads another feature's computed state gates on that feature's toggle, not on its state machine (#822, 2026-10-18)
Watchful Holds reads the Realm Borders provinces through `RealmTerritoryService.State == Ready`. Realm Borders builds
them only while it is on, but never clears them when it is switched off (`RealmBorderService.OnMapFrame` returns early
and only the console rebuild calls `Invalidate`). So after the borders had drawn once, switching them off left the
provinces Ready and the gate on, against the doc's "Realm Borders off, distance only".
- **Why missed:** the state machine looked like the on or off answer; the owner's disable path was not read.
- **Prevent:** when a feature consumes state another feature computes, read the owner's disable path, and gate on the
  owner's settings flag as well as on the state.
- **Source:** `docs/reviews/rca-watchful-holds-2026-10-18.md` finding 2.

### A time-bounded cache of an engine object still pins the campaign

`PartyIntelAdapter`, a process singleton, cached the main party's `IFaction` for half a second of real
time. The reasoning "a stale value self-heals within 0.5 s, and a load takes longer" was right about
STALENESS and silent about RETENTION: nothing refreshes the cache until the next campaign's first
nameplate read (or never, with the feature toggled off), so the finished campaign's kingdom and
everything it lists stayed reachable through the main menu and the next load. The cache also saved
nothing measurable, since `MapFaction` is two property reads. This is the same class as the
marriage pool cache above ("what does it keep alive until it does?"), reached through a TTL instead of
a reset.
- **Why missed:** the existing lesson is phrased for a field that guards campaign identity; a cache
  with an expiry looked self-cleaning. The plan said "plain data" for the service and nothing for the
  adapter.
- **Prevent:** a TTL bounds staleness, not retention. A singleton (adapter, service, static) caches
  values (ids, numbers, strings), never TaleWorlds reference types, and a test pins it: reflect over
  the instance fields and fail on any reference type from a TaleWorlds assembly
  (`PartyIntelAdapterTests`).
- **Source:** `docs/reviews/rca-hidden-hosts-2026-10-19.md` finding 4.
### A one-time save migration and the rule it prepares share one gate (#862, 2026-10-19)
Personal Relations seeded old saves once from clan leaders, while the per-lord rule had its own switch. Turned on
mid-session, personal writes landed before the seed and defeated its "exactly 0" test; a new game set the "seeded" flag
on day 0, so a save played with the feature off was never seeded later; the seeded copy then counted twice at the next
clan succession.
- **Why missed:** the migration and the rule were designed and gated separately.
- **Prevent:** engage the rule only after the migration has run on this save, re-arm the migration whenever the feature
  is seen off, and trace the migrated values through every later engine writer of the same store.
- **Source:** `docs/reviews/rca-personal-relations-2026-10-19.md` findings 2 and 4.

### A code-registered object id that a save references is a save contract

A building TAOM registers in code (`RegisterPresumedObject(new BuildingType(id))`) is saved with each town
by id, though no `SaveableTypeDefiner` is involved. On load, an id TAOM no longer initializes stays not
ready, and `Town.AfterLoad` removes the building and clears the town's whole build queue, vanilla projects
included, with only an engine `Debug.Print` as a trace. Parking the registering module has the same effect.
- **Why missed:** with no definer and no `SyncData`, nothing about the ids looked like save data, so they
  were not pinned and the module's `OwnsSaveData` reason was not written down.
- **Prevent:** pin every shipped code-registered id in a test that lists them literally (add new ids, never
  rename or remove one), warn on the definition and on the module's `OwnsSaveData`, and never park such a
  module.
- **Source:** `docs/reviews/rca-postern-gate-2026-10-18.md` finding 6.
- **Widened (Namegiving, 2026-10-20):** text TAOM hands to an engine field that saves it is the same contract.
  `PartyBase.SetCustomName` saves the raw `{=taom_namegiving_lore_*}` template, so the key prefix and every key
  stay forever, and the module that resolves them is never parked. Ask of every engine write: does a save keep
  this value, and what reads it after TAOM changes? Source: `docs/reviews/rca-namegiving-2026-10-20.md`
  finding 5.
### An in-memory map added to a singleton service needs its session reset in the same change (#861, 2026-10-19)
A late fix gave the Bonds of Battle hand-over service a per-lord daily map. The service is a process-lifetime
singleton, so a save reload on the same day kept the abandoned timeline's counts, and a new campaign inherited them;
the code comment claimed "a load starts it empty". This repeats the session-reset rule in `csharp-architecture.md`.
- **Why missed:** the map was added as a small follow-up, and the reset rule was checked only when the service was
  first written.
- **Prevent:** any new field that holds per-campaign state in a singleton gets `ResetForNewSession()` called from a
  behavior built per campaign (its constructor), plus a session-reset test, in the same change.
- **Source:** `docs/reviews/rca-bonds-of-battle-decisions-2026-10-19.md` finding 2.
### A comment or doc that says a test pins something names the test and the assertion (Oaths of Service, 2026-10-19)
The campaign behavior's comment and the feature doc said a wiring test pinned the per-campaign ledger reset.
The test pinned only that the module builds the behavior with `new`; deleting the reset kept every test green.
- **Why missed:** the wiring test was copied from a sibling that pins the reset in a separate test, and the
  claim was written from the copied test's name.
- **Prevent:** before writing "pinned by X", delete the line in a scratch copy and run X. Pin a constructor
  reset with a source test on the constructor body and a container test that sets state, creates the behavior,
  and asserts the state is gone.
- **Source:** [rca-oaths-of-service-2026-10-19.md](../rca-oaths-of-service-2026-10-19.md) finding 5.
### A MissionView added in OnMissionBehaviorInitialize never ticks (#970, 2026-10-22)
`MissionScreen.OnMissionAfterStarting` registers views once (`MissionScreen.cs:4054-4065`), before `Mission.AfterStart`
runs the submodules' `OnMissionBehaviorInitialize` (`Mission.cs:3822-3825`). A view added there gets
`OnMissionScreenInitialize` with a null `MissionScreen` and no tick, activate or finalize, so the battle action bar
never ran, and a second rage-mode controller leaked its handlers.
- **Why missed:** the add worked, the MissionDiag dump listed the view, and no log line existed for the view's own tick.
- **Prevent:** every TAOM MissionView is a `[DefaultView]` in TAOM.Client, which the engine builds before the
  registration; `MissionViewRegistrationGateTests` fails any other. Give a new view a log line that proves its screen is set.
- **Source:** issue #970.
### Mission.Mode is Deployment at screen init in a field battle (#970, 2026-10-22)
`DeploymentHandler.AfterStart` saves the mode and sets `Deployment` (`DeploymentHandler.cs:40-41`); `Battle` returns only
when the handler is removed. A gate on `Mission.Mode == Battle` at `OnMissionScreenInitialize` is therefore false in field
battles with a deployment phase.
- **Why missed:** the gate read plausibly and the view never ran, so nothing exercised it.
- **Prevent:** decide "field battle" with `Mission.IsFieldBattle` (set in `MissionCombatantsLogic.EarlyStart`), and attach on
  the first screen tick whose mode is Battle (`BattleActionBarMissionView.ShouldAttach`).
- **Source:** issue #970.

### A config list with a non-empty default needs ObjectCreationHandling.Replace (#871, 2026-10-23)
Hold the Walls added `CapturedFortHold.Sides = ["Free"]` to `army_targeting.json`, whose provider deserialized with
Json.NET's defaults. `ObjectCreationHandling.Auto` reuses a non-null collection and appends the file's items, so
`["Evil"]` loaded as Free plus Evil and Free could never be removed; a dedup hid the duplicate, so the shipped-file
test passed.
- **Why missed:** every earlier list in that config defaulted to empty, where Auto and Replace agree.
- **Prevent:** deserialize every config with `ObjectCreationHandling.Replace` (the Watchful Holds and Field Commission
  providers already do), and test a non-default list value through the real provider, not a hand-built object.
- **Source:** `docs/reviews/rca-hold-the-walls-2026-10-23.md` finding 1.

### Name the lifetime of new state before choosing where it lives (#837, 2026-10-24)
Enlistment's service history was kept in a singleton store and deliberately survived the store's
`Clear()` so a discharge would keep it; `Clear()` was also the new-campaign reset, and the engine loads a
behavior's saved data only for a saved campaign that holds it. A new campaign, or a save without the data,
inherited the previous campaign's history, and fixed lord ids made the old entries match.
- **Why missed:** the design asked what survives a discharge, not what survives a new campaign, and one
  method answered both.
- **Prevent:** for any new state, write its lifetime in the summary (one battle, one term, one campaign,
  one process) and test the reset at the end of that lifetime through the real new-game and
  load-without-data paths, not only the save round trip.
- **Source:** `docs/reviews/rca-enlistment-past-service-2026-10-24.md` F1. A repeat of the #861 singleton-state
  lesson above.

### A close step that moves goods after payment never drops a stack and always commits (Provender-master remote selling, 2026-10-24)
After a trade screen has paid the player, one exception in the step that moves the sold goods into the town skipped the
rest of the goods and the party-screen commit; Escape on the party screen underneath then restored goods already paid for.
Move each stack on its own, run the commit in a `finally`, and treat a stack that cannot move as the payer's: handing paid goods back to the seller keeps the payment too, and a failure that repeats becomes a loop that sells the same goods again.
- **Why missed:** the step was one try block around gold, goods and commit, written for the happy path.
- **Prevent:** a step that runs after money has moved is written so that any one failure leaves goods with an owner.
- **Source:** `docs/reviews/rca-provender-sale-2026-10-24.md` row 1.

### The engine re-initializes dead characters from their template on load, so per-hero state must enumerate every hero character (`Hero.FindAll`), not the alive and dead lists (#1011, 2026-10-26)
`SandBoxManager.InitializeCharactersAfterLoad` resets `CharacterObject.Race` from the template for every non-original character, dead and disabled ones too. `RacePersistenceService` captured and restored races through a roster that read only `Hero.AllAliveHeroes`, so a dead hero's race was never saved and came back reverted after every load. The encyclopedia and family tree effect is derived from the source, not observed in game. Heroes who died before the fix keep the reverted race, because nothing was ever captured for them.
- **Why missed:** "all heroes" was read as `AllAliveHeroes`, and the service tests feed a fake roster, so nothing exercised the alive/dead split.
- **Prevent:** any per-hero state TAOM persists or restores across a load enumerates `Hero.FindAll` (it reaches dead heroes the engine removed from `DeadOrDisabledHeroes`), unless the state is meaningless once the hero is dead. Name the choice where the roster is read.
- **Source:** issue #1011.
### A quest's StringId keys its journal record, so a quest started again needs a new id (career quests, 2026-10-27)
`JournalLogsCampaignBehavior.OnQuestStarted` finds the last journal record whose `JournalLogEntry.IsRelatedTo` matches the quest's `StringId`, and reuses it. A career quest offered again after a cancel under the same `"taom_cq_" + def.Id` took over the cancelled quest's record: attributed to the former hero, marked unsuccessful, then flipped to success when the new quest completed. Each offer now gets `CareerQuestService.NewQuestStringId` (definition, owner, campaign milliseconds).
- **Why missed:** a ladder comment and an earlier entry in this file said "the engine keys only map markers by id", and that claim was trusted instead of the journal code.
- **Prevent:** before a quest can be started twice (a re-offer, a second owner, a retry), give each instance its own StringId; an engine claim copied into a comment or a lesson is checked against the decompile before it carries a design.
- **Source:** [rca-career-quest-owner-change-2026-10-27.md](../rca-career-quest-owner-change-2026-10-27.md) finding 2.

### Before reusing an engine object across a state change, list the saved fields it still carries and the steps that run before your guard (#1021, 2026-10-27)
Enlistment kept a defender's encounter inside the commander's town after a repulsed assault. The encounter still held that battle's result (`EnemyRetreated`), so on the next assault the siege continue check read it as a battle to continue and the soldier landed on `menu_siege_strategies` with no battle. A second gap had the same shape: the discharge guard sat after the step (`RestorePresence`, which clears `AttachedTo`) that already pulled a merged soldier out of his battle.
- **Why missed:** the plan checked that the object could be reused, not what it still held, and the guard was placed by reading the step list, not by asking which earlier step removes its condition.
- **Prevent:** before reusing an engine object, list its saved fields and clear or verify each one; before placing a guard, list the steps that run ahead of it and check whether any of them removes the state the guard tests. Test with a merged soldier, not only an unmerged one.
- **Source:** #1021, `docs/reviews/rca-enlistment-encounter-exits-2026-10-26.md`.

### Before a migration for a renamed saved id, find out whether any save can hold it (Ered Luin careers, 2026-10-28)
Codex rated the career rename `shieldguard_of_belegost` -> `hewer_of_belegost` HIGH: a save with the old id would load with an empty career. The data-flow lens showed no save could hold it: the career was in no release tag, the only session on the deployed build chose it but logged no `SyncData`, and the newest save predated the build.
- **Why missed:** the code path was traced (correctly) without asking whether the input can exist.
- **Prevent:** for a renamed persisted id, check the release tags (`git tag --contains <commit>`), the debug log of each session on a deployed build (a `SyncData` line means a save), and the save folder's timestamps before writing a migration or an alias. A path no save can reach is a known limitation; the general unknown-id handling gets its own issue (#1046).
- **Source:** [rca-ered-luin-two-handed-career-2026-10-28.md](../rca-ered-luin-two-handed-career-2026-10-28.md) finding 1.

### A saved `{=KEY}` text is re-localized on load in every language but English (#1050, 2026-10-28)
A kingdom name lives in the save as `{=taom_arthedain_name}Kingdom of Arthedain`. After the name changed to "Arthedain", an old save still showed "Kingdom of Arthedain" in English, because English shows the inline text, while every translated language looked the key up and showed the new row.
- **Why missed:** "the game saves the name" was written down without reading how a saved `TextObject` resolves.
- **Prevent:** when you change the English of a saved text, state the old-save result per language: English keeps the saved inline text; the other languages follow the key (`MBTextManager.GetLocalizedText`, v1.5.6).
- **Source:** [rca-bare-kingdom-names-2026-10-28.md](../rca-bare-kingdom-names-2026-10-28.md) finding 1.

### Read the state the campaign saves; do not hand the same fact across missions in memory (#1054, 2026-10-29)
Staged Siege's lord's hall armed point E from an in-memory record the walls mission left behind, and the first hall
mission used it up. Vanilla saves the same fact: the settlement stays `InTheLordsHall` (`[SaveableProperty(142)]`,
Settlement.cs:490) through a retreat and a reload until `FinalizeSiegeEvent` resets it. A retreat and re-attack, a reload
or a restart gave a vanilla hall.
- **Why missed:** the design paired two missions through memory without asking which state the engine already saves.
- **Prevent:** when a feature follows campaign state across missions, read the saved state when it acts (here: the siege
  state, the settlement's walls scene, the switch). A static or in-memory record is only for diagnostics.
- **Source:** [rca-staged-siege-phase2-2026-10-29.md](../rca-staged-siege-phase2-2026-10-29.md) finding 1.

### A hero's getter hides a null field until a clone copies the raw value

`CharacterObject.Culture` returns `HeroObject.Culture` on a hero, so a null raw `BasicCharacterObject._culture` passes every read while the character stays a hero. `FillFrom` copies the raw field onto a child's new character, which is not a hero yet, and `StealthEquipments` then throws at `CharacterObject.cs:150` (bundle `3fbdc0c5`, `lord_MM15_6`). The bundle could not say how the raw value became null, because nothing logged it.
- **Why missed:** the stale-character sweep walks registered characters and tests four fields. It left `_culture` null on purpose, and it never looks at a hero's character through the base type.
- **Prevent:** to check a field a `new` member shadows, read it through `BasicCharacterObject`. When a crash leaves the origin of a bad state open, land the repair with a log line that states the facts, and say in the commit body that the origin is open.
- **Source:** [rca-offspring-parent-culture-2026-11-02.md](../rca-offspring-parent-culture-2026-11-02.md).

### A repair of a restored object follows that object to the end of the method it protects

A stack names the first null, not the only one. The first repair for bundle `3fbdc0c5` restored the culture, and on a hollow parent the birth then threw at `CharacterHelper.cs:48` on the body range, now after `AddHero`, so each daily tick left a half-built child in a saved list (found in review, never shipped). The same review showed that `IsRegistered` is saved: an object unregistered at one load stays out of the manager at every later load, while XML builds a new twin of its id, so "this log has no unregister line" does not clear a save.
- **Why missed:** the service's own comment and the feature doc's "Why the repair covers four fields, not one" record this shape from September. The author read them and still stopped at the field the stack named.
- **Prevent:** before calling a repair of a save-restored object done, read every member the protected method reads after the throw, with the object in its worst possible state. Copy from the registered twin with the engine's own method where one exists. A `[Check]` written before the protected work proves the repair ran, not that the work finished: report how the work ended with a second line from a void Finalizer, which also sees a throw.
- **Source:** [rca-offspring-parent-culture-2026-11-02.md](../rca-offspring-parent-culture-2026-11-02.md).

### An engine copy from a template overwrites every field another system restored

`InitializeHeroCharacterOnAfterLoad` is safe at load because `RacePersistenceService` runs after it and puts each saved race back. The same call during a birth runs after that restore, so it replaced a registered generated hero's race with the template's, and the next save captured the wrong one (Codex F1, #1076; a Claude data-flow lens had seen the edge and accepted it).
- **Why missed:** the engine's own copy looked safer than a hand copy, so nobody listed which copied fields TAOM owns.
- **Prevent:** before calling a load-time engine method at another time, list each field it writes and name who else writes that field, and in what order. Restore what the later writer owns.
- **Source:** [rca-offspring-parent-culture-2026-11-02.md](../rca-offspring-parent-culture-2026-11-02.md).

### List a state machine's whole lifecycle before you fix one of its orders

The warg rage stores a rider and a formation, and four things can end it. A follow-up named one order, a rider who leaves a living warg, and its fix passed. A review then found a dead hitter that stopped the tree, a second rage that stored null, a rage with no enemy near that never closed, and a new rider who took the wrong formation. The re-review found that the fix for the last one was also wrong.
- **Why missed:** the brief was the line, and the line named one order. Two game logs already held the tree exception, and nobody read them, because check 12 counted those rages as restored.
- **Prevent:** before the first edit on a stored-state fix, write down each state, each event that can arrive in it and who owns the record. A record with one owner ends when its owner changes. Read the logs of the runs you have, not only the verdict line.
- **Source:** [rca-follow-ups-2026-11-04.md](../rca-follow-ups-2026-11-04.md) findings 1 to 4.
### A guard on one caller leaves the other routes: put it on the write that does the harm

The Seat of Seeing shuts vanilla's main agent controller while the player's view is off the hero, and the warg rage's `SwitchMainAgentController(false)` turns that controller back on. The first fix guarded the caller the review had named, a calm warg's death, with a flag that says a swap in ran. The re-review then found two more routes to the same harm: a rage that starts and ends between two screen ticks (fast time runs several mission ticks in one frame, so the Seat never sees it), and a rider who fell in a rage, took the Seat and then lost the warg. The flag also dropped a `Disable()` outside the Seat that nobody had asked to change. One test at the write, `if (!SeatPresence.IsSeated) baseController.Enable()`, closed all three and restored the old behaviour everywhere else.
- **Why missed:** the fix answered the finding's example. Nobody restated the harm as "vanilla's controller turns on while the Seat holds it" and listed what reaches that write.
- **Prevent:** before fixing a state bug, write the harm as one sentence about a write, then list every route to that write. Guard the write. A guard on a caller needs a stated reason why no other route exists.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), rows 1 and 28.

### A static a patch reads clears on both teardown paths, and a finished session is terminal

`SeatPresence` is a static that two Harmony patches read. It cleared only from `OnMissionScreenFinalize`, and `MissionState.OnFinalize` removes the behaviours with no `EndMission`, so the patches could stay live into the next mission. This repeats "A per-mission summary is written on every teardown path" with a higher cost: a patch that acts in the wrong mission, not a lost log line. The first fix left a second hole. `RemoveMissionBehavior` does not take a view out of the screen's collection (only `UnregisterView` does, `MissionScreen.cs:3688`), so a finished session still in its field could enter again on a key press.
- **Why missed:** the contract named one hook, and the builder followed the contract. The teardown fix asked which hooks run, not what can still call in afterwards.
- **Prevent:** a view's cleanup runs from both hooks through one method that also drops the session field and removes its event handlers. Later stages clear their own state in one private session method, so a fault and both paths share it. The standing line is in `.claude/rules/harmony-patches.md`.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), rows 3 and 29.

### A fix that drops an input from a pass also drops it from what the pass stored

A Marshal's Word fix made a march leave out a company with no units. `Spread` still walked the company list from the march's start and used the company's last stored estimate, so a company wiped out mid march could write a false FAIL. Two second-wave lenses found it on their first reading of the fix. The fix for that made the last pass's legs the membership and left the proof's baseline on the first pass, and the fix for that compared two counts, which missed a company that left and came back. The march now compares each pass's companies with the pass before and writes no verdict if they changed.
- **Why missed:** the fix was small and its finding was clear, so its tests covered what it asked for: the march ends. They did not read the later consumer. The S1 and harness reviews recorded the same "a fix read less closely than new code" pattern.
- **Prevent:** when a fix removes an input from a loop, grep every field that loop writes, and read each reader of those fields. Test the reader with a value that the removed input left behind. Prefer one membership source over a second list that must stay in step with it.
- **Source:** [rca-marshals-word-m1-m2-2026-11-04.md](../rca-marshals-word-m1-m2-2026-11-04.md), rows 20, 33 and 45.

### A cleanup keeps its debt until the effect is true (Seat of Seeing and Marshal's Word, 2026-11-04)

`EndFight` cleared its flag before the hand-back so that a throw could not repeat, and the write that mattered came last, so a throw left the hero on the AI with nothing owed. Marshal's fault path called the drop written for the mission's end, so the callback flags stayed on every soldier while the mission went on.

- **Why missed:** the normal path passed in the game, and the tests asserted flags, not the effect. Each teardown was written for one exit and reused for another.
- **Prevent:** the write that matters runs in a `finally`. A bounded debt stays until the effect reads true, and the test asserts the effect with a fake that throws before its write. List each exit of a session (leave, fault in each tick, finish) and say what each owes the engine while the mission lives.
- **Source:** [rca-seat-of-seeing-s4-s5-2026-11-04.md](../rca-seat-of-seeing-s4-s5-2026-11-04.md) row 1, [rca-marshals-word-m3-m4-2026-11-04.md](../rca-marshals-word-m3-m4-2026-11-04.md) row 6.

### A new way to end a match lists every hook still installed through the end window (Fords of War, 2026-11-05)

The time limit ended matches through the same phase as a fallen keep, but the tower hit hook stays installed for the 25 second result window, and `AdjustTowerDamage` never checked the phase while three sibling callbacks did. A keep could fall under "time ran out", and the run tools then called a time win a keep win.

- **Why missed:** the new end reused the old end's plumbing, and nobody listed what runs after it.
- **Prevent:** when adding an end path, list the hooks and timers that outlive the end, gate each on the end phase, and record the end's kind in the run evidence.
- **Source:** [rca-fords-of-war-2026-11-05.md](../rca-fords-of-war-2026-11-05.md).

### A stored copy of a value is not always a field of its type: find the lists that group by it, and every reader between two refreshes (War Pledge, 2026-11-10)

Momentum keeps each side's kingdoms in a list. The list is a copy of the kingdoms' sides, and only the enrollment sweep refreshes it: at session launch and on the daily tick. War Pledge let a side change inside a day. The handler for a destroyed kingdom removed that kingdom and checked victory with no sweep, so a side whose last enrolled kingdom fell could lose the war while a realm that had pledged to it that day was alive. This repeats "When a change lets a fixed attribute vary, sweep every reader that groups by it" (`data-content-cultures.md`) one layer down: the reader was found, its second entry point was not.

- **Why missed:** the search for stored sides was a grep for fields of type `FactionSide`, and it found one. The data-flow trace then judged momentum by its sweep ("reads the side again on each use") and did not list the other code that reads the enrolled lists. Two Codex passes asked how the meter moves after a join, not who counts the lists.
- **Prevent:** when a value starts to vary, search for its copies by meaning: a list, set or dictionary that groups or keys by it, in any type. For each copy, write down every refresh point and every reader. A reader whose decision cannot be taken back (a victory, a peace) must run after a refresh in the same call. For every other reader, state what the delay costs and whether a later refresh makes it good: here the four event handlers still score nothing for a realm between its pledge and the next sweep, and the feature doc says so.
- **Source:** [rca-war-pledge-2026-11-10.md](../rca-war-pledge-2026-11-10.md), finding 14.

### A step that creates state picks its co-op predicate from the truth table, not from its neighbour (Diplomacy, 2026-11-12)

A first-time co-op joiner builds a local campaign for character creation, so every new-game listener runs on the client too. The fix for the initial alliances copied `ShouldDeferToHost` from the load-time repair in the same class. That predicate is true on every peer when TAOM cannot probe the co-op mod, solo included, which is safe for a repair or a veto but loses state for a step that creates it: a new campaign there has no host save to carry the alliances.

- **Why missed:** the gate was copied from a neighbour with a different job (repair on load, not creation).
- **Prevent:** for each new co-op gate, read the `CoopSessionPolicy` truth table for the case in hand. Yield (`ShouldDeferToHost`) for a decision the host makes; skip creation only on a known client (`IsCoopClient`). Add a test for the unprobeable-mod row.
- **Source:** [rca-coop-client-initial-alliances-2026-11-12.md](../rca-coop-client-initial-alliances-2026-11-12.md), finding 1.

### A saved member must be a type the save system names: persist a `List<T>` and rebuild the set (yotthani, RingSystem and SupplyLines, unmeasured)
yotthani's RingSystem specification and the SupplyLines design say the save system "has no `HashSet` member type and silently corrupts the load" and that a runtime `HashSet` view should be rebuilt from a saved `List<T>` (`HoN/RingSystem/Docs/RING_SYSTEM_SPECIFICATION.md@c45d8374:326`, `HoN/docs/superpowers/specs/2026-05-30-supply-lines-and-field-camp-design.md@c45d8374:145-146`). Neither cites a test or a measurement. On v1.5.7 `HashSet<T>` is neither a `ContainerType` nor matched by `TypeExtensions.IsContainer` or ButterLib's prefix [TAOM-verified, v1.5.7 ilspy]. What a `HashSet<T>` field does at load is not demonstrated. TAOM has no saved `HashSet`; the enum, the matches, the scans and the one in-memory set are in [save-system.md](../../reference/engine/save-system.md).
- **Why missed:** not a TAOM miss; the rule was written down upstream without a test, and TAOM's saves had never needed it.
- **Prevent:** a new `[SaveableField]` or `SyncData` target is a type in the engine's container list. Persist a `List<T>` and rebuild any set at load. A claim that a type "corrupts the save" stays "yotthani, unmeasured" until a round trip is run.
- **Source:** yotthani, the two files above; [save-system.md](../../reference/engine/save-system.md).

### A tool that loads a save outside the game must run the load callbacks, or every `TextObject` hashes to 0 (yotthani, game 1.5.3)
yotthani's offline save bench (`HoN/SaveBench`) loaded a save without the game's callbacks and found `CollectObjects` at 3.5 s instead of 0.2 s for 151,902 objects; the cause given is that `TextObject.GetHashCode` returns `_internalId`, which only the load callback assigns (`docs/engine/perf.md@ea7a7bfb:997-1002`, measured on yotthani's PC, which the note does not name). The same note says two saves of one state are not byte-identical, because string ids depend on which worker reaches `AddOrGetStringId` first, so a patch is compared in sequential mode or after a load. TAOM read the hash mechanism on v1.5.7 (`TextObject.cs:64-76, 164-168, 264-267`; the timings are yotthani's and not re-checked).
- **Why missed:** the symptom is a slow `CollectObjects` with no error, and the cause sits in a callback the offline load skipped.
- **Prevent:** any TAOM save bench or byte-compare gate that loads outside the game runs `loadResult.InitializeObjects()` first and compares after a load or in sequential mode, never byte for byte. Check who else patches `TypeExtensions.IsContainer` before timing a save-path change.
- **Source:** yotthani, MithrilForge `docs/engine/perf.md`@ea7a7bfb lines 997-1002; [save-system.md](../../reference/engine/save-system.md).

### A save compatibility claim names every part of the identity, and is proven at the reader (#1186, 2026-11-13)
A comment on TAOM's formation preset definer said the base id "matches the original developer's mod, so existing saves import". A new test message, an issue and a doc row repeated it. No import exists: TAOM reads the key `"TAOM_FormationPresets"` and the original mod wrote `"FormationPresets"`. The next comparison found that the one pair that does meet, EquipPresets, saves two properties of `HoNPresetItemReference` under swapped ids (#1194).
- **Why missed:** the sentence names two true facts, the base id and the class id, and each later reader checked those two. Saved data of two builds or two mods meets only when the behaviour's `StringId` (the type name by default), the SyncData key, the type id (base id plus class id), each field or property id and each member's type all match. Nobody opened the reader of the data.
- **Prevent:** before writing "imports", "compatible" or "migrates" about saved data, read both ends: the writer's key and saved members, and the reader's. State which parts match, one by one, and what was not compared. A matching number is not an import. The rule line for tests is in `.claude/rules/tests.md`.
- **Source:** [rca-external-mod-contract-tests-2026-11-13.md](../rca-external-mod-contract-tests-2026-11-13.md) findings 1 and 7; [external-mod-couplings.md](../../reference/external-mod-couplings.md) "What each value protects".

### A startup guard in TAOM.Dependencies skips the Modding Kit like its siblings (#1340, 2026-11-16)
The game version guard in `GameVersionNotice.Run` checked the dedicated server and test mode, then turned TAOM's code off on a version mismatch. TAOM.Dependencies also loads in the Modding Kit (`Win64_Shipping_wEditor`), whose engine can lag the client's, so the guard would have disabled TAOM inside the Kit. `IncompatibleModDetector.RunEarlyPhase` already skips the Kit through `IsEditorBin`.

**Why missed:** the code followed the engine's own box rules and a test that runs with the game installed; the neighbouring startup code in the same assembly was not compared.

**Prevent:** a new startup guard or marker in `Dependencies/` reads `IncompatibleModDetector.RunEarlyPhase` first and takes the same early return on `IsEditorBin`, with a log line. A test that reads a method body from a referenced engine assembly carries `RequiresGameIL` and `BindingVerification`.

**Source:** [rca-game-version-warning-2026-11-16.md](../rca-game-version-warning-2026-11-16.md) findings 1 and 2.

### A skip path that leaves data without code needs a way out (wrong game version warning, PR #1340, 2026-11-16)
The version guard turned TAOM's code off but the engine had already registered TAOM's XML, and the game's save check compares only module ids and versions. A TAOM save would load with no warning and no TAOM code. The popup said "close the game", and its Ok button only closed the popup.
- **Why missed:** the text described the right action, so the state looked handled; nobody asked what the save check sees in that state.
- **Prevent:** when a guard leaves a half-loaded session, make its only action the safe one (quit), and name the checks that would otherwise pass in that state.
- **Source:** [rca-pr1340-game-version-warning-2026-11-16.md](../rca-pr1340-game-version-warning-2026-11-16.md), row 1.
### A step a co-op dedicated server needs cannot live only in the main-menu hook
TAOM.CoopCompat registered TAOM's fief election type with BannerlordCoop from `OnBeforeInitialModuleScreenSetAsRoot`. Coop compares the registered types when a player joins, so a server without the registration refuses every client that has it. Under the Coop host the dedicated server never reaches that hook with TAOM loaded: four logged TAOM server boots show no call, while two vanilla boots show one (`E:\CoopDS\*.out`; row 8 of `docs/research/taom-headless-server.md` already said so). The first-wave review caught it before commit; the registration now also runs at the first campaign start, once per process.
- **Why missed:** the hook was chosen because a client must register before it joins from the main menu, and the server's lifecycle was not checked against the same need. One review lens cited a vanilla boot as proof that the hook fires, which it does only without TAOM.
- **Prevent:** for anything every co-op peer must have done before a join (a registration, a type list, a handshake), name the hook it runs from on a client, a listen host and the dedicated server, and read a TAOM server boot log, not a vanilla one. `SubModuleShapeTests.SubModule_RegistersDecisionTypes_AtTheMainMenuAndAtTheFirstCampaignStart` pins both calls.
- **Source:** #1346.

### A latch that stops a queue's drain must also stop its producers
`MissionDiagnosticBehavior` stops census reads after one failed read (`_readingStopped`), and that skips `PendingAgentReads.Drain`, which is also the only drain of the queue of parked off-thread removals. `OnAgentCreated` checked the latch; the two new producers, `OnAgentRemoved` and `OnAgentDeleted`, did not, so every off-thread drop parked a closure and an `Agent` reference that nothing would run until mission end.
- **Why missed:** the plan saw the pile-up, judged it bounded and accepted it; the latch was checked against the producer that existed before the deferral queue, not against the queue the change added behind the same drain.
- **Prevent:** when a change adds a queue, a buffer or a deferral whose drain sits behind a stop latch (a fault latch, a toggle, a window), list every path that enqueues into it and gate each on the same latch, or move the drain outside the latch. A test trips the latch, calls each producer, and asserts nothing was queued (`MissionDiagnosticOffThreadTests.AfterAReadFault_AnOffThreadDrop_IsNotParked` counts `MissionThreadGuard.OffThreadCalls`). Mirror of "Diagnostics latches: state transitions unconditional, closers enumerated per opener path" above, which enumerates closers per opener.
- **Source:** [rca-agent-removed-off-thread-guards-2026-11-18.md](../rca-agent-removed-off-thread-guards-2026-11-18.md), row F1; #607.
- **Repeat (#1690, 2026-12-02):** the gate was a mission mode test. `OnScoreHit` posts in `Stealth` too; the drains of the poison and of the role effects ran only in `MissionMode.Battle`, and a hideout assault is fought in `Stealth` to its end (a sneak-in until its main camp fight, `HideoutAmbushMissionController.ChangeHideoutMissionModeToBattle`). A mode test belongs to the rule that needs it (no morale moves in deployment), so put a drain outside it, and ask of each callback that posts: in which modes does the engine raise it? [rca-role-effects-2026-12-02.md](../rca-role-effects-2026-12-02.md), row F1.
- **Repeat (#1680, 2026-12-04):** a queue filled by spawns, not hits. The range probe's queue was offered each longbowman built while the Troop Roles gate was live, in any mode, and drained only behind the `MissionMode.Battle` test, with its fault latch private to the runner. The author copied the chariot wheels' runner and read the trap row as one on hit queues. Ask of a new queue what fills it (a hit, a spawn, a timer) and in which modes, then drain it in `TeamBattleTicker.TickHits` and put its stand-down in the store. [rca-range-probe-2026-12-04.md](../rca-range-probe-2026-12-04.md), row F1.

### A save key is not a cost to avoid (#1665, 2026-11-29)

- **Problem:** the minimum war length before a momentum victory first derived the war's start from the configured Full War day and elapsed days, to add no save key and keep the behavior under its entry point line baseline. The shipped change (36d83cd3e) saves the start day with the war state, because a war switched on late or with a lowered phase day must still last the full length.
- **Root cause:** the decision weighed a new save key and the line count gate as costs, and the persisted fact as optional.
- **Prevent:** decide first what the feature must remember across a save and load; then fit the code to the gates. Move a read into an adapter to keep an entry point small, never the saved state out of the design. The maintainer, 2026-12-01: saving is a critical part of the game.
- **Source:** decision review of 2026-12-01, record d-20261129235304-8a32.

### An engine "save as" also moves the player's active save slot (2026-12-03)

**What happened:** the save probe (#1713) wrote its files with the engine's "save as". That call also makes the new file the active slot, so the player's next "Save" went into the probe's file, and the probe's own clean-up deleted it.

**Why missed:** the review of the call stopped at the file that it writes. The tool's rule for "my own file" was a name that starts with `taom_probe`.

**Prevent:** Before a tool calls the engine on the player's state, list every field that the call sets and put back each one that stays after the tool. A tool deletes or writes over only files with a mark that it wrote itself.

**Source:** [rca-save-probe-slot-2026-12-03.md](../rca-save-probe-slot-2026-12-03.md), #1713.

### A walk over live unit lists runs in the mission tick, with its own catch (range arcs, 2026-11-30)
`MarshalRangeArcs` counted each selected company's soldiers with `Formation.ApplyActionOnEachUnit` from `OnScreenTick`. The engine's agent tick runs beside the screen tick and adds and removes units, so the walk could throw, and an exception from the screen tick reaches the session fault latch and turns Marshal's Word off for the battle. The Space view had been moved off the screen tick for the same reason (8732b8a1f1); the arcs were left behind.
- **Why missed:** the fix for the Space view was scoped to that view; nobody listed the other screen-tick readers of formation units.
- **Prevent:** after moving one read out of the screen tick, grep every adapter call the screen tick reaches for a walk over units (`ApplyActionOnEachUnit`, `Units`, `GetUnitsWithoutDetachedOnes`) and move each the same way: the screen tick says what is wanted, the mission tick reads, and a failed read is swallowed with `IOutcomeLog.Swallowed` instead of faulting. `MarshalRangeArcsTests.Refresh_NeverWalksTheSoldiers_ThatIsTheMissionTicksJob` and `MarshalSessionRangeTests.AThrowingCensus_DoesNotSwitchTheFeatureOff` pin it.
- **Source:** Marshal's Word review, item E1, 2026-11-30.

### A latch that turns a feature off must also clear the state the feature published (Hold the line, 2026-11-30)
After `MarshalWordComponent` latched its callback off, the fire driver treated every held company as not held for its sweep, but left the Hold the line bit set. The panel still showed the line as on, and the thrower stand (`MarshalThrowerAdapter` reads `MarshalFireTable.HoldOf`) stayed off for that company, though no soldier was held any more.
- **Why missed:** the wiring test pinned the expression that skipped the held company, which proved the soldiers were given back and said nothing about the table the other readers consult.
- **Prevent:** when a latch makes the owner ignore a piece of published state, list its other readers and clear the state once at the latch; test the state, not the expression. `MarshalHoldLinePassTests.Pass_ACallbackThatFaulted_ClearsEveryHoldBit_SoThePanelAndTheThrowerStandAreFreeAgain` does.
- **Source:** Marshal's Word review, item 3-12, 2026-11-30.

### A callback reads a mission static once, into a local, and skips when it is null (Marshal's Word, 2026-11-30)
`MarshalWordComponent.OnAIInputSet` read `Mission.Current.CurrentTime` inside the one try whose catch latches the soldiers' hold off for the process, and `MarshalCombatReader.OnShot` read `Mission.Current` twice (the second time with `!`). A native callback still in flight when the mission goes away would meet null: in the component that kills the hold for every later battle, in the shot reader it is a throw on a native-called path.
- **Why missed:** the normal end of a mission leaves no callback in flight (the view is removed before `Mission.Current` is cleared), so no log showed it; the abnormal end was judged theory.
- **Prevent:** in a callback the engine calls, read each static once into a local, test the local, and return on null before the latching try can see it. Source pins: `TheComponent_ACallbackWithNoMissionOrAnotherOne_ReturnsBeforeAnyRead_SoItNeverLatchesTheProcessOff`, `TheShotReader_ReadsMissionCurrentOnce_SoAShotAtTheEndOfAMissionCannotMeetNull`.
- **Source:** Marshal's Word review, items 3-11 and 3-1, 2026-11-30.
