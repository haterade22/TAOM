# Role Effects

**Status (2026-12-02):** slice 1 is built and unit tested: the bleed, the dented armour and the stun.
No game run yet, so every cost band is UNVERIFIED. Slices 2 to 5 are design; their sections say so.

## Overview

Role effects are short battle effects that a troop's role puts on the men it hits: a bleed from a
berserker, dented armour from shock infantry. An effect grows with repeated hits up to a cap and ends
a few seconds after the last hit. The effects are data rows in `troop_roles.json`, so a role gains or
loses one without code.

## Why This Exists

- **Vanilla behavior:** a blow does its damage and, at most, a knockdown, a knock-back, a dismount or a
  rear. No blow leaves anything behind.
- **TAOM requirement:** each troop role should feel different in a fight. The maintainer and KEYforce
  asked for stacking effects per role (2026-12-02).
- **Without this feature:** roles differ only in flat damage and resistance numbers, which a player
  cannot see in a fight.

## The effects of slice 1

| Effect | Role (function) | Trigger | Each hit | Cap | Seconds |
|---|---|---|---|---|---|
| Bleed | `berserker` (7 troops) | a melee hit that takes health | 1 health a second more | 5 a second | 6 |
| Dented armour (`sunder`) | `shock` (151 troops) | a melee hit that takes health | 5 percent of the armour more | 25 percent | 8 |
| Stun | `shock`, with a mace or a two-handed mace (18 troops carry one) | a melee hit on a man on foot | 5 percent chance of a knockdown | n/a | n/a |

The troop counts are of 2026-12-02: functions from `troop_roles_generated.json`, weapons from the duel
calculator's loadouts.

**Stacking.** A hit adds its step to the value the man has, up to the hitter's own cap:
`value = min(held + step, cap)`. It also keeps the stack alive for the hitter's seconds and never
shortens it. A hit whose cap is under the value already held changes nothing and does not refresh the
time, so a weak source neither lowers a strong stack nor keeps it alive. The whole stack ends at once
when its time runs out. One value for each victim and effect keeps the cost fixed.

**Culture tiers.** A culture's `scale` and its specialty tiers multiply the step, the cap and the stun's
chance. The seconds never scale. Isengard names the berserker legendary, so its berserkers leave 1.5
health a second a hit, up to 7.5.

**Bleed** takes whole points of health once a second, because the engine's setter rounds health up; the
fraction is carried to the next second. It never takes the last point, registers no blow, plays no hit
reaction and gives no kill credit, for the reasons in
[troop-roles.md](troop-roles.md#bane-weapons-and-poisoned-missiles-1652) (poison).

**Dented armour** helps every attacker. A blow first meets the attacker's own armour piercing, then the
dents: `armour x (1 - pierce) x (1 - dent)`. No man loses more than half his armour, whatever the data
says.

**The stun** is the engine's knockdown, through `DecideAgentKnockedDownByBlow`. Three things must hold,
and a blow that kills draws no roll:

1. The role's chance wins its roll. The roll uses `MBRandom`, as the charge knockdown beside it does.
2. The blow did at least a quarter (`TroopRoleService.StunDamageShare`) of `max health x resistance`.
   The engine's own rule asks for `max health x (resistance - the weapon's penetration)`
   (`MissionCombatMechanicsHelper.DecideCombatEffect`, v1.5.7). So a scratch floors nobody.
3. The resistance comes from the engine's stat model, with the shares that an ability, a role or a leader
   adds, times the race's `knockdownResistanceMultiplier` from `combat_mechanics_config.json` (dwarf 2.5,
   Sauron 3, trolls 4). No stat model holds the race's number, so a TAOM rule that wants it reads it itself:
   the horse charge of Combat Mechanics, the shield bash, the troll strike and this one
   (`TroopRoleRuntime.RaceKnockDownFactorOf`). The role's own charge does not read it.

**Who is hit by what:**

| Victim | Bleed, dented armour | Stun |
|---|---|---|
| An AI soldier of an enemy side, on foot or mounted | yes | on foot only |
| The player, also while the AI drives him | never | yes, as by a charge or a hard blow in vanilla |
| A co-op puppet (another peer's soldier) | never here; his own peer decides | the peer that computes the blow decides |
| A troll | yes: the engine counts him as a man | never at the default settings: a swing must do 1,170 damage (1,000 health x 0.585 x 2 for his weight x 4 for his race x a quarter), and a blow that kills draws no roll |
| A horse, a warg or another beast | never | never |
| A friend struck by a stray blow | never | never: the engine takes the damage off such a blow |

A blocked blow, a missile, a siege engine's hit, a kick, a shield bash, a horse charge, a fall and a
blow that TAOM wrote itself (troll smashes, warg bites) leave nothing. One case in co-op escapes that
last test: the mark of a blow that TAOM wrote is a flag on the peer that wrote it, so on the peer that owns
the victim such a blow of a shock soldier or a berserker can leave a dent or a bleed.

**In every mission mode.** A hideout assault is fought in the engine's Stealth mode to its end, and a sneak-in
until its main camp fight, so the waiting hits are taken on every live frame and not only in Battle mode
(`TeamBattleTicker.TickHits`). The poison moved into the same call and now acts there too. The engine raises
no hit in a cutscene or a conversation.

**A further hit counts for the whole running second.** A payment takes the rate the man has when his second
ends, so a hit just before it adds at most its own step (1 to 1.5 health at the shipped numbers). A new stack
pays from its first hit.

## Architecture

### Design Challenge

- The engine raises `OnScoreHit` on a thread it chooses. A hit may only post; every engine read and
  write waits for the main thread.
- Agent indices are reused, so every table keyed by index also holds the agent and compares by reference.
- The damage thread reads armour, so the dents need a value it can read without a lock.
- `TroopRolesMissionLogic` is at the 150-line entry point gate, so the effects tick from
  `TeamBattleTicker`, beside the poison.

### Solution Approach

| Part | Thread | What it does |
|---|---|---|
| `TroopRoleHooks.NoteMeleeHit` | the engine's hit thread | Tests managed fields only, reads the attacker's profile, posts to the inbox |
| `RoleEffectStore` | inbox any thread (one lock), the rest main thread | 256-hit inbox, the bleed table, the dent table, the list of men who bleed |
| `EffectStackTable` | one writer (main), readers on any thread | One value, end time and owner for each agent index, with a version so that a reader never sees half a write |
| `RoleEffectRunner` | main thread, every live frame | Pays the bleeds, drains the inbox, gates each victim. A throw ends the effects for the mission after one log line |
| `TroopRoleHooks.SunderArmor` | the damage thread | Takes the dents off the armour in the two TAOM strike magnitude models |
| `TroopRoleHooks.StunKnockdown` | the damage thread | `TroopRoleHooks.Knockdown`, the one line of the two TAOM damage models, asks the role's charge and then this |

`TroopRoleRuntime.GoLive` sets one flag, `EffectsLive`, when the mission's gate opens: true when the
option is on and some row of the data has an effect. Every hook tests that flag first. The option is
read once for each battle.

**Why the victim is gated at the drain and not at the hit.** `Agent.IsHuman`, `IsMount` and the team
relation read native memory. The hit thread reads none of them; the runner asks them on the main thread.

### Component Diagram

```
troop_roles.json (bleed, sunder, stun rows)
        |
  TroopRolesConfigProvider -> TraitMerge / TroopTraitsBuilder -> TroopTraits (one profile for each character)
        |
  OnScoreHit -> TroopRoleHooks.NoteScoreHit -> NoteMeleeHit --post--> RoleEffectStore inbox
                                                                          |
  TeamBattleTicker.TickHits (main thread) -> RoleEffectRunner -> RoleEffectStore.Frame
                                              |                           |
                                        Agent.Health (bleed)     EffectStackTable (dents)
                                                                          |
                               TaomStrikeMagnitudeModel, TaomCustomBattleStrikeMagnitudeModel (SunderArmor)

  TaomCombatMechanicsModel, TaomCustomBattleDamageModel: DecideAgentKnockedDownByBlow -> StunKnockdown
```

## Configuration

### Config File: `Main/_Module/ModuleData/troop_roles/troop_roles.json`

A row may stand on a weight, a function, a race or a troop override, in a static conditional entry (of a
culture too) and in the rows of the assassin's mark. It may not stand directly on a culture row, which has
only factors: the reader refuses the member and skips that culture's whole row. A key or a member the C#
does not know fails the whole row (strict parse), so data and code land together. An effect may not
stand in a dynamic conditional entry (`DynamicProblem` refuses it).

| Row | Member | Range | Meaning |
|---|---|---|---|
| `bleed` | `step` | above 0 to 5 | Health a second that each hit adds |
| | `cap` | `step` to 15 | The most health a second |
| | `seconds` | 1 to 30 | How long the stack lasts after a hit |
| `sunder` | `step` | above 0 to 25 | Percent of the armour that each hit takes |
| | `cap` | `step` to 50 | The most percent |
| | `seconds` | 1 to 30 | As above |
| `stun` | `chance` | above 0 to 1 in one row | The chance for each hit. The sum of a troop's rows is held to 0.25 |
| | `weaponClasses` | engine `WeaponClass` names | The weapons that stun |

Two rows that name the same effect add their steps, their caps and their chances, each scaled by its
side's factor; the longer seconds stand. The sum is held to the same ranges. A troop override replaces
the effect whole.

### MCM: `Battle Balance / Troop Roles`

| Setting | Default | Effect |
|---|---|---|
| Enable Role Effects | on | The bleed, the dents and the stun, and their lines on the troop page. Needs Enable Troop Roles. Read when a battle starts |

### The troop page

The hover of the Role line gets one line for each effect of the troop, with its numbers, while the
option is on (`TroopRoleDescriber.AddEffects`). The stun's line shows only for a troop with one of the
stun's weapons in a battle set (`CharacterWeaponClasses.MaskOf`): 133 of the 151 shock troops have none,
and a line on the page is true for that troop (troop-roles.md, design rule 12). Two older lines had the same
fault and follow the same rule now: "Poisoned missiles" needs a weapon that shoots or is thrown, and "Missile
ward" needs a shield.

## Balance

Measured on 2026-12-02 with the [duel calculator](troop-duel-calculator.md), every troop of the role
against a panel of 21 median troops, with and without the rows:

| Role | Mode | Kills sooner, mean | Largest | Win share |
|---|---|---|---|---|
| Shock | Custom Battle | 8.6 % | 28.4 % (`anduinvale_beorning_youth`) | 0.184 to 0.191 |
| Shock | Campaign | 8.2 % | 26.4 % | not recorded |
| Berserker | Custom Battle | 1.4 % | 5.2 % (`isengard_orc_berserker`) | 0.453, no change |

Two variants were measured: a dent cap of 15 percent gives shock 6.5 percent, and a bleed of step 2, cap
8 gives berserkers 2.3 percent (largest 8.5).

**The bleed stays at 1, 5 and 6 for now.** The maintainer asked for a small bleed. The duel also counts
too little of it: a man who is hit once and then left loses 6 health over the next 6 seconds, and a duel
ends with the kill. The `bleed` check line of a real battle (victims, health removed) settles the number.
The next step up is step 2, cap 8.

**What the calculator cannot see:** the stun, the blows of other men on a dented man, and the bleed of a
man whose enemy turns away. Auto-resolve models none of the effects.

## Performance

The acceptance rule is [perf-method.md](../ai-includes/perf-method.md) section 8.

| Path | Runs | Cost in steady state | Cap |
|---|---|---|---|
| Hit, armour read or stun, option off or no row | each such call | one flag test | n/a |
| Hit, option on | each melee hit that scores | field tests, one profile read, one lock around a few stores for a role with an effect | 256 hits a frame; a further hit is dropped and counted |
| Armour read | each blow the strike model prices | one more flag test until the mission's first dent, then a few array reads for every blow | n/a |
| Stun | each blow of a stunning role with its weapon | one roll; one stat model call when the roll wins (1 in 15 to 1 in 20, by culture) | n/a |
| Frame, nobody hit and nobody bleeding | each frame | one clock write, three reads | n/a |
| Frame with work | each frame | the drain, and one pass over the men who bleed; a health write for each at most once a second | 2,048 agent indices |

Nothing allocates after the process has made its tables (about 130 KB, once):
`HitFrameAndRead_AllocateNothing` measures it. No path recalculates an agent's stats.

**One deviation from design gate 5** ("a per-hit path makes no engine call"). A stun whose roll won asks the
engine's stat model for the victim's resistance, on the thread of the blow. The engine asks the same model at
the same place of the same blow (`MissionCombatMechanicsHelper.DecideWeaponKnockDown`), so the call is no new
thread risk, and it runs for 1 in 15 to 1 in 20 of the blows of 18 troops. The hit callback itself makes no engine call.

**The store alone, measured on 2026-12-02** by a temporary probe (a Debug build, one thread, 2,000 men in the
tables, the median of nine runs): 33 ns to post one hit, 17 ns to read one man's dents, 42 microseconds for a
frame in which all 2,000 men bleed, and 80 microseconds for a frame that also moves 200 new hits. The engine
calls around it (the victim gate, the health write) are not in these numbers.

**Owed measurements** (the band is UNVERIFIED until then): the rate of melee hits in a battle of 900 to
1,000 men, the inbox drops, and the A/B with the option on and off. The `taom.troop-roles.effects` line
carries `hits`, `dropped`, `slowest_ms` and `total_ms` for it.

## Key Files

All under `Main/Features/TroopRoles/` unless a path is given.

| File | Purpose |
|---|---|
| `Domain/EffectTraits.cs` | The ranges, `StackTrait` and `StunTrait` |
| `Domain/EffectStackTable.cs` | One value for each victim, read without a lock |
| `Domain/RoleEffectStore.cs` | The inbox, the bleed payments, the dents, the counts; `IRoleEffectWorld` is its view of the engine |
| `Hooks/RoleEffectRunner.cs` | The engine side: the victim gate, the health setter, the stand-down |
| `Hooks/TroopRoleHooks.Effects.cs` | `NoteMeleeHit`, `SunderArmor`, `Knockdown`, `StunKnockdown` |
| `Hooks/TroopRoleHooks.Poison.cs` | `NoteScoreHit`: a missile goes to the poison, a melee hit to the effects |
| `Hooks/TroopRoleRuntime.cs` | `GoLive`, `EffectsLive`, the store, the two resistance reads of the stun |
| `Hooks/TeamBattleTicker.cs`, `Hooks/TroopRolesMissionLogic.cs` | `TickHits`, the main thread's call of every live frame |
| `Main/Adapters/CharacterWeaponClasses.cs` | The weapon classes of a character's battle sets, for the stun's line on the page |
| `Domain/TraitMerge.cs`, `Domain/TraitValidator.cs`, `Domain/TroopTraitsBuilder.cs` | Merge, ranges, the built profile |
| `TroopRoleService.cs` | `SunderArmor`, `StunLands` |
| `TroopRoleChecks.cs`, `TroopRoleTelemetry.cs`, `TroopRoleSnapshot.cs` | The check lines and their counts |
| `Models/TaomStrikeMagnitudeModel.cs`, `Models/TaomCustomBattleStrikeMagnitudeModel.cs` | The dented armour |
| `Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs`, `TaomCustomBattleDamageModel.cs` | The stun |
| `Main/_Module/ModuleData/troop_roles/troop_roles.json` | The rows |
| `tools/troop_duel_roles.py`, `troop_duel_engine.py`, `troop_duel_fight.py` | The same merge, dents and bleed in the duel calculator |

## Dependencies

- Troop Roles ([troop-roles.md](troop-roles.md)): the roles, the profile cache, the mission gate, the ticker.
- `DreadAgentGate.CanAffect` (Dread Aura): a live AI man this peer controls.
- `AgentSlotIdentity.IsCurrentOccupant`: the agent still holds his index.
- Co-op: the [coop-interop.md](coop-interop.md) row of `TroopRoleHitLogic`.

## Tests

All in `TAOM.Tests/Features/TroopRoles/`. Run them with the filter `FullyQualifiedName~TroopRoles`.

- `EffectStackTableTests`: the stacking rule, the end time, a reused index, a reader against a writer.
- `RoleEffectStoreTests`: the inbox, the payments, the floor of one health, stand-down, clear, allocation.
- `EffectTraitTests`: the JSON rows, the ranges, the merge, the build.
- `RoleEffectHooksTests`: which hits post, the armour read, every gate of the stun.
- `RoleEffectChecksTests`: the four check lines, the counts, the two service rules.
- `RoleEffectRunnerTests`: the flag, the clock that moves with no work, a hit on an agent of no mission.
- `RoleEffectWiringTests`: the models, the ticker and the mission logic ask the hooks in the right order.
- `TroopRoleDescriberEffectTests`: the troop page lines.
- `ShippedRoleEffectsTests`: the shipped rows through the real resolver; no other role has an effect.
- `tools/tests/test_troop_duel.py` `RoleEffectTests` and `test_role_effect_literals`: the calculator's side.

## How to verify in game

**Preconditions:** a build from this feature; `Enable Troop Roles` and `Enable Role Effects` on (both are
the default). No new campaign is needed.

1. Custom Battle: berserkers and mace-armed shock infantry against an armoured infantry line. At the
   battle's end the TAOM log holds four lines, judged by `python tools/ingame_verdict.py --issue 1690`:

   | Line | Pass | Skip |
   |---|---|---|
   | `taom.troop-roles.effects` | `hits= dropped= slowest_ms= total_ms=` | `reason=effects-off`, `reason=no-hits` |
   | `taom.troop-roles.bleed` | `victims= ticks= health= strongest=` | `reason=none`, `reason=none-paid victims=` |
   | `taom.troop-roles.sunder` | `victims= blows= strongest=` | `reason=none`, `reason=none-used victims=` |
   | `taom.troop-roles.stun` | `rolls= won= stuns=` | `reason=no-rolls`, `reason=none-stunned rolls= won= stuns=` |

   `effects` fails with `reason=stood-down` after a throw in the tick. `stun` fails when a count cannot be true.
   `hits` counts every melee hit the inbox took, before the main thread refuses a horse, the player, a friend
   or another peer's soldier. A `dropped` above 0 is a fail of the issue's check although its line says
   `result=pass`: the manifest reads the number.
2. The same battle with `Enable Role Effects` off: `effects` skips with `reason=effects-off`, and the
   other three skip.
3. On the encyclopedia page of `isengard_orc_berserker`, hover the Role line: the bleed line shows 1.5, 6
   and 7.5. On that of `gundabad_sword_warrior`, who carries a mace, it shows the dents and the stun; on that
   of `dg_uruk_warrior`, who has only a sword, the dents alone. A person must look.

## How to give a role an effect

1. Add the `bleed`, `sunder` or `stun` row to the function (or the race or troop override) in
   `troop_roles.json`, inside the ranges above.
2. Run the duel calculator for the role before and after ([troop-duel-calculator.md](troop-duel-calculator.md)).
3. Change the expected roles in `ShippedRoleEffectsTests.EveryShippedTroop_HasTheEffectsOfItsFunction_AndOnlyThose`.
4. Run `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId= --filter "FullyQualifiedName~TroopRoles"`.

## The later slices (design, not built)

| Effect | Role | Trigger | Start value | Cap | Seconds | Slice |
|---|---|---|---|---|---|---|
| Suppressed | `bowman`, `longbowman`, `crossbowman`, `horse_archer`, `hybrid_archer` | an arrow or bolt hit | 0.4 morale a second | 1.6 a second | 6 | 2 |
| Demoralize | the evil side (`execution/alignment.json`) | a melee hit | 0.1 morale a second; orc, uruk and goblin races add 0.1 | 1.0 a second | 6 | 2 |
| Fear | cave and hill trolls | the Dread Aura (existing) | a race row in `dread_aura_config.json` | the aura's floor of 10 | n/a | 2 |
| Puncture | `spear`, `pike` | a melee hit on a rider or his horse | horse 10 percent slower; the rider bleeds 0.5 a second | 20 percent; 1 a second | 4; 6 | 3 |
| Harried | `skirmisher` | a thrown weapon's hit | 5 percent slower | 15 percent | 4 | 3 |
| Shield wall | `shieldbearer` | each shieldbearer beside him | missile ward 0.05 more | 0.15, total at most 0.75 | n/a | 4 |
| Career effects | heroes, and the troops they lead | as the role's own | by career theme | n/a | n/a | 5 |

**Open points**, from the outside design review of 2026-12-02 (Gemini). Each one is a claim to check
against the code before its slice starts:

- **Morale (slice 2).** A troll race row in the Dread Aura config takes the strength of the strongest
  profile and fills the aura's limit of two sources a frame, so trolls need a weaker profile. The Dread
  Aura does not run in Custom Battle. Vanilla gives 0.4 morale a second back to a man
  under half of his initial morale, so the start values above may do nothing there: count arrows that a
  shield stops too, or raise the steps. `alignment.json` leaves some
  bandit cultures and Umbar neutral. Skip a man who already runs.
- **Speed (slice 3).** `TroopRoleHooks.ApplyStats` skips mounts today. The horse gate must leave out
  wargs, creatures, chariots, the player's horse and a puppet's horse. A speed change needs
  `Agent.UpdateAgentProperties` (19 to 28 microseconds, [stamina.md](stamina.md) "Performance"), so it
  goes through a fixed ring buffer with a cap for each frame. A stat pass that reads a stack while it is
  written gets zero, so that read needs one retry. Whether a horse's `MountSpeed` can change in battle
  for an AI rider is UNVERIFIED.
- **Shield wall (slice 4).** The neighbour count needs a budget for each formation and a value the
  damage thread can read without a lock. Rivendell's heavy shieldbearers already reach the 0.75 limit of
  the missile ward.
- **Careers (slice 5).** A profile is shared by every agent of a character, so a career's share needs a
  table for each agent, filled when he spawns. There are 91 careers.
- **Seen in play.** A bleed shows only as a health bar that falls. A small burst of blood on a payment
  (`Agent.CreateBloodBurstAtLimb`) is an idea; its cost was not read.

**Flurry (dual wielder) waits.** No troop carries the role, and an attack speed change on each hit would
cost the most of any effect.

## Changelog

- 2026-12-02: slice 1 (#1690). The stack table, the store and its runner; bleed for berserkers, dented
  armour and the stun for shock infantry; the MCM option; the troop page lines; four check lines; the
  duel calculator's bleed and dents.

## GitHub Issue

- **Issue:** #1690: [Role effects: stacking battle effects per troop role](https://github.com/haterade22/TAOM/issues/1690)
- **Status:** Open
