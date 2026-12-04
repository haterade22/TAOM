# The Board Is Set: the rules

The board rules of [The Board Is Set](../the-board-is-set.md) (#1721). The code is `Main/Features/BoardIsSet/Domain/`. The numbers are in
`Domain/BoardRules.cs` (the match) and `Muster/MusterRules.cs` (troop to squad), and the code wins over a number on this page.

The maintainer's model is the tactical battle of Age of Wonders 4 (2026-12-03): hexes, squads, three action points, a whole side's turn, answers to
an attack. What is TAOM's own: the dice, one for each soldier, and the [troop roles](../troop-roles.md) with their
[effects](../role-effects.md).

## Pace, the goal every number serves

| Goal | What serves it |
|---|---|
| Archers shoot in round 1 or 2 | Range 7, move 3, 13 hexes between the front rows |
| Horsemen reach the enemy in round 2 | Move 6 |
| Foot squads meet in round 3 or 4 | Move 3 on both sides |
| A match takes 10 to 15 minutes | Six squads a side, about 7 rounds, a limit of 10, and stones that end a stand-off |

`BoardPaceTests` plays AI matches with fixed seeds and fails when the medians leave these goals.

## The board

- 16 by 9 hexes of 4 metres. Each side deploys in its two end columns.
- A step goes to one of six neighbours and costs 1 on a field, grassland and barren ground, and 2 or 3 on harder ground (below). A blocked hex (rocks) stops movement
  and the line of sight.
- Enemies stop the way, friends do not, and two squads never end on one hex. A squad never blocks a line of sight.
- **Held ground:** a squad that fights hand to hand and is on its feet holds the six hexes around it. An enemy that steps into one ends that move
  there; it may start another from there if it has steps left.
- **Ground and rocks:** the seed lays 4 rocks in two pairs and 48 single special hexes (`Muster/BoardScatter.cs`): 10 woods, 10 stony ground, 10 grassland, 10 marsh and 8 barren
  ground. Every laid hex and every hex the scene blocks mirrors to the other half, so both sides face the same ground. The scatter leaves the first three columns of each side
  and the three stones clear, and puts no rock beside a stone. Players see the ground when the match opens and may still exchange or move squads at the muster.

| Ground | Count | Steps (foot / riders / giants) | Effect | Who gains |
|---|---|---|---|---|
| Field | every other hex | 1 / 1 / 1 | none: charges run freely, no cover from missiles | Riders and squads with a charge, by contrast with the harder kinds |
| Woods | 10 | 2 / 3 / 2 | +6 defence against missiles; stops charges | Foot squads (not riders or giants) |
| Stony ground | 10 | 2 / 2 / 2 | +5 defence hand to hand; stops charges | Watch roles (line, shieldbearer, spear, pike, support, captain, commander) |
| Grassland | 10 | 1 / 1 / 1 | +5 attack hand to hand | Riders and squads with a charge |
| Marsh | 10 | 2 / 3 / 2 (1 if slips away) | -5 defence hand to hand; stops charges | Skirmishers, mounted skirmishers and outriders ignore marsh (1 step, no penalty) |
| Barren ground | 8 | 1 / 1 / 1 | +4 attack with missiles; -4 defence against missiles | Shooters gain the attack; everyone takes the defence penalty |

Woods, stony ground and marsh stop a charge when either the attacker or the target stands on one, unless that ground is the attacker's home.

- **Home ground:** a ground is a squad's home when its resolved role data adds might or resistance there (`Muster/GroundBook.cs`): woods for forest, stony ground for mountain
  and snow, grassland for plain and steppe, marsh for swamp, and barren ground for desert. Home ground gives +1 melee attack (melee might), +1 missile attack (missile might),
  +1 melee and missile defence (cut, pierce or blunt resistance) or +1 missile defence (missile resistance). It clears the ground's defence penalty and charge stop, but keeps
  the normal step cost. Examples: Mirkwood, Lothlórien, Rivendell and Lindon in woods; Erebor, Ered Luin, Gundabad and the goblins on stony ground; Rohan's riders, Dorwinion
  and Rhûn's riders on grassland; Mordor in marsh and barren ground; Harad on barren ground; Isengard and Umbar have none. The role data decides for each troop.
- **The popup over a hex:** when the pointer rests on one hex for 0.35 seconds, a popup shows its ground, one sentence on what it is good and bad for, and a row for each
  group it treats differently (`GroundBook.Guide`): green for a net gain, red for a net loss or a slower step with nothing for it. Below them stand the chosen squad and the
  squad on the hex, each with what the ground does to it, home ground included (`Client/Features/BoardIsSet/BoardHexTooltip.cs`). A field and rocks show only their sentence.
- **Three standing stones** stand in the middle of the board. A side holds a stone when it has a squad on it or beside it and the enemy has none.

## A round

- A round is one turn of each side, always the same side first. That side pays for it: in its very first turn its squads walk half a move. In its turn a side gives orders to its squads in any order, and back and forth between
  them, until it ends the turn.
- **Action points:** a squad has 3. A move takes 1 point up to half a full move (rounded up) and 2 beyond that. An attack or a guard takes all that are left and ends
  the squad's turn.
- **Guard:** +3 defence and one more strike-back until its next turn. The player may choose its facing; without one it turns to the nearest enemy. Stagger ends both guard and watch.
- **Facing:** a squad faces where it walked or struck last. It looks at three of its six sides.
- **Calls:** a side gets 2 calls at the start of its turn, and unspent calls are lost. A call lets one squad add its role's order to its normal guard or attack, at most one call per squad a turn.

| Role order | Roles | Goes with | Effect |
|---|---|---|---|
| **Watch** | Line, shieldbearer, spear, pike, support, captain, commander | Guard | The first enemy that ends a move beside the watcher, on one of the three sides it looks at, takes one strike at once (spends a strike-back, needs one, never answered). Watchers with set spears add their set-spear percent and cancel a hit mover's charge; others take -2 attack. The watch then ends (the guard stays). |
| **Volley** | Bowman, longbowman, crossbowman, hybrid archer | Missile attack | When at least 2 dice wound across all strikes and the target still stands, the target is pinned: its guard and watch end, it loses 1 strike-back (not under 0), and it loses 2 nerve (never under the fear floor of 2). |
| **Shove** | Shock, berserker, dual wielder, beast | Hand-to-hand attack | When at least 1 die wounds and both squads still stand after the attack and its answers, the target is pushed one hex straight back, keeping its facing. If that hex is off the board, blocked or taken, the target is staggered in place. A giant is neither pushed nor staggered by a non-giant. |
| **Skirmish** | Skirmisher, mounted skirmisher, outrider, horse archer, melee cavalry, shock cavalry, beast rider | Any attack | When the attacker still stands, it may make one move of up to `min(3, (move + 1) / 2)` steps in the same turn with no parting strikes. Normal move rules and enemy watches still apply, and unspent steps are lost at turn end. |

## An attack

- **Light weapons** (one hand, spear, thrown) strike once for each action point left. **Bows** strike once for 1 or 2 points and twice for 3. **Heavy weapons**
  (two hands, crossbow) strike once, harder; a crossbow needs 2 points.
- **Strike-back:** a squad that is attacked hand to hand from a side it looks at answers each strike, as long as it has strike-backs: 1 for most squads, 2 for shield
  squads, dual wielders and beasts, 0 for shooters (a hybrid archer has 1). They come back at the start of its own turn.
- **Flank:** an attack hand to hand from a side the target does not look at has +3 and gets no answer. After the attack the target turns to the attacker if it
  can still strike back.
- **Charge:** a squad with a charge that stands 3 hexes or more from where its turn began strikes with its charge percent, may stagger the enemy, and gets
  no answer. Woods, stony ground and marsh stop a charge unless that ground is the attacker's home.
- **Set spears:** spears and pikes that look at a charge, a horseman or a beast strike first, and the charge loses its weight. If they hit a horseman, the horses
  may rear, and the attack is over. This spends a strike-back.
- **Parting strike:** a squad that steps away from an enemy that holds its ground, looks at it and has a strike-back takes one strike. Skirmishers slip away free.
- **Pressed:** shooters with an enemy on held ground beside them cannot shoot.

### The dice

Each living soldier of the attacker rolls `d20 + attack` against `defence`. A natural 20 always hits and is critical: the damage dice twice. A natural 1 always
misses.

| What a die comes to | When |
|---|---|
| Critical | Natural 20 |
| Hit | The total reaches the defence |
| Ward | A missile would hit, and the target's ward roll (its `missileWard` chance) catches it on the shield. A critical is never warded |
| Shield block | It misses by no more than the shield's part of the defence |
| Parry | Hand to hand, it misses by less than 6, and the target is armed and on its feet |
| Miss | Every other miss |

The damage of a hit is the weapon's dice, times the sum of the attacker's percents, less the armour's percent, less the resistance, at least 1. It comes off the hit
points of the whole squad, and a soldier falls for each soldier's worth that is gone. A squad with fewer men rolls fewer dice.

| What changes the numbers | Change |
|---|---|
| Flank | +3 attack |
| Each hex past 2 for a missile | -1 attack |
| Nerve at half or less (shaken) | -2 attack |
| A watch strike without set spears | -2 attack |
| The target guards | +3 defence |
| A battle line beside a friendly foot squad | +1 defence |
| The attacker stands on grassland (riders and squads with a charge), hand to hand | +5 attack |
| The attacker stands on barren ground, with missiles | +4 attack |
| The target stands in woods (foot only), against missiles | +6 defence |
| The target stands on stony ground (watch roles), hand to hand | +5 defence |
| The target stands in marsh (all but skirmishers, mounted skirmishers and outriders), hand to hand | -5 defence |
| The target stands on barren ground, against missiles | -4 defence |
| The attacker or target stands on its home ground | +1 attack or +1 defence (by role data), and no ground penalty |
| Each point of armour | 5 percent less damage, 50 at most |

When the player points at a target, the attack forecast names the ground's attack points ("Your ground"), its defence points ("Their ground") and when the ground stops a
charge. Pointing at any special hex shows its effect for the chosen squad (steps, points, charge stop and home ground), or the kind's general rule when no squad is chosen.
Each squad card lists the kinds that help it, its home ground first.

## Nerve

- A squad loses 1 nerve for each of its own that falls, and 2 when a friendly squad within 2 hexes falls or runs. It gets 2 back when it destroys a squad.
- `suppress` and `demoralize` take nerve at the end of each round, but never under 2: fear alone breaks nobody.
- A squad with no nerve runs from the field and is lost.
- A squad within reach of a `rallyAura` gets 1 back at the end of each round.

## A squad from a troop

Everything comes from the troop's own record and its resolved `TroopTraits`. Whole numbers only, so two machines agree. A time in seconds becomes
rounds: 3 seconds are one round, at least one.

| Trait | On the board |
|---|---|
| `bleed`, `poison` | Hit points at the end of each round. Poison never takes the last |
| `sunder` | Points off the armour |
| `suppress`, `demoralize` | Nerve, as above |
| `slow` | Hexes off the move of horsemen and beasts |
| `stun` | Its chance, for each die that hits hand to hand, to stagger: no strike-back, and one action point less in the squad's next turn |
| `chargeImpact` | The charge percent and the chance that a charge staggers |
| `bonusVs`, `weakTo`, `might`, `resist`, `armorPiercing` | Their percents on the damage |
| `setSpear` | The percent of set spears and the chance that horses rear |
| `missileWard` | The ward roll |
| `marksman` | +1 attack with missiles; a range percent is one hex more |
| `shieldBreak` | Five dice stopped by the shields break them |
| `rallyAura` | The rally |
| `holdNerve` | Never shaken, never runs |

| Role with few traits | Its board rule |
|---|---|
| line, shieldbearer | The battle line (+1 defence beside a friendly foot squad) |
| skirmisher, mounted skirmisher, outrider | Slips away: no parting strikes |
| outrider | One more hex of move |
| dual wielder | Two strike-backs |

### Price

A squad's price (`Muster/PieceCost.cs`) starts from how hard it strikes a plain tier-5 foot squad (cost 100) and how long it stands against one on a field, adjusted
for move (+3 percent per hex past 3), missile range (+12 percent per hex past 1), melee riders (x0.87) and a measured share for each role, rounded to the nearest 5 (at
least 10). Role shares: crossbowman 1.35, skirmisher 1.35, hybrid archer 1.25, bowman 1.12, shieldbearer 1.06, shock cavalry 0.93, spear 0.93, beast rider 0.90, shock 0.88,
outrider 0.85, horse archer 0.67; unlisted roles use 1.00. Last comes a measured share for each kingdom (the culture of the troop). A fast army chooses its
fights, and the worth of that goes to its other squads, so no share of a role or a stat can carry it. On 2026-12-04 the kingdom shares run from 0.90 (Ered Luin) to
1.11 (the goblins); a kingdom not listed pays 1.00.

## The end of a match

- A side with no squad on the board loses. So does one that is worth a fifth of its start or less at the end of a round, unless the enemy is as badly off.
- From round 3, each stone a side holds at the end of a round is a point. The first side to 10 wins; if both pass it in one round, the side ahead.
- After round 10 the side with more points wins, then the side whose squads are worth more.

## Not on the board yet

Heroes, chariots, war elephants and Mumakil (they need more than one hex), culture sway and banner auras, night, and hero auras.

The role traits that came after the board's prices were measured do nothing on the board yet: puncture, poisoned blades, unsteady, wheels,
charge defence, terror, fearless, reckless, a held block and frenzy. Poisoned arrows do: the board reads the poison's health a second.
