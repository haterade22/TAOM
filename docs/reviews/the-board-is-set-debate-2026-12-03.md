# Debate on the next version of The Board Is Set, 2026-12-03

Issue: #1721. Feature page: [The Board Is Set](../features/the-board-is-set.md). The form is "A debate" in [outside-models.md](../reference/outside-models.md): two plans that did not see each
other, unsigned, to Gemini, Codex, Kimi and Grok, each of which attacks both and offers a third.

## The two plans

| | Plan one (the builder's) | Plan two (a fresh agent's, blind) |
|---|---|---|
| Choices in a turn | One special order for each of ten role groups, each with a rest of three rounds | Two calls a turn for the whole side, four role orders on top of the normal attack |
| The side of an attack | The click chooses, as built | The player chooses, by the part of the enemy's hex under the pointer |
| The field | Cover, rocks, mud and height from the seed | 12 rough and 4 blocked hexes from the seed, mirrored |
| The panel | A card in each lower corner, an odds card, a dice tray, plates with six things | One strip for one fight, plates with three things, soldiers fallen as the large number |
| Evidence | The 240 AI matches of the shipped troops | The same, and a trial of about 2,000 matches with eleven hand-made roles |

## What the four found

Each claim below was read in the code before it was used.

| Finding | Who | Verdict |
|---|---|---|
| `BoardSelection.TargetsOf` takes the cheapest hex and the flank only on a tie, so the click gives the best decision away | All four | CONFIRMED |
| The AI counted the danger of a hex with the terms of the hex the squad stands on, so cover was worth nothing to it, and it counted a shooter's threat as a blow hand to hand | Codex, Gemini, Kimi (the first half); the second half was found on the way | CONFIRMED |
| No code makes a rough hex, so the field is a flat plain | In the facts of the packet | CONFIRMED |
| Plan two's Pin (one wound staggers the target) fires on 92 to 97 percent of volleys and deletes the spear wall | Codex, Gemini, Kimi, Grok | CONFIRMED by arithmetic on `BlowTerms` |
| Plan two's third call for the holder of the middle stone helps the side that is ahead | Codex, Gemini, Kimi, Grok | Accepted as reasoning; not measured |
| An order that moves after an attack needs state: an attack ends the squad's turn | Codex, Gemini, Grok | CONFIRMED (`BoardMatch.Fight` sets `Done`) |
| Orders during a walk break the rule that the field and the rules are equal when an order is given | Codex, Gemini, Kimi | CONFIRMED (`BoardSession.IsBusy`) |
| Plan one's panel makes the player look in three places to judge one attack | Codex, Gemini, Kimi | Accepted |
| `rules.md` names a `rules.json` that does not exist | Codex, Kimi, Grok | CONFIRMED; the page is corrected |

Grok sent the longest list. Its claim that a third step always costs a second action point holds for a move of 3 and for no other. Nothing that only Grok said was used.

## What was taken

| Part | From |
|---|---|
| The player chooses the side; a pointer near the middle of the hex leaves the usual one | Plan two, and the first step of all four |
| One strip for one fight, with the losses of both sides as the large numbers and at most three reasons | Plan two; Gemini's and Codex's form. Hit points and the outcome colours of the dice stay, as Gemini asked |
| Two calls a turn, no bonus call, four orders on top of the normal attack | Plan two, with Gemini's and Kimi's smaller effects: two wounds for a volley, which take the guard, one answer and 2 nerve; a push after the answers; a ride of 3 hexes at most |
| 12 rough and 4 blocked hexes, turned about for the other side, and an AI that counts cover | Plan two, corrected by all four |
| Bows strike 1, 1 and 2 times | Plan two, for bows alone, as Gemini found that it would halve the javelins |
| A faster enemy turn, one event after the other | Kimi |

Refused: ten orders with rests (a list of buttons, all four), height and mud (two new systems for a field that is chosen flat), a handicap for the winner (it hides what went wrong; Codex, Kimi), orders
while a squad walks, a camera that moves by itself, and a first version with no new rule until a person has played (Codex, Grok): the maintainer asked for troop roles with their own orders from the start.

## What the matches show

240 AI matches with armies of the shipped troops and the same seeds (`BoardPaceTests`), and 480 paired matches for the calls.

| Measure | Before | With ground and cover | With calls, bows and the riders' price |
|---|---|---|---|
| First side wins | 126 of 240 | 114 | 115 |
| Length, the most frequent rounds | 6, 7, 5 | 6, 7, 5 | 6, 7, 5 |
| Ended by the stones | 36 | 28 | 44 |
| Bowmen: won less lost, share of cost | 0.36 | 0.26 | 0.03 |
| Spears | -0.20 | -0.18 | -0.12 |
| Shock infantry | -0.33 | -0.31 | -0.24 |
| Shock cavalry | -0.37 | -0.34 | -0.03 |
| A side with calls against one without | | | 264 of 480, 55.0 percent |

The gates in `BoardPaceTests`: the pace goals, the first side between 43 and 57 percent, every role with 60 or more squads within 0.20 of its price (by the sums of all its squads), and calls that win 55 to 65 percent.

## Work

Codex, Gemini, Kimi and Grok: one run each, read only, in a folder of TAOM files. Gemini then wrote the rules, the AI and the tests of the calls as three diffs (697 s). They applied and compiled at the first try; every line
was read, and one field was added to an event. Two dispatches were refused once for an absolute prompt path. The first packet held a data id with the maintainer's account handle; it was removed, and the logs of the two models
that had started do not contain it.

## The blind review of the built code

Codex read all 129 files without the plans and reported seven defects. Each was confirmed in the code and fixed, with a test where a test can reach.

| Defect | Fix |
|---|---|
| A squad moved at the muster: its soldiers stayed, because `Place` asked whether each stands on his old place | The place changes first (`BoardStageAdapter.Place`); the hand of a watched run moves a squad and logs where its soldiers stand |
| The pointer on another side of the enemy while a queued skirmish attack played threw, and the field view turned itself off | The selection counts again after the queued order, and no hex to strike from is an answer |
| The forecast counted the answer of men who were already dead | The order itself is played 120 times on a copy with dice of its own (`BoardForecast.Rehearse`), 1.9 ms on average, counted when the pointer changes the side |
| A staggered squad could have a step left and no action point, and then nobody could select it | No action point, no step |
| In a match of two computers the panel showed a nerve of 0 after the first blow | Every match begins with whole squads (`BoardShown.Begin`) |
| A squad that broke in a fight was called back to its place while it ran | The ranks open before it runs |
| The run report never looked at lost squads | It does: nobody may stand, but for the seconds of the flight |
