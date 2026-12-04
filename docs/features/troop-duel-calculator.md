# Troop Duel Calculator

## Overview

`tools/troop_duel.py` rates every troop that has a role (#1649) by duels: one man against one man,
worked out in the engine's own blow arithmetic, with no game run. It writes one JSON of every number
and one self-contained HTML report with sortable, filterable tables in light and dark. It is a
read-only balance tool (#1670); it changes no game file. Two tools stand beside it (#1678):
`troop_duel_fit.py` compares its constants with recorded battles, and `troop_duel_sim.py` fights two groups
blow by blow on the same arithmetic ([below](#the-group-fight-simulator)).

## Why This Exists

- **Vanilla behavior:** Bannerlord has no tool that says which troop beats which. Its encyclopedia
  shows stats, not outcomes, and a battle takes minutes to run and is noisy.
- **TAOM requirement:** the troop roles (#1649, #1652) add trait rows by weight, function, culture,
  race and troop, and the design v2 data adds specialty tiers, assassins and war machine traits. A
  balance pass needs to see, for every troop, how it fares against the others of its role and across
  roles, and where a kingdom or a factor stands.
- **Without this feature:** balance is judged one battle at a time, and a factor that changes little
  is not seen.

## Architecture

### Design Challenge

Most of a fight is native: where a blow lands, whether the AI blocks, how it aims, how fast a man
runs. The managed code gives the blow arithmetic (magnitude, armour, bone and skill multipliers,
shield damage, horse charge). The calculator ports that arithmetic and states every number it had to
choose as a named constant, so a reader can see and change each one.

### Solution Approach

A small Python package under `tools/`, one module a job:

| Module | Job |
|---|---|
| `troop_duel.py` | The CLI. Builds the entries, the round robins and the report document; writes the JSON and the HTML |
| `troop_duel_constants.py` | Every chosen number, with its reason, and the `ASSUMPTIONS` list the report prints |
| `troop_duel_roles.py` | A port of the game's trait merge (`TraitMerge.Combine`, `Replace`, `TroopRoleResolver`) |
| `troop_duel_engine.py` | The blow arithmetic of the engine (`MissionCombatMechanicsHelper`, the two damage models, `TroopRoleService.Scale`) |
| `troop_duel_fight.py` | One duel: missile phase, walk in, opening charge, melee, and the time to kill each way |
| `troop_duel_data.py` | Loads troops, items, shields, horses, race Monsters and the combat config, and builds each fighter |
| `troop_duel_report.py` | Scores, round robins, the report tables, the pairs to check |
| `troop_duel_html.py` | The HTML page |
| `troop_duel_sim_model.py` | The group fight: each man's health, shield, missiles, target and morale, blow by blow with dice (#1678) |
| `troop_duel_sim_score.py` | What the model rests on, read again from recorded battles, and its error against them |
| `troop_duel_sim.py` | The simulator's CLI: a forecast of a pair, or the score against results files |

It reuses the existing tools: `melee_damage` and `melee_catalogue` price the crafted weapons,
`taom_schema` prices the placeholders and the armour, `ranged_ladder` gives tiers, display names and
flight range, and `rebalance_troops.troop_battle_rows` reads the battle sets.

### Component Diagram

```
troop_roles_generated.json + troop_roles.json      troops/*.xml        install + repo items
              |                                         |                      |
     troop_duel_roles (trait merge port)        troop_duel_data (troops, items, Monsters)
              \                                         |                      /
               \----------------------> fighters <------------------------------/
                                            |
                         troop_duel_fight (one duel) + troop_duel_engine (one blow)
                                            |
                              troop_duel_report (scores, round robins)
                                            |
                          troop-duel.json + troop-duel.html (troop_duel_html)
```

### The trait merge port

For each troop, in the order of the roles-ranged branch's `TroopRoleResolver`: the weight row and the
function row (with each variant of the troop's role added at factor one first, #1691) are combined (each scaled by its scale times the culture factor), then the assassin row
(scaled by the assassin tier factor when the data has one), then the assassin block's `rangedTraits`
row at the same factor when the troop's function shoots (bowman, crossbowman, horse archer,
skirmisher, hybrid archer, longbowman, mounted skirmisher), then the race row, then the troop override replaces what it names, and last each trait is
held to the bounds of `TroopTraitsBuilder` and `TraitValidator` (might and shock -90 to 300, resist -300
to 90, ram charge and mount weakness at most 500, shield break at most 200, bleed and puncture step 5 and cap 15 (seconds 1 to 30), sunder step 25 and cap 50, stun chance 0.25 (the two morale rows, `suppress` and `demoralize`, and `slow` are not read: a duel has no morale and its riders do not ride), marksman reload -50 to 100, accuracy -100 to 90 and range 0 to 50).
A stamina value is scaled by its row's factor only when it is above 1: it becomes 1 + (value - 1) x
factor, and a value of 1 or below is taken as it is (`TraitMerge.StaminaScaled`, slice 2 of #1671). The
two rows then multiply. The factor is the tier's, or the culture's old scale and function factor. A
factor of 1 gives the unscaled numbers. `StaminaUnderATierTests` pins the literals of
`TroopRoleResolverTests.cs`.
A troop's war machine mounts are the `classifier.mountRoles` rows with the function `machinery` or `charioteer`, with
the `Item.` prefix taken off (`WarMachineMountReader`); a `beast_rider` mount row is not a war machine mount. The culture factor is the specialty tier's factor when the culture lists the role as a specialty, else
the culture table's old factor. Conditional rows are not applied, and the report says so
(`meta.conditional_rows_applied` is false). `ShippedParityTests` in `tools/tests/test_troop_duel.py`
pins the port against the literals of `ShippedTroopRolesResolveTests.cs`; on data without
`specialtyTiers` the design v2 literals test is skipped.

The design v2 data (`specialtyTiers`, `specialties`, `assassins`, and `machinery` with `ramCharge` and
`mountWeakness`) is read when present. Without it the calculator runs on the old factors.

**Design data, not yet in the game (UNVERIFIED parity):** the assassin row, `ramCharge` and
`mountWeakness` are ported from the design data, not from game code. The game's C# for them is not on
trunk, so no C# test pins them and the report's "with" columns can show an effect the game does not
apply yet. The HTML says so under the specialty table and the war machine table. When the C#
resolver lands, add its `ShippedAssassinsResolveTests.cs` literals to `ShippedParityTests`. On
2026-12-01 the port, run on the roles-ranged branch's data, matched 14 literals of that branch's
uncommitted C# tests (assassin and specialty tier cases). That was a one-off check, not a standing
test. This tree has no C# for `ramCharge` and `mountWeakness`; the roles-ranged branch has it,
uncommitted (`TroopRoleService.RamDamage`, `MountWeaknessPercent`). The port follows that C#: the ram
acts only for a rider on a war machine's mount, and not on a charge the victim's shield blocks; mount
weakness acts only when the victim's mount is a war machine's. A troop's mount share that is a war
machine's (`Mount.war_machine`) scales both.

The tiers are read from the data's `specialtyTiers`: `uncommon` (1.15), `rare` (1.3), `legendary`
(1.5) and `unique` (1.75) on the roles-ranged data, never from a constant. A troop the data's `uniqueTroops`
block lists (#1716) takes the unique factor for his function and his assassin mark whatever his culture, as
the game does (`RolesData.unique_troops`); the "without" columns leave it out with every other tier. On data with no `specialtyTiers` (the trunk
copy of this tree) the factor table's attack row uses `RARE_FACTOR_FALLBACK`; on data with them it
reads the `rare` factor.

The war machines and war beasts table lists `beast_rider` troops (a mumak, a warg or a spider rider)
as well as `beast`, `machinery` and `charioteer`. The duel's beast flag stays for `beast` alone, to match
`TroopRoleHooks.cs` line 78, so a `beast_rider` takes no beast flag.

A charioteer (the Rhun chariots) and a machinery troop (the dwarven ram chariots) are both war machines: the
ram, the mount weakness and the table treat them alike. They differ in name only: since the maintainer's correction of 2026-12-01 the roles-ranged branch's
`machinery` row has the same mount weakness (200) as the `charioteer` row.

The function list grew by nine keys. Each function with a troop adds one troop to the overall
panel (the median troop of each function, `panel_of`), so the panel is larger on the new data and
every troop's overall rating moves against the old yardstick. Compare overall numbers only between
runs on the same data.

A run on the new role data needs `--moduledata E:/repos/taom-roles-ranged/Main/_Module/ModuleData`
(the roles tree's `troop_roles/troop_roles.json` and `troop_roles_generated.json`) until the roles
work reaches this tree.

### Two modes

| Mode | Health | Mount charge per point | Shield damage |
|---|---|---|---|
| `custom` | the race Monster's hit points | 0.01 | 1.25 times |
| `campaign` | 100, or the race's `baseHitPoints` | 0.004 | 1 times |

The skill factors also follow the mode. Swing speed is 0.93 plus 0.0007 a skill point for every weapon in
Custom, and in the campaign 0.0007 for one-handed and 0.0006 for two-handed and polearm. Reload is
0.93 plus 0.0007 a skill point for every launcher in Custom, and for a crossbow only in the campaign.

Both modes take the mounted weapon penalty. A rider's swing, thrust, ranged ready and reload speed
are each multiplied by one less `0.3 - 0.003 x Riding` (never below 0): Custom through
`SetMountedWeaponPenaltiesOnAgent` (`CustomBattleAgentStatCalculateModel.cs:416-428`), the campaign
through the `MountedWeaponSpeedPenalty` skill effect (`SandboxAgentStatCalculateModel.cs:1250-1268`).
His weapon inaccuracy is multiplied by one plus `15 - 0.15 x Riding` in Custom (`:430-436`) and one
plus `5 - 0.05 x Riding` in the campaign (`:1269-1274`). The calculator applies these to the saddle
blows and to a separate saddle missile; the couch keeps its passive magnitude. The aim wait time
(`WeaponBestAccuracyWaitTime`, times one plus the penalty) is not modelled.

### One blow

The swing and the thrust use the in-mission sampler (five points along the blade, no break at 1.0),
the attacker's extra speed, the swing or thrust damage factor, the raw damage against the region's
armour times the Monster's absorbed damage ratio, the bone multiplier (head, body, arm, leg), the skill
damage multiplier, the role factor in `TroopRoleService.Scale` order, the victim's incoming damage
multiplier, a ceiling, and the clamp to 0 to 2000. A shield takes the raw damage against its own
armour with the melee or missile factors, the correct-side block, the mode's multiplier and, for a melee blow, the attacker's shield break factor (`TroopRoleService.ShieldDamage`, #1675), with the whole part taken once. A horse
charge is the speed squared times the charge factor; a lance couch is the passive usage magnitude.

### One duel

Time to kill each way: a missile troop shoots from `ENGAGE_RANGE_M` while the other closes, a rider
charges once and then fights from the saddle, a foot troop with `chargeImpact` runs into its first
blow, and then each side fights with the melee mode that kills this victim soonest (`best_strike`),
among the modes the AI uses: a grip that has a swing never thrusts (`as_the_ai_strikes`).
Each mode is tried on a copy of the victim's health, shield and animal pools, so the blocked blows,
their stun and the shield's hit points count, not only damage over the cycle: a fast thrust that pays
a long stun on every blocked blow loses to a slower swing against a big shield. A tie (both past the
cap) goes to the most damage a second. The shield and the mount take their share of blows while they
last. A blow the shield blocks costs its attacker his stun (`StunPeriodAttackerSwing` or
`StunPeriodAttackerThrust`, read by the engine only on the defend path); a blow that lands costs none,
so the attack cycle leaves the stun out. Between two blows the AI waits (`Strike.pause`, about five seconds in
recorded battles, and about four between two arrows), so the interval of a man's blows is his stroke and this pause. A shield counts only while its bearer fights with a mode a
shield allows: a troop whose best mode against this opponent is its two-hander fights without the
shield. That choice is taken against the opponent's own shields as raised, so it does not chase
itself. A hit that lands also leaves the attacker's role effects (#1690, #1719,
[role-effects.md](role-effects.md)): a piercing melee blow leaves `puncture` when the attacker has one,
any other landed melee blow leaves `bleed`, and a missile that wounds the man himself (not stopped by a
shield, not on his mount, not ignored by `missileWard`) leaves `puncture` and, since the archery change of 2026-12-03 (#1719), `sunder`; never `bleed`. A dent or a wound that no blow renews in the walk between the last shot and the first blow is gone. The walk is compared
with the dent's seconds without the first swing, and the last missile's dent is aged by one more reload: near that edge a dent counts too much or too little. Both
pay through the victim's single bleed stack, lowering health between hits and never under one,
and each dent makes the next blow meet less armour, both up to their caps. The damage between no dent and
the full dent is read off the straight line between the two. A stack ends when no new hit comes in its
seconds, and one man's hits come about as often as it ends, so `stack_life` gives the share of a stack that still
stands at the next hit (the pause is random, taken as exponential about its mean). A bow or a crossbow takes both hands: while a troop shoots back with one, its shield is on
its back and blocks nothing, and it is in the hand again once the fight is hand to hand. An archer
with no melee weapon never raises it. A thrown weapon takes one hand, so a thrower keeps his shield
up. The horse's bump takes no role trait of either side but the ram: the game turns the role
scaling down for a horse charge (`TroopRoleHooks.Declined`). The winner is the side with the shorter
time; the margin is the ratio of the two times. Equipment is mixed per slot (the engine draws each
slot from an independently chosen battle set), so a troop has up to `MAX_LOADOUTS` weighted loadouts.

### Ratings

- **Within a function:** a round robin of every troop of the function. Win share counts a draw as
  half; the mean margin is 2 to the power of the mean log2 of the time ratio.
- **Overall:** each troop against a panel, the median troop of each function.
- **Across functions:** a round robin of the top `TOP_PER_FUNCTION` troops of each function.
- **What a tier changes against each kind of opponent** (`tier_effect_by_opponent`): a role's traits act
  mostly against other functions (a spear troop's bonus against riders, a line or shieldbearer troop's
  missile ward against archers, a rider's charge against foot), which the round robin inside one
  function cannot show. So each troop with a function tier, a weight tier or the assassin mark duels
  the panel twice: with its tiers and mark, and without them (the same fighter the `function_without`
  rating uses). The panel troops stay as they are in both. One row per troop function, tier label
  and opponent function. The tier label is `unique`, `legendary`, `rare` or `uncommon` (the highest of the function
  and weight tier) for a troop with no mark, and `assassin` for any troop with the mark. Each row
  gives the troops, the mean log2 margin with and without, the mean change, the share of duels whose
  result (win, draw, loss) changes, and the `TIER_EFFECT_TOP_TROOPS` troops whose margin moves most.
  The log2 margin is log2 of the opponent's time to kill the troop over the troop's time to kill the
  opponent: above 0 the troop wins, and 1 means twice as fast. A troop on the panel does not duel
  itself. Each `specialty_effect` row also carries the troop's overall win share with and without
  (`overall_with`, `overall_without`).

## Configuration

There is no config file. The chosen numbers live in `tools/troop_duel_constants.py`; the report lists
each with its value and reason. The combat config read is `Main/_Module/ModuleData/combat_mechanics/combat_mechanics_config.json`
(`chargeDamage.cultureMultipliers`); the roles data is `Main/_Module/ModuleData/troop_roles/`.

### Current Values

| Constant | Value | Why |
|---|---|---|
| `HIT_WEIGHTS` | head 0.20, body 0.55, arm 0.15, leg 0.10 | native picks the bone; a first guess to fit |
| `IMPACT_POINTS` | 0.55, 0.65, 0.75, 0.85, 0.93 | points along the blade a swing is averaged over |
| `PROGRESS_EFFECT` | 1.0 | every blow at the peak of the speed curve |
| `SHIELD_BLOCK_SHARE` | 0.40 | melee blows a shield stops while it lasts |
| `MISSILE_SHIELD_BLOCK_SHARE` | 0.50 | missiles a raised shield stops |
| `WARD_SHIELD_IN_HAND_SHARE` | 1.0 | shots taken while the target holds its shield |
| `MISSILE_WARD_MAX` | 0.75 | the roles-ranged build's cap on a merged missile ward chance (#1670); this tree's `TroopTraitsBuilder` clamps it to 1.0 (`Clamp01`, TroopTraitsBuilder.cs:17). It acts where the chance is used, and only while the target's shield lasts |
| `RARE_FACTOR_FALLBACK` | 1.3 | the rare factor for the factor table on data with no `specialtyTiers` |
| `ENGAGE_RANGE_M` | 60 | range missile troops open fire at |
| `POINT_BLANK_RANGE_M` | 5 | range of shots once hand to hand |
| `FOOT_RUN_SPEED`, `FOOT_CHARGE_SPEED` | 4.5 m/s | run speed is native |
| `MOUNTED_MELEE_SPEED` | 3.0 m/s | a rider's blows after the charge |
| `CHARGE_DOT` | 1.0 | charge straight on |
| `MOUNT_HIT_SHARE` | 0.30 | blows at a rider that hit his animal |
| `MOUNT_SPEED_PER_POINT` | 0.22 | MountSpeed 0.22 x (2 + speed + harness bonus); Riding factor left out |
| `BOW_SHOT_SECONDS`, `CROSSBOW_SHOT_SECONDS`, `THROW_SECONDS` | 2.5, 4.5, 2.0 | at `SPEED_RATING_REF` 90 |
| `AI_AIM_SHARE` | 0.60 | AI aim error is native |
| `TARGET_RADIUS_M` | 0.35 | half the width of a man |
| `MISSILE_DRAG_PER_M` | 0.003 | `ranged_ladder`'s drag constant |
| `THROWN_STACK` | 3 | `stack_amount` of a crafted thrown weapon is not read; a troop's thrown shots are summed over every item of his first thrown weapon's class |
| `DUEL_TIME_CAP` | 600 s | a draw at the cap. With the AI's pause in each blow it is about 100 blows, where it was about 570. Of 43,282 kill times against the panel 99 are at the cap (60 before), and the 99th percentile is 367 s, so it stays |
| `MELEE_PAUSE_SECONDS`, `BOW_PAUSE_SECONDS`, `CROSSBOW_PAUSE_SECONDS` | 4.8, 3.4, 0.3 s | seconds the AI waits before a blow or a shot, on top of the swing, the draw or the reload; measured (#1678) |
| `THROW_PAUSE_SECONDS` | 3.4 s | no recorded pair isolates a thrower: he takes the bow's pause |
| `TWO_HANDED_SWING_SHARE` | 0.8 | share of its computed magnitude a two-handed swing lands with; measured (#1678), its native cause is not found |
| `REF_MELEE_MAGNITUDE`, `REF_ARROW_MAGNITUDE` | 60, 70 | the reference blows for blows to die |
| `REFERENCE_PERCENTILES` | 20, 50, 80 | light, medium and heavy reference armour |
| `LOADOUT_ENUM_CAP`, `MAX_LOADOUTS` | 256, 4 | loadout enumeration |
| `TOP_PER_FUNCTION` | 5 | the cross-function round robin |
| `CHECK_PAIR_COUNT` | 30 | men a side in a pair to check |
| `LOPSIDED_MARGIN`, `NEAR_EVEN_MARGIN`, `CLONE_LOG2` | 2.0, 1.15, 0.01 | pair classes |
| `LITTLE_CHANGE_SHARE` | 0.05 | a factor that changes little |
| `TIER_EFFECT_TOP_TROOPS` | 3 | troops named in each row of the tier by opponent table |

The pauses and the two-handed share are measured on recorded battles; `troop_duel_sim.py --battles` prints the
measures again beside the values in use. The others are choices: the fit tool below says which of them the
battles can identify.

## Key Files

| File | Purpose |
|------|---------|
| `tools/troop_duel.py` | The CLI and the report document |
| `tools/troop_duel_*.py` | The package modules (table above) |
| `tools/tests/test_troop_duel.py` | The unit tests |
| `tools/troop_duel_fit.py` | The fit's CLI, its report text and its four output files (#1678) |
| `tools/troop_duel_fit_data.py` | Results files, block checks, record rules, folds, noise from repeats |
| `tools/troop_duel_fit_model.py` | One constants set for one call, fighters per results set, the twins, the map, the generator |
| `tools/troop_duel_fit_solve.py` | Cells, the pair estimates, the hold-out, the gates, the outcome table and its bootstrap |
| `tools/troop_duel_fit_stats.py` | The t quantile, the chi-square survival function, the t interval and Cochran's Q (standard library) |
| `tools/tests/test_troop_duel_fit.py` | The fit's tests |
| `tools/troop_duel_sim.py`, `tools/troop_duel_sim_model.py`, `tools/troop_duel_sim_score.py` | The group fight simulator (#1678, step 2) |
| `tools/tests/test_troop_duel_sim.py` | The simulator's tests |
| `Main/_Module/ModuleData/troop_roles/troop_roles.json` | The trait rows read |
| `Main/_Module/ModuleData/troop_roles/troop_roles_generated.json` | Which troops have a role |

## Dependencies

- `melee_damage`, `melee_catalogue`, `taom_schema`, `ranged_ladder`, `rebalance_troops` (tools): item
  pricing, tiers and battle sets.
- The Bannerlord install: weapons, armour, horses and race Monsters. Without it the CLI exits 2.

## Tests

- `tools/tests/test_troop_duel.py`: the trait merge port (fixtures for specialties, assassins, the
  ram, conditional rows and overrides, plus the parity with the shipped data), the blow arithmetic
  (raw damage, bones, skills, the scale order and clamp, the sampler, couch, mode switch, missile
  shield, drag, the missile head bone, the charge dot, no race bonus on a mount), duels (shield steps,
  mirrors, armour monotonic, ward, ram, modes, the mode chosen by kill time, the shield on the back
  while a bow shoots, the missile phase at half range and the walk-in, two archers spending the quiver,
  the horse bump with no role trait, the animal's share of blows), the loaders (ammunition stacks), the
  report (determinism, pairs, level fit, kingdom names, the HTML and its design data note), the tier by
  opponent view (a spear tier that changes the duel against a rider and not against a spear troop, no
  row for a troop with no tier and no mark, the "without" fighter shared with `function_without`, the
  tier label, the largest change, a panel troop that does not duel itself, determinism) and the CLI
  exit 2; the review fixes (the assassin ranged row and the merge order, the trait bounds, the war
  machine gate on the ram and mount weakness, the mounted penalty in both modes and the saddle
  missile, thrown stacks over items, a launcher with no ammunition, an empty kit, race Monsters across
  files and a base loop, the ward only behind a shield, the last whole shot of a phase, the empty
  level fit, the level table listing each troop once, the HTML sort of a "never" cell and of equal
  numbers, the cross table note, the unpriced list's "and N more", and the rare fallback).
  Hand-worked literals pin the duel times; each was checked by a mutation that breaks it alone.
- `tools/tests/test_troop_duel_fit.py` (#1678): every input refusal with nothing written (an empty
  file, no ok record, one empty file among good ones, a torn line, no role folder, an unknown troop,
  `--out` missing or inside the checkout), each block check broken alone, the record rules, each
  measure's ratio from a hand record, the filters (blow and shot floors, a side that threw, a wide
  cone, a missileWard victim, the blocked count of a shooting side), the killing blow cut and the map
  as literals, recovery of the constants from generated battles without and with noise, the parry
  share kept out of the shield share, interval coverage and false moves at the pair floor, each gate
  tripped alone, one verdict for every constant against a literal list, the split by pair, a
  held-out set that changes no fitted value, byte-equal reports for one seed, and no em or en dash.
  Review fixes (2026-12-02): the hold-out wired by pair where the report makes its numbers (a pair far
  off the rest, scored against a hand fit without it), the after arm running the moved constants,
  `GameProvider` over two role folders, each bound and refusal broken alone (the 20 mutations that
  survived the first pass), the meta refusal and `--variant-set`, bad numbers, the two weights, the two
  held-out rows and the interval wording.
  `tools/tests/test_troop_duel.py` holds the tests of the two calculator changes: the three
  constants read at call time, and `exchange()` against hand arithmetic.
- `tools/tests/test_troop_duel_sim.py` (#1678, step 2): fights with literals worked by hand (one blow kills, a wall of
  shields, the crowd limit, the limit of seconds), each role effect in a group, the shooting, the morale numbers of the engine and
  of TAOM one by one, each measure from a hand record, the score against a model that is right and one that is
  wrong, and the CLI's two modes and its refusals.
- Run: `python -m unittest tools.tests.test_troop_duel tools.tests.test_troop_duel_fit tools.tests.test_troop_duel_sim`.

## How to verify in game

**Preconditions:** a build with the duel step of the command trial (#1670), the game installed, and
the pairs printed by `python tools/troop_duel.py --check-pairs`.

1. Run each printed line through `python tools/run_command_trial.py <line>`. Each line is the duel
   step's flags (`--steps roles_duel --duel <id>,30,<id>,30`). The
   step writes one line with both sides' numbers; pass is the predicted side winning a lopsided pair,
   and a near-even pair ending close.
2. A lopsided pair that the real battle reverses, or a near-even pair that ends lopsided, names a
   constant to fit (most likely `SHIELD_BLOCK_SHARE`, `HIT_WEIGHTS` or `AI_AIM_SHARE`).

The calculator was compared with 215 recorded battles on 2026-12-02 (#1678): "The group fight simulator" has the
errors, and `tools/troop_duel_fit.py` and `tools/troop_duel_sim.py --battles` compare it again with new ones.

## How to run the calculator

1. `python tools/troop_duel.py --mode custom --out <dir> --check-pairs`
2. `python tools/troop_duel.py --mode campaign --out <dir>`
3. `--moduledata <dir>` points it at another tree's ModuleData (the default is this checkout's);
   `--game-modules <dir>` at another install. The default `--out` is `tools/reports/troop-duel`.
4. Open `troop-duel.html`. Its tables: every troop with its scores; best and worst of each role; the
   same at each tier; the best troop of each kingdom, overall and per role; best and worst for their
   level; kingdoms ranked per role by mean and by best; what the specialty tiers and the assassin mark
   change (inside the function and overall); what a tier changes against each kind of opponent (JSON
   `tier_effect_by_opponent`; a positive log2 margin means the troop wins); war machines and war beasts; roles where a factor changes little; top troops across
   functions; the pairs to check; what this calculator does not know; every number it chose.

## Fitting the constants to battles

`tools/troop_duel_fit.py` (#1678, step 1) reads real duel battles and reports which constants they
identify. It changes no default: it writes a report and a proposed constants file, and a person
copies a value into `troop_duel_constants.py` after review.

**The pace of the records.** `tools/run_troop_duels.py` fights at a fixed mission step and does not draw the scene, unless it is told
otherwise ([unattended-game-runs.md](../reference/unattended-game-runs.md), "Fast battles"). The report's Pace column names the step and
the drawing of each results set, and says so when a set's records name neither. With a fixed step the mission time does not depend on
the PC, and the waits and cooldowns of behaviour trees run on it since #1708. A run of 2026-12-04 (6e2fe094c) compared both paces with
the repaired trees: four pairs (4 hill trolls and 20 dire wolf riders against 30 Gondor spearmen, Erebor foot against Mordor Uruks, Harad
horse against Iron Pass ram riders), two battles at each pace. The same side won all 16 battles, the mean margins of a pair differ by 1 to
6 men of 30, and the creature side's hits per mission second differ by 2 to 15 percent (the trolls 1.80 and 1.83). The dire wolf riders'
fixed-step battles lasted longer (85 against 55 mission seconds). A fixed-step record stands in for a real-time one at that size; two
battles a pace cannot show a smaller difference. Results: `E:/Temp/troop-duels/proof/trees_fast.jsonl` and `trees_real.jsonl`.

**Run it.** Every results file comes with the role folder its battles were fought under. A record's
`meta` is the checkout's role data, never proof of what the game read, so there is no default.

```
python tools/troop_duel_fit.py --battles trunk:<dir>/results.jsonl=<role folder> --blocks-root <night>/results --out <dir outside the repo>
```

- `--battles [NAME:]RESULTS.jsonl=ROLEDIR` (repeatable): ROLEDIR holds `troop_roles/troop_roles.json`
  and `troop_roles_generated.json`. NAME is two characters or more (the default is the results
  file's folder name).
- `--blocks-root DIR` (repeatable): every `DIR/<block>/results.jsonl` with `DIR/<block>/moduledata`.
  The moduledata must be the one the battles ran on: a battle from a build before #1690 had no bleed and no
  dent, so its folder must hold a `troop_roles.json` without the `bleed`, `sunder` and `stun` rows.
  A block is refused by name (exit 2) when `load_check.txt` has no clean line or has a dirty one,
  when it holds a `SUSPECT.txt`, or when `data.sha256` does not match its two role files. A block
  with no results file yet is named in the report and not read.
- `--holdout-set NAME` (repeatable): a set that is never fitted, only scored. Its pairs are scored in
  two rows: pairs that no fitted set holds ("never fitted", the hold-out by pair) and pairs that a
  fitted set also holds ("same pair in a fitted set", a replication under other role data).
- `--variant-set NAME` (repeatable): a set fought under changed role data, whose records' `meta` is the
  checkout's by design. A set whose `meta` differs from its own role folder is refused (exit 2) unless
  it is named here; the mismatch then stays in the report's "Meta check" column.
- `--exclude-troops ID[,ID...]`, `--troop-data` (troops, items and combat data; never role data),
  `--game-modules`, `--mode`, `--folds` (at least 2), `--seed`, `--bootstrap` (at least 20; it sets the rounds of
  the stage B outcome intervals only and no longer controls stage A),
  `--min-pairs` (at least 10: the pair floor is a gate, the command line only raises it).
- Troops, items and the install are one tree for every set. The tool does not check that they equal
  the tree a set was fought on; only the role data is per set.
- `--out` is required and is refused inside the checkout. It gets `fit_report.md`,
  `fit_report.json` (every number of the report), `proposed_constants.json` (each constant's
  default, proposed value, interval and verdict, the new terms, the moved list, and the path and
  sha256 of every input) and `units.csv` (one row per pair in a set: observed and predicted).
- Exit 0: a constant moved. 3: the report is written and nothing moved. 2: an input error, nothing
  written (no input, a missing file or role folder, a line that is not JSON, a file with no record
  or no ok record, an ok record without its kill counts, a refused block or a blocks root with no
  block, a set whose `meta` does not match its role folder, two sets that are one results file, an
  unknown troop, a bad number, `--out` missing or inside the checkout).
  1: an internal error, a constant not restored included.

**Stage A, direct measures.** A constant is read only from the one record ratio that carries it, on
the sides that isolate it, and never from who won. The reason: the calculator's structure error on
the kill margin is larger than one battle's noise, and a per-blow ratio is tied to one constant.

| Value | Read from | On |
|---|---|---|
| Parry share (a term the calculator lacks) | blocked blows over all blows | foot victims with no shield in any loadout, in battles where nobody shot or threw |
| `SHIELD_BLOCK_SHARE` | the same ratio | foot victims with a shield in hand in every loadout |
| `AI_AIM_SHARE` | missile hits on men per shot | bow and crossbow troops whose cone is no wider than a man at the model's range, at victims with no shield in hand |
| `MISSILE_SHIELD_BLOCK_SHARE` | one shooter troop's hits per shot at shield foot over its hits per shot at foot with no shield | closing foot victims without the missileWard trait |
| `MOUNT_HIT_SHARE` | blows on the animal over blows that got through | sides that did not shoot, against riders |

A pair has one cell per results set and side. The cells of a pair are weighted by the inverse of their
sampling variance inside the pair only, normalised to sum 1, so a pair weighs the same whatever its
sets, repeats, blows or shots. The sampling variance of a cell is the one-battle noise (the input's own
repeat pairs when there are ten, else the readers' figure) over the cell's battle count, and for a share
or a hit rate never under the binomial count variance of its blows or shots. A pair's estimate is the
fit of that pair alone with these weights (the same twin, the same bounds). The constant is the plain
mean of the pair estimates: no precision or blow weighting across pairs. The full fit, every
leave-pair-out refit, the proposal and the interval all use this one estimand; the error rows still
weight cells by blows, and the report says so. The report also prints the range of the pooled share by
victim troop.

The twin of each ratio comes from `troop_duel_fight.exchange()`, which counts the blows of the same
walk the kill time uses. The search is a grid of 41 values over the constant's bounds, then golden
section; between grid values the twin is interpolated. Stage A is a per-pair weighted least squares and
an unweighted mean over pairs. The Huber loss, whose corner is 2.5 robust standard deviations of the
residuals themselves, belongs to stage B only (the slopes and the count exponent).

**Stage B, the outcome.** With stage A frozen, `tanh(slope x log2(B's kill time over A's))` gives a
kill share margin. A results set has a side term (the player side's bonus on the margin) only when
six or more of its units were fought on both sides; a smaller set has none, since its one unit would
be made equal by it. One slope for foot melee pairs and one for pairs where a side shoots, each fitted
once under the default constants (before) and once under the moved ones (after), so the table shows
what the constants add and not what a slope adds. A third arm predicts a margin of 0. Riders and
machines, battles at the 150 s limit and battles with unequal counts are scored in their own rows.
The count exponent needs 6 pairs with unequal counts; without them it takes no value.

**Uncertainty.** The stage A interval is the mean of the n pair estimates plus or minus
t(0.95, n - 1) x sd / sqrt(n), nominal two-sided 90 percent, with n the informing pairs (shooter
troops for `MISSILE_SHIELD_BLOCK_SHARE`); the report prints n, the sd, the degrees of freedom and the
range of the pair estimates beside it. Cochran's Q over the pair estimates, with each pair's sampling
variance (the cell variances and the local slope of the twin), gives p_Q = P(chi-square with n - 1 df
>= Q) and I2 = max(0, (Q - df) / Q). The stage B intervals (after minus before, no model minus before)
keep a seeded bootstrap over pairs, whose rounds `--bootstrap` sets. Every hold-out is by pair, the same
pair in one fold in every results set: five hash folds, or leave one pair out when a measure has fewer
than 15 pairs. The t quantile and the chi-square survival function are standard library code in
`troop_duel_fit_stats.py` (tools run without scipy), tested against table values.

**Gates.** In order: 10 pairs (or shooter troops) inform it, else `TOO FEW PAIRS`, and the value stays
in the report marked as descriptive and not decision-eligible; the twin moves between the bounds; the
estimate and both interval ends are inside the bounds; the interval is narrower than half the bound
range; the heterogeneity gate (p_Q under 0.01, or I2 of 0.50 and over, refuses every affirmative
verdict and gives `HETEROGENEOUS PAIRS` with Q, df, p_Q, I2 and the range of the pair estimates in its
reason; it applies to the new terms as well); the interval leaves the default out; and the error on
held-out pairs is lower than the default's. Otherwise the proposed value is the default, with one
verdict:

| Verdict | Meaning |
|---|---|
| `MOVED` | every gate holds |
| `NO DATA`, `TOO FEW PAIRS (n of 10)` | no battle, or too few pairs, of the kind that reads it |
| `FLAT` | no twin moves between the bounds |
| `AT BOUND` | the estimate or an interval end is on a bound: a structure error, not a value |
| `WIDE INTERVAL`, `NO HOLD-OUT GAIN` | the interval, or the held-out error, does not support a move |
| `HETEROGENEOUS PAIRS` | the pairs disagree (p_Q under 0.01 or I2 of 0.50 and over): the mean describes the mix of pairs, so no proposal and no exclusion of the default is given |
| `DEFAULT NOT EXCLUDED` | the interval holds the default: not excluded, which is not evidence for it |
| `BOUNDED` | `MOUNT_HIT_SHARE`: its ratio is a lower limit (blows on riders who lost the animal are in the denominator), so it is never proposed |
| `TERM`, `NEEDS TERM (parry)` | the parry share, or `SHIELD_BLOCK_SHARE`, passed every gate, but the value holds only in a calculator with a parry term, which the calculator does not have: it is written under `new_terms`, never under `moved` |
| `CONFOUNDED`, `NO DIRECT MEASURE` | the row names the partner it cannot be told from, or the record field that would give a measure |
| `EXCLUDED` | a rider constant, a copy of a C# cap, a data stand-in or a setting |
| `MEASURED APART` | the pauses and the two-handed share: measured directly on the battles by `troop_duel_sim.py --battles`, so the fit leaves them |

The first line of the report says "No constant proposed; no existing constant had sufficient eligible
data to move" when no constant that can reach `MOVED` (`AI_AIM_SHARE`, `MISSILE_SHIELD_BLOCK_SHARE`) has
10 pairs, and otherwise names the constants that were eligible and not moved, with the verdict of each.
Exit 0 only when an existing constant moves, 3 for every other written report: `TOO FEW PAIRS`,
`HETEROGENEOUS PAIRS` and `DEFAULT NOT EXCLUDED` all exit 3, so automation must read `moved` and the
verdicts, never treat an exit 3 as the defaults validated.

The thresholds (10 pairs, a heterogeneity p of 0.01 and I2 of 0.50, 50 blows a melee side, 100 shots a shooting side, half the bound range,
a log2 margin of 0.5 for a clear pair, 10 repeat pairs before the input's own noise replaces the
readers' figure) are choices, set once in `troop_duel_fit_solve.Settings`. They are gates.

**What the fit cannot say.**

- `PROGRESS_EFFECT`, `HIT_WEIGHTS` and `IMPACT_POINTS` act through damage per landed blow and cannot
  be told apart there, nor from the weapon the AI really uses. The report prints the damage ratio
  with the full blow and with the killing blow cut at the health left (whether the engine cuts it is
  UNVERIFIED), and moves nothing.
- Whether the game's blocked flag covers a weapon parry is UNVERIFIED. The parry share is every
  blocked blow on a man with no shield.
- A blocked blow is not split into missile and melee on the duel line, so a shooting side's blocked
  count is never read.
- The engage range, the run speed and the missile drag need record fields the duel
  line lacks (the time of the first shot, the distance of a hit, the time of first contact). The seconds of a
  shot and the pause after it cannot be told apart either: only their sum shows in a battle, and the pause is what
  is left of it after the draw or the reload.
- The rider model: its constants are excluded, since the rider duel showed no skill against the
  battles.
- The stage A interval is nominal. Its coverage at the real battle and pair mix is UNVERIFIED until a
  run of 1000 seeds or more at that mix. The 40 seed tests pin regression limits only: the interval
  holds the truth in at least 32 of 40 seeds (P(C <= 31) = 0.0155 for a correct 90 percent interval)
  and a constant moves on default data in at most 8 of 40 (P(M >= 9) = 0.0155 for a 10 percent rate), counted over the
  constants that can move together, as the tool's own first line counts them.
  Forty seeds cannot tell 90 percent from 84 percent. The interval is approximate: pairs share troops
  (n - 1 degrees of freedom can overstate the sample), pair estimates are skewed or bounded, the shield
  pair estimates take the fitted parry mean as given (its uncertainty is not in the shield interval),
  and the sampling variances rest on reader noise where the input has too few repeats. The older
  percentile bootstrap interval was replaced; its measured coverage (72 to 84 of 100 at the real mix)
  describes that method, not this one.
- The parry share and the shield share are means over the pairs read, not identified constants. The
  heterogeneity gate refuses a mean whose pairs disagree, but its power is low at these sizes, so a pass
  does not show that one constant describes the cells, and "no constant proposed" does not show that the
  defaults are good. The estimand is the equal-pair mean, not the value that minimises error over all
  recorded blows.
- Reader noise (damage per landed blow 9.2 percent, blocked share 24.4 percent, hits per shot 25.5
  percent, kill share margin 0.241) comes from `reads_for_fit.json` of the second battle night
  (`E:/Temp/troop-duels/night2`). It enters the cell weights and the pair variances, so it reaches Cochran's Q
  and the heterogeneity gate, and it scales the reported noise; no constant is read from it. It has no mount row: under ten
  repeat pairs the animal share's cells take the binomial count variance only. The noisy recovery test's tolerances
  are one and a half times the largest departure of a 20 seed run (parry 0.022, shield share 0.016,
  aim share 0.020, missile shield share 0.086, animal share 0.042).

**First run** (2026-12-02, the equal-pair method; each number is a line of `fit_report.md`). The set
variants that were fought under changed role data (`spec`, `rerun_v1` to `rerun_v4`, and the night's
blocks 02, 04, 06 and 07) were named with `--variant-set`; trunk and the shipped blocks 01, 03 and 05
matched their own role folders in every side.

- Old inputs only (the 134 battles of the night before under their reconstructed role data, 38 pairs):
  "No constant proposed; no existing constant had sufficient eligible data to move." `AI_AIM_SHARE`
  0.369 on 5 pairs (`CONFOUNDED`), `MISSILE_SHIELD_BLOCK_SHARE` no data. Parry share 0.254 (0.219 to
  0.289, n 6, sd 0.042, df 5, `TOO FEW PAIRS (6 of 10)`, Q 17.0, p_Q 0.0045, I2 0.71).
  `SHIELD_BLOCK_SHARE` 0.413 (0.330 to 0.496, n 6, sd 0.101, `TOO FEW PAIRS (6 of 10)`, Q 94.3, I2
  0.95). `MOUNT_HIT_SHARE` 0.201 on 5 pairs. Held out, the default calculator's kill margin error was
  14.2 men of 30 against 17.5 with no model (24 pairs, noise floor 5.5); no model minus the calculator
  is 0.5 to 6.4 men.
- With the night's seven blocks added (215 battles, 55 pairs; block 07 holds 5 ok battles of the 10
  planned, since the night stopped on two failures in a row): no constant proposed. Parry share 0.254
  (0.232 to 0.275, n 13, sd 0.043, df 12, Q 42.2, p_Q 0.00003, I2 0.72): `HETEROGENEOUS PAIRS`.
  `SHIELD_BLOCK_SHARE` 0.436 (0.404 to 0.469, n 18, sd 0.080, df 17, Q 198.8, p_Q under 0.00001, I2
  0.91): `HETEROGENEOUS PAIRS`, so the default 0.40 is neither excluded nor shown to hold, and the pair
  estimates run 0.257 to 0.581. Aim, animal and missile shield as above. Held out, 13.9 men against
  16.5 with no model (41 pairs, noise floor 5.7); no model minus the calculator is 1.2 to 4.7 men. The
  first fit's `NEEDS TERM (parry)` for the shield share is gone: it came from a blow weighted fit in
  which one pair fought under many role files carried most of the weight.
- The same 215 battles after the calculator's corrections (step 2): still no constant proposed. Parry share 0.254 as
  before. `SHIELD_BLOCK_SHARE` 0.448 (0.411 to 0.485, n 18, `HETEROGENEOUS PAIRS`). Held out, the calculator's error on
  foot and shooters is 11.7 men (it was 13.9; no model 16.5), and it names the right side in 63 of 68 decided battles of the
  clear pairs. On riders it is worse than no model (19.2 against 17.8).

## The group fight simulator

`tools/troop_duel_sim.py` (#1678, step 2) fights two groups of men against each other, blow by blow with dice. The
damage of a blow is the calculator's arithmetic, so a change there reaches the simulator. The calculator answers "which
man kills the other sooner" for every troop at once. The simulator answers "what happens when 30 of these meet 40 of
those", with the men who wait for room, the morale and the rout. It starts no game and writes no file.

| Question | Tool |
|---|---|
| Where a troop stands in its role; what a factor or a tier changes over the whole roster | the calculator |
| One pair of troops; unequal numbers; a change to one role file; which pairs are near even | the simulator |
| Whether a change is right | recorded battles (`tools/run_troop_duels.py`), several a pair. A forecast is no proof |

**Run it.**

```
python tools/troop_duel_sim.py --pair rohan_westemnet_eorlingas_rider gundabad_bolgs_ironfang:40
python tools/troop_duel_sim.py --battles trunk:<dir>/results.jsonl=<role folder> --blocks-root <night>/results
```

- `--pair TROOP[:MEN] TROOP[:MEN]` (repeatable; 30 men when no number is given) prints for each side the share of the
  fights in which it is ahead in kills, and its dead, its fled and the seconds as the middle of 2,000 fights, with the band that
  holds 80 percent of them.
- `--roles DIR` takes the role data of a forecast from another folder. To see what a change does, run the pair on the
  shipped data and on a copy with a changed `troop_roles.json`. A share of 2,000 fights has a standard error of one point, so
  raise `--runs` for a smaller change.
- `--battles`, `--blocks-root`, `--variant-set`, `--exclude-troops`, `--troop-data`, `--game-modules` and `--mode` read
  recorded battles as the fit tool does ([above](#fitting-the-constants-to-battles)). The tool then prints three tables: each number
  the model rests on beside its measure, the error against the battles beside the calculator's, and what
  happened inside the fights.
- `--runs` (2,000 a pair for a forecast, 100 a recorded pair) and `--seed`. One seed gives the same output again.
- Exit 0: printed. 2: an input error.

**How a fight goes.** Each man has his own loadout, health, shield, missiles, target and morale, and one next moment in
time.

1. The lines stand `opening` metres apart when a side has bows or crossbows, `throw_opening` when one throws, else
   `closing`. An archer stands and shoots while the enemy is out of reach and he has shots. Everyone else walks.
2. A man in reach takes one target and keeps it. At most `crowd` men strike at one man; the others wait for room. A
   rider's horse goes into the line once. Then he strikes from the saddle until it dies, and on foot after that.
3. Each blow is stopped with the chance `parry`, or `shield` when a shield is in the hand. A stopped blow costs its
   attacker his stun and the shield its points. A blow that lands hits one region of the body, with the arithmetic's damage
   there. Dents and the victim's single bleed stack run on their own seconds, and every man who strikes at the victim meets
   the same dents: piercing melee blows (including a rider's contact blow) and missiles that wound the man himself leave
   `puncture` when the attacker has one, other landed melee blows leave `bleed`, and a blocked missile or one on a mount
   leaves nothing (#1719). The simulator models no `suppress` or `demoralize` drain, so the Shield Wall suppression rule does not act here.
4. A death costs up to ten men of that side morale and gives some to ten enemies, with the engine's numbers, the culture's
   doctrine row and its `sway` row, and a killer's `terror` (#1720) raises the cost. A man who panics costs them morale too. In campaign mode both count for more when the man
   who is gone was of a high tier, and for less when the man who hears of it is. A man with no morale leaves the fight, unless
   his culture or his tier holds him.
5. The fight ends when a side has no man who stands, or after 400 seconds.

**What the numbers rest on.** No number is fitted on who won. `Rules` in `troop_duel_sim_model.py` says of each whether it
is a measure or a choice. A measure is the mean over the pairs of recorded battles that isolate it, one value a pair (the
run of 2026-12-02 on 215 battles of 55 pairs; `--battles` prints it again):

| Number | In use | Measured | Standard error | Pairs |
|---|---|---|---|---|
| Seconds the AI waits before a melee blow (`MELEE_PAUSE_SECONDS`) | 4.8 | 4.75 | 0.30 | 24 |
| Before a bow shot (`BOW_PAUSE_SECONDS`) | 3.4 | 3.36 | 0.32 | 5 |
| Before a crossbow shot (`CROSSBOW_PAUSE_SECONDS`) | 0.3 | 0.30 | 0.27 | 2 |
| Damage of a landed two-handed swing over the arithmetic's (`TWO_HANDED_SWING_SHARE`) | 0.8 | 0.80 | 0.04 | 16 |
| Damage of every other landed melee blow over the arithmetic's | 1 | 0.97 | 0.03 | 20 |
| Blows a man with no shield stops (`parry`) | 0.25 | 0.251 | 0.012 | 13 |
| Blows a man with a shield in the hand stops (`shield`) | 0.437 | 0.437 | 0.017 | 19 |
| Arrows that hit a man with no shield (`bow_hit`); bolts; thrown weapons | 0.418; 0.342; 0.60 | 0.418; 0.342; 0.599 | 0.022; 0.017; 0.024 | 5; 4; 2 |
| Of the missiles that would hit, those a shield in the hand stops (`missile_block`) | 0.74 | 0.741 | 0.066 | 6 |

The choices are `opening` 100 m, `throw_opening` 30 m, `closing` 4 m, `reach` 2 m and `crowd` 3. The ranges at which a landed missile
has the recorded damage are 60 m (bow), 95 m (crossbow) and 15 m (thrown). Each side of a fight
also gets one factor on its damage, drawn anew for each fight with a spread of 0.20 (natural log, `model_error`). It stands for
what the arithmetic gets wrong about a pair: the damage of a blow is off by about 0.18 from pair to pair, and the share of
stopped blows by about 0.10.

**What a forecast is worth.** The error is the RMS of the predicted less the recorded kill margin, in men at 30 a side. "No
model" predicts a draw. The calculator's slope is fitted without the pair that it predicts. The simulator has no slope. Its
measures include the battles of the pair, but each is a mean over many pairs. With every one of them read again without the
pair that it predicts, the simulator's error on the 41 pairs of foot and shooters moved from 11.09 to 11.06 men, and on no
kind by more than 0.15.

| Kind | Pairs | Battles | No model | Calculator before the corrections | Calculator | Simulator | Right side, simulator | Battles in the band |
|---|---|---|---|---|---|---|---|---|
| Foot and shooters together | 41 | 168 | 16.5 | 13.9 | 11.7 | 11.1 | 126 of 168 | 52 % |
| Foot against foot | 28 | 127 | 16.3 | | 12.4 | 12.1 | 89 of 127 | 51 % |
| A side shoots | 13 | 41 | 17.2 | | 9.7 | 7.8 | 37 of 41 | 54 % |
| Riders | 11 | 23 | 17.8 | | none | 13.4 | 20 of 23 | 26 % |
| Machines | 4 | 8 | 24.7 | | none | 4.5 | 8 of 8 | 12 % |

Battles that no number was read from: 39 of 12 pairs, fought on 2026-12-03 after the numbers were fixed. 31 of them ran at
a fixed step and not drawn (the pace of step 3), so they also carry what that pace changes.

| Kind | Pairs | Battles | No model | Calculator | Simulator | Right side, simulator | Battles in the band |
|---|---|---|---|---|---|---|---|
| Foot and shooters together | 8 | 28 | 21.1 | 7.4 | 9.1 | 27 of 28 | 61 % |
| A side shoots | 6 | 13 | 19.3 | 7.9 | 11.1 | 12 of 13 | 69 % |
| Foot against foot | 2 | 15 | 23.6 | 6.5 | 4.2 | 15 of 15 | 53 % |
| Riders | 1 | 8 | 20.7 | none | 14.8 | 8 of 8 | 0 % |

- The rule was set before the tool was written: it lands only if it predicts recorded battles at least as well as the
  calculator of that day. It does (11.1 men against 13.9). Against the corrected calculator it is not distinguishable on the
  battles of the first table, and it is worse on the unseen pairs where a side shoots (11.1 against 7.9 men, six pairs). The two tools
  answer two questions (the table at the top of this section), and neither replaces a battle.
- The battles themselves vary. The margin of one battle has a standard deviation of 7.9 men (81 repeats), and the mean of a pair's
  battles still carries about 5.7, so no model can come under that.
- **The band is too narrow.** It should hold 80 percent of the battles and holds about half, since it has the model's dice and
  not what the model leaves out. Read 60 to 40 as "near even". Of the 168 battles of foot and shooters the side that the
  simulator names was ahead in 75 percent.
- **Wider dice do not repair the band** (2026-12-03). The simulated margins of one pair already spread 9.0 men, more than the
  7.9 of a recorded pair. What misses is the middle: over the 87 pairs and role sets it is off by about 9.6 men (9.5 on the 45
  battles of 2026-12-03 that no number was read from). A larger `model_error` moves the middle too. From 0.20 to 0.40 the band
  of foot and shooters rises from 52 to 68 percent while the error rises from 11.1 to 11.6 men, and on the 45 unseen battles
  from 9.7 to 11.1 men with a worse Brier score (0.063 to 0.083), so it stays 0.20. A band of 1.28 times the root of the
  simulated spread squared plus 6 men squared holds 79 percent of the 168 battles and 96 percent of the 45 unseen ones: read a
  forecast's margin as its middle plus or minus about 14 men. On 36 later shooter duels (2026-12-04, after #1727; 29 in the
  scored kinds) the same band held 86 percent, the simulator was off by 11.7 men and the calculator by 8.5. The scripts and
  their output are in `E:/Temp/troop-duels/band`.
- **Riders:** the simulator names the side that is ahead in 20 of 23 battles, but its margin is off by 13 men of 30. Read the
  side and not the numbers. **Machines** (a chariot, a ram) have four pairs.
- **Archers against archers:** the launch speed of the bow decides these duels more than the model says. Over 17 pairs the error goes
  with the difference of the two launch speeds (correlation 0.63). More such pairs are necessary before a rule can be read.

**What it leaves out.** Who stands near whom (the engine shakes the men within 4 m first), the general and his fall, dread and
rally auras, formations and orders, terrain, the deaths of men who flee (the side behind loses 86 percent in the battles and 78
in the simulator), stamina, knockdown, friendly hits, the missile accuracy of a role, and every trait that the calculator leaves out.

**Cost.** 2,000 fights of one pair take about 5 seconds on one core. The score of 215 battles takes about 30.

## What this calculator does not know

The report's own table lists these. In short: the AI's aim, block and parry; hit location; the seconds one
blow really takes (only the mean interval of a man's blows in a group is measured); formations, morale and routing;
terrain, light and weather; auras, conditional rows, stamina, knockdown, poison, bane, set spear and
reach; item modifiers, perks and captains; and the TAOM combat services (crush through, including `holdBlock`
and `frenzy`, cleaving blows, troll strikes, signature strikes, the troll shield floor). A rider charges once. The armour a
shield on the back adds to a hit from behind and the passive attack scaling of a couch are not
modelled, and a horse charge is taken as blunt. A shield that blocks no missile (`CanBlockRanged`)
is taken to block them, and a missile's launch speed (the 500 cap before the drag) is not read.
Every missile troop opens at `ENGAGE_RANGE_M`, so a marksman's range percent (the longbowman's, #1680),
which moves the game's AI range and leaves the shot as it was, shows nowhere in a duel. The stun of a mace
(#1690), the wheels of a chariot and Unsteadied (#1719) change no number, a wound that the missiles left is not paid on after the shooter takes a blade that leaves none (3 to 6 health at most for a crossbowman), and a bleed, a puncture or a dent counts only inside the one duel: the health a man loses
after his enemy turns away, and the blows of other men on a dented man, are not counted. The scores (melee
damage a second, the charge, the blows to die) price one blow on a fresh man, so they hold neither.
No balance run of the calculator or the simulator has been made yet for #1719 (owed).
A `specialties` member with a bad entry is applied by its good entries here, where the game's
`SpecialtyConfigReader` rejects the whole member at the first bad entry. The gate `python tools/troop_roles.py --check`
refuses such data, so shipped data never shows the difference.

A kill takes a whole number of blows of the expected damage (`_step` in `tools/troop_duel_fight.py`). The
simulator has no such step: each of its blows lands on one region with its own dice.
The blow is one mean over the hit locations, so the count is `ceil(health / mean blow)` for each
loadout, and a bonus moves a duel only in whole-blow steps. On 2026-12-01 the duel of
`dg_khamul_shadow_guard` against `mordor_num_temple_guard` read log2 0.114 with and without the
#1670 tiers and assassin mark: both sides gained the mark, each side's kill time fell by a quarter
(3.523 s to 2.642 s, 3.813 s to 2.860 s), and the margin did not move, while the two real battles on
each build changed winner (kills 22 to 60, then 60 to 43). A second way to no change: a troop that
carries throwing weapons counts as a missile troop, so its opponent's kill time is mostly the walk
in (`goblin_berserker` against `urukhai_berserker`, 14.271 s with and without the mark, one blow
kills either way). Judge a bonus of 5 to 15 percent by the scores (damage a second), which have no
such step, or by real duels (`tools/run_troop_duels.py`) with many repeats: one battle's kill margin
varied by about 6 kills (standard deviation over 59 repeated pairs of 30 against 30).

## Performance

A run over all 1140 characters with a role (the count after #1671) takes about 45 seconds on the desktop and writes a JSON of
about 4.9 MB and an HTML of about 1.9 MB (the custom and campaign runs of 2026-12-01 on the
roles-ranged data, with the tier by opponent view and the review fixes: 42.2 s and 40.9 s; the CLI
prints the count and time). The view adds the duels of each tiered troop's "without" fighter against the panel; the
"with" duels are the overall rating's own.

## Changelog

- 2026-12-01: first version (#1670): the trait merge port, two modes, duels, ratings, the JSON and
  HTML report, and the pairs to check.
- 2026-12-01: review fixes: the melee mode is chosen by its kill time against the victim, a bow or
  crossbow archer's shield is on his back while he shoots, the horse bump takes no role trait, and the
  assassin and machinery rows are labelled as design data.
- 2026-12-01: what a tier changes against each kind of opponent (`tier_effect_by_opponent`): each
  tiered troop against the panel with and without its tiers and mark, and the overall win share with
  and without in the specialty table.
- 2026-12-01: review fixes: the assassin block's `rangedTraits` row for a troop that shoots, the
  merge order (assassin before race) and the trait bounds; the ram and mount weakness only on a war
  machine's mount, and no ram through a raised shield; the mounted weapon penalty in both modes;
  thrown stacks summed over items; a launcher with no ammunition gives no missile; race Monsters
  resolved across files; the ward only behind a shield; the last whole shot of a phase kept; the
  level table lists each troop once; the HTML sorts "never" last and equal numbers as equal; the
  cross table says its win share is inside its sample; the factor table's attack share is the time
  saved.
- 2026-12-01 (#1675): the `shieldBreak` trait of Shock Infantry and Berserkers in the trait merge port and in a melee blow's shield damage.
- 2026-12-01 (#1680): the marksman `rangePercent` of the longbowman in the trait merge port (scaled, held to 0 to 50). It changes no number of a duel: in the game it moves the AI's range and not the spread of a shot, and the calculator opens every missile troop at one range.
- 2026-12-02 (#1690): the `bleed` and `sunder` rows in the trait merge port and in a landed melee blow (`_Blow`, `_step`), and the `stun` row in the merge port only. Shock troops kill the panel sooner by 8.6 percent on average and berserkers by 1.4 (Custom Battle; [role-effects.md](role-effects.md) "Balance").
- 2026-12-02 (#1691): the trait merge port adds each variant of a role's generated row to the function row at factor one, before the culture factor, as the resolver does; a row with no `variants` member resolves as before.
- 2026-12-02 (#1678, step 2): the corrections that the recorded battles gave, and the group fight simulator. The AI's pause is
  in every blow and shot (the calculator struck every 1.1 s where the battles show a blow every 5.8 s); a grip with a swing never
  thrusts; a two-handed swing lands with 0.8 of its magnitude; a bleed and a dent run out when no new blow comes in their
  seconds. The held-out error on 41 pairs fell from 13.9 to 11.7 men of 30. Of the overall ratings the rank correlation with the
  old ones is 0.96. Bowmen (0.170 to 0.129), skirmishers (0.435 to 0.335) and longbowmen (0.530 to 0.442) fell. Crossbowmen (0.210 to
  0.306), pikes (0.248 to 0.281) and shock troops (0.194 to 0.233) rose (win share against the panel, Custom Battle). Times and damage a second of
  an older report cannot be compared with a new one.
- 2026-12-01 (#1678, step 1): `troop_duel_fit.py` fits the constants to real battles and reports what
  they identify. For it, `PROGRESS_EFFECT`, `IMPACT_POINTS` and `CHARGE_DOT` are read when a call is
  made, and `troop_duel_fight.exchange()` gives the per-blow counts of a duel. No default and no
  number of the report changed (the JSON and the HTML of the shipped data are byte-equal).
- 2026-12-02 (#1678, step 1): the stage A estimand is the equal-weight mean over pairs, with a t
  interval (n - 1 df), a pair floor of 10, a heterogeneity gate (Cochran Q, I2) before every affirmative
  verdict, `DEFAULT HOLDS` renamed `DEFAULT NOT EXCLUDED`, a first line that names eligibility, and
  the JSON rows carrying the pair estimates, sd, df, Q, p_Q and I2 (`bootstrap_rounds_with_a_fit` is
  gone; `--bootstrap` sets the stage B rounds only). The two 40 seed limits are 32 (coverage) and 8
  (false moves).
- 2026-12-02 (#1678, step 1): review fixes of the fit. A meta mismatch is exit 2 unless the set is a
  `--variant-set`; `--bootstrap`, `--folds` and `--min-pairs` are checked; an ok record without its kill
  counts, a blocks root with no block and a results file given twice are refused; the interval carries
  its measured coverage; held-out pairs also in a fitted set are scored in their own row; the report
  prints the equal-pair-weight estimate, the heaviest pair's weight and the spread by victim troop;
  a set under six two-sided units has no side term; decided battles and limit battles are counted;
  the outcome table has the paired interval of no model minus before; the first line names the
  constants that could move; the reader noise figures are those of `reads_for_fit.json`.
- 2026-12-03 (#1678, step 3): the report has a Pace column that names the fixed step and the drawing of each results set (and says so when
  a set's records name neither), and `--check-pairs` prints one `--duel <a>,<count>,<b>,<count>` flag for each pair in place of the five
  separate duel flags.
- 2026-12-03: the unique tier (#1716): `TIER_ORDER` and the tier label have `unique` above `legendary`, and `RolesData.unique_troops` (the `uniqueTroops` block, read only when the unique factor loads) gives a listed troop the unique factor for his function and his assassin mark, as `TroopRoleResolver` does. `UniqueTierTests` pin the factor of a listed troop and of a sibling of the same role.
- 2026-12-03 (#1719): `puncture` in the trait merge port (`troop_duel_roles.py`), in the duel calculator
  (`troop_duel_fight.py`: piercing melee blows and wounding missiles, using the victim's single bleed stack), and in the
  group fight simulator (`troop_duel_sim_model.py`). Neither tool models `suppress`, so the Shield Wall suppression rule is not modelled. Balance runs are owed.

## GitHub Issue

- **Issue:** #1670; #1678 for the fit and the simulator
- **Status:** Closed on 2026-12-01 with `triage-needs-ingame`; #1678 is open for its step 3 (more battles for each game start)
