# Debate on the ground of The Board Is Set, 2026-12-03

Issue: #1721. Decision ledger: `d-20261204014028-3522`. Feature page: [The Board Is Set](../features/the-board-is-set.md). Rules: [the rules](../features/the-board-is-set/rules.md).
The form is "A debate" in [outside-models.md](../reference/outside-models.md): two blind plans, unsigned, went to Gemini, Codex, Kimi and Grok, each of which attacked both and offered its own.

## The question

The maintainer's wish (2026-12-03): "terrain bonus, the tiles can have different terrains which impacts troops specifically, won't know the terrain type until you join AND it is random per tile."
Two rules on top: both halves get the same ground (turned about), and a player sees the ground at the muster and may still exchange squads there.
Question: which kinds, which effects and which count of hexes make the ground worth a decision (a computer side that weighs the ground wins 55 to 65 of 100 matches against one that does not) without breaking pace and with every common role within 0.20 of its price.

## The plans

| Plan | Kinds and count | Steps | Role effects | Home ground |
|---|---|---|---|---|
| Plan 1 (builder) | 5 special + rocks; each hex outside 2 deploy cols rolls (45% special, ~55 hexes); Open = plain | 2/3 Forest and Marsh, 2/2 Hill, 1/1 Barren | Forest +4 missile def, no charge, no set spears; Hill +1 range/+1 atk/+2 melee def/no charge up; Marsh -2 def, armour 4+ -1 atk; Barren +10% charge over | 1 step, +2 atk (might) or +2 def (resist) |
| Plan 2 (fresh agent, blind) | 4 special + rocks; 40 hexes (10 Wood, 10 Stony, 10 Turf, 10 Soft), tile by tile, 3 clear cols; Open inert | 2/2/3 Wood, 2/2/2 Stony, 1/2/2 Soft | Wood +4 missile def foot; Stony +3 melee def watch; Turf +3 melee atk riders; Soft -3 melee def (not `SlipsAway`) | 1 step, +1/+2 by `Percent.Of(p, 10)`, ignores Soft |
| Codex (`X`) | 4 special + rocks; 32 hexes (8 Brush, 8 Broken stone, 8 Scree, 8 Grass), 3 clear cols | 1 for all | One kind per `RoleCall`: +4 missile def Volley, +3 melee def Watch, +3 melee atk Shove, +3 atk Skirmish | None |
| Gemini (`G`) | 4 special + rocks; 32 hexes (8 Brush, 8 Stony, 8 Turf, 8 Mire), 3 clear cols | 2 Brush, 1/2 Mire, 1 rest | Brush +4 missile def, -2 mounted melee; Stony +2 melee def Watch; Turf +2 melee atk mounted/charge; Mire -3 melee def mounted/shielded | 1 step, capped at +1 per stat |
| Kimi (`K`) | 4 special + rocks; 24 hexes (6 Wood, 6 Stony, 6 Turf, 6 Soft), 3 clear cols | 2/3 Wood, 2 Stony, 1/2 Soft | Wood +4 missile def foot shooters; Stony +2 melee def shield/spear/pike; Turf +2 melee atk mounted; Soft +2 melee def `SlipsAway` | 1 step only, no combat points |
| Grok (`R`) | 4 special + rocks; 42 hexes in 3-hex patches (12 Rough, 12 Stony, 12 Turf, 6 Soft) | 2 Rough, 1 rest | Rough +4 missile def, +1 shooter atk; Stony +1 atk/+1 def watch; Turf +1 mounted melee; Soft +1 shock/home melee, -1 others | +1/+2 combat, normal steps |

## What the four found

The builder checked each claim in the code or by measurement before using it.

| Finding | Who | Verdict |
|---|---|---|
| The twin of column 13 on an odd row is column 1 (`Opposite`), so three columns must stay clear | Gemini | CONFIRMED |
| A home that walks for 1 step crosses the action-point border and buys a second strike | Codex | CONFIRMED (measured: kingdom spread 10.9 vs 7.1 without it) |
| AI danger (`Threat.WoundOn`) and watch (`WatchValue`) ignored the attacker's ground | All four | CONFIRMED; fixed |
| Set spears and missile range are outside `BlowTerms`, and `Piece` keeps no path for "charge over" | Codex, Gemini, Kimi, Grok | CONFIRMED; Plan 1 rules dropped |
| Mapping Open to plain breaks all-Open pricing (`PieceCost`) and hands six kingdoms free points | Gemini, Grok | CONFIRMED; Open stays inert |
| A dense board makes horsemen late (median round 3) | All four | WRONG in measurement (median stayed round 2 in every run) |
| A person can exchange squads at the muster against the ground while the AI drafts blind | All four | CONFIRMED; accepted as a known limit |

## What was taken and what was refused

| Taken | From |
|---|---|
| Tile-by-tile mirrored pairs, 4 rocks first, 3 clear columns, Open inert | Plan 2; 3 clear columns confirmed by Gemini |
| 5 kinds in 18 pairs = 36 hexes (8 Wood, 8 Stony, 8 Grass, 6 Marsh, 6 Barren), then each effect raised one point (`GroundBook.cs`: Cover 5, Hold 4, Ride 4, Mire 4, ClearShot 3) | Builder's mix M4, raised after measuring the built code |
| Foot-only Wood cover, Watch roles on Stony, `Mounted` or `ChargePercent > 0` on Grass, `SlipsAway` immune on Marsh, shooter bonus and target penalty on Barren | Plan 2, Gemini (`Watch`, `ChargePercent > 0`), builder (Barren) |
| Home ground from resolved `TroopTraits`, capped at +1 per stat, clears defence penalty and charge stop, normal steps | Gemini (+1 cap), Codex and Grok (normal steps) |
| Fixed AI danger and watch checks, and the 480-match ground gate (55 to 65%, seed 1723, real steps) | Plan 2 and all four |

Refused: 3-hex patches (Grok; breaks "random per tile"), Hill range, Forest no-set-spears, Barren +10% charge and Open = plain (Plan 1; outside `BlowTerms`, swallowed by d6 rounding or breaks pricing), 1-step home walk (Plans 1 and 2, Gemini, Kimi; tilts kingdoms), dropping home ground (Codex; fell under 55% in 240-match `M2`), and relaxing test limits when the first built run failed (fixed effects and prices instead).

## Dead ends

- Fewer than 25 special hexes, or weak effects, decide nothing: baseline 51.9% (`ground_round1.txt`, `0`), Codex 52.5% (`X`), Kimi 24 hexes 52.9% (`K`), Gemini 32 hexes 54.0% (`G`).
- Home ground with 1-step walks tilts kingdoms: `M1` spread 10.9 points (`isengard -20.0`, `lothlorien +20.0`) against `M4` 7.1 (`ground_round2.txt`).
- Valuing a ground point at 2 in the AI makes squads sit still and lose: ground share fell to 52.1% (`ground_round3.txt`, `footing 2`).
- Stronger numbers than `GroundBook.cs` gain nothing: `w3` (stronger) won 57.2% against `w1` 57.3% and `w2` 57.4% (`ground_round7.txt`).
- Removing shieldbearer bonus on stony ground dropped the ground share to 53.1% (`ground_round6.txt`, `v8`).

## Measured numbers

The file names are the printed results of a trial test that is not in the repo; `BoardPaceTests` prints the same measures for the built code. Pace is median rounds (first shot, horsemen, foot, match length).

| File and line label | Armies / pairs | Ground | Calls | First side | Pace | Notes |
|---|---|---|---|---|---|---|
| `ground_round1.txt` / `0 change nothing` | 240 / 480 | 51.9% | 55.0% | 47.9% | 2 / 2 / 3 / 6 | Baseline; shieldbearer 0.13, shock -0.20 |
| `ground_round1.txt` / `A architect` | 240 / 480 | 51.7% | 55.2% | 47.5% | 2 / 2 / 3 / 6 | Plan 2; spread 10.8, shieldbearer 0.28 |
| `ground_round1.txt` / `B mine, each hex rolls` | 240 / 480 | 59.2% | 54.2% | 45.4% | 2 / 2 / 3 / 6 | Plan 1; spread 15.1, shieldbearer 0.27 |
| `ground_round1.txt` / `X Codex, one kind for each call` | 240 / 480 | 52.5% | 51.5% | 52.5% | 2 / 2 / 3 / 6 | Spread 7.5; fails ground and calls |
| `ground_round1.txt` / `K Kimi, home walks only` | 240 / 480 | 52.9% | 55.2% | 50.4% | 2 / 2 / 3 / 6 | Spread 8.7; shieldbearer 0.23 |
| `ground_round1.txt` / `G Gemini, home capped at 1` | 240 / 480 | 54.0% | 58.3% | 49.6% | 2 / 2 / 3 / 6 | Spread 10.5; shieldbearer 0.26 |
| `ground_round2.txt` / `M1 mix, 36 tiles, home 1` | 240 / 480 | 54.6% | 57.5% | 49.2% | 2 / 2 / 3 / 6 | Home walks 1 step; spread 10.9 |
| `ground_round2.txt` / `M2 mix, 36 tiles, no home` | 240 / 480 | 51.3% | 56.7% | 49.6% | 2 / 2 / 3 / 6 | No home bonus; spread 7.0 |
| `ground_round2.txt` / `M4 mix, 36 tiles, home 1, home steps as others` | 240 / 480 | 55.0% | 59.2% | 49.6% | 2 / 2 / 3 / 6 | Home normal steps; spread 7.1 |
| `ground_round3.txt` / `footing 2` (`M4`) | 240 / 480 | 52.1% | 58.1% | 49.2% | 2 / 2 / 3 / 7 | AI sits on ground; beast_rider -0.24 |
| `ground_round4.txt` / `R Grok, effects on single tiles` | 480 / 960 | 54.5% | 56.7% | 49.8% | 2 / 2 / 3 / 6 | Spread 5.3; shieldbearer 0.24, outrider -0.29 |
| `ground_round4.txt` / `M4 mix, 36 tiles, home 1, home steps as others` | 480 / 960 | 56.7% | 59.0% | 48.1% | 2 / 2 / 3 / 6 | Spread 4.8; kingdoms 33.0% (`angaladh`) to 68.9% (`goblin`) |
| `ground_round6.txt` / `v1 as built, footing 0.5` | 960 / 1920 | 55.8% | 57.2% | 47.3% | 2 / 2 / 3 / 6 | First 480 block 54.8%; outrider -0.29, crossbowman 0.25 |
| `ground_round7.txt` / `w3 footing 0.75, stronger, five prices` | 960 / 1920 | 57.2% | 57.6% | 51.4% | 2 / 2 / 3 / 6 | No gain over `w1` (57.3%) and `w2` (57.4%) |
| `ground_round8.txt` / `x1 final, footing 0.5` | 960 / 1920 | 55.8% | 55.3% | 49.5% | 2 / 2 / 3 / 6 | The code; west 50.3%, SE ~1.1 pts, all >=100 roles within 0.08 |

The final ground share (55.8%, SE about 1.1 points) sits near the 55% gate floor. If a later rule change turns that gate red, measure again rather than moving the limit.

## Prices

The first run of the built code failed two gates: shieldbearer hit 0.28 (limit 0.20) and the first 480-match ground block hit 54.8% (limit 55%). Limits stayed fixed. Seven rounds of 3,840 AI matches (`round 0` to `round 6`; after each round the share of a role was multiplied by 1 plus half of what its squads won or lost) corrected `PieceCost.RoleShare`: at `round 0` skirmisher was +0.43 (underpriced), crossbowman +0.32, hybrid archer +0.23, shieldbearer +0.17, horse archer -0.48 (overpriced), outrider -0.25 and shock -0.17.
Shares in the code (`Muster/PieceCost.cs`): crossbowman 1.35, skirmisher 1.35, hybrid archer 1.25, bowman 1.12, shieldbearer 1.06, shock cavalry 0.93, spear 0.93, beast rider 0.90, shock 0.88, outrider 0.85, horse archer 0.67. In `ground_round8.txt` (`x1`), every role with 100 or more squads sits within 0.08 of its price (worst: outrider -0.08).

## Blind review of the built code

Codex and Grok reviewed the built files without the plans (`review-codex.md`, `review-grok.md`).

| Defect | Who | Fix |
|---|---|---|
| `BoardScatter.Lay` copied supplied scene blockers without rotational symmetry | Codex | Mirror supplied ground before dealing |
| Watch wound cache omitted friendly battle-line defence (`BoardAi`) | Codex, Grok | Include battle-line defence in watch cache lookup |
| Moving missile threats ignored the attacker's ground (`BoardAi`) | Codex | Check reachable firing hexes for missile threats |
| Strike camera missed rocks behind archers and picked obstructed sides (`BoardStrikeCamera`) | Codex, Grok | Weigh squads, woods and rocks together; skip behind-archer shot when a rock stands there |
| Rohan home test unioned all troops instead of checking eligible riders (`GroundBookTests`) | Codex | Test Rohan squad by squad |
| Attack forecast hid when ground stopped a charge (`BoardHudText`) | Grok | Add a forecast reason when ground cancels a charge |
| Flat meshes (`z < 0.01`) risked infinite scale (`BoardProps.Stand`) | Grok | Treat flat meshes as width-scaled like puddles |

Refused (all Grok): dropping missile defence for homes with cut, pierce and blunt resist (1 point of defence against every blow is wanted); skipping the behind-archer shot when woods sit between archers and a far target (the camera stands behind the archers, and five filmed matches show them clear); shifting East's odd-row deploy columns (deploy layout stays as before this change).

## Undo and state

Undo: set the six constants in `Muster/GroundBook.cs` (`Cover`, `Hold`, `Ride`, `Mire`, `ClearShot`, `HomePoint`) to 0 and `Pairs` in `Muster/BoardScatter.cs` to 0.
State: the build passes 283 board unit tests. It has not run in the game yet: ground meshes, colours and texts need one run, and no person has played the mode.
