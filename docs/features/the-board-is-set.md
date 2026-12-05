# The Board Is Set

## Overview

A battle in turns on a small hex board, started from the main menu (#1721). The player picks a kingdom, exchanges and places six squads of its real troops, and
fights the AI. Each squad has three action points a turn, and every living soldier of an attacking squad rolls a die. The soldiers then act out what the dice came
to: the hit, the parry, the block on the shield, the miss or the fall.

The maintainer's model is the tactical battle of Age of Wonders 4 (2026-12-03). The name is Gandalf's: "The board is set, the pieces are moving." It is a working name.
The rules have their own page: [the rules](the-board-is-set/rules.md).

## Why This Exists

- **Vanilla behavior:** every battle is fought in real time.
- **TAOM requirement:** a mode where the troop roles, their effects and the kingdoms' specialties are the game itself. In a battle of 500 men they are hard to see.
- **Without this feature:** that content shows only as small shifts in a large fight.

**Status (2026-12-04):** rules, mission, board, panel, muster, the choice of the side, the calls of the roles and the strike camera are built, unit tested and seen in
the game. Ten unattended matches and five film matches passed, seven of the ten played by the player's own clicks (below). The five kinds of ground, home ground, the measured
role prices, the move rings, the popup over a hex and the kingdom prices at the muster are built, unit tested and seen in the game (`20261203-211253`, `20261204-021424`,
`20261204-035736`). Every other hex is a field. The thicker woods, the forecast reason "The ground stops the charge" and a field's popup on one line are unit tested
(307 board tests on 2026-12-04, `--filter "FullyQualifiedName~BoardIsSet"`) and not yet seen in the game. No person has played it. Co-op, heroes, chariots,
war elephants and Mumakil are not in it. Why the rules look as they do: [the debate of 2026-12-03](../reviews/the-board-is-set-debate-2026-12-03.md) and
[the terrain debate of 2026-12-03](../reviews/the-board-is-set-terrain-debate-2026-12-03.md).

## Architecture

### Design Challenge

The dice must decide each blow, two machines must be able to reach the same match from the same orders, and the engine's combat decides by physics. So the rules are a
pure state, and the mission is a stage that plays what the rules say.

### Component Diagram

```
troop_roles config, troop XML                  board_is_set/board.json (fields, kingdoms)
        |                                                |
PieceFactory, PieceCost, ArmyDraft (Muster)     BoardSetupPrompt, BoardMissionLauncher
        |                                                |
   BoardMatch <--- BoardCommand ---  BoardDirector  <--- BoardSession <--- BoardSelection (player)
   (Domain, pure)                        |       \------ BoardAi
        | BoardEvent                     |
        +--------------------------> BoardPlayback (Play, pure)
                                         |
                                   IBoardStageAdapter: BoardStageAdapter (soldiers, clips, blows)
```

### How a blow reaches the screen

1. `BoardMatch.Apply` carries out a command and adds events. `StrikeRolled` holds one `DieResult` for each die: the soldier, the natural roll, the outcome, the wound.
2. `BoardPlayback` plays the events in order with a time for each. A squad that does not arrive in time is put on its hex, so a stuck soldier never holds up a match.
3. `BoardStageAdapter` gives each die to one soldier. He plays the ready and the release clip of his weapon, and at the moment of impact his victim plays the clip of the outcome (`BoardClips`),
   takes a blow of the engine with one point of damage (sound, blood, flinch), or a blow that kills.
4. `BoardRunReport` asks the engine at each quiet moment how many soldiers of each squad stand and compares it with the rules.

### Why the engine's combat decides nothing

- The two teams are set neutral to each other at the start (`Team.SetIsEnemyOf`), so no soldier looks for a target, and `Mission.CancelsDamageAndBlocksAttackBecauseOfNonEnemyCase`
  (v1.5.7 `Mission.cs:6352`) cancels any blow the engine finds by itself, because the victim is not an enemy.
- Every soldier and mount is `Invulnerable`. The stage makes a soldier `Mortal` only in the call that fells him. A blow that does not fell takes 1 health:
  `Invulnerable` does not stop a wound from `RegisterBlow` (only `Immortal` does, `Agent.cs:5504`), and the squad's hit points are the rules' own.
- When a rider falls, his horse fades out 3 seconds later (`BoardFigure.SendAway`). It is `Invulnerable` too, and without the fade the engine's AI drives it about the
  board. The engine clears a horse's rider when he dies, so a horse that still has a rider (one the blow did not kill) stays. The dead rider still holds the
  horse, but the engine reads no inactive holder. Fords' `RiderlessMountRule` waits 20 s for a living soldier who mounts or dismounts; no board soldier
  mounts, dismounts or claims a horse, so 3 s is safe here. At the end of a match in which a rider fell, the log has one line,
  `[BoardIsSet] riderless horses: due=N sent=N kept=N`.
- The soldiers have no formation. They stand and walk by `SetScriptedPositionAndDirection` with `NoAttack`.
- The mission has no team AI, no morale, no battle-end logic and no player agent. The frame is [Fords of War](fords-of-war.md)'s.

### The board on the ground

`BoardGroundFinder` looks for the most level place that holds the whole board around the middle of the field; hexes nobody can stand on are blocked in the rules. A place that leaves a side
fewer free deploy hexes than it has squads opens no match: `BoardOpening` writes `[BoardIsSet] <scene>: the board's place leaves the <side> side <n> free hexes for <m>
squads; the match cannot start`, and the start goes back to the main menu. `BoardTiles` draws the
outlines once and the coloured hexes when they are first needed. Three facts from the first runs:

- Realm Borders' ground material draws after everything else, so the tiles covered the soldiers. A copy without `MaterialFlags.AlwaysDepthTest` (the engine's `render_after_postfx`) draws with the scene.
- A hex with a squad on it gets a rim and no fill, so nothing lies over a fight.
- At 7 cm the grass hid the grid. The lines lie at 22 cm.

The camera stays still while the picture shows the action well (`BoardCameraRig.Shows`). From the start height that is the whole board. From near it follows each fight gently, and it waits
4 seconds after the player has moved the view. A squad that has not reached its hex 4 seconds after the walk is put there (`late` in the run's last line counts it).

`BoardStrikeCamera` shows each blow from near: a melee from the side of the two squads, a beast from farther away, a volley from behind the archers and then at the target. It takes the side
where no other squad stands before the lens, the hex marks are hidden, and the match rests 1.5 seconds longer after each strike. Only a watched run turns it on (`--strike-camera`); a player has no
option for it yet.

### The panel: one fight, one strip

The lessons of the Seat of Seeing and the battle HUD apply: the middle of the screen stays free, one primary action, large numbers for what the player decides by.

| Part | What it shows |
|---|---|
| Band, top | The round clock and the scoring rule; for each side its name, its points as a race to the winning score with this round's gain hatched, and its army's worth against the break line; the stones in the colour of their holder, split when contested; whose turn, on the middle plate in that side's colour. Worth and stones are as the field has shown them (`BoardShown`) |
| Plate over each squad | A chamfered plate on an underprint in the side's colour (blue `#78BDF5` yours, coral `#F68564` theirs). On its side's turn a squad that can still act has its underprint 3 px off and a small diamond; a squad that is done goes flat and grey, on both sides. It shows the role mark, the soldiers left, and a health bar cut into one cell for each starting soldier (2 to 10). A rail on the right holds at most two marks, in this order: guarding, watching, shield lost, call spent (on its side's turn), shaken. Shaken also cracks the left edge in the nerve colour. Above the plate: thrown down first, then the effects by stacks, at most three, or two and "+n". The chosen squad gets a cream collar in an ink ring (#1762) |
| Folios, bottom corners | Two cards, 452 px wide, open field between them (#1768). Bottom left: the player's chosen squad, else the one under the pointer; while soldiers fight, the two squads of the strike. Bottom right, above the turn panel: the enemy squad under the pointer or in the strike. Each card has a spine in the side's colour, the role mark, the name, the steps left on its side's turn, role, tier and soldiers, the weapon kind, hit points and nerve bars ("Holds" for a squad that never breaks), and a foot row of chips: guard or watch with the bonus, strike-backs left, no shield, stun, then the effects by stacks with the rounds left (three, or two and "+n" when two or more chips stand before them). A squad that is done goes grey with a "Done" pill. In the player's turn the own card gets a drawer under it: cream action pips, the role call button (or "spent", or "No role call"), the horns of the turn, Guard and Next squad. With no squad chosen and none of the player's under the pointer, a short bar holds the horns and Next squad. The panels let a click through to the field, as the buttons-only rule of `BoardHudView` has it; whether a panel should take the click is open on #1758 |
| Middle, bottom | One thing at a time: the odds or the dice of the strike in a 460 by 150 slot; else, on the player's turn, the hint line in a 760 px ribbon ("Order playing out..." while soldiers act). An armed call turns the ribbon deep blue (`#172E44`) |
| Turn panel, bottom right | "Your turn" in blue, "Order playing" while the field is busy, or "Enemy's turn" in coral; End turn in crimson `#A3221B`. When none of the player's squads can act it reads "All squads acted" and End turn goes brighter (`#B8291F`) with a cream rim |
| Details, Log, Speed | Small buttons at the top right; the full cards and the log are hidden until asked for. The cards show only while the match is in play; a click on Details in the muster takes effect when play begins |

- **The side of an attack.** `BoardSelection.Origin`: the part of the enemy's hex under the pointer is the side to strike from (`BoardGeometry.SideAt`); near the middle it is the usual hex, the cheapest. The ground shows the way. A pointer on a soldier's chest counts for
  his hex and not for the one behind him (`BoardFieldView.UnderPointer`).
- **The odds** are soldiers fallen on each side, the average of 120 rehearsals of the attack on copies of the match (`BoardForecast.Rehearsals`); for a giant they are hit points.
- **No result before the blow.** The rules know the end of a strike before the first soldier has swung. `BoardShown` keeps the hit points, the nerve, the life, the hex, the broken shields, the guard and watch, the stagger, the effects and their rounds, the actions and steps left, the strike-backs left, the spent call, the side to move and the end of the match as the field has shown them: a wound counts when the blow lands, a walk, a shove, a stagger or a new turn when the field shows its event. Changes that no event carries (a stagger or an effect that runs out) come from the rules with `BoardShown.Settle`, which the HUD calls whenever the field is idle. The plates, the folios, the turn panel, the calls left and the top band read it; the Details cards still read some live values (#1758).
- **Look:** stone, cream and gold of [the battle HUD](battle-hud-look.md), brushes `TAOM.Board.*` in `TAOMBoardIsSet.xml`, and the image group `FrontEndImageGroups.BoardIsSet`. The marks are files in `GUI/FactionUI/RuntimeSprites/`: each `bd_role_*.png` is a byte copy of the role mark of the same name in `GUI/SpriteData/FactionMap/`, each `bd_effect_*.png` is a copy of the white 64-pixel effect mark of the role icon set, and `bd_action`, `bd_call` and `bd_stone` are the board's own. No tool copies a changed role mark over: copy it by hand. The top band's `bd_band_*`, `bd_stone_left` and `bd_stone_right` come from `tools/make_board_band_sprites.py`, and the squad plate's `bd_plate_*` from `tools/make_board_plate_sprites.py`. `BoardHudPrefabTests` checks
  every binding, every brush and every mark, because a wrong name draws nothing and says nothing. An override such as `Brush.FontColor` stands after `Brush` in the XML, or the brush takes it back.

### Runtime cost

| Work | When | Cost |
|---|---|---|
| Soldiers | The whole match | 60 at most, against 1,000 in a large battle |
| Rules | Once for each order | Microseconds to a few milliseconds |
| AI | Once for each of its orders, on the main thread | It looks at every hex each of its squads can reach and counts each squad's parting blows once. Over 6,319 plans of the pace tests' first 80 matches (Debug build, the desktop, 2026-12-04): 1.34 ms median, 5.74 ms at the 99th percentile, 12.86 ms at most |
| Ground search | Once, behind the loading screen | Up to 197 places (the shipped reach of 160 m at a 20 m step) with 6 turns of 144 hexes, and it stops at the first level one |
| Tiles | Once for the grid; a new mesh when a hex needs a colour for the first time | Then only visibility |
| Panel | Ten times a second, the plates and the dice each frame | Text of the two Details cards (built each refresh, shown or not) and the two folios (each folio sorts the effects of its squad and builds its chip list: at most 6 effects, 7 chips); the top band's worth of each side and hold of each stone over the shown squads, four localized texts and eight number strings built each refresh; a value is written only when it has changed. Not measured alone |
| Ground and rocks | Once (effects at muster, props at load) | One 7-entry effect array per squad; 326 static meshes without a body on the 52 laid hexes (16 rocks, 60 bushes, 20 ferns, 20 logs, 50 pebbles, 60 flowers, 10 puddles, 50 reeds, 16 bones, 24 dry plants) plus 3 standing stones and 4 rocks per scene-blocked hex. Not measured alone; the whole match is in [Performance Notes](#performance-notes) |
| Odds | When the pointer moves to another enemy, side or hex to strike from in the player's turn; the same attack from the same hex keeps its odds | 120 rehearsals of the attack: over 2,296 forecasts of the same 80 matches, 0.95 ms median and 14.27 ms at most, about 0.6 MB each (0.9 MB at most) |
| Hex popup | Once for each hex the pointer rests on for 0.35 s, and again when the chosen squad changes | One engine tooltip (its view model and movie) of 2 to 10 rows; in other frames a timer, a compare and two scans of the squads, with no allocation. Not measured alone |

## Configuration

### Config File: `Main/_Module/ModuleData/board_is_set/board.json`

| Field | Type | Description |
|-------|------|-------------|
| `maps[].scene` | string | The scene; the first one is the default |
| `maps[].name` | string | `{=KEY}English` |
| `maps[].reach` | number, 0 to 400 | How far from the middle of the field the level ground is searched, in metres (default 120) |
| `maps[].turned` | `true`, `false` or absent | West stands on the other side; any other value logs a warning and reads as false. Set it on a field where the soldiers are dark because the camera looks into the sun: the engine has no function that reads the sun's direction |
| `kingdoms[].culture` | string | The culture id. The list is here because the main menu asks before any game, and so any culture, is loaded |
| `kingdoms[].name` | string | `{=KEY}English`, the culture's own key |

The numbers of the rules are in code: `Domain/BoardRules.cs` (the match), `Muster/MusterRules.cs` (troop to squad), `Muster/GroundBook.cs` (ground effects),
`Muster/BoardScatter.cs` (ground counts) and `Muster/PieceCost.cs` (squad prices). Two co-op machines must hold the same numbers, and the same version of the mod gives them that.

To look for new fields: `python tools/run_board_autorun.py --looks scene_a,scene_b` takes a picture of the laid board in each. With `--then-match` it plays the
match after the looks, in the same start of the game.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/BoardIsSet/Domain/` | The rules and the AI: no engine type, whole numbers, its own seeded dice |
| `Main/Features/BoardIsSet/Muster/` | A troop and its role to a squad, the cost, the draft, the first places |
| `Main/Features/BoardIsSet/Play/` | Geometry, ground search, playback, the player's selection and the odds he reads |
| `Main/Features/BoardIsSet/BoardDirector.cs`, `BoardSession.cs` | The turn loop and the one seam the client reads |
| `Main/Features/BoardIsSet/Hooks/` | The mission's launcher and its logic |
| `Main/Features/BoardIsSet/BoardOpening.cs`, `BoardExit.cs` | The opening of a match (the place on the ground, both armies, the laid ground, the side that begins) and the way back to the main menu after the result or a failed start |
| `Client/Features/BoardIsSet/BoardClick.cs` | Each button that does work (begin, guard, call, next, end turn, leave, another battle, and the muster's exchange) runs through it: a click that throws writes an error line, and the match goes on. The buttons that only show or hide a panel, or set the pace, do not |
| `Main/Adapters/BoardStageAdapter.cs`, `BoardFigure.cs`, `BoardClips.cs` | The soldiers |
| `Client/Features/BoardIsSet/` | Game manager, camera, tiles and pointer, panel |
| `Main/_Module/GUI/Prefabs/BoardIsSet/BoardHud.xml`, `Main/_Module/GUI/Brushes/TAOMBoardIsSet.xml` | The panel and its brushes |
| `Main/Features/BoardIsSet/Muster/BoardScatter.cs`, `GroundBook.cs`, `Client/Features/BoardIsSet/BoardProps.cs`, `BoardGroundText.cs` | The five kinds of ground and rocks: dealt hexes, squad effects, props on the field and hover texts |
| `Client/Features/BoardIsSet/BoardHexTooltip.cs`, `GroundBook.Guide` | The popup over a hex: its ground, who gains and who loses there, and what it does to the chosen squad and the squad on it |
| `tools/run_board_autorun.py` | The unattended match |

## Dependencies

- `TroopRoleResolver`, `TroopRoleDescriber` (Troop Roles): the role, its traits and its name.
- `FordsEngine`, `FordsMissionSpeed`, `FordsCameraMath` (Fords of War): ground height, the speed button, camera arithmetic.

## Tests

- `TAOM.Tests/Features/BoardIsSet/Domain/`: every rule of the rules page.
- `TAOM.Tests/Features/BoardIsSet/BoardPaceTests.cs`: 240 matches the AI plays with armies of the shipped troops and fixed seeds. They fail when the first shot, the first fights,
  the length of a match, the share of the first turn (43 to 57 percent) or the worth of a common role leave the goals. A role's worth is what its squads take less what
  they lose, as a share of their cost: the hit points of each blow, the worth a squad still had when it broke (to its last striker), and bleed and poison (to the squad
  that laid them). A role with 60 or more squads must stay within 0.20. The tests also fail when a side with calls wins less than 55 or more than 65 percent of 480
  paired matches (seed 1722) against one without, when a side that weighs the ground wins less than 55 or more than 65 percent of 480 paired matches (seed 1723)
  against one that weighs blows as if all non-rock ground were open (both walk real steps and roll real dice), or when a kingdom wins less than 35 or more than 65
  percent of a round robin: every kingdom against every other, 6 matches for each pairing and half, 3,900 matches on draft seed 1725 (about 2 minutes on 8 threads).
  That test prints each kingdom's worth; to measure `PieceCost`'s kingdom shares again, multiply each share by 1 + worth / 2 and run it until the worths stand still.
  Its output lists the share of wins for each role, which is where to look after a change of a role or a price.
- `Play/`, `Muster/`, `Mode/`, `Client/`: geometry, playback, selection, muster, catalog, director, camera, the rosters, the menu entry, the module's wiring,
  and the panel's hint line and Details cards (`BoardHudVMTests`).
- `tools/tests/test_run_board_autorun.py`: the launcher's arm file, its judge and its printout of the result.
- `tools/tests/test_ingame_verdict.py` (`BoardIsSetManifestTests`): the manifest `tools/ingame_checks/1721.toml` on the log lines that
  `BoardRunReportTests.RenderedLines_OfAPassAndAFail_AreTheOnesTheManifestFixturesHold` renders, and on the mode's error and `[Match]` lines.

## How to verify in game

**Unattended:** `./build.ps1`, then `python tools/run_board_autorun.py --west gondor --east mordor --pictures 60`. It passes on `reason=final` and a match result in the done file, `refused=0 wrong=0` on every `[BoardIsSet][Match]` line, a `[BuildStamp]` of this checkout, and a log with no error of the mode and no CrashReport block. It prints the `[Check] id=taom.board-is-set.match` line beside them but does not judge it; `ingame_verdict.py --issue 1721` does.
After a match played by hand, `python tools/ingame_verdict.py --issue 1721` judges the newest log the same way.

**Error lines.** These faults write an `[ERROR] [BoardIsSet]` line: the start, a tick or the end of the mission (the first five, with the stack; a failed start goes
back to the main menu), a click in the panel or the muster, the panel, the field view, the camera, a missing prop mesh or ground material, a field with no ground for
the board and a kingdom with no army. The runner and the manifest fail a run on any such line, and on any `[BoardIsSet][Match]` line with `refused` or `wrong` above 0.
These write only a warning, which fails nothing by itself: a failed return to the main menu (`BoardExit`, `BoardGameManager`), a troop that cannot be read, which
the kingdom's army leaves out (`BoardTroopAdapter`), a squad with no character or team, which is not put on the field (`BoardStageAdapter`; the next count then
reads `wrong`), a bad value in `board.json` (`BoardCatalog`), and an arm file that does not arm the autorun.

Runs so far:

| Run folder (`E:/Temp/board-runs/`) | Match | Result |
|---|---|---|
| `20261203-124738` | Gondor against Mordor | Round 8, 405 s, 45 soldiers felled, 117 looks, none wrong |
| `20261203-125647` | Erebor against Gundabad | Round 6, 398 s, 37 soldiers felled, 112 looks, none wrong |
| `20261203-131425` | Lothlórien against Isengard | Passed, none wrong |
| `20261203-132110` | Mordor with two trolls against Rohan | Failed: one wrong look. A troll's late dice felled a man after the count was settled; fixed |
| `20261203-134309` | Mordor with two trolls against Rohan, `--by-hand` | Round 4, 326 s, 85 orders by clicks, none refused, 86 looks, none wrong |
| `20261203-135248` | Gondor against Mordor, `--by-hand` | Round 9, 450 s, 113 orders by clicks, none refused, 114 looks, none wrong |
| `20261203-144243` | The same kingdoms with the strip, the calls and the rocks, `--by-hand` | Round 8, 484 s, 120 orders by clicks, none refused, 121 looks, none wrong; a squad moved at the muster stands in its new hex |
| `20261203-145148` | Rohan against Isengard, `--by-hand --again` | Round 5, 433 s, 101 orders by clicks, none refused, 102 looks, none wrong; then "Another battle" stood on new ground |
| `20261203-195254` | Gondor against Mordor with one troll, `--strike-camera` | Round 4, 90 orders, none refused, 91 looks, none wrong (fifth of five passing film runs that day) |
| `20261203-211253` | Lothlórien against Mordor on the five kinds of ground, `--by-hand` | Round 9, 125 orders by clicks, none refused, 126 looks, none wrong; every prop mesh found; the muster cards show "Good ground"; the gold and blue fills of the way covered the ground colours (now rings on a hex with ground) |
| `20261204-021424` | Looks at Hills of Harondor and Mordor Plains II, then Rohan against Isengard at the Fords of Isen, `--by-hand --strike-camera` | Isengard won in round 4 (army broken), 395 s, 87 orders by clicks, none refused, 88 looks, none wrong; each look counted its 12 squads right; the pointer check passed (aim at 653,607 px, pointer at 652,607 px, 0.0 m off); the light, the start view, the move rings, the popup, the kingdom prices at the muster and the strike camera seen in its pictures. The popup also stood over both looks, over the strike camera and over the end dialog, and a field's popup was one word wide: fixed since |
| `20261204-035736` | The same command after the popup fixes | The same match again (Isengard in round 4, 394 s, 87 orders, none refused, 88 looks, none wrong); no popup in the two look pictures, in the strike camera pictures or over the end dialog. No attack picture holds a popup (each is taken before its popup opens), so a field's popup on one line is not seen. In rounds 1 to 4 the hand found no charge that the ground stops, so no `stop` picture |

`--by-hand` plays the West side by the player's own clicks, muster included (`BoardHandPlayer`), and takes pictures of the panel. `--again` asks for another battle after the first. `--looks` with `--then-match` looks at the fields first and then plays the match, all in one start of the game,
so one run answers more. Before its "ground" picture the hand player puts the real pointer on the nearest hex with ground that shows in the middle of the
screen, so the popup opens there. With that picture it writes a `[BoardIsSet][Hand] pointer check` line (`BoardPointer.Check`): the hex where the ray of the
pointer crosses the height of the aimed centre (no cast at the scene, so a tree on the hex cannot stop it), the pixels of the aim and of the pointer, and pass or FAIL. The first 10 popups the hand opens write a line each, and each of its pictures with an attack forecast writes a `[BoardIsSet][Hand]` log
line with the charge and the ground points of that forecast. At the first click of each round, until it finds one, the hand player also looks for a squad that charges
and an enemy it would reach by a charge where the ground of either hex stops that charge; it points at that enemy without an order and takes a `stop` picture, whose forecast
line says `charge stopped=True`. A look counts its soldiers against the rules once, at its end, in a `[BoardIsSet][Look]` line.
The judge fails a run when a `[Look]` or `[Hand]` line says WRONG or FAIL, when a look has no count line, or when any `[BoardIsSet][Match]` line has `wrong`
above 0. With `--by-hand` and pictures in a match, it also fails a run with no pointer check that passed, no popup or no forecast line. A run of looks alone
reads the log as a match does. Frame times come from the `[MissionPerf]` heartbeat lines; `[TickProfile]` lines need "Enable Tick Profiler" on in MCM before the game starts. `--no-panel`, `--view-height`, `--east-troops` and `--click-seconds` are for pictures and films; `--pictures 0` takes none. Each run writes `board_events.txt` into its folder: a line with the clock time for every turn, walk, call, strike with its dice, push, fall and flight (`BoardEventLine`).

**Unattended:** the command of the last two runs is
`python tools/run_board_autorun.py --looks battle_terrain_biome_053,taom_mordor_battle_002_forceatmo --then-match --by-hand --strike-camera --scene taom_rohan_battle_fords_of_isen_forceatmo --west vlandia --east isengard`.
Its seeds give the same match each time. Three checks are still owed, for a person or a run with other kingdoms: a field's popup on one line, the forecast reason
"The ground stops the charge" (no forecast of `20261204-021424` had it, and the hand found no such charge in `20261204-035736`; a later run logs a line for each round
without one), and the thicker woods, which were not judged from the pictures.

**By a person (owed):** the pointer, the muster (including squad exchanges after seeing the ground), the panel in play, how clearly the five kinds of ground read, and how it feels:
main menu, "The Board Is Set". From #1743: the hint line at the start of each turn, the Details cards hidden in the muster and over the result, and the horse of a
fallen rider fading out.

## Performance Notes

The [cost table](#runtime-cost) is an estimate from the design, except the number of soldiers and the rows that give a measured time. Run `20261204-021424` measured a whole match by hand
with the strike camera and pictures, 42 to 80 agents, in 65 windows of 5 s (`[MissionPerf]`). From 02:16 to 02:20 another job encoded video on the same PC, so only the 17
windows outside that span count: the main thread took a median of 1.69 ms a frame (1.55 to 2.45), the average frame 8.55 ms and the 95th percentile 10.70 ms, at the frame
cap of about 117 fps. Six of those windows held a frame over 50 ms: 305 ms as the mission started, and 54 to 57 ms in five others, probably the run's own pictures
(UNVERIFIED: no line gives the frame of a picture). Inside the busy span the medians moved little (main thread 1.87 ms), and the longest frames rose to 133 ms. A match
with no pictures and nothing else on the PC is not measured. In that run the feature modules' mission behaviours still joined the board
([RCA](../reviews/rca-board-is-set-2026-12-04.md) F1), so the numbers include their cost; a run after the fix is owed. The match and selection reads that the field view, the painter
and the popup share each frame (`Tick` and `Hover` with no change, `Under`, `WatchFacing`, `HolderOf`, `PieceAt`, `Find`, `CanAct`) allocate nothing once the board
is counted (`PerFrameReads_ABoardThatDidNotChange_AllocateNothing`). The painter's own loop and its tile calls are not measured.

## Known Limitations

- A squad's soldiers wear the troop's battle sets at random, so one of them may lack the weapon the squad fights with. He keeps what he has in hand.
- Vanilla has no dodge clip. A clean miss shows a stagger step to the side.
- A rider hit by a die that does not fell him shows the engine's own flinch and no clip of its own.
- The computer's draft and first placement are blind to the ground, while a human player sees the laid ground at the muster and may exchange or move squads to fit it.
- Scene-blocked hexes come from the field's physics, and `BoardScatter.Lay` mirrors them before dealing the rest, so in co-op the host must send the laid ground and not only the
  seed. Co-op is not built.
- The kingdom prices are measured on the computer's play, and a person may use speed better or worse. Before them (2026-12-03), Ered Luin won 26 percent of a round robin
  and the goblins 76: a spread of 11.4 points, where chance gives about 3. The faster army won 60 to 71 percent of every kind of end, and the stones decided only 17 percent
  of matches. A fit of the per-squad worth finds steps priced too high for the squad itself, so the worth of speed goes to the rest of its army; the stats and races of
  the squads explain a third of the kingdom spread. A steeper price curve, taking away effects, percent bonuses, ground or habits, and mounted prices 30 percent higher
  each left 8 to 13 points. The kingdom shares bring it to 4.4 points on armies the fit did not see (36.7 to 58.3 percent).
