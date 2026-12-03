# War Elephant (Harad rideable mount)

> **Locomotion (#1474): each beast plays its own gait and idle clips in the live Armory since 2026-11-19.**
> The slide at speed had one main cause: each gait clip claimed 2.0 to 3.6 m a loop and its feet covered about
> 1.6 m. The war elephant and the mumak each have their own clips (`war_elephant_*`, `mumakil_*`), retargeted from
> a licensed African elephant walk, with feet that cover the claimed travel, and the mumak has its own action
> set, `as_mumakil`. Mike judged the mumak's walk, attack and death in game (2026-11-19, 2026-11-20); the stand
> after a stop, the pace after a charge and the whole war elephant are not yet watched. The game plays what the
> Kit cooked into each clip's cache entry, so a rewritten master or clip record changes nothing until the Kit
> starts once. Gates: `python tools/check_gait_stride.py`, `python tools/bind_elephant_clips.py --check`. Detail:
> "Locomotion rebuilt from a real elephant walk" below.

> **Current state (2026-09-29): KEYforce's art, confirmed in game.** The elephant's body is KEYforce's
> `sk_elephant_basemesh_a` (`Assets/creature/elephant/mesh/SK_Elephant_Basemesh_A_geo.tpac`), replacing ADOD_Beasts's
> `elephant_mesh`. Its harnesses are KEYforce's six (`SK_Elephant_Armor_Variations_geo.tpac`), all `family_type="10"`:
>
> | Item | Mesh | Name | Body armour | Howdah |
> |---|---|---|---|---|
> | `sk_elephant_armor_a` (id kept; the ADOD armour mesh is gone) | `sk_hd_elep_armor_med_a` | [Harad] Elephant Armor I | 60 | no |
> | `sk_elephant_armor_heavy` | `sk_hd_elep_armor_heavy_a` | [Harad] Elephant Armor II | 70 | no |
> | `sk_elephant_armor_elite` | `sk_hd_elep_armor_elite_a` | [Harad] Elephant Armor III | 80 | no |
> | `sk_elephant_armor_howdah_med` | `sk_hd_elep_armor_howdah_med_a` | [Harad] Light Elephant Howdah | 60 | platform + crew |
> | `sk_elephant_armor_howdah_heavy` | `sk_hd_elep_armor_howdah_heavy_a` | [Harad] Heavy Elephant Howdah | 70 | platform + crew |
> | `sk_elephant_armor_howdah_elite` | `sk_hd_elep_armor_howdah_elite_a` | [Harad] Elephant Howdah | 80 | platform + crew |
>
> The three howdahs share one deck placement (they differ in side armour and tusks), so the one `taom_howdah_platform`
> prefab and its two crew archers serve all three: `ElephantConfig.HowdahHarnessStringIds` is the trigger list and
> `HowdahHarness.GetsPlatform` the rule. The plain armours carry no howdah, so they get no platform (the old plain
> armour's crewless platform is gone). `harad_elephant_rider` has three rosters, one per howdah; nothing wears the plain
> armours yet. `adod_elephant_geo.tpac` stays: it carries the `elephant_skeleton` (and its fitted hit capsules) that the
> new body, the armours, the Mumakil and every clip ride.
>
> **Verified 2026-09-29 (Custom Battle, v1.5.3):** the new body renders with the howdah on its back; one battle spawned
> 91 howdahs (33 light, 26 heavy, 32 elite), every one with its crew force-spawned (`crew force-spawned: 2 archer(s)`),
> `seated=2/2` in 970 status lines, zero drift, no exception. **Still owed:** the #624 hit test on the new body (the
> capsules were fitted to ADOD's skin), an uncrowded walk-and-turn slide measurement (the 91-elephant battle's
> `carriedV`, median 0.36 m/s and p90 about 0.9 m/s while fighting, cannot separate pushing from sliding), a ridden
> elephant death (none died in the 2026-09-29 battles), and the campaign crew checks under "Open items". The dated
> history below is kept as written.
>
> **Status: C# BUILT + WIRED (2026-06-05); ACTION-SETS SELF-CONTAINED IN LOTRLOME (2026-06-08); IN-GAME BATTLE CONFIRMED (2026-06-08).**
> The mount-lock + the structural trample/tusk mechanic are a behavioral port of ADOD_Beasts's elephant, adapted to
> **v1.4.5**, fully wired (IoC + SubModule) and green. The attack **cadence** (deterministic cooldowns, 2026-06-10) and
> the per-kind randomized **damage** (trample 50-100, tusk 50-75, 2026-06-15) are TAOM's own rebalance — NOT 1-for-1 with
> ADOD_Beasts. Supersedes the paused [Giant Spider](spider.md).
>
> **ADOD_Beasts dependency ELIMINATED (2026-06-08).** After resolving two data-pipeline crashes during the LOTRLOME-
> standalone deployment (see "Action-sets deployment crash history" below), ADOD_Beasts `as_elephant` action-set block
> was ported into `LOTRLOME_Armory/ModuleData/action_sets.xml` (merged into the module's single `soln_action_sets`
> entry in `project.mbproj` — the same pattern as `as_spider`). The game now loads and elephants spawn in battle
> without ADOD_Beasts in the load order.
>
> **IN-GAME BATTLE CONFIRMED (2026-06-08).** Multiple war elephants with Harad riders spawned and fought correctly
> in battle (screenshot: 5 elephants, riders visible, correct mesh, formation movement). Animations run from the
> ADOD_Beasts `as_elephant` clips already in `LOTRLOME_Armory/Assets/creature/elephant/animations/` (the 35 tpacs copied
> during self-contained clip consolidation). Remaining steps: author TAOM-owned `as_war_elephant` action-set with
> the TAOM-authored clip names, revert the TEMP `troops_harad.xml` test entry, author the actual Harad rider troop.
>
> **First-test deployment (2026-06-06) — CONFIRMED.** The Monster + Item were deployed to live `LOTRLOME_Armory`
> with the Monster's `action_set="as_elephant"` / `monster_usage="elephant"` (both from ADOD_Beasts).  Deployed/changed:
> - `LOTRLOME_Armory/ModuleData/Monsters/LOTR/lotr_monster_elephant.xml` (NEW, de-risked refs) + registered in `LOTRLOME_Armory/SubModule.xml`.
> - `<Item id="taom_war_elephant">` added to live `LOTRAOM_horses.xml`.
> - **TEMP** `Horse`-slot mount on `harad_militia` (`Main/.../troops_harad.xml`, marked `TEMP-ELEPHANT-TEST`, REVERT before commit) so a Harad party fields an AI-ridden elephant.
> - Backups: `*.bak-elephant` beside the two edited LOTRLOME files.
>
> **Trample tick VERIFIED 1.4.5-safe (2026-06-06).** The howdah workflow proved `AgentComponent.OnTickAsAI` (the
> virtual override ADOD_Beasts uses for trample/crew AI) **does not exist in v1.4.5** — so ADOD_Beasts's *own* trample is dead on our
> engine. TAOM's port pre-fixed this: `ElephantMissionBehavior : MissionLogic`, trample runs in `OnMissionTick`
> iterating `Mission.Current.AllAgents` ([ElephantMissionBehavior.cs:60](../../Main/Features/Elephant/ElephantMissionBehavior.cs#L60)), not on an AgentComponent. The trample will fire.
>
> **Self-contained clip consolidation — DONE (2026-06-06/08).** LOTRLOME's `elephant_harad_armor_01_geo.tpac`
> carries `elephant_skeleton`. The clip set (**31 `*_anm.tpac`** + **4 `elephant_anims_all_*_geo.tpac`**, 35 total)
> was copied to `LOTRLOME_Armory/Assets/creature/elephant/animations/`. ADOD_Beasts `as_elephant` action-set block
> was ported to `action_sets.xml` (2026-06-08, same pattern as `as_spider`). Monster still points at `as_elephant`
> (ADOD_Beasts id) + `monster_usage="elephant"` — next step: rename to `as_war_elephant` + `war_elephant` usage when
> authoring the full TAOM-owned action-set with TAOM clip names.
>
> **UPDATE 2026-09-19 (#627): crew spawn is back ON for the howdah harness (`sk_elephant_armor_howdah_elite`, the
> visible elite howdah the Harad elephant rider now wears); bone tracking stays off.** The platform was rebuilt with
> its floor's underside 0.33 m above the elephant's capsule, and each crew archer has its own origin (`HowdahCrewAgentOrigin`) so
> a crew casualty never books the rider. The status line's `carriedV` measures any slide ("Reading the howdah log").
> The June record below stays as history.
>
> **CREW / HOWDAH — slide root cause DIAGNOSED (2026-06-10); fix DEFERRED by project-owner decision.**
> `TaomHowdahMachine` + `TaomHowdahStandingPoint` ship 4 seats in a 2×2 grid. Crew is force-spawned at battle
> start (sealed-package model — `harad_archer` ×4, not drawn from party roster).
>
> **CURRENT SHIPPED STATE (2026-06-10): the elephant rides, tramples, and walks/charges WITHOUT sliding** — but with
> **no howdah crew** and **no spine bone-tracking**. The isolation ladder confirmed TWO independent slide sources —
> (1) the force-spawned crew and (2) bone-tracking — both of which physically shove the elephant. Both are **disabled
> for now** (project-owner decision: defer the fix). Cavalry-reassignment + trample are confirmed innocent and stay
> enabled. The empty howdah still instantiates and follows the elephant via the fixed-offset path. To resume the
> crew+howdah feature, implement the physics-contact fix and re-enable the two disabled paths — see
> "### Slide root-cause isolation" below for the confirmed diagnosis + the planned fix.
>
> **2026-06-10 — what this session changed (some confirmed, some under test):**
> - **One slide source fixed — action codes:** `act_war_elephant_attack_*` resolved to `act_none` (channel 0 =
>   locomotion channel → kills walk/run cycle while engine keeps translating = slide). Fixed: renamed to
>   `act_elephant_attack_1/2/3` (verified live in LOTRLOME action_types.xml + action_sets_elephant.xml). This
>   removed a *constant* slide but a residual slide remained — see the isolation section for the two further sources.
> - **Trample-into-empty-air gate restored:** ADOD_Beasts's `target != null && distance < 3m` gate was missing from the
>   1-for-1 port. Trample fired ~1–2×/sec into empty air overriding channel 0. Fixed: `TrampleTriggerRange = 3f`
>   proximity + facing scan before firing.
> - **Bone tracking (Spine1_05) implemented — but is a SUSPECTED slide source (under test):** `TaomHowdahMachine`
>   resolves `Spine1_05` by case-insensitive name enumeration on first live tick, then `GetBoneEntitialFrameWithIndex`
>   + `TransformToParent` each tick. Load-time AV (bone APIs during `OnAgentBuild`) fixed by the `_liveTicking` flag.
>   BUT the isolation ladder shows bone-tracking is likely the second slide source — it SetFrames the howdah's `bo_`
>   physics floor *at the spine bone* (inside the elephant's collision capsule), and the solver shoves the elephant.
> - **SmartCavalryAI default changed to `false`** — user disabled in MCM during debugging; default updated to match.
> - **Archer "constant draw" fixed:** the per-tick `SetActionChannel(0, act_howdah_stand_bow)` pose-lock (added
>   earlier this session as the jitter fix) pinned the archer's upper body in a draw stance so the combat AI could
>   never fire. **Removed** (2026-06-10) — combat AI drives the bow animation; the archer is held by `TeleportToPosition`.
>   (`SetOnLandState`/`AgentOnLandFlags`, ADOD_Beasts's anti-fall API, do NOT exist in v1.4.5 — confirmed zero matches.)
>
> 1. **`GetTickRequirement()` missing** — `TaomHowdahStandingPoint` didn't override `GetTickRequirement()` so the
>    engine never called `OnTick`. Fixed by adding `TickRequirement.Tick | base` override (2026-06-08).
>
> 2. **Howdah at terrain level (archers invisible + elephants blocked)** — `RepositionToElephant()` used
>    `GetBoneEntitialFrame` on the `Spine1_05` bone, which returns Z ≈ 0 in entity-local space in v1.4.5
>    (bone origin is near the entity pivot, not the physical bone location). Fixed (2026-06-09): use simple
>    `elephantAgent.Position + Vec3(0,0,HowdahHeightAboveGround=3.2f)`.
>
> 3. **End-of-battle freeze (1st root cause)** — `LockUserPositions=true` was set on seated archers. Bannerlord's
>    end-battle sequencer immediately tries to move all agents to victory positions; locked agents busy-loop forever.
>    Fixed (2026-06-09): removed `LockUserPositions`/`LockUserFrames` entirely.
>
> 4. **Archers not shooting — `act_none` animation freeze** — `HowdahBowAnim = ActionIndexCache.Create("act_howdah_stand_bow")`
>    resolves to `act_none` when the tpac doesn't exist. The `OnTick` guard `!action.GetName().Contains("howdah")` is
>    always true for `act_none` → `SetActionChannel(0, act_none)` called every tick → action channel permanently
>    frozen → archers cannot perform ANY combat animations and cannot shoot. Fixed (2026-06-09): removed the
>    `SetActionChannel` block entirely. The engine's combat AI handles shooting animations without interference.
>
> 5. **Archers not responding to formation commands** — `OnUse` set `userAgent.Formation = null`, removing archers
>    from their formation entirely. Formation-level attack/fire commands never reached them. Fixed (2026-06-09):
>    removed the `Formation = null` call. Archers stay in their formation; `SetScriptedPosition` each tick overrides
>    movement targets (keeping them on the howdah) while attack orders still reach them through the formation.
>
> 6. **End-of-battle freeze (2nd root cause)** — `SetScriptedPosition` remained active on agents after the battle
>    ended. The end-battle sequencer issues movement orders that collide with the scripted position state → agents
>    cannot walk to exit positions → sequencer stalls. Additionally `TaomHowdahMachine.OnEndMission` nulled
>    `elephantAgent` and called `base.OnEndMission()` WITHOUT calling `ReleaseAllSeats()` first — so `ReleaseAgent()`
>    ran with a null elephant ref, couldn't call `TeleportToPosition`, and left scripted state active.
>    Fixed (2026-06-09): (a) `ReleaseAllSeats()` added to `OnEndMission()` before nulling refs; (b) `ReleaseAgent()`
>    now calls `agent.TeleportToPosition(elephantAgent?.Position ?? agent.Position)` before `ClearTargetZ()` —
>    snapping the agent to navmesh and clearing all elevated scripted position state.
>
> **ADOD_Beasts XML analysis** — studied all 3 ADOD_Beasts howdah variants (`adod_howdah_1_agent.xml`, `howdah_object.xml`,
> `adod_howdah_4_agents.xml`) 2026-06-09. Key findings vs our `taom_howdah_agent.xml`
> (**superseded 2026-09-18/19:** the prefab was rebuilt with rails and moved to the Armory as `taom_howdah_platform.xml`,
> and its seats always carried `TranslateUser="true"`; the lines below describe the June state, see #627):
> - Every ADOD_Beasts variant uses `TranslateUser="true"` on seats (base class positions agents via physics-level frame
>   translation each tick). Our prefab uses `TranslateUser="false"` with our custom `SetScriptedPosition`/`SetTargetZ`.
> - Every ADOD_Beasts variant includes 4 `_barrier_04x04m` child entities with `missile_only` body flags — physical walls
>   keeping archers inside the howdah basket. Our prefab has NO barrier entities.
> - ADOD_Beasts's 4-seat variant: `AutoWieldWeapons="true"` (we have `false`), all seats tagged `<tag name="pilot"/>`.
>
> See how ADOD_Beasts implements this: **[howdah-crew-mechanism.md](elephant/howdah-crew-mechanism.md).**
>
> **How War Sails carries crews, and the recommended path back to howdah archers (2026-09-18):**
> **[howdah-ship-research-2026-09-18.md](elephant/howdah-ship-research-2026-09-18.md).** Headline: none of the
> howdah's physics bodies is flagged `moveable`, which every vanilla moving platform uses; that one prefab edit is
> the first test of the slide mechanism.
>
> **Scope — this is a *standard* war elephant, NOT the giant mumakil / Oliphaunt.** A normal-scale ridden mount
> (one Harad crewman rides it). TAOM already represents the mumakil separately (the existing `mumak_rider` troop
> archetype + "Mumakil War Tower" framing in the Harad culture); this feature does not touch those.
>
> **⚠️ ADOD_Beasts is built for Bannerlord ~1.2.12, NOT 1.4.5.** So ADOD_Beasts is a *behavioral reference only* — its
> runtime DLL + its `action_sets.xml`/`monster_usage_sets.xml` (1.2.12 schema) must **not** be depended on at
> runtime. The C# was verified call-by-call against v1.4.5 (the one drift — `ActionIndexCache.Name` → `GetName()`
> — was caught by the compiler and fixed); the data is authored fresh for 1.4.5.

> **Troop Roles (2026-11-30).** The trample of a war beast troop (the Harad mumak and war elephant riders) grows with the beast's speed, up to +30% from 4.5 m/s, through `TroopRoleHooks.TrampleCharge`; outside a Fords of War match the tusk swing does not. Numbers and limits: [troop-roles.md](troop-roles.md) "Why the beast rows have these numbers".

## Slide root-cause isolation (2026-06-10 — DIAGNOSED; fix DEFERRED)

The elephant "slides" — the body translates across the battlefield while the legs don't run a walk/run cycle.
The action-code fix above removed a *constant* slide; a residual slide remained. We ran a one-disable-at-a-time
isolation ladder. **Each row is a deployed build the user tested in a live battle; cumulative unless noted.**

| Build | Cavalry reassign (1) | Trample anim (2) | Bone-tracking (3) | Crew spawn (4) | Result |
|-------|:---:|:---:|:---:|:---:|--------|
| A (7:05) | off | on | on | on | **slides** (right) |
| B (7:14) | off | off | off | on | **slides** (left) |
| rung 4 (7:29) | off | off | off | **off** | **NO slide** |
| control (7:45) | **on** | **on** | **on** | off | **slides** (back) |
| bone test (7:52) | on | on | **off** | off | **NO slide** ✓ |

**Two independent slide sources — both CONFIRMED (2026-06-10). Both must be off for no-slide:**
- **Source 1 — the crew.** B (crew on, 1/2/3 off) slides; rung 4 (crew off, 1/2/3 off) does not. So the 4
  force-spawned crew agents cause a slide on their own.
- **Source 2 — bone-tracking.** control (bone on, crew off) slides; bone-test (bone off, crew off) does not.
  CONFIRMED by the single-variable bone-test.
- **Cleared — cavalry reassignment + trample animation are INNOCENT.** Both were ON in the bone-test build, which
  did not slide. They stay enabled.

**Leading mechanism (unconfirmed): physics bodies placed inside the elephant's collision capsule each tick.**
- Bone-tracking `SetFrame`s the howdah's `bo_empire_keep_a_door_top` physics floor *at the spine bone* (inside the
  elephant body). The fixed-offset fallback places it at `elephant.Position + 3.2 Z` — *above* the capsule, no
  contact (rung 4 used fixed-offset and did NOT slide). So bone-tracking's floor likely overlaps the elephant and
  the solver shoves the dynamic elephant agent.
- The crew likely shove via the same mechanism — teleported each tick onto/near the elephant, their capsules
  overlap the (scaled) elephant capsule.
- **If confirmed, the fix is unified:** stop the howdah floor + crew from physically contacting the elephant
  (drop the howdah's `bo_` physics — archers are teleported, they don't need a physical floor — and/or disable
  crew-vs-mount collision, and/or raise the bone-tracked frame so the floor clears the capsule).

**Latent bug surfaced during the ladder (separate from the slide):** with bone-tracking off, the fixed-offset
fallback (`RepositionToFixedOffset`) placed the archers at the elephant's *legs*, not on its back. So the
build-time + bone-failure safety path is positioning wrong and needs fixing regardless. **Bone-tracking is the
visually-correct placement** (archers on top) and must be restored once the slide is solved.

**Process lesson (logged):** two premature conclusions were made and then refuted by the user's control tests —
first "it's the `as_elephant` data" (refuted by rung 4: crew off then no slide), then "the crew is the *sole* cause"
(refuted by the control build: crew off + 1/2/3 on then slides). Cumulative-disable ladders confirm *necessity* but
not *sufficiency*; isolate a single variable and run the complementary control before concluding a root cause.

**Decision (2026-06-10): fix DEFERRED.** Both slide sources are left **disabled** for now (project-owner call —
come back to it later). The two disabled code paths are marked `DEFERRED` in source with a pointer back here:

| Source | Disabled where | Re-enable when |
|--------|----------------|----------------|
| Crew spawn | `ElephantMissionBehavior.TryInstantiateHowdah`: `TrySpawnHowdahCrew(...)` call commented. **Re-enabled 2026-09-19 (#627)** for the howdah harness (all three howdahs since 2026-09-29), queued to `OnMissionTick`; `CrewSpawnEnabled` parks it | The crew stop overlapping the elephant's capsule (see the 2026-09-18 correction below). The rebuilt floor's underside clears it by 0.33 m; the first crew run measures the rest. |
| Bone-tracking | `TaomHowdahMachine.RepositionToElephant` — `TryRepositionToBone()` branch commented (fixed-offset only) | The floor-physics fix lands (drop the `bo_` floor's collision, or raise the bone frame so the floor clears the capsule). `TryRepositionToBone`/`ResolveBoneIndex` retained. |

**Planned fix (when resumed):** both sources are one mechanism — a physics body inside the elephant's collision
capsule. The likely unified fix: stop the howdah floor + crew from physically contacting the elephant. The
candidate API was `Agent.SetAgentExcludeStateForFaceGroupId`, **which is wrong (corrected 2026-09-18):** its one
base-game callers (`CastleGate.SetGateNavMeshStateForEnemies` in TaleWorlds.MountAndBlade, which keeps attacking
AI from pathing through a gate, and twelve SandBox call sites) all pass a navmesh face id, so it excludes an agent
from navmesh faces, not from another agent's capsule (the callers read on the installed 1.5.3; the native body is
not visible). No managed API excludes one agent's capsule from another's. The crew
must instead stand clear of the elephant's capsule (whose top is now 2.7 m, under the 3.2 m howdah floor), plus
dropping or clearing the `bo_` floor's collision for the howdah.
Cavalry-reassignment + trample stay enabled (confirmed innocent). (The TEMP `harad_militia` Horse-slot test entry
this paragraph once warned about is gone: `harad_elephant_rider` replaced it on 2026-06-10.)

## Implementation — C# built + wired (2026-06-05)

The trample + mount-lock are **done, wired, and green** (build + tests). The mount-lock (`ADODAgentStatCalculateModel`)
and the structural attack mechanic from `ADODBeastsElephantAgentComponent.OnTickAsAI` are a behavioral port, re-implemented
in TAOM-clean architecture on the v1.4.5 API — but the attack **cadence** (deterministic cooldowns, 2026-06-10) and the
per-kind randomized **damage** (trample 50-100 / tusk 50-75, 2026-06-15) are TAOM's deliberate rebalance, NOT ADOD_Beasts's
per-tick random roll / fixed ~20 damage.

| File | Role |
|------|------|
| [`Main/Features/Elephant/ElephantConfig.cs`](../../Main/Features/Elephant/ElephantConfig.cs) | Constants: `ElephantMonsterId="taom_war_elephant"`, `MountDifficulty=999`, attack gates (`TrampleTriggerRange=3f * AuthoredScale` proximity gate restored from ADOD_Beasts, `TrampleFacingDot=0.25`, `TrampleCooldownSeconds=10` / `SideAttackCooldownSeconds=4`, `TrampleRadius=4f * AuthoredScale` damage radius; `AuthoredScale` is 1.3, the Horse item's `body_length` / 100, so the gate is 3.9 m and the radius 5.2 m) + per-kind damage bands (`TrampleMin/MaxDamage=50/100`, `TuskMin/MaxDamage=50/75`, `BlockedDamageMultiplier=0.25`) + the attack clip-name constants (`TrampleActionName` / `SideAttackLeft/RightActionName`). `TrampleTriggerRange` was the missing ADOD_Beasts gate: without it the elephant swung into empty air and killed the locomotion channel. |
| [`Main/Features/Elephant/IElephantAttackService.cs`](../../Main/Features/Elephant/IElephantAttackService.cs) + [`ElephantAttackService.cs`](../../Main/Features/Elephant/ElephantAttackService.cs) | **Pure** logic (no TaleWorlds deps). Since the 2026-07-01 ElephantLike unification (#305), `ElephantAttackService` is a thin binding of the shared [`ElephantLikeAttackService`](../../Main/Features/ElephantLike/ElephantLikeAttackService.cs) (ctor passes the `ElephantConfig` constants) behind the marker interface `IElephantAttackService : IElephantLikeAttackService`: `IsCreatureMonster`, `ShouldEngage(facingDot, alreadyAttacking)` (facing gate; the BT scan passes -1 when no enemy in range), `IsOffCooldown(lastFired, now, seconds)` (inclusive ≥; future stamps read as ON cooldown), `ComputeInflictedDamage(kind, blocking, roll)` = `round((min + roll·(max−min)) · (blocking?0.25:1))` with the band chosen by `ElephantLikeAttackKind` (Trample 50-100, SideAttack/tusk 50-75; roll is a [0,1] `MBRandom.RandomFloat` supplied per victim by the BT, clamped + NaN-guarded). Unit-tested. |
| [`Main/Features/Elephant/ElephantMissionBehavior.cs`](../../Main/Features/Elephant/ElephantMissionBehavior.cs) | Boundary `MissionLogic`: registers `"ElephantTree"` + attaches a per-agent `BehaviorTreeAgentComponent` to every elephant (first-tick scan + `OnAgentBuild` late-spawn + dead-agent pruning — the warg's exact wiring). `Initialize` logs an error if any attack action resolved to `act_none` (Armory-drift guard). Also instantiates the howdah when the mahout builds. **As of 2026-06-10 the attacks are BT-driven** — the old inline `TryAiTrample` loop was removed (see "Behavior tree" below). |
| [`Main/Features/Elephant/ElephantBehaviorTree.cs`](../../Main/Features/Elephant/ElephantBehaviorTree.cs) + the SHARED [`Main/Features/ElephantLike/BehaviorTreeElements/`](../../Main/Features/ElephantLike/BehaviorTreeElements/) | Per-agent behavior tree (warg pattern), built from the shared elephant-like nodes since 2026-07-01 (#305): `ElephantLikeEngageDecorator` (facing+range gate → `ShouldEngage`; writes `TargetBearing`), `ElephantLikeAttackOffCooldownDecorator` ×2 (→ `IsOffCooldown`), `ElephantLikeAttackTaskBase` → `ElephantLikeTrampleTask`/`ElephantLikeSideAttackTask` (→ `ComputeInflictedDamage`) — all parameterized by [`ElephantCombat.Profile`](../../Main/Features/Elephant/ElephantCombat.cs) (an `ElephantLikeCombatProfile`: ranges + eager-resolved `ActionIndexCache`s + Index-compare gate + lazy service resolver). Reuses the shared `HasRiderDecorator`/`HasNoRiderDecorator`; the `IsAiControlledDecorator` level went in #643, so any rider's elephant attacks, and each blow is the rider's. |
| [`…/CareerSystem/Models/TaomAgentStatCalculateModel.cs`](../../Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs) | EDITED — the shared `AgentStatCalculateModel` slot now also carries the **mount-lock**: `CanAgentRideMount`→false for the elephant + `MountDifficulty=999` (both via the injected `IElephantAttackService`, applied with ternaries per gamemodels.md rule 4). |
| `ElephantIoC.cs`, `IoC.cs`, `SubModule.cs` | Service registered (Singleton); `ElephantMissionBehavior` added to the mission list; the stat-model ctor takes the elephant service. (No new registration for the BT — it attaches inside the mission behavior; nodes lazy-resolve the service via `ElephantCombat.Profile.ResolveService`.) |
| [`Main/Features/Elephant/TaomHowdahMachine.cs`](../../Main/Features/Elephant/TaomHowdahMachine.cs) + [`TaomHowdahStandingPoint.cs`](../../Main/Features/Elephant/TaomHowdahStandingPoint.cs) | The howdah platform's machine (re-frames the prefab onto the elephant every tick: once the mission is live, its root keeps a fixed distance above the live spine; before that, or on a bad read, it sits at a fixed offset above the feet; the full spine-bone frame stays off) and its seats. Both carry a `[Howdah#n]` log tag. |
| [`Main/Features/Elephant/HowdahCrewSpawner.cs`](../../Main/Features/Elephant/HowdahCrewSpawner.cs) + [`HowdahCrewAgentOrigin.cs`](../../Main/Features/Elephant/HowdahCrewAgentOrigin.cs) + [`HowdahHarness.cs`](../../Main/Features/Elephant/HowdahHarness.cs) | The howdah crew (#627): the spawner queues a crew from `OnAgentBuild` and spawns it from `OnMissionTick` onto the crew frames (the mahout's banner and colours, no horses, weapons wielded); each archer's origin books no casualty or XP against the mahout and reports the mahout's scoreboard party; `HowdahHarness` decides which harness gets the platform, and with it the crew (the three howdahs in `ElephantConfig.HowdahHarnessStringIds` since 2026-09-29). `CrewSpawnEnabled` parks the crew. |
| [`Main/Features/Elephant/HowdahDiagnosticsReporter.cs`](../../Main/Features/Elephant/HowdahDiagnosticsReporter.cs) + `HowdahDiagnostics.cs`, `HowdahSampleClock.cs`, `HowdahRunStats.cs`, `HowdahDiagnosticsSettingsProvider.cs` | The howdah diagnostics log (#627): the reporter reads the engine on sample frames; the rest is pure and unit-tested. Gated by MCM `EnableHowdahDiagnostics`. See "Reading the howdah log". |
| `LOTRLOME_Armory/Prefabs/taom_howdah_platform.xml` (snapshot: [`docs/reference/lotrlome-armory-snapshot/Prefabs/taom_howdah_platform.xml`](../../docs/reference/lotrlome-armory-snapshot/Prefabs/taom_howdah_platform.xml)) | The howdah platform prefab: one floor body (moveable and barrier), no rails, two crew frames. |
| [`TAOM.Tests/Features/Elephant/HowdahPrefabTests.cs`](../../TAOM.Tests/Features/Elephant/HowdahPrefabTests.cs) + `HowdahDiagnosticsTests.cs`, `HowdahSampleClockTests.cs`, `HowdahRunStatsTests.cs`, `HowdahDiagnosticsSettingsProviderTests.cs`, `HowdahCrewAgentOriginTests.cs`, `HowdahHarnessTests.cs`, `HowdahHarnessItemTests.cs` | The prefab's structure, name and location, live-copy parity; the diagnostics arithmetic; the cached toggle read. |
| [`TAOM.Tests/Features/Elephant/ElephantAttackServiceTests.cs`](../../TAOM.Tests/Features/Elephant/ElephantAttackServiceTests.cs) | 24 tests (IsCreatureMonster ×3, ShouldEngage ×5 incl. the no-enemy −1 sentinel, IsOffCooldown ×6 incl. exact-boundary + future-stamp clock skew, ComputeInflictedDamage ×10 — both kinds × min/max/midpoint/blocking boundaries + NaN/out-of-range roll clamps). The BT calls these same pure methods, so they remain the attack decision's regression guard. |

**1.4.5 adaptations vs ADOD_Beasts's 1.2.12 decompile:** `ActionIndexCache.GetName()` (not `.Name`); the 2-arg
`SetActionChannel(0, anim)` (ADOD_Beasts's long arg list is exactly the engine defaults); `CustomAttacksUtils.TakeDamage`
(TAOM's clean damage primitive, with a `knockDown` flag that maps to ADOD_Beasts's knockdown BlowFlag) instead of a raw
`Blow`/`RegisterBlow`. Behaviorally identical; no native code (ADOD_Beasts's `NativeHook.dll` is dead anyway).

**Action code correction (2026-06-10):** the attack codes shipped as `act_war_elephant_attack_1..3` and were
claimed to degrade gracefully to `act_none`. This was **wrong** — `act_none` on channel 0 does NOT skip the
animation; it kills the **full-body locomotion channel**, so the elephant body freezes while the engine keeps
translating it (the "sliding" bug). The correct codes are **`act_elephant_attack_1/2/3`** — verified registered
in `LOTRLOME_Armory/ModuleData/action_types.xml` lines 99–102 and bound to real clips in `action_sets_elephant.xml`
lines 89–100. These resolve to valid animated attacks and do not interfere with the walk/run channel. The clip
caches now live in `ElephantCombat.Profile` (eager-resolved once, shared by the tasks + the engage gate; was `ElephantAttackActions` before the 2026-07-01 unification), and
`ElephantMissionBehavior.Initialize` logs an error if any resolve to `act_none` — so a future Armory rename is
detected at mission start instead of silently re-introducing the slide (2026-06-10 review finding).

### Behavior tree (AI attacks) — 2026-06-10

The AI attacks run as a per-agent **behavior tree**, mirroring the warg (`WargMissionBehavior` + `WargBehaviorTree`)
— the foundation of the "rich AI-driven creatures" direction. Phase 1 landed as a behavior-preserving port of the
inline trample; **phase 1.5 (same day) replaced the stochastic model with the project owner's cooldown workflow**:

> enemy in range → **trample** if off cooldown (10s, priority) → else **left/right tusk swing** picked by the
> enemy's bearing, if off cooldown (4s) → else idle — the engine's regular mount AI (rider cavalry AI + native
> charge) always continues underneath; the BT only layers attacks on top.

This is a deliberate behavior CHANGE from ADOD_Beasts, verified by decompiling the live `ADOD_Beasts.dll`: ADOD_Beasts picks
randomly among `attack_1..3` at 0.001/tick with no left/right awareness, no cooldowns, and never uses `attack_4`
(which IS bound to a real clip — `action_types.xml` 99–102, `action_sets.xml` 59684–59687).

### Reverted to spear + Cavalry charge — 2026-06-29

The 2026-06-15 bow-rider experiment below was **reversed** (project-owner decision): as a `HorseArcher` the formation
skirmished at range so the elephant never closed to trample. Both the elephant **and** the Mûmakil rider are now
`default_group="Cavalry"` armed with a spear (`eastern_spear_4_t4`) + `aserai_sword_3_t3`, with the bow + both
`bodkin_arrows_b` quivers removed — so the formation **charges** and the auto-trample/tusk BT actually fires. The
per-kind damage bands (next section) are unchanged. See [mumakil.md](mumakil.md).

### Bow rider + lethal damage rebalance — 2026-06-15 (SUPERSEDED by the 2026-06-29 charge revert above)

In-game feedback (elephant confirmed working in battle): the rider was useless and the attacks too weak. Two changes:

- **Rider loadout** (`troops/troops_harad.xml`, `harad_elephant_rider`): the primary spear (`eastern_spear_4_t4`)
  couldn't reach ground targets from the elephant's back, so the `HorseArcher`-grouped rider melee-swung into air.
  The spear is replaced with a **second `bodkin_arrows_b` quiver** (Item0); the rider already carried
  `steppe_heavy_bow` (Item2) + arrows (Item3) + `aserai_sword_3_t3` (Item1, kept as melee backup). With no
  polearm the AI defaults to the bow and now shoots infantry; the two quivers give sustained fire.
- **Per-kind randomized damage:** the shared fixed `round(10·mult)·2 = 20` became distinct per-hit bands rolled per
  victim — **trample 50-100, tusk 50-75** (shield block still scales to ×0.25). The `× 2` doubling artifact is gone
  (damage is expressed directly); `ComputeInflictedDamage` now takes the `ElephantAttackKind` + a [0,1] roll. The two
  attack tasks supply their kind via a new `AttackKind` abstract; the BT passes `MBRandom.RandomFloat` per victim.

**Architecture (warg-consistent).** The BT elements are *boundary code* — they hold the raw `Agent` on the blackboard
and touch `Mission`/`Agent` directly, delegating only the **pure decisions** to the unit-tested
`ElephantAttackService` (`ShouldEngage` facing/anim gate + `IsOffCooldown` + `ComputeInflictedDamage`; 24 tests).
No adapter expansion, no new service. `ElephantMissionBehavior` registers `"ElephantTree"` and attaches a
`BehaviorTreeAgentComponent` per elephant (first-tick scan + `OnAgentBuild` late-spawn + dead-agent pruning); the
engine's `Agent.Tick` auto-ticks each tree.

**Tree shape** ([ElephantBehaviorTree.cs](../../Main/Features/Elephant/ElephantBehaviorTree.cs)):

```
main (Selector)
├─ has rider           [HasRiderDecorator]        ← reused base; ANY rider, the player included (#643)
│  ├─ enemy in range [EnemyInTrampleRangeDecorator]  ← facing+3m gate; writes TargetBearing; blocks mid-anim
│  │  ├─ trample      [AttackOffCooldown(Trample, 10s)]    → ElephantTrampleTask (attack_1) → Sleep(300ms)
│  │  ├─ side attack  [AttackOffCooldown(SideAttack, 4s)]  → ElephantSideAttackTask (attack_2 L / attack_3 R) → Sleep(300ms)
│  │  └─ (both on cooldown → falls through to idle = regular AI continues)
│  └─ SleepTask(200ms)        ← idle; bounds the native scan cadence (~5/s)
└─ no rider            [HasNoRiderDecorator]       ← reused base
   └─ SleepTask(4s)

Until #643 (2026-09-23) an `IsAiControlledDecorator` level sat under "has rider", and a player-ridden elephant fell
through to a one-second sleep. The node names above are the 2026-06-10 ones; since #305 they are the shared
`ElephantLike*` nodes in the Key files table.
```

| BT element | Role | Pure logic it calls |
|------------|------|---------------------|
| `EnemyInTrampleRangeDecorator` | Engage gate: cheap already-attacking exit, then one radial scan for the best-facing live enemy within `TrampleTriggerRange`; writes the enemy's signed bearing to the blackboard. | `ShouldEngage` |
| `AttackOffCooldownDecorator` | One class, two instances — gates the trample (10s) and side-attack (4s) branches off the blackboard stamps. | `IsOffCooldown` |
| `ElephantAttackTaskBase` → `ElephantTrampleTask` / `ElephantSideAttackTask` | Shared template: play clip on channel 0, stamp cooldown, radial knockdown to all enemies in `TrampleRadius` (or to ONE, the enemy faced most squarely, when the profile sets `singleTarget`; the war ram does since 2026-09-18, the elephant and mumakil do not). Damage bypasses armor (`CustomAttacksUtils.TakeDamage`); since #643 the blow is the rider's, the creature's only once the rider has gone. Side task picks left/right by bearing sign (positive = LEFT, Z-up right-handed cross product). | `ComputeInflictedDamage` |
| `IBTElephantBlackboard` | Cooldown stamps + `TargetBearing`, reflection-copied onto every node by the tree builder. | — |

**Clip-role mapping — VERIFIED numerically (2026-06-10, Blender trajectory analysis).** Nothing in the XML or
ADOD_Beasts's code identifies the clips (numbers everywhere, and ADOD_Beasts picked randomly), so the roles were measured: the
staged source FBX (`elephant_anims_all_left.fbx`, frame ranges from the pack0.tpac parse) was imported into a live
Blender session (temp datablocks, cleaned to baseline) and the `Head_08` bone's signed lateral excursion sampled
per clip window. Result — **`attack_1`** winds up right then strikes sweeping **toward the LEFT** (left-target
swing); **`attack_2`** is its mirror (right-target swing); **`attack_3` and `attack_4`** are near-identical full
**double-sweep thrashes** (right→left→right, 60 frames) — the natural trample visual for radial damage. Mapped in
`ElephantConfig`: trample = `attack_3` (alternating randomly with `attack_4` for variety — a clip ADOD_Beasts never
played), left swing = `attack_1`, right swing = `attack_2`. The stand-window control measured ~zero motion,
confirming the frame ranges. Final eyeball check in one battle is still welcome, but the mapping is no longer a guess.

**Phase 2 (future, not built):** a `player controlled` branch under "has rider" (ADOD_Beasts's Space/Input-57 trample), and
optional enrage/charge state (warg-style rage). Those add blackboard fields + branches without touching this baseline.

**Tested-via-game:** BT elements + wiring are not unit-tested (consistent with all warg BT elements + Harmony patches,
ADR-008); the pure decisions they call are covered by `ElephantAttackServiceTests` (24/24 green).

**Reviewed three ways, all clean (2026-06-10, all BEFORE commit):** a custom 13-agent adversarial workflow (below),
then the stock `/deep-review` (5 agents — Standards / 32-of-32 v1.4.5 APIs / 16-of-16 tests / 8-of-8 data-flow traces,
verdict READY) and `/review-codex` (gpt-5.5 xhigh — VERDICT CLEAN, 0 findings), which **agreed with the deep-review
on all 8 Known Suspects**. Codex independently decompiled `Vec2.LeftVec()` (handedness) and verified
`BTBlackboardValue<T>` is a class (cooldowns engage). Full record: REVIEW-LOG.md Review 52.

**Review notes (2026-06-10 adversarial workflow, 13 agents, 10 confirmed findings — 4 fixed, 5 recorded, 1 was the
stale table above).** Accepted-behavior observations, recorded so they aren't re-derived:
- **Side swings deal the full 360° radial damage** (same disc as the trample, only the clip + cooldown differ) —
  spec asked for animations + cooldowns; a bearing-cone victim filter is an "improve" item.
- **Left/right pick is near-arbitrary in crowds** (the max-facing-dot enemy is the most front-on one, bearing ≈ 0) —
  visually fine for a dead-ahead target. Flank/rear enemies (dot ≤ 0.25) never trigger ANY attack (ADOD_Beasts's gate);
  if flank coverage is ever wanted, pick the max-|bearing| in-cone enemy or relax the gate for side attacks only.
- **Bearing convention verified against the engine:** `Vec2.LeftVec()` = (-y, x) in the v1.4.5 decompile —
  positive cross-z = LEFT is TaleWorlds' own convention.
- **Effective trample period is ~10.7–12s, not a crisp 10s** — a side swing started just before the trample comes
  off cooldown blocks it for one clip length (the priority ordering is honored at every evaluation instant).
- **Cooldowns and sleeps run on mission time** (`TreeClock.Now`, which reads `Mission.CurrentTime`): they stop in a pause and follow slow motion and
  fast forward, as the blows do. The cooldown stamps are `float?` mission seconds. Before 2026-12-03 they read `DateTime.UtcNow`.
- `base(10)` is NOT a 10ms eval throttle (int division truncates <1000 to 0 → tree runs every component tick, warg
  same); the `SleepTask` leaves are the only real pacing knobs.
- `ElephantMissionBehavior` is 253 lines vs ADR-002's <150 guidance — ~65 lines are the deliberately-disabled
  `TrySpawnHowdahCrew` (deferred slide fix); extract a howdah-installer boundary class when the crew fix lands.

### Action-sets deployment crash history (2026-06-08)

Two crashes were encountered when deploying the elephant action-set self-contained inside LOTRLOME_Armory
(without ADOD_Beasts). Both trace to the same architecture finding about how Bannerlord loads animation data.

#### Core finding: `action_sets` is a native-only data type

- `GetMergedXmlForNative` iterates `XmlResource.MbprojXmls` — populated from `project.mbproj` `<file>` entries only.
- `GetMergedXmlForManaged` iterates `XmlResource.XmlInformationList` — populated from `SubModule.xml` `<XmlNode>` entries only.
- These are **completely separate pipelines** with no overlap.
- `action_sets` is **native-only**: processed exclusively through `project.mbproj → GetMergedXmlForNative → C++ animation engine`.
- `SubModule.xml` `<XmlName id="action_sets" ...>` entries are **meaningless** — vanilla `Native/SubModule.xml` has **zero** action_sets entries. Any LOTRLOME action_sets XmlNode in SubModule.xml was never doing anything.
- The correct pattern (confirmed by the spider precedent): merge all action_sets for a module into its **single** `soln_action_sets` file registered in `project.mbproj`.

#### Crash #3 — `KeyNotFoundException` at startup (`MBObjectManager.MergeElements`)

**Symptom:** Game crashed ~17.6s into startup (`System.Collections.Generic.KeyNotFoundException` in `MBObjectManager.MergeElements` during `Module.CreateProcessedActionSetsXMLForNative`).

**Root cause:** Adding `action_sets_elephant.xml` as a **second** `soln_action_sets` entry in `project.mbproj` caused `MergeTwoXmls` to be called with `element1` = the fully-accumulated action_sets from ALL previous modules (Native + SandBox + Alliance.Wargs + LOTRLOME's main 60K-line `action_sets.xml`). `MergeElements` builds a dictionary from `element1`'s children keyed on `elementSchema[GetFullXPathOfElement(element3)]` — if any child in the accumulated `element1` has an XPath not present in the action_sets XSD schema → `KeyNotFoundException`.

**Fix:** Remove the second `soln_action_sets` entry. Merge the elephant action_sets block into LOTRLOME's existing single `action_sets.xml` (no second `MergeElements` call).

#### Crash #4 — `AccessViolationException` in `Skeleton.TickAnimations` (thumbnail render)

**Symptom:** Game loaded but crashed when the party/character screen tried to render a portrait thumbnail for a troop with the elephant in its Horse slot — `System.AccessViolationException` in `Skeleton.TickAnimations`, called from `CharacterSpawner.SpawnMount`.

**Root cause:** After removing the second `soln_action_sets` entry (Crash #3 fix), the elephant action_sets were no longer registered in the **native animation engine** at all (they'd been dropped entirely, not yet merged into the main file). When the thumbnail system created an elephant skeleton and called `Skeleton.TickAnimations`, no animations were registered for `elephant_skeleton` → AV in native code.

**Fix:** Merge the three elephant action_set definitions (`as_elephant`, `as_elephant_town_and_village`, `as_elephant_map`) into LOTRLOME's main `action_sets.xml` (registered as the single `soln_action_sets` entry in `project.mbproj`). The native engine then registers `as_elephant` on load → `TickAnimations` finds a valid animation state → no AV.

**Resolution (2026-06-08):** Both crashes fixed. Elephant thumbnail renders correctly; elephants spawn and fight in battle (confirmed by screenshot). The standalone `ModuleData/Animations/action_sets_elephant.xml` still exists as a reference copy but is not registered anywhere — the live entries are the appended block at the bottom of `action_sets.xml`.

### Remaining seams (need the Modding Kit / Blender / you)

1. **Monster + Item data**: **reference copies authored**: [`elephant/lotr_monster_elephant.xml`](elephant/lotr_monster_elephant.xml)
   (the live `LOTRLOME_Armory/ModuleData/Monsters/LOTR/lotr_monster_elephant.xml` differs from it in two attributes: the live file has `action_set="as_elephant"` and `monster_usage="elephant"`, the copy `as_war_elephant` and `war_elephant`, which need the TAOM-owned action set and usage first) and
   [`elephant/horse_item_taom_war_elephant.xml`](elephant/horse_item_taom_war_elephant.xml) (paste the `<Item>` into
   `LOTRAOM_horses.xml`). Both validated well-formed; the Monster id stays `taom_war_elephant` to match `ElephantConfig`.
   (Corrected one ADOD_Beasts 1.2.12-ism on the way: `bones_to_modify_on_sloping_ground_0` was `Spine2` — a bone our rig
   doesn't have — fixed to ` Spine_04`.)
2. **1.4.5 action-set + clips** — author `as_war_elephant` against the **vanilla 1.4.5** quadruped-mount schema
   (NOT ADOD_Beasts's 1.2.12 `as_elephant`), binding TAOM-compiled clips. This is the gating dependency for animation.
3. **Animations** — **idle + walk authored** (2026-06-06, in Blender via MCP — see below); remaining clips
   (run/turn/rear/death + the 3 attack clips) + the Modding-Kit compile of all clips are the next step.
4. **Harad rider troop + recruitment**, and an in-game smoke test.

### Authored animations — first pass (2026-06-06, Blender via MCP)

Authored two in-place, looping elephant clips directly on our `elephant_skeleton` rig via the Blender MCP
(procedural keyframing, no Cascadeur/visual-iteration loop — these are a **rough first pass to refine**, NOT
production-grade; validated via side-view renders that the rig deforms correctly + the gait alternates):

| Clip | Frames | Motion |
|------|--------|--------|
| `an_war_elephant_idle` | 1–49 (loop) | breathing (spine pitch) + head sway + a phase-offset wave down the 29-segment trunk + ear flick + tail sway; legs static |
| `an_war_elephant_walk` | 1–25 (loop) | 4-leg lateral-sequence gait (LH→LF→RH→RF, ±11° hip swing + slight knee lift) + subtle body bob + trunk/tail sway; **zero root translation** (engine supplies forward travel — `feedback_movement_anims_in_place_engine_driven`) |

- **Exported** (Modding-Kit-ready, verified: 1 Null + 60 LimbNodes + animation take, 0 meshes):
  `E:\LOTRAOMAssets\Elephant\clips\an_war_elephant_idle.fbx` + `an_war_elephant_walk.fbx`. Recipe:
  `object_types={ARMATURE}`, **`primary_bone_axis='Y'`** (lesson L13), `add_leaf_bones=False`,
  `bake_anim_use_nla_strips=True` (bare take names, lesson L11) — same axis as the body FBX so they bind.
- **Workspace saved** for refinement: `E:\LOTRAOMAssets\Elephant\elephant_anim_workspace.blend` (the 2 actions live on the rig).
- **Bone-axis reference for further authoring** (from the rig diff): forward=+Y, up=+Z; **local-Z rotation = fore/aft
  pitch** (leg swing, head nod, trunk/tail fore-aft) for nearly every bone (their local-Z ≈ world +X);
  **local-X = lateral sway**. +local-Z swings a leg forward. Legs: front = ` R/L UpperArm`→`Forearm`→`Hand`;
  back = ` R/L Thigh`→`Calf`→`Foot` (point −Z). The 29-seg trunk = ` Queue de cheval *`, the 7-seg tail = ` Tail*`.
- **Next:** author run/turn/rear/death + the 3 `act_war_elephant_attack_*` clips the same way (or refine these in
  Cascadeur), import all into the Modding Kit → `*_anm.tpac`, and bind them in the 1.4.5 `as_war_elephant` action-set.

### Animation refinement — full TAOM-owned locomotion set (2026-06-12, Blender-MCP)

Workflow + theory: [creature-animation-blender-mcp-workflow.md](../ai-includes/creature-animation-blender-mcp-workflow.md).
Dedicated `elephant_rider_*` clips are located but not yet improved — to be assessed via the composite
method (master §4).

Superseding the 2026-06-06 rough first pass: extracted ADOD_Beasts's source gaits
(`elephant_anims_all_*.fbx`; per-clip frame ranges parsed from the compiled `_anm.tpac`
Source1/Source2 fields by `_refine_tools/tpac_clipinfo.py` — walk 680-740, canter/gallop 750-780,
turns 680-740 in the `_turn_*` FBX) onto our `elephant_skeleton` rig and corrected toward natural
elephant biomechanics, measured with a foot-trajectory analyzer (`_refine_tools/harness.py`).

- **walk** (`an_war_elephant_walk`, 61f): ADOD_Beasts's was a 2-beat **pace** (ipsilateral legs swing
  together — a waddle); re-phased the front legs +¼ cycle → **4-beat lateral sequence** BL→FL→BR→FR.
  Front-foot over-lift (1.02 vs back 0.26 — "circus march") **height-weight-damped to 0.48** (blend
  toward the planted-frame pose, weighted by foot height, so planted frames stay grounded). In-place
  (root net Y ≈ 0).
- **run** (`an_war_elephant_run`, 38f): ADOD_Beasts's "canter" was a diagonal **trot** (FL+BR then FR+BL —
  no elephant can, it implies an aerial phase); rebuilt as a **fast amble** (time-compressed refined
  walk → lateral sequence, no suspension).
- **trot / walk_backwards / turn_left / turn_right / idle** authored to complete the set.

7 Kit-ready FBX at `E:\LOTRAOMAssets\Elephant\clips_refine_20260612\` (armature
`elephant_skeleton_notused`, 60 bones, no mesh, Bannerlord axes, baked, take-named; round-trip
verified on Blender **5.1.2** — slotted-action API, `Action.fcurves` replaced by
layers/slots/channelbags). Work scene `elephant_refine_WORK_20260612.blend`; tooling + before/after
renders (`CMP_walk_src_vs_refined.png`) in sibling dirs; pristine backups in `_backups\`. This paragraph
said the set was never Kit-compiled. That was wrong by 2026-06-13 16:24: the live masters of that date are this
set, frame for frame (walk 61, trot 48, and the 38-frame run as both canter and gallop), read back on 2026-11-18.
Compile steps + the **mandatory
`quad_movement` clip-usage tagging per clip** (else AV at `Skeleton.TickAnimations`):
`clips_refine_20260612\README_HANDOFF.md`. Faithful ADOD_Beasts baselines kept (`*_SRC` actions) to A/B
in-game. Memory: `project-elephant-animation-refine-inflight`.

### Idle ear-fan (2026-06-13, Blender-MCP)

Baseline-analyzed all 7 refined clips with `analyze_gait`; the gaits were sound (lateral
sequence, in-place, secondary trunk/ear/tail motion present), but the **idle's ears were frozen**
(0.5° local rotation — a statue) while a standing elephant constantly fans its ears. Authored a
natural ear-fan: raised-cosine out-and-back about each ear bone's **local X** (the diagonal ear
rig fans the tip out+up / in+down on local X — the best horiz/vert tip ratio of the three axes,
measured; driver 14°, distal segment lags 4f at +6° floppy follow-through). ~19 cm ear-tip travel
per loop, clean cyclic seam (`loop_seam_rot_deg` 25.5 → 26.4), still in-place. The reusable
`add_ear_flap()` was added to `_refine_tools/harness.py` (now in the canonical repo copy,
`tools/blender/harness.py`, since 2026-09-29; the `_refine_tools` files forward there). Idle re-exported to
`clips_refine_20260613\an_war_elephant_idle.fbx`. Handoff +`quad_movement` reminder:
`clips_refine_20260613\README_HANDOFF.md`.

Same session, **canter + gallop rebuilt**: the deployed `as_elephant` binds the raw ADOD
`elephant_canter` / `elephant_gallop` for paces 4–5, and those are diagonal trots with an implied
aerial phase (impossible for a 5-ton elephant). Replaced with `an_war_elephant_canter` (43f) +
`an_war_elephant_gallop` (33f), time-compressed (`timescale_action`) from the verified refined
walk so they inherit the correct 4-beat lateral sequence, damped lift, in-place root, secondary
motion, and clean loop — faster ambles, the elephant's true top gait. Exported to
`clips_refine_20260613\`; bind canter→pace4, gallop→pace5 at the `as_war_elephant` rename. (trot +
strafe reuse the walk in the deployed set — no separate clips needed.) **Open lifts** (not done):
`turn_left`/`turn_right` are identical duplicates with no turn character; rear-foot stance slip on
the gaits; rider clip authoring (in progress separately).

> **Blender-session note (2026-06-13):** two Blender instances were open during this work; the
> Kit-ready **FBX in `clips_refine_20260613\` are the canonical deliverables** (instance-
> independent). The `.blend` got Save-As'd to `troll_anim_WORK_20260613.blend` (16.6 MB, full
> elephant scene + an in-progress rider composite) — naming is muddled but no data was lost.

### Locomotion rebuilt from a real elephant walk (2026-11-18, #1474)

**What was wrong.** The June set was one walk cycle at three lengths, and its clips carried hand-typed travel
per loop. At full weight the engine moves the body LoopDisplacement metres in one loop of the clip ("What the
engine does with a clip record" below), so a clip that claims more ground than its feet cover slides. Read from
the installed files with `tools/check_gait_stride.py`:

| Clip | Claims | Feet covered before | Worst slip a stance before | After |
|---|---|---|---|---|
| `elephant_walk` | 2.0 m | 1.58 m | 0.44 m | 1.99 m, 0.05 m |
| `elephant_trot` | 3.0 m | 1.69 m | 0.69 m | 2.99 m, 0.03 m |
| `elephant_canter` | 3.6 m | 1.56 m | 0.95 m | 3.58 m, 0.03 m |
| `elephant_gallop` | 3.0 m | 1.56 m | 0.72 m | 2.99 m, 0.07 m |
| `elephant_walk_backwards` | 2.0 m | 1.62 m | 0.44 m | 1.99 m, 0.06 m |
| `elephant_turn_left`, `_right` | 1.5 m | 1.75 m | 0.28 m | 1.49 m, 0.04 m |

The old front feet were planted for 18% to 20% of the loop and sat 5 to 6 cm under the ground plane.

**The source.** A licensed film-quality African elephant pack (four Blender 2.91 scenes: walk, walk and look,
stop, play; a 552-bone rig). Mike confirmed on 2026-11-18 that bone keys retargeted onto our own rig may ship; no
mesh, rig or texture of the pack is used or stored in the repo. Its walk: 1.19 m/s, one cycle in 78 frames,
3.09 m a cycle at a 2.70 m hip, footfall order rear-left, front-left, rear-right, front-right, planted feet
within 2 cm.

**The method** (`tools/elephant_gait_retarget.py`, pure Python; its header has the full account):

- The sole is the driven point. It follows the pack's foot pad, which stands still through the stance; the wrist
  or ankle is placed from it and a 2-bone solve places elbow and knee. Driving the wrist let the foot's roll move
  the sole.
- The pelvis follows the pack's hip joints; the chest follows the midpoint of its shoulder joints. A real
  elephant's shoulder slides about 0.4 m along the ribcage in a stride and our clavicle is 0.53 m of fixed bone,
  so the pack's full stride (2.87 m on our rig) needs bent legs. Each clip takes a shorter step instead.
- A faster gait keeps the footfall order and shortens the stance share of the cycle (an elephant has no aerial
  phase). The stance stays linear in time; the swing eases in and out of the stance rate. A shortened stance
  needs a lower body or the rear legs cannot reach: trot and gallop ride 3 cm lower than the walk, the canter 5.
- Neck and head keep our own carriage and take the pack's motion about its mean; trunk, ears and tail swing
  about our rest shape; the ears at 55% (the pack fans its ears to the vertical in every stride).

**What the first attempt got wrong (2026-11-18, corrected 2026-11-19).** `tools/elephant_write_masters.py`
replaced the keyframe segment of the seven Kit-compiled gait masters in place, the stride gate passed on those
files, and two Fords matches ran with no fault. None of that showed the new motion in the game. The client plays
a clip from its RuntimeDataCache entry, which holds the keys the Kit cooked from the master (15 KB for the
61-frame walk, 11 KB for the 38-frame canter, 41 KB for the 270-frame `elephant_stand_1`), and the seven entries
still carry their June dates. The "After" column above is true of the master files only. The gate now reads
the entry's date too and fails a bound clip whose entry is older than its master. The seven rewritten
`elephant_*` masters stay (their `.bak-pre1474` twins are in the backup folder named under "Still open"); if a
Kit start cooks their clips again, the result
passes the gate's stride check.

**Set 2 (2026-11-19): own clips for each beast.** Mike asked for separate clips because the mumak is three
times the elephant's size. The mumak's own set is for the look: a longer stride and more keys per cycle. How
fast the engine plays a cycle is a matter of the clip records, not of the stride (see "What the engine does
with a clip record" below; the text here said otherwise until 2026-11-19).

| Clip | War elephant (`war_elephant_*`) | Mumak (`mumakil_*`) |
|---|---|---|
| walk | 2.4 m, 61 keys | 3.0 m, 76 keys, stance 1.22 times shorter |
| trot | 3.2 m, 48 keys | 3.4 m, 61 keys |
| canter | 3.8 m, 38 keys | 3.8 m, 48 keys |
| gallop | 4.2 m, 38 keys | 4.2 m, 48 keys |
| backward walk | 2.0 m, 61 keys | 2.4 m, 76 keys |
| turns | 1.5 m, 61 keys | 1.8 m, 76 keys |
| idle 1 | the pack's play scene, frames 0 to 200, forward then back, 13.3 s | the same take, 18.7 s |
| idle 2 | frames 190 to 345 (a front foot lifts, the trunk curls), 10.3 s | the same take, 14.5 s |

Worst slip in a stance is 1.5 cm in every gait and no leg is more than 3.2 cm short of its target (each set's
`report.json`). The mumak's body swings 20% more from side to side and its trunk, ears and tail 20% less. An
idle stands on
our own rest footprint: a foot pad is measured from where it stands in the take's first frame, or the feet
would glide to the pack animal's staggered stance each time the engine blends into the clip.

How the set is built, with no Kit import:

1. `tools/elephant_gait_retarget.py` writes the clip JSONs (`--gait` for a gait, `--take` for an idle).
2. `tools/elephant_write_masters.py --new` writes each as a NEW master package, cloned from a Kit-compiled
   one: new names, GUIDs that depend only on the name, the import record and the animation repointed at each
   other. TpacTool reads all 18 back with the right name, key count and skeleton, and a Kit start on 2026-11-19
   loaded all 18 and cooked their clips.
3. `tools/gen_elephant_anim_clips.ps1` writes one AnimationClip record per master. Each clones the elephant
   clip that plays the role today, so flags, blends and pace switch limits do not change; only the master, the
   range, the travel and the four step points do. The trot clones the WALK record, because `as_elephant` has
   always bound the trot action to the walk clip, and takes its pace limits from ADOD's own trot record (2.3 to
   4.5; see the 2026-11-20 correction below). The strafe clip is the walk's clip JSON with its `clip` name
   changed to `<prefix>strafe` (`set2/make_strafe.py` in the work folder does only that), written with `--new`
   like the others; the tool plans its record from the walk's report row.
4. **One Kit start with the Armory loaded**, then save and close: the Kit cooks one cache entry per clip (20
   with the two strafe clips), and cooks an entry again after its record or its master changed.
   `python tools/check_rdc_entries.py --under creature/elephant` and `python tools/check_gait_stride.py`
   confirm it.
5. Only then bind them: `python tools/bind_elephant_clips.py --apply`, which refuses while any clip lacks a
   current cache entry. In the live `ModuleData/action_sets.xml` (and the repo snapshot), `as_elephant` takes the
   `war_elephant_*` clips on its 34 gait, turn and idle rows, and a new root set `as_mumakil` carries the same
   rows on the `mumakil_*` clips, with its own town and map child sets; `lotr_monster_mumakil.xml` then names
   `action_set="as_mumakil"`. A clip bound with no
   cache entry crashed `Agent.SetActionSet` in another modder's test
   ([animation system map](../reference/bannerlord-animation-system-map.md), RuntimeDataCache).

**Never reimport the old `AssetSources/creature/elephant/animations/*.fbx` in the Kit: that puts the June clips
back.** The clips as FBX, for a Kit import if the Kit refuses a cloned master:
`E:\LOTRAOMAssets\Elephant\clips_retarget_20261119\`. Check sheets, build inputs and the staged packages:
`E:\LOTRAOMAssets\Elephant\_measure_20261118\set2\`. Rebuild (`<walk>` and `<play>` are the two scenes'
`sample.json`; the mumak runs add `--secondary 0.8`, and its gaits `--sway 1.2`):

```
python tools/elephant_gait_retarget.py --pack <walk> --rig <rig.json> --out <set>/war_elephant \
  --gait war_elephant_walk:61:2.4:1.0:forward:0:-0.03 --gait war_elephant_trot:48:3.2:1.3:forward:0:-0.02 \
  --gait war_elephant_canter:38:3.8:1.55:forward:0:0.0 --gait war_elephant_gallop:38:4.2:1.7:forward:0:0.0 \
  --gait war_elephant_walk_backwards:61:2.0:1.0:reverse:0 \
  --gait war_elephant_turn_left:61:1.5:1.0:forward:0 --gait war_elephant_turn_right:61:1.5:1.0:forward:0
python tools/elephant_gait_retarget.py --pack <walk> --rig <rig.json> --out <set>/mumakil --secondary 0.8 --sway 1.2 \
  --gait mumakil_walk:76:3.0:1.22:forward:0:0.01 --gait mumakil_trot:61:3.4:1.38:forward:0:0.03 \
  --gait mumakil_canter:48:3.8:1.55:forward:0:0.04 --gait mumakil_gallop:48:4.2:1.7:forward:0:0.04 \
  --gait mumakil_walk_backwards:76:2.4:1.0:reverse:0:0.01 \
  --gait mumakil_turn_left:76:1.8:1.0:forward:0:-0.03 --gait mumakil_turn_right:76:1.8:1.0:forward:0:-0.03
python tools/elephant_gait_retarget.py --pack <play> --rig <rig.json> --out <set>/war_elephant_idle \
  --take war_elephant_idle_1:0:200:101:pingpong:first:0.02 --take war_elephant_idle_2:190:345:78:pingpong:first:0.02
python tools/elephant_write_masters.py --clip <set>/<group>/<clip>.json --master <live>/elephant_walk_geo.tpac \
  --new --out <live animations folder>
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "& tools\gen_elephant_anim_clips.ps1 -Reports @(...) -Apply"
python tools/check_gait_stride.py
```

**Measured in a match** (Fords, Harad, run `E:/Temp/fords-runs/20261118-181137`): the war elephant moves at
9.5 m/s, which is 7.3 m/s at model size; the mumak moves at 6.5 m/s, 2.2 at model size, inside the walk
clip's limits (0.2 to 2.5).

**What the engine does with a clip record** (native decompile of `rglAnim_node_horse_movement` on v1.5.7,
2026-11-19: tick 0x74E9C0, loop time 0x749B10, pace choice 0x74E890, standing-pace strafe 0x749C20, clip
weights 0x749920 and 0x74F0F0; constants read from the DLL). A pace's table entry holds six clips: front,
`direction="none"`, strafe right and left, turn right and left.

- **Pace choice.** From the current pace the node steps up while the forward speed is above the front clip's
  `PaceSwitchLimitMax`, then down while it is below `PaceSwitchLimitMin`. The speed is signed, so the backward
  pace needs negative limits: the vanilla horse has -1.25 to -0.1.
- **Loop time.** At `PaceSwitchLimitMin` it is the `Duration` of the pace's "none" clip, at
  `PaceSwitchLimitMax` the `Duration` of its front clip, and a straight line between. Above the maximum it
  stays within 0.7 times the front clip's and 1.3 times the "none" clip's `Duration`.
- **Stride.** The front clip's weight is speed / (k x LoopDisplacement / loop time), at most 1; k is 0.9 times
  an input the horse animation system passes plus 0.1, so 1 when that input is 1 (its writer is not read). During a pace change
  the loop time is a mix of the old and the new pace's. In the backward pace the weight uses the "none" clip's
  `Duration` (the speed is negative there), while the phase uses the speed's size. The rest of the
  weight goes to the "none" clip, sampled at the same phase. The vanilla horse binds each "none" row to an
  in-place gait with the gait's own `Duration` (`gait_walkfast` 0.8 s beside `horse_walkfast` 0.8 s), so its
  cadence is constant in a pace and its stride follows the speed.
- **Standing pace.** A sideways speed above 0.2 m/s brings in the strafe clip, and it stays in while the speed
  is above 0.05. One loop takes LoopDisplacement / (`Duration` x sideways speed) seconds, held between 0.7 and
  1.3 times the `Duration`. So while the loop time is inside that clamp the body moves LoopDisplacement /
  `Duration` in one loop, whatever the feet do. The strafe clip plays at a weight of min(1, sideways speed x
  loop time / LoopDisplacement) against the stand clip (0x74E9C0, the strafe-right slot), so no one travel
  fits a side step's feet at every sideways speed. Inside the clamp with a `Duration` of 1 s or less the
  feet fit when the travel is their stride times the `Duration`. With a longer `Duration`, and under the
  clamp's speed band, the weight is under 1, the feet make about that part of their stride, and they fit
  when the travel is their stride (#1591). The sideways speed of a real side step is not measured. The
  strafe-right record gives the travel and the `Duration` for both sides. The elephant and the mumak have no
  side-step clip: `war_elephant_strafe` and `mumakil_strafe` play the walk's keys, so in a side step the feet
  step along the body while it moves sideways (1.18 m in a loop inside the clamp). The stride gate prints
  both records and holds their stance and slip along the body. Nobody has reported the motion. In the walk or the backward pace, a sideways speed above twice the forward speed
  forces the standing pace. A turn in place advances the turn clip by turn speed / (`Duration` x
  LoopDisplacement) of the turn-RIGHT record, for both directions: 1.8 for the mumak (1.0 x 1.8) and 1.5 for
  the war elephant (1.0 x 1.5). The turn-left record's values are not read for the rate. The turn speed is
  the mount's yaw rate in radians a second (below), so in one loop of the turn clip the body turns
  `Duration` x LoopDisplacement radians: 1.8 rad, 103 degrees, for the mumak. A turn clip's feet fit when
  the clip turns that far in a loop, so a turn record's travel is the clip's angle in radians / `Duration`.
- **The "none" row.** The loader of `monster_usage_sets.xml` (0x621E40) files a `direction="none"` row under
  every direction that has no row of its own, so it fills a pace's back slot, and
  `act_elephant_stand_for_movement_data` fills the standing pace's front slot. When LoopDisplacement is 0 the
  loop time is the front clip's `Duration`.
- **Speed at model size.** The node's forward and sideways speeds are the agent's velocity along and across
  its own frame, divided by agent scale. On v1.5.7 the writer is 0x5F75B0 (read 2026-11-24 for #1591). It
  takes a planar velocity from the agent's movement record (`*(agent+0x20)+0x22c`), adds a position-correction
  term divided by the tick time, projects the sum on the agent's side and forward axes, divides by the field
  that `IMBAgent.GetAgentScale` returns (0x6E58C0), caps the length of the pair, and stores it in the horse
  animation system, whose tick (0x6459F0) copies it into the node with the turn input. That the unit is m/s
  is inferred from the term over the tick time. The turn input is the yaw rate in the same movement record
  (+0x138), in radians a second (read 2026-11-24 for #1550); the second, like the m/s, assumes that the tick
  time is in seconds. 0x66AAE0 writes it: it moves the rate toward the turn command (+0x134) x a value of
  the mount's data (+0x16c) x 0.04 (0.012 under one flag, and less while the mount moves), holds it inside
  that limit, and lets it fall when there is no command. Its caller 0x66A0A0 adds the rate x the tick time
  to the yaw (+0x34), which wraps at pi. 0x5F73C0 runs the agent tick 0x602040, which reaches both with
  `*(agent+0x20)`, then the node's writer 0x5F75B0 and the animation system's tick, with one agent and one
  tick time, for the mount before its rider. Agent scale does not enter the turn input. First read on v1.5.6 for #1081
  (`FUN_1805f7580`, [RCA](../reviews/rca-dire-wolf-resize-2026-11-06.md)). The mumak's walk looks right at 2.6
  to 5.1 m/s, which is the walk pace only with that division.

Every elephant record still carries ADOD's `Duration` of 1.0 s (0.6 on the gallop) and ADOD's limits, and
`gen_elephant_anim_clips.ps1` copied them into the 18 new records. Two defects follow, both reported by Mike on
2026-11-19, and `check_gait_stride.py` now fails on each (six findings on the live records):

1. **"The mumak walks backwards."** The backward walk record has limits 0.2 to 2.5. A beast that steps back
   below the standing pace's lower limit (-0.4 on `elephant_stand_for_movement_data`, which fills the standing
   pace's front slot) enters the backward pace and leaves it only above 2.5, so
   it plays the reversed walk while it walks forward. ADOD's records did the same; its backward clip was too
   rough to read as one.
2. **"It speeds up very fast, then resets and walks slower."** `act_elephant_strafe_right` and `_left` bind the
   walk clip, whose record says 1.0 s for 76 keys (2.53 s), so the standing pace plays the walk cycle in 0.7
   to 1.3 s. The probable path, which nobody has watched in a debugger: a start from a stand passes through the
   standing pace with some sideways speed, and then the walk pace takes over at 3 to 4 s a loop.

The walk pace itself runs between the 4.0 s of `elephant_stand_2` (its "none" row) and the walk record's 1.0 s,
which gives the mumak 2.0 to 3.1 s a loop at the speeds of that battle if the speed is at model size. That is
close to the 2.53 s of its keys by accident, and Mike judged that walk good. Trot, canter and gallop bind
their "none" row to the gait clip itself, so those paces play at the record's `Duration` (1.0 s; 0.6 s for the
gallop) with a full stride at every speed, and a beast in them outruns or underruns its feet. Rebuilding the
whole pace table on the vanilla pattern is not done (#1504).

**The trot kept the beast out of the walk (review, 2026-11-20).** The two trot records were clones of the walk
record, limits included (0.2 to 2.5). The node steps down only while the speed is below the CURRENT pace's
lower limit, so a beast that once passed 2.5 m/s stayed in the trot down to 0.2 m/s and played the trot clip at
walking speed. In ADOD's set that pace played the walk clip, so nobody could see it. The war elephant passes
2.5 in every charge (7.3 m/s at model size in the match above); the mumak that Mike judged did not. Both
records now carry ADOD's own trot limits, 2.3 to 4.5 (`gen_elephant_anim_clips.ps1`, `$LIMITS_FROM`), written
in place on 2026-11-20 at 14:03 and cooked by the Kit at 15:33, and the gate fails a faster pace whose lower
limit is not above the walk's.
Nobody has yet watched a beast slow down from a charge. ADOD's gallop starts at 4.3 and its canter at 4.8, so
the canter is skipped on the way down; that belongs to the pace table rebuild.

Both are fixed in the live Armory since 2026-11-19. The backward walk records carry -2.5 to -0.2, written in
place with both GUIDs kept. Each beast has a strafe clip, the walk's keys under a record with their real length
(`war_elephant_strafe` 2.033 s, `mumakil_strafe` 2.533 s; `set2/make_strafe.py`, then the two tools below), bound
on its two strafe rows. Mike confirmed in game that the fast start is gone (2026-11-19) and that the mumak
walks forward normally after a step back (2026-11-20, one custom battle). Nobody has yet watched the war
elephant do the same.

**The ADOD master rides above the ground** (found 2026-11-19 from Mike's video: the mumak walked on the ground
and stood in the air after it stopped). `elephant_anims_all`, in `mesh/adod_elephant_geo.tpac`, holds every ADOD
clip that is still bound: the standing pose, the third idle, the attacks, hit, rear, dash, the head turns and
the death. Its first key is the rest pose with the soles on the ground, and on the other 1,339 keys the root
stands 0.13 m higher: the lowest sole is 0.10 to 0.14 m up in 1,180 of them. At the mumak's size that is 0.4 m.
The old walk rode about as high, so nobody saw a step up; the new walk does not.
`python tools/elephant_write_masters.py --root-z 10:0.006 --master <adod_elephant_geo.tpac> --apply` lowers the
root by one amount on every key from the second, so that the
standing pose (key 10) has its lowest sole on the ground; 1,301 of the 1,339 keys then have their lowest sole
within 5 cm of it, and a second run changes nothing. The attacks dip a sole up to 5 cm under the ground and the
death ends 0.13 m lower than before. The clips need one Kit start
afterwards, and `check_gait_stride.py` fails while the standing pose is off the ground. Applied to the live
Armory on 2026-11-19 at 17:26; the Kit cooked the 17 clips that play this master at 18:37, and the gate
passes. Mike watched an attack and a death of the mumak in a custom battle on 2026-11-20 and judged both
acceptable. Nobody has yet watched the stand after a stop on the lowered root, and nobody has watched the
war elephant on it. The way back is the file from before the write:
`E:\LOTRAOMAssets\_tpac_backup_20261118\adod_elephant_geo.tpac.before_root_z_20261119`, then one Kit start.

Mike's direction (2026-11-19): TAOM can make its own clips and does not need ADOD's any more. The root change
is the repair for the clips that are still bound; the attacks, hit, rear, dash, death, the standing pose and
the third idle are the list to replace.

**Still open** (#1474 carries the in-game steps):

- Not yet watched in game: the mumak's stand after a stop on the lowered root; a beast that slows from a
  charge to a walk (the trot limits); the war elephant in every gait, in its attack, death and stand; a turn in
  place, where the head rows `act_elephant_turn_right_head` and `_left_head` play the backward walk clip as an
  upper-body overlay (ADOD's choice, carried onto the new clips); the rider on a strafing beast, whose row binds
  `elephant_rider_walk` (`Duration` 1.0 for 60 keys, the defect class repaired on the mount).
- First load, 2026-11-19, 09:00: the 18 masters and 18 clip records are in the live Armory (`install_set2.ps1` in
  the set folder), the Kit cooked their 18 cache entries, and `bind_elephant_clips.py --apply` bound them at
  08:52 (`--check` prints "bound and every clip cooked"; the gate passes all 21 gait clips, 14 of them bound). The
  seven `elephant_*` gait clips of the first set are no longer bound; a Kit session at 06:15 had cooked them
  again (walk 15,092 to 16,406 bytes), which showed that the Kit accepts keys a tool wrote. First game session on
  the binding: a custom battle with three war elephants and three mumakil, started 08:55, spawned all six with
  their crews; its log to 08:58 (`taom_debug_2026-11-19_08-53-01.log`) holds one `[ERROR]` line, the
  `ActionIndexCacheRepair` line that the four sessions before it also hold. That proves the sets load and the
  agents spawn.
- Comments in the live Armory that still say the mumak uses `as_elephant`: `SubModule.xml` (mumakil node),
  `LOTRAOM_horses.xml` (`taom_mumakil`) and `Monsters/LOTR/lotr_monster_elk.xml`. The attack actions they
  describe are unchanged: `as_mumakil` carries the same rows.
- The backups this work made beside live files (eight `*.bak-pre1474`, three `*.bak-elephant-bind-*`, two
  `*_trot_anm.tpac.bak-limits-*`) are out of the Armory since 2026-11-20, under
  `E:\LOTRAOMAssets\_tpac_backup_20261118\from_live_armory_20261120\` with their module paths.
- The Kit shows an RGL WARNING for each clip it cooks: "resources' pos ipo[1.00, 76.00] does not fit with
  anim_clip's sources 0.00 and 76.00". Every master's key times run from 1 to its key count, the Kit-made ADOD
  masters too (`elephant_walk`: 1 to 61), and every record's range starts at 0, as ADOD's records do. The Kit
  cooks the clip all the same: the seven `elephant_*` clips raised it at 06:22 on 2026-11-19, the 18 new ones at
  07:14 and the two strafe and two backward clips at 13:27 (`rgl_log_errors_<pid>.txt`). **Fixed on 2026-11-23
  (#1558):** the masters key from 0 and each loop ends on a key that repeats its first, so the records' sources
  0 to N fit and no record changed (the changelog line of that day).
- The fast paces (#1504): the trot covers 2.5 to 4.8 m/s on the way up and holds down to 2.3, at one
  loop a second whatever the speed; the canter is skipped on the way down; the walk's and the backward walk's
  "none" rows bind an idle (`elephant_stand_2`, 4.0 s) where the vanilla horse binds an in-place gait.
- No stop clip (#1505). The pack's stop scene walks on a curve, and `Take` takes neither a path nor a turn
  out, so a front leg ends 16 cm short. `act_elephant_quick_stop` still binds a two-frame pose. The turn clips
  are a short-step walk with no turn character. The ADOD clips still bound (attacks, hit, rear, dash, death,
  the standing pose, the third idle) are in the same issue.
- The fast gaits ride low: the rear knee bends to 125 degrees in the gallop's stance (118 on the mumak). A
  look in a battle decides if that reads as a charge.
- `tools/verify_mount_assets.py elephant` and `mumakil` fail on `act_elephant_forward_walk_stand` and
  `act_elephant_backward_walk_stand` (bound to `elephant_stand_2`, no `quad_movement`). The rows are ADOD's and
  no file of this work changed them. They are the "none" rows of the walk and the backward pace: the node reads
  only their `Duration`, and the game sessions of 2026-11-19 and 2026-11-20 ran on them with no fault, so the check is probably too strict
  for a "none" row (the warg's stand twins are exempt for that reason). The pace table rebuild decides (#1504).

### The real ADOD_Beasts animation source — found, but unsliced (2026-06-06)

The production ADOD_Beasts elephant clips exist as **source** at
`…/Modules/ADOD_Beasts/AssetSources/elephants/elephant_anims_all_{left,right,turn_left,turn_right}.fbx` (on
`elephant_skeleton` — all 52 non-leaf bones match our rig exactly). **But each is one ~1341-frame concatenated take
with no embedded clip boundaries** — no named sub-takes, no pose markers (ADOD_Beasts defined the per-clip frame ranges
inside the Modding Kit project, which isn't shipped). A leg-motion-profile heuristic couldn't separate them cleanly
(a 672-frame low-activity block then dozens of 8–12 frame fragments). So the source **can't be auto-sliced** — it
must be sliced by scrubbing in the Modding Kit (how ADOD_Beasts built it).

**The already-sliced real clips = the 31 compiled `elephant_*_anm.tpac`** in `…/ADOD_Beasts/Assets/elephants/animations/`
— skeleton-agnostic clip data that binds to `elephant_skeleton` (our rig). **Fastest path to the full 1-for-1 set:**
copy those tpacs into `LOTRLOME_Armory/Assets/creature/elephant/animations/` and reference them in `as_war_elephant`
(rename to `an_war_elephant_*` to avoid an ADOD_Beasts id collision). Caveat: 1.2.12-era, but clip tpacs are skeleton-relative
keyframe data (no embedded skeleton — confirmed by the deep-dive), so they should bind on 1.4.5; verify in-game.

**Three animation paths — your call:** (a) **compiled tpacs** — real, full 31-clip set, fastest, slight 1.2.12 risk;
(b) **Kit-slice the source FBX** — fully re-authored/owned, but manual boundary definition; (c) **the hand-authored
idle+walk above** — fully owned + 1.4.5-clean, but only 2 rough clips. (a) is quickest to a working animated elephant;
(c) is the safest fully-owned starting point. The trample C# works regardless (codes degrade to `act_none`).

**Resolution (2026-06-06): duplicate into LOTRLOME_Armory, done in the Kit (project-owner choice).** The 5 ADOD_Beasts
elephant animation-source FBX (`adod_elephant.fbx` + `elephant_anims_all_{left,right,turn_left,turn_right}.fbx`)
were **staged into `LOTRLOME_Armory/AssetSources/elephants/`** (same `elephant_skeleton` → binds to our rig). The
owner re-creates the 30 clips in the Modding Kit from these + the frame ranges (the Kit shows each clip's
`Source 1`/`Source 2`). **Why not auto-sliced:** the per-clip ranges DO ship — in `ADOD_Beasts/AssetPackages/pack0.tpac`,
where each clip resource is `[name][int32 size-marker ~120–300][+12 Duration f][+16 Source1 f][+20 Source2 f]…[+60/64/68
StepPoints −1,−1,−1]`. `elephant_attack_1` = 900–940 (matches the Kit), attacks 2/3/4 = 950–990 / 1000–1060 / 1070–1130,
death = 1255–1335, stand_2/3 = 540–600 / 610–670. But the **locomotion families** (walk/trot/turn, canter/gallop +L/R)
collide in a heuristic parse (names live in a shared table + the defs) — not reliably auto-extractable, so the Kit is the
source of truth for those. My hand-authored `an_war_elephant_idle`/`_walk` remain as the throwaway fallback.

## Overview

A rideable **Harad war elephant** — a `Mountable=true` mount (ridden by a Harad crewman) that also **auto-attacks**
(tramples / gores with its tusks) on its own, modelled on TAOM's working **warg** mount. The asset we import is **our
own FBX** (`E:\LOTRAOMAssets\Elephant\Meshes BL\elephant_harad_armor_01.fbx`); its **rig + mesh + textures** match
ADOD_Beasts's elephant (the asset was purchased from Artem, ADOD_Beasts author, for use in TAOM), while the **animations are
TAOM-authored on that FBX** — *not* reused from ADOD_Beasts (project-owner decision, 2026-06-05). The data is re-authored
under TAOM ids and themed for Harad, held to TAOM standards (adapter pattern, tests, ADR compliance).

## Why this exists — and why it is tractable where the spider was not

The [Giant Spider](spider.md) was paused after an exhaustive 2026-06-05 investigation: spawned as a **non-mountable,
detached `FromHorseObj` agent** (`Mountable="false"`), it hard-crashes in native `Agent.PreloadForRendering` on its
62-bone skeleton, and the crash is **specific to the detached/non-mountable mount-render path** (every data-level fix
— mesh split, ≤4 influences, physics, skeleton integrity, shader cache, material binding — was refuted; see
[rca-spider-troop-2026-06-04.md](../reviews/rca-spider-troop-2026-06-04.md) §2026-06-05).

The elephant **sidesteps that wall entirely** because it is a **ridden mount** (`Mountable=true`), which uses the
fully-proven horse/warg machinery — no detached-creature hacks, no `FromHorseObj`-mismatch, no native-wield guards.
This is confirmed, not hoped: **ADOD_Beasts ships the exact same 60-bone elephant rig as a working `Mountable=true` mount.**

### The asset facts (verified 2026-06-05)

| | TAOM's elephant FBX (`E:\LOTRAOMAssets\Elephant\...\elephant_harad_armor_01.fbx`) | ADOD_Beasts's shipped elephant (`ADOD_Beasts/Assets/elephants/adod_elephant_geo.tpac`) |
|---|---|---|
| Skeleton | `elephant_skeleton` (renamed from `…_unused` + re-exported, 2026-06-05; verified 60 bones / 0 leaf) | `elephant_skeleton`, **60 bones**, `Usage='horse'`, 59 D6 ragdoll joints |
| Body mesh | `SK_Elephant_Armor_A` (+ .base/.legs/.nose/.tusk/.head/.platform/.pillow/.cloth/.belt/.feather parts) | `sk_elephant_armor_a` + `elephant_mesh` |
| Rider bone | `" Spine1_05"` (leading space) | `rider_sit_bone=" Spine1_05"` |
| Animations | none shipped (mesh+rig only) | `elephant_anims_all` (bundled on the skeleton) |
| Textures | `t_creature_elephant_a1/a2` + 4 armor sets (d/n/s) | (same family) |

**Conclusion: it is the same rig.** So the bone count (60) is a **non-issue** — it works as a ridden mount. We adopt
ADOD_Beasts's **rig + mesh + textures** (which are our FBX) and the proven `Mountable=true` mount recipe, but **TAOM authors
its own elephant animations on our FBX** (the creature-animation pipeline) — *not* a reuse of ADOD_Beasts's `elephant_anims_all`
(project-owner decision, 2026-06-05). So it is a **rig/mesh adopt + custom-animation build**, with the proven mount recipe.

#### Verified bone roster (`tpac_skeleton_dump.py` on `adod_elephant_geo.tpac`, 2026-06-05)

`elephant_skeleton` — **60 bones, `Usage='horse'`, 59 D6 ragdoll joints**. The body chain (leading-space + `_NN`
Blender-export names): ` Pelvis_03` (root, parent −1) → ` Spine_04` → ` Spine1_05` (the rider-sit bone) → ` Neck_06`
→ ` Neck1_07` → ` Head_08`. Hanging off ` Head_08`: the **ear chains** (`ear_L_1_023`/`ear_L_2_024`,
`ear_R_1_025`/`ear_R_2_026`) and a long **trunk chain** rigged as ` Queue de cheval *` (French "ponytail" — ~19
segments, the deformable trunk). The body bodies carry TaleWorlds `body_type`s (`abdomen`/`chest`/`neck`) + masses
(pelvis 13.4, spine ~32.7). **This is the roster TAOM's imported `elephant_skeleton` must match bone-for-bone**
(open item #2) before the action-set copy / clip authoring rely on it. Note: the trunk + ears *do* have dedicated
bones (so trunk/ear motion is keyable), they're just not surfaced as `<Monster>` attributes — the Monster only names
spine/neck/head for rider-sit + look-direction.

## How this differs from the paused spider (the core lesson)

The engine supports exactly **two agent shapes**: a **humanoid combatant** (skin + weapons + formation, the normal troop
path) and a **ridden mount** (a rider sits on it; the horse/warg/camel path). There is no third "non-humanoid riderless
combatant" shape — and that, not the bone count, is what the spider session ran into.

| | **ADOD_Beasts elephant** (works) | **TAOM spider** (paused, crashed) |
|---|---|---|
| Agent shape | **Ridden mount** — a supported lane | Non-humanoid **riderless combatant** — a shape the engine doesn't have |
| `Mountable` | `true` (a rider mounts it) | `false` (detached, no rider) |
| Spawn | Normal vanilla troop spawn (rider + mount, like cavalry) | Custom **detached `FromHorseObj`** spawn via a Harmony patch (`SpiderDetachedAgentSpawner`) |
| Render | Standard ridden-mount render — proven by every horse/warg | The **detached/non-mountable mount-render sub-path** → AVs in native `Agent.PreloadForRendering` |
| Native wield state | Rider carries the weapons; the mount has none → no uninitialised native-wield garbage | Riderless → garbage native-wield pointers (`0xee0`/`0xee4`) → needed a 3-method wield guard |
| AI / movement | The rider's normal cavalry AI drives the mount | Hand-driven via `SetScriptedPositionAndDirection` (a riderless-AI hack) |
| Auto-attack | The mount tramples/gores while ridden (the **warg** pattern) | A bespoke detached BT + move-node + bite service |
| Bone count | 60 — fine (ridden) | 62 — crashed, **but because of the detached path, NOT the count** — ADOD_Beasts's 60-bone elephant proves a 60-bone skeleton renders fine as a ridden mount |

**Takeaway:** ADOD_Beasts did the *supported* thing — a creature as a **ridden mount** — and never touched any of the five
crash layers we fought. We tried the *unsupported* thing — a creature as a **riderless autonomous combatant** — by
hacking a mount (`FromHorseObj`) into a riderless fighter. The elephant is trivial by comparison precisely because it is
*naturally a ridden mount that auto-attacks* — exactly the warg pattern. (If the spider is ever revived, the same
insight applies: make it a **ridden mount**, not a detached agent.)

> **Corrected 2026-09-25.** "A shape the engine doesn't have" overstates it. The engine has no native AI or roster
> support for a riderless creature, but one is reachable: `Mission.SpawnMonster` builds it, and the public
> `Agent.SetTeam` and `Formation` setter place it on a side after `Agent.Build` nulls its formation (v1.5.3
> `Agent.cs:5207`, `2211`, `1128`). ADOD_Beasts ships riderless wolves that way, driven by managed code alone (its native hook DLL is imported
> but never called).
> The spider's June AV cause was refuted and never replaced, so it does not prove the shape impossible. The lesson
> above stands on cost, not possibility. See [creature-bandits-roadmap.md](../research/creature-bandits-roadmap.md).

## The recipe (from ADOD_Beasts's working elephant)

Extracted by ADOD_Beasts deep-dive (workflow `w21npmp7s`, 4 agents, 2026-06-05) — decompiled `ADOD_Beasts.dll`
+ read `adod_beasts.xml`, `adod_beasts_items.xml`, `elephant_troop_tree.xml`, `action_sets.xml`,
`monster_usage_sets.xml`. The headline: **ADOD_Beasts's elephant is a STANDARD Bannerlord mount — the exact warg
pattern — not a detached agent.** The recipe has four data parts + one C# part:

**1. Monster** (`adod_beasts.xml` `<Monster id="elephant">`, lines 58–114):
- `Mountable="true"`, `CanRear="true"`, `CanCharge="true"`; **no rein bones**
- `action_set="as_elephant"`, `monster_usage="elephant"`, `family_type="10"`
- `sound_and_collision_info_class="bovine"` (a vanilla class)
- Bone block (leading-space + `_NN` Blender-export names — **copy verbatim**): `rider_sit_bone=" Spine1_05"`,
  `pelvis_bone=" Pelvis_03"`, `head_look_direction_bone=" Head_08"`, plus the full ragdoll roster
  (` Spine_04`, ` Neck_06`, ` Neck1_07`, ` L/R Clavicle`, ` L/R Thigh`, ` L/R UpperArm`).

**2. Item** (`adod_beasts_items.xml`, lines 79–182): a `Type="Horse"` item with
`<Horse monster="Monster.elephant" is_mountable="true" charge_damage="350" …>`; 4 `HorseHarness` items
(`family_type="10"`). The mount mesh hangs off this Horse item (and the howdah/armor off the HorseHarness),
exactly like a cavalry horse + barding.

**3. Rider troop** (`elephant_troop_tree.xml`): a **normal `NPCCharacter`** whose equipment fills the
`Horse` + `HorseHarness` slots with the elephant item — **there is NO non-humanoid "creature troop."** A
5-tier rider tree. This is the single most important structural fact: the elephant is ridden by an ordinary
humanoid, so the whole spider problem (a riderless non-humanoid body) never arises.

**4. Action set** (`action_sets.xml` `as_elephant`, lines 353–463): `skeleton="elephant_skeleton"`,
`movement_system="quadrupedal"`; binds the 31 elephant clips; defines custom `act_elephant_attack_1..4`;
**requires** the `as_elephant_map` child derivation. (**CORRECTED 2026-08-28:** this used to name
`as_elephant_town_and_village` as equally required. It is not. Measured against the installed v1.4.8,
**no managed code anywhere appends `_town_and_village`** (0 hits across the shipping and modules
builds), and two shipping rideable vanilla mounts ship without one: `as_camel` and `as_horse_2`, the
latter carrying a real Horse item. Only `as_horse` has one. The `_map` half IS real:
`MBGlobals.GetActionSet(monster.ActionSetCode + "_map")` has call sites in `SandBox.View`. Authoring a
`_town_and_village` child is harmless, just not load-bearing.) (Porting note: ADOD_Beasts's
`as_elephant_town_and_village` has a copy-paste bug — it sets `act_elephant_stand_1` four times instead of
`stand_1/2/3/4`; fix on port.) Plus a full `monster_usage_set` named `elephant` (`monster_usage_sets.xml`).

**5. Auto-attack C#** (decompiled `ADODBeastsElephantAgentComponent` + `ADODBeastsMissionLogic`): the trample
is **pure managed C#**, the same mechanic as TAOM's `WargAttackService` — `OnTickAsAI` (when a rider's target
is < 3 m, look-dot > 0.25, roll < 0.001) plays `act_elephant_attack_N` and builds a `Blow` + `RegisterBlow`;
the player triggers it on Space (Input 57). The heavy hit is the engine's native charge (`charge_damage=350`).
The component is attached in `OnAgentBuild` off the HorseHarness, mirroring `WargMissionBehavior`. A
mount-lockout (`CanAgentRideMount=false` + `MountDifficulty=999f` for non-rider agents) stops the AI stealing
the elephant. **`NativeHook.dll` / `EasyHook.dll` are DEAD in ADOD_Beasts** — a leftover `using`, zero call sites in
the 5029-line decompile, no `DependedModule`. **There is no native code to port.**

### Deep-dive decision: structure from the warg, data from ADOD_Beasts

The deep-dive's verdict (which I'm adopting): **clone the warg's architecture for the C#, re-author ADOD_Beasts's
data under TAOM/Harad ids, port no native code.** Concretely — `Main/Features/Elephant/` as a sibling of
`Main/Features/Warg/`; an adapter-pure `IElephantAttackService` (ADR-002/007) that uses the warg's
`CustomAttack` + `CustomAttacksUtils.TakeDamage` path (a clean bone-collision hit) **instead of** ADOD_Beasts's
radial `Blow` loop; `ElephantAttackServiceTests` (ADOD_Beasts ships none); `FiniteFloatValidator` on any config;
fold the `CanAgentRideMount` + `MountDifficulty 999` mount-lock into the existing TAOM `AgentStatCalculateModel`;
defer the howdah (YAGNI); and — per the faction-map update rule (memory `feedback_faction_map_update_with_cultural_feats`)
— update `factions.json` if the war elephant becomes a Harad identity element. Use a plain war-elephant id
(e.g. `taom_war_elephant`), `culture=Culture.harad` — **not** a mumakil/Oliphaunt id (those are a separate, giant
creature TAOM already frames via `mumak_rider`).

## Plan (port → re-theme → standards)

Ordered, following the deep-dive's step list (structure from warg, data from ADOD_Beasts, no native port):

1. **Verify the rig matches — DONE (2026-06-05).** Diffed our FBX armature against ADOD_Beasts's `elephant_skeleton`:
   **identical, bone-for-bone, 60 bones, same order** (` Pelvis_03` → ` Spine_04` → ` Spine1_05` → ` Neck_06`
   → ` Neck1_07` → ` Head_08`, then ears + trunk + 4 legs + tail). The rig is confirmed.
   **Skeleton renamed + FBX re-exported — DONE (2026-06-05):** the armature (object + data) was
   `elephant_skeleton_unused`; renamed to **`elephant_skeleton`** (the spider's `_notused` → `_` fix), the body mesh
   `elephant_mesh_unused` → **`elephant_mesh`** (matches ADOD_Beasts), and `elephant_harad_armor_01.fbx` re-exported with the
   proven recipe (`object_types={ARMATURE,MESH}`, `primary_bone_axis='Y'`, `secondary_bone_axis='X'`,
   `axis_forward='-Y'`, `axis_up='Z'`, `add_leaf_bones=False`, `bake_anim=False`). **Verified** via
   `tools/extract_fbx_bones.js`: root Null `elephant_skeleton` + **60 LimbNodes (0 leaf bones)** + 11 meshes
   (`elephant_mesh` + 10 `SK_Elephant_Armor_A.*`). Original backed up to `elephant_harad_armor_01.orig.fbx`.
   **The FBX is ready to import into the Modding Kit.** The `SK_Elephant_Armor_A.*` part names are fine as-is (the
   Monster/Item XML references whatever we author).
2. **Assets** — copy ADOD_Beasts's elephant rig/mesh/textures into TAOM (or `LOTRLOME_Armory`); keep the mount
   `Usage='horse'` on the skeleton; run `tools/tpac_skeleton_transplant.py <tpac> elephant_skeleton --usage horse`
   if physics needs re-applying after a re-import. (Animations: TAOM-authored on our FBX — step 4b, NOT ADOD_Beasts's clips.)
3. **Data — Monster + Item + usage + action_set** (re-authored under TAOM/Harad ids — a plain war-elephant name,
   e.g. `taom_war_elephant`, **not** a mumakil id; final id is your call):
   - **Monster** `taom_war_elephant`: copy ADOD_Beasts's `<Monster>` bone block verbatim, keep `Mountable/CanRear/CanCharge=true`,
     `action_set=as_war_elephant`, `monster_usage=…`, `sound_and_collision="bovine"`.
   - **Item** (Horse) `taom_war_elephant`: `Type="Horse"`, `culture=Culture.harad` (not empire), tuned `charge_damage`,
     body mesh + `<AdditionalMeshes>` for armor/howdah + `<Materials>` → the elephant textures,
     `<Horse monster="Monster.taom_war_elephant" is_mountable="true">`; + a `HorseHarness` (`family_type="10"`).
   - **action_set** `as_war_elephant` + the **required** `_map` child, plus an optional `_town_and_village`
     one (not load-bearing, corrected 2026-08-28 above) (fix ADOD_Beasts's
     `stand_1`×4 copy-paste bug); the `monster_usage_set`. Rename `act_elephant_*` → `act_war_elephant_*` so we
     carry no runtime dependency on ADOD_Beasts being installed. Register all in `SubModule.xml`.
4. **Validate data** — `python tools/validate_moduledata.py` before any C# (the external LOTRLOME XML is
   out of its scope, but the Main-module refs are not).
4b. **Animations (TAOM-authored, on our FBX)** — author the elephant clips on our FBX (walk / run / idle /
   turn / charge / trample / tusk-gore / death + trunk + ear motion) via the creature-animation pipeline
   (Blender/Cascadeur → Modding-Kit compile), bound in the action set. The rig is a standard quadruped, so
   body+leg gaits can retarget from horse/warg; the **trunk + ears are the bespoke part** (ADOD_Beasts bakes trunk/ear
   motion into each clip — no separate bones — so TAOM must key them into our clips). Reference ADOD_Beasts's action
   *coverage* only (it reuses `elephant_walk` for trot + strafe — TAOM can author real trot/strafe for polish).
   See "Declined: reusing ADOD_Beasts's clips" below for why we author rather than reuse.
5. **C# — clone the warg.** `Main/Features/Elephant/` as a sibling of `Main/Features/Warg/`: an adapter-pure
   `IElephantAttackService` (ADR-002/007) using the warg's `CustomAttack` + `CustomAttacksUtils.TakeDamage`
   bone-collision path (**not** ADOD_Beasts's radial `Blow` loop); an `ElephantMissionBehavior` that attaches the
   attack component in `OnAgentBuild` (mirroring `WargMissionBehavior`); `FiniteFloatValidator` on config.
6. **Mount-lock** — fold `CanAgentRideMount=false` + `MountDifficulty=999f` (non-rider agents) into the existing
   TAOM `AgentStatCalculateModel` so the AI can't steal the mount.
7. **Recruitment** — author the Harad rider tier(s) + pool via `VolunteerRecruitmentService`; the rider is a
   **normal humanoid `NPCCharacter`** with the elephant in its `Horse`+`HorseHarness` slots (no creature troop).
8. **Tests** — service 100%, mission behavior 80%+ (ADR-008).
9. **Standards / ship** — `/verify` → `/deep-review` → `/review-codex` → issue + `docs/features/elephant.md` +
   CHANGELOG before commit.
10. **In-game smoke** — mount, charge, confirm trample + knockdown, confirm AI cannot steal the mount.

### Declined: reusing ADOD_Beasts's clips (recorded, not chosen)

The deep-dive found ADOD_Beasts ships **31 elephant-skeleton clips + 32 human-rider clips**, all *clip-only*
(skeleton-agnostic, TaleWorlds anim-clip type `506509c8-…`, no embedded skeleton), so they would technically
drop straight onto our `elephant_skeleton` if the bones match — a complete, production-grade set covering
walk/trot/canter/gallop(+turns)/idle/rear/dash/hit/death + 4 trample attacks. **The project owner chose to
author TAOM's own clips on our FBX instead (2026-06-05), so ADOD_Beasts's clip set is a declined fallback / coverage
reference only — not the shipping animations.** (Licensing is moot either way — the asset was purchased from
Artem; see below.)

### Player-ridden elephants attack too (#643, 2026-09-23)

The trample and the tusk swings fire under ANY rider, the player included, as the warg's bite does (Mike: "All trees like the elephant, mumakil, the Rams, and Elk should also do these things when controlled by a player. Like the warg"). The tree used to gate its attack branch on `IsAiControlledDecorator`, so a player-ridden mount fell through to a one-second sleep and never attacked; the branch now sits directly under `HasRiderDecorator`. The attack stays automatic (enemy in front, in range, off cooldown), the rider keeps steering, and the knockdown rule is unchanged: anyone not shield-blocking goes down; a rider on a vanilla mount is dismounted, and a rider on a creature mount stays mounted (Patch48).

**The blow is the rider's** (Mike, the same day: "the rider, like the warg"). The shared hit used to pass the creature as the attacker, so the engine handed the hit and the kill to the mount agent, which has no Character (the engine builds it with null, v1.5.3 `Mission.cs:4611`). It now passes the rider, and falls back to the creature only when the rider has gone, as `WargAttackService` does. A hit's affector is read from `Blow.OwnerId` (`Agent.cs:5465`), so `OnAgentHit` and `OnScoreHit` now see the rider. The kill goes through native: `Agent.Die` hands the blow to `IMBAgent.Die` (`:4694`), which calls back `Mission.OnAgentRemoved` with the killer (`Mission.cs:3006-3012`); how native picks the killer is unread, presumably the same `OwnerId`. A player rider's creature blows now reach `CareerPerkMissionBehavior.OnScoreHit`, whose "+N from ability" line would be false for a blow that skipped the damage model, so it skips TAOM's own blows (`CustomAttacksUtils.IsRegisteringSyntheticBlow`, set while the engine raises the hit callbacks for one); a punch or kick keeps its line, because the ability's damage bonus reaches those. In a campaign battle the kill model also counts the killer's party in the survival roll, which it does only for a human affector (`SandboxAgentDecideKilledOrUnconsciousModel`). The hit's position moves with it: `TakeDamage` places the blow halfway between attacker and victim, so a rider high on the beast lifts it. The managed hit path uses that point for the hit sound and its alarm radius (`Agent.cs:5475-5483`); what native does with it is unread. **The sound itself changes too** (Codex, 2026-09-23): for a weaponless blow `BlowWeaponRecord.GetHitSound` picks the charge-damage sound when the owner is not humanoid and a punch or kick sound when it is, so a rider-owned creature blow would sound like a punch, as the warg's bite always has. Mike kept the creature's sound: the shared hit passes `chargeImpactSound: true`, which marks the blow `NoSound` and has `CustomAttacksUtils` replay the engine's own sound block (`Agent.cs:5466-5484`) with the charge-damage event, the same "Armor Type" parameter and the same alarm.

**The combat log now reads Pierce.** It reads `CombatLogData.DamageType`, which vanilla fills inside `MissionCombatMechanicsHelper.GetAttackCollisionResults` and a synthetic blow never reaches, and the `CombatLogData` constructor sets Blunt. So every creature blow, the warg's and the spider's included, logged Blunt until `TakeDamage` began setting the field (2026-09-23).

The elephant stays mount-locked (`TaomAgentStatCalculateModel`), so a player only rides one they spawned on.

## Key files

The **C# is built + wired + green** — see the "Implementation" section above for the file table. The remaining
files are data/assets:

| Component | Path | Status |
|-----------|------|--------|
| Skeleton tpac | `LOTRLOME_Armory/Assets/creature/elephant/mesh/adod_elephant_geo.tpac`: `elephant_skeleton` with its fitted hit capsules, plus ADOD's `elephant_mesh` and armour parts, unreferenced since 2026-09-29. (`elephant_harad_armor_01_geo.tpac`, the June import, is now a 416-byte stub) | **load-bearing, keep** |
| Body + harness meshes | `…/mesh/SK_Elephant_Basemesh_A_geo.tpac` (`sk_elephant_basemesh_a`) and `…/mesh/SK_Elephant_Armor_Variations_geo.tpac` (the six `sk_hd_elep_armor_*` meshes), KEYforce, LOD0 to LOD5, both with `RuntimeDataCache` entries | **live** (2026-09-29) |
| Monster XML | `…/LOTRLOME_Armory/ModuleData/Monsters/LOTR/lotr_monster_elephant.xml` (id `taom_war_elephant`) | **deployed** (2026-06-06) |
| Item XML | `…/LOTRLOME_Armory/ModuleData/LOTRLOME_items/LOTRAOM_horses.xml`: Horse item `taom_war_elephant` (mesh `sk_elephant_basemesh_a` since 2026-09-29, `elephant_mesh` before) and the six HorseHarness items in the table at the top | **deployed** (2026-06-06; art swapped 2026-09-29) |
| Action set | `…/LOTRLOME_Armory/ModuleData/action_sets.xml` (`as_elephant`: ADOD_Beasts action ids; since #1474 its gait, turn, idle and strafe rows bind the `war_elephant_*` clips, and `as_mumakil` beside it binds the `mumakil_*` clips) | **deployed** (2026-06-08); confirmed in-game |
| Animation clips | `LOTRLOME_Armory/Assets/creature/elephant/animations/` (the ADOD_Beasts clip packages, and since #1474 TAOM's own 20 `war_elephant_*` and `mumakil_*` masters and records) | **copied** (2026-06-06); animates in-game |
| Recruitment | The Elite Emissary at Korb Taskral (`elite_emissary_config.xml`; `merchant_cost` 70 War Drums in `troop_resource_costs.xml`). `recruit_cost` 50 now charges only a captured rider recruited from prisoners. Not in any volunteer pool (`VolunteerRecruitmentService.Harad.cs`) | **done** (Emissary-only since 2026-10-15; Ayerikkä's clan pool 2026-06-10 to 2026-10-15) |

## Reference: ADOD_Beasts

A shipped community beasts mod (wolves, wights, elephant) with `ADOD_Beasts.dll` + a `NativeHook.dll` +
`EasyHook.dll`. It is the working reference for the elephant. **Deep-dive verdict (`w21npmp7s`, 2026-06-05):**
the elephant is a standard Bannerlord mount driven entirely by data + managed C# — `OnTickAsAI` builds a
`Blow`/`RegisterBlow` (same mechanic as `WargAttackService`), a `CanAgentRideMount=false`/`MountDifficulty=999f`
GameModel locks out non-rider AI, and the attack component is attached in `OnAgentBuild`. **`NativeHook.dll` /
`EasyHook.dll` are dead** — a leftover `using`, zero call sites across the 5029-line decompile, no
`DependedModule` declaration. **TAOM ports no native code and ships neither DLL.** Structure is cloned from the
warg; data is re-authored from ADOD_Beasts; meshes/textures are our own FBX (purchased — see License below).

## License / provenance

The elephant asset was **purchased from Artem (ADOD_Beasts author) for use in TAOM** — no clean-room re-derivation or
attribution gating required. (Confirmed by the project owner, 2026-06-05.)

Since #1474 the gait, turn, strafe and two idle clips of both beasts are bone keys retargeted onto
`elephant_skeleton` from a second purchase, an African elephant animation pack. Mike confirmed on 2026-11-18
that the retargeted keys may ship. No mesh, rig or texture of the pack ships or is stored in the repo. The
[register](../reference/provenance-register.md) carries no row for the pack (Mike, 2026-11-20).

## v1.4.6 exposure (2026-06-12) — jump table hardened; battle-test owed

Steam force-bumped the engine 1.4.5 → 1.4.6 on 2026-06-11; the spider campaign then proved
1.4.6's rewritten native usage/AI lookups **crash on missed keys** that 1.4.5 tolerated (full
story: [spider.md](./spider.md) "The v1.4.6 engine-bump campaign"; the distilled recipe:
[creature-mount-authoring.md](../ai-includes/creature-mount-authoring.md)). The elephant's
standing per the spider's three crash sites:

| Spider crash site | Elephant status |
|---|---|
| `CanAttack` → `Agent_ai::set_attack_entity` | **clean** — the elephant Monster never declared `CanAttack` (parity audit 2026-06-12) |
| jump-map miss (`monster_usage.cpp`) | **fixed proactively 2026-06-12** — `act_elephant_jump_start` was already `actt_dash`, but the jump rows were the same front+none-only template; expanded to the 45-row / 9-direction total table (same edit as the spider's) |
| mounted-death Die-path AV | **covered** since 2026-11-08: Patch47 keys on `CreatureMounts.IsCreatureMount`, so a mahout and a dying elephant take the dismount-before-death path too. The code is present; the elephant sever has never run in a battle |

**Owed:** an elephant battle on 1.4.6 (charge + melee + mahout deaths). Not fielded since the
bump as of 2026-06-12.

## v1.4.8 exposure (2026-08-10) — zero rein attributes; mounted-death test owed

Steam bumped the engine 1.4.7 → 1.4.8 on 2026-08-10. TAOM compiles against it with no errors and
no patch-target or GameModel signature moved. One **UNVERIFIED** data exposure is open, and it is
not C#:

`lotr_monster_elephant.xml` declares **0 of the 12 rein attributes** the engine reads, while being
`Mountable="true"` (`family_type="10"`) — the repo snapshot at
[`elephant/lotr_monster_elephant.xml`](elephant/lotr_monster_elephant.xml) matches the live file apart from `action_set` and `monster_usage` (live: `as_elephant` and `elephant`; copy: `as_war_elephant` and `war_elephant`); the rein attributes are absent from both.
Every vanilla `Mountable` monster carries all twelve: `horse`/`camel`/`mule` declare them and
`horse_2` inherits them via `base_monster`. v1.4.8 fixed a "horse rein visual bug when a mounted
agent died" — native, no managed diff, in a path that runs on **mounted-agent death**
([v1.4.8-impact.md](../migration/v1.4.8-impact.md) row N7). The shape came from upstream: ADOD_Beasts's
own `elephant` Monster (`ADOD_Beasts/ModuleData/adod_beasts.xml`) is also `Mountable`
with zero rein attributes.

**No crash is predicted.** Nothing offline settles it, and `tools/audit_mount_parity.py` has no rein
check (zero occurrences of "rein"; it always exits 0), so this will not surface from tooling.
**Owed:** a battle where a *ridden* elephant is killed, and where a mahout dies while mounted. Since 2026-11-08 Patch47 dismounts first, so on the `Agent.Die` route this pass tests the sever, not the native mounted branches. Full
measured table + the authoring contract:
[creature-mount-authoring.md](../ai-includes/creature-mount-authoring.md) "The rein-attribute
invariant".

## Collision (2026-09-18): the body capsule fitted, the per-bone hit capsules measured

Players reported the elephant's collision as too small. An elephant has two collision layers, and they answer
different complaints:

- **Body capsule** (`<Capsules><body_capsule>` in `lotr_monster_elephant.xml`): what other agents bump into and
  path around. It was radius 0.9 from y -2.57 to +1.8 (0.6 to 2.4 m high), which left the head, trunk, tusks and
  rump outside it. Measured from `adod_elephant.fbx`: body 2.05 m wide, tail at y -3.0, armour and tusks at y +2.38
  (head at engine +y). **Now radius 1.05, `pos1="0, 1.33, 1.65"`, `pos2="0, -1.95, 1.65"`**: ends at +2.38 and
  -3.0, 0.6 to 2.7 m high, about 1.4x the old footprint. Live Armory file backed up as
  `lotr_monster_elephant.xml.bak-capsulefit-20260918-162601`; the repo reference copy matches.
  **Keep the top under 3.2 m.** The howdah keeps its root, and with it the physics floor just under the root, a fixed distance above the live spine every tick
  (`HowdahSeatMotion.RootAboveFeetFromSpine`, 3.2 m above the feet in the rest pose at 1.0x and scaled by `ElephantConfig.AuthoredScale`; `HowdahHeightAboveGround` is the fallback, both applied in `TaomHowdahMachine.RepositionToFixedOffset`), and a floor inside the
  capsule is the leading, unconfirmed slide mechanism ("Slide root-cause isolation" above: the ladder confirmed two
  sources, not the mechanism). Doubling the radius to 1.8, the first
  request, would have put the top at 3.3 to 4.2 m and enclosed the floor, so it was reverted before any test.
- **Per-bone hit capsules** (`elephant_skeleton` in `Assets/creature/elephant/mesh/adod_elephant_geo.tpac`): what
  weapons and arrows hit (inferred: the bodies' `BodyType` zones match the engine's `BoneBodyPartType`, which a
  blow reads for its armour zone; the collision smoke confirms). Each bone also has a separate *ragdoll* capsule,
  by its name only the corpse's physics after death, so the "maybe ragdoll too" half of the request should change
  nothing a player can hit. 41 of the 60 hit capsules
  were the Kit's defaults (a rod along the bone, radius about a ninth of its length): the neck 0.03 to 0.05 m wide
  inside 0.6 m of neck, 29 trunk bones at 0.01 to 0.02 m, and only 48% of the skin inside any hit capsule. **Refit to
  the mesh and patched into the package 2026-09-18** (the Kit must load the module once to re-cook the package's
  `.rdc`; owed, and whether the client reads the bodies from the tpac or the `.rdc` is unverified) with `tools/skeleton_hit_capsules.py` (method, fit rules and format:
  `docs/reference/bannerlord-skeleton-authoring.md` "Hit capsules"): 32 capsules refit, 28 kept, 98.2% of the skin
  inside a hit capsule, none standing more than 20 cm proud of it.

  | Bone | Hit radius before | After |
  |---|---|---|
  | `Neck_06` / `Neck1_07` | 0.047 / 0.028 | 0.81 / 0.48 |
  | `Pelvis_03` / `Spine_04` / `Spine1_05` | 0.46 / 0.93 / 0.69 | 0.45 / 0.97 / 0.79, each re-centred on its own skin (the old `Spine_04` stood 0.6 m above the back) |
  | `Head_08` | 0.67 | 0.50, re-centred (its old capsule covered 27% of the head) |
  | `R/L UpperArm`, `Forearm`, `Hand` (front legs) | 0.34 / 0.30, 0.25, 0.25 | 0.38 / 0.37, 0.32, 0.31 |
  | `L/R Thigh`, `Calf`, `Foot` (hind legs) | 0.33 / 0.34, 0.25, 0.25 | 0.53, 0.31, 0.27 |
  | ears, trunk, tail (14 bones refit) | 0.01 to 0.04 | 0.07 to 0.32 (the trunk's root bone is the 0.32) |

  Per region, read back from the patched file: legs 99.9%, body and head 97.1%, trunk 93.1%, ears 99.5%, tail
  100%. The 28 kept bodies own under 15 skin vertices each (nine bones of one trunk chain, all 14 of the duplicate
  chain, both clavicles, three tail bones); no uncovered vertex is more than 5 cm from a capsule. Backup beside the package:
  `adod_elephant_geo.tpac.bak-hitcapsules-20260918-170039`. The Mumakil shares this skeleton (scaled 3x), so it gets
  the fit too.

**The capsules survived a Kit re-import (2026-09-25).** The Armoury LOD pass added LOD1 to LOD5 to the elephant's
body and armour and Mike re-imported the FBX, which regenerates the package's skeleton. Compared decompressed
against the pre-import backup, both skeleton segments (bones, then capsules, bodies and ragdoll) are byte-identical.
Check again after any future re-import ([armory-guide.md](../reference/armory-guide.md) "LODs in the FBX sources").

**New body, same capsules (2026-09-29).** KEYforce's `sk_elephant_basemesh_a` replaced ADOD's `elephant_mesh` as the
visible body. The capsules live on `elephant_skeleton` in `adod_elephant_geo.tpac`, which did not change, so the new
body inherits them, but they were fitted to ADOD's skin. How well they hug the new mesh is unmeasured: the #624 strike
and walk-into test is owed on the new body, and a refit would re-run `tools/skeleton_hit_capsules.py` against it.

## Open items

- [ ] **Do the eight attack clips animate?** (2026-09-18) `elephant_attack_1..4` and `elephant_rider_attack_1..4`
      (ADOD_Beasts-derived) are the only TAOM creature clips whose `UnknownUInt2` is 2, "play the clip's own motion
      segment", and none carries one (`docs/reference/bannerlord-animation-clip-flags.md` "A clip can carry its own
      motion"). In the next battle, watch whether the trample and tusk attacks and the rider's attacks visibly play.
      If not, try the field at 0 so they play their masters, as an experiment with a backup: the 0/2 rule is the
      handoff's 1.4.6 measurement on a field TpacTool calls unknown (a Kit re-save of the clip, or a same-size
      metadata patch plus `tools/tpac_fix_item_checksums.py`).
- [ ] **Collision smoke** (2026-09-18): load LOTRLOME_Armory in the Kit once (re-cooks the patched package's `.rdc`),
      then a Custom Battle: swing at and shoot the neck, legs and haunches (hits should land where the skin is), and
      walk infantry into the elephant (the body capsule). Both halves are applied but untested in game. The body
      capsule's top must stay under the howdah floor (3.2 m).

- [x] Fold in the exact recipe + ADOD_Beasts code/NativeHook verdict from the deep-dive workflow. *(done 2026-06-05)*
- [x] Capture ADOD_Beasts's `elephant_skeleton` bone roster as the match reference (60 bones — see "Verified bone roster" above). *(done 2026-06-05)*
- [x] **Verify our FBX rig matches ADOD_Beasts's `elephant_skeleton` bone-for-bone** — DONE (2026-06-05, Blender diff:
      identical 60 bones, same order).
- [x] **Rename the armature → `elephant_skeleton` + body mesh → `elephant_mesh`, re-export `elephant_harad_armor_01.fbx`**
      — DONE (2026-06-05; verified 60 LimbNodes / 0 leaf bones / 11 meshes via `extract_fbx_bones.js`; original backed up).
      **Ready to import into the Modding Kit.** Remaining: re-confirm the rig in the Kit after the tpac compile.
- [x] Scaffold the `Main/Features/Elephant/` service core (clone of `Main/Features/Warg/`) — `IElephantAttackService`
      via the warg `CustomAttack` path + 19 unit tests. *(done 2026-06-05, build green)*
- [x] **C# trample + mission behavior + IoC/SubModule wiring** — DONE (2026-06-05, 1-for-1 ADOD_Beasts port on v1.4.5, build green; 11 service tests).
- [x] **Mount-lock** (`CanAgentRideMount=false` + `MountDifficulty=999`) folded into `TaomAgentStatCalculateModel` — DONE (2026-06-05).
- [x] **Mesh + skeleton imported** to `LOTRLOME_Armory/Assets/creature/elephant/` — DONE (2026-06-05, by the project owner).
- [x] **Monster + Horse Item** (`taom_war_elephant`) deployed into LOTRLOME_Armory — DONE (2026-06-06). `lotr_monster_elephant.xml` + `taom_war_elephant` Item in `LOTRAOM_horses.xml` + SubModule.xml registrations.
- [x] **Action-set deployed self-contained** in LOTRLOME_Armory — DONE (2026-06-08). ADOD_Beasts's `as_elephant` / `as_elephant_town_and_village` / `as_elephant_map` merged into `LOTRLOME_Armory/ModuleData/action_sets.xml` (single `soln_action_sets` entry in `project.mbproj`). Two deployment crashes fixed (see "Action-sets deployment crash history" above).
- [x] **In-game battle smoke test** — CONFIRMED (2026-06-08). Multiple war elephants with Harad riders spawned, rendered, and fought correctly in battle. ADOD_Beasts NOT in load order.
- [ ] **Battle-test a ridden elephant death + a mounted mahout death on the current engine (v1.5.7; the v1.4.8 test never ran)**: the Monster declares zero rein attributes while being `Mountable`, and v1.4.8 changed the native rein path that runs on mounted-agent death. UNVERIFIED; no tool gates it; no elephant died in the 2026-09-29 battles. See "v1.4.8 exposure" above.
- [x] Revert the **TEMP** `Horse`-slot entry in `Main/_Module/ModuleData/troops/troops_harad.xml`: gone (the dedicated `harad_elephant_rider` replaced it on 2026-06-10; no `TEMP-ELEPHANT-TEST` marker remains, checked 2026-09-29).
- [ ] Author a **TAOM-owned action-set** `as_war_elephant` (rename from `as_elephant`, bind TAOM-authored clip names) to make the action-set fully TAOM-authored (currently uses ADOD_Beasts ids / clip names verbatim).
- [ ] **Build the elephant animations on our FBX** (Blender → Modding-Kit compile) — TAOM-owned, NOT ADOD_Beasts's 1.2.12 clips. Gating seam for the rename to `as_war_elephant`.
- [x] Author the Harad rider troop + recruitment: DONE (2026-06-10). `harad_elephant_rider` (level 51, `Culture.aserai`, `default_group="Cavalry"`) was recruitable ONLY by `clan_aserai_1` (Ayerikkä) at weight 1. Since 2026-10-15 the rider is in no pool and no party template: players buy it from the Elite Emissary, and no AI party fields it (Mike, 2026-10-15: nobody recruits it). The TEMP `harad_militia` Horse-slot test entry was replaced by this dedicated troop. Remaining rider polish: rider skills left at pre-level-51 values. Update `factions.json` if the war elephant becomes a Harad identity element.
- [x] Tune damage after in-game testing — DONE (2026-06-15): replaced ADOD_Beasts's fixed ~20 with TAOM per-kind randomized bands (trample 50-100, tusk 50-75, ×0.25 on shield block); gates unchanged. Also swapped the rider's primary spear (`eastern_spear_4_t4`) for a 2nd `bodkin_arrows_b` quiver so the mounted archer fires at ground targets instead of melee-swinging into air.
- [x] **Re-enable howdah crew (slide source #1): ON since 2026-09-19 (#627, Mike)**, for the howdah harness only
      (since 2026-09-29, all three howdahs: `ElephantConfig.HowdahHarnessStringIds`),
      queued from `OnAgentBuild` to the next `OnMissionTick` (#595), one `HowdahCrewAgentOrigin` per archer. The first
      crew run with the elephants moving settles whether the slide is gone. History: crew spawn was disabled (`TrySpawnHowdahCrew` call
      commented in `ElephantMissionBehavior.TryInstantiateHowdah`). Re-enable once the crew stand clear of the
      elephant's capsule. `Agent.SetAgentExcludeStateForFaceGroupId` is NOT that fix: it is a navmesh pathing
      exclusion (corrected 2026-09-18, "Slide root-cause isolation"). The War Sails research of 2026-09-18
      covers the redesign.
- [ ] **DEFERRED — re-enable spine bone-tracking (slide source #2).** Disabled (`TryRepositionToBone` branch
      commented in `TaomHowdahMachine.RepositionToElephant`; fixed-offset only). Re-enable with a floor-physics fix —
      drop the `bo_empire_keep_a_door_top` collision (archers are teleported, don't need a physical floor) or raise
      the bone frame so the floor clears the elephant capsule. See "Slide root-cause isolation".
- [ ] **Fix the fixed-offset fallback (`RepositionToFixedOffset`)** — it places the howdah at the elephant's *legs*,
      not its back (surfaced during the slide ladder when bone-tracking was off). It was harmless without crew (crew are back since 2026-09-19), but it is
      the build-time + bone-failure safety path and must position correctly before crew are re-enabled.
      **Likely resolved by the 2026-09-18 rebuild (#627):** the root sits at feet + 3.2 m and the floor child is fitted
      0.8 m behind it at 3.15 m, the measured elite deck. The layout dump's `floorOrigin` and `floorClearance` confirm it
      in the smoke below.
- [x] **Rails on the howdah prefab** (2026-09-18, now `taom_howdah_platform.xml`): the prefab was rebuilt on the siege-tower and ship pattern
      (`elephant/howdah-ship-research-2026-09-18.md`): four `bo_barrier` rails scaled (width, 1, 1.1) and flagged
      `barrier` + `moveable`, a floor fitted to the elite howdah's measured deck, no rails, two crew frames tagged
      `taom_howdah_crew`. Pinned by `HowdahPrefabTests`. The ADOD_Beasts cage it replaced scaled `bo_barrier`'s
      zero-thickness axis, so its walls were 1 m tall, not 20 m.
- [x] **`TranslateUser`**: superseded (2026-09-18). The seats already carry `TranslateUser="true"` (the item above
      said false, which was stale), and the ship model replaces seats with crew frames held by a detachment
      (`elephant/howdah-ship-research-2026-09-18.md`, step 3). The row is honoured but redundant: a script
      `<variable>` does set a readonly field, and `StandingPoint.TranslateUser` already defaults to true, so the rebuilt
      prefab keeps only `AutoSheathWeapons="false"` on its seats (2026-09-19).
- [ ] **Howdah smoke after the move and rename (#627).** Restart the game (and the Kit), then:
      1. `rgl_log` shows `Loading xml file: $BASE/Modules/LOTRLOME_Armory/Prefabs/taom_howdah_platform.xml.` and no
         `Modules/TAOM/Prefabs` line.
      2. The TAOM log (`Logs/taom_debug_<timestamp>.log`) shows `[Howdah] config: ... loaded=True` at mission start.
      3. Custom Battle with a harad elephant rider (one of the three howdahs since 2026-09-29; the elite one from 2026-09-19): `[Elephant] Howdah instantiated for rider=`
         naming `[Howdah#1]`, then a `layout summary` with `seats=2`, `moveable=1` and a positive `floorClearance`
         (about 0.35 at the floor origin), then a `status` line every 5 s. No `not found`, no `layout:` WARN.
      4. Research doc step 1: turn on one slide source and watch `carriedV` in the status lines while the elephant
         walks and turns; a slide shows as `realV` well above `legsV`.
      **First run, 2026-09-19 14:14 (Custom Battle, `taom_mordor_battle_black_gates_forceatmo`, two harad elephants):**
      steps 1 to 3 PASS. `rgl_log` loads `LOTRLOME_Armory/Prefabs/taom_howdah_platform.xml` (no TAOM copy, no
      `Could not find prefab`); `config: ... loaded=True`; `[Howdah#1]` and `[Howdah#2]` each report 9 children,
      `moveable=1`, `crewFrames=2`, `seats=2`, `floorClearance=0.434` (0.349 before 2026-09-22; the field measures to the floor's ORIGIN, which rose 0.085 m when the body was thinned with its top held at 3.15 m, so the deck itself did not move), the root exactly 3.20 m above the feet and the
      floor 0.79 m behind it; drift 0.000 throughout. Step 4 NOT yet measured: elephant #1 never moved, #2 walked once
      (realV 1.00, legsV 1.01, carriedV 0.11, so its legs account for the motion) then stood. The game was closed
      mid-battle (no crash bundle, no engine error), so no `summary` line. Next run: order the elephants to move and
      turn, and let the battle end. `flags=` prints `AfterAddFlags, None` and crew frames print `BodyOwnerNone`: those
      are the enum's zero-valued names, cosmetic. Channel-0 `action=act_none` shows between idle clips and once while
      walking; worth watching against the June act_none locomotion bug, not a finding from one line.
- [ ] **Crew follow-ups (#627 delta review):** crew kills count as Field Commission merit for `harad_howdah_crew` when the
      player's own party fields a howdah elephant (`FieldCommissionMissionLogic` accepts the mahout's party); Mike
      decided on 2026-09-30 to keep that. Refuge damage reduction (#507) reaches the crew since #741
      (`RefugeDamageHooks` reads the party through `BattleCombatant`, which the crew origin forwards to the mahout's),
      and the elephant itself (a mount hit counts for its rider's party). The in-game check, with the refuge's own
      party fielding the elephant, is owed. The Armory mirror
      (`E:\repos\lotraom-assets`) is Mike's to sync (2026-09-22): a session edits the live Armory only.
- [ ] **Package the Armory in the same release** as the TAOM build that asks for `taom_howdah_platform` and the rider's
      three howdahs (`sk_elephant_armor_howdah_med`, `_heavy`, `_elite`; #627, 2026-09-29): players get the Armory only
      from Mike's editor package. A TAOM build without it warns at mission start (`[Howdah] prefab '...' is not loaded`, the `PrefabExists` check in `ElephantMissionBehavior`) and spawns no platform, and a rider whose
      howdah item is missing spawns on a bare elephant with no platform or crew (seen 2026-09-29 while the two new
      items were not yet in the Armory).
- [ ] **Mike's editor fit (offered 2026-09-19).** Fit the platform on the elephant in the Kit, then copy the live file
      over the snapshot and re-derive `HowdahPrefabTests`' constants from it. Open the Kit with TAOM loaded so the
      two script classes resolve, and expect the Kit to rewrite the file (the header comment included).
- [x] **Crew count** (Mike, 2026-09-19): four 0.37 m capsules do not fit the 1.4 m deck clear (side by side 0.70 m
      apart, 0.74 m needed); three do. Settled at two: the prefab has two crew frames in a line, and every howdah
      force-spawns two archers (the crew smoke of 2026-09-20 and the 91 howdahs of 2026-09-29).
- [ ] **Review follow-ups (#627, pre-existing code, no separate issue):** split the platform half of
      the howdah spawn out of `ElephantMissionBehavior` (246 lines on 2026-09-29; 238 when the crew half moved to `HowdahCrewSpawner` on
      2026-09-19) and the bone path out of `TaomHowdahMachine` (376 on 2026-09-29), both over ADR-002's 150; promote the scratch physics-shape dumper into `tools/`. Detail:
      `docs/reviews/rca-howdah-prefab-review-2026-09-19.md`.
- [x] **Bind the elite howdah mesh to an item** (2026-09-19, #627): the Armory HorseHarness `sk_elephant_armor_howdah_elite`
      (a clone of `sk_elephant_armor_a` on `sk_hd_elep_armor_howdah_elite_a`, which carries the elite armour and the
      howdah), named in English and 12 languages; the Harad elephant rider wears it. An APPLIED EDIT in the snapshot
      README records it; `HowdahHarnessItemTests` gates it. (Superseded 2026-09-29: the six KEYforce harnesses in the
      table at the top; `sk_elephant_armor_a` is the medium plain armour, and no plain armour gets a platform.)
- [x] **Crew smoke** DONE 2026-09-20: two archers on the visible howdah, `crew force-spawned: 2 archer(s)` and
      `seated=2/2`, and they shoot, standing and moving. Still owed below: the three runs nobody has made.
- [ ] **Crew smoke, the runs still owed.** A SIEGE or deployment-enabled field battle (not plain Custom Battle),
      reading the `[Howdah#n] status` lines emitted BEFORE deployment ends: that is the window where the engine sets
      `Mission.IsTeleportingAgents`, and it is what would catch a regression of the `hasValidZ` fix. A CAMPAIGN battle,
      which is the only place `HowdahCrewAgentOrigin`'s party accounting can be checked at all (a crew death must not
      cost the party an Elephant Rider). And a crewed elephant KILLED mid-battle, watching the released archers
      advance and defend themselves, which is what the behaviour-curve restore exists for. Original notes: order the elephants to move and turn and read `carriedV`; kill one archer and
      confirm the battle goes on and the party's Elephant Rider count is unchanged (the F1 fix); let the battle end so
      `summary` prints.

## Migrated notes (from CLAUDE.md, 2026-07-12)

- **GitHub issue: #278** tracks the War Elephant feature.
- The per-agent behavior tree attaches inside `ElephantMissionBehavior` via **`BTRegister`** (no new IoC registration — nodes resolve the service lazily through `ElephantCombat.Profile`).
- The howdah prefab (the `taom_howdah_agent.xml` referenced in the older sections of this doc) lives in
  **`LOTRLOME_Armory/Prefabs/taom_howdah_platform.xml`**, beside the elephant's Monster, meshes and clips. It moved there
  from `Main/_Module/Prefabs/` on 2026-09-18 and was renamed on 2026-09-19 (#627): TAOM installs from v2.0.22 to
  v2.0.30 keep a `taom_howdah_agent` in `Modules/TAOM/Prefabs`, and two prefabs of one name have no defined winner.
  The Armory loads its `Prefabs/` folder with no SubModule row; `ElephantMissionBehavior` instantiates
  `ElephantConfig.HowdahPrefabName`. The repo copy is the snapshot `docs/reference/lotrlome-armory-snapshot/Prefabs/taom_howdah_platform.xml`
  (LF, pinned in `.gitattributes`); `HowdahPrefabTests` fails if the live copy differs from it (naming the newer copy),
  if the TAOM module (repo or deployed) carries it, or if any other installed module declares the same name. The
  build's deploy is additive, so the old `Modules/TAOM/Prefabs` copy was deleted by hand.

## Reading the howdah log (#627)

The howdah writes to the TAOM log, `Logs/taom_debug_<timestamp>.log` in the game's user folder (30 files kept; the `[Howdah]` INFO
lines are not a durable tag, so the writer thread flushes them within about a third of a second and a hard crash can
lose the last fraction of a second). A slide or a missing howdah is not a crash, so no crash
bundle is written: ask for that log file. MCM `Battle Tactics/Howdah Diagnostics` (on by default while the platform is
tested) gates the lines marked (toggle); the rest always log.

| Grep | When | What it tells you |
|---|---|---|
| `[Howdah] prefab '...' is not loaded` | mission start, WARN, always | no module ships `taom_howdah_platform`: the Armory package is old or missing |
| `[Howdah] config:` | mission start (toggle) | prefab loaded or not, the trigger harnesses (`triggers=` lists the three howdahs), height, bone tracking and crew spawn state |
| `[Howdah] rider ... no howdah` | each elephant rider that builds (toggle) | the harness it wore, against the triggers; `'none'` means the slot was empty, which is also what a roster naming an item the Armory lacks produces, or one naming an item that does not fit the harness slot (that case also asserts "does not fit to slot", `Equipment.DeserializeNode`) |
| `[Elephant] Howdah instantiated for rider=... as [Howdah#n]` | each howdah, always | the serial every later line carries, the elephant's name and index, the harness, the side |
| `[Howdah#n] layout child[i]` / `layout summary` | first live tick (toggle) | what the engine actually loaded: children, tags, body flags (`Moveable`), positions, seats, the elephant capsule and the floor's clearance over it |
| `[Howdah#n] layout:` WARN | first live tick | no seats loaded, no floor child (an old prefab under the new name?), or the floor inside the capsule |
| `[Howdah#n] status` | every 5 s (toggle) | `realV` (how the elephant actually moved) against `legsV` (what its legs produced); `carriedV` is the gap, the slide signal. `drift` (the entity moved between frames by something other than the machine), `floorClearance`, `path` (`spine-height` live, `fixed-offset` before that or on a bad read, `bone` if bone tracking is on), seats taken, `formation=<index>(n/seated)` and `detached=n/seated`, the elephant's action, then one block per seat |
| a seat block in `status` | every 5 s (toggle) | `seatN=<body action>/<upper-body action>@<gap to its frame>` then `mr=` (`Agent.MissileRangeAdjusted`: 0 means the engine thinks this archer can reach nothing), `fire=` (0 FireAtWill, 1 HoldYourFire), `prog=` (highest upper-body action progress seen) and `restarts=` (times that progress went backwards, so a draw being reset every frame shows as a count climbing with the frame rate), `shots=` (arrows this archer actually loosed, counted from the engine's missile-fired callback, since 2026-09-22: `prog` latches at 1.00 after the first completed draw and cannot tell a shot from a re-nock, so read `shots` against `restarts`: both climbing is an archer shooting, restarts climbing with shots flat is the re-nock loop), `ammo=` (ranged weapon WITH ammunition), `tgt=` (the engine gave this archer a target) and `nav=` (the navmesh face under its feet) |
| `[Howdah#n] Bone tracking:` | once, when bone tracking falls back | no skeleton yet, or the anchor bone index out of range |
| `[Howdah#n] summary` | mission end (toggle) | live ticks (0 = never ticked with a live elephant), samples, minimum clearance, maximum drift and carried speed |
| `[Howdah#n] crew queued` / `no crew:` | each howdah (toggle) | every howdah queues its crew; `no crew:` now means only that crew spawn is disabled (`CrewSpawnEnabled`) |
| `[Howdah#n] crew spawn:` / `Spawning crew` / `crew force-spawned: N archer(s)` | next mission tick, always | the crew spawn, one line per archer with its position |
| `[Howdah#n] crew not spawned:` | next mission tick, always | the elephant or mahout was gone by the tick, or the mahout had no origin |
| `[Howdah#n] crew spawn failed:` / `crew character '...' not found` / `no available seats` | next mission tick, always | an exception in the spawn, `harad_howdah_crew` missing from the data, or every seat already taken |
| `[Howdah#n] crew stopped at the engine's N-agent limit` | next mission tick, once per mission | `AllAgents.Count` reached the engine's limit (`CrewAgentBudget.HasRoom`, #1107). That seat and the rest of this howdah's seats stay empty; a howdah drained later gets a crew if a slot is free |

**What the crew do and do not count for** (verified on the 1.5.3 engine, #627 delta review). The crew are the
elephant's crew, not roster troops. The scoreboard lists them under the mahout's party as Howdah Archers (`harad_howdah_crew`) (one built per
crew frame, two today, then a dead tick each), which is display only: a crew death removes nobody from the party roster, gives no XP, and
does not count toward the side's losses. A side whose last roster troop falls is beaten even with live crew on an
elephant, and its crew are released at mission end. An enemy that kills a crew archer still earns its XP. When the
player's own party fields a howdah elephant, crew kills also count as Field Commission merit for `harad_howdah_crew`
(`FieldCommissionMissionLogic` accepts the mahout's party); decide if that is wanted. Refuge damage reduction
(#507) reaches the crew of a refuge's party (#741): `RefugeDamageHooks` reads the victim's party through
`BattleCombatant`, which `HowdahCrewAgentOrigin` forwards to the mahout's origin; a hit on the elephant counts for
its mahout's party.

The engine reads happen in `HowdahDiagnosticsReporter`; the arithmetic (clearance, drift, NaN handling, the 5 s clock,
the summary extremes) is in `HowdahDiagnostics`, `HowdahSampleClock` and `HowdahRunStats`, unit-tested.

### What the crew tests cost us, and the three engine rules they bought (2026-09-19/20, #627)

Crew spawn went back on for the first time since June, and three battles found three separate engine behaviours.
None of them logged anything on its own; each was found by measuring.

**1. A standing point that still holds an agent hangs the end of the mission.** `UsableMissionObject`'s
`IsDeactivated` setter runs `while (HasAIMovingTo) { MovingAgent.StopUsingGameObject(); }`
(UsableMissionObject.cs:129-133), and `UsableMachine.OnMissionEnded` sets exactly that on every standing point. The
seat registers its archer with `AddMovingAgent` and never calls `AIMoveToGameObjectEnable`, because that native path
sends agents climbing after a seat the navmesh cannot reach, so `StopUsingGameObject` has nothing to unwind and the
loop never exits. Symptom: the mission tick stops dead, the frame rate stays high, memory stays flat, no crash, no log
line. It only fires when a battle ENDS with a seat occupied, which is why the platform-only runs never saw it. Both
`TaomHowdahMachine.OnMissionEnded` and the seat's own now empty the seats before vanilla deactivates them, and
`HowdahSeatReleaseTests` pins that plus the `AddMovingAgent` registration the guard exists for. The same shape sits in
vanilla's `UsableMissionObject.OnUse`, so any future TAOM standing point that seats agents this way needs the same care.
Found from a hang dump (`procdump -ma` while the game was still frozen, then WinDbgX; see the
[hang-dump recipe](../../CLAUDE.md) and `E:\taom-dumps\`), not from reading code: two review passes over the managed
rout and battle-over paths had found nothing.

**2. A null `Formation` silently tells the engine an archer can reach nothing.** `Agent.MissileRangeAdjusted`
(Agent.cs:764) resolves through `GetMissileRangeWithHeightDifference` (Agent.cs:5444-5450), which returns `0f` whenever
`Formation` is null. The seat used to null the formation to stop the "walk to your ground slot" order. It now KEEPS the
formation: the crew are ordinary arranged members of their side's Ranged formation all battle, and the scripted
position below is what holds them on the seat. Measured after: `mr=75.2` per seat, where it had been an archer that
never shot. (Vanilla's trio for a machine user, `Formation.DetachUnit` plus `agent.Detachment = machine` plus
`SetDetachmentWeight(1f)`, was tried first and dropped in the same build as three other changes, so it was never
isolated as a cause of anything. It is simply not needed once the scripted position holds the archer.)

**3. Detaching an agent all but deletes its ranged behaviour.** `Formation.DetachUnit` ends with
`SetBehaviorValueSet(BehaviorValueSet.DefaultDetached)`, and that set keeps Melee at (8, 7, 4, 20, 1) while cutting
Ranged to (0.02, 7, 0.04, 20, 0.03), about a hundredth of Melee at every distance (HumanAIComponent.cs:770-777). It is
tuned for loose skirmishers who carry a sword; a bow-only crew archer chased a melee stance it had no weapon for, which
showed as `act_unequip_bow_back` cycling. The seat now overrides three curves through `OverrideBehaviorParams` (Ranged
back to vanilla's Default row, Melee and GoToPos flat zero) and reasserts them twice a second, because
`RefreshBehaviorValues` re-stamps `DefaultDetached` on a detached agent every time its formation re-applies a movement
order. The numbers and the reasoning are in `HowdahCrewBehaviourCurves`, pinned by tests.

**Placement: measure the walls, not the deck.** Two errors in a row. The deck's centre was first taken from the FACE
CENTRES of the mesh's upward faces, which for a grid of quads is not the centre of the deck, and the platform sat
0.34 m too far forward. Corrected from true vertex extents (deck x -0.68 to 0.68, y -2.026 to -0.270, centre 1.148 m
behind the elephant's origin), the front pair STILL stood outside, because the deck is not the constraint: the walls
are. Their inner faces are at x -0.63 and 0.63 and y -1.98 and -0.50, so the interior is 1.26 by 1.48 m and the deck
juts about 0.17 m ahead of the front wall. Two 0.37 m capsules side by side need 1.48 m of width, so the deck holds exactly
two, one behind the other at (0, -0.850) and (0, -1.630), 0.78 m apart. Three were tried first, at (0, -0.950) and
(+-0.240, -1.580); that back pair is 0.48 m apart and would fail the spacing gate.

**4. The archers walked toward a firing position they could never reach.** With the range gate open and the ranged
curve restored they held the bow and played `act_reload_bow_right` forever. Measured with the elephant standing still,
each archer's own locomotion read 3.18 m/s: its ranged behaviour was walking it to a shooting position it can never
arrive at. Zeroing `Agent.MovementInputVector` did nothing, because the agent's AI tick runs on the asynchronous
thread and writes the input again after the mission tick does. The seat now sets a scripted position at the seat
itself every tick (`Agent.SetScriptedPosition`, `DoNotRun`, and deliberately NOT `NoAttack`, which is the flag that
would silence the bow and the reason this seat avoids `UseGameObject`). Legs then read 0.00.
**Superseded 2026-11-19 (#1482):** in a battle at 1x game speed an archer with this scripted position still walked
(0.95 m/s on its own legs with the elephant still). The seat sets no scripted position now; see gate 5.

**5. Our own teleport was the last gate, and the largest.** A seated archer settles about 0.10 m from its frame and
the seat corrected that EVERY frame. The engine reads position deltas as real movement, so each archer reported
**30 m/s** with its elephant motionless and its legs stopped, and nothing in this engine completes a bow draw at that
speed: the draw stalled at 85 percent of its action and re-nocked about once a second, at every range, moving or
stopped, for nine rounds. A deadband wider than the settle (`ElephantConfig.HowdahSeatDeadbandMetres` = 0.15,
gated by the NaN-safe `HowdahSeatMotion.ShouldCorrect`) leaves a resting archer alone. Measured immediately after:
velocity 0.00 standing and 5.2 to 5.8 m/s walking (the elephant's own speed), action progress 1.00, one restart in a
whole battle, and the crew shoot, including from a moving elephant.

**Gate 5 superseded 2026-11-19 (#1482).** At 1x game speed the deadband did not hold. The archer walked to the
0.15 m band and the seat teleported it back about 16 times a second, every reload restart had a teleport inside
it, and it loosed nothing. The seat now holds the archer with the engine's position lock (`Agent.SetTargetPosition`
every tick) and attaches it to the platform (`Agent.SetForceAttachedEntity`). It never calls `SetTargetZ`: that puts
the archer in the NoPhysics movement mode, and the mumakil archers measured in that mode loosed no arrow. It teleports only an archer more than 3 m
from its seat (`HowdahSeatMotion.SeatRescueMetres`), and on release it clears the attachment and the target frame.
The deadband constant is deleted. The hold was measured on the mumakil ([mumakil.md](mumakil.md), "How the crew are
held"): within 0.12 m of the seat at up to 5 m/s, with no teleport, and 43 to 47 arrows loosed by each archer in
three minutes. The howdah has no navmesh under it, so its floor body alone holds the height.

The howdah's own measurement (2026-11-19, trunk `66b6e4f17`): four unattended Fords of War matches, Gondor
against Harad with an AI on each side, seven crewed elephants in all. Every archer read `mode=Land` and
`step=howdah_floor` in every sample, and no seat made a rescue teleport.

| Run folder under `E:/Temp/fords-runs` | Speed | Shots, front and rear archer | Largest distance from the seat |
|---|---|---|---|
| `20261119-195753` | 1x | 48 and 45 in 3 minutes 40 seconds, the elephant at up to 9.5 m/s | 0.54 m in one period; 0.12 m at the 5 s samples |
| `20261119-202858` | 1x | 8 and 1 (one minute), then 16 and 8 on a second elephant | 0.56 m in one period; 0.09 m at the samples |
| `20261119-204402` | 4x | 19 and 23, then 2 and 2 on a second elephant | 0.65 m in one period; 0.42 m at the samples |
| `20261119-211549` (build `ad1146d55`: the same code, docs added) | 10x | 18 and 35, then 14 and 25 on a second elephant | 1.01 m in one period; 0.78 m at the samples |

`python tools/ingame_verdict.py --issue 1482` reads the checks `taom.crew-seats.howdah-held` and `howdah-shot`
as PASS on these sessions. A custom battle check with pictures exists too (#1503): the `crew_howdah` step of the
command trial ([mumakil.md](mumakil.md#the-crew-steps-of-the-command-trial)). A fifth match with a temporary camera on the crew (`20261119-204912`) gave a
picture of the two archers in the howdah with their bows drawn. One thing is not explained: on the first
elephant of the second run the rear archer loosed 1 arrow in a minute, with a target in every sample, while
the front archer loosed 8. The front archer stands 0.78 m ahead in its line of fire, which may be the
reason; it is not examined. To read a later battle, use the `[Howdah#n] status` fields `shots`, `mode` (it
must read `Land`), `probe=rs/re(rs)/max/lag/off` and `parentRoot`.

**How many archers a platform can carry is decided by CAPSULE SPACING, not deck area.** Two 0.37 m body capsules
closer than 0.74 m overlap, and the engine shoves them apart every frame, against the seat's hold. The howdah interior is 1.26 by 1.48 m, so abreast is impossible (two capsules need 1.48 m of width)
and it holds exactly two, one behind the other, 0.78 m apart. The walls are cosmetic (the rails are deleted and the
harness mesh has no collision), so a 2 cm capsule overrun at the rim is accepted where crowding is not.
`HowdahSeatMotion.FramesAreClear` and `HowdahPrefabTests.CrewFrames_StandFarEnoughApartForTheirCapsules` pin it, and
it is the rule to size the mumakil's decks against.

**What keeping them in the formation costs (data-flow review, F-4).** The crew are ordinary arranged members of the
mahout's side's Ranged formation now, so `Formation.GetAveragePositionOfUnits` counts them: every crewed elephant
drags that formation's average and median position toward the cavalry line by its archers, riding about 4.35 m up at
cavalry speed, and `FormationQuerySystem` reads those for its 30 m ally and enemy queries. Detaching them instead is
not a lever: `DetachUnit` stamps `DefaultDetached` for both the loose and the strict form, and loose-detached units
are still counted. The magnitude is unmeasured. Watch the archer formation's behaviour in a battle with several
crewed elephants before deciding it matters.

**Two rules for anyone changing the platform.** Never add a `DestructableComponent` to the howdah entity, and never
route a howdah through a SiegeWeapon-style controller, without re-reading the hang above: `UsableMachine.Disable` and
`UsableMachine.Deactivate` both end in the same `IsDeactivated` setter. `Disable` is virtual and is now guarded;
`Deactivate` is not virtual and cannot be.

**The route not taken, worth knowing.** ADOD_Beasts locks its howdah archers to an invisible mount (Mike's reading:
"the watermelon"), which is almost certainly why: a rider is bound to its mount's bone and carried natively, so
nobody writes positions per frame and shooting while carried is a case the engine already models (a horse archer).
That is the fallback if the deadband ever proves too coarse, along with the ship route (a deck navmesh attached the
way `SiegeTower.AttachDynamicNavmeshToEntity` does it, SiegeTower.cs:488-501), which would delete the teleport
entirely. Neither was needed. (2026-11-19: the deadband did prove too coarse. The fix was a third route, the engine's
position lock and attachment, #1482.) `nav=0` is NOT evidence of a missing navmesh: the elephant standing on ordinary
terrain reads 0 as well, and face id 0 is walkable.

---

## Changelog

- 2026-11-23 (#1558): the masters of the 20 `war_elephant_*` and `mumakil_*` clips, of ADOD's `elephant_stand_2` and of ADOD's seven unbound gaits key from 0 and close their loops (`tools/elephant_write_masters.py --rekey loop`, GUIDs kept, no record changed). They had keyed 1 to N under sources 0 to N, as ADOD's clips do, so every loop stood on its first key for one key time and the Kit warned once per bone at each cook. `tools/check_gait_stride.py --creature elephant` reads the key range of 37 bound clips. Owed: a person's eye on the gaits after the change. [RCA](../reviews/rca-spider-key-times-slide-capsule-2026-11-23.md).
- 2026-11-20 (#1474): each beast plays its own gait, turn, strafe and idle clips, the mumak on its own action set
  `as_mumakil`. Corrected with them: the backward walk's pace limits, the strafe rows' `Duration`, the trot's pace
  limits and the root height of the ADOD master. Gates: `tools/check_gait_stride.py`,
  `tools/bind_elephant_clips.py --check` ("Locomotion rebuilt from a real elephant walk").
- 2026-11-19 (#1482): the howdah seat holds its archer with the engine's position lock (no height target) and
  attachment, in place of the scripted position and the deadband teleport. One rescue teleport remains, past 3 m,
  and each seat writes `[Check]` lines for held and shot (`taom.crew-seats.howdah-held`, `howdah-shot`) when its
  archer leaves. Measured on the mumakil and, the same day, on the howdah (the table under gate 5).
- 2026-11-06: the trample and tusk (shared `ElephantLikeAttackTasks`, also the war ram, mûmakil, elk and moose): a raised shield now cuts the blow to a quarter and stops the knockdown only when its bearer faces the attacker (`CustomAttacksUtils.ShieldBlocks`, the rule in `TAOM.Core.Combat.ShieldCover`); one held toward another enemy no longer covers a blow from behind ([RCA](../reviews/rca-dwarf-attacks-2026-11-06.md) follow-up).
- 2026-09-29: KEYforce's art. The body is `sk_elephant_basemesh_a`; the harnesses are his six (three plain armours,
  three howdahs on one deck placement), `sk_elephant_armor_a` kept as the medium plain armour. All three howdahs get
  the platform and crew (`ElephantConfig.HowdahHarnessStringIds`, one `HowdahHarness.GetsPlatform` rule); the plain
  armours get none. `harad_elephant_rider` rides one of the three howdahs per roster. Confirmed in game.
- 2026-09-19 (#627): crew spawn back on for the new howdah harness `sk_elephant_armor_howdah_elite` (elite howdah
  mesh, worn by the Harad elephant rider), in `HowdahCrewSpawner`, one `HowdahCrewAgentOrigin` per archer so a crew
  casualty never books the rider; the platform renamed `taom_howdah_platform` and moved to the Armory; the
  `[Howdah#n]` diagnostics log behind MCM. Two deep reviews: `docs/reviews/rca-howdah-prefab-review-2026-09-19.md`.
- 2026-09-18: the elephant's body capsule and per-bone hit capsules fitted to the mesh (#624); the howdah prefab
  rebuilt on the siege-tower and ship pattern.
- 2026-09-13 (#595, Codex review 109): `TaomHowdahStandingPoint` requires slot identity for its own seated rider before
  every teleport and release, and reads the elephant's position only through a handle that still owns its index.
- 2026-09-13 (#595): `TaomHowdahMachine.OnTick` drops `elephantAgent`/`elephantRider`, releases and clears every
  seat the moment the elephant is not alive AND the occupant of its own engine slot (`AgentSlotIdentity`): a dead
  elephant's handle reads its recycled slot, so the platform would follow whatever agent inherited the index.
  When `TrySpawnHowdahCrew` comes back it must NOT be called from `OnAgentBuild` (a nested `Mission.SpawnAgent`
  re-enters the behavior loop mid-dispatch): queue the crew and spawn from `OnMissionTick`.
- 2026-06-19 — War elephant (`harad_elephant_rider`) gated behind a special-resource recruit cost + per-day upkeep.
- 2026-06-15 — Bow-armed rider (spear → second bodkin quiver) + lethal per-kind randomized damage (trample 50-100, tusk 50-75); service tests 16 → 24.
- 2026-06-13 — Idle ear-fan authored + canter/gallop rebuilt as faster ambles from the refined walk (Blender-MCP).
- 2026-06-12 — Walk/run refined + full TAOM-owned locomotion set (trot/walk_backwards/turns/idle) authored on `elephant_skeleton` (Blender-MCP, source-side).
- 2026-06-10 — Behavior-tree-driven AI trample (warg pattern, phase 1) → cooldown-driven attack sequencing with directional tusk swings (BT phase 1.5); slide root-cause isolation; `TaomHowdahMachine._liveTicking` CS0414 fix.
- 2026-10-15: War-elephant rider removed from Ayerikka's clan pool (`clan_aserai_1` has no pool now); players buy it from the Elite Emissary for War Drums.
- 2026-06-10 — War-elephant rider troop raised to level 51, recruitable only by `clan_aserai_1` (Ayerikkä).
- 2026-06-09 — Sealed-package howdah (force-spawned crew, 4 seats, dedicated rider); fixed howdah ground-level archers, ignored commands, and end-of-battle freeze.
- 2026-06-08 — Harad war elephant confirmed in-game; action-sets made self-contained in `LOTRLOME_Armory`; functional howdah seat via vanilla detachment.
- 2026-06-06 — First-pass idle + walk animations authored in Blender (via MCP); howdah crew mechanism documented + clip consolidation underway.
- 2026-06-05 — Harad war-elephant trample + mount-lock C# implemented (ADOD_Beasts behavioral port adapted to v1.4.5).

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/creature-animation-blender-mcp-workflow.md](../ai-includes/creature-animation-blender-mcp-workflow.md)
- [docs/ai-includes/creature-mount-authoring.md](../ai-includes/creature-mount-authoring.md)
- [docs/features/mumakil.md](./mumakil.md)
- [docs/features/spider.md](./spider.md)
- [docs/features/volunteer-recruitment.md](./volunteer-recruitment.md)
- [docs/features/war-ram.md](./war-ram.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/reference/adod-beasts-architecture-and-taom-port.md](../reference/adod-beasts-architecture-and-taom-port.md)
- [docs/reference/bannerlord-animation-clip-flags.md](../reference/bannerlord-animation-clip-flags.md)
- [docs/reference/bannerlord-engine-and-toolchain.md](../reference/bannerlord-engine-and-toolchain.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)
- [docs/reference/lotrlome-armory-snapshot/README.md](../reference/lotrlome-armory-snapshot/README.md)
- [docs/reference/lotrlome-warg-changes.md](../reference/lotrlome-warg-changes.md)
- [docs/research/creature-bandits-roadmap.md](../research/creature-bandits-roadmap.md)
- [docs/reviews/rca-spider-troop-2026-06-04.md](../reviews/rca-spider-troop-2026-06-04.md)

<!-- backlinks-end -->
