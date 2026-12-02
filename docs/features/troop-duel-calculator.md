# Troop Duel Calculator

## Overview

`tools/troop_duel.py` rates every troop that has a role (#1649) by duels: one man against one man,
worked out in the engine's own blow arithmetic, with no game run. It writes one JSON of every number
and one self-contained HTML report with sortable, filterable tables in light and dark. It is a
read-only balance tool (#1670); it changes no game file.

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
function row are combined (each scaled by its scale times the culture factor), then the assassin row
(scaled by the assassin tier factor when the data has one), then the assassin block's `rangedTraits`
row at the same factor when the troop's function shoots (bowman, crossbowman, horse archer,
skirmisher, hybrid archer, longbowman, mounted skirmisher), then the race row, then the troop override replaces what it names, and last each trait is
held to the bounds of `TroopTraitsBuilder` and `TraitValidator` (might and shock -90 to 300, resist -300
to 90, ram charge and mount weakness at most 500, shield break at most 200, marksman reload -50 to 100, accuracy -100 to 90 and range 0 to 50).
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

The tiers are read from the data's `specialtyTiers`: `uncommon` (1.15), `rare` (1.3) and `legendary`
(1.5) on the roles-ranged data, never from a constant. On data with no `specialtyTiers` (the trunk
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
blow, and then each side fights with the melee mode that kills this victim soonest (`best_strike`).
Each mode is tried on a copy of the victim's health, shield and animal pools, so the blocked blows,
their stun and the shield's hit points count, not only damage over the cycle: a fast thrust that pays
a long stun on every blocked blow loses to a slower swing against a big shield. A tie (both past the
cap) goes to the most damage a second. The shield and the mount take their share of blows while they
last. A blow the shield blocks costs its attacker his stun (`StunPeriodAttackerSwing` or
`StunPeriodAttackerThrust`, read by the engine only on the defend path); a blow that lands costs none,
so the attack cycle leaves the stun out. A shield counts only while its bearer fights with a mode a
shield allows: a troop whose best mode against this opponent is its two-hander fights without the
shield. That choice is taken against the opponent's own shields as raised, so it does not chase
itself. A bow or a crossbow takes both hands: while a troop shoots back with one, its shield is on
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
  mostly against other functions (a spear troop's bonus against riders, a line or guard troop's
  missile ward against archers, a rider's charge against foot), which the round robin inside one
  function cannot show. So each troop with a function tier, a weight tier or the assassin mark duels
  the panel twice: with its tiers and mark, and without them (the same fighter the `function_without`
  rating uses). The panel troops stay as they are in both. One row per troop function, tier label
  and opponent function. The tier label is `legendary`, `rare` or `uncommon` (the highest of the function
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
| `DUEL_TIME_CAP` | 600 s | a draw at the cap |
| `REF_MELEE_MAGNITUDE`, `REF_ARROW_MAGNITUDE` | 60, 70 | the reference blows for blows to die |
| `REFERENCE_PERCENTILES` | 20, 50, 80 | light, medium and heavy reference armour |
| `LOADOUT_ENUM_CAP`, `MAX_LOADOUTS` | 256, 4 | loadout enumeration |
| `TOP_PER_FUNCTION` | 5 | the cross-function round robin |
| `CHECK_PAIR_COUNT` | 30 | men a side in a pair to check |
| `LOPSIDED_MARGIN`, `NEAR_EVEN_MARGIN`, `CLONE_LOG2` | 2.0, 1.15, 0.01 | pair classes |
| `LITTLE_CHANGE_SHARE` | 0.05 | a factor that changes little |
| `TIER_EFFECT_TOP_TROOPS` | 3 | troops named in each row of the tier by opponent table |

None of these is measured. The pairs to check (below) are how they get fitted.

## Key Files

| File | Purpose |
|------|---------|
| `tools/troop_duel.py` | The CLI and the report document |
| `tools/troop_duel_*.py` | The package modules (table above) |
| `tools/tests/test_troop_duel.py` | The unit tests |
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
- Run: `python -m unittest tools.tests.test_troop_duel`.

## How to verify in game

**Preconditions:** a build with the duel step of the command trial (#1670), the game installed, and
the pairs printed by `python tools/troop_duel.py --check-pairs`.

1. Run each printed line through `python tools/run_command_trial.py <line>`. Each line is the duel
   step's flags (`--steps roles_duel --duel-a <id> --count-a 30 --duel-b <id> --count-b 30`). The
   step writes one line with both sides' numbers; pass is the predicted side winning a lopsided pair,
   and a near-even pair ending close.
2. A lopsided pair that the real battle reverses, or a near-even pair that ends lopsided, names a
   constant to fit (most likely `SHIELD_BLOCK_SHARE`, `HIT_WEIGHTS` or `AI_AIM_SHARE`).

This check is owed: the calculator has not yet been compared with a real battle.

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

## What this calculator does not know

The report's own table lists these. In short: the AI's aim, block, parry and attack choice; hit
location; absolute swing and shot times (they are an index); formations, morale and routing;
terrain, light and weather; auras, conditional rows, stamina, knockdown, poison, bane, set spear and
reach; item modifiers, perks and captains; the TAOM combat services (crush through, cleaving
blows, troll strikes, signature strikes, the troll shield floor); and the race abilities (berserk,
bloodlust, stand fast and the others in `race_abilities.json`). A rider charges once. The armour a
shield on the back adds to a hit from behind and the passive attack scaling of a couch are not
modelled, and a horse charge is taken as blunt. A shield that blocks no missile (`CanBlockRanged`)
is taken to block them, and a missile's launch speed (the 500 cap before the drag) is not read.
Every missile troop opens at `ENGAGE_RANGE_M`, so a marksman's range percent (the longbowman's, #1680),
which moves the game's AI range and leaves the shot as it was, shows nowhere in a duel.
A `specialties` member with a bad entry is applied by its good entries here, where the game's
`SpecialtyConfigReader` rejects the whole member at the first bad entry. The gate `python tools/troop_roles.py --check`
refuses such data, so shipped data never shows the difference.

A kill takes a whole number of blows of the expected damage (`_step` in `tools/troop_duel_fight.py`).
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

A run over all 1140 characters with a role (the count after #1671) takes about 40 seconds on the desktop and writes a JSON of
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

## GitHub Issue

- **Issue:** #1670
- **Status:** Closed on 2026-12-01 with `triage-needs-ingame`; the calculator's fit against real battles is still owed
