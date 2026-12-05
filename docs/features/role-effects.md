# Role Effects

**Status (2026-12-04):** all five slices of #1690 and #1719 are built and unit tested: the bleed, the dented armour and the stun (1), the two
drains on morale (2), puncture on spears, pikes, crossbowmen, Marksmen and the three Ironpass arbalests (#1719, replacing the slight bleed on spear and pike) and the slow on a rider's mount (3), the shield wall (4, extended by #1719 to shut out suppressing fire) and the career innate (5).
Slices 1 to 3 were measured in ten battles of 1,851 soldiers, five with the effects and five without, and their cost is in the green band ("Performance"). Owed: the four machine checks that no battle
reached by 2026-12-04, each with its own issue and manifest (the career innate #1737, the Shield Wall against suppressing fire #1738, a raging beast's landed strike
#1739, the steady block #1740), co-op, and what only a person can see ("How to verify in game").

## Overview

Role effects are short battle effects that a troop's role or race puts on the men it hits: a bleed from a
berserker, a puncture from a spearman, a pikeman, a crossbowman or a Marksman, dented armour from shock infantry and crossbowmen, a drain on morale from an archer or an orc (with a shield wall shutting out missile suppression), and a slower mount from a spear, a pike or a javelin. An effect grows with repeated hits up to a cap and ends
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
| Puncture (`puncture`) | `spear` and `pike` (191 troops; the 13 shieldbearers of the `spear` variant leave none, their mark is the shield), `crossbowman` (35 troops), `longbowman` (the Marksman), and `ironpass_arbalest`, `ironpass_veteran_arbalest` and `ironpass_sharpshooter` by overrides | a piercing melee hit that takes health, or a missile that wounds the man himself (not stopped by a shield, not on his mount) | 0.5 health a second more; pike 0.75; Marksman 0.25 | 1 a second; pike 1.5; Marksman 0.5 | 6 |
| Poison (`poison`, `poisonBlade`) | the missiles of the races `orc`, `goblin` and `pale_uruk` and of 16 troops more; the blades of 28 troops (Dol Guldur's foot with an edge, the Snow Orcs, the spider riders) and the bite of the spiders that have a role ([troop-roles.md](troop-roles.md#poisoned-missiles-and-blades-slice-9-1720)) | a missile, a cutting or piercing melee hit or a bite that wounds the man himself | 1.5 health a second | 1.5: it never stacks, a further hit renews it | 8 |
| Dented armour (`sunder`) | `shock` (151 troops), `crossbowman`, and the three Ironpass arbalests by overrides | a hit that takes health: a blade's, or a missile's that wounds the man himself | 5 percent of the armour more; crossbow 4 | 25 percent; crossbow 12 | 8 |
| Stun | `shock`, with a mace or a two-handed mace (18 troops carry one) | a melee hit on a man on foot | 5 percent chance of a knockdown | n/a | n/a |
| Knockdown (`wheels`) | `charioteer` and `machinery` | the wheels pass an enemy on foot at 5 m a second or faster ([below](#knockdown-by-the-wheels-1719)) | 40 percent chance of a fall and 3 blunt damage | 75 percent | n/a |
| Unsteadied (`unsteady`) | `shock_cavalry` and `charioteer` 25 percent, `melee_cavalry` and `beast_rider` 20, `outrider`, `horse_archer` and `mounted_skirmisher` 10 | the horse charge of his mount, when it hurts, or a melee blow of his from the saddle that wounds, on a man on foot ([below](#unsteadied-1719)) | 5 morale once; every fear takes 25 percent more and his melee blows do 10 percent less | one state, no stack | 6, then 4 calm |
| Reckless (`reckless`) | `beast` (8 of its 11 troops) | his own kill ([below](#fearless-beasts-and-their-rage-1719)); it acts on himself | 6 morale; a chance to ignore all orders, hit 5 percent harder and swing 5 percent faster | 30 seconds | 8, and 2 more a kill |
| Suppressing fire (`suppress`) | `bowman`, `longbowman`, `crossbowman`, `horse_archer`, `hybrid_archer` (301 troops), and the four warg archers of Gundabad by overrides | a missile that wounds a man, or that his shield stops (shut out on a foot soldier in a Shield Wall with a shield, #1719) | 1.5 morale a second more | 4.5 a second | 6 |
| Slow (`slow`) | `spear` and `pike` | a melee hit or a missile that wounds a rider or his mount | 30 percent of the mount's speed more | 45 percent | 5 |
| Slow, harried | `skirmisher` and `mounted_skirmisher` | as above | 30 percent | 30 percent | 4 |
| Hearten (`hearten`), a cure | `commander` 5 percent for his side, `captain` 8 percent for his formation ([below](#hearten-1760)) | a roll every 30 s | clears 1, 2 or all bad effects of each man in reach | n/a | n/a |
| Demoralize (`demoralize`) | the races `orc`, `goblin`, `pale_uruk`, `uruk`, `uruk_hai`, `dg_uruk`, and the two troops of the race `berserker` | a melee hit that takes health | 1 morale a second more | 4 a second | 6 |

The troop counts are of 2026-12-02 (`crossbowman` counted 2026-12-03): functions from `troop_roles_generated.json`, weapons from the duel
calculator's loadouts.

**Stacking.** A hit adds its step to the value the man has, up to the hitter's own cap:
`value = min(held + step, cap)`. It also keeps the stack alive for the hitter's seconds and never
shortens it. A hit whose cap is under the value already held never raises or lowers it. With a cap of at
least three quarters of the value (`EffectStackTable.KeepsFrom`) it still keeps the stack alive; under that it
changes nothing, so a weak source does not keep a strong stack alive. The whole stack ends at once
when its time runs out. One value for each victim and effect keeps the cost fixed.

The three quarters came with slice 5 and act on every side of every battle, a Custom Battle included, because the
tiers of a culture mix caps as a career does: Gondor fields archers with caps of 4.5, 5.175, 5.85 and 6.75. What one
strong hit leaves stays as long as men with at least three quarters of its value go on to hit, with no other limit of
time; a weaker man never raises it, so what he keeps alive is at most 1.33 times his own cap. Mean held value
against an army of plain men, where 10 percent of the hits come from the stronger men (a simulation with random
hits, 2026-12-02):

| Plain beside stronger | Hits a second on one man | First rule | Three quarters |
|---|---|---|---|
| arrows, cap 4.5 beside 5.175 (uncommon) | 0.5 / 1 | -6.4 / -3.8 percent | +9.5 / +14.6 |
| arrows, cap 4.5 beside 5.85 (rare) | 0.5 / 1 | -3.0 / +2.2 | +18.9 / +29.2 |
| an orc's blows, cap 4, beside arrows of 4.5 | 0.5 / 1 | -7.9 / -6.4 | +8.3 / +12.2 |
| dents, cap 25 beside 32.5 (rare) | 0.5 / 1 | -6.5 / +1.6 | +23.9 / +29.9 |
| arrows, cap 4.5 beside 6.75 (legendary, two thirds) | 0.5 / 1 | +1.6 / +10.2 | +3.2 / +11.2 |

**Culture tiers.** A culture's `scale` and its specialty tiers multiply the step, the cap and the stun's
chance. The seconds never scale, and neither does a race row, so every orc demoralizes alike. Isengard names the berserker legendary, and Gundabad has since 2026-12-03 (it was rare), so their berserkers leave 1.5
health a second a hit, up to 7.5. The two unique berserkers (`urukhai_berserker`, `gundabad_veteran_berserker`, #1716) leave 1.75 up to 8.75.

**Bleed** takes whole points of health once a second, because the engine's setter rounds health up; the
fraction is carried to the next second. It never takes the last point, registers no blow, plays no hit
reaction and gives no kill credit, for the reasons in
[troop-roles.md](troop-roles.md#bane-weapons-and-poisoned-missiles-1652) (poison). Both pay by one rule (`HealthStacks` in `PaidStacks.cs`), and a man who has both pays both and keeps one health.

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
at 0x652BE0, 0x651B40 and 0x5F62E0, read on 2026-12-02). Since #1719 a foot soldier in a Shield Wall who is not
detached and holds a shield (or whose shield stopped the missile) takes no suppressing fire (see [The shield wall against suppressing fire](#the-shield-wall-against-suppressing-fire-1719)). A missile in a shield on the back is an ordinary hit and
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
The soldiers of a player's career hero are the one exception: a career of a Shadow culture gives them dread
(see [Careers](#careers)).

**Who is hit by what:**

| Victim | Bleed, dented armour, morale (the slow: see the mount's row) | Stun |
|---|---|---|
| An AI soldier of an enemy side, on foot or mounted | yes | on foot only |
| The player, also while the AI drives him | bleed and dents yes, morale never ([The player](#the-player)) | yes, as by a charge or a hard blow in vanilla |
| A co-op puppet (another peer's soldier) | never here; his own peer decides | the peer that computes the blow decides |
| A troll | yes: the engine counts him as a man | never at the default settings: a swing must do 1,170 damage (1,000 health x 0.585 x 2 for his weight x 4 for his race x a quarter), and a blow that kills draws no roll |
| A mount that an enemy rides, the player's own too: horse, camel, warg, spider, war ram, elk | the slow alone, by a hit on it or on him; never the other three | never |
| A co-op puppet's mount here, a mount with no rider, a chariot, an elephant, a mumak | never | never |
| A friend struck by a stray blow | never | never: the engine takes the damage off such a blow |

### The player

The player suffers the effects as his enemies do (the maintainer's word of 2026-12-03; before it he was never a victim):

- **Bleed, puncture and poison** take his health. The engine multiplies each blow on him by the game's damage setting
  (`MissionDifficultyModel.GetDamageMultiplierOfCombatDifficulty`: the option for the damage the player receives, 0.25, 0.5 or 1, at first 0.25, in a Custom Battle
  too), and what a bleed or a poison takes is multiplied by the same factor (`EffectVictims.WoundShareOf`). In a campaign the same engine rule lessens the wounds of
  the men of his party, as it lessens the blows on them. Neither takes his last health point, and no bleed is a blow: it does not interrupt him.
- **Dents** lower his armour for every attacker, at full strength.
- **His mount is slowed** as any other. The engine makes the mount slower; the player keeps the reins.
- **A stun** may floor him, as before, and so may the wheels of an enemy's chariot when he is on foot (#1719).
- **He is unsteadied** as any man on foot (#1719): his melee blows do less for 6 seconds. The morale part does nothing to him.
- **His morale is safe.** He has no morale that acts, so the two drains of the role effects (`suppress`, `demoralize`) do nothing to him, also while the AI drives him (`MoraleOf` answers less than zero).

Who he is: `Agent.IsMainAgent` on this peer (`EffectVictims.CanAffect`). Another co-op player's man is a puppet here and takes nothing here. A man whom the player takes
over keeps what he has. In a cutscene, in a conversation and while nobody can die nobody pays: the engine takes no health for a blow there either, and a wound that
runs ends. An effect that a hit gives him shows in the effect bar ([battle-hud.md](battle-hud.md)), which reads `TroopRoleHooks.EffectsOnPlayer` each frame:
the strengths it shows are after the damage setting and after his resistance to poison.

What he gains: his career adds its effect to his own hits ([Careers](#careers)), and every man on his side strikes through the dents that others make.

The undo: `EffectVictims.CanAffect` back to `DreadAgentGate.CanAffect(agent) && !agent.IsMainAgent`, and `SlowMount` back to its test of the rider.

A blocked blow, a siege engine's hit, a kick, a shield bash, a horse charge (but for `unsteady`), a fall and a blow that TAOM
wrote itself (troll smashes, warg bites) leave nothing, and a missile leaves `puncture`, `sunder`, the `suppress` drain and the slow, never `bleed`. One case in co-op escapes that
last test: the mark of a blow that TAOM wrote is a flag on the peer that wrote it, so on the peer that owns
the victim such a blow of a shock soldier, a berserker, a spearman, a pikeman, an orc (a warg's bite is its rider's) or a man whom a career leads can leave a dent, a
bleed or a drain on morale.

**In every mission mode.** A hideout assault is fought in the engine's Stealth mode to its end, and a sneak-in
until its main camp fight, so the waiting hits are taken on every live frame and not only in Battle mode
(`TeamBattleTicker.TickHits`). The poison is one of them since #1720 and acts there too. The engine raises
no hit in a cutscene or a conversation.

**A further hit counts for the whole running second.** A payment takes the rate the man has when his second
ends, so a hit just before it adds at most its own step (0.25 to 1.75 health at the shipped numbers). A new stack
pays from its first hit.

## Puncture (#1719)

`puncture` is a stack trait (`step`, `cap`, `seconds`) with the same bounds as `bleed` (step above 0 to 5, cap step to 15,
seconds 1 to 30). Culture factors and specialty tiers scale `step` and `cap` and leave `seconds` unscaled, as with `bleed`;
troop override rows are not scaled.

**How it triggers.** Puncture pays through the victim's single bleed stack (`BleedStacks`), in whole points once a second,
never below 1 health:

- On a landed melee hit whose damage type is `Pierce`, the attacker leaves `puncture` when he has one. Every other landed
  melee hit leaves his `bleed` as before. A spearman's thrust punctures, while his swing leaves nothing; a man with both
  `bleed` and `puncture` leaves `puncture` on piercing melee hits and `bleed` on cut or blunt melee hits.
- On a missile that wounds the man himself (not stopped by a shield, did not hit his mount), the shooter leaves `puncture`.
  A missile never leaves `bleed`.
- Both `bleed` and `puncture` write into the victim's one bleed stack: the next hit adds its step up to its own cap and
  starts its seconds again, following the same stacking rule ("Stacking" above).

**Data.** `spear` carries `puncture` 0.5 / 1 / 6 in place of `bleed`, and `pike` 0.75 / 1.5 / 6: a longer and heavier point
(the maintainer, 2026-12-03). `crossbowman` has 0.5 / 1 / 6, and the three Ironpass crossbowmen whose function is `hybrid_archer`
(`ironpass_arbalest`, `ironpass_veteran_arbalest` and `ironpass_sharpshooter`) carry the same as override `traits`.
`longbowman` (the Marksman) has 0.25 / 0.5 / 6, the weakest: "not as strong as melee nor crossbowmen".

**A missile dents too.** A missile that wounds the man himself leaves the attacker's `sunder`, as his blade does: a bolt of a
`crossbowman` (4 percent up to 12 for 8 s), a javelin or an axe that a `shock` troop throws (13 troops carry one), and the small dent
that a career gives the player and his men. One rule and one text for both, so the career page's line is true for a bow as well. A
shield, a mount, a siege engine and a blow TAOM writes itself leave nothing. `taom.troop-roles.sunder` counts them in `bolts=`.

## Knockdown by the wheels (#1719)

Maintainer, 2026-12-03: "New effect knockdown. Chariots should have the effect to knockdown on a higher rate. Higher chance to knock down when a person is
charged by chariot." The animals of a chariot floor every man they hurt already, so there was no rate left to raise there. They strike only at speed: the engine raises a charge when the
mount runs above 1.36 times its monster's `relative_speed_limit_for_charge` (4.3 for the chariot, so 5.85 m a second) and closes at more than 4.3 (native `0x67D5F0`, v1.5.7). A lower
limit in `lotr_monster_chariot.xml` would let the animals strike from a slower pace; it is also the speed reference of `ChargeKnockdownService`, and it stays as it is. The men beside the cart felt nothing, because the engine's charge body ends 0.8 m from the middle and the
wheels stand outside it. So the new effect is the wheels.

**The rule** (`wheels` on `charioteer` and `machinery`). While the cart drives forward at 5 m a second or faster, each enemy on foot in a strip beside it gets one roll:
40 percent, more with the culture's tier (Erebor 52, Rhûn 60, a unique troop 70, never over 75). A won roll is a blunt blow of 3 and a fall, away from the wheel. The driver owns the blow.

| Field | Shipped | What it is |
|---|---|---|
| `chance` | 0.4 | The roll. The only field that a culture or a tier scales |
| `minSpeed` | 5 | Metres a second along the cart's own heading |
| `near`, `far` | 0.7, 1.6 | The strip on each side, from the middle of the axle |
| `length` | 0.9 | How far the strip reaches before and behind the axle |
| `damage` | 3 | The blunt blow, at least 1 (the engine drops a blow of 0 and its fall with it). It never takes the last point of health, so a man with less than 2 is left alone |
| `cooldownSeconds` | 3 | One roll for each man and cart in this time, won or lost. Two carts may roll the same man |

**Where the numbers come from.** On the chariot rig (`horse_skeleton_chariot`, horses and rams) the engine's position of the mount is the middle of the axle: both wheel bones stand at
0 along the heading in the gallop, the dash, the walk and the idle clip, and the animals reach from 1.4 to 3.9 m before it. The wheels of the Rhûn cart stand 0.70 to 1.28 m beside the middle
and 0.55 m before and behind the axle, those of the dwarven cart 0.70 to 1.17 and 0.54 (bounds of the installed meshes, 2026-12-03). A man is about 0.35 m thick, so the strip ends at 1.6 m and reaches 0.9 m along.

**The way, not the gait.** The speed is the way the cart made since its last look, divided by the time. `Agent.Velocity` is what the team wants to run, so a cart that is stuck
in a crowd with its horses at a gallop would go on and floor the same men every 3 seconds. A first look only stores the place, and a way of more than 30 m a second is none (the deployment or a script set the cart down there). The speed is measured on the ground plan, so a slope counts a little less. Between two looks the strip also covers the way
that the wheels made, so a fast cart misses nobody.

**What lessens the roll:** the weight and shield resistances to knockdown (`resist.knockdownPercent`, taken off in percent), the race (`knockdownResistanceMultiplier`: a dwarf's chance is divided by 2.5), a live ability on him and his leader's career (`TroopRoleRuntime.PersonalKnockDownFactorOf`, the two shares that the shield bash reads), and half of it
for a man who stands in a Shield Wall with his shield, or whose role sets a spear (`setSpear`). A rider, a mount, a monster that no troll skill floors, a man who shrugs every blow off (an ability or a hero's career) and a man who lies on the ground are never rolled.
A man whom the cart's own animals just struck is not rolled by its wheels in the next 3 seconds.

**The player** on foot is floored as any other. The 3 damage follows his damage setting.

**The mechanism.** `WheelsStore` holds the living drivers (64 at most; the check line counts the others as `refused=`), each with a ring of the 64 men it rolled last. Each cart looks five times a second: two carts a frame, or the share that keeps every cart at that rate when there are more carts or fewer frames. It looks over the men of
the enemy teams with a box test first, and never through the engine's shared search for near agents. At most four blows are given in a frame; the rest wait for the next one, and the blow reads the man's health again, so two carts at one man never take his last point.
Only the peer that owns the man pays (`EffectVictims.CanAffect`). With no living charioteer on the field a frame costs one flag test. A throw stops the wheels for the mission, with one `[ERROR]` line.

**Undo.** Delete the `wheels` member of the two function rows. Enable Role Effects off does the same for one player.

## Unsteadied (#1719)

Maintainer, 2026-12-03: "Another effect should be Charged! Recently took damage from cavalry, a bit shooken up, fear grows a bit, paranoia grows a bit, morale is
reduced. Unsteadied would be the effect! They took a powerful blow and need a bit of time to regain their senses. Cavalry GIVE this effect (unsteadied) to units it
hits at a specific chance."

**The rule** (`unsteady` on the seven mounted functions). The horse charge of a rider's mount that takes health, or a melee blow of the rider from the saddle that takes health, gets
one roll against a man on foot who lives on. A won roll does three things:

| Field | Shipped | What it does | Limit after the merge |
|---|---|---|---|
| `chance` | 0.25, 0.2 or 0.1 | The roll | 0.5 |
| `morale` | 5 | He loses this once, through the scale of every fear, and never falls under 10 | 10 |
| `fearPercent` | 25 | While it lasts, every fear that passes the one place below takes this much more from him | 50 |
| `meleePercent` | 10 | While it lasts, his melee blows do this much less to a man or a mount. A blow on a shield that stops it, a gate or a siege engine keeps its full damage | 20 |
| `seconds` | 6 | How long. Then 4 calm seconds (`EffectLimits.UnsteadyCalmSeconds`) in which nobody can unsteady him | 15 |

A culture's factor and a tier scale all but `seconds`. A second hit while he is shaken or calm draws no roll and changes nothing.

**Who cannot be unsteadied:** a rider, a mount, a fearless beast (the function `beast`: a troll, a creature), a friend and a puppet of another co-op peer. A shield stops the rider's
melee blow and with it the roll. It does not stop a charge: the engine never marks a charge as blocked, so a man in a shield wall is unsteadied as any other.
A rider without the trait, and a horse without a rider, unsteady nobody.

**One place for every fear.** The dread pulse, the signature strikes, the hero abilities, the troll's roar and the two drains of this feature all pass
`CareerTroopHooks.ScaleFearDrain`. It multiplies the drain by the victim's own factor (`CareerTroopHooks.VictimFearFactor`, set by `TroopRolesModule` to
`TroopRoleHooks.FearFactor`): the fear resistance of his role times his Unsteadied share. Before #1719 the role's `resist.fearPercent` lessened the dread pulse and the two drains alone, although
the line on the troop page begins with "Resists fear"; now it acts on all of them (the rest of that line still says "dread", the one word for fear on the page). The seam takes a factor from 0 to 4, and an answer outside it leaves the drain as it is.
The morale lost when the side's general falls (`SwayRunner`) is no drain: it keeps its own multiply, without the Unsteadied share. Two fixed drains write the morale themselves and pass no factor:
Winged Terror of The Long Defeat (3 morale every 2 s, never under 35) and the horn call of a Custom Battle (4 morale within 30 m).

**Threads.** On the v1.5.7 client native raises melee hits and charges one by one on the main thread (read in the binary, 2026-12-03); the code does not count on it. The hit hook first asks a lock-free read whether the man is free, then draws from a private
generator behind its own lock (never `MBRandom`), and only a won roll takes a place in the inbox. The main thread writes the state (`UnsteadyTable`, one array slot for each agent index with a version
number), and the damage and fear hooks read it without a lock. Until the first man of a battle is shaken each question costs one flag test, and after that one array read.

**Cost (estimated, not measured):** a melee blow asks one more table read, about 10 nanoseconds. A hit from the saddle that wounds draws at most one number.

**The check line** `taom.troop-roles.charged` says `rolls= won= shaken= morale= weaker=`. Fewer shaken than won is normal: the man died, or two riders won in the same frame.
`weaker` counts only a melee call that struck an agent (#1735): a crush-through call is weakened too, but no blow follows it.

**Undo:** delete the `unsteady` rows in `troop_roles.json`. The one place for every fear stays.

## Fearless beasts and their rage (#1719)

Maintainer, 2026-12-03: "Beast dont get feared or morale issues. They believe they are the alpha and everyone is below them. They have one purpose, pure
carnage. Teach this puny things who is the real alpha. Every kill actually increases their morale and has a chance to give them the the reckless effect where they
ignore all commands and try and kill more troops in a specific duration, every kill by them in this duration increases the duration by 2 seconds." And: "Reckless
increases their damage and swing speed a tiny bit."

**Who.** The function `beast`: 11 troops on 2026-12-03, the trolls, the spiders without a rider and the Bear Warden of the Anduin Vale. A beast that somebody rides
(`beast_rider`) is the animal of a soldier and has neither rule. The three spiders are fearless only: they are no men for the engine, they belong to no formation, and their
bite writes its own damage, so there is nothing for a rage to change.

**Fearless** (`"fearless": true`). The beast loses no morale to any fear and never flees:

- `TaomBattleMoraleModel` and its Custom Battle twin answer 0 for the morale that a death, a wound or a rout near him would change
  (`CalculateMoraleChangeToCharacter`). That is also the morale he would gain from them: his own kills are what lifts him.
- `TroopRoleHooks.HoldsNerve` is true, so the engine's question whether he panics gets a no at any morale.
- `RoleEffectRunner` gives him no suppressing fire, no demoralize and no Unsteadied, and `SwayRunner` passes him when a general falls.
- The two drains that write morale themselves pass him by: Winged Terror of The Long Defeat and the horn call of a Custom Battle.
- The cleanup of Fell Foes, which sends the last three enemies of a beaten army off the field, waits while such a beast stands (`FellFoesAdapter.Scan`), as it does for a
  creature: he comes to the player, so nobody has to look for him.

The row's `resist.fearPercent` 50 stays for the player who has Enable Role Effects off: `fearless` belongs to the effects.

**Reckless** (`reckless`). Each enemy that he kills or strikes down himself (a man or a beast, never a horse) lifts his morale and gets one roll:

| Field | Shipped | What it does | Limit after the merge |
|---|---|---|---|
| `killMorale` | 6 | Morale for each kill, through the engine's own setter | 20 |
| `chance` | 0.4 | The roll is `chance` times his morale after the kill, divided by 100: 0.14 at 35, 0.4 at 100 | 0.5 |
| `seconds` | 8 | How long the rage lasts | 1 to 30 |
| `killSeconds` | 2 | Each kill in the rage adds this | 10 |
| `maxSeconds` | 30 | The whole rage ends here, whatever he kills | 60 |
| `calmSeconds` | 15 | After it, kills lift his morale and draw no roll | 120 |
| `damagePercent` | 5 | The melee blows of his weapon on a body do this much more; a troll's smash and the second half of a blow that broke a block write their own damage and do not | 10 |
| `swingPercent` | 5 | He swings this much faster | 10 |

A culture's factor and a tier scale `killMorale`, `chance`, `damagePercent` and `swingPercent`, and no time. The unique beasts of Mordor and the Anduin Vale (factor 1.75) have 10.5 morale a
kill, the chance at its limit of 0.5 and 8.75 percent.

**He ignores all commands.** The rage takes the engine flag `AgentFlag.CanBeInGroup` from him. The native AI then gives "go to my place" no score while he has a target
(0x696100 in the v1.5.7 client), and an attack on foot scores above zero at any distance for a target that he can reach, so he goes at him. He stays a unit of his formation for the managed code:
his place stays his, and he walks back to it when the rage ends and he has the flag again, or when he has no target. One order still reaches him, the retreat, because the engine
gives it to each unit by itself; it ends his rage, and a beast that retreats starts none. Nobody saw the flag act in play yet. While a wall battle drives creatures (`CreatureSiegeSnapshot.Current`: the gate breakers of a siege), he keeps the flag and his task, and has the rest of the rage:
the check line counts those as `kept_orders=`, and the player gets no line for them. Else he gets one line for a beast of his own side, at most one each 20 seconds and none in Fords of War.

**Who gets none:** the player, a rider, a mount, a spider without a rider, a man who runs or retreats, and the puppet of another co-op peer (`DreadAgentGate.CanAffect`, on foot, `AgentSlotIdentity.IsCurrentOccupant`). If the player takes
over a raging beast, the rage ends at the next frame.

**Threads.** `TeamBattleTicker.NoteRemoved` (from `OnAgentRemoved`, on any thread) posts the kill in an inbox of 256. The main thread drains it each frame (`RecklessRunner`, from `TeamBattleTicker.TickHits`), starts at most one rage
and ends at most one a frame, because each of them asks the engine for one stat rebuild. The damage hook and the stat model read an immutable array that is
replaced at each start and end. A throw stands the rule down for the mission, with one `[ERROR]` line, and gives every beast his flag back. The end of a mission does too.

**Cost (estimated, not measured):** a melee blow of a man who is no beast asks one profile read more. A beast's blow walks the list of raging beasts, seldom more than
five. Without a kill by a beast the frame costs one flag test. For the line `taom.troop-roles.rage`, a melee call that lands no strike also reads that list
(a missile and a fall do not), which is empty while no beast rages.

**The check line** `taom.troop-roles.reckless` says `kills= rolls= started= extended= ended= kept_orders= landed=`. `reason=none` is a battle without a kill by a beast, `reason=no-roll-won` one
in which no roll won. It fails on a stand-down and on more starts than rolls. `landed=` counts the landed melee strikes that the rage raised (`CombatCollisionResult.StrikeAgent`).
During a crush-through the engine also asks the damage model for each contact without an agent collision (result `None`), and lands no blow after those calls
(Mission.cs:5422). A crush-through that reaches the body lands a `StrikeAgent` blow, which counts. Lines from builds before this fix name the field `blows=` and
counted the `None` calls too (38 in a battle with no landed strike). Such a line cannot pass the check, though a fail line from one still fails it. A troll lands few
strikes through the damage model: in five battles of 4 hill trolls against 30 Gondor spearmen on 2026-12-04, at most 3 of the 85 to 98 blows on the spearmen in a
battle came that way. The rest were Brute Force, slams and follow-throughs, which write their own damage outside a Fords of War match; in a match they go through the
damage model, so the rage raises and counts them. So `landed=` is often 0 after a troll battle, and the verdict needs a battle where it is not.

**Undo:** delete `fearless` and `reckless` from the `beast` row of `troop_roles.json`.

## The slow (slice 3)

Maintainer, 2026-12-02: "Spear/Pike should be a puncture effect, slows the cavalry down and adds slight bleeding effect." Since #1719 the spear and pike bleeding row is `puncture` (piercing melee hits only, see [Puncture](#puncture-1719)). The slow acts on
the mount and on nothing else. A hit on the rider, or on the mount, takes 30 percent of the speed the engine gives the mount, a second hit takes it to
45, and it ends 5 seconds after the last hit. No mount loses more than half its speed (`EffectLimits.SlowCapMax`). A skirmisher's slow is one hit of 30
percent for 4 seconds, with the javelin or with the blade.

A culture's tier multiplies the step and the cap, and the limit of 50 makes the cap of every tier the same. Of the 191 spear and pike troops on 2026-12-03, 86 have no
tier (30 percent a hit, 45 at most), 56 are uncommon (34.5 and 50), 36 rare (39 and 50), 10 legendary (45 and 50) and 3 unique (52.5 and 78.75 asked of a factor of 1.75, held to 50 and 50 by the limits). No culture names the skirmisher.

**Why 30.** The slow probe of 2026-12-02 ([the numbers](../reference/unattended-game-runs.md#the-slow-probe)) set it by a rule that was written down before
the run. The engine's ceiling follows the number exactly, but a rider who runs free shows a loss of 20 percent by 3 percent of his speed and one of 30 by 11.
So 30 is the first step that can be seen.

**Where it shows.** On riders who pass through a line and ride out, and on riders who flee. Inside a closed formation nothing shows, because the
engine holds every rider there to one pace, and 30 percent under the ceiling is still above that pace. That one pace ends in the last metres before contact
(`HumanAIComponent.GetDesiredSpeedInFormation`), so a slow can act there too. The troop page names the two cases in its last sentence. It is no
brake on a charge: the spear's knock and the rear (`setSpear`, `reach`) do that.

**Not on men on foot.** A soldier on foot walks in his formation at a pace far under his ceiling, so a slow there would cost stat updates (19 to 28
microseconds a man, [stamina.md](stamina.md)) and show nothing.

**Not on the heavy ones.** A mount over `EffectLimits.SlowedMountMaxWeight`, 1000 in the engine's monster weight, is never slowed. The installed weights on 2026-12-02: spider 250;
war ram 320; horse, camel and mule 400; warg, dire wolf and elk 500; moose 600; fell warg 650; chariot 2000; elephant and mumak 9999. A new mount falls on its side by its own weight, with no list.

**The mechanism.** The hit thread reads `Agent.RiderAgent` and `Agent.MountAgent`, two managed fields of the engine (`_cachedRiderAgent`, `_cachedMountAgent`, v1.5.7),
and posts the hit for the rider with the mount beside it. So the gate of the main thread is the rider's, and it keeps a puppet's mount out. A slowed horse stays slow
when another man, the player too, takes it. `SlowStacks` holds the stack of
each mount and the percent that its speed was last built with. The engine builds a mount's stats only when asked, so each frame asks
`Agent.UpdateAgentProperties` for the mounts whose stack and built percent differ, at most two a frame (`RefreshesAFrame`). `TroopRoleHooks.ApplyStats`, called by both stat models after the engine's
own pass, takes the percent off `MountSpeed`. The engine writes that value new in each pass, so the cut never compounds, and a stat update that something else asks for
keeps the slow. A mount leaves the list only after its end was built. When twenty mounts are hit in one frame the last one is slow ten frames later.

**A throw in the tick** stands the effects down for the mission. A mount that was slow then stays slow until the engine builds its stats for another reason (a change of its rider, a banner bearer's
fall) or the battle ends.

**Flurry (dual wielder) waits.** No troop carries the role, and an attack speed change on each hit would cost the most of any effect.

**Undo and numbers.** Delete the `slow` member of the four function rows, or change its numbers: step and cap at most 50 each.

## Careers

Slice 5 of #1690. Every career gives its hero a free innate: one effect on his own hits, and a smaller one on
the hits of the soldiers of his own party. There is no choice, no point and no level, and the tree versions,
the saves and the perk texts do not change. A career id that no longer exists gives nothing. The mapping is
the top-level `careers` block of `troop_roles.json`; no career, culture or troop id stands in code.

| Theme | The role's own row (step / cap / seconds) | The hero, 1.5 of it | Each of his soldiers |
|---|---|---|---|
| `wounds` (bleed, health a second) | 1 / 5 / 6 | 1.5 / 7.5 / 6 | 0.2 / 1 / 6 |
| `dents` (sunder, percent of armour) | 5 / 25 / 8 | 7.5 / 37.5 / 8 | 1 / 5 / 8 |
| `volley` (suppress, morale a second) | 1.5 / 4.5 / 6 | 2.2 / 6.6 / 6 | 0.3 / 0.9 / 6 |
| `dread` (demoralize, morale a second) | 1 / 4 / 6 | 1.5 / 6 / 6 | 0.5 / 2 / 6, and suppress 0.3 / 0.9 / 6 |

The share adds to what the soldier's own role and race have, held to the same limits (`CareerEffectRules.Add`).
The higher cap of the led men is why a stack accepts hits from three quarters of its value ("Stacking" above). Under
the first rule, which refused every lower cap, an army in which 10 to 25 percent of the archers are led drained up
to 5 percent less than with no career: their stack of 5.4 shut the plain archers' 4.5 out, ran out and began again.
With the rule as it is the same army drains 7 to 20 percent more, and a fully led one 20 (a simulation of the rule
with random hits, 0.3 to 2 a second on one man, 2026-12-02). Two pairs stay outside the rule. An orc's own 4 beside the 6 of a
comrade led to dread is under three quarters above 5.33; with 5 to 10 percent led and a hit every 2 seconds that costs about one
percent. A spearman's own bleed of 1 beside the 2 of a comrade led by a `wounds` career is under three quarters above 1.33; in the
same simulation a mixed army never bled the enemy less than one with no career. Since #1719 the same holds for three more rows beside a led comrade of
their own kind: the pike's 1.5 beside 2.5 and the Marksman's 0.5 beside 1.5 under `wounds`, and the crossbowman's dents of 12 beside 17 under `dents` (0.71 of it).
The plain man's hit then adds nothing while the led man's stack stands, and starts his own when it ends. Accepted: the share of a career is not cut for it (not simulated).

**Which career gets which theme.** The archetype gives it: Infantry and TwoHanded `dents`, Ranged `volley`,
Cavalry `wounds` (`byArchetype`). Fourteen heroes have a theme by hand (`heroByCareer`), where the root perk text
already names the effect: five give `dread` (`mahud_beast_rider`, `shaghana_beast_rider`, `abanissa_ivory_rider`,
`warg_scout`, `fell_rider`) and nine `wounds` (`tribesman_of_jelut`, `shaghana_zajana_tribesman`,
`abanissa_house_guard`, `uruk_berserker`, the four troll drivers `cave_troll_master`, `goblin_troll_driver`,
`misty_troll_goad` and `craig_pit_driver`, and `shadow_warrior`, who drains life). The soldiers of the 46 careers of the
15 Shadow cultures give `dread` (`troopsByCulture`: mordor, isengard, gundabad, dolguldur, goblin, mistymountainorcs,
bluecraig, empire, khuzait, aserai, battania, umbar, shaghana, abanissa, rhudaur); a career lists its cultures in order,
and the first culture with a row wins, because Gondor and Mordor careers also list `empire_w` and `empire_s`.
Khand, Umbar, Shaghana, Abanissa and Rhudaur are neutral in `execution/alignment.json` and lean to evil in
`diplomacy/war_pledge.json` ([war-pledge.md](war-pledge.md)); the careers follow the second table, and a test pins it. `ShippedCareerEffectsTests` pins the totals: hero dents 24, volley 30, wounds 32, dread 5;
troops dents 17, volley 15, wounds 13, dread 46. A new career fails its first test until the data names a theme.

**Why the soldiers' share is small.** It reaches the whole party, so it stays under one troop perk and at most
half of the row of the role that each theme copies (`TheTroopsShare_IsAtMostHalfOfTheRolesOwnRow`). The spear and the pike have a
smaller bleed than the Berserker: the share of `wounds` is 0.4 of the spear's step and as much as its cap (0.27 and 0.67 of the pike's), so a led spearman bleeds a man
by 0.7 a hit to 2 and a led pikeman by 0.95 to 2.5. A led Marksman leaves 0.45 to 1.5, less than a led crossbowman's 0.7 to 2. A led spearman's bleed is the one of the simulation: and a fully led spear army holds 57 to 100 percent more bleed on a man (the same simulation). Against the duel
calculator's 21 panel troops (the functions before #1691; 19 now) in campaign mode a line army kills 2.5 percent sooner with dents (3.5 percent against a man the
comrades have brought to the cap) and 3.6 percent with wounds; shock troops 1.5 percent; cavalry 0.2 to 0.6
percent. The morale shares are arithmetic, not a battle: three missiles 2 seconds apart take 14.4 morale from a
tier 3 man with an archer's own row and 17.3 with an archer his hero leads, and a man held at the cap falls from
50 to 10 in 20 seconds instead of 25. Dread may be half of the role and volley may not, because dread needs a
blow that wounds, so few men live through four of them, and a shield wall takes missiles all day. If a battle
shows that a player's orcs rout men too soon, set dread's `demoralize` to 0.3 / 1.2 in the data.

**Who is led.** The player's hero, and the non-hero soldiers of the party whose `LeaderHero` has the career
(`CareerTroopHooks.TryResolveTroop`, as for the troop damage perk). Not companions, not a companion's own party,
not other lords of the army, not a garrison. AI lords have no career, so they get nothing. Two men who are not
the player can have one: another co-op player's hero and a former main hero after a hero switch; each is treated as
a career hero. A Custom Battle and The Long Defeat's own waves have no party and no hero, so nothing is led there. In a story
mission of a campaign (`helms_deep_defend`) the soldiers have no party either, but the lord is the campaign's hero, so
he has his own share, and each time he returns to the field he counts again in `heroes=`.
AI lords have none, so the innate makes the player's side a little stronger and nobody else. The stacking rule that came with it acts for every side ("Stacking").

**The mechanism.** `CareerShareReader` (boundary code) reads the career book and the engine once for each man, at
his spawn on the main thread: the origin is set (`Mission.cs` line 4213, v1.5.7) before `OnAgentBuild` runs (line
4391), and is still null in `OnAgentCreated` (line 4082); and the party tables are filled by the main thread, so no hit ever looks up a leader.
`TroopRoleRuntime.Warm(Agent)` then writes the sum of his own effects and the share into a table by agent reference
(`_led`, one new `TroopTraits` for each pair of troop kind and share, reused), and the hit hook reads it with
`EffectTraitsOf`. A man warmed before the gate opens is led too: `Warm` does not test the Role Effects option,
the hooks do, once a battle (`EffectsLive`). The player's hero is named the general later by the engine and his sum
is not built again, which holds only because the captain and commander rows have no effect
(`NoHeroRow_HasAnEffect` pins it). A new stack effect of `TroopTraits` must stand in
`CareerEffectRules.Add`; `Add_CarriesEveryStackEffectOfTheTraits` fails when it does not.

**The career screen** ends "Active Effects" with "Your career adds to your own hits:" and "Your career adds to the hits
of your party's soldiers:", each followed by the effect lines of the troop page (`TroopRoleDescriber.CareerLines`). They show only
with Enable Troop Roles and Enable Role Effects on. The troop page of a soldier is unchanged: it shows the role alone.

**Undo.** Data: delete the `careers` block or one row. Player: Enable Role Effects off. Code: one commit, no migration.

## The shield wall (slice 4)

A shieldbearer whose formation stands in the order Shield Wall takes 25 percent less damage from a missile that
passes his shield and his ward. It is one conditional row on `functions.shieldbearer` (`shieldWall`, `resist.missilePercent`
25), so it uses the dynamic rules of #1652 slice 3: no new code runs in a battle, and Enable Troop Roles turns it off.
All 70 shieldbearers get the same 25, whatever their culture's tier. The troop page shows it
(`taom_troop_trait_shield_wall`); it is the one conditional row that a page shows, because the player gives the order it asks for.

**Why not a ward for each shieldbearer beside him**, as the plan said: the engine does that already with real shields (a raised shield
stops a missile 0.30 m beyond its mesh, and a wall has no gap between its men); the men who stand at the ward's limit of 0.75 would
get nothing; and a search for neighbours by 300 men once a second costs 0.06 to 0.30 ms a frame (from the logged rally pulses), against a few
managed reads for each blow.

**What it does.** Under missiles alone the man lives 1.33 times as long, from arithmetic. It stacks with the wall rows of Gondor and Isengard (8 percent): an
arrow then does 0.92 x 0.75 = 0.69 of its damage. The AI orders the wall itself under fire, so an enemy has it too. The AI leaves the wall when it charges, and while its men set their spears against riders (`BehaviorSetSpears` orders a circle, a square or a
line; the 13 shieldbearers of the `spear` variant belong to such a formation). A charge that the player orders
keeps the arrangement, so his men keep the 25. The rule asks for no direction: an arrow in the flank or the back is lessened too. Which share of the missiles the shields of a wall stop is UNVERIFIED.

**Undo and number.** Delete the `conditional` member of `functions.shieldbearer`, or change its `missilePercent` (90 at most).

### The shield wall against suppressing fire (#1719)

A soldier on foot whose formation has the Shield Wall order, who is not detached from that formation, and who either has a
shield in his hand or whose shield stopped the missile, takes no morale drain from a missile (`suppress`).

- **What still counts:** the wound itself (health damage, and any `puncture` or `slow` from a missile that got through) is
  not touched. A melee hit that demoralizes (`demoralize`) is not touched.
- **Who it covers:** every foot soldier who meets those conditions, not only the `shieldbearer` function, because any
  infantry formation can take the Shield Wall order. A detached man, a mounted man, or a man without a shield in hand whose
  shield did not stop the missile still takes suppressing fire.
- **Co-op:** the rule is asked on the main thread of the peer that owns the victim (behind the same `EffectVictims.CanAffect`
  gate as the morale drain), not on the hit thread. Whether another peer's formation arrangement agrees with the owner's is
  UNVERIFIED in a co-op run.

### The shield wall against horses (#1720)

A horse that charges a man on foot with enough mass floors him always (`ChargeKnockdownService`, Branch A: the weight
ratio and the speed decide, and no resistance is asked). A Shieldbearer who holds his place in a wall is now out of that
branch. Branch B, the weighted formula with his resistance against the charge, decides for him, as it does for a light
horse.

| Field of `chargeDefence` | Value | Meaning | Limits |
|---|---|---|---|
| `arcDegrees` | 120 | The charger stands within half of this on each side of the direction he looks | 30 to 180 |
| `maxChargerWeight` | 550 | Monster weight of the mount plus its rider | 100 to 2000 |

- **When it holds.** Role effects are on, his row has `chargeDefence` (only `shieldbearer` has it), he is on foot, his
  formation has the order Shield Wall or Square, he is not detached and he has a shield in his hand
  (`RoleEffectRunner.BehindShieldWall`), and the charge comes from the front. The Square counts because the AI of Culture
  Doctrine leaves the wall for a square when cavalry comes (`BraceDecision.Defend`, `Advance`): without it the rule would
  serve the player's walls and the AI walls that hold a gap, and no other.
- **Who still rides him down.** A horse and a camel weigh 400 and a man 80, so 480 is held. A warg (500) and an elk
  (500) with a man weigh 580, a fell warg 730, and the great beasts more: they floor him as before. So does a horse from the
  flank or from behind, and a horse whose rider is an uruk (160). The light animals (a spider 250, a ram 320) are held.
- **Whom it serves.** Branch A needs a charger of six times the man's weight. A man or an elf weighs 80, so the rule serves the
  33 human and 9 elf troops of the 70 (2026-12-03). A dwarf (100) or an orc (140 and more) was outside Branch A for a horse
  before, from every side: the line on his page is true and gives him nothing new, and his wall logs `charges_held=0`.
- **He can still fall.** The held charge goes on to Branch B, the engine's own formula: it throws him back, and it floors him
  when the damage is high against his resistance (about a third of his health for a trained shieldbearer, calculated, not measured).
- **What does not change.** The damage of the charge, the wheels of a chariot (a shield wall has its own share there), the
  chance of Unsteadied, and the engine's own rule for a hit outside its narrow cone.
- **No scale.** A kingdom's tier and a culture's factor leave both numbers alone; of two rows the later one stands (variant over function, culture over role). A career
  row with the trait is refused.
- **The seam.** `CombatMechanicsHooks.ShieldWallHoldsCharge`, set by `TroopRolesModule`, goes into the context of the
  decision as one cached delegate. The service asks it only when Branch A would floor the man, so an ordinary charge pays
  one null test. The angle is `ChargeDefenceRules.Holds`, without engine types.
- **The line.** `charges_held=` on the check line `taom.troop-roles.shield` counts the charges that it took out of
  Branch A, whatever Branch B then says. It is no part of the check's pass rule.

## Hearten (#1760)

A leader can clear the bad effects off his men. The maintainer asked for it on 2026-12-05 and chose the name: the ability is
Hearten, and the feed line is Heartened.

- **Who and how far.** The general of a side (role `commander`) rolls for every man of his side; every other hero (role
  `captain`) rolls for every man of the formation he is in, himself included, and of each formation he captains. The second
  part is for the player: in an army he does not lead, the engine puts him in the general's formation but makes him captain
  of his own troops (`GeneralsAndCaptainsAssignmentLogic.OnDeploymentFinished`). The data is the `hearten` row of each
  function in `troop_roles.json` ([troop-roles.md](troop-roles.md#hearten-1760)).
- **When.** Each living leader rolls once every 30 s: 5 % for a commander, 8 % for a captain. The first roll comes a full
  30 s after the battle starts, plus 0 to 2.25 s of stagger (one of ten 0.25 s steps), so the leaders do not all roll in one
  frame. A panicked leader skips his roll. A captain with no formation does not roll and is not counted.
- **Co-op.** Each peer rolls for each leader on its own and clears only the men it owns, so the rate for each man is the
  rate of a single-player battle, but one win is not one event for the whole side. Whether a leader that another peer
  runs has a `CommonAIComponent` here (and so can be seen as panicked) is UNVERIFIED.
- **What it removes.** On a win, one draw for the pulse picks 1 (60 %), 2 (30 %) or all (10 %) effects, and each man in reach
  loses that many of his bad effects, picked at random. The six kinds: the wound (Bleed and Puncture share it), Poison, Armour
  Dented, Mount Slowed, the morale drain (Suppressed and Demoralised share it) and Unsteadied. Health and morale already lost
  stay lost: Hearten ends effects and heals nothing. A man cleared of Unsteadied keeps its 4 s calm, so a rider cannot shake
  him again at once. A mount cleared of its slow gets its speed back at the next stat rebuild.
- **What the player sees.** The effect bar and the crosshair plate drop a cleared row on the next frame. A winning pulse of a
  leader on the player's side that cleared at least one man writes "Heartened" once in the personal combat feed.
- **The line.** `taom.troop-roles.hearten` with `sources= rolls= wins= cleansed= effects=`; `tools/ingame_checks/1760.toml`.

## Architecture

### Design Challenge

- The engine raises `OnScoreHit` on a thread it chooses. A hit may only post; every engine read and
  write waits for the main thread.
- Agent indices are reused, so every table keyed by index also holds the agent and compares by reference.
- The damage thread reads armour, so the dents need a value it can read without a lock.
- `TroopRolesMissionLogic` is at the 150-line entry point gate, so the effects tick from
  `TeamBattleTicker`.

### Solution Approach

| Part | Thread | What it does |
|---|---|---|
| `TroopRoleHooks.NoteMeleeHit`, `NoteMissileHit` | the engine's hit thread | Tests managed fields only, reads the attacker's profile, posts to the inbox |
| `RoleEffectStore` | inbox any thread (one lock), the rest main thread | 256-hit inbox, the dent table, the bleeds, the drains and the slows |
| `PaidStacks` (`BleedStacks`, `PoisonStacks`, `MoraleStacks`) | main thread | One effect that costs its man something once a second: its table, the packed list of the men who have one, their payment clocks, the counts |
| `SlowStacks` | main thread, its read on any thread | The slowed mounts, and which of them need a stat update: at most two a frame |
| `EffectStackTable` | one writer (main), readers on any thread | One value, end time and owner for each agent index, with a version so that a reader never sees half a write |
| `RoleEffectRunner` | main thread, every live frame | Pays the bleeds and the drains, empties the inbox, gates each victim, asks the stat updates of slowed mounts. A throw ends the effects for the mission after one log line |
| `TroopRoleHooks.SunderArmor` | the damage thread | Takes the dents off the armour in the two TAOM strike magnitude models |
| `TroopRoleHooks.SlowMount` | the stat pass of a mount (main thread) | Takes the slow off `MountSpeed` in the two TAOM agent stat models, through `ApplyStats` |
| `TroopRoleHooks.StunKnockdown` | the damage thread | `TroopRoleHooks.Knockdown`, the one line of the two TAOM damage models, asks the role's charge and then this |

`TroopRoleRuntime.GoLive` sets one flag, `EffectsLive`, when the mission's gate opens: true when the
option is on and some row of the data has an effect. Every hook tests that flag first. The option is
read once for each battle.

**Why the victim is gated at the drain and not at the hit.** `Agent.IsHuman`, `IsMount` and the team
relation read native memory. The hit thread reads none of them; the runner asks them on the main thread.

### Component Diagram

```
troop_roles.json (bleed, puncture, poison, poisonBlade, sunder, stun, suppress, demoralize, slow rows)
        |
  TroopRolesConfigProvider -> TraitMerge / TroopTraitsBuilder -> TroopTraits (one profile for each character)
        |
  OnScoreHit -> TroopRoleHooks.NoteScoreHit -> NoteMeleeHit, NoteMissileHit --post--> RoleEffectStore inbox
                                                                          |
  TeamBattleTicker.TickHits (main thread) -> RoleEffectRunner -> RoleEffectStore.Frame
                                              |                           |
                  Agent.Health (bleed, poison), ChangeMorale    EffectStackTable (dents)
                                                                          |
                               TaomStrikeMagnitudeModel, TaomCustomBattleStrikeMagnitudeModel (SunderArmor)

  TaomCombatMechanicsModel, TaomCustomBattleDamageModel: DecideAgentKnockedDownByBlow -> StunKnockdown
  RoleEffectStore.Frame -> SlowStacks -> Agent.UpdateAgentProperties (the mount) -> TaomAgentStatCalculateModel, TaomCustomBattleAgentStatCalculateModel -> SlowMount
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
| `puncture` | `step` | above 0 to 5 | Health a second that each piercing melee hit or wounding missile adds (paid through the bleed stack) |
| | `cap` | `step` to 15 | The most health a second |
| | `seconds` | 1 to 30 | How long the stack lasts after a hit |
| `poison` (missiles), `poisonBlade` (cut and pierce blows, bites) | `damagePerSecond` | 0.1 to 20 | Health a second; a second hit renews it and never adds to it |
| | `seconds` | 1 to 60 | How long it lasts after a hit |
| `sunder` | `step` | above 0 to 25 | Percent of the armour that each hit takes |
| | `cap` | `step` to 50 | The most percent |
| | `seconds` | 1 to 30 | As above |
| `suppress`, `demoralize` | `step` | above 0 to 10 | Morale a second that each hit adds |
| | `cap` | `step` to 20 | The most morale a second |
| | `seconds` | 1 to 30 | As above |
| `slow` | `step` | above 0 to 50 | Percent of the mount's speed that each hit takes |
| | `cap` | `step` to 50 | The most percent |
| | `seconds` | 1 to 30 | As above |
| `fearless` | | true or false | No fear, no panic. Two rows: one is enough |
| `reckless` | `chance` | above 0 to 1 in one row | The start chance at 100 morale. The sum is held to 0.5 |
| | `killMorale`, `damagePercent`, `swingPercent` | 0 to 20, 0 to 10, 0 to 10 | Morale a kill, percent more melee damage, percent more swing speed |
| | `seconds`, `killSeconds`, `maxSeconds`, `calmSeconds` | 1 to 30, 0 to 10, `seconds` to 60, 0 to 120 | The four times; never scaled, the longer of two rows stands |
| `stun` | `chance` | above 0 to 1 in one row | The chance for each hit. The sum of a troop's rows is held to 0.25 |
| | `weaponClasses` | engine `WeaponClass` names | The weapons that stun |

Two rows that name the same effect add their steps, their caps and their chances, each scaled by its
side's factor; the longer seconds stand. The sum is held to the same ranges. A troop override replaces
the effect whole.

### MCM: `Battle Balance / Troop Roles`

| Setting | Default | Effect |
|---|---|---|
| Enable Role Effects | on | Every effect above but the shield wall of slice 4 (that and its line follow Enable Troop Roles alone), and their lines on the troop page, and the career innate and its lines on the career screen. Needs Enable Troop Roles. Read when a battle starts |

### The troop page

The hover of the Role line gets one line for each effect of the troop, with its numbers, while the
option is on (`TroopRoleDescriber.AddEffects`). The stun's line shows only for a troop with one of the
stun's weapons in a battle set (`CharacterWeaponClasses.MaskOf`): 133 of the 151 shock troops have none,
and a line on the page is true for that troop (troop-roles.md, design rule 12). The suppressing fire's line shows
only for a troop with a weapon that shoots or is thrown. Two older lines had the same
fault and follow the same rule now: "Poisoned missiles" needs a weapon that shoots or is thrown, and "Missile
ward" needs a shield.

## Balance

Measured on 2026-12-02 with the [duel calculator](troop-duel-calculator.md) as it is since #1678 step 2, every troop of the role
against a panel of 19 median troops (one for each function), with and without the rows. The last column is the
[group fight simulator](troop-duel-calculator.md#the-group-fight-simulator): up to 24 troops of the role against the panel, 30 against
30, 100 fights a pair, the change of the kill margin in men of 30 (standard error 0.05 to 0.14):

| Role | Mode | Kills sooner, mean | Largest | Win share | 30 against 30 |
|---|---|---|---|---|---|
| Shock (151 troops) | Custom Battle | 5.2 % | 17.4 % (`gundabad_grunt`) | 0.229 to 0.234 | +0.41 |
| Shock | Campaign | 5.1 % | 16.2 % (`gundabad_grunt`) | 0.225 to 0.227 | +0.39 |
| Berserker (7 troops) | Custom Battle | 4.2 % | 10.5 % (`isengard_orc_berserker`) | 0.418 to 0.425 | +0.24 |
| Berserker | Campaign | 4.7 % | 13.1 % (`isengard_orc_berserker`) | 0.440, no change | +0.30 |
| Spear (167 troops) | Custom Battle | 13.6 % | 38.5 % (`dolguldur_militia_spearman`) | 0.158 to 0.170 | +0.33 |
| Spear | Campaign | 13.4 % | 38.9 % (`dolguldur_militia_spearman`) | 0.161 to 0.170 | +0.41 |
| Pike (24 troops, with the 0.5 / 1 of before 2026-12-03; now 0.75 / 1.5) | Custom Battle | 7.0 % | 13.8 % (`umbar_elite_root01`) | 0.281 to 0.286 | +0.45 |
| Pike | Campaign | 6.5 % | 13.7 % (`umbar_elite_root01`) | 0.284 to 0.292 | +0.55 |

The calculator of before gives 7.1, 1.0, 3.5 and 1.7 percent on the same data (Custom Battle). It struck every 1.1 seconds. The battles
show a blow every 5.8 seconds, so a bleed has the time to work between two blows, and a dent runs out more
often. In a duel the bleed is worth about four times more than it said, and the dents a quarter less.

Two variants were measured: a dent cap of 15 percent gives shock 4.6 percent, and a bleed of step 2, cap
8 gives berserkers 7.2 percent (largest 17.9).

**The bleed stays at 1, 5 and 6 for now.** The maintainer asked for a small bleed, and in a fight of 30 against 30 it is worth a
quarter of a man. A duel counts too little of it: a man who is hit once and then left loses 6 health over the next 6
seconds, and a duel ends with the kill. The `bleed` check line of a real battle (victims, health removed) settles the number. The
line has one count for all who bleed others, so that battle must be a Custom Battle, where no career acts, with no `spear`, `pike`,
`crossbowman`, `longbowman` or Ironpass arbalest on either side (the line also prints `punctures=` and `bolts=` since #1719).
The next step up is step 2, cap 8.

**The puncture of spear and crossbowmen is half of a berserker's step and a fifth of his cap; a pike's is half as much again, a Marksman's half of it.** The maintainer asked for a
"slight bleeding effect" beside the slow of cavalry. The table above was measured on 2026-12-02 when `spear` and `pike` carried
`bleed` on every melee blow, before #1719 moved them to `puncture` (piercing melee hits only) and added `puncture` to crossbowmen
and the three Ironpass arbalests. One hit that is not followed by another takes 3 health over 6 seconds. Under the old `bleed`
row it shortened a spearman's kills by more than a berserker's because a spearman does less damage a blow, so the same health counts for more. 14 percent of
a duel is not slight, but a duel is the case that shows it most: in a group it is less than half a man of 30, and spear
troops are ahead in 11 of 100 such fights with it and in 10 without (both modes). So the rows stay.
The larger variants were measured in Custom Battle: step 0.5 and cap 2 give spear 14.2 percent (a stack runs out before it
gets higher), step 1 and cap 3 give 21.8. Re-measuring spear, pike, crossbowmen and Marksmen in the calculator, the simulator and live
battles after #1719 is owed (UNVERIFIED).

**What the calculator cannot see:** the stun, morale, the slow (it has no riders who ride), the blows of other men on a dented man, and the bleed of a
man whose enemy turns away. Auto-resolve models none of the effects.

**What the battles show.** The men left on each side when the watch of about two minutes ended, the median and the range of the runs:

| Custom Battle, 2026-12-02 | Side | Effects off | Effects on |
|---|---|---|---|
| `roles_full`, five runs each: nearly every man on both sides has an effect | Gundabad, 951 at the start | 492 (430 to 655) | 410 (369 to 489) |
| | Rohan, 900 at the start | 374 (266 to 474) | 347 (264 to 502) |
| `roles_thousand`, four runs off and five on: all of Gundabad has one, of Rohan 150 bowmen | Gundabad, 501 at the start | 241 (212 to 346) | 294 (254 to 355) |
| | Rohan, 500 at the start | 235.5 (200 to 307) | 148 (145 to 240) |

Where both sides have effects, both gaps are inside the spread of the runs without them. Where one side has many and the other few, the side with
the effects does better, as it should. So the numbers stay as they are.

In one battle of `roles_full` the effects took 1,790 to 2,427 health by bleeding (3.3 to 3.6 for each of 535 to 727 men), let 1,004 to 1,433 blows
meet a dented armour, won 11 to 18 of 157 to 308 stun rolls and stunned 11 to 15 men, drained 3,727 to 4,797 morale from 1,292 to 1,669 men, and slowed 28 to 60 mounts.

**The numbers of the two morale effects are still start values.** A Custom Battle proves that the effects work.
They are judged in a campaign battle, because a Custom Battle routs men sooner (factor 1 above).

## Performance

The acceptance rule is [perf-method.md](../ai-includes/perf-method.md) section 8.

| Path | Runs | Cost in steady state | Cap |
|---|---|---|---|
| Hit, armour read or stun, option off or no row | each such call | one flag test | n/a |
| Hit, option on | each hit that scores, melee or missile | field tests, one profile read, one lock around a few stores for a role with an effect | 256 hits a frame; a further hit is dropped and counted |
| Hit by a man a career leads, or by a man who is not led while one is | each such hit | one volatile flag more; when somebody is led, one concurrent dictionary read by agent reference (no lock, no allocation, about 20 ns, ESTIMATE); a led man skips the profile read; a hit that posts and did not post before costs 42 ns (measured in slice 2) | at most 256 x 62 ns = 16 microseconds a frame |
| Spawn of a man in a campaign battle, with Enable Role Effects on or off | each spawn | one party lookup; with a leader one dictionary read more; for a led man seven to nine reads, one write and two small allocations (the archetype's name, the cultures' enumerator), and one new `TroopTraits` for each pair of troop kind and share | n/a |
| Armour read | each blow the strike model prices | one more flag test until the mission's first dent, then a few array reads for every blow | n/a |
| Stun | each blow of a stunning role with its weapon | one roll; one stat model call when the roll wins (1 in 15 to 1 in 20, by culture) | n/a |
| Stat pass of a mount | each stat update the engine does | one more flag test until the mission's first slow, then a few array reads | n/a |
| Frame with slowed mounts | each frame | one pass over them (an array read and a compare each) until two of them needed an update; a stat update of a mount is 2.0 microseconds, 2.5 at the 95th percentile (the slow probe) | 2 updates, about 5 microseconds a frame |
| Frame with a cart on the field | each frame | two carts look, or the share that keeps 5 looks a second for each: each look reads the position of every man on foot of the enemy teams through the engine's pointer (no native call, six compares a man), and asks the engine only about the men inside the box; UNMEASURED, about 5 to 10 microseconds a cart with 1,000 enemies (ESTIMATE) | 2 carts, 4 blows |
| Frame, nobody hit and nobody who pays | each frame | one clock write, a few reads | n/a |
| Frame with work | each frame | the inbox, and one pass each over the men who bleed and the men who are shaken; for each man at most once a second one health write, or one morale read, one loss (model, career, race, role) and one morale write | the agents alive, at most 32,768 indices |

**The reason lines (#1737 to #1740).** Four counts feed the lines `walls`, `holds`, `rage` and `career-lead`: one
interlocked add for each suppressing missile on an enemy man, each crushing verdict with the held-block gate open, each melee
call of a raging beast that lands no strike, and each spawn that no career leads. None takes a lock or allocates (the tests
`WallStateOf_AndItsCount_AllocateNothing`, `HoldsAgainst_AMissAndAHold_AllocateNothing` and
`RecklessDamage_ACallWithNoLandedStrike_AllocatesNothing`). The four lines are written once, at a mission's end; their time
is UNMEASURED. They stay until the four checks pass.

Nothing allocates after the process has made its tables (about 5.5 MB, once):
`HitFrameAndRead_AllocateNothing` measures it. No path recalculates a man's stats; the slow recalculates a mount's.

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

The career innate (slice 5) puts more men into the paid lists: slice 2's probe gave 82 microseconds a frame when all
2,000 men bleed and are shaken, without the engine's setters, and each man pays once a second. The table of led men
holds about 50 KB for 500 men (ESTIMATE) and is let go at the mission's end. Until then it also holds the engine's
objects of the led men who died, which the engine itself would let go (their size is UNVERIFIED).

**The verdict: green** (2026-12-02, engine v1.5.7, a Debug build of `96e6657eb`, `python tools/run_command_trial.py --steps roles_full`: 1,851 soldiers,
1,464 to 1,635 alive on the mean). Ten battles in the order off, on, on, off, on, off, off, on, on, off. The control had every effect row and the `careers`
block out of the deployed `troop_roles.json`, and each log of that side says `effects result=skip reason=effects-off`.

*The budget:* 3,402 to 3,840 hits a battle, no hit dropped, 303 to 367 ms in all, so 0.034 to 0.038 ms a frame where 0.1 is the limit. The longest
that the effects took in one frame was 2.3 to 2.9 ms. In the battle of 1,001 soldiers it was 0.014 to 0.019 ms a frame.

*The A/B:* the median of five battles a side, and the range of the battles without effects:

| | Off | On | Gap | Range of off |
|---|---|---|---|---|
| `avgMs` | 12.66 | 12.98 | +0.32 | 1.21 |
| `p95Ms` | 16.00 | 16.32 | +0.32 | 2.00 |
| `mainMs` | 10.30 | 10.30 | 0.00 | 1.39 |
| frames over 33 ms | 2 | 3 | +1 | 2 |

Every gap is inside the spread, also by phase (1,700 to 2,000 men alive, 1,400 to 1,700, 1,100 to 1,400 and 800 to 1,100). A gap under about 1 ms a frame
is not visible in an A/B of this size, which is why the budget is counted beside it. The run folders are `E:/Temp/command-trial-runs/20261202-204205` to `-210951`, on the maintainer's desktop.
A series of nine battles before it had an open gate on its "off" side and other programs beside it, so it decides nothing on the cost
([RCA](../reviews/rca-role-effects-control-2026-12-02.md)).

**Owed:** the same numbers in a campaign battle with a led party. They should be close to these (not measured), because nearly every man of this battle has an effect
already: a career adds one dictionary read to a hit, and the hits of its men to the paid lists. If that battle is ever amber, the first cut is `suppress` out of
dread's troops, because it takes the most men out of the paid list.

## Key Files

All under `Main/Features/TroopRoles/` unless a path is given.

| File | Purpose |
|---|---|
| `Domain/EffectTraits.cs` | The ranges, the morale floor, `StackTrait` and `StunTrait` |
| `Domain/EffectStackTable.cs` | One value for each victim, read without a lock |
| `Domain/PaidStacks.cs` | The bleed, the poison and the morale drain: who pays, when and how much |
| `Domain/SlowStacks.cs` | The slowed mounts and the stat updates they need |
| `Domain/RoleEffectStore.cs` | The inbox, the dents, the counts; `IRoleEffectWorld` is its view of the engine |
| `WheelsKnockdownService.cs`, `Domain/WheelsStore.cs`, `Hooks/WheelsRunner.cs` | The wheels of a chariot: the rules, the schedule with its cooldowns, the engine side |
| `Domain/UnsteadyTable.cs` | Who is unsteadied or calm, read without a lock |
| `Domain/RecklessStore.cs`, `Hooks/RecklessRunner.cs`, `Hooks/TroopRoleHooks.Beasts.cs` | The beasts: kills, rolls, the rage and its end; the engine side; the fearless gate, the damage and the swing |
| `Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs`, `TaomCustomBattleMoraleModel.cs` | No morale change for a fearless beast |
| `Main/Features/CareerSystem/Hooks/CareerTroopHooks.cs` | `ScaleFearDrain` and `VictimFearFactor`: the one place every fear passes but the three that "One place for every fear" names |
| `Hooks/RoleEffectRunner.cs` | The engine side: the victim gate, the health setter, the morale, the stand-down |
| `Main/Features/DreadAura/Hooks/MoraleShock.cs` | `LossOf`: what a fear costs this man, shared with the signature strikes, the hero abilities and the troll's roar |
| `Hooks/TroopRoleHooks.Effects.cs` | `NoteMeleeHit`, `NoteMissileHit`, `SunderArmor`, `SlowMount`, `Knockdown`, `StunKnockdown` |
| `Hooks/TroopRoleHooks.Marksman.cs` | `ApplyStats`, the one line of both stat models: a man's marksman values, a mount's slow |
| `Hooks/TroopRoleHooks.Poison.cs` | `NoteScoreHit`: a missile, a horse's charge and a melee hit go to their effect hooks while the effects are on |
| `Hooks/TroopRoleRuntime.cs` | `GoLive`, `EffectsLive`, the store, the two resistance reads of the stun, `Warm(Agent)` and `EffectTraitsOf` (the led men) |
| `Domain/CareerEffects.cs` | `CareerTheme`, `CareerEffectsConfig` (which theme a hero and his soldiers take), `CareerEffectRules.Add` |
| `CareerConfigReader.cs` | The `careers` block of the data |
| `Hooks/CareerShareReader.cs` | The career book and the party, read once for each man at his spawn |
| `TroopRoleDescriber.cs`, `TroopRoleResolver.cs` | `CareerLines`, for the end of the career screen's Active Effects; the shield wall's line and `ShieldWallMissilePercent`, the number it shows |
| `Hooks/TeamBattleTicker.cs`, `Hooks/TroopRolesMissionLogic.cs` | `TickHits`, the main thread's call of every live frame |
| `Main/Adapters/CharacterWeaponClasses.cs` | The weapon classes of a character's battle sets, for the stun's line on the page |
| `Domain/TraitMerge.cs`, `Domain/TraitValidator.cs`, `Domain/TroopTraitsBuilder.cs` | Merge, ranges, the built profile |
| `TroopRoleService.cs` | `SunderArmor`, `SlowedSpeed`, `StunLands`, `FearFactor`, `RankFactor` |
| `TroopRoleChecks.cs`, `TroopRoleTelemetry.cs`, `TroopRoleSnapshot.cs` | The check lines and their counts |
| `Models/TaomStrikeMagnitudeModel.cs`, `Models/TaomCustomBattleStrikeMagnitudeModel.cs` | The dented armour |
| `Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs`, `TaomCustomBattleDamageModel.cs` | The stun |
| `Main/_Module/ModuleData/troop_roles/troop_roles.json` | The rows |
| `tools/troop_duel_roles.py`, `troop_duel_engine.py`, `troop_duel_fight.py`, `troop_duel_sim_model.py` | The same merge, dents, bleed and puncture in the duel calculator and simulator |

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
- `RoleEffectSlowTests`: the slowed mounts: start, cap, end, two updates a frame, a dead mount, a reused index, who is never slowed.
- `WheelsKnockdownTests`: the strip, the way, the chances, the schedule, the cooldown, the data, the check line.
- `EffectTraitTests`: the JSON rows, the ranges, the merge, the build.
- `RoleEffectHooksTests`: which hits post, a hit on a rider and on his mount, the armour read, the mount's speed, every gate of the stun.
- The `Unsteady_` tests of `RoleEffectStoreTests`, `RoleEffectHooksTests` and `ShockResistHooksTests`: the state, the calm seconds, a reader against a writer, the morale, the player, the weaker blow, the one fear factor.
- `RecklessAndFearlessTests`: the kills, the chance, the longer rage, the limit, the calm, the kept orders, the stand-down, the damage, the swing, every fear that passes a beast by.
- `RoleEffectChecksTests`: the check lines, the counts, the service's rules.
- `CareerConfigTests`, `CareerEffectRulesTests`: the `careers` block and the sum.
- `ShippedCareerEffectsTests`: the shipped block against the 91 careers, `alignment.json` and `war_pledge.json`.
- `TAOM.Tests/Features/CareerSystem/CareerScreenVMTests` `ActiveEffects_EndWithTheBattleEffects`: the panel.
- `RoleEffectRunnerTests`: the flag, the clock that moves with no work, a hit on an agent of no mission.
- `RoleEffectWiringTests`: the models, the ticker and the mission logic ask the hooks in the right order.
- `TroopRoleDescriberEffectTests`, `TroopRoleDescriberWallTests`: the troop page lines.
- `ShippedConditionalRowsResolveTests`: every shieldbearer has the wall's rule, and only the wall switches it.
- `ShippedRoleEffectsTests`: the shipped rows through the real resolver; no other role or race has an effect.
- `TAOM.Tests/Features/DreadAura/MoraleShockPinTests`: the order in which a fear is lessened; `LossOf` writes nothing.
- `tools/tests/test_troop_duel.py` (`RoleEffectTests`, `test_role_effect_literals`) and `tools/tests/test_troop_duel_sim.py` (`EffectTests`): the calculator's and simulator's side.

## How to verify in game

**Preconditions:** a build from this feature; `Enable Troop Roles` and `Enable Role Effects` on (both are
the default). No new campaign is needed.

1. Custom Battle: berserkers, mace-armed shock infantry and archers against an armoured infantry line with
   shields. At the battle's end the TAOM log holds ten lines, judged by
   `python tools/ingame_verdict.py --issue 1690` (`charged` and `wheels`: `--issue 1719`; `reckless`: `--issue 1739`; `career`: `--issue 1737`; morale `walled=`: `--issue 1738`):

   | Line | Pass | Skip |
   |---|---|---|
   | `taom.troop-roles.effects` | `hits= dropped= slowest_ms= total_ms=` | `reason=effects-off`, `reason=no-hits` |
   | `taom.troop-roles.bleed` | `victims= ticks= health= strongest= punctures= bolts=` | `reason=none`, `reason=none-paid victims=` |
   | `taom.troop-roles.charged` | `rolls= won= shaken= morale= weaker=` | `reason=no-rolls`, `reason=none-shaken` |
   | `taom.troop-roles.reckless` | `kills= rolls= started= extended= ended= kept_orders= landed=` | `reason=none`, `reason=no-roll-won kills= ...` |
   | `taom.troop-roles.wheels` | `carts= rolls= floored= resisted=` (and `refused=` with more than 64 carts) | `reason=effects-off`, `reason=no-carts`, `reason=no-rolls`, `reason=none-floored` |
   | `taom.troop-roles.sunder` | `victims= blows= strongest= bolts=` | `reason=none`, `reason=none-used victims=` |
   | `taom.troop-roles.stun` | `rolls= won= stuns=` | `reason=no-rolls`, `reason=none-stunned rolls= won= stuns=` |
   | `taom.troop-roles.morale` | `victims= ticks= morale= strongest= missiles= shields= walled=` | `reason=none`, `reason=none-paid victims= walled=`, `reason=walled walled=` |
   | `taom.troop-roles.slow` | `victims= refreshes= strongest=` | `reason=none`, `reason=none-built victims=` |
   | `taom.troop-roles.career` | `heroes= troops= hits=` | `reason=effects-off`, `reason=no-career`, `reason=no-hits heroes= troops=` |

   Four more lines say why one of the four owed checks (#1737 to #1740) was not reached. None is a check of its own, and no manifest reads them:

   | Line | Fields | Skip | Read beside |
   |---|---|---|---|
   | `taom.troop-roles.walls` | `walled= open= detached= no_shield= mounted=`: each suppressing missile on an enemy man whose morale the effect store may change, shut out or the first reason the wall let it through | `reason=none`, `reason=none-walled ...` | `morale` with `walled=0` (#1738) |
   | `taom.troop-roles.holds` | `crushes= held= no_wall= detached= mounted= beast=`: every crushing verdict, and why `holdBlock` did not hold one on a man who can hold his block (in a campaign a career's crush hold runs after it) | `reason=no-crushes`, `reason=none-held ...` | `shield` with `blocks_held=0` (#1740) |
   | `taom.troop-roles.rage` | `landed= unlanded= blocked= other=`: a raging beast's melee calls, and why one landed no strike | `reason=none`, `reason=none-landed ...` | `reckless` with `landed=0` (#1739) |
   | `taom.troop-roles.career-lead` | `heroes= troops= no_leader= no_career= no_theme= no_rows= fault=`: the men a career led at their spawn, and why another was not led | `reason=effects-off`, `reason=none`, `reason=none-led ...` | `career` that does not pass (#1737) |

   With rows in the careers block, a Custom Battle names every man `no_leader`.
   `effects` fails with `reason=stood-down` after a throw in the tick. `stun` fails when a count cannot be true.
   `hits` counts every hit the inbox took, before the main thread refuses a horse, a friend
   or another peer's soldier. A `dropped` above 0 is a fail of the issue's check although its line says
   `result=pass`: the manifest reads the number.
   In a Custom Battle no career acts: `career` skips with `reason=no-career`. In a campaign the hits of a career's
   men also reach `bleed`, `sunder` and `morale`, so a pass there no longer speaks for Berserkers, spearmen, pikemen, shock troops or orcs
   alone (their manifest checks say "in a Custom Battle").
2. The same battle with `Enable Role Effects` off: `effects` skips with `reason=effects-off`, and the
   other eight skip.
3. On the encyclopedia page of `isengard_orc_berserker`, hover the Role line: the bleed line shows 1.5, 6
   and 7.5. On that of `gundabad_sword_warrior`, who carries a mace, it shows the dents and the stun; on that
   of `dg_uruk_warrior`, who has only a sword, the dents and no stun. The page of `urukhai_pikeman` shows the
   puncture line with 1.13, 6 and 2.25 (Isengard names the pike legendary: 1.5 times 0.75 and 1.5). The page of `dale_longbowman`
   shows 0.38, 6 and 0.75, and that of `urukhai_crossbowman` the puncture and the dents. An
   orc's page shows the line that begins "Demoralises", and an archer's the line that begins "Suppressing fire". A person must look.
   A chariot: Custom Battle, `wainrider_war_chariot` against infantry on foot, the cavalry on Charge. `wheels` passes with `carts=`, `rolls=` and `floored=` above 0
   (`python tools/ingame_verdict.py --issue 1719`). Men beside the wheels fall away from the cart, and a man alone in its way is struck by the animals as before. The page of
   `ironpass_ram_chariot` shows 52 percent, `wainrider_raider_chariot` 60 and `wainrider_warlord_chariot` 70. A person must look.
   Riders: Custom Battle, shock cavalry against infantry on foot, on Charge. `charged` passes with `won=`, `shaken=` and `morale=` above 0
   (`python tools/ingame_verdict.py --issue 1719`).
4. Archers against an infantry line with shields, no orcs on either side, with the option on and off: compare how
   many men of the line rout. Keep `Enable Culture Doctrine` off (its default): with it on, dwarves, elves and
   Isengard never rout. The issue's `morale` check passes only with `missiles=` and `shields=` above 0. A second
   short battle, orcs with no archers on the field, reaches the `morale-blows` check. A third, a Custom Battle of spearmen or pikemen with no
   Berserker, crossbowman or Marksman on the field, reaches `bleed-slight`: its `strongest=` is at most 2.25.
5. Careers, with a save from before this build (it also proves that no save data changed), both options on.
   a. The career screen: "Active Effects" ends with "Your career adds to your own hits:" and "Your career adds to the
   hits of your party's soldiers:", each with its sentence and numbers. Scroll to the end: nothing is cut off. A person must look.
   b. Gondor, an infantry career, a party of line infantry with no shock troops, against a lord: `career` (#1737, `--issue 1737`) passes with
   `heroes=1`, `troops=` about the men he fielded (reinforcements count) and `hits` above 0, and the log's `sunder` line
   has victims. `hits=` counts the hits that the share itself adds to: here blows and, since #1719, missiles that wound the man himself.
   The manifest's `sunder` check itself passes in a Custom Battle only. When `career` does not pass, `career-lead` says why nobody was led.
   c. Harad or Umbar with no orc, no archer and nobody who throws on either side: `morale` passes with `missiles=0`. That is the dread
   of men.
   d. One of these with 900 to 1,000 men: `slowest_ms` and `total_ms` of `effects`, and the same battle with the option
   off. The Custom Battle's cost is measured ("Performance"), a led party's is not. The routs on both sides are the verdict on the morale numbers.
   e. Co-op, owed: one session with two players, where no hit may be paid twice.
6. The shield wall (slice 4), Enable Culture Doctrine off. The Role hover of `mordor_uruk_shieldguard` shows its line, and with Enable Troop Roles off the line
   is gone. 50 or more of them under the fire of Mirkwood bowmen for two minutes: `taom.troop-roles.damage` has `dynamic=` above 0 in the order
   Shield Wall and `dynamic=0` in Line. A person must look and order.
7. The slow (slice 3): AI riders against spearmen in a Custom Battle. Follow the riders who come out on the far side of the line: those that were hit ride
   slower for some seconds. `slow` passes with `victims=` and `refreshes=` above 0. The Role hover of `mordor_orc_impaler` shows 39%, 5 s and 50%, and that of
   `gondor_har_skirmisher` 30%, 4 s and 30%. A person must look.
8. OWED: one Long Defeat defence and one `helms_deep_defend` story mission, each with the option on and off,
   because only their defenders can be worn down. Winged Terror stops at 35 morale in The Long Defeat so that routs
   do not cascade ([phase2-plan.md](long-defeat/phase2-plan.md), D7). This drain stops at 10, so a higher floor in
   these modes is the lever if the walls break too soon.
9. OWED (#1719, judged by `python tools/ingame_verdict.py --issue 1719` against `tools/ingame_checks/1719.toml`; since 2026-12-04 the Shield Wall check is
   #1738 and the reckless check #1739, each with its own manifest):
   a. Custom Battle of spearmen or pikemen against infantry on foot, with no Berserker, crossbowman or Marksman on either side:
      `taom.troop-roles.bleed` passes with `punctures=` above 0 and `bolts=0`.
   b. Custom Battle of crossbowmen against shield infantry ordered into Shield Wall: `taom.troop-roles.bleed` passes with
      `bolts=` above 0, and `taom.troop-roles.morale` writes `walled=` above 0 (either on `result=pass` or on
      `result=skip reason=walled walled=`; #1738, `--issue 1738`). With `walled=0`, `taom.troop-roles.walls` says where the missiles met the wall.
   c. A person must check what logs cannot prove: encyclopedia lines for spearmen, pikemen, crossbowmen, the three Ironpass
      arbalests and shieldbearers; spear swings and blocked bolts leaving no puncture; detached or unshielded men in a Shield
      Wall still taking suppressing fire; melee demoralize unaffected by Shield Wall; and a co-op session.

   d. Trolls or Bear-wardens (`anduinvale_bear_warden`) against infantry in a Custom Battle: `taom.troop-roles.reckless` (#1739, `--issue 1739`) passes with `started=` and `landed=` above 0
      (a troll battle often ends with `landed=0`; then `taom.troop-roles.rage` says why). A person must see that a troll which the message line names
      leaves its formation, obeys no order, and comes back; and that no troll flees. A siege with gate breakers: `kept_orders=` counts and the breakers go on with the gate.

10. OWED (#1760, `python tools/ingame_verdict.py --issue 1760`): a campaign field battle of over two minutes with lords on
    both sides and effects landing (berserkers and archers). Only a hero has the commander or captain role
    (`TroopRoleRuntime.ProfileOf`, `character.IsHero`), and a Custom Battle of the command trial fields none: two `roles_show`
    runs on 2026-12-05 (`E:/Temp/command-trial-runs/20261205-024311`, `-024837`) wrote `reason=no-sources`. `taom.troop-roles.hearten` passes with `wins=`, `cleansed=` and `effects=`
    above 0. A person checks the "Heartened" line in the feed, the rows that leave the bar and the plate, and a cleared mount's speed.

## How to give a role an effect

1. Add the `bleed`, `puncture`, `sunder`, `stun`, `suppress`, `demoralize` or `slow` row to the function (or the race or troop override) in
   `troop_roles.json`, inside the ranges above.
2. Run the duel calculator for the role before and after ([troop-duel-calculator.md](troop-duel-calculator.md)).
3. Change the expected roles in `ShippedRoleEffectsTests.EveryShippedTroop_HasTheEffectsOfItsFunction_AndOnlyThose`.
   A career theme takes `bleed`, `sunder`, `suppress` and `demoralize`, and no `slow` (`CareerConfigReader`).
4. Run `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId= --filter "FullyQualifiedName~TroopRoles"`.

## Open points

- **Careers.** A profile is shared by every agent of a character, so a career's share is a
  table for each agent, filled when he spawns. The slow has no theme: the three javelin careers (`pezarsani_javelineer`,
  `shaghana_chatak_javelineer`, `abanissa_jiret_javelineer`) keep the theme of their archetype.
  The shield wall is no effect of a hit, so the `careers` block does not carry it. A choice by the player
  (fork options through the generator) would need new passive types, labels in 12 languages and higher tree
  versions with refunds: only if he asks.
- **Seen in play.** A bleed shows only as a health bar that falls. A small burst of blood on a payment
  (`Agent.CreateBloodBurstAtLimb`) is an idea; its cost was not read.

## Changelog

- 2026-12-05 (#1760), on the maintainer's words: Hearten. Commanders and captains may clear bad effects from their side or
  formation ("Hearten (#1760)"), with the feed line Heartened and the check line `taom.troop-roles.hearten`. Not played yet.
- 2026-12-04 (#1735): `weaker=` on `taom.troop-roles.charged` counts only a melee call that struck an agent, as the damage line does
  ([troop-roles.md](troop-roles.md)).
- 2026-12-04 (#1737 to #1740): #1690, #1719 and #1727 closed. Their four checks that no battle had reached moved to one issue each, with its own manifest:
  `1737.toml` (`career`), `1738.toml` (`morale-walled`), `1739.toml` (`reckless`) and `1740.toml` (`shield.held`, [troop-roles.md](troop-roles.md)). Four lines at a
  battle's end say why each was not reached: `walls`, `holds`, `rage` and `career-lead` ("How to verify in game", step 1). 32 check lines at a mission's end now.
- 2026-12-03 (#1719), on the maintainer's words: beasts are fearless (`fearless`) and may become reckless by a kill (`reckless`, both on the function `beast`), with the check
  line `taom.troop-roles.reckless`. Not played yet.
- 2026-12-03 (#1719), on the maintainer's words: riders unsteady men on foot (`unsteady` on the seven mounted functions), with the mark Unsteadied, a row in the player's effect
  bar and the check line `taom.troop-roles.charged`. Every fear passes one factor of the victim, so the role's fear resistance acts on roars, shocks and abilities too. Not played yet.
- 2026-12-03 (#1719), on the maintainer's words: the wheels of a chariot knock men down (`wheels` on `charioteer` and `machinery`), with the mark Knockdown and the check
  line `taom.troop-roles.wheels`. Not played yet.
- 2026-12-03 (#1719), on the maintainer's words: the pike's puncture 0.75 / 1.5 (was 0.5 / 1), a `puncture` 0.25 / 0.5 on `longbowman`, a `sunder`
  4 / 12 / 8 on `crossbowman` and the three Ironpass arbalests, and a missile that wounds now leaves the attacker's `sunder`. The numbers of the effects
  show two decimals. `bolts=` in `taom.troop-roles.sunder`. The reload and piercing values: [troop-roles.md](troop-roles.md) "Bows part ways (#1719)".
- 2026-12-03: the Unique tier (#1716, factor 1.75, [troop-roles.md](troop-roles.md) "The Unique tier (#1716)"). Every effect that a tier scales scales by 1.75 for a unique troop and stays under its limit: the three unique spear troops (`harad_serp_guard`, `mirkwood_palaceguard`, `umbar_elite_root0000`) wound for 0.875 a hit up to 1.75 (a bleed that day, a `puncture` since #1719) and slow with a step and a cap of 50 (the limits); the two unique berserkers bleed 1.75 up to 8.75; the unique shock troops of Dol Guldur dent 8.75 a hit up to 43.75; every unique archer suppresses with step 2.625 and cap 7.875.
- 2026-12-03: Dale (`sturgia`) names `spear` legendary (the maintainer: "Dale should get legendary spear infantry"), so its four spear troops bleed 0.75 a hit up to 1.5 (was 0.65 and 1.3) and slow 45 percent a hit (was 39), the cap staying at 50. Gundabad and its raiders name `berserker` legendary the same day: bleed 1.5 up to 7.5 (was 1.3 and 6.5). Dented armour of the shock troops of Gundabad (6.5 to 7.5 a hit, cap 32.5 to 37.5) and of Dol Guldur (5 to 7.5, cap 25 to 37.5) follows their new legendary `shock`. The counts above are redone for the day.
- 2026-12-03 (#1720): the poison is one of the role effects. Its own store and runner are gone, `PoisonStacks` pays beside the bleed, `poisonBlade` poisons with melee blows and bites,
  the shared variants `venom_blade` (28 troops) and `venom_arrow` (16) name their troops by the rule member `troops`, and the option Enable Role Effects now switches the poison too.
- 2026-12-03 (#1726): every effect that lands counts as a use for the battle report ([battle-role-report.md](battle-role-report.md)).
- 2026-12-03 (#1719): new `puncture` stack trait (same bounds as `bleed`, pays through the victim's single bleed stack:
  piercing melee hits when the attacker has it, and missiles that wound the man himself; never `bleed` on missiles). Moved
  `spear` and `pike` from `bleed` to `puncture` 0.5 / 1 / 6, added it to `crossbowman`, and added it as override `traits` on
  `ironpass_arbalest`, `ironpass_veteran_arbalest` and `ironpass_sharpshooter`. Shield Wall shuts out missile `suppress` for
  a foot soldier who is not detached and holds a shield or whose shield stopped the missile (wound and melee `demoralize`
  untouched; checked on the main thread of the peer that owns the victim). Added `punctures=` and `bolts=` to `taom.troop-roles.bleed`,
  `walled=` and `reason=walled walled=` to `taom.troop-roles.morale`, `tools/ingame_checks/1719.toml`, and calculator/simulator support. In-game verification owed.
- 2026-12-03 (#1719, #1722): the effects act on the player (`EffectVictims`), and the game's damage settings scale a wound on him and, in a
  campaign, on the men of his party. The effect bar shows him what he has ([battle-hud.md](battle-hud.md)), and every effect has one mark
  (`TroopMarkLook`) on the troop page, in the tree, under the crosshair and on the company markers and cards ([troop-roles.md](troop-roles.md)).
- 2026-12-02: the cost measured in ten battles of 1,851 soldiers (the step `roles_full`): green. The numbers stay.
- 2026-12-02: slice 5 (#1690). The career innate: the `careers` block of `troop_roles.json`, `CareerShareReader`, the table of
  led men in `TroopRoleRuntime`, the sixth check line `taom.troop-roles.career`, and the two groups of lines on the career screen.
  The stacking rule changed for every side: a hit with at least three quarters of the value held keeps it alive.
- 2026-12-02: slice 3 (#1690), second part: the `slow` row on `spear`, `pike`, `skirmisher` and `mounted_skirmisher`, `SlowStacks`, the mount's
  branch of `TroopRoleHooks.ApplyStats`, the seventh check line `taom.troop-roles.slow`, one line on the troop page. A hit on a mount is posted for its rider now, so an archer's
  arrow in a horse no longer counts in `missiles=`, and a melee hit on a ridden mount counts in `hits=` only when it slows.
- 2026-12-02: slice 3 (#1690), first part: a slight `bleed` row on `spear` and `pike`.
- 2026-12-02: slice 4 (#1690). The shieldbearer's shield wall: one conditional row, its line on the troop page.
- 2026-12-02: slice 2 (#1690). One morale stack on the victim: suppressing fire for the five archer roles and
  `demoralize` for the orc, goblin and Uruk races; the fifth check line; two lines on the troop page;
  `MoraleShock.LossOf` taken out of `Apply`.
- 2026-12-02: slice 1 (#1690). The stack table, the store and its runner; bleed for berserkers, dented
  armour and the stun for shock infantry; the MCM option; the troop page lines; four check lines; the
  duel calculator's bleed and dents.

## GitHub Issue

- **Issue:** #1690: [Role effects: stacking battle effects per troop role](https://github.com/haterade22/TAOM/issues/1690); #1719 (puncture and shield wall against suppressing fire)
- **Status:** Closed 2026-12-04. The checks a person owes are #1737 to #1740, and the `[[human]]` claims of the manifests.
