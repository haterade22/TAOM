# Troll Skills

## Overview

The mission side of troll combat for the two battle trolls (`cave_troll`, `hill_troll`), added 2026-11-23 on the user's word
after the first in-game test of [Troll Strikes](combat-mechanics.md#troll-strikes). Three things:

1. **Stomp.** A troll's kick is an area attack: the moment the engine starts the kick (the kick key for a player, the AI's
   kick), it is replaced by the whole stomp clip (`act_troll_stomp`), and when the foot lands every enemy within 3 m of it
   takes 30 damage and is knocked down. Nothing cuts the clip before its end, and it cannot restart mid-clip.
2. **Skills.** A Roar (fear: nearby enemies lose morale, the nearest stagger) and three Ground Slams (both fists overhead,
   left fist, right fist: an area knock-down with damage in front of the troll). Each has its own cooldown. AI trolls use
   them by themselves; a player who controls a troll presses the career ability key (V by default).
3. **Block follow-through.** It delivers the blow Troll Strikes owes a blocker whose block was crushed and whom the
   engine's own blow never reached (the rule and its numbers are in combat-mechanics.md; this feature only registers it).

No issue was opened (opening one is public and waits for the maintainer). Seen in game on 2026-11-23 (user, Custom Battle,
`taom_debug_2026-11-23_15-21-04.log`): the stomp's ring floors the men in it (20 to 26 a stomp in a crowd), the two-fisted
slam starts on the key and lands at progress 0.59, and the follow-through fires. The stomp action, the hold and the throw
of that day's second build have not been seen.

## Why This Exists

- **Vanilla behavior:** a kick hits one agent for 1 or 2 damage, and an agent has no skills.
- **TAOM requirement:** the user, 2026-11-23: the kick "becomes a STOMP: when a troll kicks, every enemy within a radius
  (about 3 m) is knocked down and takes damage", and trolls get "ROAR = fear" and "GROUND SLAM x3 variants (overhead with
  both fists, left fist, right fist): area knock-down + damage in front of the troll at the slam impact".
- **Without this feature:** the stomp, roar and slam clips the user made (`key_troll_stomp`, `key_troll_roar`,
  `key_troll_hitground_*`) have nothing that plays them or gives them an effect.

## Architecture

### Design Challenge

- The engine has no area attack for an agent, and an area blow must land on the frame the clip's foot or fist lands.
- The kick is the engine's: its action, its timing and its own one-agent collision are native. A clip bound to a kick-typed
  action must carry a combat parameter, or the engine reads the record before its table and the battle hangs or crashes
  ([dwarf-attacks.md](dwarf-attacks.md), #1499: the function at RVA 0x670270 of the v1.5.7 `TaleWorlds.Native.dll`). That is
  the likely cause of the crash the first build showed when the troll kicked; see "What the Armory must provide".
- The skill actions live in the unversioned `LOTRLOME_Armory`, so a reinstall, or an action set that never bound them
  (the cave troll's today), must switch the skill off cleanly instead of playing nothing.
- The career ability system (the V key and its energy bar) is one ability per career hero and campaign-only
  ([career-system.md](career-system.md)); a troll in a Custom Battle has no career. Race Abilities and Hero Abilities are
  AI-only. So the skills are their own small system and borrow only the career key's binding.

### Solution Approach

One `TaomFeatureModule` with one mission logic, no Harmony patch, no GameModel, no save data.

- `TrollSkillsMissionLogic` (a `MissionLogic`) gates on a combat mission without a multiplayer session
  (`SignatureMissionGate`, so no arena and no tournament), keeps the roster fed (`OnAgentBuild` after the first tick's scan)
  and ticks two runners on the main thread. A throw stands the feature down for the mission.
- `TrollSkillRunner` holds one `TrollSkillState` per troll and, each tick and for each troll this peer owns
  (`CoopMissionOwnership.IsOwnedHere`, slot identity checked first):
  - **the stomp**: it reads the troll's action type on both channels. The tick a `Kick` shows, and when the troll's set
    binds a clip to `stomp.action`, the kick is replaced: `SetActionChannel(0, act_troll_stomp, ignorePriority: true,
    StartFlags)`, and a kick on the upper channel is cleared (`TrollSkillService.ShouldReplaceKick`). The ring lands once,
    when the stomp action's progress reaches `stomp.impactProgress` (`StompStep`). The first build rode the engine's kick
    instead, and the test showed why that cannot look like the stomp: the engine runs its own kick chain
    (`act_kick_right_leg`, then `act_kick_right_leg_hit` within a second) on clips that move the lower body only.
    - **The hold** (`stomp.uninterruptible`): while the clip plays, an attack, block, kick, bash or weapon switch the troll
      starts on the upper channel is cleared each tick, and whatever replaced the clip on channel 0 (the same inputs, a
      skill, the Brute Force smash, a hit reaction) is replaced by the stomp again at the progress it had reached. Death and
      a fall end it; so does 8 s, whatever the clip's length. No skill starts while it plays.
    - **No restart, no loop**: a playing stomp starts no second one, and the kick that started it must be seen to end before
      another kick can (`KickHeld`), so a kick the engine keeps showing cannot retrigger it. The stomp action has no kick
      type, so it is not a kick to this watch.
    - **The engine's own kick blow.** The kick's collision is native and reads the kick action; with the action replaced on
      the tick it shows it should never run. That is not verified, and it cannot be switched off from here. If a kick or
      bash by a stomping troll still lands, `[TrollSkills] The engine's own kick blow by ... still landed` is logged.
    - **Fallback**: a set with no clip for `stomp.action` (the cave troll's today) keeps the engine's kick, and the ring
      lands at `stomp.impactProgress` of the kick action or when the engine moves on to `KickContinue` or `KickHit`,
      whichever comes first (`StompLands`).
  - **a running skill**: once the troll shows the skill's action on channel 0 and its progress reaches the skill's
    `impactProgress`, the ring or the roar is delivered. If the action is replaced first (a hit reaction, a fall), the skill
    ends with no effect; its cooldown was spent at the start.
  - **the AI**: every `ai.decisionIntervalSeconds` an AI troll on foot (not the player's own body, not Exhausted under Combat
    Stamina) roars when at least `ai.roarMinEnemies` stand within `ai.roarTriggerRadius`, and otherwise starts one of the
    ready slams whose ring holds at least `ai.slamMinEnemies`, drawn at random among them.
  - **the player**: when the player controls a troll and presses the career ability key
    (`IAbilityInputAdapter.IsActivationKeyPressed`, rebindable under Options, Keybindings, Action), the movement input picks the
    skill: standing or forward is the two-fisted slam, left and right are that fist, backward is the Roar. A skill on
    cooldown answers with a message that names the seconds left.
- A skill starts with `Agent.SetActionChannel(0, action, ignorePriority: true, StartFlags)`, the Brute Force smash's flags
  (`amf_priority_reload | anf_enforce_all | anf_lock_movement`): above the AI's own attack, kick and parry, below a hit
  reaction and death.
- `TrollAreaBlow` delivers a ring: every enemy soldier (no mount, no friend, nobody invulnerable) within the radius and
  within `verticalReachMeters` of the troll's feet takes a Blunt blow through `CustomAttacksUtils.TakeDirectedDamage`, which
  travels from the troll to the victim so the knock-back throws him away from the troll. The damage is written directly, so
  armour does not reduce it and a raised shield does not help. A victim in `knockdownImmuneMonsterIds` is hurt but not
  floored; a rider is unhorsed in place of floored (`CustomAttacksUtils.ComposeBlowFlags`).
- The Roar drains morale through `MoraleShock.Apply`, the one-shot drain Signature Strikes and Hero Abilities use: the
  battle morale model's tier and hero scaling, the career fear resistance, the race resistance of the Dread registry and
  `DreadAgentGate`. All of `roar.fearMorale` at the troll's feet, half at the edge of `roar.radius`. Enemies within
  `roar.staggerRadius` also take `roar.staggerDamage` (1) with a knock-back, which is the short stun.
- `TrollFollowThroughRunner` asks `ITrollStrikeService.TakeDueFollowThroughs` once a tick and registers each blow.
- Every rule is in the pure `TrollSkillService` (floats in, no TaleWorlds types, ADR-007; a NaN fails closed).

### Component Diagram

```
troll_skills_config.json                      LOTRLOME_Armory: action_types.xml, as_hill_troll_warrior, key_troll_* clips
        |                                             |  (checked per action set on a troll's first tick)
TrollSkillsConfigProvider -> TrollSkillService (pure) <- TrollSkillsSettingsProvider (MCM)
                                   |
TrollSkillsMissionLogic -> TrollSkillRunner -> TrollAreaBlow -> CustomAttacksUtils.TakeDirectedDamage
                        \                  \-> MoraleShock (the Roar)
                         \-> TrollFollowThroughRunner -> ITrollStrikeService (CombatMechanics)
```

## What the Armory must provide

The Armory's `action_types.xml` and `action_sets.xml` are the user's; TAOM edits neither. Until they are there the skills
are off for that action set (one log line says which actions have no clip) and nothing else changes.

| Action (declare in `action_types.xml`, **no `type` attribute**, like `act_troll_brute_force`) | Bind in `as_hill_troll_warrior` to | Frames | Impact |
|---|---|---|---|
| `act_troll_roar` | `key_troll_roar` | 73 | fear at 0.45 (about frame 33) |
| `act_troll_ground_slam_overhead` | `key_troll_hitground_overhead` | 82 | 0.59 (both fists down at frame 48) |
| `act_troll_ground_slam_left` | `key_troll_hitground_left` | 67 | 0.42 (left fist down at frame 28) |
| `act_troll_ground_slam_right` | `key_troll_hitground_right` | 76 | 0.36 (right fist down at frame 27) |
| `act_troll_stomp` (in the Armory since 2026-11-23) | `key_troll_stomp` | 104 | 0.42 (foot down at frame 44) |

- **No action type.** A `type="actt_kick"` (or any attack type) on these would send the clip through the engine's kick or
  attack code; the Brute Force and dwarf actions carry none for that reason (#1499).
- **Clip flags**, as on the troll's attack clips and `anim_hill_troll_attack1`: `enforce_all` and `lock_movement`, priority
  60 (the reload band). TAOM passes the same three as start flags, so the clip's own must not ask for less: with a lower
  clip priority the AI's next swing would cut the skill short. No combat parameter is needed: TAOM deals the blows.
- **No displacement** is assumed: the ring is placed from where the troll stands at the impact.
- **The stomp** plays `act_troll_stomp` (untyped; the clip with priority 60, `enforce_all`, `lock_movement`). The nine
  `act_kick_*` codes of the troll's set stay bound to the kick clips, each with a valid combat parameter: they are what the
  engine starts, for one tick, and those codes are kick-typed in Native's `action_types.xml`.
- **The cave troll** plays human-skeleton clips, so it has the stomp and no skills until `as_cave_troll_warrior` binds the
  four actions to clips made for its skeleton.

## Configuration

### Config File: `Main/_Module/ModuleData/troll_skills/troll_skills_config.json`

Read once (a restart reloads it). A value outside its range reverts to its compiled default with a warning. A section the
file names is filled into the compiled one, so a slam that sets only its damage keeps its own offsets; the two lists are
replaced.

| Field | Default | Range | Meaning |
|---|---|---|---|
| `enabled` | true | | Master for both parts while MCM settings are not loaded |
| `monsterIds` | `cave_troll`, `hill_troll` | | Who stomps and may have skills |
| `knockdownImmuneMonsterIds` | the two trolls, `taom_war_elephant`, `taom_mumakil`, `spider`, `sauron` | | Hurt by an area blow, never floored |
| `sharedCooldownSeconds` | 4 | 0 to 120 | After any skill, no other skill of the same troll |
| `verticalReachMeters` | 2.5 | 0.5 to 10 | Height difference an area blow reaches (the Roar uses twice this) |
| `stomp.enabled` | true | | A second switch for the stomp |
| `stomp.action` | `act_troll_stomp` | an action name | The action that replaces the engine's kick; a set without a clip for it keeps the kick |
| `stomp.uninterruptible` | true | | Hold the clip to its end against the troll's own inputs and whatever replaces it |
| `stomp.impactProgress` | 0.42 | 0.05 to 0.95 | Progress of the stomp action (without one, of the kick) at which the foot lands (frame 44 of 104) |
| `stomp.radius`, `stomp.forwardOffset` | 3.0, 0.7 | 0.5 to 10, -3 to 5 | The ring, and how far ahead of the troll its centre lies |
| `stomp.damage`, `stomp.knockDown`, `stomp.maxTargets` | 30, true, 0 | 0 to 500; 0 to 100 | 0 targets means everyone in the ring |
| `roar.action` | `act_troll_roar` | `act_` plus lower-case letters, digits, underscores | |
| `roar.cooldownSeconds`, `roar.impactProgress` | 60, 0.45 | 5 to 600, 0.05 to 0.95 | |
| `roar.radius`, `roar.fearMorale` | 12, 30 | 1 to 30, 0 to 100 | Morale taken at the feet, half at the edge |
| `roar.staggerRadius`, `roar.staggerDamage` | 4, 1 | 0 to 15, 0 to 100 | 0 damage staggers nobody |
| `slamOverhead` | action `act_troll_ground_slam_overhead`, cooldown 30, impact 0.59, forward 1.4, side 0, radius 3.5, damage 45, 10 targets | as the stomp's; side -3 to 3 | Both fists |
| `slamLeft` | `act_troll_ground_slam_left`, 20, 0.42, 1.1, -0.2, 2.5, 35, 6 | | Left fist (a negative side is left) |
| `slamRight` | `act_troll_ground_slam_right`, 20, 0.36, 1.0, 0.2, 2.5, 35, 6 | | Right fist |
| `ai.enabled`, `ai.decisionIntervalSeconds` | true, 0.5 | 0.1 to 10 | |
| `ai.slamMinEnemies`, `ai.roarMinEnemies`, `ai.roarTriggerRadius` | 2, 5, 8 | 1 to 50, 1 to 100, 1 to 30 | |

The impact progresses and offsets were measured on the Blender finals on 2026-11-23 (hand and foot bone heights per frame,
read headless): overhead fists at 0.06 to 0.09 m at frame 49 after 0.13 to 0.22 m at frame 48, 1.3 to 1.5 m ahead; left
fist 0.16 m at frame 28, 1.07 m ahead; right fist 0.13 m at frame 27, 0.95 m ahead; stomp foot down at frame 44.

MCM, group "Combat Mechanics", both read live: **Troll Stomp** (`EnableTrollStomp`, on) and **Troll Skills**
(`EnableTrollSkills`, on). With MCM loaded they decide; the JSON's `enabled` answers before that.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/TrollSkills/TrollSkillsModule.cs` | Feature module: the three services and the mission logic |
| `Main/Features/TrollSkills/TrollSkillsConfig.cs`, `TrollSkillsConfigProvider.cs` | Config classes and the validating loader |
| `Main/Features/TrollSkills/TrollSkillsSettingsProvider.cs` | The two MCM toggles over the JSON |
| `Main/Features/TrollSkills/TrollSkillService.cs` | Every rule: the key's skill, cooldowns, the stomp's landing, ring geometry, victims, the AI's pick |
| `Main/Features/TrollSkills/Hooks/TrollSkillsMissionLogic.cs` | Entry point: gate, roster, the two runners |
| `Main/Features/TrollSkills/Hooks/TrollSkillRunner.cs` | Kick watch, skill start and impact, AI and player input, clip availability per action set |
| `Main/Features/TrollSkills/Hooks/TrollAreaBlow.cs` | The ring of blows and its victim filter |
| `Main/Features/TrollSkills/Hooks/TrollFollowThroughRunner.cs` | Registers Troll Strikes' block follow-through blows and plays the throw on the men a strike threw |
| `Main/Features/TrollSkills/TrollThrowClips.cs`, `Hooks/TrollThrow.cs` | The reaction a thrown man plays (heavy fall or knock-back, by the side the blow came from) and the call that plays it |
| `Main/Features/TrollSkills/Hooks/TrollSkillMessages.cs` | Skill names and the player's refusal lines |
| `Main/Features/AdvancedCombat/CustomAttacksUtils.cs` | `TakeDirectedDamage`: the existing synthetic blow with a caller-given direction |
| `Main/_Module/ModuleData/troll_skills/troll_skills_config.json` | Configuration |

## Dependencies

- `ITrollStrikeService` (CombatMechanics): the follow-through's due blocks and their damage.
- `IAbilityInputAdapter` (CareerSystem): the rebindable career ability key.
- `MoraleShock`, `IDreadRegistry` (DreadAura), `ICareerAgentStatService` (CareerSystem): the Roar's fear.
- `CustomAttacksUtils`, `AgentSlotIdentity` (AdvancedCombat), `CoopMissionOwnership` (CoopInterop), `SignatureMissionGate`
  (SignatureStrikes), `StaminaHooks` (Stamina).

## Tests

- `TAOM.Tests/Features/TrollSkills/TrollThrowClipsTests.cs`: the fall and knock-back names per side and stance, that Native
  declares each of them (needs the game install), and the swing's origin.
- `TAOM.Tests/Features/TrollSkills/TrollSkillServiceTests.cs`: who has skills, the key's direction table, the cooldowns
  and the shared one, the refusals, the impact marks, the stomp action (replacing the kick, no restart, no loop, landing
  once, the hold, when it is not held) and the kick-ride fallback's landing (progress, follow-up, one a kick, off), ring
  geometry, ring victims (nearest first, cap, ties, bad numbers), the roar's falloff, the AI's pick and its clock.
- `TAOM.Tests/Features/TrollSkills/TrollSkillsConfigTests.cs`: the loader (missing file, bad JSON, round trip, one row per
  validation rule, null sections and lists), the MCM merge, the shipped file against the compiled defaults, and the
  measured impact marks.
- `CoopMissionRolePolicyTests` covers the mission logic's co-op role (`AgentOwner`).
- The runners and the mission logic are engine boundary code with no unit test: the in-game checks below cover them.

## How to verify in game

**Preconditions:** Custom Battle, the local build, the player as a hill troll against infantry. No Custom Battle commander
is a hill troll since 2026-11-29 (the `lord_key_troll_test` commander was removed: two of its items
exist in no module), so the player steps are owed until a whole-lord hill troll exists;
the Armory rows of "What the Armory must provide" for steps 3 to 6. The log is `taom_debug_*.log`.

1. Start the battle. `[TrollSkills] first-tick scan` and, on the troll's first tick, `[TrollSkills] Action set
   'as_hill_troll_warrior' (hill_troll) binds all four skill actions.` With the Armory rows missing the line names the
   actions without a clip and steps 3 to 6 cannot pass.
2. Kick (E) beside three or more enemies: the whole stomp clip plays (crouch, the foot lifted high, the stomp, the hold,
   back to idle), the enemies within about 3 m go down as the foot lands, and the log has `[TrollSkills] ...'s kick becomes
   the stomp (player)`, `Stomp by ... (stomp action, progress 0.4x)` and `...'s stomp ended at progress 0.9x`. During the
   clip press attack, block, E, V, a weapon key and the movement keys: nothing may show, and the end line counts how often
   the clip had to be started again. A `still landed` warning means the engine's kick collision ran anyway. At the first
   tick the log also has `Action set 'as_hill_troll_warrior': a kick becomes act_troll_stomp.`
3. Press V standing still: the two-fisted slam plays, the enemies in front go down as the fists land, and the log has
   `[TrollSkills] SlamOverhead by ... at progress 0.59`. Press V again at once: "Ground Slam is ready in N seconds."
4. Press V while strafing left, then right, then while walking backward: the left fist, the right fist and the Roar. The
   Roar line counts the enemies that lost morale and the ones staggered.
5. Watch AI trolls on the other side: `[TrollSkills] ... starts SlamLeft (AI)` lines, each followed by its impact line or a
   `was cut short` line.
6. A skill interrupted by a hit logs `was cut short before its impact (action replaced)` and deals nothing.
7. Switch **Troll Stomp** and **Troll Skills** off in MCM mid-battle: the next kick is an ordinary kick and V does nothing.

## Known limitations

- **The stomp action and its hold are not seen in game.** In particular: that replacing the kick on the tick it shows stops
  the engine's kick collision, how a clip started again at a progress looks (it should be seamless; a blend-in of the
  default length is possible), and that clearing the upper channel is enough against the player's attack and block. The
  hold also overrides a hit reaction on the troll, so a stomping troll does not flinch.
- **The skills are not held** the way the stomp is: a slam or the roar that a hit reaction replaces ends without effect.
- **A troll pushed back by a crowd** (the user, 2026-11-23) is not solved here. The push is the engine's agent collision
  (native, not decompiled on this machine). What the managed code shows: a Monster's `weight` is the mass the agent is
  spawned with (`MonsterExtensions.FillSpawnData`, `Agent.GetTotalMass`), a hill troll has 160 against a man's 80 and a
  horse item's 400 or more, and Native has global collision-resistance parameters per humanoid or not
  (`native_parameters.xml`, "Collision resistance related"), none per Monster. The first thing to try is data: a much
  larger `weight` on the troll Monsters in the Armory. A larger weight also makes encumbrance matter less to the troll's
  acceleration (`CustomBattleAgentStatCalculateModel.cs:319-326`) and makes it harder for a charge to floor
  (`ChargeKnockdownService`'s weight ratios).
- **No skill bar.** The career energy bar belongs to the career ability and is not extended; cooldowns are told by a message
  when a pressed skill is not ready. A bar with four slots is a Client UI piece of its own.
- **One key, four skills.** The movement direction picks the skill. A player who strafes while fighting gets the fist of
  that side. Four own rebindable keys would need a hot key category and its strings in twelve languages.
- **The key is the career key.** A player whose own hero is a troll with a career would fire both at once; no shipped
  career hero is a troll.
- **AI trolls now have five area attacks** (the Brute Force smash on its own 15 s cooldown, the stomp on every kick, three
  slams and the roar on theirs). The numbers are first guesses and nothing has been balanced against the troop trees.
- The area blows have no line-of-sight test (an enemy behind a thin wall inside the ring is struck), as the Brute Force ring,
  the war ram and the dwarf attacks.
- A skill started while the troll is mounted is refused; riders are unhorsed by a ring, mounts are never struck.
- In an arena or a tournament the mission logic stands down, so neither the stomp nor the follow-through runs there.

## How to change a skill's timing or reach

1. Edit the skill's block in `troll_skills_config.json` (`impactProgress` is frame over last frame of the clip).
2. Restart the game (the provider reads once).
3. Read the skill's `[TrollSkills]` line: the progress it landed at and how many of the enemies in the ring it struck.

## Changelog

- 2026-11-23 (second build, after the first test of this feature): the kick is replaced by the stomp action
  (`stomp.action`), held to its end (`stomp.uninterruptible`), with the kick ride kept as the fallback; the throw is played
  on the men a strike threw (`TrollThrow`).
- 2026-11-23: the feature (stomp, roar, three ground slams, AI use, the player's key), and the delivery of Troll Strikes'
  block follow-through.
