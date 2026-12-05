# Lessons — Adapters & TaleWorlds API

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new Adapters & TaleWorlds API lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### Archers under `SetTargetZ` (NoPhysics mode) loosed no arrow; and only a shot count proves shooting
The first fix for #1482 copied the whole hold of vanilla `ClimbingMachine` onto the crew seats, `SetTargetZ` included, and reached trunk. Every archer stayed on its seat and none shot. `Agent.MovementMode` read `NoPhysics` on those archers, the mode of a man on a climbing net. Over three minutes on one mumakil, two such seats loosed 0 arrows, while three seats with the same attachment and position lock and no `SetTargetZ` read `Land` and loosed 43 to 47 each, held just as well. The engine code that stops the shot is not read. The battle that chose the first fix had shown the same thing and it was misread: the status line's restart counter rose about once a second on the locked seats with a highest progress of 1.00, and that was taken as archers that reload and shoot. The counter rises for an aborted draw too, and the highest progress was a lifetime maximum. The hits in that day's first log, mapped to seats by agent index, said the opposite: the three unlocked nests made 17 of the crews' 21 hits and the three locked seats none. The howdah's origin had carried a shot counter since September, with a comment that says why progress cannot tell a shot from a re-nock; the mumakil's clone never got it.
- **Why missed:** the proxy had a doc sentence behind it ("with max 1.00 a high count is a busy archer"), the mumakil line had no shot count to contradict it, and the measuring battle was built to answer "which hold keeps the archer on its seat", so nobody looked at the bow. Both review lenses checked the calls against vanilla, and vanilla's user of those calls never fights.
- **Prevent:** when a feature's purpose is an outcome (arrows loosed), the measuring build counts that outcome from the engine's own callback (`OnAgentShootMissile`) for each unit under test, and the pass rule names it. Copying a vanilla call pattern copies its side effects: read the state each call leaves (`Agent.MovementMode`, `MovementLockedState`) and ask whether vanilla's user ever does what yours must. A clone of a diagnostics feature takes every counter of the original. Gates: `HowdahSeatReleaseTests.NoSeat_PutsItsArcherInTheNoPhysicsMovementMode`; checks `taom.crew-seats.mumakil-shot` and `howdah-shot`.
- **Source:** `/investigate` of #1482, game logs `taom_debug_2026-11-19_17-06-11.log` and `taom_debug_2026-11-19_17-21-29.log`; [RCA](../rca-crew-hold-no-shots-2026-11-19.md)

### An agent standing on a moving entity needs the position lock AND the attachment; each alone fails
The mumakil's crew were held by a teleport past 0.74 m plus a scripted position at the seat. Battles at 1x on 2026-11-19, with a different hold on each seat of one beast, measured every alternative. The archers walk off their seats by themselves, beast standing or moving, so the teleports came about 12 times per seat per 5 seconds and nobody on the main deck shot. `Agent.SetForceAttachedEntity` alone set the parent entity and the archer still walked. `Agent.SetTargetPosition` every tick (the lock) held an archer within 0.03 m on a standing beast, but at 3 to 5 m/s it lagged up to 3 m behind its seat. The lock and the attachment together held within 0.12 m at up to 5 m/s with no teleport, and each archer loosed 43 to 47 arrows in three minutes. Vanilla `ClimbingMachine` attaches its user with the same call (`OnUseAction`), and drives it each tick with a frame lock, `SetTargetZ` and gravity exclusion. The crew seats take the attachment and a position lock only (the lesson above). Both calls were in the engine the whole time.
- **Why missed:** the September search was for `NavMeshPrefabName`. It finds `SiegeTower` and `MissionShip`, which move no agent, and the conclusion was that the navmesh does the carrying. `ClimbingMachine` keeps an agent attached to a moving object and drives it with a target lock every tick, which is the crew's case, and a search for a navmesh prefab cannot find it.
- **Prevent:** to hold an agent on a moving entity, attach it (`SetForceAttachedEntity(entity root)`) and lock its position (`SetTargetPosition` each tick); never place it by teleport, which is a full native movement reset. Clear both states on release, for a dead agent too (the lesson below). When a hold is in doubt, give each seat of one beast a different hold in one battle: the seats share the beast's speed and targets, so one battle compares them.
- **Source:** #1482, game logs of 2026-11-19 (`08-53-01`, `09-40-59`, `17-21-29`); `docs/features/mumakil.md` "How the crew are held"

### A seat that holds its agent with AddMovingAgent alone must undo its own native per-agent state at death
TAOM's crew seats register an archer with `AddMovingAgent` and never route it through `Agent.UseGameObject`, so the seat is not the agent's used object. Vanilla clears per-agent state at death from `Agent.OnRemove`, which calls `StopUsingGameObjectMT` only `if (... IsUsingGameObject ...)`; that reaches `ResetGravityExclusionAndEntityAttachmentOnStopUsageComponent.OnUseStopped` (`SetExcludedFromGravity(false, false)`, `SetForceAttachedEntity(WeakGameEntity.Invalid)`) and `StandingPoint.OnUseStopped` (`ClearTargetFrame()`). None of it runs for a TAOM seat. The #1482 measuring build set a force-attached entity and a position target on seated archers and released them only inside `agent.IsActive() && IsCurrentOccupant(agent)`, so a killed archer kept a raw entity pointer (native `set_force_attached_entity` stores it at movement+0x270 with no reference count) and a position lock. What a corpse or a reused slot does with that state was not read.
- **Why missed:** the release path was written against the rule "never touch an inactive handle", which protects a recycled slot. A dead agent that still owns its slot is a third case, and vanilla does touch it.
- **Prevent:** when a seat sets native state on an agent (an attach, a target frame, gravity exclusion), list the vanilla call that clears it and the hook it runs from, then check that hook fires for an agent the seat holds. If it does not, undo the state under `AgentSlotIdentity.IsCurrentOccupant` alone, and keep position writes under `IsActive()` as well.
- **Source:** `/deep-review` of #1482, Lens 2 D1 and Lens 5 trace 2, 2026-11-19

### Totals and single samples cannot attribute a cause: log whether the event fell inside the action, and a range over the period
Two wrong conclusions about the mumakil's crew stood for two months, both read from a 5 second status line. "340 teleports against 27 restarts, so the teleport is not what kills the draw" compared totals: if any teleport inside a 1.1 second reload aborts it, two or three teleports a second give exactly one restart per reload, whatever the totals. "Measured at 6.48 m/s the drift was 0.34 m, so the attached navmesh carries the archer with the deck" was one sample of a distance that the seat resets every time it passes 0.74 m. The 2026-11-18 logs (4x speed) show seven of eight archers teleported 9 to 16 times per 5 seconds while the beast moved.
- **Why missed:** the status line was built to tell a stuck archer from a busy one, and it did. Its numbers were then used for a question it could not answer, and a comment recorded the answer as measured.
- **Prevent:** to tie an event to an outcome, count the outcome twice: with the event since the previous outcome, and without (`HowdahSeatProbe.RestartsAfterRescue`). To describe a quantity that something resets, log its minimum and maximum over the period, measured at one fixed point in the frame. Record the game speed with any log a decision rests on.
- **Source:** #1482 analysis, 2026-11-19; `TaomMumakilStandingPoint` and `docs/features/mumakil.md` as they stood before it

### Agents on a moving elevated object need an attached NAVMESH; a teleport is not a substitute
`Agent.TeleportToPosition` is a bare native `SetPosition` with no ground snapping, so holding an agent on a moving platform by teleporting it every frame reads as though it must work, and at low height it does. At 3.2 m the war elephant's howdah has held archers for months this way. At 9 m the identical code holds nobody: the mumakil's crew were placed on their seats correct to the centimetre in x and y, lost all of the z, and 25,000 teleports in one battle did not lift one of them off the ground. Searching v1.5.3 for `NavMeshPrefabName` returns exactly two classes, `SiegeTower` and `MissionShip`, and NEITHER contains a single call that moves an agent: no `TeleportToPosition`, no `SetScriptedPosition`. Both import a navmesh prefab and attach its faces to their own entity (`ImportNavigationMeshPrefab` then `AttachNavigationMeshFaces`), so the walkable surface travels with the object and the agents simply stand on it. Face group 1 is the attached-but-unconnected group, which is the one that rides along; groups 2 and 3 are connected and would splice a deck 9 m up into the world navmesh.
- **Why missed:** the reference implementation worked, so its mechanism was treated as proven design rather than as a hack inside its envelope. Height was never a variable anyone was tracking, because at 3.2 m it had never mattered.
- **Prevent:** for any feature whose job is carrying agents on a moving object, the FIRST question is how the engine does it, and one grep answers it in a minute. Also note a navmesh is necessary but not sufficient: stripping the physics slabs while keeping the navmesh dropped every archer again. Navmesh makes a position VALID to stand at; a physics body is what an agent stands ON. A siege tower carries both.
- **Source:** docs/reviews/rca-mumakil-navmesh-2026-09-22.md findings 1 and 2 (#627)

### A crew frame's enemy is its own mount: check footing and sightline before blaming the animation
Two separate failure modes on the mumakil both present as "the archer is stuck in the reload animation", and neither is an animation problem. **Footing:** an archer whose 0.74 m body overhangs its navmesh island or its deck edge gets resolved onto whatever the engine can find and sits at a CONSTANT height above its seat, immovable; three archers held 0.57 and 1.04 m up through 7,619 teleports each. The tell is `dz` non-zero and unchanging to two decimals, which is not physics, it is something solid. **Sightline:** the most forward frame on each deck re-nocked forever while its deckmates, taking the same teleports, shot normally. Three occurrences in three battles, fixed each time by moving that frame back. The mount's own head is at their height directly ahead and its rider sits just under the sightline, and the ranged AI will not loose past a friendly.
- **Why missed:** both were reported as animation bugs and investigated as such. The engine gives no error for either; `withRange` stays positive and the draw runs to 0.85 and restarts, which looks like an animation loop rather than an aborted shot.
- **Prevent:** before touching animation, log per-seat `dz` and draw progress. Non-zero constant `dz` means footing, `max0.85` on a forward seat with working deckmates means sightline. Keep crew frames a body radius plus margin inside the deck, keep navmesh islands larger than a body (0.74 m), and keep them behind the mount's shoulders.
- **Source:** docs/reviews/rca-mumakil-navmesh-2026-09-22.md findings 4, 5 and 8 (#627)

### A prefab that positions AGENTS needs a gate per axis the capsule occupies, not just the one that bit you
The 0.74 m spacing rule (two 0.37 m body capsules) has been the only body-aware rule in TAOM's crew prefabs since the howdah, and it is purely horizontal. The mumakil's war tower added a second and third deck, and a main-deck frame ended up directly under the upper deck's floor with 1.79 m of world headroom against a human capsule whose top is 1.92 m (`body_capsule` radius 0.37, `pos1` z 1.55, `Native/ModuleData/monsters.xml`). `BodyFlags.Barrier` is in `CommonCollisionExcludeFlagsForMissile` but NOT in `...ForAgent` or `...ForCombat`, so an archer whose head is inside its own deck above is shoved by the engine every frame while its seat teleports it back: the same tens-of-m/s reading that stops every bow draw, with no error and no log line. The footprint the frame must clear is inflated by the capsule RADIUS, because a shoulder under a deck collides exactly as a head does.
- **Why missed:** the howdah has one deck, so no vertical rule existed to clone; the frames were chosen against the two rules that did exist (on the deck, clear of a wall) and every gate passed. The engine lens measured DOWNWARD clearance (deck underside to the beast's body capsule, which is where the elephant's known failure lives) and never looked upward from a frame.
- **Prevent:** for any prefab that places agents, at least one gate must model the agent's BODY rather than its origin, on every axis the body occupies. Containment is checked on the ORIGIN (the feet must be on the floor; a shoulder over a floor edge is not a collision); headroom is checked on the CAPSULE. Read the capsule numbers from `monsters.xml` rather than assuming a height. Note the two rules pull against each other: the first fix for this moved the frame into the spacing margin, so gate both plus the deadband that eats them (`MumakilPlatformTests`).
- **Source:** docs/reviews/rca-mumakil-platform-2026-09-20.md findings 2 and 3 (#627 phase 2)

### Mat3.ApplyScaleLocal MULTIPLIES a basis, so strip the basis before you scale an agent-derived frame
Placing an entity on a mount by copying `Agent.Frame` and calling `rotation.ApplyScaleLocal(agent.AgentScale)` is correct only if the incoming basis is unit length. `ApplyScaleLocal` is `s *= a; f *= a; u *= a` (`Mat3.cs:203`), i.e. relative; `Agent.Frame` is a native `MBAPI.IMBAgent.GetRotationFrame` (`Agent.cs:953`) and nothing managed establishes whether it already carries the agent's scale. The engine demonstrably DOES put agent scale into a related frame and strip it explicitly elsewhere (`GetUnitRotFrame(affectedAgent.AgentScale)`), so both answers are live. Call `Mat3.MakeUnit()` (or `Orthonormalize()`, which also squares the basis) first: a no-op if the basis is already unit, and the fix if it is not.
- **Why missed:** the reference implementation ran at `BodyLength=100`, so `AgentScale` was 1.0 and the two answers were identical for every shipped hour of it. The first 3.0x mount is the first place the difference is visible, and it would have put a crow's nest at 41 m instead of 13.8 with no log line.
- **Prevent:** never multiply a native-sourced basis by a scale. Strip it first, which costs one line and makes the code correct under either answer, and print the basis's `GetScaleVector()` once in a diagnostics line so one battle log settles the native question permanently. The same caution applies to every `Agent.Frame` consumer that is NOT scale-invariant; most TAOM ones normalize already.
- **Source:** docs/reviews/rca-mumakil-platform-2026-09-20.md finding 1 (#627 phase 2)

### Add a mission behavior to a freshly-opened mission via `OnMissionBehaviorInitialize`, never `Mission.Current.AddMissionBehavior` from a game manager's `OnLoadFinished`
A custom `MBGameManager`/`CustomGameManager.OnLoadFinished` override that opens a battle (`CustomBattleHelper.StartGame` / `MissionState.OpenNew`) does NOT leave `Mission.Current` pointing at the new battle mission when the override's own body continues — so `Mission.Current?.AddMissionBehavior(new MyBehavior())` on the next line **silently no-ops** (the `?.` swallows it) and the behavior never registers. It compiles, throws nothing, and is simply absent at runtime. The engine's dedicated hook `MBSubModuleBase.OnMissionBehaviorInitialize(Mission mission)` hands the mission in directly and is where TAOM adds all its working mission behaviors — add there, gated on whatever scopes it (e.g. a static `IsWalkInProgress`).
- **Why missed:** the first cut of the ShaderPrecompilation 1.4.7 guard (#336) added it from `TaomShaderGameManager.OnLoadFinished`; unit tests can't exercise mission registration, and a deep-review reviews the *corrected* code. Only the in-game `[MissionDiag]` behavior dump (guard absent from the [0]→[83] list) + the NRE still firing revealed it. Moving the add to `SubModule.OnMissionBehaviorInitialize` fixed registration immediately.
- **Prevent:** to add a behavior to a mission you just opened, use `OnMissionBehaviorInitialize`, not `Mission.Current.AddMissionBehavior` from the game-manager callback. If you must add post-open, log-and-assert the behavior is in `Mission.Current.MissionBehaviors` rather than trusting `?.`. When verifying in-game, grep the MissionDiag behavior dump for your class name — absence = it never registered.
- **Source:** docs/reviews/rca-shader-precompile-1.4.7-2026-07-11.md (in-game caught; #336)

### Resolve a campaign Kingdom/Clan/Hero by StringId via `Kingdom.All.FirstOrDefault`, NOT `MBObjectManager.GetObject<T>`
`Kingdom.All => Campaign.Current.Kingdoms` (the `CampaignObjectManager`), and every vanilla + TAOM site resolves a kingdom by id with `Kingdom.All.FirstOrDefault(k => k.StringId == id)`. `MBObjectManager.Instance.GetObject<Kingdom>(stringId)` does NOT reliably resolve campaign kingdoms (runtime-created ids via `CampaignObjectManager.FindNextUniqueStringId`, and the campaign object graph is not the raw MBObjectManager registry) — it returns null. A null kingdom then silently degrades: strength lookups return 0, banner/name lookups return blank.
- **Why missed:** a `/deep-review` efficiency finding flagged `Kingdom.All.FirstOrDefault` as an "O(n) linear scan" on a per-battle/daily path and I "optimized" it to `MBObjectManager.GetObject<Kingdom>` — an UNVERIFIED API swap (violating "Research First / Verify Before Reference"). It compiled, all unit tests passed (they mock `IKingdomStrengthAdapter`), and shipped two live-only regressions: the WotR momentum popup's Leaders/Allies banners were blank (kingdom → null) and the daily Relative-Strength award was stuck at 0/0 (every side strength → 0). The scan was never actually hot (~30 kingdoms, daily tick / per battle), so the optimization traded correctness for an imperceptible gain — exactly what `simplicity-criterion.md` rejects.
- **Prevent:** to resolve a campaign object by StringId use the `Xxx.All.FirstOrDefault(o => o.StringId == id)` idiom (Kingdom/Clan/Hero/Settlement) — reserve `MBObjectManager.GetObject<T>(id)` for XML-defined data objects (items, character templates, cultures), and VERIFY it against a decompile before swapping. An efficiency "optimization" that changes an API is a behavior change: verify the new API returns the same thing, or don't make it. A per-battle/daily scan over a small collection is not a hot path.
- **Source:** docs/reviews/rca-wotr-momentum-2026-07-03.md (banner/strength regression, in-game caught)

### Classify a computed getter's safety by reading its body — then BAN confirmed-throwing getters at the IL level
`PartyBase.get_Owner` is `_customOwner ?? (IsMobile ? MobileParty.Owner : Settlement.Owner)`, and `Settlement.Owner => OwnerClan.Leader` has no guard — it throws for any settlement that is neither Village/Town/Hideout (TAOM_Map's `retirement_retreat`). `party?.Owner` at 7 TAOM sites shipped as the deterministic v2.0.8.0 new-campaign CTD (crash 0b462fd8): the settlement daily tick feeds every `settlement.Party` into the healing model. Third shipping instance of the throwing-computed-getter class (#281 `party.Culture`; then the #281 fix itself put `party.Owner?.Culture` INTO the null-safe chokepoint it was building).
- **Why missed:** safety was classified by call-site syntax (`?.` present → "handled") and by analogy to siblings (`Hero.Culture` is a field, so `Owner` must be too) instead of by reading the getter body. The adapters.md rule existed but its example list (`party.Culture`, `MapFaction`) was treated as the complete danger set. A 6-dim deep-review + Codex CLEAN both accepted `party?.Owner`. Text grep for `party.Owner` also missed the 7th site (`attackerSide?.LeaderParty?.Owner` — different receiver name).
- **Prevent:** (1) The classifier is "decompile the member definition", never syntax or sibling analogy. (2) When a getter is confirmed throwing, add it to the assembly-wide IL ban test (`PartyOwnerGetterBanTests` pattern — raw IL walk of every method body in TAOM.dll, immune to receiver naming) instead of re-teaching reviewers per pass. Safe replacements: `MobileParty.Owner` (`=> _partyComponent?.PartyOwner`) via `CareerPassiveHero.ResolveId` for career passives; `MobileParty?.Owner?.Culture` inside `ResolvePartyCulture` for culture.
- **Source:** docs/reviews/rca-party-owner-getter-nre-2026-07-02.md (crash bundle 0b462fd8; regression commit 9034e5dc)
- **Recurred 2026-09-30 (#699, `docs/reviews/rca-siege-dismount-custom-battle-2026-09-30.md`; first shipped as #97, 2026-04-29, in `CareerPerkMissionBehavior`), on campaign statics:** `Hero.MainHero` is `CharacterObject.PlayerCharacter.HeroObject` and `MobileParty.MainParty` is `Campaign.Current.MainParty`; both throw where there is no campaign (a Custom Battle's player troop is a `BasicCharacterObject`). SiegeDismount's two adapters, ported before this rule, guarded with `Hero.MainHero?.` and `MobileParty.MainParty?.`. The code was dead until #606 moved its hook to `AfterStart` (committed under v2.0.29, first released in v2.0.30); from then every Custom Battle siege assault with the feature on in its default mode threw out of `Mission.AfterStart`, and it was swallowed without a crash report (`Patch37_CrashReport` is the suspect) while the engine re-ran the load every frame. An IL ban does not fit these getters, which are correct in every campaign-only caller. Instead: mission code that a Custom Battle can reach reads them guarded at each step (`(Game.Current?.PlayerTroop as CharacterObject)?.HeroObject`, `Campaign.Current?.MainParty`) or behind `Campaign.Current != null`, and a change that revives dead mission code gets one Custom Battle run. Regression tests: `TAOM.Tests/Adapters/SiegeDismountAdaptersNoCampaignTests.cs`.

### Check whether a collection-returning API includes the caller
Before using any TaleWorlds API that returns a collection of entities (agents, allies, "nearby X"), decompile at least one vanilla call site and check what post-filtering vanilla applies — in particular, whether the *caller/source* is in the returned set. For "nearby X" APIs, assume the caller IS included unless the name/docs say otherwise; grep call sites at `E:/Decompiled_Bannerlord/`, note what vanilla does AFTER the call (filtering, de-dup, excluding the source), and mirror it or justify the deviation in a comment.
- **Why missed:** Codex review caught that `Mission.GetNearbyAllyAgents(position, radius, team, list)` returns ALL allies in radius *including the source agent*; vanilla callers filter the source out after the call. TAOM didn't, double-buffing the activating hero (once via the hero-buff path, once via the ally-buff path) on every Ranged/Cavalry AoE activation.
- **Prevent:** Treat the *existence* of an API as cheap to verify but its *semantics* (inclusion, ordering, filtering) as something that needs decompilation of a real vanilla call site or actual testing. Same class as `feedback_engine_scale_research.md`.
- **Recurred 2026-11-12 (#1127, `docs/reviews/rca-hero-auras-2026-11-12.md`):** `HeroAuraPulse.Run` gave each hero his own aura and counted him in the in-game check, because the builder read the sibling Dread Aura code but not this entry. The same query's "ally" also means every team not hostile to the one passed (the native enemy matrix), so a same-team filter silently dropped an allied army's troops. Both facts are now item 4 of the mission-scope section in `.claude/rules/csharp-architecture.md`, which loads on every C# edit.

### Before reusing a shared TAOM decision service, read its implementation AND check for a sibling that already consumes it — its policy semantics differ by caller intent
`IAlignmentService.AreEnemyAlignments(a,b)` reads like "are these two at odds?" but encodes `Neutral is an enemy of everyone` (`AlignmentService.cs:49-50`) — correct for execution-relation penalties, wrong for trade/recruitment permissiveness. CaravanTrade's `SameAlignmentAndNeutral` policy (the shipped default) used `!AreEnemyAlignments`, so it silently BLOCKED trade for every Neutral kingdom (Umbar/battania/shaghana/abanissa) — the exact opposite of its documented "neutrals always tradeable."
- **Why missed:** (1) I reused a shared `IAlignmentService` method by its NAME without reading its body; its Neutral semantics are asymmetric and non-obvious. (2) The **sibling AlignmentRecruitment feature had already hit this exact trap and left a signpost** (`RecruitmentAlignmentService.cs:8-10` doc + `docs/features/alignment-recruitment.md`) — I didn't grep for a prior consumer before reusing the service. (3) The unit test **mocked `AreEnemyAlignments` directly**, so it validated my *assumed* contract, not the shipped logic — a green suite masked the inversion (see Testing & QA sibling rule).
- **Prevent:** Before reusing a shared decision service (`IAlignmentService`, cost/relation/permission models), read the method body AND `grep -rl "IServiceName" Main/Features` for an existing consumer — a prior feature has often already documented the semantic gotcha and the work-around. For alignment specifically: resolve `GetKingdomSide` yourself and branch on `FactionSide.Neutral` per YOUR feature's intent; do not delegate the Free/Evil/Neutral policy to `AreEnemyAlignments`/`AreSameAlignment` unless their exact Neutral handling matches.
- **Source:** docs/reviews/rca-caravan-trade-2026-07-04.md (deep-review data-flow agent caught HIGH; fixed in-session)

### A mount-aware consumer must read the mount-aware ORIGIN, not just the mount-aware agent
`AttackInformation` stores two parallel origins: `VictimAgentOrigin` (= the struck agent's `Origin`) and `VictimRiderAgentOrigin` (= the rider's `Origin`, set only when the victim has a rider). A battle mount spawns via `CreateHorseAgentFromRosterElements` with **no `Origin`** (null), so when the HORSE is struck `VictimAgentOrigin` is null. Any code that resolves the victim's *identity* through the mount branch (`info.IsVictimAgentMount ? VictimAgent.RiderAgent : VictimAgent`) MUST resolve the *origin* (and thus the owning party/leader) through the same branch — `info.IsVictimAgentMount ? VictimRiderAgentOrigin : VictimAgentOrigin`.
- **Why missed:** implementation verified that `AttackInformation.VictimAgentOrigin` *exists* (decompiled it, confirmed the field + the `BattleCombatant` cast) but never traced that the struct keeps the rider's origin in a *separate* field for the mount case. Verifying a member exists ≠ verifying it holds what you need for the branch you're in. The result: `TaomAgentApplyDamageModel.GetVictimTroopLeaderHeroId` used the mount-aware agent but the mount-blind origin, so TroopResistance silently dropped on every horse-body hit of non-hero cavalry — a common, intermittent under-application with no crash.
- **Prevent:** when a sealed struct/engine type exposes a "thing" and a "rider-thing" pair (`VictimAgent`/`RiderAgent`, `VictimAgentOrigin`/`VictimRiderAgentOrigin`), route ALL derivations for the same logical victim through one mount branch — don't mix a mount-aware field with a mount-blind one. Decompile the consumer's ctor (here `AttackInformation`) to find the parallel field, not just the one you first reached for.
- **Source:** docs/reviews/rca-career-phantom-passives-2026-06-26.md
- **Source:** memory/feedback_collection_api_inclusion.md
- **Repeat (#741, 2026-10-06):** the refuge reduction (#507) read `VictimAgentOrigin` with no mount branch at all, so every mount of a refuge defender took full damage for six weeks. The rule is wider than "don't mix": every consumer of an `AttackInformation` origin decides the mount case explicitly, and says which way in its comment. Source: `docs/reviews/rca-refuge-crews-creature-allies-2026-10-06.md` F1.

### `IMbEvent<T>` has no public Remove-one listener API — never suggest `RemoveNonSerializedListener`
`IMbEvent` (non-generic) and `IMbEvent<T>` (all generic arities) in v1.3.15 expose ONLY `AddNonSerializedListener(owner, action)` and `ClearListeners(owner)` (which clears ALL listeners owned by that object). There is NO `RemoveNonSerializedListener`. If a class has one listener on an event, `ClearListeners(this)` is the correct "remove that one." If it has multiple and needs surgical removal, give each listener its own owner-proxy object (per-listener static fields) so `ClearListeners(proxy)` removes only that one.
- **Why missed:** Codex/audit findings routinely recommend "use `RemoveNonSerializedListener` to avoid clearing other listeners" — invalid for v1.3.15 (and likely v1.2/v1.4). Verified via `ilspycmd ... TaleWorlds.CampaignSystem.dll -t TaleWorlds.CampaignSystem.IMbEvent` and `MbEvent`1`; the suggested switch failed to compile.
- **Prevent:** Flag any review suggestion to call `RemoveNonSerializedListener` as an invalid-API finding in TAOM reviews. Document the constraint inline at the call site (as done in `MessengerCampaignBehavior.cs:CleanUpSettlementEncounter`).
- **Source:** memory/feedback_imbevent_remove_one_unavailable.md (Phase 9b #123 Messengers fix, 2026-05-13)

### Vanilla static delegates read parameter-state fields the caller must set first
When invoking a TaleWorlds vanilla static delegate (`SPItemVM.ProcessSellItem`, `ItemVM.ProcessEquipItem`, etc.) from an adapter/service, decompile the receiver body to find what state it reads off the parameter object, and set that state BEFORE invoke. A "sell this item" delegate may read a transaction-count field; a "transfer this stack" delegate may read flag fields (`IsEntireStackModifierActive`) defaulting to false. Surface the required field on the adapter interface (e.g. `IInventoryItemAdapter.StackAmount`), have the adapter set it on the VM before invoke.
- **Why missed:** Codex review #36 (QuickActions, 2026-05-06) caught a `TrySellItem` adapter calling `SPItemVM.ProcessSellItem(spItem, cameFromTradeData: true)`. With `cameFromTradeData=true` vanilla reads `item.TransactionCount` (defaults to 1 from the `SPItemVM` ctor), so a 50-arrow stack sold 1 unit and reported "1 sold" while leaving 49. Invisible to unit tests because the mocks bypassed real `SPItemVM` semantics — the adapter abstraction hid it. Fix: `spItem.TransactionCount = item.StackAmount;` before `del.Invoke(spItem, true)`.
- **Prevent:** Before invoking a vanilla static delegate, decompile it and look for any read off the parameter object (`TransactionCount`, `IsLocked`, `IsEquipableItem`). Tests must assert behavior on real-VM-shaped data (e.g. "stack of 50 reports 50 units affected"), not just `bool` mock returns. If the body branches on internal flags, document which branches your call falls into in a comment.
- **Source:** memory/feedback_static_delegate_reads_param_state.md (companion to `feedback_adapter_modifier_preserving_overload.md`; siblings `feedback_vanilla_reentry_via_bypass_flag.md`, `feedback_route_via_engine_command_when_ui_active.md`)

### Prefer the `(EquipmentElement, int)` overload over `(ItemObject, int)` — the simpler form drops ItemModifier
TaleWorlds inventory/equipment APIs frequently expose parallel `(ItemObject, int)` and `(EquipmentElement, int)` overloads. The simpler form internally calls `new EquipmentElement(item)`, silently discarding `ItemModifier` (durability, quality prefix like "Sharp"/"Damaged", cosmetic item, quest-item flag). When the adapter touches a slot vanilla treats as `EquipmentElement`-shaped, use the richer overload and carry the full `EquipmentElement` (not a string ID or bare `ItemObject`) through the adapter's internal data and snapshot tokens.
- **Why missed:** SiegeDismount's `PartyMountInventoryAdapter` used `roster.AddToCounts(ItemObject, 1)` to deposit the player's mount during a siege; Codex review #34 caught that `roster.AddToCounts(EquipmentElement, 1)` exists in v1.3.15 and preserves the modifier. A "Sharp" horse came back stock — silent persistent equipment-data loss that had been documented as a "known limitation" rather than fixed.
- **Prevent:** Any time an adapter is about to call a `(ItemObject, ...)` API, check for an `(EquipmentElement, ...)` overload of the same method and prefer it. APIs to audit: `ItemRoster.AddToCounts`, the `Equipment[EquipmentIndex]` setter (takes `EquipmentElement` — lossless), `EquipmentHelper.AssignHeroEquipmentFromEquipment`, anywhere `new EquipmentElement(item)` would be the simpler overload's internal expansion. Treat any "modifier/quality/cosmetic lost on round-trip known limitation" as a smell — verify it's inherent before documenting it.
- **Source:** memory/feedback_adapter_modifier_preserving_overload.md (SiegeDismount Codex review #34)

### Mutate hero equipment from inventory only through vanilla `InventoryLogic.TransferCommand`
When a feature swaps items between hero equipment slots and party inventory (load preset, swap loadouts, equip a quest item), route through `InventoryLogic.TransferCommand` + `AddTransferCommands` — NOT direct `equipment[index] = element` mutation, even with the modifier-preserving setter. Build a `TransferCommand.Transfer(amount, fromSide, toSide, elementToTransfer, fromEquipmentIndex, toEquipmentIndex, character)` list and pass it to `inventoryLogic.AddTransferCommands(commands)`. To clear a slot, transfer from the equipment side to `PlayerInventory` with `toEquipmentIndex = EquipmentIndex.None`.
- **Why missed:** Codex review of EquipPresets (2026-05-07) flagged this CRITICAL; Claude's first deep-review missed it because the per-file review focused on modifier preservation and ADR-007 boundary compliance — both of which the direct-mutation code passed. The bug surfaces only when you trace what vanilla does on the same slot op (decompiled `InventoryLogic.TransferItem`, 2026-05-07). Direct assignment conjures the item without consulting the roster (duplication), loses displaced equipment (no auto reverse-transfer), skips `AfterTransfer` slot-VM/mount-harness refresh, and bypasses the `IsItemEquipmentPossible`/`IsItemFitsToSlot`/mount-harness slot-fit gates.
- **Prevent:** Any feature that WRITES hero equipment slots from a flow involving the player's inventory must go through `AddTransferCommands`. Adapters wrapping `SPInventoryVM` expose a single `LoadEquipment(...)` that builds the command list internally so the service stays TaleWorlds-free. Reads via `equipment[i]` indexer (captures) are fine. Narrow exception: one-time equip with no open inventory screen (no `InventoryLogic` to route through) — direct assignment acceptable, document why. Add to AGENTS.md "Bugs Codex catches that Claude misses."
- **Prevent (the `??` corollary):** the `(EquipmentElement, int)` overload is correct only WITHIN an `InventoryLogic` transfer flow — direct `Equipment[i] = element` is the wrong layer of "lossless."
- **Source:** memory/feedback_inventory_mutations_via_vanilla_inventorylogic.md (EquipPresets Codex review, 2026-05-07; sisters `feedback_adapter_modifier_preserving_overload.md`, `feedback_replicate_vanilla_safety_gates_in_prefix.md`)

### Look heroes up via `CampaignObjectManager.Find<Hero>`, not `MBObjectManager.GetObject<Hero>`
Look up a `Hero` by `StringId` with `Campaign.Current?.CampaignObjectManager?.Find<Hero>(heroStringId)`. NEVER use `MBObjectManager.Instance.GetObject<Hero>(stringId)` — it returns `null` for every hero, including the player. The `Hero` ctor (`Hero.cs:1450-1452`, `1455-1463`) registers the hero exclusively in `Campaign.Current.CampaignObjectManager` (via `AddHero(this)`); nothing in `Hero.ctor` or `HeroCreator.CreateBasicHero` (`HeroCreator.cs:294`) touches `MBObjectManager`. Vanilla uses `CampaignObjectManager.Find<Hero>` (`HeroCreator.cs:244`, `Hero.FindHero` at `Hero.cs:2086`).
- **Why missed:** `MBObjectManager` has a typed `Hero` lookup table that compiles, returns the correct type signature, and silently returns null at runtime — invisible at compile time, invisible to adapter-mocking unit tests, surfaces only in-game. Two prior Codex reviews on EquipPresets (modifier-preservation and InventoryLogic-transfer) both missed it because neither asked "is this lookup against the right object manager?" Incident: EquipPresets `Save New` gave "No active hero on the inventory screen" while the modal correctly showed `Hero: main_hero` (the header reads `_currentCharacter` off the live `SPInventoryVM`, bypassing any object manager); fix was a one-line swap on each of two call sites (discovered 2026-05-20 via screenshot).
- **Prevent:** Memorize the split — **MBObjectManager** = XML-defined static catalog (`ItemObject`, `ItemModifier`, `CharacterObject` templates, `PartyTemplateObject`, `CultureObject`, factions, settlements); **CampaignObjectManager** = runtime campaign entities (`Hero`, `Clan`, `Kingdom`, `MobileParty`, `KillRecord`). If you write `MBObjectManager.GetObject<Hero/Clan/MobileParty>`, stop and switch. Add to `docs/reviews/REVIEW-GUIDE.md`: "Every `MBObjectManager.GetObject<T>`/`CampaignObjectManager.Find<T>` uses the correct manager for `T`."
- **Source:** memory/feedback_hero_lookup_via_campaignobjectmanager.md (EquipPresets, 2026-05-20)

### When two agents disagree on a TaleWorlds API signature, re-run `ilspycmd` — don't trust the more confident one
When two agents or two review passes disagree on a TaleWorlds API signature, re-decompile via `ilspycmd` against the installed DLL. Do not pick the more confident/detailed agent. The contradiction itself is the signal to re-verify. Treat any review agent's reported API signature as a hint, not a fact — especially for sealed-type internals: fallback singletons, computed properties, anything using `?.`/`??`.
- **Why missed:** Codex review (2026-05-06, porting LOTRAOM `StartingEquipmentGold` to TAOM 1.3.15) caught a P1 in `PlayerEquipmentAdapter.cs` the Claude `/deep-review` missed. The `taleworlds-researcher` agent confidently reported both `BattleEquipment` and `CivilianEquipment` falling back to `Campaign.Current.DeadBattleEquipment`; the proposed "fix" was applied on that basis. Codex re-decompiled: `CivilianEquipment` actually falls back to `DeadCivilianEquipment` (two separate singletons). The civilian guard never tripped (comparing `DeadCivilianEquipment` against a `DeadBattleEquipment` reference); calling `FillFrom` on an uninitialized-civilian hero would have corrupted the shared `DeadCivilianEquipment` for the session.
- **Prevent:** Verify yourself, e.g. `ilspycmd "$BANNERLORD_GAME_DIR/bin/Win64_Shipping_Client/TaleWorlds.CampaignSystem.dll" -t TaleWorlds.CampaignSystem.Hero | grep -E "BattleEquipment|CivilianEquipment"`. Pair with `feedback_taleworlds_vm_setter_decompile.md` (read the body, not just the signature).
- **Sibling lesson ("may be intentional" dismissal):** the same review caught `shaghana` + `abanissa` missing from `startup_resources_config.xml`. They are full independent kingdoms in Harad (`taom_spkingdoms.xml`, 9 + 8 NPC lords, rulers Taskral/Châjaphân, CC-selectable cultures), not Aserai sub-cultures. The Claude data-flow agent dismissed them as "may be intentional zero-gold cultures"; Codex pushed back and they were genuinely missing. Treat any "may be intentional" without evidence as an open question, and decompile/grep the kingdom XML before classifying unfamiliar IDs, not after.
- **Source:** memory/feedback_codex_caught_api_misread.md (Codex review #34, 2026-05-06)

### A shared cache keyed by `object.GetHashCode()` cross-contaminates instances — key by identity (`ConditionalWeakTable`)
A process-wide cache keyed on `partyBase.GetHashCode()` (or any sealed-type instance's hashcode) is unsafe: `object.GetHashCode()` is not unique per instance, so two different entities can collide and read each other's cached value. If the cache-validity key is *also* non-unique across instances (e.g. `MemberRoster.VersionNo`, which many parties share), the collision produces silent cross-instance value bleed. Use `ConditionalWeakTable<TInstance, TBox>`: reference-keyed (no collision), GC-evicting (no unbounded growth), internally synchronized (safe off the main thread, but not free there: on .NET Framework every lookup takes a lock, and yotthani measured 845 lookups a frame on about 18 worker threads at 7.5 ms of CPU per frame, MithrilForge `docs/engine/perf.md`, nameplate section of 2026-10-03, v1.5.3; decide on the main thread and hand workers a plain array when the lookup sits in a parallel loop).
- **Why missed:** the two TroopWeight count-getter hooks shipped a `Dictionary<int GetHashCode(), …>` cache in 2026-03; the sibling display path was migrated to `ConditionalWeakTable` in the 2026-06-07 phantom-wounded RCA, which explicitly flagged the count hooks as "a latent leak, not urgent" (preventive action #2) — and the back-port was never done. It manifested as a plausible-but-wrong lead in the campaign-map "200↔20" flicker investigation (it was a real defect, just not that symptom's cause).
- **Prevent:** never key a cross-entity cache on `GetHashCode()`. When caching per-sealed-instance, reach for `ConditionalWeakTable` first (TAOM already uses it in `TroopWeightService._healthCache`). Extract the cache to a shared, generic, unit-testable helper (`WeightedCountCache<TKey>`) and pin the isolation with a colliding-hashcode test double.
- **Source:** troop-count-display investigation (2026-07-11); `docs/features/troop-weight-system.md` Performance section; RCA `rca-troopweight-phantom-wounded-2026-06-07.md` §2.

### Before blaming a display symptom on your patch, verify which getter the UI surface actually reads
A UI number that looks wrong is not evidence that *your* patch on a same-sounding getter is the cause. Decompile the exact VM refresh path and confirm the property it reads before attributing the symptom. The campaign-map party nameplate reads RAW `NumberOfHealthyMembers` via `SandBoxUIHelper.GetPartyHealthyCount` — NOT the TroopWeight-patched `NumberOfAllMembers`/`NumberOfRegularMembers` — so the on-map count is untouched by the weighting, and three agents' "it's the weighted cache" hypothesis was refuted by reading `PartyNameplateVM.RefreshDynamicProperties` + `GetPartyHealthyCount`. When static analysis can't pin a live display symptom, ship a **sample-gated diagnostic that classifies the mechanism** (army-sum vs cache-poison vs raw-change) rather than guessing — 38 captured events settled it in one session.
- **Why missed:** the obvious feature (TroopWeight re-weights counts) looks like the culprit; it took decompiling the actual `SandBox.ViewModelCollection.dll` nameplate path to prove the number is raw. The 1.4.6 taom-src cache had the type under `-sandbox-vmc`, not the default DLL set — `taom-src` alone reported "not found," which nearly stalled the trace.
- **Prevent:** for any "the count/number is wrong on screen X" report, first answer "what property does X's VM bind, and what getter does that read?" before touching a patch. Diagnostics classify; they don't guess.
- **Source:** troop-count-display investigation (2026-07-11); memory `features/troop-count-display.md`.

### Replacing a gated Harmony-patched getter with an explicit call must replicate the GATE, not just the value
A Harmony getter-patch often carries a toggle (`if (!EnableX) return;`) so the whole feature reverts when off. When you delete that patch and rewire a consumer to call the underlying computation explicitly, you preserve the value but LOSE the toggle — the consumer now behaves as "always on," silently breaking the "off = vanilla" promise for that seam.
- **Why missed:** the TroopWeight rework removed the `NumberOfAllMembers` getter patch (which gated its weighting on `EnableTroopWeight`) and rewired SpecialResources' battle-reward scaling to `CalculateWeightedMemberCount` — which has no toggle awareness. With the feature off, rewards stayed weighted instead of reverting to raw. The author replicated the getter's weighted *value* but forgot the getter's *toggle*. Data-flow deep-review agent caught it (2026-07-11).
- **Prevent:** when replacing a gated patched getter with a direct service call, grep the removed patch for its gate and replicate it at the new call site (`weightOn ? weighted : raw`). Extends the MCM master-toggle-fold check (Agent 5 rule 2b) to the *patch-removal* case, not just GameModel overrides.
- **Source:** `docs/reviews/rca-troopweight-count-to-limit-2026-07-11.md` finding #2.
### `Formation.GetFirstUnit()` is not a culture/identity owner -- it is literally `Arrangement.GetAllUnits()[0]`
BannerBearers (2026-07-16) resolved a formation's culture with `formation.GetFirstUnit()?.Character?.Culture?.StringId` to pick its banner. `GetFirstUnit()` is `GetUnitWithIndex(0)`, which reads `Arrangement.GetAllUnits()[0]` -- an arrangement slot, carrying no semantic meaning about the formation. In a single-culture formation it is right by accident; in a mixed-culture one (an allied Gondor+Rohan army, or a mercenary-heavy player party) the whole formation flies whichever standard happened to be arranged into slot 0, and can differ between deployments. Fixed with a majority-culture vote in the service plus an ordinal tie-break so the result never depends on arrangement order.
- **Why missed:** the code needed *a* culture per formation and took the cheapest one that compiled. "First unit" reads as a reasonable proxy and is correct for the common case, so it looks fine in isolation -- it only misbehaves in mixed formations, which no unit test can construct (no live `Formation`). All 5 deep-review agents accepted it; the API-compatibility agent even verified `GetFirstUnit()`'s null-return behaviour without ever questioning its *semantics*. Signature correctness and semantic correctness are different reviews.
- **Prevent:** when you need a per-formation identity (culture, faction, tier), do NOT sample one unit. Aggregate across `UnitsWithoutLooseDetachedOnes` (majority, with a deterministic tie-break), or take it from a real owner -- `formation.Captain`, `formation.Team.GeneralAgent`, or the party. Generalises: any `GetFirstX()` / `[0]` / `.First()` on an engine collection is a SAMPLE, not a representative; if the code treats it as representative, it is only correct while the collection is homogeneous. Ask "what happens when this collection is mixed?" before using index 0.
- **Source:** docs/reviews/rca-banner-bearers-2026-07-16.md (Codex C1, MED).
### `Type.GetType("T, SimpleAssemblyName")` cannot resolve LoadFrom-context module assemblies in-game
Bannerlord loads module DLLs via `Assembly.LoadFrom` from each module's own bin folder. A partial-display-name bind (`Type.GetType("SandBox.Issues.X, SandBox")`) probes only the appbase (`bin\Win64_Shipping_Client`, which holds no module DLLs), and the engine's `AssemblyResolve` handler (`TaleWorlds.Library.AssemblyLoader.OnAssemblyResolve`) matches **exact FullName only** — so the resolution silently returns null in-game even though the assembly is loaded. Resolve instead by scanning `AppDomain.CurrentDomain.GetAssemblies()` for the simple name and calling `Assembly.GetType(fullName)`.
- **Why missed:** LotrIssues used `Type.GetType` for the 7 SandBox issue behaviors so the list would build in the SandBox-less unit-test host, and `SuppressAll` degraded gracefully (a logged warning) when they didn't resolve. The test host masked the failure in the opposite direction (SandBox.dll IS loadable there), and the in-game "only 36/43 resolved" warning was never read during verification — so all 7 SandBox vanilla issues stayed live in every campaign for a month, until a player CTD'd accepting the daughter quest (its ctor NREs on TAOM's XSLT-deleted vanilla bandit clans).
- **Prevent:** (1) never use `Type.GetType` with an assembly qualifier for module/engine types — scan loaded assemblies by simple name; (2) a graceful-degradation log line that means "feature partially OFF" must be `LogError`, and the in-game verification checklist must include reading it; (3) pin runtime-resolved type names against the real DLL in a test (`ResolveTypesFromLoadedAssemblies_RealSandBoxAssembly_ResolvesAll7`) so an engine bump rename fails the suite instead of silently degrading.
- **Source:** 2026-07-21 player crash report (`report[1].txt`, TAOM v2.0.12) — suppression-gap fix in `LotrIssueSuppression`.
### Broadening an engine call to a wider entity set re-opens every precondition its vanilla callers relied on
Vanilla runs an engine method only where a precondition holds by construction. When a TAOM feature drives that same method on a wider set — all teams instead of the player, AI parties instead of hero-captained ones, custom factions instead of native — the engine's implicit preconditions do NOT extend with it. `BannerBearerLogic.SetFormationBanner` is only called by vanilla for player-side, hero-captained (or OoB-screen) formations, which always have heraldry. BannerBearers (#351) broadened it to **every team's** formations at deployment; a custom-faction garrison with no heraldry gives its bearer a null `Banner`, and the native tableau rebuild (`UpdateSpawnEquipmentAndRefreshVisuals`) access-violates (`0xC0000005 @ TaleWorlds.Native.dll+0x28ac0e`) — a 100%-repro siege CTD, invisible to BUTR (native AV, no managed exception).
- **Why missed:** the feature's reviews (`rca-banner-bearers-2026-07-16.md`) considered a native crash and concluded "the real risk is the MixedFormations interaction, not a native crash" — reasoning about field battles and the player team, never a siege with a custom-faction defender garrison where the null-heraldry precondition first bites. Static review cannot see a native precondition that only a specific data shape (a party with no clan/kingdom banner) violates. The mirror of the twin RCA's lesson: gating a feature *off* requires enumerating every path to an engine write; gating it *on* for a wider entity set requires enumerating every precondition the engine's own callers relied on, and re-proving each for the wider set.
- **Prevent:** before driving an engine method on entities vanilla never applied it to, decompile vanilla's OWN callers, list what they guaranteed about the target (here: player-side + heraldry-backed + hero-captained), and re-establish each guarantee — checking the engine's *actual* selection, not a proxy. The guard's first cut checked slot 0; the engine picks the bearer by priority across ALL candidates (`FindBannerBearableAgents`), so a mixed-origin formation could pass slot-0 and still render a null-banner bearer — **the exact repeat of the "`GetFirstUnit()` is a sample, not a representative" lesson above** (same feature, one week apart). A sample is only valid on a homogeneous collection; a safety guard over a set the engine filters/ranks must cover the whole set. Fixed by sampling every candidate and requiring all renderable; the per-troop read is exception-safe because `PartyAgentOrigin.Banner` is a computed getter that can throw (see the computed-getter rule).
- **Source:** `docs/reviews/rca-banner-bearers-siege-ctd-2026-07-23.md` (root cause + finding #1); resolves the offset `rca-siege-guards-2026-07-16.md` was blocked on.
- **Correction 2026-10-19:** vanilla's `GeneralsAndCaptainsAssignmentLogic` banners AI teams' captained formations too, not only player-team Order-of-Battle formations. Since #823 TAOM lords reach that unguarded path; `ShippedHeraldryBannerKeyTests` pins the banner keys it relies on.
- **Recurrence 2026-10-30:** a direct native call skips its vanilla caller's checks just as a wider entity set does. Supply Lines called `IMapScene.GetPathBetweenAIFaces` itself, without the `Position.IsValid()` checks vanilla `MobileParty.ComputePath` makes first, and native code indexes the face table with both faces unchecked (face -1 reads before the array). When TAOM calls a native query directly, read the vanilla caller and copy its argument checks (`docs/reviews/rca-pr1064-port-2026-10-30.md` #1, #1068).
### Grep `_shipping_build`, not the dump root, when deciding what vanilla already ships
`E:\Decompiled_Bannerlord\` holds a dual `{_shipping_build,_editor_build}` pair, so a grep across the tree returns editor-only APIs that do not exist in the game TAOM ships against. CLAUDE.md already warns about the *strip* direction — "absent from the dump != doesn't exist" — but the **inverse is equally wrong and easier to act on**: present in the tree != present in shipping. DevConsole Phase 0 inventoried vanilla's console commands with a tree-wide grep and wrote `mission.list_agent_ids` into the feature doc's "already exists, do not reimplement" list; it has **zero** occurrences in `_shipping_build/TaleWorlds.MountAndBlade.cs`. The same grep undercounted the `mission.*` group as 6 when the shipping build has 10.
- **Why missed:** the inventory was a single `grep -r` over the dump root, and the result *looked* authoritative because it was real decompiled source. Nothing in the output distinguishes an editor-only command from a shipping one — the build is encoded in the path, and the path was not read. The count was then written into prose from a glance rather than from a counted command.
- **Prevent:** (1) scope engine-inventory greps to `_shipping_build/` explicitly, or grep both and diff them when the question is "does vanilla have X"; (2) any count that lands in a doc comes from a command run that turn (`| sort -u | wc -l`), never from eyeballing a list; (3) the reviewer-side catch is cheap — a `/deep-review` data-flow brief that says "spot-check the doc's engine claims against the decompile" found this, so keep that instruction in the brief whenever a doc asserts engine facts. Generalises `evidence-over-claims.md` §C from counts/hashes/diffs to **explanatory prose and `///` comments**: "we guard here because X can throw" is a factual claim about the engine and carries the same evidentiary burden as "47 broken refs".
- **Source:** `docs/reviews/rca-devconsole-phase0-2026-07-31.md` findings #1, #2, #6.
### A comment claiming two call sites are "the same" must be made true structurally, not asserted
When a diagnostic reports on what another code path does — a save payload's size, a model's computed value, a limit another service applied — the diagnostic must call the SAME expression, not a copy of it. `MomentumCheats.BuildPayload` duplicated `SyncData`'s `JsonConvert.SerializeObject(store.Serialize())` while its own doc comment claimed it was "the same helper `SyncData` uses". Identical today; nothing prevents divergence. The failure mode is silent and inverted: if the save serialization later gains settings (camelCase, an envelope, `NullValueHandling`), `print_momentum` keeps measuring the OLD, smaller shape and reports comfortable headroom while the real save crosses the int16 archive-entry cliff — the exact false negative the command exists to prevent.
- **Why missed:** the comment described the intent ("shared") rather than the code (a copy), and was written in the same pass as the code rather than after re-reading it. This is the DevConsole Phase 0 root-cause pattern — prose asserting a relationship inferred rather than verified — recurring **one day after** it was written into a lessons file. Writing the lesson down did not prevent the repeat; the review brief naming the specific question ("is this a shared call or a copy, and can they drift?") is what caught it.
- **Prevent:** when you are about to write "the same X as Y" in a comment, extract X so the sentence cannot become false — one expression, two callers. Contrast with the safe case in the same changeset: `TroopWeightCheats` recomputes `ComputeSizePenalty` in its formatter, which is fine precisely because it calls the service's own `public static` method rather than re-deriving the arithmetic. Duplicated *formulas* (the `SettlementEconomy` equilibrium target, re-derived in the cheat from two config floats) carry the same drift risk and want a service accessor.
- **Source:** `docs/reviews/rca-devconsole-phase0-2026-07-31.md` addendum finding A3 (2026-08-01). Repeated by `taom.play_coronation` (`docs/reviews/rca-crown-guard-2026-10-20.md` G2, 2026-10-20): its report read the config instead of the patched call the scene makes.

### An engine method's COST is a decompile question, never an inference from its name

`FaceGen.GetRaceNames()` returns `(string[])_raceNamesArray.Clone()` — a fresh 15-element array on
every call. `FaceGen.GetBaseMonsterNameFromRace(int)` indexes the same array and allocates nothing.
The names give no hint which is which, and on an agent-spawn path the difference is 648 allocations
per battle load versus zero.

- **Why missed:** the API whose *name* matched the intent ("I want race names") was used without
  opening its three-line body. Reviewing it, the Efficiency agent asked the right question and then
  marked it *"INVESTIGATE — implementation not visible in this codebase"* rather than decompiling —
  while spending its confidence on a different, unverified HIGH. The agent that decompiled
  (Data Flow) found a real defect; the agent that reasoned from plausibility found none and invented
  one.
- **Prevent:** when writing OR reviewing an engine call on a per-agent / per-tick / per-frame path,
  read the method body (`pwsh tools/taom-src.ps1 path <Type>`) before asserting or deferring on its
  cost. Look specifically for `.Clone()`, `.ToArray()`, `new`, and string building inside what looks
  like a plain accessor. An unverified cost claim is reported UNVERIFIED, never HIGH.
- **Source:** `docs/reviews/rca-battleload-agentbuild-2026-08-03.md` finding #1.

### Moving a diagnostic stamp from INFO to DEBUG is a feature change, not a perf tweak

TAOM's `FileLogger` drains INFO synchronously with a flush on the calling thread and leaves DEBUG on
an async queue — precisely so a hard native CTD preserves the tail. (Since PR #1170, 2026-11-13: only WARNING, ERROR and INFO lines that start with a tag in `FileLogger.DurableInfoTags` flush on the calling thread; other INFO lines are flushed by the writer thread within about a third of a second.) A crash-localisation stamp
downgraded to DEBUG disappears from exactly the logs it exists to produce.

- **Why missed:** a deep-review Efficiency agent recommended downgrading `AgentBuildDone` to DEBUG
  on the strength of an unverified disk-cost estimate (it assumed `StreamWriter.Flush()` calls
  `FlushFileBuffers`; it does not — it flushes to the OS file cache). Measured on the live log:
  1287 durable stamps in **145 ms**, ~0.11 ms each, ≈0.5 % of a 9.3 s load. Acting on the finding
  would have silently destroyed the feature while appearing to optimise it.
- **Prevent:** any proposal to change a `[BattleLoad]` / `[MissionDiag]` stamp's log level must
  state what happens to that stamp in a hard CTD. Second time this contract has needed defending —
  `LogTaomBehaviorAdded` carries a code comment for the same reason.
- **Source:** `docs/reviews/rca-battleload-agentbuild-2026-08-03.md` (refuted-HIGH section).

### A hero's battlefield formation ignores `default_group` — the mount decides

`CharacterObject.GetFormationClass()` (`:818-839`, v1.4.7) overrides the base and, when `IsHero`, never
reads `DefaultFormationClass` at all: it returns Cavalry for any `HasHorseComponent` item in
`EquipmentIndex.Horse`, HorseArcher if that hero also carries a Bow/Crossbow. For a **troop**, the base
`BasicCharacterObject.GetFormationClass()` (`:543`) *does* return `DefaultFormationClass`. So the same XML
attribute is authoritative for one kind of character and inert for the other.

- **Why it matters:** the obvious way to enforce "these lords never fight mounted" is to audit
  `default_group`. On lords that check is decorative — it governs the party-screen icon and tooltips, not
  the battle. A lord tagged `Infantry` holding a horse still spawns mounted, in the Cavalry formation.
- **Prevent:** for any never-mounted rule, audit the **equipment** (Horse slot), and treat the enum as a
  separate, UI-level concern worth fixing but never sufficient. Two further traps in the same code path:
  `EquipmentIndex.ArmorItemEndSlot` and `EquipmentIndex.Horse` are both `10` (the innocuous-looking armor
  read *is* the horse read), and `CharacterObject.Equipment` resolves to live `HeroObject.BattleEquipment`
  for heroes — so a mount acquired at runtime is invisible to any static XML validator. `Mission`'s unused
  `GetAgentTroopClass_Override` event (`:1555`) is the patch-free hook if that hole must be closed.
- **Also worth knowing:** an unparseable `default_group` deserializes to `-1`, not to the Infantry default
  (`BasicCharacterObject.cs:534`) — an undefined enum every downstream `switch` falls through silently.
  This is what the validator's `INVALID_ENUM` check is actually protecting against.
- **Source:** dwarf-lord formation audit, 2026-08-04 — decompile via `taom-src` against installed v1.4.7.
  Process doc: `docs/reference/engine/formations-and-team-ai.md` "Which formation a spawned agent joins";
  resulting gate: `MOUNTED_DWARF` in `docs/features/moduledata-validation.md`.

---

### `Formation.GetHashCode` dereferences its Team: key engine types by reference, and a hot getter's postfix must not throw (2026-09-26)
Patch92's store keyed `Formation` in a `ConcurrentDictionary` with the default comparer. `Formation.GetHashCode` is
`Team.TeamIndex * 10 + FormationIndex`, and the order preview lays formations out on `new Formation(null, -1)`
copies, so the first time the player dragged the troll line the `UnitDiameter` postfix threw a
NullReferenceException inside `OrderTroopPlacer.OnMissionScreenTick` (Mike's debugger caught it).
- **Why missed:** a class that overrides nothing looked safe as a key, and nobody opened `GetHashCode`; the
  simulation copies were not known to exist.
- **Prevent:** key a map of engine objects with a reference comparer unless you have read the type's `GetHashCode`
  and `Equals`: `ReferenceIdentity.Instance` (`Main/Core/Collections/ReferenceIdentity.cs`, `ReferenceEquals` plus
  `RuntimeHelpers.GetHashCode`) is the shared one, and `TrollFormationSpacingStore` and `TrollFormationSpacingTracker`
  key on it (the Patch92-private `FormationIdentity` is gone). A postfix on a getter the engine calls from its UI, AI
  and worker threads must not throw, so build it only from reads that cannot: since the 2026-09-26 review Patch92's
  postfix reads the reference-keyed concurrent map and the public readonly `Formation.Team` field, and carries no
  try/catch.
- **Source:** `docs/reference/harmony-patch-registry.md` Patch92; `Main/Core/Collections/ReferenceIdentity.cs`;
  `Main/Features/TrollBruteForce/TrollFormationSpacingStore.cs`.

### A formation's unit width reaches its slots only through three more doors: the preview copies, the slot cache, the deployment teleport (2026-09-26)
Raising `Formation.UnitDiameter` for trolls (Patch92) took four rounds in game. The width was stored and the layout
read it (flank 17.5 m to 40.8 m), yet every troll stood 1.6 m from its neighbour, their capsules touching:
(1) the order preview and the spawn frames lay a formation out on a team-less copy
(`GetUnitPositionWithIndexAccordingToNewOrder`, `GetUnitSpawnFrameWithIndex`), which had no width;
(2) `LineFormation` rebuilds its cached slots (`_cachedOrderedLocalPositions`, then `_globalPositions`) only inside
`BatchUnitPositionAvailabilities`, which a frame change runs and a re-issued Move to the same position does not, so
the tracker calls `formation.OnUnitAddedOrRemoved()` and `Arrangement.OnFormationFrameChanged(updateCachedOrderedLocalPositions: true)`
when a width changes; (3) the units had been placed before the width was known, and in deployment nothing walks
them, so while `Mission.IsTeleportingAgents` is on the tracker replays vanilla's end-of-mass-transfer tail
(`Formation.OnMassUnitTransferEnd`, v1.5.3 `Formation.cs:1958-1966`): `ForceUpdateCachedAndFormationValues` on each
unit, then `SetHasPendingUnitPositions(false)`. Until then the tracker re-deployed through the Deploy button's handler
instead (`DeploymentHandler.OrderController_OnOrderIssued_Aux(Move)`), and the 2026-09-26 review replaced it: that
path's `ForcePositioning` hands `Formation.SetPositioning` the position and facing the formation already holds, which
returns without a frame change (`Formation.cs:870, 892, 904`), so the unit snap that follows lands on the stale
human-width slot cache. The tracker's comment records the same thing in game: re-ordering a formation onto its own
position left every troll on the old slots (2026-09-25).
- **Why missed:** each fix was checked against the log line it changed (the width), not against where the agents
  actually stood; the trace's nearest-neighbour distance was the evidence that finally showed it.
- **Prevent:** when you change a formation's geometry, measure the agents (neighbour distances), not the
  formation's numbers, and cover the simulation copy, the slot cache and deployment in the same change.
- **Source:** `docs/reference/harmony-patch-registry.md` Patch92; `Main/Features/TrollBruteForce/TrollFormationSpacingTracker.cs`.

### Where null has a meaning, an `as` cast on a reflected value turns a changed type into that meaning (#1695, 2026-12-02)

`PendingSaveAdapter` read `Game._currentActiveSaveData` with `as Tuple<SaveOutput, Action<SaveResult>>`, and null meant "no write runs, end the save as failed". If a later engine keeps the field name and changes its type, the cast gives null and the guard ends every good save. The binding gate checks names only, so it stays green. Two outside runs and the engine lens found it. Read the raw value, treat null as null, and answer "unknown, do nothing" for any other type. Bind a reflected method with its parameter types, so a changed signature reads as missing.

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/orientation.md](../../ai-includes/orientation.md)
- [docs/reference/engine/mission-frame-threads-and-native-costs.md](../../reference/engine/mission-frame-threads-and-native-costs.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/rca-banner-bearers-siege-ctd-2026-07-23.md](../rca-banner-bearers-siege-ctd-2026-07-23.md)
- [docs/reviews/rca-custom-battle-bannerless-factions-2026-10-02.md](../rca-custom-battle-bannerless-factions-2026-10-02.md)

<!-- backlinks-end -->
### Prove a count/consume adapter pair ranges over the same set — decompile BOTH members

**Why missed:** Enlistment's food-delivery duty (2026-08-05) paired `CountPlayerFood()` →
`ItemRoster.TotalFood` with `ConsumePlayerFood()` → removes `Item.IsFood` stacks. The names look
symmetrical and both call real engine members, so every review that checked "do these APIs exist and
are they used correctly" passed. But vanilla's `TotalFood` folds livestock in via
`item.HorseComponent.MeatCount` (`ItemRoster.cs:452`) while the consume side can only touch `IsFood`
items — so a player driving cattle satisfied the requirement and handed over nothing, completing the
duty for free. Caught by the Codex pass, which decompiled the property instead of the method calling it.

**Prevent:** when an adapter exposes a count/consume, read/write, or check/apply pair over the same
engine collection, decompile BOTH members and prove they range over the same set. A reader that is a
SUPERSET of what the writer can act on is a silent free-completion bug; a reader that is a subset
silently blocks a legitimate action. Where practical, make the writer return what it actually did and
gate completion on that return value rather than on the earlier read — then the two can't disagree.

**Source:** `docs/reviews/rca-enlistment-content-2026-08-05.md` Codex finding C2.

### Pinning an engine callback's SIGNATURE is not understanding its PARAMETERS — state what each flag means for your feature

**Why missed:** The career damage-attribution override pinned `MissionBehavior.OnScoreHit` against
the installed DLL character-for-character (the two `in` params silently no-op a wrong override, so
the signature got real scrutiny) — but `isSiegeEngineHit` rode through unexamined. The dispatch site
(`Mission.OnAgentHit`) sets it for siege-engine missiles whose affector IS the operating player, so
the un-filtered override would have printed "+N from ability" on ballista hits the agent-stat buff
never touched. Signature verification answered "will this override bind?"; nobody asked "what does
each parameter mean for THIS feature?"

**Prevent:** when overriding any engine callback, enumerate its parameters and write one line per
flag/edge parameter stating how the feature handles it (act on it, ignore it deliberately, or
return early). A parameter you can't classify is research owed before shipping. Counterpart caution
from the same review: do NOT blind-adopt a reviewer's "vanilla normalizes X" claim — the quoted
mount→rider normalization did not exist in the installed `Mission.cs` (Codex C1b, disputed).

**Source:** `docs/reviews/rca-career-ux-arc-2026-08-05.md` Codex finding C1a.

### `MBObjectManager.GetObject<Hero>` cannot resolve a hero built by `HeroCreator` at runtime

`HeroCreator.CreateSpecialHero` ends in `new Hero(stringId, character, birthDay, deathDay)`, whose
constructor calls `Campaign.Current.CampaignObjectManager.AddHero(this)`. `AddHero` hand-assigns
`hero.Id = new MBGUID(32u, GetNextUniqueObjectIdOfType<Hero>())` and appends to
`CampaignObjectManager`'s own `_aliveHeroes` list. It never calls `MBObjectManager.RegisterObject`,
which is the only thing that populates the `StringId`-keyed dictionary `GetObject<T>(string)` walks.
So the lookup compiles, reads correctly, and returns null for every runtime-created hero, forever.

**Why missed:** the call site was a validity predicate (`IsHeroAliveAndValid`) whose failure mode is
silence — it just reported every promoted companion invalid, and the load-time prune obediently
emptied the list. Every OTHER hero-lookup adapter in the repo uses `Hero.AllAliveHeroes`; this one
was the outlier and nobody diffed it against its siblings.

**Prevent:** for any lookup of an entity your own code created at runtime, ask which registry the
CREATION path wrote to, not which registry has the convenient API. When a repo has several adapters
doing the same lookup, an inconsistent one is the finding — grep for the siblings before writing a
new one. `Hero.AllAliveHeroes.FirstOrDefault(h => h.StringId == id)` is TAOM's convention.

**Source:** `docs/reviews/rca-field-commission-2026-08-07.md` finding 5.

### A plausible engine root cause is still a hypothesis — the fix built on it can be pure waste (Enlistment status board, 2026-08-08)

A design doc explained a frozen wait-menu sentence like this: `GameMenuVM.IsMenuTextChanged`
compares the menu `TextObject`'s `Attributes`; `MBTextManager.SetTextVariable` writes a GLOBAL that
never lands there; therefore the text is structurally frozen and raising the refresh cadence cannot
help. Every individual claim in that chain is TRUE — and the conclusion is wrong.

The method's second check is `_menuTextAttributes.Count` (an `int`) against
`_menuText?.Attributes?.Count` (an `int?`). Our menu text is `new TextObject(text)` with no
attributes, so that comparison is `0 != null` — **always true** under C#'s lifted equality (verified
by compiling and running it, not by reasoning about it). `IsMenuTextChanged` therefore returns true
on every call, the menu re-renders every frame, and `.ToString()` re-resolves the global each time.

Nothing was frozen. The sentence never changed because `RefreshWaitText` ran only at menu init and
its one token was the commander's name. The proposed fix —
`args.MenuContext.GameMenu.GetText().SetTextVariable(...)` — is real, compiles, targets the right
instance, and would have changed nothing.

**The rule:** when a root cause is a chain of engine facts, verify the CONCLUSION against the
installed DLLs, not just the links. Degradation direction is the usual trap: "this comparison can't
see my change" and "this comparison always reports a change" produce opposite fixes from the same
premise. If the answer turns on a language rule (nullable lifting, NaN comparison, integer
overflow), compile it and run it — that is cheaper than a batch of wasted work.

### An approximation of an engine gate must say so, or it becomes a false authority (Enlistment, 2026-08-08)

`PlayerPresenceSnapshot.EncountersBlocked` reproduced `EncounterManager.HandleEncounterForMobileParty`'s
refusal conditions and cited the engine line number — but omitted a whole disjunct (a BESIEGING
party is refused unless `ShortTermBehavior == AssaultSettlement`) and flattened another (the
`MainParty && PlayerEncounter.Current != null` term is nested under
`!IsCurrentlyEngagingParty && !IsCurrentlyEngagingSettlement`, not top-level). It under-reports
sieges and over-reports encounters.

Harmless while nothing branches on it — it exists to make a log line legible — but the line-number
citation makes it read as authoritative, and the next person to need a real gate will reach for it.

**The rule:** a deliberate approximation of engine logic states that it is one, names what it
omits, and says what must be fixed before promotion to a decision input. A precise-looking citation
on an imprecise copy is worse than no citation.

### When you skip an engine initializer, audit what READS the field it would have set

Constructing an engine object through a bare constructor to avoid an initializer's side effects
leaves every field that initializer would have populated at its default. Verifying that the default
makes things INERT is only half the audit, inertness is what the field fails to *drive*. The other
half is what *reads* it, and a reader has no reason to guard a field the engine's own construction
path always fills.

- **Why missed:** `ArmyMembershipAdapter` uses `new Army(...)` rather than `Kingdom.CreateArmy`,
  because `CreateArmy` calls `Gather()` and would march the commander off the battlefield. The review
  confirmed the resulting null `AiBehaviorObject` keeps the army's siege and owner-change handlers
 inert (they all gate on `AiBehaviorObject is Settlement`) and wrote exactly that into the doc
  comment and the feature doc. Nobody grepped for readers. Five of the seven cases in
  `Army.GetLongTermBehaviorTextForAILeadedParty` cast and dereference it unguarded, reached from the
  map party tooltip (`MobileParty.GetBehaviorText`) and the kingdom Armies tab (`KingdomArmyItemVM`);
  `_aiBehaviorObject` is `[SaveableField(16)]`, so the crash survives every reload, and
  `Army.CheckInactivity` *decrements* the inactivity counter for a besieging leader, so the army
  never times out on its own either.
- **Prevent:** after choosing a bare constructor over an engine factory, list the fields the factory
 would have set and grep the engine for every READ of each, not just the writes and the gates. If
  any reader dereferences without a guard, the object must not outlive the narrow window it was
  created for. Pin it with a `[TestCategory("BindingVerification")]` test asserting the unguarded
  member still exists, so an engine bump that adds the guard tells you the workaround can relax.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #6.

### A field's unguarded readers are not confined to the class that declares it

Grepping the declaring type for reads of a field you are leaving at default finds the readers that
type owns. It does not find the ones in behaviours, view models, conversation conditions, or sibling
engine types, and those are usually the reachable ones, because they sit behind ordinary player
actions rather than internal ticks.

- **Why missed:** the review of TAOM's bare-ctor `Army` enumerated every read of `AiBehaviorObject`
  inside `Army.cs` and concluded the exposure was the map tooltip and the kingdom Armies tab. Two
  more readers lived elsewhere: `LordConversationsCampaignBehavior` (reads
 `Army.AiBehaviorObject.Name` gated only on `IsWaitingForArmyMembers()`, which is true FOREVER for
 a bare-ctor army, so talking to any lord in it is an unconditional CTD) and
  `MobileParty.CheckAiForMapChangeAndUpdateIfNeeded` (branches on the field being null, then
  dereferences it on that same branch). The first is reached by an action the feature's own menu
  offers.
- **Second half: check what WRITES the state you are reasoning from.** The same review argued
  certain switch cases were unreachable-with-a-null because the engine writes the objective whenever
  it sets that behaviour. True for every case but one: `SetPartyAiAction`'s `PatrolAroundPoint`
  branch sets `DefaultBehavior` without writing `AiBehaviorObject`. Reachability arguments built on
  "the engine always sets both" must be checked against the writer, not assumed from the readers.
- **Prevent:** grep the whole decompiled tree for the member name, not the declaring file, then
  classify each hit as guarded or not, and record the list in the feature doc so it is never
  re-derived. And prefer making the invariant a property of the OBJECT (seed the field) over
  enumerating the paths that could observe it violated; the enumeration is only ever as good as your
  grep, while the seed is true by construction.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #13.

### Heroes and prisoners cross parties only through engine Actions, never raw roster copy+clear

TroopRoster.AddToCountsAtIndex fires OwnerParty.OnHeroAdded/OnHeroRemoved, and Hero.OnRemovedFromParty
sets PartyBelongedTo = null UNCONDITIONALLY, regardless of where the hero was just added. A raw
copy-then-clear therefore re-parents the hero row and then nulls his party binding, and the desync
persists into the save. Regular troops are data; a hero row is an entity binding with unordered
side-channel callbacks. Use AddHeroToPartyAction / the captivity transfer actions.

**Why missed:** the source module did the raw copy and the port was faithful; no rule said
otherwise. **Prevent:** this rule; and in review, for every roster bulk move ask what vanilla does
at its own equivalent site.

**Source:** docs/reviews/rca-yotthani-camps-2026-08-23.md Class 2 (CRITICAL: refuge dismantle).

### A party attached to a MapEvent is engine-owned: never destroy, deliver from, or teleport it

Vanilla always detaches (MapEventSide = null) before DestroyPartyAction on its own parties.
Destroying a party mid-event leaves the event ticking over a removed party. A feature timer that
"completes" a party's job (delivery, timeout) must Continue while the party fights; defeat resolves
honestly through the party ceasing to exist. Corollary: IsRaid is the settlement-raid battle TYPE,
not "is being attacked": a field battle never sets it, so a raid-gated loss branch is dead code.

**Source:** same RCA, Class 2 + Class 6 (delivery-vs-MapEvent; the dead IsRaid input).

### A vanilla action dispatches events; enumerate the OTHER listeners before treating the call as a leaf

The design reasoned carefully about what `ChangePlayerCharacterAction.Apply` itself does and never asked what subscribes to the events it fires. Vanilla SandBox ships `HeirSelectionCampaignBehavior`, which snapshots the old main party's `ItemRoster` and the old hero's battle and civilian equipment on `OnBeforePlayerCharacterChanged` and adds both to the new main party on `OnPlayerCharacterChanged`. Two consequences, both invisible in our code: the throwaway character-creation hero's startup gear survives onto the taken-over lord, and on the adoption path our own roster transfer added items vanilla had already moved, doubling every stack.
- **Why missed:** every reviewer traced TAOM-internal data flow. This is vanilla-internal flow reacting to a TAOM call. `.claude/rules/csharp-architecture.md` "GameModel Cross-Entity Propagation" encodes exactly this instinct but triggers only on a `GameModel` override returning a per-entity value, and this feature has no GameModel.
- **Prevent:** for any vanilla `*Action` call, find the events it dispatches and read every subscriber before assuming the call is self-contained. `CampaignEventDispatcher` makes it mechanical: find the event, find its subscribers, read what they do. Treat this as the non-GameModel form of the cross-entity propagation rule.
- **Source:** docs/reviews/rca-player-switcher-2026-08-27.md finding 7 (#514; Codex P2).

### Subclassing a vanilla ViewModel inherits its unguarded constructor, not just its bindings

A picker row derived from `ClanPartyMemberItemVM` deliberately, so that an engine change removing it would break the build rather than blank a row. That base takes `(Hero, MobileParty)` and its constructor's first statement is `IsLeader = hero == party.LeaderHero;` with no null check. Wanderers have no `PartyBelongedTo` and shipped enabled by default, so the first wanderer threw inside the panel build, the attach patch's try/catch swallowed it, and the entire feature's UI silently never appeared.
- **Why missed:** the binding test asserted the base type was unsealed and had the expected constructor SIGNATURE. Nobody read the constructor BODY. Standards and API-compatibility agents both passed it correctly: the type exists, is unsealed, and its signature is unchanged.
- **Prevent:** before deriving from an engine VM for compile-time safety, read its constructor body for unguarded dereferences of arguments you may legitimately pass as null. Inheritance bought for a build-time gate is worth nothing if the base cannot accept your data. When you drop such an inheritance, pin the reason in a test so the "simplification" is not reintroduced.
- **Source:** docs/reviews/rca-player-switcher-2026-08-27.md finding 5 (#514; Codex P1).

### An early-return guard is evidence about the entity it names, not the category it belongs to

`BuyFoodInternal` opens with `if (mobileParty.IsMainParty) return;`. That was read once and generalised into "vanilla's auto food-buy never runs for the player", which then justified withholding food relief from player clans and was restated in a feature doc, a CHANGELOG entry, a doc-comment and a test comment. The caller, `TryBuyingFood`, has no clan gate at all, so every player-clan COMPANION party runs the auto-buy and starves exactly as an AI party does. `IsMainParty` is not "the player", and the parties the claim was used to reason about were precisely the ones it excluded.
- **Why missed:** the guard was read, the caller was not. Four artifacts then cited the same line number, so the repetitions read as corroboration when they were one unverified read copied forward. A deep-review agent recorded the claim while explicitly noting it had not re-verified it against the engine; that hedge was the signal and it was not acted on.
- **Prevent:** before turning a guard into a claim about a class of entity, open the CALLER and enumerate which members of that class actually reach the guard. And treat a claim repeated across N artifacts as one claim needing one verification, not N corroborations. A subagent's "not independently re-verified" is a request to verify, not a footnote.
- **Source:** docs/reviews/rca-ai-party-size-player-clan-2026-09-01.md finding 4 (#532).

### A doc that re-derives VANILLA behaviour is not documenting TAOM behaviour

`docs/features/clan-heraldry.md` traced the armour-tint chain correctly through `Mission.SpawnTroop`, `PartyBase.PrimaryColorPair` and `Clan.MapFaction`, cited three exact line numbers, and concluded that battlefield armour follows the KINGDOM colour. Every cited fact was true. The conclusion was false, because TAOM prefixes `Mission.SpawnAgent` and rewrites `ClothingColor1/2` from the party leader's clan with no `MapFaction` hop, and that prefix runs last. The doc stood for three months, and the same wrong conclusion was copied into a CHANGELOG entry and a cross-reference in a second reference doc.
- **Why missed:** the research question was "what does the engine do", and it was answered rigorously. Nobody asked the second question, "and what do we do to it". A decompile is only half the evidence when the repo patches the method in question.
- **Prevent:** before writing down what the engine does with a value, grep TAOM's own patch set for the method AND for the value. `grep -rn "MethodName" Main/Features/*/Hooks/` and `docs/reference/harmony-patch-registry.md` each answer it in one command. If there is a hit, the doc must say which writer wins and why, not just what vanilla does.
- **Source:** doc audit 2026-09-02, `docs/features/clan-heraldry.md` vs `Main/Features/BannerColorPersistence/Hooks/Mission_SpawnAgent_Patch.cs`.

### Two agents disagreeing about a merge is a question about WHICH LAYER merges first

Auditing TAOM's `banner_icons.xml`, one review concluded Native's palette wins a colliding `<Color id>` (citing `if (!_colorPalette.ContainsKey(key))` in `BannerManager`, first-writer-wins) and another concluded TAOM's wins. Both read real code. The guard is real but never fires: `MBObjectManager` merges every module's XML into ONE document first, and `BannerIcons.xsd` marks `BannerColors` `AlwaysPreferMerge` with `@id` unique, so `MergeElementAttributes` overwrites in place, last-writer-wins, with TAOM loading after Native. By the time `BannerManager` runs there is exactly one node per id, so `ContainsKey` is always false. 46 ids are affected, 15 of them referenced by a live `banner_key`.
- **Why missed:** the loop that looks like the merge is downstream of the merge that actually happened. Reading the consuming class is the obvious move and it is one layer too late.
- **Prevent:** for any "which module's data wins" question, resolve it at the XML merge layer (`MBObjectManager.MergeElements` plus the file's `XmlSchemas/*.xsd`), not at the consuming manager. It is settleable empirically: load `TaleWorlds.ObjectSystem.dll` and call `MergeTwoXmls` on the two real files, then read the merged node back. A rendered screenshot is also valid evidence and agreed with the empirical result here.
- **Source:** Gondor clan-colour pass 2026-09-02; `clan_empire_west_2` was briefly given Native's `FF2A5599` instead of TAOM's `FF30336B`.

### A `FindXxx` engine method may return a formatted ERROR object, not null

`GameTextManager.FindText` never returns null or empty for a missing entry. On a `TryGetText` miss it returns `new TextObject("{=!}ERROR: Text with id " + id + " doesn't exist! Variation: " + variation)`, which renders as that whole sentence. A guard written as `string.IsNullOrEmpty(text) ? fallback : text` around it is therefore dead code, and the fallback can never run. TAOM shipped exactly that guard on the career ability key chip; with a key Native has no `str_game_key_text` entry for (`InputKey.Extended` is one), the mission HUD would have displayed "ERROR: Text with id str_game_key_text doesn't exist! Variation: extended".
- **Why missed:** the guard was written from the method NAME plus an assumption about how a "find" behaves on a miss, and the body was never read. Vanilla's own `GameKeyOptionVM.RefreshValues` calls `FindText(...).ToString()` with no guard at all, so nothing in the surrounding code contradicted the assumption.
- **Prevent:** read the body before writing any null-or-empty fallback against an engine lookup, and prefer the `TryGetXxx` sibling where one exists (`GameTextManager.TryGetText` is public and has an honest success flag). Vanilla calling something unguarded is NOT evidence the unguarded call is safe: Native gets away with it only because it ships the strings for the whole standard keyboard, which is data coverage, not a contract.
- **Source:** #533 rebindable career ability key, 2026-09-03; RCA `docs/reviews/rca-career-keybind-2026-09-03.md` finding 2.

### Vanilla's own "can advance" predicate can pass an EMPTY menu straight into a throwing indexer

`CharacterCreationNarrativeStageVM.CanAdvanceToNextStage()` is `if (SelectionList.Count != 0) return SelectionList.Any(s => s.IsSelected); return true;`, so a narrative menu offering zero options reports that advancing is fine. `CharacterCreationManager.TrySwitchToNextMenu()` then opens with `SelectedOptions[CurrentMenu].OnConsequence(this)`, a dictionary indexer, which throws `KeyNotFoundException` because nothing was ever selected for that menu. An empty narrative menu is thus a latent vanilla crash, and any TAOM code that drives the chain programmatically inherits it in full.
- **Why missed:** the walk was designed around "select an option, then advance" as a matter of leaving `SelectedOptions` populated for the review stage, which is a data-shape argument. That framing makes selecting look like tidiness with a cosmetic downside if skipped, and hides that it is the only thing standing between a sparse culture's menu and a hard throw.
- **Prevent:** never treat an engine `CanXxx` predicate as a safety gate for your own call. Read what the guarded method does on the state the predicate admits, and re-derive the guard from that. When walking any engine state machine, the zero-option / empty-collection hop is the case to write first, and its abort must be a tested path rather than a comment.
- **Source:** Patch78 player-switcher career fast path, 2026-09-03; pinned by `NarrativeCareerFastPathServiceTests.SkipToCareerMenu_NoSuitableOptionMidChain_AbortsAndLogs`.

### A rule written from a crash must say which engine version it was verified against, and name the mechanism rather than a precedent

`.claude/rules/gui-ui.md` said adding to `MapInfoVM.SecondaryInfoItems` throws `IndexOutOfRangeException` in `GauntletMapBarGlobalLayer.HandlePanelSwitchingInput` through positional indexing. On the installed v1.4.8 that method is six `IsGameKeyReleased` branches with no collection access at all, and `SecondaryInfoItems` is referenced by `MapInfoVM` alone across every dump on the machine. The claim was read as fact on 2026-09-04 and nearly drove a rewrite of a working feature to cure a defect that does not exist. The same session justified an apply-timing decision as "the Patch62 reasoning"; Patch62 targets a root `bin` assembly and the new target lives in Native's module `bin`, so the analogy said nothing, even though the timing happened to be safe for a different reason (Native's `SubModule.xml` declares `GauntletUISubModule` from that DLL and TAOM loads Native `LoadBeforeThis`).
- **Why missed:** the rule recorded a crash and a mechanism but not the engine version it was seen on, so nothing in the engine-bump procedure could flag it as stale: `/verify-bindings` checks code bindings, not prose claims about engine behaviour. The precedent failure is the same shape one level down: a justification that names a precedent instead of the mechanism cannot be checked against anything.
- **Prevent:** when a rule, registry entry or comment asserts engine behaviour, name the method, cite the decompiled lines, and stamp the version and date. After an engine bump, grep `.claude/rules/` and `docs/reference/harmony-patch-registry.md` for the previous version string and re-verify each hit. Never justify by precedent name; state the mechanism the precedent relied on and confirm it holds for the new case.
- **Source:** deep-review of Patch79 tooltip diagnostics, 2026-09-04; RCA `docs/reviews/rca-tooltip-diagnostics-2026-09-04.md` findings F4 and F5.

### A verified paragraph does not verify the proper nouns inside it: name the enclosing method from the decompile, not from memory
When documenting an engine hazard, each type/method/field name is a separate assertion needing its own evidence, even when the surrounding prose was carefully verified. Patch82's doc comment, the feature doc and the harmony registry all named `MapEventSide.CheckSimulationSkillUpgrades` as the site of two unguarded `TroopUpgradeTracker` dereferences. The line numbers (:1050, :1056) and the described behaviour (an early `if (BattleObserver == null) return;` then two unguarded derefs) were exactly right; the method does not exist. The real enclosing method is `ApplySimulatedHitRewardToSelectedTroop`. A future crash-triage reader greps the name and finds nothing.
- **Why missed:** the author had just correctly read the dereference SITES and never scrolled up to the enclosing signature, then wrote a plausible name. This is the inverse of the usual fabrication trigger: `.claude/rules/evidence-over-claims.md` §C fires loudest when you know you are ignorant, and this happens when you feel informed. Proximity to verified truth is what makes the guess feel safe.
- **Prevent:** when a doc cites `Type.Method :line`, grep the method name in the decompile before shipping the sentence. One command, and it is the half of the claim a reader will actually navigate by. Cheap tell: if you can quote the body but cannot point at the line where the signature is, you have not read the signature.
- **Source:** docs/reviews/rca-map-event-observer-2026-09-06.md, #551. Caught by the deep-review compatibility agent decompiling `MapEventSide` in full rather than the cited lines.

### In a custom battle, shader coverage is roster membership, not spawn count
`MissionCustomBattlePreloadView.OnPreMissionTick` hands EVERY `CustomBattleCombatant.Characters` entry of every combatant to `PreloadHelper.PreloadCharacters`, which walks every battle equipment set, registers every item mesh, and calls `MetaMesh.PreloadShaders` per unique mesh before the first frame. The Battle Size option caps how many agents spawn; it does not touch what gets preloaded. The 2026-06-17 RCA assumed the opposite ("the engine caps render size, so not every troop compiles") and deferred a fix that was never built, while the real defect was the 3,000-per-side roster cap with soldiers added twice, which overflowed on a 4,600-plus roster and dropped TAOM's own characters because vanilla enumerates first. Two corollaries: adding a character twice buys nothing (the preload dedupes meshes), and a party under 20 entries keeps `CanPlayerSideDeployWithOrderOfBattle()` false, so deployment auto-finishes without the Order of Battle screen (and, in Custom Battle, the base `OrderOfBattleVM`'s `SaveConfiguration()` is empty, so no profile is written on either path; a first draft claimed the opposite from the campaign subclass).
- **Why missed:** the limitation was recorded from a plausible model of the engine instead of from `PreloadHelper`; nobody grepped the mission's view list for what it preloads. A recorded-and-deferred limitation reads as understood, which is exactly when it stops being checked.
- **Prevent:** before capping or batching anything that feeds a mission, read the mission's `[ViewMethod]` list and its `MissionLogic` set for the preload path and ask what it iterates. Log the roster arithmetic (`loaded k of k ids, unresolved, skipped`) so a drop is a WARNING line, not a user report.
- **Source:** #560, 2026-09-11; `Native__TaleWorlds.MountAndBlade.View.cs:26748-26772` and `:3483-3491` (v1.4.8 dump); `docs/reviews/rca-shaderprecompilation-2026-06-17.md` finding 5.

### Attribute an engine side effect to the subclass the mission actually constructs
`OrderOfBattleVM.SaveConfiguration()` is an empty virtual in the base class; the SandBox subclass is the one that writes the player's Order of Battle profile. Custom Battle constructs the base VM (`CustomBattleViews`: `new OrderOfBattleVM()`), so the "force-finishing deployment writes a junk profile" claim that justified part of the #560 battle shape was false for the mission in question. The shape was still right, for the other reason (the deployment view would wait for a click nobody makes), but a false rationale in three docs and two comments is the kind of thing a future reader builds on.
- **Why missed:** the pre-implementation engine-verification agent reported the side effect from the campaign subclass; the orchestrator verified the gate (`OnDeploymentFinalized(bool)`) but not the callee's body in the concrete VM, and relayed the claim into the docs (`.claude/rules/evidence-over-claims.md` A.4). The deep-review compatibility agent then verified the same gate.
- **Prevent:** when a claim rests on a virtual or overridable engine member, find which concrete type the mission's view or logic list constructs (`[ViewMethod]` list, `OpenXxxMission` behavior array, `AddModel` call) and read THAT body. A gate being false is not the reason a side effect is absent if the side effect never existed on that path.
- **Source:** Codex adversarial pass on #560 (GPT-6-Astra, ultra), finding 6; `docs/reviews/rca-shader-precompile-reenable-2026-09-11.md`.

### A Stop order holds each rider where it stands; shape a formation with a Move
`MovementOrder.MovementOrderStop` is `MovementStateEnum.StandGround` (`MovementOrder.cs:143-144`, v1.4.8), and for StandGround `Formation.GetOrderPositionOfUnit` returns `unit.GetWorldPosition()` (`Formation.cs:1262`): each rider's target is its own position, and the arrangement slots that `SetPositioning` just laid out are never consulted. A `Move` is `Hold`, whose per-unit target is the arrangement slot (`Formation.cs:1258-1259`), and `MovementOrder.OnApply(Move)` calls `SetPositioning(position)` with the position only, so a preceding `SetPositioning(position, direction, spacing)` keeps its direction and spacing. SmartCavalryAI v1 issued `SetPositioning` then Stop to "form a line" and its reform; riders froze in place both times, which players reported as "cav stop in the middle of the enemy".
- **Why missed:** "Stop" reads as "hold the formation here", and the order name was taken as its semantics. Nobody opened `GetOrderPositionOfUnit`'s switch on `MovementState`, and the adapter test surface (a mock) could not show that the line never formed.
- **Prevent:** before issuing any `MovementOrder` to shape or place a formation, read `MovementOrder.MovementState` for that order and the matching branch of `Formation.GetOrderPositionOfUnit`; the branch tells you where each unit will actually go. To read where the engine is driving a unit under a Hold order, prefer `Formation.Arrangement.GetWorldPositionOfUnitOrDefault(unit)` over the public `GetOrderPositionOfUnit`, which is prefixed by MixedFormations' Patch30, routes detached units to their detachment frame, and falls back to the unit's own position (distance zero) when the slot is off the navmesh.
- **Source:** docs/reviews/rca-smart-cavalry-2026-09-13.md, #586. Repeated in the command trial's duel wall (Shield Wall, then a stop):
  docs/reviews/rca-duel-wall-2026-12-04.md. Since then `FormationStopOrderGateTests` fails on a stop order beside an arrangement or a
  positioning call in one block.

### A deleted Agent is a live handle to whoever inherits its index: never key mission state on Agent.Index
`Agent.State`, `IsActive()`, `IsFadingOut()`, `Position`, `MovementVelocity`, `ActionSet` and `SetActionChannel` all go through native pointers captured in the constructor (`Agent.cs:1529-1533,1566-1571`, v1.4.8); `Mission.OnAgentDeleted` (`Mission.cs:2972-2985`) sets `Deleted`, nulls `Team` and drops the object from `_allAgents`, then the engine hands the index to the next agent it builds. From that point the dead managed object reads and writes the new occupant while `Monster`, `Name`, `Character` and `Team` describe the old one. `MissionAdapterFactory` cached adapters by index, so a reinforcement horse in a dead warg's slot was served the warg's adapter, `IsWarg()` said yes, a warg tree went onto the horse, and the engine logged `as_horse does not contain act_warg_attack_running` in the second a player's game froze (#592). When a live warg inherits a dead agent's slot the aliasing is invisible, because the pointers hit the right slot; that is why the feature looked correct for five months and why the June "IsHuman/IsMount inverted off the freed native struct" crash was filed as teardown timing.
- **Why missed:** the April 2026 Codex HIGH on this cache named cross-mission reuse and was fixed with a mission-end clear; the intra-mission case was written down in `mount-despawn.md` five months later and routed around rather than fixed in the store every creature feature shares. A recorded-and-avoided hazard reads as handled.
- **Prevent:** identity for a mission-scoped engine object is the object reference (`Agent.GetHashCode` is the per-mission creation index; no `Equals` override). Any store keyed by `Agent.Index` evicts in `OnAgentDeleted` and logs the first reuse it sees, so the engine fact is proven in every battle log. A handle held across frames answers `IsActive()` only while `Mission.FindAgentWithIndex(agent.Index)` still returns that object, and `RegisterBlow` addresses agents by index, so the blow chokepoint asks the same question. Before any creature `SetActionChannel`, ask `MBActionSet.CheckActionAnimationClipExists`; a clip requested on the wrong monster is the tell that a handle is stale. When a hazard is documented as "avoided here", grep for every other consumer of the same store the same day.
- **Source:** docs/reviews/rca-warg-clip-on-horse-2026-09-13.md, #592; player logs `taom_debug_2026-09-13_17-53-44.log` and `rgl_log_27236.txt`.

### Agent.Tick runs on the engine's asynchronous AI thread in single-player: an AgentComponent must not register blows or touch mission collections
`MissionState.TickMission` passes `asyncAITick: true` on the normal single-player path (`MissionState.cs:201`, v1.4.8); `Mission.OnTick` runs every behavior's `OnMissionTick` on the main thread, then `TickAgentsAndTeamsAsync`, and native calls back `Mission.TickAgentsAndTeams` (an `[MBCallback]`) on another thread, which runs `Agent.Tick` and every `AgentComponent.OnTick` there while the main thread finishes the frame; the next `OnPreTick` spins in `WaitTickCompletion` until that callback ends. TAOM's creature trees lived in a component's `OnTick`, and the spider's tree registered blows from it (`TakeDamage` -> `Mission.RegisterBlow` -> `HandleBlow` -> `Mission.OnAgentHit` -> `Die` -> `OnAgentRemoved`), so the engine's hit pipeline and `BehaviorTreeMissionLogic`'s dictionaries ran on that thread against the engine's `OnAgentRemoved` callbacks (`DisposeTree` -> `trees.Remove`). Corrected 2026-09-22 (#634): this said "the main thread's"; native raises `OnAgentRemoved` on the thread it chooses, and a v1.4.8 player log caught it off the main thread. A `Dictionary` read racing a `Remove` can spin forever; the async tick never completes; the main thread waits; the worker pool spins: two player freezes with no exception, no allocation and the process alive (#592). Vanilla never calls `RegisterBlow` from managed code, and its AI components touch only AI state from that tick. The warg, whose damage runs in a bone check from `OnMissionTick`, never froze.
- **Why missed:** the May 2026 change that removed the manual main-thread tick ("2x ticks per frame") kept the engine-driven one, on the assumption that where the engine ticks a component is where mod logic belongs. Nobody opened `TickAgentsAndTeamsImp` to see which thread runs it. The June spider crashes (AV reading 0x3, a horse "mid-teardown") were filed as geometry and bone-index faults; both are also what a data race across two threads looks like.
- **Prevent:** creature and combat logic ticks from `BehaviorTreeMissionLogic.OnMissionTick` (or any `MissionBehavior.OnMissionTick`), never from `AgentComponent.OnTick`/`OnTickParallel`. Anything that registers a blow, plays an action on an agent, or reads a TAOM collection the engine's callbacks write goes through `MissionThreadGuard.NoteCall`, which logs once per site when it runs off the marked thread. Before moving logic into any engine-driven callback, decompile the caller chain up to the thread that invokes it: `[MBCallback]` methods are entered from native, and native decides the thread.
- **Source:** docs/reviews/rca-warg-clip-on-horse-2026-09-13.md, #592; player logs `taom_debug_2026-09-13_20-36-14.log` and `rgl_log_3936.txt`.

### When a defect class is found, hunt the class across the repo the same day; a hazard documented as "avoided here" is not fixed
#592 was one instance of two classes: a store keyed by `Agent.Index` outliving the agent, and mission logic running on the engine's asynchronous tick. A three-reviewer audit of `Main/` the same day found nine more sites of the same two classes (#595): a formation slot map keyed by index and never evicted, a buff-restore closure subtracting by a captured index, a howdah machine following a dead elephant's handle, a dread tracker pruning on the engine's `IsActive()`, a stance store mutated from the async tick behind a team filter, a buff tracker with no lock behind a native callback, an unguarded listener dispatch inside the engine's own unguarded callback loops, six unguarded `OnAgentBuild` bodies inside `Mission.SpawnAgent`. Two of them had been written down before as things to avoid (`mount-despawn.md` for index reuse, Patch35's own comment for the async tick) and left in place elsewhere.
- **Why missed:** the fix was scoped to the instance in the log. Each earlier sighting was recorded next to the feature that dodged it, not applied to the store the other features shared, and the reviewer prompts asked about neither handle lifetime nor thread placement.
- **Prevent:** after an RCA names a mechanism, grep for the mechanism, not the symptom, and file every hit before closing the issue. `/deep-review` Agent 5 rule 5e now asks both questions of every mission-time changeset. `.claude/rules/csharp-architecture.md` "Mission-scope agent handles and the engine's threads" and `.claude/rules/harmony-patches.md` "Which thread runs your target" carry the facts; `AgentSlotIdentity.IsCurrentOccupant` and `MissionThreadGuard.NoteCall` are the two helpers every new holder or off-thread write uses.
- **Source:** docs/reviews/rca-warg-clip-on-horse-2026-09-13.md (Audit section), #592, #595.

### An engine callback runs on its caller's thread, and the caller can be the asynchronous agent tick
`MissionBehavior.OnAgentPanicked` looks like every other mission callback. On v1.4.8 it is a plain managed call from `CommonAIComponent.Panic`, which `CommonAIComponent.OnTick` makes inside `Agent.Tick`, inside the asynchronous agent tick (`CommonAIComponent.cs:119-135`, `Mission.cs:6708-6714`); `OnAgentFleeing`, its twin, comes from `MissionAgentPanicHandler.OnPreMissionTick` on the main thread. The tree logic's `OnAgentPanicked` read its listener map off the main thread while the main thread wrote it. Found by Codex (review 109) after two deep-review passes and a hand-built thread map had called the class main-thread-only.
- **Why missed:** the thread map was built from `Mission.OnTick` and the native `[MBCallback]`s, and a managed `public void OnAgentX` on `Mission` was assumed to be one of them. Nobody opened the callers of the thirteen overrides.
- **Prevent:** for every `MissionBehavior` override a class implements, grep the decompile for the `Mission.OnX(` caller and write its thread next to the override; when the caller is an `AgentComponent` tick, a `Team` or `Formation` tick, or unknown native, the override asks `MissionThreadGuard.IsOnMainThread` and parks itself (`DeferredCallbackQueue`) for the next `OnMissionTick`. The thread map in `.claude/rules/harmony-patches.md` carries both rows.
- **Source:** `docs/reviews/raw/codex-adversarial-creature-handles-2026-09-13.md` O1; `docs/reviews/rca-warg-clip-on-horse-2026-09-13.md`; #595.

### `Hero.IsAlive` is `!IsDead`; name a state flag for the rule it enforces and derive it from the state enum
The clan-leadership repair's "dead" guard read `Hero.IsAlive` and the service doc said "dead or disabled". On v1.5.3 `IsAlive => !IsDead` (Hero.cs:319), so a `Disabled` or `NotSpawned` main hero passed the table and would have reached `ChangeClanLeaderAction.ApplyInternal`, whose own party guard lists prisoner, fugitive, released and traveling and nothing else. `CharacterStates` has six values; a flag that admits some of them has to say which.
- **Why missed:** the flag was named after the first engine boolean whose name matched the intent, and the state table was enumerated from the states the author expected rather than from the enum. Low reachability made it easy not to think about.
- **Prevent:** when an adapter exposes a bool that gates a mutation, name it for the rule (`IsHeroInPlay`, not `IsHeroAlive`), build it from the state enum (`IsAlive && !IsDisabled && !IsNotSpawned`, or the positive list), and write the admitted states into the doc comment. When reviewing a state table, enumerate from the engine enum first and diff against the code; `/deep-review` Agent 5 rule 5 caught this only because it did exactly that.
- **Source:** docs/reviews/rca-player-switcher-clan-leadership-2026-09-15.md finding 1, #550.

### Before replacing an engine list wholesale, grep the WHOLE dump for its writers
The culture doctrine calls `Team.ClearTacticOptions()` and re-adds its own set at `EarlyStart`. The research had read every `AddTacticOption` in `MissionCombatantsLogic.EarlyStart` and the `TeamAIComponent` surface, and concluded that was the list. `SandBox.Missions.MissionLogics.MissionCaravanOrVillagerTacticsHandler.EarlyStart` also adds a `TacticDefensiveLine` for a caravan or villager side regardless of skill, runs before TAOM's `EarlyStart`, and was swept away by the clear.
- **Why missed:** the writer lived in a module assembly (`SandBox.dll`), not in `TaleWorlds.MountAndBlade`, and the grep stopped at the type that owns the list.
- **Prevent:** when TAOM clears or replaces a collection the engine owns (a tactic list, a behaviour list, a template list), grep every assembly in the dump for the mutator's name before deciding what the list contains, and either preserve the other writers' rows (`CaravanTacticsRule` + `TacticRoster.Build(..., ensure)`) or state in the feature doc that they are dropped and why.
- **Source:** `docs/reviews/rca-culture-doctrine-2026-09-16.md` finding 5 (engine-fidelity agent), #608.

### Mirror the engine's own partition rule, not the nearest public helper
To decide which parties count toward the player's ally team, the doctrine used `MissionCombatantsLogic.SupportsAllyTeamOnPlayerSide(out ally)`, which is public and returns the FIRST non-commanded party with troops. The engine places every troop by `Mission.GetAgentTeam` (`Mission.cs:5233-5240`): on the player's side a troop lands on the ally team iff its origin is neither under the player's command nor in the player's army. With two allied lords the second one's troops fought on the ally team while their culture and Tactics skill were counted into the player team.
- **Why missed:** the helper's name described the question being asked, it was public, and the design critique had recommended it. Nobody opened the engine's consumer of the same decision.
- **Prevent:** when a TAOM rule must agree with how the engine assigns, groups or partitions something, decompile the engine's consumer (the method that performs the assignment) and apply its predicate per element; a public accessor that returns one element is a convenience for the engine's own UI path, not the rule.
- **Source:** `docs/reviews/rca-culture-doctrine-2026-09-16.md` finding 3 (data-flow agent), #608.

### An engine query named for the threat is scoped by its own facing clause and its one formation: read the delegate, not the name
`FormationQuerySystem.IsUnderCavalryChargeFromFront` evaluates only `ClosestSignificantlyLargeEnemyFormation` and returns true only when that formation is cavalry, rides at us, arrives within 15 s, AND we already face it within about 41 degrees or stand in a circle or square (`FormationQuerySystem.cs:646-663`). The anti-cavalry brace read it as "a charge is inbound"; a horse round a flank behind an infantry screen never tripped it and the wall took the charge in ShieldWall.
- **Why missed:** the delegate was read for its cache period and its ETA rule; "from front" was read as the charge's front. The name matched the feature's need, so the scope was assumed.
- **Prevent:** before using a cached engine query as a decision input, list its inputs (which formation, which facing, which arrangement) against the cases the decision must cover. When the query is narrower, write the pure test over the same geometry without the clause (`CavalryThreat`). (The OR with the engine query lasted one review: the engine query has no distance and one formation, and the engagement slice of 2026-09-17 reads the scan alone, gated by distance, class and size.)
- **Source:** `docs/reviews/rca-culture-doctrine-phase-c-2026-09-17.md` finding 4, #608.

### A formation routed into a class of its own is folded by every tactic that does not own it; the engine's exemption is `enforceNotSplittableByAI`
`GetAgentTroopClass_Override` put the Harad mumakil into `HeavyCavalry`; only `TaomTacticMumakVanguard` kept that slot apart in its split. Every other tactic on the team, the nine vanilla wrappers included, runs a 1/1/2/1 consolidation on its first tick and merged the mumakil into the cavalry for good. `SplitFormationClassIntoGivenNumber` skips a formation whose `IsAIOwned` is false (`TacticComponent.cs:243`), and `Formation.SetControlledByAI(true, enforceNotSplittableByAI: true)` is the engine's way to say that for an AI formation (`Formation.cs:326-347`); the flag is read by nothing else in the field. `SetControlledByAI` returns early on an unchanged control flag, so set it by toggling control off and on while the formation is still empty.
- **Why missed:** the routing seam and the vanguard split were designed as a pair; the other tactics sharing the team were out of the picture.
- **Prevent:** anything that makes a formation special (a routed class, a reserved slot) is enforced at the engine level the consolidation reads, not inside one tactic. Grep `IsAIOwned`, `IsSplittableByAI`, `_enforceNotSplittableByAI` before inventing a TAOM-side guard.
- **Source:** `docs/reviews/rca-culture-doctrine-phase-c-2026-09-17.md` finding 6 (lifecycle and engine agents), #608.

### Constants lifted from a vanilla path the engine has disabled carry the bugs nobody hit
`BehaviorTacticalCharge` carries a charge-through, ride-out, reform machine and short-circuits cavalry past it (`:149-153`), so its constants (a 20 to 50 m stop distance, a 30 m contact distance) have only ever run for infantry. Copied for horse, a reform point at 20 m sat inside the 30 m contact test and every reform that began inside 30 m ended on its first tick.
- **Why missed:** "vanilla wrote it" stood in for "vanilla ran it". Each constant was checked against its source line; the two were never checked against each other.
- **Prevent:** when lifting a machine from a path the engine does not exercise for your case, write the invariant between its constants (here: the floor exceeds the contact threshold) as a test before the first battle, and prefer a derived threshold (half the stop distance) to a second absolute.
- **Source:** `docs/reviews/rca-culture-doctrine-phase-c-2026-09-17.md` finding 3, #608.

### A battle mount has no Origin and no Character: route every identity read, and every per-charge property, through the mount/rider pair on purpose
`Mission.CreateHorseAgentFromRosterElements` builds the horse with `CreateAgent(..., characterObject: null)` (v1.5.3 `Mission.cs:4611`) and no `Origin`, so `mount.Character`, `mount.Origin`, and everything hanging off them (`Culture`, `HeroObject`) are null on every battle mount. Vanilla's own `UpdateHorseStats` reads `agent.RiderAgent.Character` for the Riding skill for exactly this reason. The inverse holds for the charge property: the engine reads `MountChargeDamage` off the MOUNT per hit (`AttackInformation.cs:342`, and `ChargeDamageCallback`'s attacker is the horse, `Mission.cs:6103`), so a multiplier written onto the rider's driven properties is never read. #610 shipped the per-culture charge multiplier keyed on the mount's `Character` (always 1.0) with a comment and a doc asserting the mount's Character was its rider's; the same rule, for `Origin`, had been written on 2026-06-26.
- **Why missed:** an engine identity fact was stated from memory into a comment and a doc, never against the constructor path; the same file's `GetEffectiveMaxHealth` already hopped `RiderAgent`, and the tests passed strings to the service so no test could reach the sealed `Agent`. Second occurrence of the class.
- **Prevent:** for any read on an agent that may be a mount, decide which half of the (mount, rider) pair holds the value by decompiling the ENGINE'S consumer or constructor, write that decision in the code comment with the line, and pin the hop at the IL level (`IlCallScanner`: `get_RiderAgent` must appear) since `Agent` is sealed. Treat "returns null for a mount" as the universal case in the tests, not an edge case.
- **Source:** `docs/reviews/rca-cavalry-charge-2026-09-17.md` findings 1 and 8, #610; `rca-career-phantom-passives-2026-06-26.md` finding 1.

### `Team.FormationsIncludingEmpty` is eight slots; the engine's own enemy walks use the ten of `FormationsIncludingSpecialAndEmpty`
`Team.Initialize` builds ten formations (`Team.cs:279-290`): eight regular classes in `FormationsIncludingEmpty` plus General (8) and Bodyguard (9) only in `FormationsIncludingSpecialAndEmpty`. `Formation.CacheClosestEnemyFormation` (`Formation.cs:1496-1519`) and `TeamQuerySystem.MedianTargetFormation` walk the ten; `GeneralsAndCaptainsAssignmentLogic` fills the bodyguard in an ordinary field battle. A TAOM scan of enemy formations on the eight-slot list could not see a lord's mounted escort as a target or a threat.
- **Why missed:** the tactic base uses the eight-slot list for its OWN formations, as vanilla tactics do, and the name reads as "all of them".
- **Prevent:** for anything that enumerates ENEMY formations, use the list the engine's own closest-enemy walk uses, and say so in the comment. Own-team splits and snapshots stay on the eight.
- **Source:** `docs/reviews/rca-culture-doctrine-engagement-2026-09-17.md` finding 3 (engine and logic agents), #608.

### A distance rule for a formation carries a time: check it against the form-up the response needs
"Square up when horse come within X" was cut at 40 m. Horse cover 40 m in 3 to 4 s (`SandboxAgentStatCalculateModel.cs:1266-1271`); a line takes 8 to 12 s to become a square (the feature's own `RaceTunables`); vanilla's charge query fires at ETA < 15 s. The rule was right in shape and wrong by a factor of three, and a 3 s release under the same form-up time let a cycling eored flip the wall every 3.5 s.
- **Why missed:** the number came from the picture of a charge in the log, not from the time the response takes.
- **Prevent:** every distance threshold on a formation behaviour is written next to the speed that crosses it and the time the response needs, with the entry and exit at different distances (hysteresis) when the trigger can cycle. Read the engine's own threshold for the same decision first.
- **Source:** `docs/reviews/rca-culture-doctrine-engagement-2026-09-17.md` finding 1 (logic agent), #608.

### An engine field with the right name may be corrected in a local one call earlier, and a capped engine value is set through the engine's own producer
`AttackCollisionData.DamageType` is the struct's raw kind; `MissionCombatMechanicsHelper.GetAttackCollisionResults:200` computes a corrected local (bare hand, off-attach-bone, kick or bash, fall, horse charge become Blunt) and never writes it back, then `Mission.GetAttackCollisionResults` hands the same uncorrected struct to `AgentApplyDamageModel.CalculateDamage`. A model that keys a "blunt resistance" pip on the raw field misses a trample. Likewise `Agent.SetWeaponAmountInSlot` sets an amount the engine caps at `ModifiedMaxAmount` everywhere else (pickups merge only up to it, `Agent.cs:3496`); vanilla's extra-ammo perks raise the max with the amount through `MissionEquipment.SetAmountOfSlot(slot, amount, addOverflowToMaxAmount: true)` in `InitializeMissionEquipment`, before build. The career ammo refill used the wrong setter for three months.
- **Why missed:** the field and the setter both existed with the expected name and type; nobody read the engine's own consumer of the field or its own producer of the value. Third instance of the class in one day (#611: a property written where nothing reads it; #613: a value read where the engine reads a corrected copy, and a value written where the engine caps it).
- **Prevent:** before keying on an engine value, find where the ENGINE reads it on that path and read that, and before writing an engine value, find how the ENGINE writes it for the same effect (a vanilla perk that does the same thing is the best map) and use that seam. A public helper vanilla uses for the rule (`IsCollisionBoneDifferentThanWeaponAttachBone`) beats a re-implementation.
- **Source:** `docs/reviews/rca-career-perks-2026-09-17.md` findings 4 and 5, #613.

### `CustomAttacksUtils.TakeDamage` bypasses armor: a creature's damage band is a post-armor number
It sets `blow.InflictedDamage` directly with `DamageCalculated = true`, so the engine skips the armor step. Measured
2026-09-18: 976 war ram head-butts on Armored Trolls averaged 23.1, exactly the raw 18-28 roll, and the goats floored
level-51 trolls all battle.
- **Why missed:** the band was set beside weapon swings quoted BEFORE armor (a mid-tier sword 25-35), which reads as
  weaker than a sword while landing every point.
- **Prevent:** compare a band routed through `TakeDamage` with weapon damage after armor, and say so next to the
  constant. Applies to every caller: elephant and mumakil tramples, the war ram, warg and spider bites, signature strikes.
- **Source:** #618, 2026-09-18 Custom Battle logs; `Main/Features/AdvancedCombat/CustomAttacksUtils.cs`.

### Read a range check's body before quoting its bounds
`Agent.IsInBeingStruckAction` tests `MBMath.IsBetween(type, StrikeBegin, StrikeEnd)` with 48 and 52, and a 2026-08-28
review wrote that anything from 48 to 52 reads as being struck, so `actt_mount_strike` (52) "sits inside the band".
`IsBetween` is half-open (`value >= min && value < max`): 52 is outside. The claim went into a lesson, two handbook
pages, the creature authoring guide and a CLAUDE.md trap row before an engine review read the body (2026-09-18).
- **Why missed:** the constants are named Begin and End, which reads as inclusive, and the reviewer reasoned from
  the names; a finding that passed review then gained authority with every copy.
- **Prevent:** before stating that a value falls inside or outside an engine range, open the comparison's body
  (`MBMath.IsBetween`, `MathF.Clamp`, a hand-written `<`/`<=`) and quote the operator. Treat a band quoted in a
  lesson as a claim to re-check, not a fact, when it decides a design.
- **Source:** `docs/reviews/rca-creature-collision-review-2026-09-18.md` finding 3; `TaleWorlds.Library.MBMath.cs`.

### An engine rule cited with a version is a claim about that version; re-read it on the installed DLLs before building on it (#617, 2026-09-18)
`taom_schema.py`'s `SKILL_TEMPLATE_SHADOWS_SKILLS` (replaced by `SKILL_TEMPLATE_MISMATCH`, #626) said a `skill_template` makes the inline `<skills>` block unreachable, citing "v1.4.8, BasicCharacterObject.cs:337-358". True on 1.4.8 (`if (mBCharacterSkills == null)` around the inline read). On the installed 1.5.3, `Deserialize` copies the template into a fresh `MBCharacterSkills` and then applies the inline rows, so an inline row overrides. #617's first review built a refusal on the old rule; the second review's engine lens caught it.
- **Why missed:** the rule came from a validator comment, not a decompile, and the engine bumps to 1.5.x re-verified signatures, not the behaviour claims the validator and the tools state.
- **Prevent:** when a rule you are about to rely on names an engine version, and it is not the installed one, open the installed body (`pwsh tools/taom-src.ps1 path <Type>`) before building on it. When the behaviour moved, say both versions in the text (the patreon branch still ships 1.4.8).
- **Recurrence, the prose half (#626, 2026-09-19):** the same flip was fixed in the DATA on 2026-09-14
  (`331032a1` re-synced every lord's inline rows) while the 1.4.8 sentence lived on for five days in the
  commit gate, the `/lord-skills` skill, five handbook chapters, a feature doc, a writer
  (`rebalance_lords.py --apply`) and a report. When an engine rule flips, grep the docs, skills and
  tools for the old sentence ("ignored", "documentation only", "dead", "pick one") and list every
  writer and reader of the field, not only the data. Source: `docs/reviews/rca-skill-template-parity-2026-09-19.md`
  findings 4 and 6.
- **Source:** `docs/reviews/rca-ranged-rebalance-second-review-2026-09-18.md` finding 3; `TaleWorlds.Core.BasicCharacterObject.Deserialize`.

### An agent spawned beside the troop supplier needs its own origin, never a supplier-backed one (#627, 2026-09-19)
The howdah crew were built with `AgentBuildData.TroopOrigin(mahout.Origin)`. In a campaign battle that is a `PartyGroupAgentOrigin`, which latches per instance: the first crew casualty went through its `SetKilled`, removing the Harad elephant rider from the party roster while he still rode, moving the troop supplier's `NumRemovedTroops` (so `MissionBattleSideSpawnContext.NumberOfActiveTroops` read a lost unit and a side could be declared beaten while its elephant fought), and the crew's hits paid the rider XP. A null origin is no escape: `BattleObserverMissionLogic.OnAgentBuild` reads `agent.Origin.BattleCombatant` unguarded.
- **Why missed:** the spawn was parked code, re-enabled by removing a comment, and the flip was reviewed as a flag rather than as the path it switches on. The June port also deviated from its own reference (ADOD_Beasts built a fresh origin per crewman).
- **Prevent:** an agent the troop supplier did not spawn gets a per-agent `IAgentOriginBase` whose casualty and score calls do nothing and whose `BattleCombatant`, colours and command forward to the parent's (`HowdahCrewAgentOrigin` is the pattern, unit-tested with `Substitute.For<IAgentOriginBase>()`). Grep every `TroopOrigin(` for an origin that came from another agent.
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md` (delta addendum), #627; `PartyGroupAgentOrigin.cs:117-128`, `MissionBattleSideSpawnContext.cs:51`.

### Find an agent's party through `origin.BattleCombatant as PartyBase`, never by switching over origin classes (#741, 2026-10-06)
`RefugeDamageHooks` (from #507) switched on `PartyAgentOrigin` and `PartyGroupAgentOrigin`, so the howdah and mumak crews, whose own origin classes forward `BattleCombatant` to the mahout's or rider's (the lesson above), got no refuge reduction. Every vanilla party origin returns its `Party` from `BattleCombatant` (v1.5.4 `PartyAgentOrigin.cs:48`, `PartyGroupAgentOrigin.cs:31`, `SimpleAgentOrigin.cs:127`), and so does BannerlordCoop's `CoopAgentOrigin`.
- **Why missed:** the producer side was written down on 2026-09-19 and the consumer side was not, so the gap, recorded in `elephant.md` the same day, stayed open 17 days.
- **Prevent:** resolve an agent's party with `(origin?.BattleCombatant as PartyBase)` (the parent damage model's idiom), and for a mount use its rider's origin. A switch on origin types is the smell, unless excluding an origin is the point: `BannerColorPersistence`'s `Mission_SpawnAgent_Patch` keeps its switch on purpose, so every BannerlordCoop battle troop (`CoopAgentOrigin`, puppets included) keeps its faction colours (#746 review).
- **Source:** `docs/reviews/rca-refuge-crews-creature-allies-2026-10-06.md`.

### In OnAgentBuild the gear an agent wears is `agent.SpawnEquipment`, not `Character.Equipment` (#627, 2026-09-19)
`Character.Equipment` is the troop's default (first) roster; `Mission.SpawnAgent` rolls a battle roster, stores it with `InitializeSpawnEquipment` before `OnAgentBuild`, and builds the mount from that roster's Horse and HorseHarness. A gate that reads the character's equipment answers for a roster the agent may not be wearing.
- **Why missed:** the troop had one roster, so both reads agreed and nothing failed.
- **Prevent:** read `agent.SpawnEquipment[slot]` in any build-time gate about what the agent carries or rides.
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md` (delta addendum), #627; `Mission.cs:4114`, `:4309`, `:4324-4328`.

### A hand-built `AgentBuildData` gets none of what `Mission.SpawnTroop` adds (#627, 2026-09-19)
The crew builder set team, position, direction, origin and formation. Vanilla's `GetAgentBuildDataToSpawnTroop` and `SpawnTroop` also set the banner, both clothing colours, `NoHorses`, and call `WieldInitialWeapons()` after the spawn; without them the crew wore the builder's default colours (which TAOM's colour persistence also skipped) and might stand with nothing in hand.
- **Why missed:** the builder was written from what the spawn needed to work, not from what vanilla does to every troop.
- **Prevent:** when spawning outside the troop supplier, open `Mission.GetAgentBuildDataToSpawnTroop` and `Mission.SpawnTroop` and match their builder calls and post-spawn steps, or say in a comment why one is left out.
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md` (delta addendum), #627; `Mission.cs:4467-4476`, `:4534-4537`.
- **Recurred 2026-09-23 (#643, `docs/reviews/rca-elk-delta-2026-09-23.md` F1), on a struct:** `CustomAttacksUtils.TakeDamage` builds its `CombatLogData` with the constructor, which sets `DamageType = Blunt` (`CombatLogData.cs:385`). Vanilla overwrites the field only in `MissionCombatMechanicsHelper.GetAttackCollisionResults` (`:200`), which a synthetic blow never runs, so every creature blow logged Blunt for four months while a comment said the log read the collision data. The rule covers structs too: for each field the consumer reads (`GetLogString`, `:202`), find where vanilla writes it, and write it yourself when that code is skipped.

### Carrying an agent by writing its position every frame stops it fighting

A seated agent settles about 0.10 m from where you put it. Correct that every frame and the engine reads the
difference as real movement: TAOM's howdah archers reported 30 m/s with the elephant standing still and their own
legs stopped, and no bow draw ever completed. They drew to 85 percent of the action and re-nocked about once a
second, at every range, for nine in-game rounds. A deadband wider than the settle fixed it outright: velocity fell
to 0.00 standing and the mount's own speed walking, action progress reached 1.00, and the arrows flew.

**Why missed:** position was treated as the only thing the teleport affected, because the agent visibly stayed put.
Every other hypothesis (formation, detachment, behaviour curves, line of fire, navmesh) was about the AI deciding to
shoot, and all of those were real bugs too, which kept the search away from the carrier itself.

**Prevent:** never correct a carried agent's position unconditionally. Gate it on a deadband wider than its settle
(`HowdahSeatMotion.ShouldCorrect`, NaN safe), and when an agent will not act, measure what the ENGINE thinks its
velocity is (`GetAverageRealGlobalVelocity` against `AverageVelocity`) before theorising about its AI. Vanilla never
writes positions for a carried agent: it either mounts it (bound to a bone, carried natively) or gives the platform
an attached navmesh and lets it walk.

**Source:** #627 howdah crew, 2026-09-20. `docs/features/elephant.md`.

### Two agents closer than 0.74 m shove each other, which is the same failure wearing a different hat

A human body capsule is 0.37 m in radius (Native monsters.xml). Two crew frames closer than twice that make their
occupants overlap; the engine pushes them apart every frame and whatever carries them puts them back, recreating the
carried-velocity failure above. On the howdah this decided the crew count: the interior is 1.26 by 1.48 m, so two
abreast (0.50 m apart) shoved constantly and two in a line (0.78 m apart) do not.

**Why missed:** the frames were laid out to fit the visible deck, and the deck looked roomy. The constraint is
physical spacing between capsules, and it is independent of how much floor there is.

**Prevent:** size crew positions by capsule spacing first and cosmetics second; a capsule may overlap a rim that
carries no collision, but it may never overlap another agent. Pin it in the prefab test
(`HowdahPrefabTests.CrewFrames_StandFarEnoughApartForTheirCapsules`).

**Source:** #627 howdah crew, 2026-09-20.

### A frozen game is a dump, not a re-read

Two battles froze at the end of a rout with the mission tick dead, the frame rate normal and memory flat. Two review
passes over every managed rout, panic, battle-over and detachment path found nothing, because the loop was vanilla's:
`UsableMissionObject.IsDeactivated`'s setter runs `while (HasAIMovingTo) { MovingAgent.StopUsingGameObject(); }`, and
an agent registered with `AddMovingAgent` alone (no `AIMoveToGameObjectEnable`) can never clear it. `procdump -ma`
against the still-frozen process named that stack in one pass.

**Why missed:** reading code for a non-terminating loop assumes the loop is in the code you can read. This one needed
a state vanilla never reaches, so it was invisible in both the diff and the decompile until the stack pointed at it.

**Prevent:** when a hang reproduces, dump it before killing it (`topics/hang-dump-windbgx`, `procdump -ma` then
WinDbgX headless). Spend the review budget after the stack, not before it.

**Source:** #627 howdah crew, 2026-09-19. Dump at `E:\taom-dumps\bannerlord_hang_2026-09-19_1830.dmp`.

### An engine float handed straight into a native call is a gate too (#645, 2026-09-23)

`StrikeSoundPlayer` passed `Agent.GetEyeGlobalPosition()` straight into `Mission.MakeSound`, a one-line
`MBAPI` wrapper (v1.5.3 `Mission.cs:1849-1852`) with no managed check, while the same runner gated its
ring centre a few lines later. `CustomAttacksUtils.IsBlowGeometrySafe` keeps the same values out of
the native blow path (`HandleBlowAux`, `Die`, `MakeSound`; `Mission.OnAgentHit` is managed). What a
non-finite position does inside native is unproven: the spider AV
that guard was written for was later traced to `HandleBlowAux` (`rca-spider-dismount-on-hit-2026-06-15.md`),
so the gate is a defence, not a known crash fix.

- **Why missed:** `csharp-architecture.md` names four NaN categories (config floats at load, runtime
  decision gates, float to int casts, a new input reaching an existing gate); a float that decides
  nothing and is only handed on to native reads as none of them.
- **Prevent:** before any call that passes an engine-sourced position, direction or magnitude into a
  native API (`MakeSound`, `RegisterBlow`, particle and physics calls), finiteness-check every component
  with `FiniteFloatValidator` and skip the call on failure, as the ring centre and `CustomAttacksUtils`
  do.
- **Source:** `docs/reviews/rca-nazgul-scream-2026-09-23.md` finding 1 (2026-09-23).

### Call a long all-bool engine signature with named arguments
`CustomAttacksUtils.TakeDamage` builds a `CombatLogData` through its 17-argument constructor, fifteen of them bools, and passed them by position. The fifteenth is `crushedThrough`, which prints "Crushed through!" (`CombatLogData.cs:185-189`); TAOM passed `knockDown` there since the helper was ported, so every creature knockdown the player saw claimed a broken guard. A same-day review of the same struct fixed its `DamageType` and never mapped the other arguments.
- **Why missed:** a positional list of bools reads as correct in any order, and a reviewer checks the argument they came for.
- **Prevent:** name every argument of an engine constructor or factory that takes more than a few bools of one type (`crushedThrough: false`), at least from the first one TAOM sets on purpose; when reviewing such a call, map each position to the decompiled signature. `AttackCollisionData.GetAttackCollisionDataForDebugPurpose` (twelve leading bools) in the same method is the next candidate.
- **Source:** `docs/reviews/rca-elk-delta-2026-09-23.md`, Codex F1 (#643).

### Mark TAOM's own blows; never infer them from a field the engine's blows share
A player who owns a creature's blow (#643) reached the career's "+N from ability" line, which is false for a blow that never ran the damage model. The first fix skipped every hit with a null `attackerWeapon`, because a TAOM blow has slot -1. A punch or kick has slot -1 too, and the ability's `DamageMultiplierBonus` does reach it (`SandboxAgentApplyDamageModel.cs:753`, outside the weapon branch), so the gate hid true lines to hide false ones.
- **Why missed:** the cheapest discriminator was taken and its cost ("bare hands lose the line") accepted without asking whether the ability reaches bare hands.
- **Prevent:** when TAOM code must tell its own engine calls apart inside an engine callback, mark them at the source: `CustomAttacksUtils.IsRegisteringSyntheticBlow` is set while `RegisterBlow` runs, and the engine raises `OnAgentHit` and `OnScoreHit` synchronously inside that call (`Agent.RegisterBlow` to `HandleBlow` to `Mission.OnAgentHit`). Confirm the callback is synchronous before relying on such a scope.
- **Source:** `docs/reviews/rca-elk-delta-2026-09-23.md`, convergence C2 and Codex O1 (#643).

### A member reached by name joins the reflection binding gate in the same change (#646, 2026-09-23)
`MonsterSizeCatalogAdapter` reaches `HorseComponent.BodyLength`'s private setter, `ItemObject.CalculateEffectiveness`
and the `Effectiveness` setter by name. None had a row in `ReflectionSiteBindingTests` or `reflection-sites.md`, so an
engine update that renamed one would have left every sized mount at 1.0x (or its tournament rating stale) with no
failing test, and the recompute's absence was not even logged.
- **Why missed:** the size pass was designed inside the first review's fix round, and its convergence pass checked
  that the members exist today, not that the offline gate would see them tomorrow; no lens asked.
- **Prevent:** every `AccessTools` / `GetMethod` / `GetField` / `TypeByName` by literal name lands with its DataRow and
  catalogue row (`/verify-bindings`); the engine-compatibility lens now reports a missing row.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` "Final review", finding F3.

### Give a drafting model the rule files for the paths it writes, not only the examples (#1685, 2026-12-02)
`CharacterAlertAdapter` was drafted by an outside model from a copied packet and bound two private
`ViewDataTrackerCampaignBehavior` fields by name with no binding-gate rows: the #646 repeat. The packet carried
`adapters.md`, which did not state the rule; the rule lived only in this file.
- **Why missed:** the review gate (lens 2) knew the rule, the authoring path did not; a drafting model sees only its packet.
- **Prevent:** a rule an author needs while writing a file type goes in that type's path rule (now `adapters.md` item 5),
  and an outside drafting packet copies the path rules for every path it will write.
- **Source:** `docs/reviews/rca-character-alert-2026-12-02.md` finding 1.

### A rule that review catches every time still repeats until a test holds it (#1746, 2026-12-04)
`EffectFeedAdapter` bound `MissionGauntletKillNotificationSingleplayerUIHandler._dataSource` by name with no binding-gate
rows: the third time, after #646 and after #1685 put the rule into `adapters.md`. Lens 2 and both Gemini runs caught it in
review, as they did in #1685, but only after the adapter was written.
- **Why missed:** the rule reaches the author as one line of text in a path rule, and nothing fails when the author misses it.
- **Prevent:** `ReflectionSiteBindingTests.EveryAdapterLookupByLiteralName_HasADataRow` fails an adapter or access file that
  reaches a member by a literal name on a `typeof` type with no DataRow that names the member and the file. Its first run found
  three older sites in `RemoteFiefSettlementSwapper` and `StaleCharacterAdapter`, now with rows. Its limit: a lookup on a
  variable's type, and a lookup outside adapter and access files, are not scanned.
- **Source:** `docs/reviews/rca-effect-hud-2026-12-04.md` finding 1.
### Fetch an engine NativeObject wrapper once per tick, and range-gate before fetching it (plan 015, 2026-09-24)
`MBAgentVisuals.GetSkeleton()` returns a new managed `Skeleton` on every call (v1.5.3 `ScriptingInterfaceOfIMBAgentVisuals.cs:776-786`): a native ref-count increase, a process-wide lock, a `NativeObjectKeeper` and a `GCHandle` (`NativeObject.cs:32-43`), then a finalizer that calls native again (`:45-51`). `BoneCheck` fetched the attacker's skeleton twice per tick and every captured target's before testing the 4.5 m gate. Other `NativeObject` getters built through the scripting interface behave the same.
- **Why missed:** a getter reads as a field read, and an adapter that passes straight through (`AgentVisualsAdapter.GetSkeleton`) hides the allocation.
- **Prevent:** fetch a NativeObject wrapper once per tick and pass it down; run every cheap managed test (range, liveness) before the fetch.
- **Source:** plan 015 Step 11; `docs/reviews/rca-warg-tick-costs-2026-09-24.md` F9.

### Test a NativeObject reference with `is null` in code a unit test reaches (plan 015, 2026-09-24)
`== null` on a `Skeleton` binds to `NativeObject.operator ==` (v1.5.3 `NativeObject.cs:221-232`), a static member, so the first call runs `NativeObject`'s static constructor, which calls `LibraryApplicationInterface.IManaged` (`:62-64`), null in the test host. The `TypeInitializationException` poisons `NativeObject` for the rest of the test run. In game the operator returns `(object)a == null` for a null right side, so `is null` gives the same result.
- **Why missed:** the operator is invisible at the call site, and NSubstitute returns null for a sealed return type, so the null path looks test-safe.
- **Prevent:** write `is null` / `is not null` for any `NativeObject` subclass (check the type's base with `taom-src`; `Skeleton` is one) on a line a unit test can reach.
- **Source:** plan 015 orchestrator amendment, commit `7577894d`; `docs/reviews/rca-warg-tick-costs-2026-09-24.md` F9.

### `default(ActionIndexCache)` needs no engine in v1.5.3: check the beforefieldinit header before calling a method untestable (plan 015 decisions, 2026-09-24)
The installed v1.5.3 `TaleWorlds.MountAndBlade.dll` declares `.class public sequential ansi sealed beforefieldinit TaleWorlds.MountAndBlade.ActionIndexCache`, and its `!=` compares only the instance `Index`. A test can build a check with `default(ActionIndexCache)` and drive `Tick` through substitutes; the engine-backed static constructor runs only on a static member access (`Create`, an `act_*` field). Plan 015 wrote "no test can call `Tick`" from `BoneCollisionServiceTests.cs:202-208` and the v1.4.7 note in animation-skeleton ("not beforefieldinit"), and shipped a weaker IL test because of it.
- **Why missed:** a static-constructor hazard was read as "the type cannot appear in a test" without reading the class header or trying `default`.
- **Prevent:** before calling code untestable because an engine type's static constructor needs the engine, read the class header (`ilspycmd -il <dll> | grep "\.class.*<Type>$"`) and write the spike; a beforefieldinit type is safe while the path touches no static member. Re-check per engine version: the v1.4.7 lesson and this one disagree.
- **Source:** `docs/reviews/rca-warg-tick-costs-decisions-2026-09-24.md` F2 (Agent 2 F1).

### A binding gate's fallback must not let TAOM's own types satisfy an engine row (plan 025, 2026-09-24)
The `ReflectionSiteBindingTests` row `TaleWorlds.Engine.PathReuseCache._store` named no engine type. It passed from
`41258657` (2026-05-28) until plan 025 removed it, because `ResolveType`'s simple-name fallback
(`ReflectionSiteBindingTests.cs:136-144`) searches every loaded assembly, TAOM.dll included, and found TAOM's own
`PathReuseCache`.
- **Why missed:** the fallback was written for engine namespace moves; nobody asked which assemblies it searches, and
  a mislabelled row looks the same as a good one when it is green.
- **Prevent:** restrict the fallback to engine assemblies (`TaleWorlds.*`, `SandBox*`, `StoryMode*` and the other
  shipped modules) or fail when the resolved type lives in a TAOM assembly. Reflection on TAOM's own types belongs in
  Category D of `reflection-sites.md`, never in this gate. Still open: the fix changes the gate's behaviour and is
  pre-existing test code, so plan 025 did not apply it (plan 008 works on the same gate).
- **Source:** `docs/reviews/rca-delete-unreachable-scaffolds-2026-09-24.md` F2 and FOLLOW-UP 1.

### A mission-time decision about what a hero carries or rides reads the agent's spawn equipment, not `Hero.BattleEquipment` (plan 022, 2026-09-24)
The OOB Auto-Assign boundary classified each candidate from `new HeroCombatAdapter(hero)`, the campaign
`BattleEquipment`. In a siege assault vanilla spawns every agent without a horse (`SandBoxSiegeMissionSpawnHandler`
sets `SetSpawnHorses(false)`; `Mission.DecideAgentSpawnEquipment` clears the Horse slot of a clone, v1.5.3
`Mission.cs:4114-4118`), so a companion who owns a horse fought on foot but read as Cavalry, scored 0 on every class a
siege offers, and was never placed.
- **Why missed:** repeat of the #627 lesson above ("In OnAgentBuild the gear an agent wears is `agent.SpawnEquipment`"),
  which was scoped to one callback. The plan copied the party-screen badge's adapter call for "parity", and the test
  plan named a field battle, where campaign and spawn gear agree.
- **Prevent:** any decision made while a mission runs (a UI handler, a behaviour, a patch) about what an agent
  carries or rides reads `agent.SpawnEquipment` (or `agent.HasMount`), falling back to campaign gear only when it is
  null. When a smoke list covers a mission feature, name a siege assault as well as a field battle.
- **Source:** `docs/reviews/rca-order-of-battle-auto-assign-2026-09-24.md` row 1 (Engine, Data flow, Design lenses and
  Codex P2).

### Gate a non-formation agent's scripted moves on the deployment signals: AI ticking off, and a scripted move teleports (2026-09-28)
The deployment controller sets `Mission.AllowAiTicking = false` for the whole deployment
(`DeploymentMissionController.cs:31`, back on at `:75`) and, for the Order of Battle screen,
`Mission.IsTeleportingAgents = true`, under which `Agent.SetScriptedPosition` teleports the agent to the target when
its XY differs (`Agent.cs:2462-2465`). Vanilla pauses and hides only formation members and humans
(`:98-119`, `:187-199`), and TAOM's behaviour trees tick regardless (`BehaviorTreeMissionLogic.OnMissionTick`). A
riderless creature bandit, in no formation, would have hunted during deployment and landed on the paused army.
- **Why missed:** the spike spawned creatures from the console after deployment, and every engine AI component checks
  `AllowAiTicking` itself, so nothing in the framework carries that check for a tree.
- **Prevent:** any tree or task that moves an agent vanilla does not pause (no formation, not human) gates on
  `AllowAiTicking && !IsTeleportingAgents` and holds the agent meanwhile (`CreatureMayFightDecorator`,
  `CreatureHoldTask`). Formation members are paused by vanilla; everything else is yours.
- **Source:** `docs/reviews/rca-creature-bandits-2026-09-28.md`, finding 2.

### When a change clears an engine flag on an agent, grep every TAOM reader of that flag the same day (2026-09-28)
Route A clears `Mountable` on the creature bandit after its build so native targeting sees an enemy. Code written
earlier for "a riderless mount" went stale at once: the routed-count backstop assumed SandBox skips the creature
(it skips only an `IsMount` agent, `BattleAgentLogic.cs:147`), and the guard comments, the registry and the feature
doc described a `Mountable` creature. The backstop then fired for every routed creature with a misleading warning.
- **Why missed:** graphify follows TAOM types, not engine flags, so the blast-radius step never listed `IsMount`'s
  readers; the change was reviewed as a targeting fix.
- **Prevent:** after a change that sets or clears an `AgentFlag` (or anything behind `IsMount`, `IsHuman`,
  `CanWieldWeapon`), `git grep` the property and the flag across `Main/` and the docs, and re-read each hit as if
  the agent had the new flags. List the ones that change behaviour in the commit body.
- **Source:** `docs/reviews/rca-creature-bandits-2026-09-28.md`, findings 9 and 12.

### An agent that stands in for a troop must reach every IsHuman-gated consumer the troop would (2026-09-28)
Creature bandits make a riderless spider the troop itself (its Character and Origin are the troop's). The engine's
battle observer, which feeds both scoreboards, reports spawns, casualties and kill credit for `IsHuman` agents only
(`BattleObserverMissionLogic.cs:35-76`), so every brood showed no troops and no kills. Vanilla is right for a mount,
whose rider is the troop; the stand-in broke that assumption.
- **Why missed:** the engine lens read the gate and called it harmless because the counts stayed symmetric; it
  checked the accounting, not what the player sees. Codex's first pass found it.
- **Prevent:** when TAOM makes a non-human agent carry a troop, grep the installed engine for `IsHuman` in every
  `MissionLogic` and view that the troop's battle runs (observers, scoreboards, banner bearers, deployment, cheering)
  and list, per hit, whether the stand-in must be reported (bridge it, as `CreatureScoreboardBridge` does) or is
  correctly skipped.
- **Source:** `docs/reviews/rca-creature-bandits-2026-09-28.md`, Codex C1.

### A precedent is not an exemption: key services by id, never by an "opaque" sealed token
`ArmourStockSweepService.SweepTown(Settlement)`, `IMarketplaceStockGate.GetTownLevel(Settlement)` and an
`IArmouryTownAdapter` that returned `Settlement` all carried the comment "an opaque token, as in
CultureMarketplaceMaintenanceService". That precedent was itself ruled ADR-007 erosion by the 2026-06-12 audit
(triage-B DEBT-01), and the one exception the ADR allows is a protected-virtual seam. The cost was concrete: every
sweep test passed `null!`, so no test could tell two towns apart.
- **Why missed:** the builder read an existing pattern as permission, and the comment naming the precedent made it
  look deliberate.
- **Prevent:** a service method or a port a service depends on takes ids or adapters, never a TaleWorlds type; an
  adapter returns ids, not engine objects (resolve by id inside it, guarding `Settlement.Find`'s unguarded
  `MBObjectManager.Instance`). When the nearest precedent takes the sealed type, it is debt to cite, not a licence.
- **Source:** `docs/reviews/rca-armour-acquisition-2026-09-27.md` row 1 (Standards, adversarial Step 2b).

### In an agent callback, return on the managed identity check before any native agent read
The ladder's kill counter passed `affectedAgent.IsEnemyOf(hero)` as an argument to a pure rule, so the native call
(`MBAPI.IMBAgent.IsEnemy` on both agents' pointers) ran for every human removal in the battle, against a cached hero
agent whose native struct may already be deleted: `Mission.OnAgentDeleted` keeps the managed object and its pointer
until `Agent.Clear` at mission end.
- **Why missed:** the rule was made pure for testing, which forced eager evaluation of every argument.
- **Prevent:** gate agent callbacks on managed identity (`affector == hero`, a mount's managed `RiderAgent`) before
  any flag or native read; pass the costly check only on the path that needs it.
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` row 5 (Engine, Data flow A).

### Key a runtime mesh's second winding on the material's `TwoSided` flag (2026-10-01)
Realm Borders added every triangle in both windings, the Kingdom Borders recipe for `vertex_color_mat`, which
culls back faces. A look session then made `vertex_color_blend_after_postfx_mat` the first Automatic material; it
carries `TwoSided`, `IMesh.SetMaterial` turns that into no culling, and both windings drew, so every border and
tint pixel blended twice (a 0.3 tint drew at about 0.51). The material's flags were in the log all along.
- **Why missed:** the winding was chosen for one material and never re-checked when the default material changed.
- **Prevent:** decide the second winding from `material.Flags` (`BorderRenderAdapter.NeedsSecondWinding`), and when
  a default material changes, re-check every choice made for the old one: winding, render order, pass.
- **Source:** `docs/reviews/rca-realm-borders-parchment-2026-10-01.md` finding 1.

### An adapter over an engine collection exposes primitives; the plan that edits it is a service (2026-10-01)
The faction-screen takeover (#704) first put its whole stage plan in `CharacterCreationStagesAdapter`: which five stages to drop, the vanilla-list guard, and the restore order. Because the plan called `RemoveStage<T>` and `AddStage`, it read as adapter work, so the service tests faked the plan as one call and nothing ran it; the binding test pinned a type table the restore never read. As a service over primitives (count, index, has, remove, append by `CharacterCreationStageKind`), the plan runs against a fake list that removes and appends as the engine does, and the restore order is asserted, not assumed.
- **Why missed:** "it calls the engine, so it is the adapter" is true of each call and false of the sequence; ADR-007 asks where decisions live, not which object makes the calls.
- **Prevent:** an adapter method answers one engine question or performs one engine operation. When a method's name describes a feature outcome (`TrySkipToNarrative`), split it: the outcome goes to the service, the operations stay. A table the binding test pins must be the table the code reads.
- **Source:** `docs/reviews/rca-faction-ui-takeover-2026-10-01.md` T1.

### When a design leans on an engine method's internal order, pin that order from its IL (2026-10-01)
The takeover changes the stage list from a handler's `OnStageCompleted`, which decides the next stage only because `CharacterCreationManager.NextStage` runs the handlers before it compares its index with the list's size and activates the stage there (v1.5.3 `:94-116`). Nothing in a signature carries that order, so a binding test of the members would stay green while an engine update that reordered the method broke the feature: the face generator would open, or the career choice would end character creation unasked.
- **Why missed:** binding tests check that members exist with their shapes; the dependency here was on the sequence inside one method body.
- **Prevent:** name the ordering in the code comment with its line range, and add a `RequiresGameIL` test that reads the method with `PatchProcessor.GetOriginalInstructions` and asserts the call order (`FactionUIBindingTests.NextStage_RunsTheHandlersBeforeItReadsTheListAndOpensTheNextStage`). Guard what the order alone does not make safe at runtime (here, the culture stage being first: `CurrentIndex == 1`).
- **Source:** `docs/reviews/rca-faction-ui-takeover-2026-10-01.md` T5.

### An adapter branch on an engine subtype is dead in a game type that registers the base type (2026-10-02)
`ObjectManagerAdapter.GetAllCultureInfos` filled a culture's troop ids under `c is CultureObject`. Custom Battle, the only consumer, runs as `CustomGame`, which registers cultures as plain `BasicCultureObject` (`CustomGame.OnRegisterTypes`), so the branch never ran there and every TAOM formation default silently came back empty for months.
- **Why missed:** the branch was written against the campaign's type; the service tests mock the adapter, so nothing executed it under the game type that calls it, and its only runtime trace was a DEBUG line that never printed.
- **Prevent:** before an adapter casts to an engine subtype, check what type each calling game type registers (`OnRegisterTypes` of `CustomGame`, `Campaign`). When the base type drops the data, read it back from the merged XML for the current game type (`MBObjectManager.GetMergedXmlForManaged` with `Game.Current.GameType.GameTypeStringId`, as `MonsterSizeCatalogAdapter` does and `ObjectManagerAdapter` now does for cultures, parsing with `CultureTroopIdReader`), and log once at INFO that the read ran. Then check the data the read returns against the consumer's own filter: the culture troops TAOM reads fit vanilla's Custom Battle slot filter in only 33 of 88 slots, so the service also checks culture and formation class before offering one.
- **Source:** `docs/reviews/rca-custom-battle-bannerless-factions-2026-10-02.md` "Two older Custom Battle defects", B.
- **Recurrence (2026-10-09):** the CompanionTactics Order of Battle overlay attached in Custom Battle too. Its
  Auto-Assign resolves heroes as `CharacterObject` and finds none there (Custom Battle agents are
  `BasicCharacterObject`), and its presets wrote to a store that only the campaign behavior's `SyncData` persists.
  Fixed with a `Campaign.Current` gate in `OOBOverlayService.OnTick`
  (`docs/reviews/rca-formation-presets-2026-10-09.md` finding 4).

### A drift guard pins an engine dependency at the strength the code relies on it (2026-10-02)
Patch99 re-implements `CreateMergedXmlFile`'s loop, copies `ApplyXslt`, and drops the `ToXDocument`/`ToXmlDocument`
round trip, yet its IL tests compared an unordered set of callee names and its watched-method test checked names while
the adapter resolves exact parameter lists. A reordered loop, a changed XSLT setting or a new conversion option would
have changed the merged document with no exception, no fallback and a green `/verify-bindings`. This repeats the
2026-10-01 entry "pin that order from its IL" for a re-implemented body.
- **Why missed:** the guard copied the shape of the existing binding tests ("which helpers exist") instead of the
  shape of the dependency ("this exact sequence, these exact signatures").
- **Prevent:** for every engine body TAOM copies or whose effect it removes, pin its ordered calls, with their
  overloads and the constants that feed them (`IlCallScanner.Fingerprint`; a name-only call list misses
  `keepDuplicates: false` becoming `true`), in a
  `BindingVerification` + `RequiresGameIL` test with re-pin instructions in the failure message
  (`XmlMergeBindingTests.MirroredEngineBodies_CallExactlyThePinnedSequence`); resolve watched or bound members in the
  test by the same parameter list the adapter uses, from one shared table.
- **Source:** `docs/reviews/rca-xml-merge-load-time-2026-10-02.md` findings 3 and 4.

### A read-only `QueryData` accessor makes one read cheap, not the call: any expired read of its sync group re-evaluates the group (2026-10-02)
Plan 032 swapped Patch30's cavalry gate to `FormationQuerySystem.IsCavalryFormationReadOnly` (`GetCachedValueUnlessTooOld`, a bare field read) and documented that the worker no longer evaluates the query system. Three lines later `LayoutPositioner.UnitPitch` reads `Formation.Interval` and `UnitDiameter`, which read the evaluating `CavalryUnitRatio`; `QueryData.Value` re-evaluates all 11 members of that sync group, the cavalry flag included, on whichever thread finds it expired. A mass transfer, in turn, only expires the group (`OnMassUnitTransferEnd` calls `QuerySystem.Expire()`), so "refreshed when a unit joins or leaves" was wrong in the other direction.
- **Why missed:** the swap was verified member by member; nobody listed the other engine reads the same call makes or opened `SetupSyncGroup`.
- **Prevent:** before claiming a hot path no longer evaluates engine queries, list every engine member the whole call reads (adapter getters included) and check each one's `QueryData` accessor and sync group in `FormationQuerySystem`'s constructor. Write the refresh rule from `QueryData.Value`, `Expire` and `ExpireAfterUnitAddRemove`, not from the member's name.
- **Source:** `docs/reviews/rca-worker-thread-formation-patch-2026-10-02.md` finding 2.

### Swapping an evaluating read for its cached sibling in a gate changes the decision when the engine can expire the cache without refreshing it (2026-10-03)
Plan 032 kept the cached `IsCavalryFormationReadOnly` as Patch30's cavalry gate after the review above showed that the same call evaluates the same sync group three lines later, through `UnitPitch`. Codex then showed the swap was a behaviour change as well as a wrong claim. `Formation.OnMassUnitTransferEnd`, `TransferUnits` and `Split` call `QuerySystem.Expire()`, which clears every lifetime without re-evaluating anything, so after a transfer the cached gate answered from the old composition. A stale false let the call through, `UnitPitch` refreshed the flag to true, and the call still returned a TAOM position that the evaluating gate refuses; a stale true refused a position the evaluating gate gives. What the swap saved was a clock check, because the pitch read refreshes the same group.
- **Why missed:** the plan promised unchanged positions and also accepted a stale flag, and the first review left that conflict as a maintainer decision instead of pricing the saving. The tests pinned which accessor the service read, not what it decided after an expiry.
- **Prevent:** when a plan promises unchanged answers, keep the evaluating read in a gate, and price the cached one before proposing it. A cache the engine can expire without refreshing needs a test for each transition of the gated value, on a fake that follows the engine's refresh rule (`ExpiringCavalryQueries` in `FormationLayoutServiceTests`), not an assertion about which accessor was called.
- **Source:** `docs/reviews/rca-worker-thread-formation-patch-2026-10-02.md`, "Codex adversarial review", finding 1.

### A perf commit's win names the cost it removes, read from the old path's body too (plan 033, 2026-10-02)
Commit `d45774a5` replaced the spider hunt's scan of hostile agents with the engine's nearby query, claiming to save "up to three native reads per hostile agent". On v1.5.3 `Agent.IsHuman`, `IsActive()` and `Position` are `[AggressiveInlining]` unsafe loads through pointers cached at agent creation (`AgentHelper`), while `GetNearbyAgentsAux` walks the same fields for every used slot under a static lock and adds a locked `GetManagedObjectWithId` per result. The plan decompiled the new side four times and the old side never; the change was reverted.
- **Why missed:** a recurrence of "An engine method's COST is a decompile question" (above): the replaced calls were costed by their names.
- **Prevent:** before a perf plan claims a saving, open the body of every engine member on the path it removes, not only on the path it adds, and state both costs in the commit body. A saving argued from call counts alone ships only with a measurement.
- **Source:** `docs/reviews/rca-creature-battle-allocations-2026-10-02.md` finding R1.

### An offline model of an engine rule reads the callees, not only the entry point (2026-10-02)
Plan 038's audit modelled what `PreloadHelper.AddItemObject` registers, and every rule it stated matched the decompile. It still counted a crafted weapon's Blade holster mesh on six templates where `CraftedDataView` returns null (`use_weapon_as_holster_mesh`), and split `EquipmentSet` ids at a dot where `BasicCharacterObject.Deserialize` looks them up whole. It also counted skins and horse materials as preload work although `PreloadHelper` registers neither, and left out skin assets without saying so. This is a recurrence of "An approximation of an engine gate must say so, or it becomes a false authority" above.
- **Why missed:** the model was read from the entry point's method names (`GetHolsterMeshIfExists`), and a helper written for one call site (`Equipment.DeserializeNode`'s dot split) was reused at another without reading it.
- **Prevent:** for each engine method the model cites, open the methods it calls and list their data-driven early exits (template flags, slot fit, the last child wins); model each one or name it in the tool's approximations. Before reusing a parsing helper at a second engine call site, read that call site.
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` R3, R5, R9, R14.

### Model an engine gate where the engine applies it, and expect the tool's own fixtures to break (2026-10-03)
The first review of plan 038 named slot fit (`Equipment.IsItemFitsToSlot`), noted that it affected one skirt, and left it unmodelled. Codex found the case: two TAOM troops put a BodyArmor in the Cape slot and the audit counted it. Running the engine rule over every assignment in the five modules (135,359 of them) refused exactly those two, so the deferral kept a visible defect for a rule that is two tables and a few short functions. The gate sits in `Equipment.DeserializeNode`, once per assignment, so a refused override has to keep the earlier item: the tool now assembles each set assignment by assignment instead of filling a dict and judging it afterwards. The tool's own tests then broke, because five fixture assignments (a Goods item in `Body`, a BodyArmor in `Leg`, a HeadArmor in `Body`) were valid test data only while nothing checked them.
- **Why missed:** the rule was deferred as an approximation without a count, so its size looked like "one skirt" until someone ran it; and fixtures are written to exercise the tool, not to be valid engine data.
- **Prevent:** before deferring an engine rule, run it over the real data and write the count beside the deferral. Model a gate at the engine's call point (per assignment, in order), report each refusal as its own reason row, and make the existing fixtures obey the rule before the red test, with every expected number unchanged, so the green run proves the rule and not the fixtures.
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` Codex pass, X1.

### Mirror an engine's type test, not the XML element name that usually satisfies it (plan 038 convergence, 2026-10-04)
`ItemObject.Deserialize` replaces an item's Type whenever `WeaponComponent != null`, and the audit applied the override when it found a `<Weapon>` element. `BannerComponent` derives from `WeaponComponent` and a `<Banner>` element builds one, so the engine gave a banner the type of its weapon class and the tool did not: it refused a `Type="Goods"` banner the engine equips and accepted a classless `Type="Banner"` item the engine gives Invalid. Nothing in the data showed it, because all 46 real banners carry the matching Type and class. `PreloadHelper.AddItemObject` gates its holster and flying meshes on the same test, so the same gap sat there.
- **Why missed:** the model was read from the `case "Weapon"` arm and its data, and a census showing every real item agrees turned a gap into a non-finding.
- **Prevent:** when a model cites an engine type test (`X != null`, `is X`), list the subclasses of X and the XML elements that construct each (here the `switch` in `ItemObject.Deserialize`), give each a fixture, and route every consumer of that test through one flag. Read "the real data agrees" as proof the gap is latent, not absent.
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` convergence of the Codex pass, Y2.

### Mounts carry no Team: list every agent kind an engine callback passes before a rule reads its fields (Race Abilities, 2026-10-04)
Race Abilities credited a kill when the victim died at the hand of a live soldier with an ability on another team. A horse killed under its rider passed: `Mission.SpawnAgent` sets the rider's team (`Mission.cs:4215`) and builds the horse through `CreateHorseAgentFromRosterElements` (`:4324`) without one, so `killer.Team == null` was false and the dead horse extended Bloodlust, healed the killer and spread fear around the carcass. Vanilla's own `KillCount` counts horses too (`:3010-3012`); its morale-on-kill skips every non-human.
- **Why missed:** the credit was modelled on `KillCount`, and the same-team gate was assumed to stop a horse; nobody listed what the removal callback carries.
- **Prevent:** for every engine callback or query a rule reads (removals, hits, proximity scans), write down the agent kinds that arrive (soldier, mount, riderless creature, the player) and the value of each field the rule reads for each: a horse is `Character == null` and `Team == null`. Put the kind in the rule's inputs and pin each kind with a test row.
- **Source:** `docs/reviews/rca-race-abilities-2026-10-04.md` R14 (lens 2 F1, lens 5 L7).

### Trace the mounted branch before documenting a resistance or a knock decision (Race Abilities, 2026-10-04)
The feature doc said a non-dismounting weapon's dismount "reads knockdown resistance instead", and described knockdown and knock-back with no mention of riders. `Mission`'s blow code asks a victim with a mount only `DecideAgentDismountedByBlow`, which rolls dismount resistance first and, whenever that roll fails, knockdown resistance (`MissionCombatMechanicsHelper.cs:36-45`); either unhorses him. Knock-back and knock-down as such run only for a victim on foot, and the native charge filter never picks a mounted victim (static read).
- **Why missed:** the rows were written from the on-foot path, and the dismount path was summarised without reading its fall-through.
- **Prevent:** for every agent-level decision a doc or rule states, read both branches of the caller (mounted and on foot) and say which one the sentence covers.
- **Source:** `docs/reviews/rca-race-ability-glow-2026-10-04.md` K3 and K4 (the Khand research).

### Bound a config string before it reaches a native call (Race Ability glow, 2026-10-04)
`race_abilities.json`'s `visuals.burst` went from a trim straight into `ParticleSystemManager.GetRuntimeIdByName`, whose native side copies the name into a 64-byte buffer with `strcpy_s`. A hand-edited name of 64 bytes or more takes the C runtime's invalid-parameter path.
- **Why missed:** the provider rule covered numbers, ordering and strings the code branches on; a string handed to the engine was none of those, and its existence was to be checked on first use.
- **Prevent:** a config string that reaches a native call is bounded at load to the engine's buffer and the character set its own data uses (here `^[A-Za-z0-9_]{1,63}$`, which all 217 registered effect names meet), and reverts with a warning otherwise.
- **Source:** `docs/reviews/rca-race-ability-glow-2026-10-04.md` G1 (lenses 2, 5 and 7).

### Read the native body behind a name before trusting what the name implies
- **Why missed:** `Scene.DoesPathExistBetweenPositions` only compares two faces' navmesh island ids (native 0x4C7A60) and takes no agent, so it ignores per-agent face exclusion, and islands merge when a ladder is raised; `Scene.GetGroundHeightAtPosition` returns 0, not NaN, on a miss (0x4C4D80). The siege design trusted both names and a copied vanilla fallback order, and scripted trolls behind shut gates.
- **Prevent:** for every engine call whose result gates a decision, read the native or managed body for what it actually computes, its miss value and whether it is agent-aware, and write that into the adapter's interface doc. Prefer calls that return a hit flag (`RayCastForClosestEntityOrTerrain`) over ones with a sentinel value.
- **Source:** `docs/reviews/rca-siege-forces-2026-10-05.md` F2, F4.

### A native capacity claim reads every writer of the resource, not only the registrar
- **Why missed:** the per-agent face exclusion capacity was derived from the registry's per-face mark byte (8 bits, bit 7 the navmesh boundary), but the face-ability setter (0x401B20) re-marks sets only from index 1 because bit 0 belongs to the engine, so the safe cap is 6, not 7.
- **Prevent:** before fixing a cap from native bookkeeping, list every function that writes the field (xrefs) and check which bits or slots each owns; cap under the most conservative reading when one stays unverified.
- **Source:** `docs/reviews/rca-siege-forces-2026-10-05.md` F3.

### A moved comment's engine claims are re-verified at the move: byte parity proves the code, not the comment (#737, 2026-10-05)
- **Why missed:** the #737 parity check proved every moved block byte-identical, and that was read as proof the move was right. Five comments that came along were wrong or stale on v1.5.4: "per missile spawn" (the engine asks per missile hit, `Mission.MissileHitCallback`), a v1.4.6 line citation, a value said to feed a context that has no such field, "every decision stays in the services" after two gates moved into the facade, and a factory naming one of its two callers. A new summary written from a switch's two arms also missed vanilla's third party-carrying origin, `SimpleAgentOrigin`.
- **Prevent:** when a refactor moves or rewrites a comment that states engine behaviour, check each claim against the installed DLLs (`pwsh tools/taom-src.ps1 path <Type>`) as if it were new text, and list an interface's implementers before writing "only".
- **Source:** `docs/reviews/rca-combat-mechanics-model-split-2026-10-05.md` F4, F5.

### Verify the override the engine dispatches, not the base member you expected (generated lord kits, 2026-10-06)
- **Why missed:** the donor adapter read `character.BattleEquipments` expecting the lord's authored roster (`BasicCharacterObject`), but `CharacterObject` overrides it to return the hero's live `HeroObject.BattleEquipment`, which falls back to the engine's shared `DeadBattleEquipment` once the hero dies. Dead lords donated that kit, and two deaths made it a "shared" kit.
- **Prevent:** before relying on a virtual engine member, `grep override` its name in the most-derived type you hold (`pwsh tools/taom-src.ps1 path <Type>`), and read that body. When a getter has a live and an authored meaning, say which one the adapter needs in its comment. For a lord's authored kit, read the roster `BasicCharacterObject.Deserialize` registers under the character's id.
- **Source:** `docs/reviews/rca-generated-lord-kits-2026-10-06.md` F1, F2.

### Before relying on another mod's setting or table, find every reader and writer across all of its DLLs (#740, 2026-10-06)
- **Why missed:** the research grepped ButterLib and MCM for the setting and concluded that a player could keep the Distance Matrix on with ButterLib's own `Options.json` key. MCM's `MBOptionScreen` owns ButterLib's settings page, stores a second key in the same file, applies it before TAOM's main-menu hook and rewrites the file without other keys on save; it enumerates `IEnumerable<ISubSystem>` and builds the key at runtime as `Id + " Enabled"`, so a name grep finds nothing. An earlier design also missed that ButterLib's public `DistanceMatrix<Kingdom>.Create()` reads the table it deferred.
- **Prevent:** a name grep is not enough. Also grep every installed DLL (MCM and the version-specific implementation DLLs included) for the interfaces the type implements (here `ISubSystem`) and the settings folder id (here `ButterLib`), and read every settings page or container that enumerates them; trace each reader and writer before writing the design or the doc.
- **Source:** `docs/reviews/rca-butterlib-distance-matrix-2026-10-06.md` F1, F2.

### An engine type with no id gets a per-object adapter; a class that gains injection and tests is a service (2026-10-06)
The stuck-battle guard's adapter returned `IReadOnlyList<MapEvent>` and took `MapEvent` in every member, and the
orchestration that used them sat in `StuckBattleSweep`, an injected `Reuse.Singleton` under `Hooks/` with unit tests over
a substituted adapter and `null!` handles. The "key by id" remedy above does not apply: a v1.5.4 `MapEvent` inherits
`StringId` but nothing ever assigns it, and its constructor is internal. Second occurrence of the sealed-token class in nine days.
- **Why missed:** the builder copied `AutoResolveDiagnostics`, where an entry point holds the `MapEvent`, then moved the
  logic into an injected class to test it. The move made it a service; the sealed-type rule was not re-checked, and the
  entry above was not read before writing the adapter.
- **Prevent:** for an engine type with no id, the adapter hands out one small adapter per object
  (`IStuckBattleAdapter.LiveBattles()` returning `IStuckBattleEventAdapter`), and the service drives those. A class that
  takes constructor injection, is registered `Reuse.Singleton` and is unit-tested is a service, whatever folder it sits in.
- **Source:** `docs/reviews/rca-stuck-battle-guard-2026-10-06.md` row 1 (Standards, adversarial Step 2b).

### An engine cache keyed on a different version counter than the one you bump (2026-10-14)
`PartyBase.PartySizeLimit` caches its value against `MemberRoster.VersionNo`. The hunt start and end invalidated
the party speed (`UpdateVersionNo`) and relied on the top-up changing the roster; a start that added no troops,
and every end, left the old size limit in place, so the hunt's allowance outlived the hunt (Codex F2, #765 M8).
- **Why missed:** the author invalidated the cache they were thinking of (speed). The size cache's key was never
  read, and the tests mocked the adapter, so no test read the limit back.
- **Prevent:** before invalidating an engine cache, read the getter and name the version it compares
  (`taom-src path <Type>`). Bump that counter on every transition (`MemberRoster.UpdateVersion`), not only on those
  that change the data, and pin it with an IL test.
- **Source:** `docs/reviews/rca-eye-of-sauron-2026-10-14.md` F2 (Codex), fixed in `2d17ceba3`.

### A broad-phase search radius must exceed the exact filter's edge (2026-10-14)
The hunter's frame read searches the locator grid around the player with radius `1.5 S`, and the service accepts
the hunter at `d <= 1.5 S`. The engine's locator skips a locatable at exactly its radius (`>=` on the squared
distance, `LocatorGrid.cs:126`), so a hunter exactly on the edge was never found. The edge had just moved there
by a maintainer decision (E09) and the adapter's radius was copied from it (Codex F4, #765 M8).
- **Why missed:** the tests handed the service a reading directly; none passed through the locator's half-open
  comparison.
- **Prevent:** a spatial broad phase searches slightly past the exact edge (here 1%) and the exact filter stays in
  the service. When a decision moves an edge, grep every search radius that feeds the old one. Pin the radius with
  an IL or boundary test.
- **Source:** `docs/reviews/rca-eye-of-sauron-2026-10-14.md` F4 (Codex), fixed in `2d17ceba3`.

### Never null-check `PartyBase.MainParty`: with a campaign, its getter dereferences the stored main party (2026-10-14)
`PartyBase.MainParty` returns null only when there is no campaign. With one, it returns
`Campaign.Current.MainParty.Party` (v1.5.5 `PartyBase.cs:209-219`), so a null check on it throws in exactly the
state it was written for. Three copies were found in one week: the chronicle presenter (#765 Batch B C08), the
hunt popup's `HunterPartyAdapter.IsMapFree` (`5f80f95c9`) and `MessengerCampaignBehavior.IsPlayerAvailable`
(`91f369984`). The last is the oldest, from the Messenger port (`03a41b624`, 2026-05-06), and the chronicle
presenter's map check mirrors it.
- **Why missed:** the computed-statics paragraph in `.claude/rules/adapters.md` named `Hero.MainHero` and
  `MobileParty.MainParty`, not this getter, whose failure is the reverse. The first source scan matched only
  `== null` and missed the hunt's `!= null` (Codex #792 F2).
- **Prevent:** check `Campaign.Current?.MainParty`. `MainPartyNullCheckScanTests` rejects both polarities, the
  reversed and `is` forms and, since 2026-10-14, a `PartyBase.MainParty?.` read; the seven such reads in
  `EncounterAdapter` and `PartyItemRosterAdapter` now read `Campaign.Current?.MainParty?.Party`. It catches the
  getter written directly or in its own parentheses, and `??` on it (Codex F1 found the parenthesised form). It
  cannot see a check through a local alias: `PlayerEquipmentAdapter`, `TroopWeightDisplayHook` and
  `EnlistmentBattleBehavior.IsMainPartyIn` each null-checked a local copy, are converted, and are pinned by
  name in the same test class.
- **Source:** `docs/reviews/rca-review-followups-2026-10-14.md`; `docs/reviews/rca-war-chronicle-events-2026-10-14.md`
  C08.

### A morale effect that routs a troop is not local (2026-10-15)

A troop that routs raises `AgentMoraleInteractionLogic.OnAgentFleeing`, and vanilla gives the morale loss
to up to 10 allies: those within 4 m first, then, for every slot still empty, random members of the fleeing
agent's whole formation at any distance. So a rout in a thinned or loose formation reaches past any radius
the effect was written with, and in a dense block it lowers the neighbours' morale, so they break sooner.
- **Why missed:** the Dread Aura design welcomed the contagion ("vanilla's own contagion carries the rout
  outward") without tracing how far it reaches. The formation fill was never read, and Mike then saw dread
  act "across the whole battlefield".
- **Prevent:** a TAOM effect meant to stay local lowers morale to a floor above 0.01 and leaves the rout to
  combat, or it accepts the formation-wide spread in its doc. Before claiming a radius for any morale write,
  read `ApplyMoraleEffectOnAgentIncapacitated` to its end.
- **Source:** `docs/features/dread-aura.md` "Why the aura does not rout by itself"; v1.5.5
  `AgentMoraleInteractionLogic.cs:57-84`.

### Before stating an engine call has no limit or fallback, read its native side (2026-10-15)

`Mission.GetNearbyEnemyAgents` decompiles to plain native paging, and the Dread Aura's design read that as "no
proximity-map fallback". The branch is inside the native function: `IMBMission.GetNearbyAgentsAux` searches its
proximity grid only up to `ProximityMapMaxSearchRadius` (15.0 on v1.5.5, `.rdata` RVA 0xB2E120) and walks every
agent in the mission beyond it. A radius ceiling of 30 m let every pulse from 15 to 30 m scan the whole battle,
and the claim lived in a code comment, the feature doc and the MCM hint for two months.
- **Why missed:** an ILSpy decompile ends at the `[EngineMethod]` call, so the managed read looked complete. A later
  rewrite of the hint kept the clause, and two review lenses sided with the code comment; the two that ran
  `native_decompile.py` found the branch.
- **Prevent:** a claim that an engine call has no limit, no fallback or no cost past some size needs
  `python tools/native_decompile.py --engine-method <Interface.Method>` on the native side, quoted beside the claim.
  A line rewritten for another reason re-asserts every engine fact it keeps: re-verify it or drop it.
- **Source:** `docs/reviews/rca-dread-aura-local-2026-10-15.md` F1; `docs/features/dread-aura.md` "Rejected seams".

### Promote a rule from its lesson's Prevent line, every branch kept (2026-10-16)

The morale lesson's Prevent has two branches: floor the morale, or say in the feature doc that its routs spread.
The one-line rule promoted into `.claude/rules/csharp-patterns.md` kept only the first, so it read as condemning
three shipped fear writes that the maintainer had chosen to keep unfloored. It was the second time in two days
that a relay dropped a condition (the first was the contagion's "when fewer than 10 stand within 4 m").
- **Why missed:** the line was copied from the RCA's proposal, a summary that had already lost the branch, not
  from the lesson.
- **Prevent:** write a promoted rule from the lesson's own Prevent text, keep every branch and condition, and
  check the rule against the code it will load on: a rule that flags shipped, accepted code is wrong or the code
  is.
- **Source:** `docs/reviews/rca-dread-aura-local-2026-10-15.md` S1.

### Read the body of an engine action before a plan relies on what it does (2026-10-19)

The Hard Questions plan named two engine helpers from their signatures alone. It read
`ChangeRelationAction.ApplyPlayerRelation(Hero, int, bool affectRelatives = true, bool)` and wrote that the
default "doubles family hits", and it read `EquipmentHelper.AssignHeroEquipmentFromEquipment(Hero, Equipment)`
as "fill the lord with the kit". In v1.5.5 the first body never reads `affectRelatives`, and the second copies
all 12 slots, empty kit slots included, so the release kit deleted the named pieces the strip had kept.
`Hero.MakeWounded()` (clears an existing DeathMark) and `KillCharacterAction.ApplyByWounds` (returns early on a
veto or a map event) had the same gap.
- **Why missed:** the research rule sends a builder to the installed DLLs for signatures, and a signature reads
  like a contract. Every one of these bodies is under 20 lines.
- **Prevent:** for every engine action or helper a plan relies on for an effect (not only a type), read its body
  in the `taom-src` decompile and write the effect into the plan with its file:line. A parameter name or a
  caller's usage is not evidence of what the body does.
- **Source:** `docs/reviews/rca-hard-questions-2026-10-19.md` H1, H2, L5.

### The player's relation with a clan member lives on his clan leader (2026-10-19)

`ChangeRelationAction.ApplyInternal` (v1.5.5 :13-24) writes every change to the pair returned by
`DiplomacyModel.GetHeroesForEffectiveRelation` (`DefaultDiplomacyModel.cs:882-891`): each hero's clan leader,
unless both map to the same leader or one is the player's companion. `Hero.GetRelation` reads through the same
mapping. So a "-20 to each of his relatives" penalty sums on one number per clan and clamps at -100.
- **Why missed:** the per-lord penalty list was deduped by hero id, and the fake adapter recorded per-hero calls,
  so the tests agreed with the wrong model.
- **Prevent:** a feature that charges relations to many heroes keys its dedupe on the relation owner the engine
  uses (ask `GetHeroesForEffectiveRelation(Hero.MainHero, hero, ...)`), keeps the strongest delta per owner and
  calls the action once per owner, as vanilla's execution loop charges one delta per clan leader.
- **Source:** `docs/reviews/rca-hard-questions-2026-10-19.md` H2.
- 2026-10-20: Personal Relations (#862) keeps the player's pair on the lord himself in single player; ask the model, never assume the clan leader (rca-hard-questions-2026-10-19.md round 3).

### A roster write during a party-screen conversation is reverted by Escape (2026-10-19, second occurrence)

A conversation opened from the party screen (`PartyVM.cs:3187-3194`) returns to that screen, which still holds
its pre-conversation snapshot. Escape, Cancel or Reset runs `PartyScreenData.ResetUsing`, which clears the live
prison, member and item rosters and re-adds every snapshot row (`PartyScreenData.cs:257-279`). A hero killed in
the conversation comes back as a dead prisoner; loot added to the inventory disappears.
- **Why missed:** the same `ResetUsing` behaviour was recorded on 2026-10-17 (`lessons/harmony-il.md`, the
  roster-loss diagnostic), scoped to diagnostics, so nothing loaded it for a feature that writes rosters from a
  dialog consequence.
- **Prevent:** after any roster, inventory or hero-state write made from a conversation, commit an open party
  screen the way vanilla does when a companion leaves (`GauntletPartyScreen.OnCompanionRemoved` calls
  `PartyScreenLogic.DoneLogic(true)`): `GameStateManager.Current?.LastOrDefault<PartyState>()?.PartyScreenLogic?.DoneLogic(true)`.
  Rule: .claude/rules/adapters.md, Relations and party-screen writes.
- **Source:** `docs/reviews/rca-hard-questions-2026-10-19.md` H4.

### Before describing or lowering an engine state, read every engine consumer of it and its thresholds (#822, 2026-10-18)
Watchful Holds sets the engine's disorganized state. The plan read the speed model (-0.4 on base speed) and the
impairment model (6 hours) and the doc and MCM hint described it from those two, so they missed that
`SandboxBattleMoraleModel` also gives the party's troops -0.2 starting battle morale. The same plan took 10 army
cohesion per hit without reading `Army.CheckArmyDispersion`, which disbands a player army at 0.1 and disorganizes every
party that leaves.
- **Why missed:** the effect was described from the first readers found, and a meter was lowered without reading what
  the engine does at its low end.
- **Prevent:** grep the decompile for every reader of the flag or meter (`IsDisorganized`, `Cohesion`) before writing
  player text about it or changing it, and read the threshold branches; a player-facing hint is a spec.
- **Source:** `docs/reviews/rca-watchful-holds-2026-10-18.md` findings 3 and 4.

### A mission list copied from vanilla is diffed against vanilla, entry by entry and argument by argument (Host Review, 2026-10-19)
Host Review built its own `[ViewMethod]` list and behavior list from the vanilla field battle. Three differences went
in unrecorded: the escape menu got `false` where vanilla passes `CampaignOptions.IsIronmanMode` (an ironman player
could quit without saving), `MissionFaceCacheView` was dropped, and the comment listed five omitted views of nine (eight once the face cache view went back).
- **Why missed:** the builder read vanilla for what to copy, and wrote down only the omissions it chose on purpose.
- **Prevent:** when a TAOM mission copies a vanilla list, put the vanilla list beside it and account for every
  dropped entry and every changed argument in the class comment, with the reason (for example `MissionPreloadView`
  reads `MapEvent.PlayerMapEvent` unguarded).
- **Source:** `docs/reviews/rca-host-review-2026-10-19.md` rows 11 to 13.

### Prove an engine effect can happen in this mission before writing code to stop it (Host Review, 2026-10-19)
Host Review switched reinforcements off on the tick after deployment, because vanilla's deployment controller turns
them on. Nothing could reinforce: the lineup was capped at the spawn logic's own battle size and the empty enemy side
gave the player side all of it. The same build set a general for the empty side "to avoid a null read" that never
happens.
- **Why missed:** each guard answered a real engine line, read without the mission's configuration (no map event, an
  empty side, a capped lineup).
- **Prevent:** before adding code that suppresses or guards an engine effect, trace whether the effect can occur with
  this mission's inputs. If it cannot, write that down instead of the guard.
- **Source:** `docs/reviews/rca-host-review-2026-10-19.md` rows 8 and 9.

### A `[ViewCreatorModule]` class holds only `[ViewMethod]` static methods (Host Review, 2026-10-19)
`ViewCreatorManager` reads `GetCustomAttributesSafe(typeof(ViewMethod))[0]` for every static method of a
`[ViewCreatorModule]` type without a length check, inside its static constructor (v1.5.5 `ViewCreatorManager.cs:63-66`).
One helper method in such a class throws there and breaks every mission view in the game. Host Review added TAOM's
first such class.
- **Why missed:** no TAOM code had used the attribute before.
- **Prevent:** the gate test over the TAOM assembly fails any static method on such a class that lacks `[ViewMethod]`;
  `.claude/rules/csharp-patterns.md` names it.
- **Source:** `docs/reviews/rca-host-review-2026-10-19.md` row 15.

### Read the caller of a patched handler before describing its trigger

Hidden Hosts blocks `MobilePartyVisual.OnOpenEncyclopedia` for a party at the edge of sight. The
plan, docs, a co-op classification reason and the in-game check all called it a map click, copied from
a description of another implementation. The only caller is `MapScreen` (v1.5.5 lines 1649 to 1651):
game key 67 `MapGoToEncylopedia`, pressed while a party is hovered, unbound on keyboard by default. A
left click runs `OnMapClick` and engages or escorts. The planned in-game check could not have reached
the block.
- **Why missed:** the signature check read the patched member, not what calls it.
- **Prevent:** for every patched handler, read its callers in the decompile and state the trigger
  (input, event, tick) from them, with the line, in the registry entry and the in-game check.
- **Source:** `docs/reviews/rca-hidden-hosts-2026-10-19.md` finding 3.

### After a programmatic batch of inventory transfers, refresh the panel with UpdateRightCharacter, RefreshInformationValues and ExecuteRemoveZeroCounts (Quick Actions, 2026-10-19; widened 2026-10-23)
`InventoryLogic.AddTransferCommands` raises `SPInventoryVM.AfterTransfer` per command, which updates the item rows and
the shown set's slots only. The paper doll, armour, weight, capacity, the no-saddle warning and the Done button are
refreshed by the private `RefreshInformationValues`, which vanilla's single-transfer handlers call after their one
transfer (v1.5.5 `SPInventoryVM.cs:3488-3497`). That is not enough for a batch: `AfterTransfer` clears the equipment
dirty flag on every command (`:3840`), so a batch whose last command moved nothing leaves the doll stale. Run
`UpdateRightCharacter` first, as vanilla does when the shown outfit or character changes (`:1645-1647`, `:4314-4315`). Quick Actions Unequip All shipped without the pair twice (May 2026 direct writes, then a
transfer route with no panel refresh).
- **Why missed:** both fixes read the event (`AfterTransfer`) as the screen's refresh and never opened the vanilla
  handler that issues transfers to see what it calls after `AddTransferCommands`.
- **Prevent:** before calling an engine command API from TAOM, read the vanilla callers of that API end to end, note
  what each refreshes after the call, and check that it still holds for TAOM's batch (one command or many). For
  inventory transfers, call `InventoryVMAdapter.RefreshPanel` (through `IInventoryVMAdapter.RefreshDisplay()` or
  `IInventoryScreenAdapter.RefreshActiveVM()`), which runs the pair through cached delegates pinned by
  `ReflectionSiteBindingTests`, then the public `ExecuteRemoveZeroCounts`. The prune matters because a batch that
  empties a stack leaves the row at count 0 (`AfterTransfer`, `:3853-3856`), and `ProcessSellItem(item, true)` skips
  vanilla's own prune (`:3565-3568`). EquipPresets used `RefreshValues`, which redraws labels only, until #924;
  batch sells left count-0 rows until #926.
- **Source:** `docs/reviews/rca-quickactions-unequip-2026-10-19.md` row 1.
### A guard on TAOM's call does not guard the engine's call: pin its precondition in data (Lord Banners, 2026-10-19)
TAOM checks every formation's heraldry before its own `SetFormationBanner`, because the native banner-tableau rebuild
crashed on a troop with an empty heraldry banner (`rca-banner-bearers-siege-ctd-2026-07-23.md`). Lord Banners (#823)
gave TAOM lords banner items, so vanilla's `GeneralsAndCaptainsAssignmentLogic` now banners their formations first,
AI teams included, and TAOM's guarded path skips them. Nothing failed: every clan and kingdom `banner_key` parses to
at least one layer. But nothing pinned that, so one malformed key would have reopened the crash with no guard in
front.
- **Why missed:** the plan traced the overridden model's reader, not where the value it produces is consumed
  downstream, and so not which TAOM guard sat on the old consumer.
- **Prevent:** when a change routes data onto another path to an engine call that TAOM guards only at its own call
  site, the guard no longer applies there: make its precondition hold in the shipped data and pin that with a test
  (`ShippedHeraldryBannerKeyTests`). Search the TAOM code for guards on the engine method the new path reaches.
- **Source:** `docs/reviews/rca-lord-banners-2026-10-19.md` F1.

### Read a campaign behavior's RegisterEvents before stating when it acts (Lord Banners, 2026-10-19)
The Lord Banners doc said existing saves would get banners over several days through the daily tick.
`BannerCampaignBehavior` registers `GiveBannersToHeroes` on `OnGameLoadFinishedEvent` as well as on new game, so
every eligible lord gets one as the save finishes loading, prisoners included.
- **Why missed:** research read the give methods and inferred their triggers instead of reading `RegisterEvents`.
- **Prevent:** before writing when or how often a vanilla behavior does something, read its `RegisterEvents` and list
  every event that reaches the method.
- **Source:** `docs/reviews/rca-lord-banners-2026-10-19.md` F3.

### Read a campaign collection's fill site before trusting its name: `Town.AllTowns` holds no castles

`Town.AllTowns` is `Campaign.Current.AllTowns`, which `Campaign.OnDataLoadFinished` fills with `IsTown`
settlements only; castles go to `AllCastles`, and `Town.AllFiefs` yields both. Postern Gate's seeding
walked `AllTowns` under a comment that said "every town and castle", so no castle in an existing save got
the building (151 of the live map's 234 fortifications), while new games were fine because the engine's
own pass walks `Settlement.All`.
- **Why missed:** the loop was copied from `ArmouryTownAdapter.AllTownIds`, which is towns-only on purpose,
  and the copy changed the stated intent without reading where the list is filled. The service tests fed
  fiefs through a fake adapter, so the enumeration itself was never exercised. This is the third
  castle-omission in a month (War Chronicle B03's volunteer path, the `castle_village_*` filters): "town"
  in a name was read as "fortification" each time.
- **Prevent:** before iterating an engine collection, read the line that fills it, not its name. For towns
  and castles together use `Town.AllFiefs` (or `Settlement.All` filtered by `IsFortification`). Pin the
  choice with a source test when the adapter cannot be unit-tested, and put a castle in the in-game check.
- **Source:** `docs/reviews/rca-postern-gate-2026-10-18.md` finding 1.

### A formation order a tactic issues is released by that tactic, on every formation that may have inherited it (horse stand, 2026-10-19)
The horse stand ordered Dismount on its wall and cavalry formations and never took it back. A formation passes its
riding order to every unit that joins (`Formation.cs:2322`), the merge empties the old cavalry formation, and
reinforcements prefer an emptied formation, so later cavalry dismounted on arrival for the rest of the battle.
- **Why missed:** the plan called the dismount "one way" and reasoned about the riders present, not about the
  formations that keep the order or the units that join them later.
- **Prevent:** for every lasting order a TAOM tactic or behaviour sets (riding, firing, arrangement), name the event
  that ends its authority (`OnCancel` for a tactic) and release the order there, sweeping every formation of the team
  that still holds it, not only the seats the tactic used. `VolleyControl.Release` is the model. Repeat of
  `rca-culture-doctrine-phase-c-2026-09-17.md` row 7.
- **Source:** `docs/reviews/rca-horse-stand-2026-10-19.md` rows 1 and 37.

### Port a vanilla mechanic as one unit: what it picks, where it stands, how it faces, what it re-issues each tick (horse stand, 2026-10-19)
The horse stand ported vanilla's choke eligibility test and held the chosen choke like any point. Vanilla's
`BehaviorDefend` also faces the choke's direction (the live enemy for an insurmountable one), holds an insurmountable
choke half a width toward the enemy, and re-issues `FormOrderCustom(width)` every tick, because an arrangement change
makes the engine recompute a custom width (`Formation.cs:758-761`). Each fix ported one more part, and the
convergence pass found the next one missing.
- **Why missed:** the port started from the tactic that picks the ground (`TacticHoldChokePoint`) and never read the
  behaviour that holds it.
- **Prevent:** before porting a vanilla mechanic, list every vanilla type that touches it (the tactic that chooses,
  the behaviour that holds, any per-tick re-issue) and port them together, or name each part left out in the doc.
  When the chosen point and the held point differ, every check (cap, race, re-check) uses the held point.
- **Source:** `docs/reviews/rca-horse-stand-2026-10-19.md` rows 2, 16 and 33 to 35.

### A decision that commits troops to ground latches; a phase flip never re-decides it under another rule (horse stand, 2026-10-19)
The horse stand held only in the Defend phase, and each change of verdict reset the ground anchor, so at every contact
the ordinary race (which ignores horse) picked the ground again and could march the wall out of its choke as the
horse arrived. The gate also had no release band.
- **Why missed:** "dismount now" (a Defend-phase action) and "this is our ground" (a battle-long decision) were driven
  by one flag.
- **Prevent:** split per-phase actions from battle-long decisions. A decision that moves troops to ground latches
  when it starts and ends only at the event that ends the tactic. Repeat of
  `rca-culture-doctrine-engagement-2026-09-17.md` row 1 and phase C row 2 (edges and gates without the engine's
  hysteresis).
- **Source:** `docs/reviews/rca-horse-stand-2026-10-19.md` rows 4 and 37.

### `TeamQuerySystem.MemberCount` is one team; compare a side with `AllyUnitCount` (horse stand, 2026-10-19)
The horse stand's "outnumbered" gate compared `MemberCount` (this team only) with `EnemyUnitCount` (every enemy
team), so the player's AI ally team read as outnumbered when the player's whole side was not.
- **Why missed:** the two properties sit side by side and read as a pair.
- **Prevent:** a side-against-side comparison uses `AllyUnitCount` (it includes this team,
  `TeamQuerySystem.cs:240-249`) against `EnemyUnitCount`. Use `MemberCount` only for a question about this team alone.
- **Source:** `docs/reviews/rca-horse-stand-2026-10-19.md` row 13.

### A mission tweak stands down at `Mission.MissionEnded`; the mission keeps ticking after the result (Fell Foes, 2026-10-19)
After "you won", Fell Foes kept stopping enemy routers, who turned on cheering troops and died instead of being
captured. `CheckMissionEnd` keeps the mission in `Continuing` until the player leaves, and vanilla changes its own rules
then (`CommonAIComponent.cs:109-116` stops the winners' panicked agents). The reused battle allowlist reads only mode,
team-AI type and combat type, none of which changes at the result.
- **Why missed:** the gate was checked for which missions it admits, not for when it must close.
- **Prevent:** a mission behaviour that writes to agents checks `!mission.MissionEnded` in its gate (TAOM precedents:
  `TaomHowdahMachine.cs:82`, `HowdahCrewSpawner.cs:60`, Fell Foes).
- **Source:** `docs/reviews/rca-fell-foes-2026-10-19.md` row 2.

### A rule that admits by one test keeps by a test everything admitted already passes (Fell Foes, 2026-10-19)
The rally admitted panicked men within 5 m of the man who was hit, but kept a turned man only while a foe stood within
5 m of himself. A rallied man could be 10 m from the foes, so most ran again after a second, and each re-flee drained
the morale of the men around him.
- **Why missed:** "follow the same re-flee rule" was written without comparing the re-flee test with the admission test.
- **Prevent:** for any admit-and-keep rule (rally, latch, hold, target), check that every case the admission test lets
  in passes the retention test on the next tick; write that case as a test. Here retention uses a hold radius of twice
  the cornered radius, clamped to the 15 m bound.
- **Source:** `docs/reviews/rca-fell-foes-2026-10-19.md` row 28.

### An engine field you write must have a reader (2026-10-20)

Hard Questions and Lord Courtesies "marked a lord's holdings on the map" by setting `Settlement.HasVisited`. In
v1.5.5 the only writer is `PlayerTownVisitCampaignBehavior` and nothing reads it, in any assembly, so the reveal
changed nothing the player could see while its line promised map marks. The engine's real map mark is
`Campaign.Current.VisualTrackerManager.RegisterObject` (a tracked settlement's nameplate reads `CheckTracked`), and a
tracked plate is drawn every map frame outside the cull, so mark few.
- **Why missed:** the research confirmed the setter exists and is public; it never asked who reads the field.
- **Prevent:** before a feature writes an engine field or property for an effect the player should see, find its
  reader (grep the decompile dump for the member name across all assemblies) and name it in the plan. No reader means
  no effect: use the mechanism the UI actually reads.
- **Source:** `docs/reviews/rca-lord-courtesies-2026-10-20.md` row 1.

### A singleton adapter holds no engine objects between calls (#952, 2026-10-20)
The face adapter cached every `Hero` by id to avoid a linear `Hero.Find`, and as a process singleton it kept the last created campaign's heroes alive after the player loaded another save.
- **Why missed:** the cache was a performance shortcut and nothing cleared it.
- **Prevent:** carry the engine object inside the snapshot as an opaque handle (the `MountSnapshot` pattern), so the adapter stays stateless and references live only for one call.
- **Source:** `docs/reviews/rca-followups-949-952-2026-10-20.md` F4.
### Before a shared component's presence means a kind, list every site that attaches it (Lost Footing, 2026-10-20)
The census called an agent a creature when it carried a `BehaviorTreeAgentComponent`. Race Abilities attaches the same
component to every soldier whose race or culture has a profile, on by default, so nearly every soldier would have read as
a creature.
- **Why missed:** the plan defined the kind from the creature features, the component's best-known users.
- **Prevent:** before using a component, flag or marker as a classifier, grep every `AddComponent`/attach site of that type
  and classify by what the component holds (here the tree type), not by its presence.
- **Source:** `docs/reviews/rca-lost-footing-2026-10-20.md` rows 1 and 14.

### Read an engine getter's body and its callers before measuring with it (Lost Footing, 2026-10-20)
The census read `Agent.GetTargetPosition()` as the AI move destination. Natively it is the movement-lock target, written
only by `SetTargetPosition*` (ladders, siege engines, cheering) and (0,0) for an ordinary soldier; vanilla reads it only
while `MovementLockedState` is set. The AI destination is `GetAIMoveDestination()`.
- **Why missed:** the name fitted, and the plan's engine table listed it without reading it.
- **Prevent:** for every engine member that feeds a gate or a measurement, read its body (native when it is an icall) and
  at least one vanilla caller, and write the meaning into the plan with the citation.
- **Source:** `docs/reviews/rca-lost-footing-2026-10-20.md` row 2.

### Before gating on an engine flag, list every writer of it, vanilla first (Hammerhand, 2026-10-20)
Hammerhand declined a bash carrying `BlowFlags.ShrugOff`, meaning to spare creatures and a dwarf standing fast. Vanilla's
own shrug-off rule sets the flag whenever damage is at most the stagger threshold, and a bash or kick does 1 to 3 against a
blunt threshold of 5, so the feature almost never fired.
- **Why missed:** the plan read the flag's reader and two TAOM writers, not vanilla's writer; an existing doc row made the
  flag look like a marker of deliberate immunity. Third instance of the class (race abilities R3, Lost Footing row 2).
- **Prevent:** for every engine flag or stat a plan gates on, list each writer (vanilla first) with its citation and the
  inputs that reach it in the blow you care about. When the intent is "spare X", ask X's sources directly instead of a
  shared flag.
- **Source:** `docs/reviews/rca-hammerhand-2026-10-20.md` row 1.
### Hero.GetRelation returns the effective relation, traits included (Oaths of Service, 2026-10-19)
Topic thresholds compared `Hero.GetRelation` with config values. Its body calls
`DiplomacyModel.GetEffectiveRelation`, which adds up to plus or minus 4 from Honor, Valor and Mercy, so a
threshold of 0 could hide them from a player whose Honor opposes the companion's (the trait term is a product
of both heroes' trait levels). `ChangeRelationAction` likewise scales a positive change only, by Charm and
Honor.
- **Why missed:** the getter's name reads like a stored value; nobody opened its body.
- **Prevent:** before using an engine getter as a threshold, read its body for model calls; state the model's
  terms in the feature doc.
- **Source:** [rca-oaths-of-service-2026-10-19.md](../rca-oaths-of-service-2026-10-19.md) finding 7.
### Judge a party's fighting strength as the engine does for armies (#870, 2026-10-21)
Fire and Tribute's engage filter read `Party.EstimatedStrength`, so an army leader looked weak on its own roster,
yet engaging it brings the whole army into the battle (`PartyBase.MapEventSide` puts every attached party on the same
side). Vanilla's AI uses `Army.EstimatedStrength` for a leader (`DefaultMobilePartyAIModel` ~208), and skips parties
with `ShouldBeIgnored` and non-leader besiegers (~151).
- **Why missed:** the lone-party case was coded and the vanilla target filter was not read.
- **Prevent:** a TAOM party that picks fights copies vanilla's target filter and strength read, and pins them with an
  IL test.
- **Source:** `docs/reviews/rca-fire-and-tribute-slice1-2026-10-21.md` finding 3.

### An id read from another mod's message is that mod's key until its sender proves otherwise (co-op player attribution, 2026-10-21)
Patch113 captured the party id BannerlordCoop passes to `TroopRosterInterface.HandleOnRecruitmentDone` and TAOM
compared it with `MobileParty.StringId`. The client fills that id from `objectManager.TryGetIdWithLogging`, and
Coop keys every registered object `{typeof(T).Name}_{id}`, so the value was `MobileParty_<StringId>`, no party
matched, and no guest was ever charged.
- **Why missed:** the design read the handler that receives the id and took its parameter name as its meaning; the
  test fed a value already in the shape the code expected.
- **Prevent:** trace an id from another mod to the code that writes it, and write the test with a value of that real
  shape. Normalise it at the boundary (here `CoopRecruitAttributionPatch.ToPartyStringId`), and log once on a miss.
- **Source:** [rca-coop-player-attribution-2026-10-21.md](../rca-coop-player-attribution-2026-10-21.md) finding 1.

### Before adding "missing" behaviour, trace what the live path's own vanilla calls already do (#971, 2026-10-23)
#971 said the career button's click sound never plays, because the mixin method that held it was never added to the
view model. The live handler, the Patch27 postfix, already called `CharacterDeveloperVM.ExecuteDone`, whose close callback
(`GauntletCharacterDeveloperScreen.CloseCharacterDeveloperScreen`) plays the same `event:/ui/default`. The first fix
added a second call and doubled the sound.
- **Why missed:** the issue proved the dead copy was dead (the UIExtenderEx attribute filter, the brush) and inferred
  the effect was absent, without reading the vanilla methods the live path calls.
- **Prevent:** when an issue says "X never happens", find the path that runs and read each vanilla call it makes, one
  level into callbacks, before adding X. An in-game check on the old build settles it in seconds; ask for one when the
  trace is not conclusive.
- **Source:** [rca-career-click-sound-971-2026-10-23.md](../rca-career-click-sound-971-2026-10-23.md) finding 1.

### Hero parent and child lists are never pruned: every reader checks the current link (Lines of Descent, 2026-10-23)
`Hero.Father` and `Hero.Mother` setters add the hero to the new parent's children and never remove it from the
old parent's list, so a parent's `Children` can hold a child whose father is now someone else. The family tree
builder rejected such stale children, but the relation search over the same lists did not, and labelled a hero
"Son of" a man who is no longer his father.
- **Why missed:** the stale-link rule was found while building the tree and was not carried to the second reader
  of the same lists.
- **Prevent:** when you find an engine-data trap, grep every reader of that data in the change and apply the
  rule once, in a shared helper; test each reader with the stale case.
- **Source:** [rca-lines-of-descent-2026-10-23.md](../rca-lines-of-descent-2026-10-23.md) finding 2.

### Hero.AllAliveHeroes excludes a Disabled hero: when you already hold the Hero, use it (Hearth Roll, 2026-10-23)
The clan screen tint read the relation through an adapter that looks the hero up again by id in
`Hero.AllAliveHeroes`. A companion sent away on an issue's alternative solution is Disabled
(`IssueBase.StartIssueWithAlternativeSolution` -> `DisableHeroAction`), and `CampaignObjectManager` moves a Disabled
hero into its dead-or-disabled list, so the lookup failed, the adapter returned 0, and that companion's row was never
tinted while the clan screen still listed it.
- **Why missed:** the plan reused the adapter to avoid a new interface; `AllAliveHeroes` is TAOM's lookup convention
  (the field commission entry above), which is right for "is this hero alive" and wrong for a hero the caller already
  holds.
- **Prevent:** in a view-model mixin or any boundary that already has the `Hero`, read it directly
  (`Hero.MainHero?.GetRelation(hero)`). A by-id lookup that must also find away, captive or disabled heroes uses
  `Hero.Find`, which walks the dead-or-disabled list too. It does not find a dead wanderer, notable or rebel that
  `UnregisterDeadHero` removed from that list; a lookup that must still see such a hero keeps `Hero.FindFirst`
  (`rca-messenger-pricing-2026-10-23.md`, follow-ups).
- **Source:** [rca-hearth-roll-2026-10-23.md](../rca-hearth-roll-2026-10-23.md) finding 1.
### Before gating a decision through a GameModel, list every engine path to the outcome (Sworn Anew, #869, 2026-10-24)
Sworn Anew gates a captured lord's offer to join a ruler. The plan overrode `DefectionModel`, but vanilla v1.5.5
already offers a ruler a "join us, and be set free" line to a prisoner that never asks that model. A model override
alone would have left it open: a Gondor ruler could recruit a captured Mordor clan leader.
- **Why missed:** the plan listed the callers of the model it meant to override and stopped. The conversation line
  reaches the same outcome by a second road, and only the planning architect traced it.
- **Prevent:** before gating an outcome through a GameModel, list every engine path that produces the outcome (the
  model's callers, the conversation lines, the campaign behaviors) with a line cite each, and gate each one. Apply the
  same verdict from one shared rule, not a second copy.
- **Source:** `docs/reviews/rca-sworn-anew-2026-10-24.md` finding 1.

### Force a party screen Done only when it is bound to the live roster you mean to protect (Sworn Anew, #869, 2026-10-24)
The H4 lesson above says to commit an open party screen after a roster write made from a conversation. Hard
Questions, Tokens of Esteem and Sworn Anew did that on any open party screen. On the ransom-broker screen, which
holds cloned rosters and a Done handler that sells again, a forced Done would sell prisoners and ransom heroes a
second time.
- **Why missed:** the lesson was precise about what to do and silent about when not to, so the builders copied it
  unguarded and no test opened a screen that was not the main party's.
- **Prevent:** call `PartyScreenCommit.CommitIfMainParty`: force Done only on a screen whose right owner is the main
  party, and skip the one mode whose Done handler is not idempotent (the ransom screen with prisoners on the broker
  side). A prison-roster check alone drops commits that protect the item roster. Never call `DoneLogic(true)` on the
  first `PartyState` you find. Any new forced Done goes through that helper.
- **Source:** `docs/reviews/rca-sworn-anew-2026-10-24.md` finding 2 (a second occurrence of
  `rca-hard-questions-2026-10-19.md` H4).

### A conversation can open from the ransom screen: refuse a deed that its cloned rosters would undo (#1001, 2026-10-26)
The backstreet ransom screen lists clones of the party rosters, never writes them back, and allows Talk. Hard Questions
killed a captive from it; he stayed listed, and selling him ransomed him back to life (`ChangeState(Released)` has no
dead-hero guard) and paid for him. Sworn Anew already refused on that screen; Hard Questions, written first, did not.
- **Why missed:** the commit lesson above taught when to force Done; nobody listed which screens a conversation can
  open from, and the one that can never be committed.
- **Prevent:** a conversation line that changes a hero or a roster refuses while the top `PartyState` is in ransom mode
  (`LastOrDefault<PartyState>()`, never `ActiveState`: the conversation is a mission pushed above the screen), and a
  source pin holds the probe. A gift that writes the live rosters after the talk hides itself under any open party
  screen instead (Notable Services, #899).
- **Source:** `docs/reviews/rca-hq-ransom-screen-2026-10-26.md` finding 1.
### A bulk engine action prices and notifies per unit: quote from the same per-unit model (Provender-master, 2026-10-23)
`SellItemsAction.ApplyInternal` re-prices every unit, and a town re-stocks after each one (`RosterUpdatedEvent` to
`TownMarketData.AddNumberInStore`), so n units cost more than n times the first price; every call the player pays also shows
a gold notice and a coin sound (`DefaultNotificationsCampaignBehavior`). Quote and size a purchase from the per-unit prices
(`TradeItemPriceFactorModel.GetPrice` over the falling `InStoreValue`; a village sale moves no price), and make one call
per batch.
- **Why missed:** the plan read the action's signature, not its loop; the test fake priced every unit flat.
- **Prevent:** before calling an engine action with a count, read its loop for per-unit pricing, events and notices.
- **Source:** `docs/reviews/rca-provender-2026-10-23.md` row 2 and S1.

### Conversation option text resolves after every condition: give each line its own variables (Provender-master, 2026-10-23)
`ConversationManager.GetSentenceOptions` keeps an unresolved copy of each option's text, and `MissionConversationVM`
resolves them all after the conditions have run (`ConversationItemVM`), so player lines that set the same
`MBTextManager` variable all show the last line's value.
- **Why missed:** caught before review by reading the view; it would have shipped otherwise, since only the game shows it.
- **Prevent:** every player line sets variables no other line on the same token uses; a test pins it from the source.
- **Source:** `docs/reviews/rca-provender-2026-10-23.md` row S3.
### A remote conversation is an encounter: audit its setup as well as its lines (2026-10-23)

The messenger session rules hid every dialog line that moves a party, and the review then found that Messengers'
own setup moved one. For a target in a settlement it calls `PlayerEncounter.EnterSettlement`, and
`EnterSettlementAction.ApplyForParty` attaches a main party that is in an army it does not lead to that army when the
leader is in the settlement; `PlayerEncounter.Finish(true)` then leaves the attached party in place. No dialog line was
involved. The same pass found three more lines that hand things over or move a hero with no presence check (clan
troop and inventory exchange, companion recall, a gift line).
- **Why missed:** the plan listed the dialog consequences that move a party and treated the encounter the
  conversation runs in as neutral.
- **Prevent:** before a feature opens a conversation the player is not physically part of (a messenger, a remote
  hail), list what its encounter setup does (`PlayerEncounter.Start`, `SetupFields`, `EnterSettlement`, the
  mission it opens and `Finish`), read each engine body for party, army, position and roster writes, and then sweep
  every reachable dialog consequence for the same writes. Gate the feature's lines on one shared "remote
  conversation" flag rather than one check per feature.
- **Source:** `docs/reviews/rca-messenger-session-rules-2026-10-23.md` findings 1 and 4.

### A substitute for an engine object keeps the engine object's side effects (Provender-master remote selling, 2026-10-24)
A trade screen built over a roster of its own lost what the town's roster did in vanilla's screen: every sale raises the
category's store value (`RosterUpdatedEvent` to `TownMarketData.OnTownInventoryUpdated`) and lowers the next price, so a
player could sell hundreds of items at full price. The fix adds the session's sold value to the store value in the market
data. Before replacing an engine object (a roster, a listener, a close path), list what it does besides its main job.
- **Why missed:** the plan copied a reference shape (an empty merchant roster) without asking what vanilla's roster did.
- **Prevent:** for each substituted engine object, the plan names its events and side effects and how each is kept.
- **Source:** `docs/reviews/rca-provender-sale-2026-10-24.md` row S1.
### A value vanilla hides from the player stays hidden in TAOM's new readers (#907, 2026-10-24)
The new Age filter on the encyclopedia hero list sorted heroes by their real age, although vanilla hides an unmet
hero's age on the list and the page through `InformationRestrictionModel.DoesPlayerKnowDetailsOf`. TAOM's "Show all
encyclopedia characters" setting (on by default) masked the leak in normal play.
- **Why missed:** the brief listed the age read's edge cases (dead heroes, future birthdays) but not the visibility
  rule vanilla applies to the same value.
- **Prevent:** before a feature reads a hero fact the player sees (age, traits, relations, wealth), find where vanilla
  displays it and copy its visibility check into the new reader; test with a hero the player does not know.
- **Source:** [rca-encyclopedia-filters-2026-10-26.md](../rca-encyclopedia-filters-2026-10-26.md) finding 1.
### A party screen's mode decides what it lists: TroopsManage hides every prisoner (Notable Services, #899, 2026-10-26)
The Give Men screen moved troops and prisoners but opened in `PartyScreenMode.TroopsManage`, copied from a troops-only
gift. `PartyVM` sets `ArePrisonersRelevantOnCurrentMode` false for TroopsManage and QuestTroopManage (`PartyVM.cs:2059`),
and the prefab hides both prisoner panels; only the D hotkey still moved prisoners, unseen. Half the feature was
unreachable while every service test passed.
- **Why missed:** the mode was copied with the screen, and the tests drive the done delegate directly.
- **Prevent:** choose the mode from what the screen must list: TroopsManage for troops only, PrisonerManage for
  prisoners only, Shared for both (it differs from TroopsManage only in that flag; Normal unlocks the map bar, Loot adds
  leaving prompts). Pin the mode in a wiring test, and put "prisoners show on both sides" in the in-game checklist.
- **Source:** `docs/reviews/rca-notable-services-2026-10-26.md` finding 1.

### Show the relation change the grant returns, not the change you asked for (Notable Services, #899, 2026-10-26)
The gift notice printed the requested gain. `ChangeRelationAction` passes every change through
`DiplomacyModel.GetEffectiveRelationChange` (Charm, perks, Honor) and the relation caps at 100, so the change that lands
differs; `IRelationGrantService.Grant` returns it.
- **Why missed:** the test fake returned the ask, so asked and landed were always equal.
- **Prevent:** a notice reads the value `Grant` returns, and a test fakes a landed value that differs from the ask.
  Prefer vanilla's localized `str_your_relation_increased_with_notable` text (as Tokens of Esteem does) over a new key.
- **Source:** `docs/reviews/rca-notable-services-2026-10-26.md` finding 3.
### Read the engine's fallback before compensating for a missing role (enlisted survival redirect, 2026-10-26)
The healing model redirected an enlisted player's survival roll to his commander's party, on the premise that his own
one-hero party had no surgeon. Vanilla's effective surgeon falls back to the party leader, so the player already rolled
with his own Medicine and Cheat Death, and the redirect made some players more likely to die.
- **Why missed:** the comment stated the premise. The 2026-08-08 review did read the effective-role getters and their
  leader fallback, but applied them to the commander's party and never to the player's own party.
- **Prevent:** before code that makes up for an engine gap (a missing role, perk or bonus), read the engine getter that
  fills that role and quote its fallback in the comment. If the fallback already covers the case, delete the workaround.
- **Source:** [rca-camp-work-2026-10-26.md](../rca-camp-work-2026-10-26.md) Follow-ups.

### An engine rewrite can add unguarded reads to a method TAOM never patched (HeroHelper.GetLastSeenText, crash 9b2a103e, 2026-10-26)
v1.5.x rewrote vanilla `HeroHelper.GetLastSeenText`. The v1.4.8 method read only `LastKnownClosestSettlement`; the new one
reads `partyBase.LeaderHero` and `Army.LeaderParty.LeaderHero` with no null check. Vanilla lets bandits take a lord
prisoner (`MapEvent.CaptureDefeatedPartyMembers`), and `PartyBase.LeaderHero` is null for them, so opening the page of
such a lord the player knows ended the game. TAOM's map carries over 1,000 bandit parties (1,065 in the bundle's MapLoad
census), which makes the state common. Patch123 contains it.
- **Why missed:** the v1.5.x bump checked methods TAOM patches, binds or calls. This one TAOM never touches; only the
  encyclopedia calls it.
- **Prevent:** at an engine bump, scan the body diff of UI helpers that format another object's links
  (`EncyclopediaLinkWithName`, `.Name` on a `LeaderHero`) for new reads through a nullable getter, and ask which states
  TAOM makes common (leaderless captors, a lord without a party) that vanilla rarely reaches.
- **Source:** player crash bundle 9b2a103e (v2.0.34); [registry](../../reference/harmony-patch-registry.md#patch123_lastseentextguard).
### Before keying a feature on a conversation partner, list every place vanilla spawns that partner (Inn Rounds, #901, 2026-10-26)
The house round assumed that talking to a tavern keeper means the player is in the tavern. Vanilla also places a keeper
in the town centre by day wherever the scene has a `spawnpoint_tavernkeeper` (`TavernEmployeesCampaignBehavior.cs:118-123`),
and three live TAOM centre scenes have one, so the round was priced on a room the player was not in.
- **Why missed:** the plan read the dialog token the feature hooks, not the spawn code that decides where that partner stands.
- **Prevent:** when a line's rule depends on where the conversation takes place, grep the partner's spawn code for every
  location it is added to, and test the location the conversation actually runs in (`CampaignMission.Current.Location`),
  not the partner's occupation.
- **Source:** `docs/reviews/rca-inn-rounds-2026-10-26.md` finding 1.

### `SetDoNotMakeNewDecisions(true)` does not stop a party's own initiative everywhere (#870, 2026-10-27)
A pinned Fire and Tribute host still takes initiative when its best target fights at, or besieges, the host's target
settlement: `MobilePartyAi.GetBehaviors` (v1.5.5 `MobilePartyAi.cs:485-486`) applies the initiative result in that case
despite the flag. An own-side rule written for the other party's decision only would let the host attack a friend.
- **Why missed:** the design took "the host makes no new decisions" from the adapter's pin call without reading the
  branch that consumes the flag.
- **Prevent:** before relying on `DoNotMakeNewDecisions` to silence a party, read `MobilePartyAi.GetBehaviors`; a rule
  about a pair of parties in `MobilePartyAIModel` checks both directions.
- **Source:** [rca-fire-and-tribute-own-side-2026-10-27.md](../rca-fire-and-tribute-own-side-2026-10-27.md) finding 4.

### Read the engine path to its effect before an engine claim goes into a decision for Mike (#1040, 2026-10-27)
A reviewer summarised the v1.5.6 parley modifier as "a Ctrl click on an enemy lord now parleys", and that sentence
went into the bump record and into a question Mike answered. `MapScreen.HandleMouse` routes a click released over
any party or settlement to `HandleParleyClick` while `MapParleyModifier` is held and issues no move order, so a
TAOM turbo click (Ctrl + Space) on a friendly town stopped moving the party. Mike decided again on the corrected
scope and chose a fix in the same release.
- **Why missed:** the claim was relayed from a summary without reading the click handler. `evidence-over-claims.md`
  A4 already requires a spot-check of a subagent's load-bearing claim before relaying it.
- **Prevent:** before a question to Mike rests on engine behaviour, read the call path from the input to its effect
  in the installed DLL, and quote the method and line in the question.
- **Source:** [rca-engine-bump-v1-5-6-2026-10-27.md](../rca-engine-bump-v1-5-6-2026-10-27.md) finding 2; #1040.

### Read every reader and guard of an engine member before a design relies on it (#1054, 2026-10-29)
Three Staged Siege defects were one engine member each, read only at its name. `TacticComponent.StopUsingAllMachines`
stops every formation of the team on every siege weapon with no `IsAIControlled` check (TacticComponent.cs:528-550), so a
stage tactic on the player's team undid a player general's own ram and ladder orders. Swapping to a custom reinforcement
timer left `GlobalReinforcementInterval` at 3 s, and under that timer its only reader is BattleEndLogic's rout grace
(`GetReinforcementInterval + 3`, BattleEndLogic.cs:299, :335), so a held reserve could not save a fleeing side.
`Formation.TransferUnits` silently refuses a formation that is not `IsSplittableByAI` (Formation.cs:2157-2160), so a
detachment taken from a player general's troops never formed.
- **Why missed:** the spec read each member's signature and its obvious caller, not its body, its guard clauses or every
  other reader. `rca-lost-footing-2026-10-20.md` named the same planning gap.
- **Prevent:** before an engine member goes into a spec, read its body and grep every caller of the value it reads or
  writes in the installed DLL. A tactic added to every team must ask whether the player commands the side
  (`Team.IsPlayerAlly && Mission.PlayerTeam.IsPlayerGeneral`) before it stops machines, because `StopUsingAllMachines`
  clears `ForcedUse` on every engine of the side (TacticComponent.cs:536-540); before it touches its own team's formations,
  ask `Formation.IsAIControlled` (`Team.IsPlayerGeneral` reads true on every team but the player's, Team.cs:213,
  Mission.cs:739-745). A replaced timing mechanism must leave no value another engine check still reads.
- **Source:** [rca-staged-siege-2026-10-29.md](../rca-staged-siege-2026-10-29.md) findings 1 to 3.

### Approve a reinforcement batch once, never on every engine tick (#1054, 2026-10-29)
Each true answer from a custom reinforcement timer runs `CheckReinforcementBatch`, which, while a batch is active, resets
every formation's spawn slot (`ResetReinforcementSpawnedUnitCountsPerFormation`, MissionBattleSideSpawnContext.cs:224-233,
:503-517). A softlock read from a count sampled every 0.5 s kept approving between samples, so the troops of one batch
would have spawned stacked on slot 0.
- **Why missed:** the fix moved a live per-tick count to a per-pass cache without asking what each extra approval costs.
- **Prevent:** a timer's `Check` answers true only while the condition is still true now; refresh the condition from the
  event that ends it (here, the first agent built for that side), not only from a periodic sample.
- **Source:** [rca-staged-siege-2026-10-29.md](../rca-staged-siege-2026-10-29.md) finding 21.

### A mission end TAOM makes through MissionEnded needs its own player cue (#1054, 2026-10-29)
When a TAOM `MissionLogic` ends a battle by returning a result from `MissionEnded` while enemies still stand, vanilla's
`BattleEndLogic` shows no "battle won" line, no "press Tab to view results" hint and no victory cheer: it shows them only
for a depleted or retreating enemy (BattleEndLogic.cs:106-111, :134-143, :160-167). The mission also does not close by
itself (Mission.cs:4850). Staged Siege hit this twice: the lord's hall win (Phase 2) and the custom battle win (Phase 3a).
- **Why missed:** each new end path was written for its result, not for what the player sees after it.
- **Prevent:** every TAOM-made end announces itself once, when the engine accepts the result, with vanilla's own strings
  (`str_battle_won`, then `str_battle_won_press_tab_to_view_results` with `leave_key` set as BattleEndLogic.cs:110-111
  does); `StagedHallMissionAdapter.AnnounceHallTaken` and `StagedSiegeMissionAdapter.AnnounceVictory` are the models.
  Say in the feature doc how the player leaves while defenders still stand.
- **Source:** [rca-staged-siege-phase3a-2026-10-29.md](../rca-staged-siege-phase3a-2026-10-29.md) finding 1;
  [rca-staged-siege-phase2-2026-10-29.md](../rca-staged-siege-phase2-2026-10-29.md) finding 5.

### An engine method's EFFECT is a decompile question too: quote the line that produces the effect you rely on (Fords of War, 2026-10-31)
Four engine calls in one feature did less than their names say. `Mission.AddCustomMissile` passes a damage bonus of
`0f` (Mission.cs:4961), so a missile carries only its own item's damage: a tower firing `bodkin_arrows_a` hit for about
3. `WorldPosition.IsValid` tests the 2D position and the scene pointer, not the navmesh (WorldPosition.cs:41-51), so an
"off the navmesh" guard never fired. `MissionEquipment.SetAmountOfSlot` sets the managed count only; the engine's ammo
change is `Agent.SetWeaponAmountInSlot` (Agent.cs:2292). `DeferredCallbackQueue.RunOrDefer` runs at once on the main
thread, so a "parked" tower fall ran inside the native hit callback. Every call passed its binding test, and two
architect checks verified the same members.
- **Why missed:** a binding test pins that a member exists, and the checks were asked to verify signatures. This is the
  EFFECT form of the COST lesson above, so the pattern is now a repeat.
- **Prevent:** for every engine call an adapter relies on for an effect (damage, validity, ammo, thread, ordering),
  the spec or the adapter's comment quotes the engine line that produces that effect; a reviewer who cannot find
  that line marks the effect UNVERIFIED, not verified. A sentence about engine behaviour in a doc or comment gets the
  same treatment (the spec also claimed the engine closes a finished mission after 30 s, which the Staged Siege lesson
  above already disproved), and so does a mechanism relayed from a reviewer's report into a fix brief: the dread-aura
  doc named the wrong behaviour as the one that turns panic into a rout because the brief copied a lens's claim
  unopened.
- **Source:** [rca-fords-of-war-2026-10-31.md](../rca-fords-of-war-2026-10-31.md) findings D2, D6, D7, D17, P3, R7.

### Read the raise order of two engine events before a listener depends on it (Staged Siege run report, 2026-10-31)
`StagedSiegeCampaignLog` logged the staged settlement's map event end and then cleared its record, so it expected the
owner change to come first. `MapEvent.FinalizeEventAux` raises `OnMapEventEnded` (MapEvent.cs:1737) and only then calls
`Component.OnBeforeMapEventFinalize()` (:1738), which raises `SiegeCompleted` (SiegeAssaultEventComponent.cs:248) and so
the owner change (KingdomManager.cs:260, ChangeOwnerOfSettlementAction.cs:94). The owner line would never have been
written.
- **Why missed:** the spec took the order from the event names ("ended" sounds last). This is the ORDER form of the
  EFFECT lesson above, found the same day.
- **Prevent:** when a listener's state depends on which of two events fires first, the spec quotes the raise site of
  each, with the lines that fix the order, and says whether the chain is synchronous. A test drives the events in the
  vanilla order.
- **Source:** [rca-staged-siege-run-report-2026-10-31.md](../rca-staged-siege-run-report-2026-10-31.md) row 0.

### Never drive a one-way engine state backward through a setter that allows it (Fords of War towers, 2026-10-31)
Fords tower regeneration raised `DestructableComponent.HitPoint` on a damaged tower. The engine derives the shown
damage stage from `HitPoint` on every hit (`CalculateNextDestructionLevel`), so a healed tower computed stage 0 and
`ReplaceEntityWithBrokenEntity` read `_destructionStates[-1]` after it had hidden the model and turned its physics
off. The exception was swallowed and the tower stayed invisible and unhittable.
- **Why missed:** the setter is public and takes any value, so the adapter treated `HitPoint` as plain data. The
  stage swap is one-way (debris is detached and thrown), which only the method bodies show. This is the EFFECT form
  of this file's member-name lesson, the third time in this feature (RCA rows D2, D6).
- **Prevent:** before a TAOM write raises or resets an engine value, read every engine method that reads it and
  name the state it drives; if that state only moves one way, use the engine's own hook (here the public
  `OnCalculateDestructionStateIndex`, which `CastleGate` uses) or do not write. Rule: `.claude/rules/adapters.md`
  "A destructible's shown stage must only move forward".
- **Source:** [rca-fords-of-war-2026-10-31.md](../rca-fords-of-war-2026-10-31.md), night addendum, row R2.

### Agent.FadeOut does not unlink a rider, so never fade a mount a soldier holds or has chosen

Native `FUN_1805EFC10` (v1.5.6) unlinks rider and mount on state 5, the kill path, and does not on state 2, the path `IMBAgent.FadeOut` takes. A rider left holding the faded mount reads it on its next parallel update (`Agent.ParallelUpdateCachedAndFormationValuesForAIAgent`, `MountAgent?.WalkingSpeedLimitOfMountable`) and crashes at `TaleWorlds.Native.dll+0x6E5BCD`. `Mission.MountsWithoutRiders` does not make a horse safe: a dump showed a rider whose `_cachedMountAgent` was the horse while the horse's `_cachedRiderAgent` was null. Vanilla's only cleanup (`SpawningBehaviorBase`) waits 30 s and uses `FadeOut(false, false)`.

**Why missed:** the housekeeping pass read the riderless list as the proof that nobody was on the horse, and no unit test can reach native state. The crash came once in seven long matches with no managed error, and the launcher killed the game before it could write a dump, so it stayed unnamed for a day.

**Prevent:** `RiderlessMountRule`. A native crash in an unattended run needs `--keep-on-crash` from the first run, so that a dump exists.

**Source:** crash bundle 2026-11-03_03.04.08, run 20261102-201444, Fords of War.

### Trace every reader of a vanilla behavior before you leave it out of a mission's list

The Long Defeat spike copied vanilla's custom siege list without the spawn logic, on the claim that the AI reads none of the removed types. A grep of the named classes agreed. `TeamQuerySystem` reads `IBattlePowerCalculationLogic` by interface with no null check, and vanilla's own implementation reads the spawn logic. `GeneralsAndCaptainsAssignmentLogic` asks a game model that reads the spawn logic. `SiegeDeploymentHandler` was the only subscriber that set deployed engines' hit points. Both reads threw at 0.5 s into the mission, one of them on the AI thread outside every catch.

- **Why missed:** the check asked whether named classes mention named types. The engine couples behaviors through interfaces looked up by type, through game models and through events, none of which that grep sees. Fords of War's recipe looked like proof, but it runs no team AI, so it never reached these paths.
- **Prevent:** for each behavior removed from a vanilla list, grep the whole engine for the type and for each interface it implements, then for each subscriber of each event it raises or handles. Follow game models too. Name what you checked, and treat a sibling mission as evidence only for the paths it runs. The two known answers are in [the lifecycle doc](../../reference/engine/mission-and-missionbehavior-lifecycle.md).
- **Source:** [rca-long-defeat-spike-2026-11-03.md](../rca-long-defeat-spike-2026-11-03.md), rows 1, 2 and 11.

### Trace the branch before you state why an engine value matters

I chose a constant team power for the right result and gave a false reason: that a running total starts wave 2 near half, from `TacticBreachWalls.cs:596`. That branch needs the tactic's indicators still null, and a new tactic has already built them from `RemainingPowerRatio` (:26) on the way there. So a running total starts each wave at 1.0. I told the maintainer the false reason and wrote it into a comment and an engine doc.

- **Why missed:** the line says what I expected, and I did not trace how control reaches it. The behaviour I wanted was right, so nothing failed.
- **Prevent:** before writing "X happens because of line N", trace the path into line N from the call in question. A reason in a standing engine doc outlives the code it was written for, so it gets the same proof as the code.
- **Source:** [rca-long-defeat-spike-2026-11-03.md](../rca-long-defeat-spike-2026-11-03.md), row 14.

### A default key clears every category on the mission's scene layer

`MissionScreen` registers six hot key categories on its scene layer (`MissionScreen.cs:389-394`). The Seat's first default, `B`, is also game key 36 in `GenericCampaignPanelsGameKeyCategory`, which `MissionSingleplayerViewHandler` reads in every campaign mission (37-127), so each press also printed "Can't access banner window right now!".
- **Why missed:** the contract's key check read the combat and chat categories and stopped. A comment at `TaomRealmBordersHotKeyCategory.cs:26-28` already said the panels bind `B`.
- **Prevent:** choose a default against all six categories and TAOM's own keys, and pin it with a test in the shape of `Default_IsUnboundInTheCategoriesTheMissionSceneLayerReads`.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), row 2.

### Agent fields vanilla writes from the pre-mission tick are written from the mission tick

The Seat's stand fast wrote `MovementFlags`, `MovementInputVector`, `EventControlFlags` and `HeadCameraMode` from the key press in the screen tick, which may overlap the agent tick. Vanilla writes those four only from `OnPreMissionTick` (`MissionMainAgentController.cs:239`, 419). The fix writes them from `OnMissionTick` behind a volatile flag, with `MissionThreadGuard.NoteCall`, and needs no queue. A paused mission still reaches `OnMissionTick`, with a `dt` of 0.
- **Why missed:** the contract deferred the event handler and treated the key path as safe because it runs on the main thread. "Main thread" does not mean "not overlapping the agent tick".
- **Prevent:** before writing an agent field from a screen tick or a UI callback, find which tick vanilla writes it from. An engine event and a key press that both need the write set one flag, and the mission tick does the work.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), row 14.

### Read every branch of an engine method you call for its side effect

The Seat borrowed `IMissionListener.OnMissionModeChange` for its return glide. With no agent to follow, its branch zeroes the bearing and the elevation (`MissionScreen.cs:4576-4582`), and the first-person path of `UpdateCamera` (1676) ignores the position it seeds. The contract had read one branch of each, so a leave after the hero fell zeroed the look, and the check said the glide had passed. The elevation also kept what `HandleUserInput` integrated during the stay on every leave outside Battle.
- **Why missed:** the method was read for the case the feature wanted.
- **Prevent:** for an engine method called for its side effect, list each branch and each later reader of what it writes, and say what happens in each. Report a path that does not do the work as its own check result.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), rows 5, 17 and 18.

### A search for callers misses a method group: search the bare name

Every review of the Seat listed `Enable()` and `Disable()` callers of `MissionMainAgentController` and found one board game. `MissionMainAgentController.cs:190-193` itself subscribes both as method groups (`OnRoundStarted += Disable`, `OnPreparationEnded += Enable`), so a round-based multiplayer mode would reopen the gate under the Seat. A partial Codex pass and the convergence lens found it by tracing the writers of `_activated`. TAOM does not run in such a mode, so this ended as a named limit, but the review had not known to ask.
- **Why missed:** the searches carried the call parentheses or a receiver dot, so `+= Enable` matched nothing. The first search that used `+=` also ran over `_categories_v1.5.6`, which holds no `TaleWorlds.MountAndBlade.View` types, and it returned an empty result with no error.
- **Prevent:** to list what reaches a method, search the bare name with `\bEnable\b` in the type's own file as well, and read each `+=`. Make the search find one known hit first, then trust an empty result. Say which pattern and which scope you searched.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), row 40.

### A core interface and a null adapter need a core caller

ADR-013 puts client-only assemblies in `TAOM.Client` behind a core interface with a null. The Seat's contract applied that shape to its screen adapter, whose only consumers are client types. `TAOM.Client` does not load on a server, so the null could never run. It cost 43 lines, a `Bind` method on a shared instance, and a "not bound yet" guard on every member. `DedicatedServer` in the mission facts had the same cause: its only producer is in the client.
- **Why missed:** the contract copied the ADR's shape without asking the question the ADR answers: which core code calls this?
- **Prevent:** before adding a core interface for a client type, name the core caller. With none, the interface and the adapter stay in the client, and the view builds the adapter per mission (`BattleActionBarMissionView.cs:178`).
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), row 39.

### `InputContext.IsKeyPressed` allocates on every call: test the static first on a per-frame path

`InputContext.IsKeyPressed` runs `CanUse`, which calls `Input.GetClickKeys()`, and the engine's body makes two engine calls and returns a new `InputKey[2]` or `InputKey[3]` each time (`EngineInputManager.cs:161-175`). A view that runs in every mission paid that each frame while its doc said "one key test". The static `TaleWorlds.InputSystem.Input.IsKeyPressed(key)` is one read, so test it first and let the layer's context decide only on a real press.
- **Why missed:** the name reads as cheap, and no earlier wave opened `InputContext`.
- **Prevent:** a `[DefaultView]` runs for every player in every mission. Read the body of each engine call on its per-frame path, including the ones with cheap names.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), row 34.

### Trace every order kind before you state what an engine reading means

The Marshal's Word contract said a target shift on a marching company "means a later order moved it". Charge, Stop and Retreat move nobody's order position (`MovementOrder.cs:178, 552, 690-691, 1248-1250`, `Formation.cs:862, 907, 2485-2490`), so the shift stayed small and the pace table kept slowing a company the player had told to charge. The fix asks the formation which order it is on, and treats anything but its Move, or AI control, as a huge shift.
- **Why missed:** the sentence read as a description, not a claim. The builder and the checker compare code with the contract, so a wrong contract line passes both. Lens 5, lens 2 and Codex found it because they read the engine.
- **Prevent:** when a spec says what a reading means, list every producer of a change to that reading and every order that leaves it alone, with the line of each. A field that "changes when X" also needs the list of what does not change it.
- **Source:** [rca-marshals-word-m1-m2-2026-11-04.md](../rca-marshals-word-m1-m2-2026-11-04.md), row 1.
### Read a game key by id only where its category is registered

`InputContext.IsGameKeyPressed(int)` indexes `_registeredGameKeys` and dereferences the slot (`InputContext.cs:226-233`), and a slot stays null unless a category that holds the key was registered on that context. The order keys are registered on the mission's scene layer only by `MissionGauntletSingleplayerOrderUIHandler.cs:95-97`, so reading them in a town, an indoor scene, a village, an arena practice, a duel or an alley throws. The Seat of Seeing read them every seated frame with one setting on, and that setting faulted the feature in each of those missions.
- **Why missed:** the setting defaults off, the field trial runs one battle, and the fake's read cannot throw. Hot keys by name are safe on an unregistered id, so the two kinds of read looked alike in the code.
- **Prevent:** before reading a game key by id, name who registers its category on that context, and read the key only where that holds, for example while the panel that needs it is open. For a read that a setting adds, write a test that asserts no read happens where the handler is absent, and add a person's row for the mission kind with the least in it.
- **Source:** [rca-seat-of-seeing-s2-s3-2026-11-04.md](../rca-seat-of-seeing-s2-s3-2026-11-04.md), row 5.
### A spawn place you compute skips the layout's filter, so a scene with floors takes the soldier to the wrong one

The Long Defeat spike copied the shape of Fords of War's spawn recipe, a grid of positions around a frame. At Helm's Deep the frame stood on a terrace at height 26.5, and most of the garrison stood at height 0.0 in the caves under it. Three died from the fall in the first 5 s. Vanilla passes no position. Its layout offers only slots that native `BatchFormationUnitPositions` accepts, spreading out from the frame (`Formation.cs:669-671`, `LineFormation.cs:495-497`), and `Mission.cs:3983-3985` then pulls a slot with no navmesh back toward the frame. When the slots run out, every remaining soldier stands on the frame point (`Mission.cs:3992-3995`).

- **Why missed:** Fords of War's clean runs looked like proof of the recipe, and they all used one lane scene. A static review cannot see a scene's floors, and the run's judge read only whether its lines were present.
- **Prevent:** on a scene with more than one walkable level, use the deployment plan and pass no position. A spike that spawns agents reads their height and navmesh back and logs a verdict, so a wrong floor is a failed line and not a person's report. When you replace a failing path, ask how the new path fails, and make the read-back see that as well (here, a pile on the frame point).
- **Source:** [rca-long-defeat-spike-2026-11-03.md](../rca-long-defeat-spike-2026-11-03.md), rows 21, 22 and 26.

### When a mission leaves out vanilla's ending, write how its fight ends

The Long Defeat spike leaves out `BattleEndLogic` and forbids retreat. Its waves then had no ending: the last 7, then 6, attackers and 31 defenders stood apart until the run's limit, and one soldier in a later wave never left the spawn area. Nothing threw, and every log line looked healthy. My first rule for this felled every standing attacker, and at Minas Tirith it felled 35 with 2 defenders left, and the judge read a clear.

- **Why missed:** the review of removed behaviors asked who reads them, and not what they do for the mission. Nobody read the plan for how a fight ends.
- **Prevent:** when a mission removes an ending (a retreat, `BattleEndLogic`, a win check), write down in the plan what ends the fight in each state: both sides alive and apart, one soldier stranded, the attackers winning, everyone fleeing. An ending you add must not be able to turn a loss into a win, so test it against the state where the other side is ahead. Log a line when each rule fires, and let the result count those lines. Run it to the end once before you trust a long mission.
- **Source:** [rca-long-defeat-spike-2026-11-03.md](../rca-long-defeat-spike-2026-11-03.md), rows 31 and 36.

### The engine's gates ignore visibility, so read a scene's hidden gates before you trust a siege lane

`TeamAISiegeComponent` takes `InnerGate` and `OuterGate` by tag from all active gates, with no visibility check, and a hidden `CastleGate` returns from `OnTick`, so it never opens. Helm's Deep hides an inner gate at height 32.5. The Middle lane therefore stays closed, and `BehaviorAssaultWalls` stays in `AttackEntity` with soldiers standing at a gate that nothing draws. I had filtered hidden gates out of my own log line, which hid the cause, and I told a reader the cause was constant team power.

- **Why missed:** the log filter came from a correct wish, to show only real gates. The false reason sounded right, and it did remove the other ways out.
- **Reach (a scan of the live `TAOM_Map` scene files, 2026-11-04):** 5 of the 30 scenes with castle gate prefabs hide an inner gate: `taom_rohan_castle_helms_deep_forceatmo` and `taom_gondor_castle_001_forceatmo` have no other inner gate, and `taom_gondor_castle_002_forceatmo`, `taom_gondor_castle_003_forceatmo` and `taom_gondor_town_lossarnach_forceatmo` have a second, visible one. Nobody has checked what a campaign siege does on these scenes.
- **Prevent:** before a siege feature trusts a scene, list every `CastleGate` in it with its visibility and tag. Log what the engine uses, not only what the player sees. Do not delete a hidden inner gate: a null `InnerGate` throws in `BehaviorAssaultWalls`.
- **Source:** [rca-long-defeat-spike-2026-11-03.md](../rca-long-defeat-spike-2026-11-03.md), rows 31 and 37.

### A read-back check means only what it compares, so write its claim from the comparison

My first read-back compared each soldier with his class's own frame, and I wrote that `ok` proves "the right floor". Helm's Deep authors the defender archers' frame at height 1.5, so all 33 could read `ok` on low ground below a terrace at 26.5. Three more lines kept naming a frame that no longer placed anyone, up to 95 m away.

- **Why missed:** I wrote the sentence from the reason for the fix, and I kept the old log text because it still compiled.
- **Prevent:** before a verdict line lands, write down what a pass does not prove, and put that sentence beside the line in the feature doc. When a code path changes, re-read every log line that names a value from the old path. Run the two-edit test on a source pin: reintroduce the regression, then change only the internals, and see each result.
- **Source:** [rca-long-defeat-spike-2026-11-03.md](../rca-long-defeat-spike-2026-11-03.md), rows 24, 25, 28 and 29.

### A mode that copies a sibling's views must copy what they refuse (Long Defeat, 2026-11-04)

The Long Defeat copied Fords of War's HUD and panel but not `IsPhotoModeAllowed() => false` in `FordsCommanderCameraView`. The Escape menu offers Photo Mode unless a view says no, and the only exit lives in `CreatePhotoModeView`, which this mission leaves out. One click locked the player out of the run. The spike had met the same class of miss with the focus-lost Escape guard.

- **Why missed:** the plan listed what each copied class does. A veto does nothing visible, so a list of what a class does never names it.
- **Prevent:** when a mode copies a sibling, run `grep -n "public override bool" <sibling's view files>` and account for each override in the plan: copied, not needed and why, or changed.
- **Source:** [rca-long-defeat-phase1-2026-11-04.md](../rca-long-defeat-phase1-2026-11-04.md), row 1.
- **Repeat (Story Missions, #1105, 2026-11-10):** the story list was built from the Long Defeat's list and Host Review's, and kept neither the HUD's veto nor Host Review's Photo Mode view. Its dev menu also copied Host Review's mission host but not `HostReviewService.GetBlock`, so it opened over encounters and other menus. The lesson was in this file, but path rules do not load in a sibling worktree, and nothing machine-checked it. **Gate:** `PhotoModeEscapeMenuGateTests` fails any `[ViewMethod]` list with the singleplayer escape menu and neither the Photo Mode view nor a view that refuses it. A copied launcher or menu entry also copies its precedent's refusals, each with a test. Source: [rca-story-missions-slice1-2026-11-10.md](../rca-story-missions-slice1-2026-11-10.md), rows 1 and 2.

### A co-op battle is not a network session to the engine: read `ICoopSessionProvider` (Seat of Seeing, 2026-11-04)

The Seat and Marshal's Word gated their writes on `GameNetwork.IsSessionActive`. That is true only for the engine's own multiplayer game types, and the BannerlordCoop repo has no use of `CurrentGameType`, so a co-op battle read as single player. The gate had shipped to trunk, where Marshal's Word could then act in a co-op battle.

- **Why missed:** the name sounds like the question. The contract answered the co-op question with it, and the unit test fed the fact by hand, so nothing pinned where it came from. `coop-interop.md` repeated the same fact, and nobody had read the co-op mod's code for it.
- **Prevent:** a gate on online play reads the engine's fact or `ICoopSessionProvider.IsSessionActive`, and a test pins both reads. A presentation patch can still change authority: ask who reaches it on a client-hosted mission.
- **Source:** [rca-seat-of-seeing-s4-s5-2026-11-04.md](../rca-seat-of-seeing-s4-s5-2026-11-04.md) rows 3 and 4.

### Read every multiplier in `MissionState.TickMission` before you state a clock rate

The fast-forward flag is not the mission's clock. The engine takes a fixed step as the frame (`MissionState.cs:155-158`), multiplies a time speed request into it (`:159-164`), then adds nine more steps in fast forward (`:173`) and the frame itself (`:196`). A level 4 fixed step at 60 FPS under another writer's flag reads about 40x, and a 0.5 request reads 5x. A feature that writes one of these and adopts another writer's flag must give up the rest of its own.

- **Why missed:** the Seat's contract said to write nothing when the flag is adopted, and its test read only the level.
- **Prevent:** name the three multipliers wherever a rule mentions another writer of the clock, and read the fixed step and the request in the test that adopts the flag.
- **Source:** [rca-seat-of-seeing-s6-s7-2026-11-04.md](../rca-seat-of-seeing-s6-s7-2026-11-04.md), rows 1, 3

### A mission's behaviours are its launcher's list plus OpenNew's defaults (Fords of War, 2026-11-05)

`MissionState.OpenNew` takes `addDefaultMissionBehaviors = true` by default (MissionState.cs:302) and then adds `BasicMissionHandler`, `CasualtyHandler` and `AgentCommonAILogic` (:329). A reviewer and the orchestrator read only the Fords launcher's list, called a morale reset dead code, and nearly removed it.

- **Why missed:** the launcher's list looked like the whole mission.
- **Prevent:** before calling any engine component absent from a mission, read the `OpenNew` call's last arguments and `AddDefaultMissionBehaviorsTo`.
- **Source:** [rca-fords-of-war-2026-11-05.md](../rca-fords-of-war-2026-11-05.md).

### A new per-agent tree for soldiers who already carry one takes its slot (dwarf attacks, 2026-11-06)

`BehaviorTreeMissionLogic.trees` holds one tree per agent, and `AddBehaviorTree` overwrites it. Every soldier whose race or culture has an ability profile carries the race-ability tree, and `RaceAbilityRuntime.CarriesTree` skips an agent that already has a `BehaviorTreeAgentComponent`. The dwarf attack tree copied the troll's component pattern, attached first on every late spawn, and every dwarf soldier lost Stand Fast with no log line. The only record of the rule was a comment in `RaceAbilityRuntime.cs`.

- **Why missed:** the troll and war ram precedents target creatures that have no ability profile, so the pattern had never met a second tree.
- **Prevent:** before a new per-agent tree, list every feature that attaches one to the same agents (`grep -rn "new BehaviorTreeAgentComponent\|CreatureTreeTracker" Main`). For a race or culture soldier, run the tree from the feature's own mission tick, as `DwarfTreeHost` does. Rule line: `csharp-architecture.md` item 3.
- **Source:** [rca-dwarf-attacks-2026-11-06.md](../rca-dwarf-attacks-2026-11-06.md), F1.

### `IsAIControlled` reads the controller, not who the agent is (dwarf attacks, 2026-11-06)

`Agent.IsAIControlled` is `Controller == AI` (Agent.cs:646). The Battle Command seat, Fords of War and the Long Defeat hand the player's hero to the AI, so a tree gated only by `IsAiAgentDecorator` made the player's own dwarf head-butt, against the MCM hint.

- **Why missed:** the decorator's name reads as "not the player".
- **Prevent:** to exclude the player's own character, test `IsMainAgent || IsPlayerTroop` (`IsPlayerTroop` compares `Origin.Troop` with `Game.Current.PlayerTroop`, so it survives `MainAgent = null`).
- **Source:** [rca-dwarf-attacks-2026-11-06.md](../rca-dwarf-attacks-2026-11-06.md), F2.

### A comment that names an engine line is checked against that line, and a "read-only" view is checked for its type (#1091, 2026-11-06)

A new reflection catalogue row copied the code comment: only the engine's full removal clears `Hero._exSpouses`, and `ExSpouses` is a read-only view. The cited lines were an `AfterLoad` migration for saves older than v1.2.8, and `ExSpouses` returns the same `List<Hero>`, so the reflection was never needed.

- **Why missed:** the row reused the old comment's words and checked only that the line numbers existed.
- **Prevent:** before writing what an engine line does, read the method that contains it and the condition around it. Before reflecting on a private collection behind a "read-only" property, read the property's return type and its base classes: `MBReadOnlyList<T>` is a `List<T>` on v1.5.6.
- **Source:** [rca-1091-followups-2026-11-06.md](../rca-1091-followups-2026-11-06.md) row 3.

### An arrangement order also changes the units' behaviour set, and a new threshold needs hysteresis (Fords culture tactics, 2026-11-07)

`Formation.SetArrangementOrder` does more than shape the formation. Under a non-charge order a ShieldWall, Square or Circle switches every unit to `DefensiveArrangementMove`, whose ranged weight is 0 (`HumanAIComponent.RefreshBehaviorValues`); the 0.3 speed of a wall applies only while units hold their places; and in a wall the front-rank sort of shield bearers stops, because its interval is 0 (`LineFormation.SwitchFrontUnitTypesToFrontRows`). The first draft chose arrangements by their look and wrote all three effects wrong. The same draft added a Close/Charge line on the nearest enemy's distance, a value that jumps whenever an enemy dies, with no second threshold, so a melee flipped back into its wall; and a Close target built from the enemy's position with its height changed on every frame on a slope.

- **Why missed:** the arrangement was read as geometry, and the new range was tested on fixed distances only.
- **Prevent:** before sending an arrangement, read `ArrangementOrder.OnApply`, `OnCancel` and the behaviour set `RefreshBehaviorValues` picks for it. A branch triggered by a jumping value gets a latch or a second threshold, and a target built from a moving agent is kept until the agent moves a set distance from it, with a test where only the noise changes.
- **Source:** [rca-fords-culture-tactics-2026-11-07.md](../rca-fords-culture-tactics-2026-11-07.md), findings 1 and 3, R1.

### A direct `Mission.SpawnAgent` needs its own capacity check, and a deduped catch hides how often it failed (#1107, 2026-11-09)

The howdah and mumakil crew spawners called `Mission.SpawnAgent` from a mission tick, outside vanilla's spawn budget. In a Custom Battle at battle size 800, 55 mumakil crews of 8 spawned and the next crew spawn raised an `AccessViolationException`. No log line prints the agent count: 800 mounted troops plus 440 crew match the engine's 2,040 slots exactly, which is an inference. At a full pool the native spawn takes slot -1 and writes over the native mission. The other 142 mumakils and all 262 howdahs spawned no crew either: `catch (Exception)` kept the drain going, and the per-type `_loggedErrors` set printed only the first failure per spawner.

- **Why missed:** `mumakil.md` listed the agent budget as an open risk with an unverified cap, and nobody closed it after section 3 of `mission-frame-threads-and-native-costs.md` verified the limit. Crew were only ever tried in small battles.
- **Prevent:** a direct `Mission.SpawnAgent` caller calls `CrewAgentBudget.HasRoom` first (gate: `CrewAgentBudgetTests`, which proves the call exists in the same method, not that it guards the spawn). When a log shows one error from a deduped catch, count the successes before you believe the failure happened once.
- **Source:** #1107.

### State what a gate's matcher sees, and name the vanilla path that holds a check (#1107, 2026-11-09)

The first text of the #1107 fix said that every spawn outside vanilla's budget calls `HasRoom`, and that vanilla compares the live count before it spawns. The gate matches only a direct `Mission.SpawnAgent`, five other sites spawn through `SpawnTroopWithAgentBuildData` or `SpawnTroop` with no check, and only vanilla's reinforcements read the live count.

- **Why missed:** each sentence was generalized from one site, the two crew spawners and `TryReinforcementSpawn`. No step compared them with the other spawn sites or with the initial spawn path.
- **Prevent:** a doc line that names a gate says what its matcher covers. A claim that vanilla "checks X first" names the method that does it, after you read every sibling path.
- **Source:** #1107, found independently by Codex, the data flow lens and the engine compatibility lens.

### Repeat: a singleton adapter kept a campaign's heroes after its run (#1111, 2026-11-10)

`AllegianceRelationAdapter`, registered Singleton and held in a patch static, kept the `List<Hero>` it read for the new-game friendship flip, so every lord of that campaign stayed reachable after a later load. This repeats "A singleton adapter holds no engine objects between calls" (#952) above.

- **Why missed:** the adapter needs the list between `ReadLords` and the writes, and its comment said "one instance serves one run" while the module registered it Singleton. The #952 entry lives only in this file; no rule line and no gate points a new adapter at it.
- **Prevent:** an adapter that must hold engine objects across the calls of one operation exposes a release the service calls in a `finally`, with a test for the fault path. A rule line for `adapters.md` is proposed in the RCA.
- **Source:** [rca-kingdom-allegiance-2026-11-10.md](../rca-kingdom-allegiance-2026-11-10.md), row 2.

### A parameter inserted before one of the same type compiles at the old call sites with a changed meaning (v1.5.7 bump, 2026-11-10)

v1.5.7 changed `PartySizeLimitModel.GetPartyMemberSizeLimit(PartyBase, bool includeDescriptions = false)` to `(PartyBase, bool isCurrentlyAtSea, bool includeDescriptions = false)`. The override stopped compiling and the one-argument caller failed behind it, but `CareerPerkCheats` passed `(party.Party, true)` and still compiled: its `true` now meant "at sea", with descriptions off.

- **Why missed:** it was found, because the two signatures were compared before the fix. The compiler, the binding gate and `check_engine_member_refs.ps1` all pass such a call, so nothing but a read of every caller finds it.
- **Prevent:** when an engine signature changes, grep every TAOM caller of the member and read its arguments, not only the lines the compiler rejects. Pass a bool to an engine method by name. Gate for this member: `PartyMemberSizeLimitCallShapeTests`.
- **Source:** #1112; [v1.5.7-impact.md](../../migration/v1.5.7-impact.md).

### A sound event that ends by itself is gone: replay on a new event (#1105, 2026-11-10)
`SoundEvent.Play()` on an event that has just ended looks like a replay, and the managed wrapper is one line that hides why it cannot work. In v1.5.7 native, the STOPPED callback queues the event id, and the next native sound update releases the FMOD instance and removes the id (`FUN_180237200`). After that `IsValid` is false and `Play()` on the same object fails. psai makes a new event for each channel it plays, and a TAOM loop must do the same: create a new event for every play.
- **Why missed:** the design asked whether `event:/music` loops by itself, a question about the sound bank, and not whether a stopped event still exists, a question about the native lifetime. The unit tests faked the adapter, so they proved the cue's logic and not the engine's.
- **Prevent:** for any engine handle that a callback can end (a sound, an effect, a timer), read the native callback for what it frees before the design relies on reuse. When the decompile is not readable, mark the reuse UNVERIFIED and use a new handle.
- **Source:** docs/reviews/rca-story-mission-music-2026-11-10.md finding 1; docs/reference/engine/music-and-sound-events.md section 5 (#1105)
### A comment that states an engine rule is bound to the engine: grep it at every bump (v1.5.7 bump, 2026-11-10)

v1.5.7 made `MenuHelper.EncounterAttackConsequence` skip the hostile action against a caravan or villager leader party. TAOM patches neither that method nor its caller, so the member diff, the binding gate and the patch-note table all read "Inherited". Three Enlistment comments still said that Attack always declares the war, and `OathSitOutRule` rests on that rule. An independent sweep of the engine diff found it, not the bump's own steps.

- **Why missed:** the bound surface is patches, models, reflection sites and loaders. A comment or a rule that restates what vanilla does has no row there, and a grep for the member's name in code finds nothing when only a comment names it.
- **Prevent:** for each engine member the diff shows as changed, grep its name across TAOM's source with comments, and across `docs/features/`. Judge every hit that states the old behaviour as fact. `/engine-bump` Phase 3 has the step.
- **Source:** [rca-engine-bump-v1-5-7-2026-11-10.md](../rca-engine-bump-v1-5-7-2026-11-10.md), finding 6.
### The first faction of a declaration carries the blame: order the arguments by who acted (War Pledge, 2026-11-10)
`DeclareWarAction.ApplyByDefault(a, b)` hands `a` to `AllianceCampaignBehavior.ApplyBrokenAlliancePenalty` as the kingdom whose ruler loses 100 relation with the other ruler, and who takes a trait hit when that ruler is the player (v1.5.7 `AllianceCampaignBehavior.cs:582-590`). War Pledge first reused the Full War reconcile, which declares each pair in kingdom-list order, so a realm the AI pledged could charge the break to the ruler of the realm it turned on, a player included.
- **Why missed:** the reuse was judged on which wars it declares, not on what the action and its listeners do with the order of the two factions. Repeat of "Read every branch of an engine method you call for its side effect".
- **Prevent:** before reusing a loop that calls a two-faction engine action, read what the action and each listener do with the first faction (penalties, political stagnation, notices), and pass the faction that acted as the first one. Pin the order with a fake that records the declarer.
- **Source:** [rca-war-pledge-2026-11-10.md](../rca-war-pledge-2026-11-10.md), finding 5.

### A thread claim cites the engine line that proves the overlap (War Pledge, 2026-11-10)
The first War Pledge text said the daily tick writes a pledge while the party AI worker reads a side. In v1.5.7 `Campaign.RealTick` calls `WaitAsyncTasks()` (Campaign.cs:907) before `Campaign.Tick` fires the daily events, so the two cannot overlap. The store's copy-on-write design was still right, because a gate requires a read-only path and a console command's timing against the task is not known. But four comments and the feature doc stated a race that does not exist, and none named the second worker route into the store (`MobilePartyAi` through `FactionManager.IsAtWarAgainstFaction` and `IsAtConstantWar` to `DiplomacyService.GetRelationshipTier`).
- **Why missed:** the claim was written from a gate's comment after the gate failed, without reading where the worker starts and where the main thread waits for it.
- **Prevent:** a sentence that says two things run at the same time names the line that starts the worker and the line where the writer waits for it, or says that no such line was found. For the campaign map: the late AI task starts in `MapScreen.OnPostFrameTick` and is awaited at the top of `Campaign.RealTick`. Any model the party AI queries (`IsAtConstantWar` included) is a worker-side reader.
- **Source:** [rca-war-pledge-2026-11-10.md](../rca-war-pledge-2026-11-10.md), finding 4.

### A mission start that survives an exception is not a mission that started (Helm's Deep, 2026-11-10)
The first battle on the reworked Helm's Deep scene ended in a stand-off in wave 1 of The Long Defeat. The base game's siege set-up had thrown at the mission start: the right wall's `broken_child` had no `WallSegment` script, and `WallSegment.OnChooseUsedWallSegment` calls `GetFirstScriptOfType<WallSegment>()` on both tagged children with no null check. Mission Start Guard caught the exception, so the only traces were its `[ERROR]` line, its `[WARNING]` summary and an on-screen notice that nobody watched, and the fight ran with the walls not arranged. The engine code is the same in v1.5.6 and v1.5.7. The art pass of 2026-11-06 had replaced the breach mesh and kept its tag.
- **Why missed:** the scene was saved after the last game run on it. The v2.0.37 release note said that no battle had run on it, and nobody ran one. A guard that keeps a mission alive also turns a failed set-up into a quiet log line.
- **Reach (2026-11-10):** 1 of 59 live `TAOM_Map` scene files, and none of 479 base game scene files. A campaign siege of Helm's Deep runs the same set-up.
- **Prevent:** `python tools/check_siege_wall_scripts.py` reads every map scene for a sided wall whose `solid_child` or `broken_child` lacks the script, and it runs in the tool suite. After a scene is saved in the Kit, run one mission on it before it ships. When you judge an unattended run, read its log for `[MissionStartGuard]` lines, not only its verdict rows.
- **Source:** [rca-helms-deep-siege-wall-2026-11-10.md](../rca-helms-deep-siege-wall-2026-11-10.md).

### A rule about what a callee needs comes from its caller's loop (siege walls, 2026-11-10)
The first text on siege walls said that `FindRightMostWall` is safe with one or two walls, read from the method alone. Its caller, `ArrangeDestructedMeshes`, calls it once per wall hit-point entry and removes the wall each time, and the campaign and The Long Defeat pass two entries. So one wall also throws, on the second call. Repeat of "Read the caller of a patched handler before describing its trigger".
- **Why missed:** the method was read to explain a `null`, not to state a rule, and the sentence became a rule in the doc.
- **Prevent:** before a doc or a gate states what an engine method needs, read the loop that calls it and the arguments each caller passes, and write the rule for the whole loop.
- **Source:** [rca-helms-deep-siege-wall-2026-11-10.md](../rca-helms-deep-siege-wall-2026-11-10.md), review finding 2.

### A formation's order spot is not the unit's own place, and a flagged unit gets none (#894, 2026-11-10)
`Formation.GetOrderPositionOfUnit` reads as "this soldier's place". In v1.5.7 a unit without its own slot gets the formation's single order point (Formation.cs:1344, :1360-1362), and a unit flagged `UnreachableViaNavMesh` gets `WorldPosition.Invalid` (:1382-1385). The Lost Footing rescue moved 29 of 31 soldiers onto one point, and its unreachable cause could never move anyone. `Agent.IsUsingGameObject` likewise covers standing points only, not ladder climbers or queued agents on a scripted hold.
- **Why missed:** both members were used for what their names say; the code that produces the spot and the flag's one reader were not read. The run log showed the stacking before any reviewer did.
- **Prevent:** before a move or a guard relies on an engine member, read the body that produces its value and every branch that can return Invalid or a shared value. Log both ends of every engine write, so a run shows what a name hid.
- **Source:** docs/reviews/rca-lost-footing-rescue-2026-11-10.md rows 2 to 4 (#894)

### Holding formations off AI: every caller of the reset is a hand-back (#1128, 2026-11-12)
The Long Defeat's opening split takes four defender formations off AI control and holds them until contact. The design listed the hand-backs its own code causes (`OrderCharge`, `AdoptMain`), but in v1.5.7 `Mission.OnAgentRemoved` also calls `Team.DelegateCommandToAI` when the main agent is removed, after every behaviour's `OnAgentRemoved` has run. The groups went back to the AI with the director still holding them, and the check judged the tactic's placement. A held order with no navmesh had a second trap: `MovementOrder.GetPosition` returns a substitute point that follows the formation, so "the order moved" no longer meant "the player ordered it".
- **Why missed:** the hand-backs were listed from TAOM's call sites, not from the engine's callers of `SetControlledByAI(true)` and `DelegateCommandToAI`.
- **Prevent:** before holding engine state that another system resets, grep the decompile for every caller of the reset and decide each one (re-apply on the next tick, never inside the callback that precedes the reset). Before comparing an order's position, require a navmesh and the boundary at the stored point.
- **Source:** docs/reviews/rca-long-defeat-split-2026-11-12.md rows 2 and 3 (#1128)

### A fold's new comment restates its twins' claims: prove each sentence before writing it (plan 047, 2026-11-13)
Plan 047 folded three CultureStageView patches into one probe and drafted the probe's summary comment. The draft kept the patches' old claim that TAOM "cannot reference SandBox.GauntletUI at compile time"; `Main/TAOM.csproj:47-50` references every SandBox module DLL and other patches compile against `SandBox.GauntletUI`. The drafted test comment said the binding gate proves "the names resolve"; the gate fails when `TargetMethod()` returns null or a method with no body, or throws (`HarmonyPatchBindingTests.cs:76-79`, `:160-162`), and nothing probes each name: the probe stops at the first one.
- **Why missed:** a repeat of "A moved comment's engine claims are re-verified at the move" (#737, above). The executor proved the code byte for byte and copied the plan's comment text as part of the contract; standing rule 12 calls plan text a draft, but nothing asked for proof of the prose.
- **Prevent:** an executor's report lists each new comment or doc sentence that states a build, engine or gate fact, with the file:line that proves it, and cuts any sentence it cannot prove. A plan that drafts such a sentence puts its proof beside it.
- **Source:** docs/reviews/rca-fold-safe-twins-2026-11-13.md rows 1 and 2 (plan 047)

### An engine state's name is not its meaning: read its setter (#1128, 2026-11-13)
The Long Defeat's opening split held the defenders until "contact", read as a siege lane's defense level rising (`SiegeLane.GetDefenseState`). The review checked who reads that level, not who sets it. `SiegeLane.DetermineLaneState` raises a closed lane to Used as soon as an attacker formation takes one of its engines (`SiegeWeapon.IsUsed`), before the engine moves; a ladder or an engine that finished its action does the same. It goes to Active when 30 attackers are also in the side's region, a gate lane also with 15 attackers inside, and every lane while agents teleport. So every wave "made contact" at its spawn and the split released before the gate group could walk its 102 m path. The siege AI's own "at the walls" measure is `SiegeQuerySystem`'s close attacker counts.
- **Why missed:** the state was chosen by its name and its consumers; its producer was never opened.
- **Prevent:** before an engine field or method decides TAOM behaviour, read the code that writes it and list every condition that changes it. A doc line that says "only a run can show X" about an engine state is a sign that the setter was not read. Quote the setter's conditions; do not summarize them: the fix for this lesson first restated the setter as "an engine moves", wrong in five places (RCA row 16). A cached engine value (`QueryData`, 5 s) read once as a baseline can be the last phase's value (RCA row 15).
- **Source:** docs/reviews/rca-long-defeat-split-2026-11-12.md row 14 (#1128)

### A mid-mission `OnMissionReset` is not the boot state (#1160, 2026-11-13)
The Long Defeat brings a destroyed ram or siege tower back at each wave start with the type's own `OnMissionReset`, by reflection. Vanilla runs that reset only from `Mission.ResetMissionObjects`, after it removes every agent, so it never meets a tower that docked and fell. Two states differ from the boot: the reset's `SetEnabled` calls the tower's `SetAbilityOfFaces(true)` override, which turns on every ladder queue and its face before the tower moves (SiegeTower.cs:514-535; the boot keeps them off until arrival, :759-763), and the tower's arrival leaves `ActiveWaitStandingPoint` at `WaitStandingPoints[1]` (:208), which nothing sets back.
- **Why missed:** "vanilla's own reset" was read as "the boot state". The reset's body was read; the virtual calls it makes, and the state the boot sets that the reset does not, were not listed.
- **Prevent:** before calling an engine reset outside its own caller, list what the boot (`OnInit`, `AfterMissionStart`, deployment) sets and what the reset sets, follow each virtual call into the overrides, and settle every difference in code or in a check. Read the reset's only vanilla caller to learn what it assumes (here, no agents).
- **Source:** docs/reviews/rca-long-defeat-engines-2026-11-13.md rows 2 and 3 (#1160)

### Restoring an engine object: every list that dropped it (#1160, 2026-11-13)
The engine restore put the engine back into its `SiegeLane`, the list a disabled weapon visibly leaves. Each attacker formation's `BehaviorUseSiegeMachines` keeps its own `_primarySiegeWeapons`, built once when the formation gets its first soldier, pruned of a destroyed engine on its next `TickOccasionally`, and built again only in `OnValidBehaviorSideChanged`. The formations last across waves, so a formation that pushed an engine a player destroyed mid-wave would never follow it again.
- **Why missed:** the restore traced the lane, the list that shows the drop, and did not grep for every other list or cache that removes a destroyed engine.
- **Prevent:** before undoing an engine-side removal, grep the decompile for every `Remove`, `RemoveAt` and filter on `IsDestroyed`, `IsDeactivated` or `IsDisabled` over that type, and say for each list whether it rebuilds itself. A test path that changes state between waves (a break at a clear, when no formation ticks) cannot show a list that prunes on a tick, so name the case it leaves for a played check.
- **Source:** docs/reviews/rca-long-defeat-engines-2026-11-13.md rows 1 and 8 (#1160)

### A synthetic hit needs the attribution a real one has (#1160, 2026-11-13)
The `break_engines` test option destroyed every engine through `DestructableComponent.TriggerOnHit` with a null attacker. `OnHit`, `Mission.OnObjectDisabled` and the weapons controller all accept that, but the tower's `OnDestroyed` subscriber kills whoever stands on it with the destroyer as owner (`KillAgentsOnEntity`, SiegeTower.cs:919), and `CustomBattleMoraleModel.CalculateMaxMoraleChangeDueToAgentIncapacitated` reads `affectorAgent.Formation` with no null test.
- **Why missed:** the null attacker was checked in the hit path and not in every subscriber of the events the hit raises (`OnHitTaken`, `OnDestroyed`).
- **Prevent:** a hit, blow or kill that code fakes gets a living owner, picked the way the rest of the feature picks one. Before passing null as an engine call's agent, grep every subscriber of the events the call raises and read each one's use of that agent.
- **Source:** docs/reviews/rca-long-defeat-engines-2026-11-13.md row 4 (#1160)

### A `new` property answers only through the derived type: list readers by the type they hold (Coop #4675, 2026-11-13)
Coop e132c0fce linked each joined player's character to `main_hero`, so the after-load refill fills it. Its side-effect check said the copied `Culture` changes nothing players see, because `CharacterObject.Culture` returns the hero's culture. That getter is a `new` property (v1.5.7 `CharacterObject.cs:264-278`). `BasicCharacterObject.Culture` is a plain property over `_culture` (`BasicCharacterObject.cs:124-134`), and `Agent.Character` is a `BasicCharacterObject`. So after a load, code that reads `agent.Character.Culture` for a joined player got `main_hero`'s ModuleData culture. The same field likely makes TAOM's own player hero read as `Culture.battania` in single player (#1157, owed in game).
- **Why missed:** the check read the getter of the derived type, not the member that each caller's static type binds to.
- **Prevent:** when a change writes an engine field behind a property, grep the class chain for a `new` property of that name, and list its readers by the static type they hold. A reader that holds the base type reads the field.
- **Gate:** guard the binding, not a spelling. #1157's first gate was a source regex on `.Character.Culture`; it passed the `BasicCharacterObject` parameter read that the same change fixed by hand. `CharacterCultureGateTests` scans the built IL for calls to the base getter, with its raw readers listed by type (`rca-hero-agent-culture-2026-11-13.md`).
- **Source:** Coop 995517e60 commit body and its #4675 comment (the data-flow lens of its review); TAOM #1157.

### Code that clones or registers an item reads its StringId back, and does not trust a copy to be independent (yotthani, v1.5.6 text; TAOM-verified v1.5.7)
yotthani's balance-simulator record lists two traps for code that makes items after the data load (`docs/balance-sim/app-0.4-checks.md@c45d8374`). `MBObjectManager.RegisterObject` of a taken id does not fail: it renames the new object to `<id><n>` and returns it. And the `ItemObject(ItemObject)` copy constructor copies `ItemComponent` by reference, so a private-setter edit on the copy edits the source. Both hold on v1.5.7 (`MBObjectManager.cs:446-450` with the `RegisterObject(T obj, bool presumed, ...)` body; `ItemObject.cs:296-299`, `WeaponComponent.GetCopy()` returning `new WeaponComponent(base.Item)`) [TAOM-verified, v1.5.7 ilspy]. TAOM has no such code today: Grep of `Main/**/*.cs` for `new ItemObject(`, `MBObjectManager` `.RegisterObject(`, `CreateObject<`, `.GetCopy()` and `SwingDamageFactor` found none (the `RegisterObject` hits are `VisualTrackerManager`).
- **Why missed:** not a TAOM miss; no feature clones items yet.
- **Prevent:** a feature that registers an item (field ballista, armour acquisition) reads `StringId` back after `RegisterObject` and keeps the returned id, and gives a variant its own component before it edits one: `ArmorComponent.GetCopy()` copies the armour values, but `WeaponComponent.GetCopy()` returns an empty component with no `WeaponComponentData` (`app-0.4-checks.md@c45d8374:115-120`; on v1.5.7 the `WeaponComponent(ItemObject)` constructor sets only `Item`, `WeaponComponent.cs:37-40`), so a weapon variant rebuilds its data. Details in [object-system-mbobjectmanager.md](../../reference/engine/object-system-mbobjectmanager.md) and [item-equipment-model.md](../../reference/engine/item-equipment-model.md).
- **Source:** yotthani, `yotthani/bannerlord` `docs/balance-sim/app-0.4-checks.md`@c45d8374 lines 110-122; TAOM's v1.5.7 reading as cited above, recorded in [adopt-yotthani-2026-11-13.md](../adopt-yotthani-2026-11-13.md).

### A derived stat is not an effect until the result is stored: follow the local to its last read (`SetDamageFactors`, v1.5.7 vs a v1.5.6 reading)
yotthani's record says `WeaponComponentData.SetDamageFactors` derives the swing and thrust damage factors from weight and length (`docs/balance-sim/app-0.4-checks.md@c45d8374:64-65`, citing `Core/WeaponComponentData.cs:472-501` in yotthani's 1.5.6 decompile). On v1.5.7 the weight-and-length term goes into a local that no store reads, and the factors are fixed per damage type [TAOM-verified, v1.5.7 ilspy]; the IL offsets and the values are in [item-equipment-model.md](../../reference/engine/item-equipment-model.md) "Items made or edited at run time". Whether v1.5.6 behaved as yotthani read it was not checked.
- **Why missed:** a formula that appears in a method body reads as its effect, and the decompiled line was real; the dead local only shows when each term is followed to a store.
- **Prevent:** before a doc or a design states what feeds a stat, follow each term in the method to the store that uses it and quote that line, as the Research-first rule says. Re-read it on each engine bump when a design depends on it.
- **Source:** yotthani, `yotthani/bannerlord` `docs/balance-sim/app-0.4-checks.md`@c45d8374 lines 62-66; TAOM's IL reading in [item-equipment-model.md](../../reference/engine/item-equipment-model.md).

### A spawn that takes the engine's default team breaks when another module adds an ally team (#1280, 2026-11-15)
The Long Defeat spawned every defender with `GetAgentBuildDataToSpawnTroop(new BasicBattleAgentOrigin(troop), side, ...)` and set no team. In a BannerlordCoop session, Coop's `CoopPlayerAllyTeamPatch` adds a `DefenderAllyTeam` while its spawn gate is on, and `Mission.GetAgentTeam` returns `PlayerAllyTeam` for any origin that is not under the player's command or in the player's army (v1.5.7 `Mission.cs:5229-5233`; `BasicBattleAgentOrigin.cs:17`, `:19` answer false). So the whole garrison spawned on the ally team, and the host's run counted no defenders.
- **Why missed:** the helper was right while each side had one team; the design read Coop's session API, not the mission patches its gate turns on.
- **Prevent:** a spawn that must land on one team sets it on the build data (`.Team(team)`, its colours, and `team.GetFormation(...)`), and the design for a shared mission lists the other module's patches on that mission.
- **Gate:** `LongDefeatCoopAllyTeamPinTests` pins the explicit team in `Spawn`; the two-client run is the proof.
- **Source:** [rca-ld-coop-session-2026-11-15.md](../rca-ld-coop-session-2026-11-15.md), F1.
### "The battle ends" in a field battle is `Mission.MissionEnded`, set before the after-victory walk; `RetreatSide` is never written (PR #1304, v1.5.7)
PR #1304's doc said god mode stays on while the player walks the field after the last enemy falls. Field battles and sieges add `BattleEndLogic`, whose `MissionEnded` returns true once a side is depleted or retreating (`BattleEndLogic.cs:198-222`, `:294`); `Mission.CheckMissionEnd` then sets `MissionEnded` and shows the results while the state stays `Continuing` (`Mission.cs:4844-4868`). So any check on `MissionEnded` is already true during the walk. `Mission.RetreatSide` is `{ get; private set; } = BattleSideEnum.None` with no writer in any installed assembly (`Mission.cs:1266`), so a test on it is always false.
- **Why missed:** the doc sentence described what the design wanted, and nobody followed the `Ending` flag to its engine producer.
- **Prevent:** before a doc says when a battle "ends" for a feature, name the flag the code reads and quote the engine line that sets it. Read the end of a battle from `MissionEnded`, not `RetreatSide`.
- **Source:** [rca-pr1304-god-mode-2026-11-15.md](../rca-pr1304-god-mode-2026-11-15.md) finding 2 and 3 (lens 2).

### An in-memory BannerlordConfig change reaches the player's file at shutdown (#1075, 2026-11-15)

**Why missed:** the scenario host set `BannerlordConfig.StopGameOnFocusLost = false` and restored it only when its run finished. `Module.FinalizeModule` destroys the game and then calls `BannerlordConfig.Save()` (Module.cs 1348 to 1362), so a person who closed the game mid-run kept the setting. The Fords and Long Defeat views say why they refuse the escape menu instead (`FordsCommandView.cs:43-47`); the new host did not read that.

**Prevent:** before writing an engine setting in memory, find every `Save()` of its store and the order of shutdown. Restore it from `OnGameEnd`, which every game end reaches before that save, or refuse the behaviour per view as the siblings do.

**Source:** `docs/reviews/rca-scenario-autorun-2026-11-15.md`

### An engine "is active" flag can lead the object it reports (scene notifications, #1075, 2026-11-15)

**Why missed:** `MBInformationManager.GetIsAnySceneNotificationActive()` is true from the tick `GauntletSceneNotification` sets `_isActive`, one layer tick before `_scene` exists. Closing the notification in that tick throws on the null scene. The driver read "active" as "ready to close".

**Prevent:** before acting on an engine state flag, read where the flag is set and where the object it guards is built; when they are set on different ticks, act on the second sighting and test that rule in the pure driver.

**Source:** `docs/reviews/rca-scenario-autorun-2026-11-15.md`

### `Formation.SetControlledByAI` does nothing when the state is unchanged, and an off-AI formation still gains units (#1337, 2026-11-15)

**Why missed:** the heroes' formation was to be kept apart from the siege tactic with `SetControlledByAI(true, enforceNotSplittableByAI: true)`. The method returns on its first lines when the formation is already AI controlled (Formation.cs:810-813), and every formation is after `AdoptMain`, so the flag was never set and the tactic merged the heroes into the foot formation. The fix then took the formation off AI control, which stops transfers out of it (Formation.cs:2155-2158) and not transfers into it: consolidation ranks such a formation first as a target (TacticComponent.cs:191). `LongDefeatBattlefieldAdapter.Posts.cs` and `.Split.cs` already said both in their comments.

**Prevent:** before a design holds a formation by an engine switch, read the switch's first lines for an early return, and read both ends of `TransferUnitsAux` and its callers. Read the sibling adapters' comments for the same engine type, not only their code. A held formation gets a repair (strangers out, members back) and a line that reads its unit count.

**Source:** [rca-ld-shop-heroes-2026-11-15.md](../rca-ld-shop-heroes-2026-11-15.md) findings 1 and 4.

### An order lives only while it is applicable: a Charge with no enemy becomes Stop (#1337, 2026-11-15)

**Why missed:** the heroes' group was given the order bar's charge at the spawn. `Formation.Tick` replaces any order that is not applicable with its substitute (Formation.cs:2466-2470); a Charge is applicable only while an enemy team has an active agent (MovementOrder.cs:804-815) and its substitute is Stop (:1107-1112). The shop sells between waves, so the order died within a frame. A formation off AI control also keeps the arrangement and form the AI's last behaviour gave it; `Formation.ResetAux` restores the defaults only at a mission reset.

**Prevent:** for an order code gives to a formation, read `MovementOrder.IsApplicable` and `GetSubstituteOrder` for the moment it is given, and `TickOccasionally` for what the order does near gates and machines. Set the arrangement, firing and form orders with it, as `Split.Order` does. A Move is always applicable.

**Source:** [rca-ld-shop-heroes-2026-11-15.md](../rca-ld-shop-heroes-2026-11-15.md) findings 2 and 5.
### A notification flag stops one message, not every listener (refuge warden, PR #1323, 2026-11-15)

**Why missed:** `KillCharacterAction.ApplyByRemove(hero, showNotification: false)` was documented as a silent removal. The flag only stops the death pop-up; SandBox's `CommentOnCharacterKilledBehavior.OnBeforeHeroKilled` still adds a `CharacterKilledLogEntry`, a visible chat notification that prints "<name> was lost.".

**Prevent:** before calling an engine action silent, list the campaign events it fires and read each SandBox listener, not only the branch the flag guards.

**Source:** `docs/reviews/rca-pr1323-refuge-warden-ranks-2026-11-15.md`
### Two engine methods share a name; cite the one the call site binds (cheat party screen, PR #1321, 2026-11-15)

**Why missed:** the hand-built copy of `PartyScreenHelper.OpenScreenAsCheat` used a Done handler that only returned true, citing "DefaultDoneHandler returns true". That is `PartyScreenLogic.DefaultDoneHandler`. The method `OpenScreenAsCheat` binds is the private `PartyScreenHelper.DefaultDoneHandler`, which releases the prisoners moved to the left first. Without it a released lord became a prisoner with no captor.

**Prevent:** when copying an engine setup field by field, read each delegate it binds at that exact line (the IL `ldftn` names the declaring type), never a method found by name search.

**Source:** `docs/reviews/rca-pr1321-cheat-troop-list-2026-11-15.md`
### A Coop id is an object key, not a StringId; an engine member is what its source says, not its name (#1329, 2026-11-15)

**Why missed:** guest trade passed Coop's `Player.HeroId` to `CampaignObjectManager.Find<Hero>`. Coop builds that id with `ObjectManager.TryGetId`, which returns the key it registered, `"Hero_" + StringId` (`HeroInterface.RegisterPrimary`), and `Find` compares `StringId` only, so the host refused every real guest. The same change read `MobileParty.SiegeEvent` as any siege; it is `BesiegerCamp?.SiegeEvent`, the besieger's side only. Both were read from their names, and the transport test faked the lookup with the string `"hero_1"`.

**Prevent:** resolve a Coop id through Coop (`IPlayerManager.TryGetSenderHero`, `IObjectManager.TryGetObject`) and hand TAOM the object's `StringId`. Before using an engine member, read the line that sets it. A seam that carries an external id gets one test with that system's real id shape.

**Source:** `docs/reviews/rca-coop-guest-trade-2026-11-15.md` (Class 1)

### A per-agent visual set at OnAgentBuild must also run after vanilla's in-place skin rebuilds (orc battle voice, 2026-11-16)

**Why missed:** the orc voice was set in `OnAgentBuild`, after `BuildAgent` had built the skin. `BannerBearerLogic.UpdateAgent` calls `Agent.UpdateSpawnEquipmentAndRefreshVisuals`, which runs `ClearVisualComponents`, `EquipItemsFromSpawnEquipment` and `AddSkinMeshes` again with no new `OnAgentBuild`, and TAOM's banner bearer feature triggers it in nearly every field battle. The native re-pick of the skin voice undoes the orc voice.

**Prevent:** before setting a per-agent visual in `OnAgentBuild`, grep the decompile for the other callers of `AddSkinMeshes` and `UpdateSpawnEquipmentAndRefreshVisuals` and hook the call they all share: implement `IMissionListener` and apply in `OnEquipItemsFromSpawnEquipment`, which `Agent.EquipItemsFromSpawnEquipment` raises after `AddSkinMeshes` (`Mission.AddListener` in `AfterStart`, not `OnBehaviorInitialize` (#606), and `RemoveListener` at the mission end). Keep the `OnAgentBuild` override, since the listener fires before `InitializeAgentRecord`. Make the set idempotent (return when the agent already shows the value) so the repeat call is free.

**Source:** `docs/reviews/rca-orc-battle-voice-2026-11-16.md` (finding 1)
### A missile index names a missile only until its removal; the next missile gets it at once (#1361, 2026-11-16)

**Why missed:** hits carry `AttackCollisionData.AffectorWeaponSlotOrMissileIndex`, and the ranged kit paired a shield hit with a later body hit, told extra arrows from his own and counted contacts by that index, each memory ended by a time window. Native pops a new missile's index from the back of the free list that a removal pushes to (decompiled 2026-11-16: `IMBMission_AddMissileSingleUsage` and `IMBMission_RemoveMissile`), so the very next missile in the mission takes a freed index. The builders knew of the reuse and guessed it was slow.

**Prevent:** tell a missile's kind by its weapon's item (`OnAgentHit` hands in `_missilesDictionary[index].Weapon`, Mission.cs:5655-5658; in `OnMissileHit` find it in `MissilesList`, which still holds it in single player, Mission.cs:6076-6078). End anything keyed by an index on `Mission.OnMissileRemovedEvent` (Mission.cs:1573, raised at 5770), sent through the same queue as the hits: a missile's hit callbacks come before its removal, because only `OnMissileRemoved` takes it from the table they read (5761). Also from this review: `AddCustomMissile` always appends and raises no behaviour callback (4954-4979); a blocked missile does reach `OnAgentHit`, through `OnAgentHitBlocked` (5537-5550); `GetMissileVerticalAimCorrection` answers pi, not NaN, for a target out of reach.

**Source:** [rca-hero-ranged-kit-2026-11-16.md](../rca-hero-ranged-kit-2026-11-16.md) finding 2.

### `is_hero` with no `<Hero>` is a hero in a custom game and a plain character in a campaign (#1366, 2026-11-16)

**Why missed:** the three mission heroes are XML characters with `is_hero="true"` and no `<Hero>` entry. In a custom game `IsHero` reads the XML flag (BasicCharacterObject.cs:154); in a campaign it is `_heroObject != null` (CharacterObject.cs:300), so it is false. The plan listed the `IsHero` readers of the mission code. It missed two that sat elsewhere: the take-over rule, which a custom game closes and a campaign opens (Mission.cs:6395), with the director's "new player body" path behind it, and the face cache view, which keeps a character's own face only for `IsHero` (Mission.cs:4331-4342, MissionFaceCacheView.cs:173-189).

**Prevent:** when a character moves between a custom game and a campaign, grep `IsHero` in the engine's mission, view and agent-build code, not only in TAOM, and for each branch write what both modes do. Known branches: fixed equipment and random item modifiers (Mission.cs:4284-4287, :4108), body and face (above), take-over (:6395), battle tier and power (BasicCharacterObject.cs:257-285, CharacterObject.cs:609-622). Give the spawn what the engine would give a hero (kit, body, age) rather than rely on the flag. Then follow every path the other mode's rule had closed to its end in TAOM code.

**Source:** [rca-story-free-heroes-2026-11-16.md](../rca-story-free-heroes-2026-11-16.md) finding 3, 4 and 5.

### A repeat-line consequence that reads `CurrentProcessedRepeatObject` acts on the first row of the page (#1350, 2026-11-16)

**Why missed:** the #1350 plan patched only the sponsor option's clickable condition, where `CurrentProcessedRepeatObject` is the row being built. Vanilla's consequence (LordConversationsCampaignBehavior.cs:551) reads the same getter at click time. By then `ConversationManager.GetSentenceOptions` has reset `_currentRepeatIndex` to 0 for each line matched after the repeat line (ConversationManager.cs:527-528), and `ProcessSentence` stores the click only in `_lastSelectedDialogObject` (:286). So the call to war went against the first kingdom on the page. The Data flow and Engine lenses each found it.

**Prevent:** in a repeat line, a condition or clickable condition reads `CurrentProcessedRepeatObject`; a consequence reads `SelectedRepeatObject` (vanilla's marriage and caravan consequences do; TAOM's `GiftConversationAdapter` does). When you patch one half of a vanilla repeat line, read the other half's getter too.

**Source:** /deep-review of #1350, Data flow lens item 3 and Engine compatibility lens finding 1.

### Reading the victim's state after RegisterBlow on a fatal hit reads a dead agent (Cleaving Blows, 2026-11-16)

**Why missed:** the momentum and reaction seams run after `RegisterBlow`, so on a kill the victim has already died (in single
player and on the co-op peer that owns the victim; on another peer Coop forwards the blow and the victim's health is unchanged): `Die` drops his weapons (`OnWeaponDrop` sets the slot to Invalid, `Agent.cs:3458-3462`, `:5529-5532`) and his wielded-item skill reads 0. The skill term then gave every kill the full bonus.

**Prevent:** in a seam that runs after the blow, treat any read of the victim's equipment or skills as untrustworthy when `Health <= 0`: skip the term on a fatal hit, or read it before `RegisterBlow`. Back the premise with a `[BlowDiag]` line until it is seen in game.

**Source:** [rca-cleaving-blows-2026-11-16.md](../rca-cleaving-blows-2026-11-16.md) finding A.
### An engine state a fix depends on is read with the lines that clear it (#1370, 2026-11-16)

**Why missed:** the #1370 fix holds the heroes until a siege lane stores a defender formation, and its comments said the castle tactic keeps each lane's first formation (`TacticDefendCastle.cs:665-679`). The same method clears every inactive lane each tick (`:921-924`) and refills a later lane from every formation with units (`:481-493, :701-735`), so formation 7 still took a lane 21 s into the probe run.

**Prevent:** before a comment states how long engine state lasts, grep the method for every writer of that state (here `SetLastAssignedFormation`), not only the reader that confirms the plan. Read a probe log to its end, not to the first moment that matches.

**Source:** [rca-1370-lane-hold-2026-11-16.md](../rca-1370-lane-hold-2026-11-16.md) finding 1.
### A scripted move is proven by where the body went, and its gate is the engine's own (#1415, 2026-11-16)

**Why missed:** the keep-distance step counted a step when `HumanAIComponent.SetScriptedPositionAndDirectionTimed` returned, and the check passed on that count. Whether the agent walks there is native: the formation's Move order is a Hold state that caps his speed as he leaves his slot (`HumanAIComponent.cs:622-633, :673-687`). The guard beside it was a hand list (player, mount, fleeing) that missed four conditions of `Agent.CanBeAssignedForScriptedMovement` (`Agent.cs:3242-3249`).

**Prevent:** store the start and the target at the call, and at the end of the hold count the move only when the body covered part of the step along its line. Gate a scripted move with `CanBeAssignedForScriptedMovement()` after a `HumanAIComponent` null check. Build a test point as the engine builds the target: copy his `GetWorldPosition()` and `SetVec2`, not a new `WorldPosition`.

**Source:** [rca-legolas-keep-distance-2026-11-16.md](../rca-legolas-keep-distance-2026-11-16.md) findings 1 to 3.

### Health removed by a blow comes from OnScoreHit, not OnAgentHit (#1435, 2026-11-17)

**Why missed:** the first hero balance tally summed `Blow.InflictedDamage` in `OnAgentHit`. The engine caps the health a blow removes at the victim's health, and sets it to 0 for an Immortal agent, only in a local (`Agent.cs:5503-5507`), and passes that value only to `OnScoreHit` as `damagedHp` (`Mission.cs:5672`). So every killing blow added its overkill, and a blocked missile could add its shield damage. One unattended run was spent on the wrong numbers.

**Prevent:** to count health dealt or lost, override `OnScoreHit` and skip `isBlocked` and `!(damagedHp > 0)`, as `LongDefeatMissionLogic` does. Use `OnAgentHit` only when the raw blow is the thing measured, and say so in the comment.

**Source:** the tier 1 deep review of #1435 (data-flow T1, engine F1).

### At OnRemoveBehavior every agent handle is already cleared: a mission-end teardown reads no agent (#1497, 2026-11-19)

**Why missed:** stamina's teardown gave back its AI input callback claims soldier by soldier and guarded each with the liveness test it uses in the mission tick (`IsCurrentOccupant` and `IsActive`). `Mission.EndMissionInternal` (`Mission.cs:4652-4659`) calls `Agent.Clear` on every agent before any behavior is removed, and `Clear` zeroes the native pointers (`Agent.cs:5228-5242`), so `IsActive` reads through a null pointer. It raises no `OnAgentRemoved` or `OnAgentDeleted`, so a store's own removed mark is not set either. The catch logged an error and the line that dropped the claims never ran, so a static ledger kept the dead mission's agents.

**Prevent:** code reached from `OnRemoveBehavior` reads no `Agent` member and makes no engine call on an agent: it clears its own managed state and drops its references, as Marshal's Word's `MarshalFireAdapter.Drop` does. A liveness guard that is right in the mission tick is not a guard at mission end. Put the drop first in the method, so nothing after it can keep it from running. A source-text test forbids `agent`, `IsActive` and the store in the teardown body.

**Source:** [rca-stamina-phase0-2026-11-19.md](../rca-stamina-phase0-2026-11-19.md) row 1 (lenses 5 and 2).

### An engine switch that holds one value per agent gets one owner when a second feature needs it (#1497, 2026-11-19)

**Why missed:** nothing was missed in review; the plan's critics found it before the code. `Agent.SetHasOnAiInputSetCallback` is one flag per agent, and the engine then calls every component on that agent (`Agent.cs:1654-1666`). Marshal's Word wrote the flag directly and switched it off when it let a soldier go. Stamina needs the same flag on an exhausted soldier, so either feature's write would have switched the callback off under the other, and a released Marshal's Word component would have kept running on reset state while stamina held the flag on.

**Prevent:** when a second feature needs a per-agent engine switch (a callback flag, an agent flag bit, a speed limit), move the write into one owner type with a claim per feature (`AiInputCallbackClaims` over `OwnerClaimLedger`), switch on with the first claim and off with the last, and make each feature's callback answer only while that feature holds its own claim. Pin the single writer with a source scan over `Main` and `Client`. List every writer of the switch, vanilla first, before the design, as the architecture rule "Writers before gates" asks.

**Source:** [rca-stamina-phase0-2026-11-19.md](../rca-stamina-phase0-2026-11-19.md) and [stamina.md](../../features/stamina.md), "The shared AI input flag".

### A soldier who spawns into his own formation lands where the formation's order position is on that tick (#1105 slice 2, 2026-11-21)

A field story mission positioned the attackers' formation at its start place once, when the wave's batch opened, and spawned the batch over several ticks with `SpawnsIntoOwnFormation`. The part of the batch that spawned on the second tick appeared more than 25 m away, beside the defenders: 4 of 12 skirmishers in run `E:/Temp/scenario-runs/20261121-183158`. The spawn check read "ok", because on a siege it measures only the height.

- **Why missed:** the mechanism was copied from the defenders' recorded muster places, where every batch spawns whole on one tick and the formation holds a Move order. An attacker formation under AI moves its order position between ticks, and nothing in the copy said that the place lasts one tick only.
- **Prevent:** when a spawn takes its frame from a formation (`SpawnsIntoOwnFormation`), set the formation's position before every call that spawns, not once per batch. Give each new spawn path a check that measures ground distance from the intended place, and read it in the first run.
- **Source:** [story-missions.md](../../features/story-missions.md) "Field missions (slice 2)"; `LongDefeatDirector.Effects.cs` `SpawnBatch`, `LongDefeatDirectorFieldTests`.

### Soldiers held at a post fight only where the enemy must come to them (#1105 slice 2, 2026-11-21)

The free heroes of a story mission stand as one group, off AI control, under a Move order at a wall lane. The first field mission kept that. In the open the heroes were passive: Aragorn landed 4 hits in 6 minutes and took 820 damage, mostly from skirmishers who stood off (run `20261121-184542`). The same heroes under the team AI killed 12 attackers in 52 s (run `20261121-185311`). A whole wave that arrives together in the open also kills a hero in about five seconds, where a wall lets attackers come a few at a time.

- **Why missed:** the group and its order were designed and proven on a wall, where the ladders bring the enemy to the post. The field slice changed the scene and kept the stance, and no test can show how an AI formation fights.
- **Prevent:** when a mission mode moves to a new kind of scene, list what the old scene did for it (funnelled the enemy, protected flanks, limited how many arrive at once) and decide each again. Judge the fight in the first unattended run by hits landed and damage taken per minute, not by the end result alone.
- **Source:** [story-missions.md](../../features/story-missions.md) "Field missions (slice 2)"; the `[HeroAbilities][Combat] summary` lines of the two runs.

### An engine action that can refuse or defer is a request: the caller acts on its answer (#1105, 2026-11-22)

**Why missed:** `KillHeroInBattle` already read the result back from the hero (Killed, Deferred, Refused), and the chronicle used that answer for a log line only. A test named `AKillTheEngineDefers_StillResolvesTheEvent` wrote the behaviour down as intended, because "the end of his battle finishes the mark". The builder and two review lenses read `KillCharacterAction.ApplyInternal` to the death mark and stopped. Nobody read the two completion paths to their conditions: `AgingCampaignBehavior.DailyTickHero` returns with the life and death cycle off and asks `Hero.CanDie` first, and `Hero.CanDie` lets any issue or quest veto a death. So a hero the engine left alive was announced dead, and the event paid its effects.

**Prevent:** when an adapter returns what the engine did, every value needs a branch in the caller that changes state; a log line alone is not a branch, and a test named "still resolves" for a value that is not success is the warning sign. Before a comment or a doc says that the engine "finishes" something later, read each completion path to its first `return` and write its conditions beside the claim. When state must wait for the engine, prefer what is already saved (here the window's close day and the engine's own death mark) with a daily retry over a new saved field. A retry must keep the engine's own guard: a second `ApplyByBattle` on a marked hero kills him inside his battle, which the engine's daily tick never does.

**Source:** Codex adversarial review of 2026-11-22, F1 (HIGH); `ChronicleService.ResolveHero`, `ChronicleWorldAdapter.KillHeroInBattle`; `docs/reviews/rca-story-missions-codex-2026-11-22.md`.

### A message's direction in our code is not its sender: trace every Coop path into the broker (#1471, 2026-11-22)

**Why missed:** TAOM.CoopCompat named its messages by direction ("server to client") and the client handlers trusted any message of that type. Coop has two paths that publish a message into a client's broker with no sender identity: the mission P2P client (`LiteNetP2PClient.HandleReceivedPayload`) and the server relay (`RelayPacketHandler.HandlePacket`, which sends a mission peer's raw bytes over the server link). So a mission peer could forge a career update, and a check of the sender's `NetPeer` could not have stopped the relayed copy. The token that fixed it then cut a path Coop's join queue covered: a player who loads gets queued packets, but the token broadcast skipped every connection that had not said hello yet.

**Prevent:** before a co-op handler trusts a message, list every Coop path that can publish that type into the broker, the relay and the mission P2P client included, and say which one the check closes. When a fix gates delivery on a new condition, list what the old path delivered in the gap and who delivers it now. A sequence number is compared only inside the process that counts it.

**Source:** [rca-coop-session-token-2026-11-22.md](../rca-coop-session-token-2026-11-22.md) classes 1 and 2.
### An enum member named for a mission kind proves nothing until a line sets it (#1537, 2026-11-22)

**Why missed:** several gates kept features out of arenas and tournaments with `mission.CombatType == MissionCombatType.Combat`, three of them under a comment that `ArenaCombat` covers arenas. The enum has that member, so the comment read as a fact and went from gate to gate and into four feature docs. No installed assembly calls the setter and the native reset writes 0, so the value is `Combat` in every mission and the test excluded nothing. Every kept log line agreed (`combatType=Combat`), but all of them came from battles, where `Combat` is the right answer too, so they could not show the fault.

**Prevent:** before a gate relies on an engine value to tell two kinds of mission apart, find the line that writes each value (the setter's callers, then the native default) and quote it at the gate. Where nothing writes it, use a signal the mission kind itself creates: its mission behaviours. A log line proves a gate only when it comes from a mission the gate has to close.

**Source:** the research on issue #1537 of 2026-11-22 (`Mission.cs:1173-1181` and `:1605`, native field offset `0x1044840`); `SignatureMissionGate.IsArenaOrTournament`; `SignatureMissionGateTests.EveryArenaGate_AsksForTheArenaBehaviours`.

### An equipment set's type, not the slot it fills, decides where vanilla writes it back (#1544, 2026-11-23)

**Why missed:** #486 fixed the `FillFrom` flag on a promoted companion's civilian set and treated the set's type as settled. The type came from earlier: for a troop with no civilian set, `Hero.SetInitialValuesFromCharacter` clones the `neutral_culture` civilian roster, whose `<EquipmentSet>` has no civilian flag, and `MBEquipmentRoster.InitEquipment` types such a set `Battle`. Vanilla's inventory Cancel (`InventoryLogic.PartyEquipment.ResetEquipment`) routes each saved copy by its type, so the civilian copy overwrote the battle kit and the player's committed gear was lost. Nothing in TAOM wrote the troop kit back, which is why a search for writers found none.

**Prevent:** when a hero gets a set from a fallback, check the set's `EquipmentType` as well as its slots, and fix it where the hero is built. Before you call a hero's kit safe, list the engine readers that route by type (`EquipmentHelper.AssignHeroEquipmentFromEquipment`, `InventoryLogic.PartyEquipment.ResetEquipment`, `BasicCharacterObject.FirstCivilianEquipment`). A roster set in XML is `Battle` unless it says `civilian="true"` or `equipmentType`. A test of a kit copy fills real items, a modifier, a cosmetic item and the quest flag: an empty kit passes an implementation that erases the slots.

**Source:** deep review of 2026-11-23 (lenses 2 and 5, Codex pre-review); `HeroCommissionAdapter.MakeCivilian`; [field-commission.md](../../features/field-commission.md) "The civilian set's type, and lost gear (#1544)".
### Detect an exception another mod swallows by the postfix it skips, not by the state it leaves (#1545, 2026-11-23)

**Why missed:** BannerlordCoop's finalizer on `GauntletMovie.LoadMovie` swallows a themed prefab's build exception. The first fix inferred the failure from `RootWidget == null`, which only one of the failure points leaves; a binding failure left a root, and a parse failure left a movie whose `Release` throws.

**Prevent:** to learn whether a method threw when another patcher may swallow it, mark in a prefix and clear in a postfix: Harmony skips every postfix when the original throws, whoever's finalizer handles it (`HarmonyPatchSemanticsTests`). Before cleaning up a half-built engine object, read its `Release` for fields the failed build left null.

**Source:** [rca-coop-themed-fallback-2026-11-23.md](../rca-coop-themed-fallback-2026-11-23.md) rows 1 and 2.

### A value written in the stat pass stays until the next stat update: ask for that update yourself

**Why missed:** Weapon Choice (#1666) raised `AiWeaponFavorMultiplierPolearm` for a charged formation and put it back by refreshing the formation's members at the release. The first version assumed a soldier's stats are recomputed often. They are not: the engine runs `UpdateAgentProperties` at spawn, on a mount or dismount, when an order changes the formation's defensiveness, on an arrangement order, on a captain change, on a banner change, on a weapon usage change and on ammunition, drop and pickup (`Agent.cs:1040, 1123, 1791, 1816, 2383`, `Formation.cs:2832, 2837`, `ArrangementOrder.cs:143`, `BannerBearerLogic.cs:148`, v1.5.7). A wield (`Agent.OnWieldedItemIndexChange`) runs none, and a change of formation runs one only for a soldier `AmmoSupplyLogic` supplies (`Formation.cs:2286`). A soldier who left the charged formation kept the raised value for the rest of the battle, and a hint text promised a slider change "at each soldier's next weapon decision".

**Prevent:** A feature that makes a stat-pass value depend on state that changes during a mission lists the events that refresh that agent's stats, each with its line, and asks for the update itself on every change of the state. It remembers the agents it changed and refreshes those, not the present members of a group, and it does the same on its error path. A hint or doc says "at the next stat update" and names when that is, never "at once".

**Source:** `/deep-review` of #1666, 2026-11-29, lens 5 traces 3 and 4; `docs/features/weapon-choice.md` "Design Challenge".

### Test for a busy weapon arm the way the engine does: name the codes, never compare with `Other` alone

**Why missed:** `ChargeOrders.TryOrder` gave a wield order only when `Agent.GetCurrentActionType(1) == ActionCodeType.Other`. The enum also has `Idle` (35) and `Guard` (36), and `Native/ModuleData/action_types.xml` types 132 actions `actt_idle` and 55 `actt_guard`. Which code a resting soldier reports is action-set data nobody had read, so the test could have refused every soldier and the feature would have done nothing with all unit tests green. Vanilla tests the other way round: `HumanAIComponent.IsInImportantCombatAction` (`HumanAIComponent.cs:397`) names the busy codes.

**Prevent:** A guard on an action code lists every code it accepts or every code it refuses, with the enum read from the installed build, and its in-game check has a line that shows the guard refusing everyone (for #1666: `orders=0` with `onsets` above 0).

**Source:** `/deep-review` of #1666, 2026-11-29, lens 2 finding 1.

### The Square arrangement ignores its form order; only a Circle can be opened (archers in the square, 2026-11-29)

A build put archers inside a spear square by ordering the square to its widest form. `FormOrder.OnApplyToArrangement` sends a `RectilinearSchiltronFormation` (what `ArrangementOrderSquare` makes) to `Form()`, which always takes the maximum rank count (`FormOrder.cs:95-97`, `RectilinearSchiltronFormation.cs:25-30`), so every form order gives the same tight block: 5.3 m wide for 40 men, with a hollow of about 2.3 m. `CircularFormation` reads the form order (a custom width is the ring's diameter). Before a design leans on a form order, read the branch of `OnApplyToArrangement` for the arrangement type it will meet. The build was removed before commit; the lens read the engine where the builder had read only the class name. Record: [troop-roles.md](../../features/troop-roles.md) "Archers inside the square: tried and taken out".

### A formation's order position is its front, not its middle: offset a ring or a block you centre on a point (#1652, 2026-11-30)

The first spear ring ordered a Circle to the archers' position and the archers' Square to the ring's centre. Both were wrong. A `CircularFormation` puts its men round the local point (0, -Radius) (`CircularFormation.cs:145`), so its order position is the front rank and its centre is one radius behind; a `SquareFormation` has its front side at local y 0 and its rear at y -side (`SquareFormation.cs:157`, `:167`), so a square ordered to a point fills the area from that point to one side behind it. The archers stood in the ring's front rank. The fix orders the ring to centre + facing x radius with a fixed `FacingOrderLookAtDirection` (a ring that turns to face the enemy moves its centre), and the archers to centre + facing x half their depth. The engine's own `BehaviorFireFromInfantryCover.cs:34` offsets by depth for the same reason. Before you order a formation to a point you mean as its middle, read `GetLocalPositionOfUnit` of the arrangement it will hold. Reference: copy a vanilla behaviour that already does the job (`BehaviorDefensiveRing.cs:46-57` sizes a ring round archers) before writing geometry of your own. Record: [troop-roles.md](../../features/troop-roles.md) "The ring".

### A bad game result is the code's until a read of the code clears it (#1652, 2026-11-30)

Two of six ring runs showed "no screen phase", and the builder explained them by the riders' timing. The cause was the builder's own rule: a charge at the guarded archers (`friendsCharged`) set the spears at once, so the spearmen squared up where they stood, up to 80 m away, before any screen formed. The lens and two outside runs found it from the code in minutes. Before a game result goes into a doc as the enemy's or the engine's doing, trace the decision that produced it through your own code; a run log with a mode counter (`ai_rings=` on the `roles_screen` line) settles which branch ran. Record: [troop-roles.md](../../features/troop-roles.md) "The ring".

### Before you clear an agent's scripted order, prove that you still own it (#1687, 2026-12-02)

**Why missed:** A squad released a member when a siege machine or a ladder queue took him, and the release called `Agent.DisableScriptedMovement`. An agent has one scripted position. The machine had already overwritten the squad's order with its own (`UsableMachine.cs:1103`), so the release deleted the machine's order. Every unit test was green, because the fake agents had only one owner. The same build also recruited men by `Scene.DoesPathExistBetweenPositions`, which compares navmesh islands: it is true for a man on the wall who must walk 195 m back around.

**Prevent:** A release asks who directs the agent now (`IsDetachedFromFormation`, `IsInLadderQueue`, `InteractingWithAnyGameObject`) and touches only what no other system took. Recruit with `CanBeAssignedForScriptedMovement` and a positive rule for where the man must stand (the face ids of the field), not with a list of places he must not stand. Give the fake agent a second owner in one test.

**Source:** `/deep-review` of #1687, lens 5 and lens 2; `docs/reviews/rca-siege-gate-squad-2026-12-02.md` H1, H2.

### A spawn stands on the physics floor under the man's centre, not on the navmesh (#1402, 2026-12-02)

**Why missed:** An upgrade replaced a soldier at the edge of a stair, and the new one stood 5 m lower. The navmesh has a hole there, so the first fix refused men without a navmesh face. The native spawn never reads the navmesh: `IMBAgent.SetInitialFrame` (v1.5.7, RVA `0x6E20C0`) checks the mission boundary and then casts a ray down the centre (RVA `0x1B6EB0`, start 1.5 m above, exclude flags `0x2051B189`). A man can stand with his capsule on an edge while his centre is over nothing.

**Prevent:** Before you spawn or respawn at a living man's place, ask `Scene.GetGroundHeightAtPosition(at, BodyFlags.CommonCollisionExcludeFlagsForAgent)`, which is the same ray, and compare it with his height. `Agent.TeleportToPosition` does not help afterwards: it runs the same placement.

**Source:** `docs/reviews/rca-siege-gate-squad-2026-12-02.md` G2, G3; lens 2 of the review.

### A freeze that ends by itself is slow work, not a deadlock: run the engine's suspect method outside the game and grow its input (#1693, 2026-12-02)
A siege stood still for 21 s in `ManagedScriptHolder.TickComponents` and then went on. The sampled stack named only the main thread, which waited for its workers. Of the components that tick there, `LadderQueueManager` has a method that calls itself twice for each slot and keeps no result. A script built the class with `FormatterServices.GetUninitializedObject`, set its private fields and timed the installed method: 0.01 ms with a full queue, 3.4 s with 300 slots and only the last one filled.
- **Why missed:** the first read looked for a long loop in each `OnTickParallel` body and passed over recursion in a helper. The first list of components was also typed by hand and left this one out.
- **Prevent:** when a stall is inside a parallel tick, list every override of that tick from the decompile with a script, and follow each helper for recursion and for input that grows with the battle size. If the suspect is managed arithmetic, time the installed method before you name a cause. Check that a long frame is not the ESC menu first (`[FactionUI] front-end images loaded`).
- **Source:** [ladder-queue.md](../../features/ladder-queue.md), "Measurements".

### Applying a graphics option always saves the player's options file (2026-12-03)

**What happened:** a test step (#1718) lowered options with `NativeOptions.SetConfig` and `Apply`, and four texts said that `engine_config.txt` is never written. The native apply ends with the save of that file, whatever its arguments are, and the engine's shutdown saves it too.

**Why missed:** our adapter's parameter `persist: false` leaves out `SaveConfig`, and the managed wrapper shows no save. The claim was copied from Lighten the Host without a look at the native function.

**Prevent:** Before code changes an engine option for a time, keep the player's values in a file of our own first (Lighten the Host) or put the options file back from outside (the trial runner). For a claim that the engine does not write something, read the native function: `python tools/native_decompile.py --engine-method <name>`.

**Source:** [rca-far-cost-options-file-2026-12-03.md](../rca-far-cost-options-file-2026-12-03.md), #1718.

### A blow of 0 damage gives no reaction, and the engine's charge has its own speed limits (#1719, 2026-12-03)
The first build of the chariot wheels gave a knockdown blow with 0 damage, so that the wheels floor a man and do not hurt him. `Agent.HandleBlow` (v1.5.7, `Agent.cs:5486`) returns at `InflictedDamage <= 0` before it handles the flags, so no man would have fallen. The design also said that a chariot floors by charge from 1.72 m a second. That number is the threshold of TAOM's own `ChargeKnockdownService`; the engine raises no charge unless the mount runs above 1.36 times its monster's `relative_speed_limit_for_charge` and closes above that limit (native `0x67D5F0`: 5.85 and 4.3 m a second for the chariot).
- **Why missed:** the flags were read and the early return above them was not. The speed came from a rule of ours that runs after the engine's own test.
- **Prevent:** a blow that must only move a man still needs at least 1 damage, read again against his health when it is given. Before you state from which speed or distance an engine event happens, read the engine's test that raises it, and not the hook that answers it.
- **Source:** [role-effects.md](../../features/role-effects.md), "Knockdown by the wheels".

### A trait row that names a function reaches only the troops that the trait's own gate lets in (#1719, 2026-12-03)
The beasts' rage was given to the function `beast`, and the text said 11 troops. Three of them are riderless spiders, which are not `IsHuman` for the engine, so `DreadAgentGate.CanAffect` refused each of their kills. Their bite also passes no damage model. The page, the doc and the in-game check promised a rage that could not start. It is the third time that the riderless spiders fall through an `IsHuman` test ("An agent that stands in for a troop", above).
- **Why missed:** the row was counted in the data, and the gate was read for trolls.
- **Prevent:** for each new trait, list the troops of its row and walk one of each body kind (man, troll, rider, riderless creature, hero) through the gate and the damage path before you write a count into a text.
- **Source:** [role-effects.md](../../features/role-effects.md), "Fearless beasts and their rage".

### Give state back to the engine before you delete the record that remembers it (#1719, 2026-12-03)
The end of a rage took the beast off the list first and then gave its group flag back. An exception in the native call left a troll with no flag and no record, and the stand-down, which walks the list, could not help him.
- **Prevent:** order the end as: restore on the engine's side, remove the record, publish, then the work that reads the published list. Pin it with a fake whose restore throws once and a stand-down after it.
- **Source:** `RecklessStore.EndLive`.

### A mission from `MissionState.OpenNew` is friendly: set `IsFriendlyMission = false` before a mode binds Tab (The Board Is Set, #1721, 2026-12-04)

`Mission.IsFriendlyMission` starts true (`Mission.cs:956`), and a friendly mission ends on game key 4, Leave, which is Tab (`Mission.cs:3767-3771`, `GenericGameKeyContext.cs:54`). The board bound Tab to "next squad" and its launcher discarded the mission `OpenNew` returns, so a held Tab ended the match by the engine's exit and skipped the board's own end.

- **Why missed:** the fix lived only as comments in `LongDefeatMissionLauncher.cs:94-96` and `StoryMissionLauncher.cs:75-77`, and the board's launcher has the shape of `FordsMissionLauncher`, which binds nothing to Tab and keeps the default.
- **Prevent:** a launcher keeps the mission `OpenNew` returns and states the friendly flag. Before a mode binds a key, read the engine's binding of that key in `GenericGameKeyContext` and what the mission does with it. Pin the flag with a test (`BoardMissionLauncherTests`).
- **Source:** [rca-board-is-set-2026-12-04.md](../rca-board-is-set-2026-12-04.md) F2.

### The player who does not lead the army stands in the general's formation (Hearten, #1760, 2026-12-05)
A captain's Hearten walked `leader.Formation`. In an army that an AI lord leads, the engine first makes the player captain of the formation he leads (`AssignPlayerRoleInTeamMissionController.AssignSergeant`, `formationToLead.Captain = sergeant`) and then, at the end of deployment, moves his body into the general's formation (`GeneralsAndCaptainsAssignmentLogic.OnDeploymentFinished`, `initialPlayerAgent.Formation = playerTeam.GetFormation(FormationClass.NumberOfRegularFormations)`). His Hearten reached only the general and himself.
- **Why missed:** the design read "the formation he is in" as "the formation he leads"; for an AI captain they are the same (`OnCaptainAssignedToFormation` moves him in).
- **Prevent:** for "the men this leader commands", read `Formation.Captain == leader` (and `PlayerOwner` where the player's order controller counts), not `leader.Formation`.
- **Source:** `Main/Features/TroopRoles/Hooks/HeartenRunner.cs` (`InReach`); the engine behaviour lens of the #1760 deep review.
