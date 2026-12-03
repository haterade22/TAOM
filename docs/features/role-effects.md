# Role Effects

**Status (2026-12-02):** slices 1 and 2 are built and unit tested: the bleed, the dented armour, the stun
and the two drains on morale. Of slice 3 the slight bleed of spear and pike is built. No game run of slices 2
and 3 yet, so their cost band is UNVERIFIED. The slow of slice 3 and the slices 4 and 5 are design; their
sections say so.

## Overview

Role effects are short battle effects that a troop's role or race puts on the men it hits: a bleed from a
berserker and a slight one from a spearman, dented armour from shock infantry, a drain on morale from an archer or an orc. An effect grows with repeated hits up to a cap and ends
a few seconds after the last hit. The effects are data rows in `troop_roles.json`, so a role gains or
loses one without code.

## Why This Exists

- **Vanilla behavior:** a blow does its damage and, at most, a knockdown, a knock-back, a dismount or a
  rear. No blow leaves anything behind.
- **TAOM requirement:** each troop role should feel different in a fight. The maintainer and KEYforce
  asked for stacking effects per role (2026-12-02).
- **Without this feature:** roles differ only in flat damage and resistance numbers, which a player
  cannot see in a fight.

## The effects

| Effect | Role (function) | Trigger | Each hit | Cap | Seconds |
|---|---|---|---|---|---|
| Bleed | `berserker` (7 troops) | a melee hit that takes health | 1 health a second more | 5 a second | 6 |
| Bleed, slight | `spear` and `pike` (191 troops) | a melee hit that takes health | 0.5 health a second more | 1 a second | 6 |
| Dented armour (`sunder`) | `shock` (151 troops) | a melee hit that takes health | 5 percent of the armour more | 25 percent | 8 |
| Stun | `shock`, with a mace or a two-handed mace (18 troops carry one) | a melee hit on a man on foot | 5 percent chance of a knockdown | n/a | n/a |
| Suppressing fire (`suppress`) | `bowman`, `longbowman`, `crossbowman`, `horse_archer`, `hybrid_archer` (301 troops), and the four warg archers of Gundabad by overrides | a missile that wounds a man, or that his shield stops | 1.5 morale a second more | 4.5 a second | 6 |
| Demoralize (`demoralize`) | the races `orc`, `goblin`, `pale_uruk`, `uruk`, `uruk_hai`, `dg_uruk`, and the two troops of the race `berserker` | a melee hit that takes health | 1 morale a second more | 4 a second | 6 |

The troop counts are of 2026-12-02: functions from `troop_roles_generated.json`, weapons from the duel
calculator's loadouts.

**Stacking.** A hit adds its step to the value the man has, up to the hitter's own cap:
`value = min(held + step, cap)`. It also keeps the stack alive for the hitter's seconds and never
shortens it. A hit whose cap is under the value already held changes nothing and does not refresh the
time, so a weak source neither lowers a strong stack nor keeps it alive. The whole stack ends at once
when its time runs out. One value for each victim and effect keeps the cost fixed.

**Culture tiers.** A culture's `scale` and its specialty tiers multiply the step, the cap and the stun's
chance. The seconds never scale, and neither does a race row, so every orc demoralizes alike. Isengard names the berserker legendary, so its berserkers leave 1.5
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

**The two morale effects are one stack.** An arrow and an orc's blow add to the same value on the man, by the
stacking rule above. Once a second the man loses what the stack says, after four factors lessen it
(`RoleEffectRunner.MoraleLossOf`, then `MoraleShock.LossOf`):

1. His rank. The engine's morale model divides by `0.5 x tier + 1` for a soldier of a campaign: a man of tier 3
   loses 40 percent of the number, one of tier 6 loses 25 percent, and one of tier 10, TAOM's highest, 17 percent.
   A hero's divisor is `1.5 x (0.5 x (level / 4 + 1) + 1)`, with `level / 4` in whole numbers. In a Custom Battle
   the engine divides by nothing, because every character answers 1 there, so `TroopRoleService.RankFactor`
   applies the soldier's rule in its place (a hero counts as tier 10). So the drain is as strong in a Custom
   Battle as in a campaign. The routs are not: a comrade of his own tier who falls in melee costs a man 3 morale
   there, and about 1.5 to 1.7 in a campaign from tier 3 up. A man at the floor of 10 breaks after 4 such deaths
   in a Custom Battle and after 6 or 7 in a campaign.
2. His leader's career (`TroopFearResistance`).
3. His race, by the resistances of the Dread Aura's registry.
4. His role's `resist.fearPercent` (berserkers, elite shieldbearers, beasts and beast riders).

**A drain never routs a man by itself.** It takes nobody under 10 morale (`EffectLimits.MoraleFloor`), the floor
the Dread Aura has too. The engine panics a man under 0.01, so a death or a panic beside him must do the rest, in
the missions that have the engine's `AgentMoraleInteractionLogic` (field, siege, hideout, caravan and Custom
Battle, and TAOM's Long Defeat and story missions). Fords of War has neither this logic nor the panic handler, so
a drain routs nobody there. A man who panics or retreats is let go.

**The engine gives morale back**, 0.4 a second, but only while a man is under half of his start morale. Above
that half each drain counts in full. Under it only a drain above 0.4 a second takes him further down: on a man
of tier 3 one arrow takes 0.6 and three arrows take 1.8, and one orc's blow takes 0.4, which the recovery cancels.

**The missile effect counts a shield.** Men behind shields are the ones that fire pins down. For each missile
that a wielded shield with hit points stops, native calls `Mission.OnAgentHitBlocked` after the missile callback,
and that raises `OnScoreHit` with `isBlocked` and no damage (collision type 3; `TaleWorlds.Native.dll` v1.5.7
at 0x652BE0, 0x651B40 and 0x5F62E0, read on 2026-12-02). A missile in a shield on the back is an ordinary hit and
counts only if it takes health. A missile that a weapon stops raises no score hit and leaves nothing.

**In The Long Defeat and in the campaign's story missions only the defenders can be worn down.** Both modes
refuse panic to their attackers (`LongDefeatMorale.HoldsAttacker`). The waves of The Long Defeat
(`long_defeat/waves.json`, `fow_` ids) have no role row, so there the orcs' race row alone acts. The waves of a
story mission are ordinary troops, so their missiles suppress too.

**Trolls have no row.** Their roar already frightens the enemies near them ([troll-skills.md](troll-skills.md)),
and a race row in the Dread Aura's config would take the strength of
the strongest profile and one of the two sources a man feels.

**The race `berserker` has no race row.** That name is a function's too, and
`TroopRolesCode_NamesNoCultureTroopOrRaceId` refuses a race name in the code. Its two troops,
`urukhai_berserker` and `urukhai_nazg_hai`, carry the values as overrides. Its five lords and three wanderers,
a player who picks that race for himself, and the Fords of War twin `fow_urukhai_berserker` do not demoralize,
because a hero takes no override row and the twin has no role row.

**The men who serve the evil side have no row** (Harad, Khand, Rhun, Dunland, Umbar). They share the race `human`
with Gondor and Rohan, so a race row cannot tell them apart. An override row on a troop gives it the effect.

**Who is hit by what:**

| Victim | Bleed, dented armour, morale | Stun |
|---|---|---|
| An AI soldier of an enemy side, on foot or mounted | yes | on foot only |
| The player, also while the AI drives him | never | yes, as by a charge or a hard blow in vanilla |
| A co-op puppet (another peer's soldier) | never here; his own peer decides | the peer that computes the blow decides |
| A troll | yes: the engine counts him as a man | never at the default settings: a swing must do 1,170 damage (1,000 health x 0.585 x 2 for his weight x 4 for his race x a quarter), and a blow that kills draws no roll |
| A horse, a warg or another beast | never | never |
| A friend struck by a stray blow | never | never: the engine takes the damage off such a blow |

A blocked blow, a siege engine's hit, a kick, a shield bash, a horse charge, a fall and a blow that TAOM
wrote itself (troll smashes, warg bites) leave nothing, and a missile leaves the `suppress` drain alone. One case in co-op escapes that
last test: the mark of a blow that TAOM wrote is a flag on the peer that wrote it, so on the peer that owns
the victim such a blow of a shock soldier, a berserker, a spearman, a pikeman or an orc (a warg's bite is its rider's) can leave a dent, a
bleed or a drain on morale.

**In every mission mode.** A hideout assault is fought in the engine's Stealth mode to its end, and a sneak-in
until its main camp fight, so the waiting hits are taken on every live frame and not only in Battle mode
(`TeamBattleTicker.TickHits`). The poison moved into the same call and now acts there too. The engine raises
no hit in a cutscene or a conversation.

**A further hit counts for the whole running second.** A payment takes the rate the man has when his second
ends, so a hit just before it adds at most its own step (0.5 to 1.5 health at the shipped numbers). A new stack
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
| `TroopRoleHooks.NoteMeleeHit`, `NoteMissileHit` | the engine's hit thread | Tests managed fields only, reads the attacker's profile, posts to the inbox |
| `RoleEffectStore` | inbox any thread (one lock), the rest main thread | 256-hit inbox, the dent table, the bleeds and the drains |
| `PaidStacks` (`BleedStacks`, `MoraleStacks`) | main thread | One effect that costs its man something once a second: its table, the packed list of the men who have one, their payment clocks, the counts |
| `EffectStackTable` | one writer (main), readers on any thread | One value, end time and owner for each agent index, with a version so that a reader never sees half a write |
| `RoleEffectRunner` | main thread, every live frame | Pays the bleeds and the drains, empties the inbox, gates each victim. A throw ends the effects for the mission after one log line |
| `TroopRoleHooks.SunderArmor` | the damage thread | Takes the dents off the armour in the two TAOM strike magnitude models |
| `TroopRoleHooks.StunKnockdown` | the damage thread | `TroopRoleHooks.Knockdown`, the one line of the two TAOM damage models, asks the role's charge and then this |

`TroopRoleRuntime.GoLive` sets one flag, `EffectsLive`, when the mission's gate opens: true when the
option is on and some row of the data has an effect. Every hook tests that flag first. The option is
read once for each battle.

**Why the victim is gated at the drain and not at the hit.** `Agent.IsHuman`, `IsMount` and the team
relation read native memory. The hit thread reads none of them; the runner asks them on the main thread.

### Component Diagram

```
troop_roles.json (bleed, sunder, stun, suppress, demoralize rows)
        |
  TroopRolesConfigProvider -> TraitMerge / TroopTraitsBuilder -> TroopTraits (one profile for each character)
        |
  OnScoreHit -> TroopRoleHooks.NoteScoreHit -> NoteMeleeHit, NoteMissileHit --post--> RoleEffectStore inbox
                                                                          |
  TeamBattleTicker.TickHits (main thread) -> RoleEffectRunner -> RoleEffectStore.Frame
                                              |                           |
                          Agent.Health (bleed), ChangeMorale    EffectStackTable (dents)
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
| `suppress`, `demoralize` | `step` | above 0 to 10 | Morale a second that each hit adds |
| | `cap` | `step` to 20 | The most morale a second |
| | `seconds` | 1 to 30 | As above |
| `stun` | `chance` | above 0 to 1 in one row | The chance for each hit. The sum of a troop's rows is held to 0.25 |
| | `weaponClasses` | engine `WeaponClass` names | The weapons that stun |

Two rows that name the same effect add their steps, their caps and their chances, each scaled by its
side's factor; the longer seconds stand. The sum is held to the same ranges. A troop override replaces
the effect whole.

### MCM: `Battle Balance / Troop Roles`

| Setting | Default | Effect |
|---|---|---|
| Enable Role Effects | on | Every effect above, and their lines on the troop page. Needs Enable Troop Roles. Read when a battle starts |

### The troop page

The hover of the Role line gets one line for each effect of the troop, with its numbers, while the
option is on (`TroopRoleDescriber.AddEffects`). The stun's line shows only for a troop with one of the
stun's weapons in a battle set (`CharacterWeaponClasses.MaskOf`): 133 of the 151 shock troops have none,
and a line on the page is true for that troop (troop-roles.md, design rule 12). The suppressing fire's line shows
only for a troop with a weapon that shoots or is thrown. Two older lines had the same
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
| Spear (167 troops) | Custom Battle | 4.3 % | 11.5 % (`dolguldur_militia_spearman`) | 0.136 to 0.139 |
| Spear | Campaign | 4.1 % | 11.5 % (`arthedain_levy`) | 0.143 to 0.148 |
| Pike (24 troops) | Custom Battle | 2.0 % | 4.5 % (`urukhai_pikeman`) | 0.221, no change |
| Pike | Campaign | 2.2 % | 4.5 % (`urukhai_pikeman`) | 0.231 to 0.235 |

Two variants were measured: a dent cap of 15 percent gives shock 6.5 percent, and a bleed of step 2, cap
8 gives berserkers 2.3 percent (largest 8.5).

**The bleed stays at 1, 5 and 6 for now.** The maintainer asked for a small bleed. The duel also counts
too little of it: a man who is hit once and then left loses 6 health over the next 6 seconds, and a duel
ends with the kill. The `bleed` check line of a real battle (victims, health removed) settles the number. The
line has one count for all who bleed others, so that battle must have no `spear` and no `pike` troop on either side.
The next step up is step 2, cap 8.

**The bleed of spear and pike is half of a berserker's step and a fifth of his cap.** The maintainer asked for a
"slight bleeding effect" beside the slow of cavalry. It bleeds men on foot too, because it is the same `bleed` row
and no second rule. One hit that is not followed by another takes 3 health over 6 seconds. It shortens a spearman's
kills by more than a berserker's because a spearman does less damage a blow, so the same health counts for more.
The larger variants were measured in Custom Battle: step 0.5 and cap 2 give spear 6.6 percent, step 1 and cap 3
give 9.6.

**What the calculator cannot see:** the stun, morale, the blows of other men on a dented man, and the bleed of a
man whose enemy turns away. Auto-resolve models none of the effects.

**The numbers of the two morale effects are start values** from the arithmetic above, not from a battle. A game
run must compare the routs of both sides with the option on and off. A Custom Battle proves that the effects work.
The numbers are judged in a campaign battle, because a Custom Battle routs men sooner (factor 1 above).

## Performance

The acceptance rule is [perf-method.md](../ai-includes/perf-method.md) section 8.

| Path | Runs | Cost in steady state | Cap |
|---|---|---|---|
| Hit, armour read or stun, option off or no row | each such call | one flag test | n/a |
| Hit, option on | each hit that scores, melee or missile | field tests, one profile read, one lock around a few stores for a role with an effect | 256 hits a frame; a further hit is dropped and counted |
| Armour read | each blow the strike model prices | one more flag test until the mission's first dent, then a few array reads for every blow | n/a |
| Stun | each blow of a stunning role with its weapon | one roll; one stat model call when the roll wins (1 in 15 to 1 in 20, by culture) | n/a |
| Frame, nobody hit and nobody who pays | each frame | one clock write, a few reads | n/a |
| Frame with work | each frame | the inbox, and one pass each over the men who bleed and the men who are shaken; for each man at most once a second one health write, or one morale read, one loss (model, career, race, role) and one morale write | 2,048 agent indices |

Nothing allocates after the process has made its tables (about 190 KB, once):
`HitFrameAndRead_AllocateNothing` measures it. No path recalculates an agent's stats.

**One deviation from design gate 5** ("a per-hit path makes no engine call"). A stun whose roll won asks the
engine's stat model for the victim's resistance, on the thread of the blow. The engine asks the same model at
the same place of the same blow (`MissionCombatMechanicsHelper.DecideWeaponKnockDown`), so the call is no new
thread risk, and it runs for 1 in 15 to 1 in 20 of the blows of 18 troops. The hit callback itself makes no engine call.

**The store alone, measured on 2026-12-02** by a temporary probe (a Debug build, one thread, 2,000 men in the
tables, the median of nine runs): 33 ns to post one hit, 17 ns to read one man's dents, 42 microseconds for a
frame in which all 2,000 men bleed, and 80 microseconds for a frame that also moves 200 new hits. The engine
calls around it (the victim gate, the health write) are not in these numbers. With the morale stacks of slice 2
beside them, the same probe gave 42 ns, 20 ns, 82 microseconds (2,000 men who bleed and are shaken) and 140
microseconds.

**Owed measurements** (the band is UNVERIFIED until then): the rate of melee and missile hits in a battle of 900 to
1,000 men, the inbox drops, and the A/B with the option on and off. The `taom.troop-roles.effects` line
carries `hits`, `dropped`, `slowest_ms` and `total_ms` for it.

## Key Files

All under `Main/Features/TroopRoles/` unless a path is given.

| File | Purpose |
|---|---|
| `Domain/EffectTraits.cs` | The ranges, the morale floor, `StackTrait` and `StunTrait` |
| `Domain/EffectStackTable.cs` | One value for each victim, read without a lock |
| `Domain/PaidStacks.cs` | The bleed and the morale drain: who pays, when and how much |
| `Domain/RoleEffectStore.cs` | The inbox, the dents, the counts; `IRoleEffectWorld` is its view of the engine |
| `Hooks/RoleEffectRunner.cs` | The engine side: the victim gate, the health setter, the morale, the stand-down |
| `Main/Features/DreadAura/Hooks/MoraleShock.cs` | `LossOf`: what a fear costs this man, shared with the signature strikes, the hero abilities and the troll's roar |
| `Hooks/TroopRoleHooks.Effects.cs` | `NoteMeleeHit`, `NoteMissileHit`, `SunderArmor`, `Knockdown`, `StunKnockdown` |
| `Hooks/TroopRoleHooks.Poison.cs` | `NoteScoreHit`: a missile goes to the poison and to the effects, a melee hit to the effects |
| `Hooks/TroopRoleRuntime.cs` | `GoLive`, `EffectsLive`, the store, the two resistance reads of the stun |
| `Hooks/TeamBattleTicker.cs`, `Hooks/TroopRolesMissionLogic.cs` | `TickHits`, the main thread's call of every live frame |
| `Main/Adapters/CharacterWeaponClasses.cs` | The weapon classes of a character's battle sets, for the stun's line on the page |
| `Domain/TraitMerge.cs`, `Domain/TraitValidator.cs`, `Domain/TroopTraitsBuilder.cs` | Merge, ranges, the built profile |
| `TroopRoleService.cs` | `SunderArmor`, `StunLands`, `FearFactor`, `RankFactor` |
| `TroopRoleChecks.cs`, `TroopRoleTelemetry.cs`, `TroopRoleSnapshot.cs` | The check lines and their counts |
| `Models/TaomStrikeMagnitudeModel.cs`, `Models/TaomCustomBattleStrikeMagnitudeModel.cs` | The dented armour |
| `Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs`, `TaomCustomBattleDamageModel.cs` | The stun |
| `Main/_Module/ModuleData/troop_roles/troop_roles.json` | The rows |
| `tools/troop_duel_roles.py`, `troop_duel_engine.py`, `troop_duel_fight.py` | The same merge, dents and bleed in the duel calculator |

## Dependencies

- Troop Roles ([troop-roles.md](troop-roles.md)): the roles, the profile cache, the mission gate, the ticker.
- `DreadAgentGate.CanAffect` (Dread Aura): a live AI man this peer controls.
- `MoraleShock.LossOf` and `IDreadRegistry` (Dread Aura), `ICareerAgentStatService` (careers): what a fear costs.
- `AgentSlotIdentity.IsCurrentOccupant`: the agent still holds his index.
- Co-op: the [coop-interop.md](coop-interop.md) row of `TroopRoleHitLogic`.

## Tests

All in `TAOM.Tests/Features/TroopRoles/`. Run them with the filter `FullyQualifiedName~TroopRoles`.

- `EffectStackTableTests`: the stacking rule, the end time, a reused index, a reader against a writer.
- `RoleEffectStoreTests`: the inbox, the payments, the floors of one health and ten morale, stand-down, clear, allocation.
- `EffectTraitTests`: the JSON rows, the ranges, the merge, the build.
- `RoleEffectHooksTests`: which hits post, the armour read, every gate of the stun.
- `RoleEffectChecksTests`: the five check lines, the counts, the three service rules.
- `RoleEffectRunnerTests`: the flag, the clock that moves with no work, a hit on an agent of no mission.
- `RoleEffectWiringTests`: the models, the ticker and the mission logic ask the hooks in the right order.
- `TroopRoleDescriberEffectTests`: the troop page lines.
- `ShippedRoleEffectsTests`: the shipped rows through the real resolver; no other role or race has an effect.
- `TAOM.Tests/Features/DreadAura/MoraleShockPinTests`: the order in which a fear is lessened; `LossOf` writes nothing.
- `tools/tests/test_troop_duel.py` `RoleEffectTests` and `test_role_effect_literals`: the calculator's side.

## How to verify in game

**Preconditions:** a build from this feature; `Enable Troop Roles` and `Enable Role Effects` on (both are
the default). No new campaign is needed.

1. Custom Battle: berserkers, mace-armed shock infantry and archers against an armoured infantry line with
   shields. At the battle's end the TAOM log holds five lines, judged by
   `python tools/ingame_verdict.py --issue 1690`:

   | Line | Pass | Skip |
   |---|---|---|
   | `taom.troop-roles.effects` | `hits= dropped= slowest_ms= total_ms=` | `reason=effects-off`, `reason=no-hits` |
   | `taom.troop-roles.bleed` | `victims= ticks= health= strongest=` | `reason=none`, `reason=none-paid victims=` |
   | `taom.troop-roles.sunder` | `victims= blows= strongest=` | `reason=none`, `reason=none-used victims=` |
   | `taom.troop-roles.stun` | `rolls= won= stuns=` | `reason=no-rolls`, `reason=none-stunned rolls= won= stuns=` |
   | `taom.troop-roles.morale` | `victims= ticks= morale= strongest= missiles= shields=` | `reason=none`, `reason=none-paid victims=` |

   `effects` fails with `reason=stood-down` after a throw in the tick. `stun` fails when a count cannot be true.
   `hits` counts every hit the inbox took, before the main thread refuses a horse, the player, a friend
   or another peer's soldier. A `dropped` above 0 is a fail of the issue's check although its line says
   `result=pass`: the manifest reads the number.
2. The same battle with `Enable Role Effects` off: `effects` skips with `reason=effects-off`, and the
   other four skip.
3. On the encyclopedia page of `isengard_orc_berserker`, hover the Role line: the bleed line shows 1.5, 6
   and 7.5. On that of `gundabad_sword_warrior`, who carries a mace, it shows the dents and the stun; on that
   of `dg_uruk_warrior`, who has only a sword, the dents and no stun. The page of `urukhai_pikeman` shows the
   bleed line with 0.8, 6 and 1.5 (Isengard names the pike legendary: 0.75 a hit, shown with one decimal). An
   orc's page shows the line that begins "Demoralises", and an archer's the line that begins "Suppressing fire". A person must look.
4. Archers against an infantry line with shields, no orcs on either side, with the option on and off: compare how
   many men of the line rout. Keep `Enable Culture Doctrine` off (its default): with it on, dwarves, elves and
   Isengard never rout. The issue's `morale` check passes only with `missiles=` and `shields=` above 0. A second
   short battle, orcs with no archers on the field, reaches the `morale-blows` check. A third, spearmen or pikemen with no
   Berserker on the field, reaches `bleed-slight`: its `strongest=` is at most 1.5.
5. OWED: one Long Defeat defence and one `helms_deep_defend` story mission, each with the option on and off,
   because only their defenders can be worn down. Winged Terror stops at 35 morale in The Long Defeat so that routs
   do not cascade ([phase2-plan.md](long-defeat/phase2-plan.md), D7). This drain stops at 10, so a higher floor in
   these modes is the lever if the walls break too soon.

## How to give a role an effect

1. Add the `bleed`, `sunder`, `stun`, `suppress` or `demoralize` row to the function (or the race or troop override) in
   `troop_roles.json`, inside the ranges above.
2. Run the duel calculator for the role before and after ([troop-duel-calculator.md](troop-duel-calculator.md)).
3. Change the expected roles in `ShippedRoleEffectsTests.EveryShippedTroop_HasTheEffectsOfItsFunction_AndOnlyThose`.
4. Run `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId= --filter "FullyQualifiedName~TroopRoles"`.

## The later slices (design, not built)

| Effect | Role | Trigger | Start value | Cap | Seconds | Slice |
|---|---|---|---|---|---|---|
| Puncture: the slow (its bleed is built, for every victim: see above) | `spear`, `pike` | a melee hit on a rider or his horse | horse 10 percent slower | 20 percent | 4 | 3 |
| Harried | `skirmisher` | a thrown weapon's hit | 5 percent slower | 15 percent | 4 | 3 |
| Shield wall | `shieldbearer` | each shieldbearer beside him | missile ward 0.05 more | 0.15, total at most 0.75 | n/a | 4 |
| Career effects | heroes, and the troops they lead | as the role's own | by career theme | n/a | n/a | 5 |

**Open points**, from the outside design review of 2026-12-02 (Gemini). Each one is a claim to check
against the code before its slice starts:

- **Speed (slice 3).** `TroopRoleHooks.ApplyStats` skips mounts today. The horse gate must leave out
  wargs, creatures, chariots, the player's horse and a puppet's horse. A speed change needs
  `Agent.UpdateAgentProperties` (19 to 28 microseconds, [stamina.md](stamina.md) "Performance"), so it
  goes through a fixed ring buffer with a cap for each frame. A stat pass that reads a stack while it is
  written gets zero, so that read needs one retry. Whether a horse's `MountSpeed` can change in battle
  for an AI rider is UNVERIFIED: the step `roles_slow` measures it ([the slow probe](../reference/unattended-game-runs.md#the-slow-probe)).
- **Shield wall (slice 4).** The neighbour count needs a budget for each formation and a value the
  damage thread can read without a lock. Since #1691 the role reaches 70 troops, not 23 (the guard merged
  into it). Fourteen of them stand at or over the 0.75 limit of the missile ward before any wall, so a better
  ward gives them nothing: eight over it, and the six heavy shieldbearers of the Blue Mountains below tier 7 at exactly 0.75.
- **Careers (slice 5).** A profile is shared by every agent of a character, so a career's share needs a
  table for each agent, filled when he spawns. There are 91 careers.
- **Seen in play.** A bleed shows only as a health bar that falls. A small burst of blood on a payment
  (`Agent.CreateBloodBurstAtLimb`) is an idea; its cost was not read.

**Flurry (dual wielder) waits.** No troop carries the role, and an attack speed change on each hit would
cost the most of any effect.

## Changelog

- 2026-12-02: slice 3 (#1690), first part: a slight `bleed` row on `spear` and `pike`.
- 2026-12-02: slice 2 (#1690). One morale stack on the victim: suppressing fire for the five archer roles and
  `demoralize` for the orc, goblin and Uruk races; the fifth check line; two lines on the troop page;
  `MoraleShock.LossOf` taken out of `Apply`.
- 2026-12-02: slice 1 (#1690). The stack table, the store and its runner; bleed for berserkers, dented
  armour and the stun for shock infantry; the MCM option; the troop page lines; four check lines; the
  duel calculator's bleed and dents.

## GitHub Issue

- **Issue:** #1690: [Role effects: stacking battle effects per troop role](https://github.com/haterade22/TAOM/issues/1690)
- **Status:** Open
