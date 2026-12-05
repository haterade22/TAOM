# Garrison and siege AI: causes, consequences, recommendation (2026-12-02)

Run with `/outside-team`. Gemini wrote the consequence analysis, Kimi a blind check of the attack or
defend score, Codex a census of every engine and mod line that reads or writes garrison state.
Claude checked each claim used below against the v1.5.7 dump of `TaleWorlds.CampaignSystem`. The raw
reports are in the worktree's `.tmp/outside-team/garrison-siege/` and are not kept.

## Verified causes

| # | Cause | Evidence (v1.5.7 dump unless named) |
|---|---|---|
| C1 | TAOM's besieger multipliers stack on the engine's. A marching army scores its current target 1.3 (engine) x 4 (TAOM commitment) x up to 3 (priority) x 1.25 (theater): up to 19.5x. While besieging, the engine factor is 4: up to 60x. Defending a besieged fort gets 1.6x. Kimi's worked example: the attack beats relief 7.4x while marching and 28x while besieging. | `DefaultTargetScoreCalculatingModel.cs` 350-356; `ArmyTargetingService.cs` 72-73, 207-217 |
| C2 | A lord without an army never forms one to defend: only the Besieger pass sets `WillGatherAnArmy`. | `AiMilitaryBehavior.cs` 538-541 |
| C3 | The besieger counts enemy field parties only within 2 x 3.36 = 6.7 map units of the target, about 2 hours of travel, and only when it is itself near. A 3,500 army a day away is invisible. Kimi said "2 days": wrong, the speed is per hour (`Campaign.cs` 1216; `AiMilitaryBehavior.cs` 381 divides by speed x 24 to get days). | `DefaultTargetScoreCalculatingModel.cs` 246-270 |
| C4 | Lords not in an army cannot join a running siege, and a second army's score to join falls to 0 once the besiegers are 6x the defenders. Idle lords go back to patrol and chase bandits. | `AiMilitaryBehavior.cs` 435; `DefaultTargetScoreCalculatingModel.cs` 362-379 |
| C5 | One army may take 70 percent of a kingdom's war parties, with a 1,000 strength floor. | `DefaultArmyManagementCalculationModel.cs` 165-166, 185 |
| C6 | Garrison caps are vanilla (castle 200, town 400, plus skills and buildings); TAOM's `AiGarrisonScale` default is 1.0. A garrison rarely fills: its wage limit is rewritten daily from the kingdom's ideal garrison strength, not from the cap; growth stops at the wage limit and when `FoodChange <= 0`; above the wage limit up to 20 men desert a day. | `DefaultPartySizeLimitModel.cs` 172-183; `ClanVariablesCampaignBehavior.cs` 465-473; `GarrisonRecruitmentCampaignBehavior.cs` 201-206, 225-228; `DefaultPartyDesertionModel.cs` 57-61 |

## Consequence chains (why no lever moves alone)

| Change | 2nd order | 3rd order | What must move with it |
|---|---|---|---|
| Raise the garrison cap | Nothing fills it: wage limit, food stop and desertion hold the real size (C6) | "Paper" garrisons; players see a big cap and a small garrison | Wage relief, food, a fill rate |
| Raise the fill rate | Wage-capped to zero without wage room; eats food; lords entering withdraw the surplus (`GarrisonTroopsCampaignBehavior.cs` 355, 387) | Castles starve and stop recruiting | Food and wage relief; cap the growth below full |
| Raise garrison and militia | The 2x siege gate (`DefaultTargetScoreCalculatingModel.cs` 233-243) counts them | Medium kingdoms never siege; wars freeze | Smaller, more armies (C5) and the targeting fixes first |
| Make defence win (C1) | Armies leave sieges for every raid | Feints pull every army home; ping-pong | Fortifications only, not villages; keep a real assault |
| Count far armies in the 2x gate (C3) | One standing army vetoes every siege in its realm | Map freezes; `Army.CheckInactivity` disbands idle armies | A score penalty after the gate, never inside it |
| Longer food stocks | Sieges last longer | Relief has time to arrive; attacker food and cohesion matter | Nothing; this is the wanted effect |

## Recommendation, in shipping order

Each phase ships alone and gets an unattended campaign run before the next.

1. **AI brain (no economy change).**
   a. Home-siege rule: while one of an army's own fortifications is under siege and reachable
      (the engine's own 8-day defender cutoff), TAOM's commitment and priority factors drop to 1 and
      the theater factor to at most 1 for that army's Besieger candidates, except a siege it is already assaulting; a Defender
      candidate for a besieged fortification gets 3.0 (2.5 in the first draft) instead of 1.6. Villages keep 1.6. Cost: a
      scan of the sieges on the map, once per thinking army and hour.
   b. Let a lord gather a new army to relieve a besieged fortification (C2).
   c. Relief awareness: after the 2x gate, cut a Besieger score when a larger enemy army stands
      within about 2 town gaps of the target (0.35 at the gate to 0.85 at 2 gaps). Cost: a scan of
      the target realm's armies, a handful per call.
2. **Garrisons that hold.** AI garrison wage relief 35 percent (not free upkeep, so sieges still
   starve them); garrison food divisor 20 to 30, castle base food 10 to 18, food stock limit 300 to
   600 and castle bonus 150 to 200; daily growth +1 castle, +2 town, capped at 60 percent of the
   limit; `AiGarrisonScale` 1.0 to 1.25.
3. **Army size.** A per-army cap of 40 percent of a kingdom's war parties, with the engine's
   70 percent realm-wide cap kept, so a kingdom can attack and defend at once (C5). Changed from
   "45 percent instead of 70" by the first research round: the 70 percent is one cap shared by all of a realm's armies
   (`DefaultArmyManagementCalculationModel.cs:165-166`), so lowering it shrinks every army and still
   lets the first army take it all.
4. **Per-kingdom tuning** from the run data: `FactionAggressionMultipliers` and siege defender
   bonuses for outnumbered realms.

Numbers in 2 to 4 are Gemini's proposals, checked against the gates they touch, not against a run.
As built (part 3 of #1688, [garrison-strength](../features/garrison-strength.md)): the wage relief is 45 percent, not 35, and a
size bonus by the fort's rank (30, 50 and 85 percent) took the place of the `AiGarrisonScale` change.

## Maintainer answers (2026-12-02)

- Defence must outrank attack: recommended and taken forward as 3.0 for a besieged own castle or
  town (villages 1.6), with TAOM's commitment and priority factors at 1 and the theater factor at
  most 1 for that kingdom's armies during the siege (a foreign front keeps its 0.35); the engine's own 1.3 and 4 stay. Worked at equal strength (speed one town
  gap a day): a marching army turns back for a fort up to about 4 gaps away, a besieging one up to
  about 2.
- Relief army creation: "needs to change"; in phase 1.
- Phase 2 numbers: the table above stands as the recommendation, applied to all garrisons
  (player included); confirmed after the phase 1 run.

## Research (2026-12-02)

Four research tracks and one checker; the checker confirmed all 47 load-bearing claims against the
cited lines and re-ran one number per track. What changed the plan:

- **The assault rule ends sieges, not food.** The walls exponent in
  `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical` starts at 0.8 and loses 0.02 an hour
  after hour 96, with no floor (`BesiegerCamp.cs:408-409`). In the siege simulator the AI assaults
  on day 2 to 7 in every case, before town food (day 6 to 8) or castle food (day 22 to 27) runs out.
  No food lever can lengthen a siege until this rule changes.
- **Horses carry much of the village value.** The first value script left horses unpriced. Priced
  (tier 2 and 3 capped at the tier 1 price), horses are 25 percent of Gondor's goods value and 53
  percent of Rohan's (`settlement_values.py --kingdom empire_w --out F.html`, and `--kingdom vlandia`:
  the line "Horses are N% of ... goods value"). Dol Amroth's goods per day move from 0.49 to 1.06 of
  Gondor's median town (`gold_value` in the `fort_values.csv` of `--all --out-dir F`, without and with
  horse value).
- **Livestock is not food.** Cows, sheep and hogs never add to a town's food stores
  (`DefaultItemCategories.cs` BonusToFoodStores). The first script counted them as food.
- **Castle goods never reach the castle.** Villagers sell only in towns, and a fort's food comes
  from village hearth, not production. A castle bonus makes the castle's lord richer and feeds the
  nearest town; it does not lengthen a castle siege.
- **The approved trait set was uneven.** Rhun already has +25 percent on horses, mules, cows and
  sheep from the vanilla Khuzait feat (`DefaultCulturalFeats.cs:126`), so its new trait would stack
  to +50. Rohan's gain was 15 times Mordor's.
- **The engine's geography factor counts allies.** It measures from the realm's centre to the
  nearest fort the realm does not own, allies included, and refreshes only when the realm's own
  forts or clans change (`FactionHelper.cs:469-474`). Rohan sets Gondor's distance.
- **War is the normal state.** From day 44, 72 Hostile pairs are locked at war; 71 percent of Evil
  forts and 53 percent of Free forts have an enemy fort within 2 gaps. Allies never relieve each
  other's forts in the engine (`AiMilitaryBehavior.cs:156`), and nothing stops every army of a realm
  from converging on one besieged fort.
- **The sides are not even** under the proposed production changes. Summed over the `fort_values.csv`
  of `settlement_values.py --all --out-dir F` (79 neutral forts left out), the 106 Free forts make
  205,985 denars of goods a day and the 95 Evil forts 190,524: Free is 8.1 percent higher by value and
  12.7 percent higher weighted (food x2, war goods and horses x1.5, trade x1). Per fort the sides are
  close: Evil 2,006 against Free 1,943 by value (3.2 percent higher), and Free 2,943 against Evil
  2,914 weighted (1.0 percent higher). Free has 11 more forts than Evil.

## Decisions from the research (2026-12-02, standing word: decide from the analysis)

Logged in the decision ledger (`d-20261202163738-*`):

- Town starve-out siege about 42 days; castles about one season and never longer than towns.
  Reason: an 84-day year under permanent war; 63 to 90 day sieges would freeze a front for most of
  a year. Levers: the assault grace and decay count from the day food runs out (starve_clock), a
  town siege ration of 0.25 on prosperity consumption, a town store bonus and besieger foraging
  sized for 42 days.
- Horses priced at the engine price with tier 2 and 3 at the tier 1 price; food means
  BonusToFoodStores goods only.
- Castle village bonus +25 percent (not +40) with a 50-man garrison floor and no siege. With horses
  priced, +40 takes the map's castle to town goods ratio from 0.77 to 1.05. Basis: the median castle's
  goods per day over the median town's across the whole map (180 castles, 100 towns, `gold_value` in
  `fort_values.csv` of `settlement_values.py --all --out-dir F --castle-bonus 0` and `--castle-bonus 0.4`);
  at the decided +25 percent it is 0.95. The bonus, its garrison floor and its switch are read from
  `fort_production.json`.
- Traits: Gondor food +15, Rohan horses +15, Isengard war goods +40, Mordor food and war goods +15
  (replacing Nurn Farmlands), no new Rhun trait.
- The value term gets a heavy strategic term (exposure to the nearest at-war fort, and a gateway
  role in front of crown and key forts), on the maintainer's word; the weight comes from the ladder
  simulator, which dropped the gateway term later (it is not in the weights below). The engine
  geography factor is dropped from TAOM's value term.
- Edoras is Rohan's crown and Helm's Deep is its first key fort (the maintainer corrected the first
  table, which had both as crown, on 2026-12-02). Mordor's crown is Barad-dur.
- One relief per siege; allied relief is tested in the simulator before any build.

## Wave 2: built, and simulated for the next build (2026-12-02)

Built with this page, each behind its own config switch:

- **Home defence** (phase 1 above): [army-targeting.md](../features/army-targeting.md).
- **Siege clock**: [siege-clock.md](../features/siege-clock.md). With the shipped config the median
  town's food lasts 39.6 days and the median castle's about 20 (`siege_days_clock` in `fort_values.csv`
  of `settlement_values.py --all`: full store, base garrison, Waterworks, free garrisons); without it the
  AI assaults near day 6 in every case.
- **Fort production**: [fort-production.md](../features/fort-production.md).

Simulated here and built after it: the target ladder ([target-ladder.md](../features/target-ladder.md),
simulator `tools/sim/siege_ai/ladder_sim.py`). It scores the choices of an AI army in 20 scenarios: 18 taken from the maintainer's rules and the player report, and two
added by the review (s, relief awareness; t, the production exponent). The trunk formula passes 4 of
the 20, home defence passes 8, and the ladder passes 20 with these weights (`CHOSEN`; `ladder_sim.py`
prints them in its second line):

| Term | Weight |
|---|---|
| Attack a winnable town, castle | 4.5, 1.5 (at odds of 1.5 or better) |
| Retake a lost town, castle | 2.5, 2.25 (at odds of 1.2 or better; a fort of the home realm, always) |
| Defend a besieged town, castle | 3.5, 2.5 |
| Crown, key fort | 8.0, 2.5 |
| Production index | power 0.3 |
| Exposure to the nearest fort at war | 2.0, falling to 0 at 3 town gaps |
| A second relief army for one siege | 0.04 |
| Lowest odds for a relief march | 0.5 |
| Overall scale on every siege and relief score | 0.25 |

There is no gateway term: the simulator dropped it. The table below and the counts under it are the results of `python tools/sim/siege_ai/ladder_sim.py`
on 2026-12-02 (smallest ladder margin in brackets). The relief rule of 2026-12-03 changed the limits for a relief and the scenarios h, i and r, so the tool
prints other numbers for them now ("When does a relief march?" below):

| Scenario | Trunk | Home defence | Ladder |
|---|---|---|---|
| a Minas Tirith against a winnable fort | FAIL 13/18 (9 no rival) | PASS 18/18 (9 no rival) | PASS 18/18 (1.69) |
| b Osgiliath against an interior town | PASS 24/24 | PASS 24/24 | PASS 24/24 (2.21) |
| c Cair Andros against a better castle | FAIL 5/6 | FAIL 5/6 | PASS 6/6 (1.17) |
| d crown against key | FAIL 32/52 | FAIL 32/52 | PASS 52/52 (1.40) |
| e attack against defend a standard town | FAIL 108/180 | FAIL 0/180 | PASS 180/180 (1.26) |
| f order of the four rungs | FAIL 39/54 (18 no rival) | FAIL 36/54 (18 no rival) | PASS 54/54 (1.28) |
| o retake a castle against attack a castle | FAIL 3/6 | FAIL 3/6 | PASS 6/6 (1.55) |
| g besieged castle beyond reach | PASS 4/4 | PASS 4/4 | PASS 4/4 (zero expected) |
| h two armies, two sieges | FAIL 324/1053 | FAIL 324/1053 | PASS 1053/1053 (1.77) |
| i Edoras, then Helm's Deep, then the rest | FAIL 24/28 | FAIL 24/28 | PASS 28/28 (1.51) |
| j weak garrison against a key fort | FAIL 63/72 | PASS 72/72 | PASS 72/72 (1.35) |
| k allied relief | FAIL 5/11 (3 no rival) | FAIL 5/11 (3 no rival) | PASS 11/11 (1.25) |
| p one castle left | FAIL 4/6 | PASS 6/6 | PASS 6/6 (2.24) |
| q an army of 10x | FAIL 2/4 | FAIL 3/4 | PASS 4/4 (2.44) |
| r one army alone at a fort | FAIL 4/8 | FAIL 4/8 | PASS 8/8 (zero expected) |
| l stay at a winnable town | PASS 48/48 | PASS 48/48 | PASS 48/48 (6.96) |
| m leave for Minas Tirith | FAIL 0/3 | FAIL 1/3 | PASS 3/3 (2.77) |
| n no turning around in 12 days | PASS 216/216 | PASS 216/216 | PASS 216/216 (zero expected) |
| s relief awareness | FAIL 4/6 | PASS 6/6 | PASS 6/6 (1.67) |
| t richer castle first | FAIL 0/9 | FAIL 0/9 | PASS 9/9 (1.23) |

"No rival" counts the cases where the losing option scores 0 although the scenario does not expect
that, so the comparison there is empty. In scenarios p and g the attack now has the odds of 2.5, which
the engine's formula (2x) allows; with 1.5 the old columns won or lost by a score of 0.

Changed from the research by the runs: crown 8.0 and key 2.5 (were 3.0 and 1.6), because with crown at 1.0
scenarios a, d, i, k, m, p and q fail, and with key at 1.0 scenarios i, j and k (`ladder_sim.py`
run with `--set crown=1`, `--set key=1`, and the neutral-weight test in `test_ladder_sim.py`); 0.04 for
the second relief army (was 0.3), because with 0.3 scenario h fails (720 of 1053 cases) and with 1.0
155 of 1053; and the siege travel term sits in the hourly army order, because the target score also
drives army cohesion. The other neutral weights: exposure 0 fails b and c, production exponent 0 fails
t.

**Overall scale.** Without `overall_scale`, an attack on a castle scored 4.7 times and an attack on a
town 14 times the score of phase 1 against raids and patrols (median over every real fort at war with a
front score above 0, 3,000 men against a 1,200 defence, 1 gap away). With 0.25 a castle attack is
1.17 times at 1 gap and 0.83 times at 3 gaps, and a town attack 3.5 times at 1 gap (2.5 at 3 gaps).
`test_an_attack_on_a_castle_keeps_its_score_against_raids_and_patrols` and the two tests beside it in
`test_ladder_sim.py` hold these figures.

**Party size.** The party-size score is ported but no scenario uses it. With every candidate of an
army scaled by it, nothing fails down to 82 percent party fill. Scenario e fails from 81 percent (168 of
180 cases, 138 at 60 percent) and scenario f from 75 percent (42 of 54, 36 at 60 percent), because an
attack takes the full exponent and a defence half of it (a measurement run in a scratch script, not a
test).

Village types: three villages changed on 2026-12-02 (Tumlonn to wheat, Winelees and Vintnersted to
vineyards), pinned in `tools/settlement_assignments.json`. An earlier proposal counted more swaps; no
tool in the tree computes them now (the swap function was removed), so no count is claimed.

## Runtime cost (2026-12-02)

Judged by the acceptance criteria the maintainer asked for on 2026-12-02 (`perf-method.md`
section 8, being written in another session; the campaign rows offered to it: H1 = per party per
hour or per scored candidate, H2 = per settlement per day, H3 = per event).

| Mechanic | How often it runs | Tier | What it must meet |
|---|---|---|---|
| Phase 1 hourly postfix (defend army) | Each AI party's think: a free lord every 6th hour, an army leader every 3rd, a party that must rethink hourly (`AiPartyThinkBehavior.cs:56-65`); the extra Defender search only for lords who can form an army while a home fort is besieged | H1, gated | Our code allocates nothing, resolves IoC once and exits on field reads. The counter `taom.army-targeting.relief-pass` counts the extra searches; no run has measured it yet |
| Phase 1 post-score signals | Each scored candidate after a positive vanilla score | H1 | Home-siege result cached per party per hour; relief scan bounded by one realm's armies |
| Village production bonus | About 250 to 1,050 calls per campaign hour, at most about 25,000 a day: `VillagerCampaignBehavior` checks each village every hour, returns on 85 percent of the checks (`VillagerCampaignBehavior.cs:63,133,147`), and `Village.GetWarehouseCapacity` calls the model once per item (`Village.cs:253`); 804 villages, 2 to 9 items each | H1 | Constant work per call, no allocation, config read once |
| Strategic term | Each scored candidate with a positive engine score | H1 | One cached read for each enemy realm with forts (`MapReachAdapter`, cleared each day and when a fort changes hands) |
| One relief per siege | Each Defender candidate under hostile siege | H1 | One pass over the realm's armies and one over the camp; no table, because both lists are short |
| Siege assault rule, starvation re-test | Each besieger camp with its preparations complete, about 3 times an hour | H1, few camps | Constant work per call |
| Besieger forage | Each party's food change, read every hour | H1 | Three field reads for a party outside a camp |
| Open sieges | About 2.5 to 4 times as many at once, because a siege lasts longer | H1 | Every row above that counts sieges or camps grows with it; measure the number of open sieges with the tick time |
| Town ration, store bonus | Each town per day, plus UI refresh | H2 | Bounded by one settlement |

The measured check uses the map profiler (setting `EnableMapProfiler`, off by default;
`BattleLoadDiagnosticsSettings.cs:80-82`), which writes a `[MapProfile]` line every 5 seconds with
the campaign tick time. Turning that into ms per campaign hour, plus counters on the H1 paths
above, is owed before these changes ship.

## Measurement (owed: an unattended campaign of 200 to 250 days, 3 seeds a phase)

| Signal | Healthy | Overshoot |
|---|---|---|
| Sieges met by a relief army | 30 to 50 percent | Over 70 percent aborted before the assault |
| Siege starts per warring kingdom per 30 days | 0.5 to 1.5 (was 1.0 to 2.5, before 42-day starve-out sieges) | Under 0.25 (frozen) |
| Forts lost within 5 days of their army leaving | Under 10 percent of losses | Over 25 percent |
| Garrison fill at day 100 | Castles 55 to 75, towns 60 to 80 percent | Over 90 (unbreakable) or under 35 |
| AI clans under 8,000 gold | Under 15 percent | Over 30 percent |
| Kingdoms eliminated by day 200 | 0 to 2 minor | A major one before day 150 |
| Open sieges at once, with the `[MapProfile]` tick time beside it | 2.5 to 4 times the number before the change, and the tick time inside the budget of `perf-method.md` | More than 4 times, or a tick time that grows with them |
| Siege end day and cause (siege clock, `taom.siege-clock.*` counters), per ended siege | Town median about 42 days among sieges that end by assault after food out; castles 26 to 32; in no realm the median castle longer than the median town | Many ends by cohesion near day 21, or most ends by assault before food out |
| Market food of a besieged town when its store reaches 0 (median M items) | M near 0; otherwise lower `townFoodStockBonus` by 2 x M | M of 200 or more (adds 8 or more days) |

How to measure: `python tools/run_scenario.py --kind campaign-new --days N` runs an unattended campaign,
and `python tools/analyze_war_ledger.py` reads its `[WarLedger]` siege and garrison lines: siege starts per
besieger, sieges open at once, the length of the forts taken after their food ran out, and the garrison
fill at each siege start. The other rows need the `[Session]` counters or `taom.print_siege_clock`.

## Measured campaign of 2026-12-02 (100 days, before the garrisons and the storm rule)

Build `e29b29914`, read from its war ledger. 202 sieges ended: 126 by a storm (95 won, 31 lost), 37 by a relief battle (the
defenders won all, median day 3), 4 by a sally and 35 without a battle. 121 of the 126 storms came before day 10; the median siege
lasted 5.2 days at a castle and 7 at a town, and no siege began with a food store under 150. 61 forts changed hands 97 times. 110 of
the 202 sieges were repeated at the same fort within 25 days.

| Besieger | Sieges | Forts taken | Median camp strength |
|---|---|---|---|
| Evil | 98 | 46 | 1,290 |
| Free peoples | 83 | 38 | 1,294 |
| Neutral | 21 | 13 | 1,218 |

| Besieged realm | Sieges | Forts taken |
|---|---|---|
| Isengard | 20 | 5 |
| Rivendell | 10 | 3 |
| Lothlorien | 8 | 1 |
| Blue Craig | 8 | 7 |
| Mirkwood | 3 | 3 |

The camp strength is the engine's, which counts the tier of a troop and not its skills or gear. The ledger held the number of the
defenders and not their strength, so a ratio of the two is not a ratio of strengths; since 2026-12-03 the key `dstr=` has the
defenders' strength.

## Storm debate (2026-12-03)

Question: which rule makes the AI starve a fort out, and not storm it in the first week, without a frozen map? Plan A was a fixed
caution of 1.25 and wall hits at 0.06. Plan B was a caution that falls from 3 to 1 over 21 days (castle) or 42 days (town), and the
same wall hits. Gemini, Codex, Kimi and Grok each had to attack both plans and give a better one, and each plan was scored on the 202
measured sieges with the new garrisons (a scratch script; the numbers are estimates).

| Point | Who wanted it | Decision |
|---|---|---|
| The falling caution, 3 to 1 over 21 and 42 days | Plan B; Grok wanted 3 to 2 over 28 | Taken. It gives 23 to 25 captures of 100 sieges and 1 to 10 percent of the storms before day 10. Grok's values give 17 to 19 captures, which is near a frozen map |
| No storm at all before day N | Codex, Kimi | Not built: the falling caution leaves early storms to armies of 5 times the defenders and more, and a hard floor would stop those too |
| Besieger forage 0.55 to 0.70 | Plan B, Codex, Kimi; Gemini 0.65 | Taken: a siege of weeks must not end by the attacker's hunger |
| AI wall hits 0.06 or 0.10 | 0.06: both plans, Kimi, Grok. 0.10: Gemini, Codex | 0.06 stays |
| The odds at which an AI army starts a siege (1.5, for a lost fort 1.2) | all four: leave them | Not changed |
| Half of the cohesion loss in a siege | Gemini, Codex, Grok; Kimi named the risk | Not now. An AI army pays a quarter of the price of a boost and tries each hour, so most armies can pay; the new `t=army` line of the war ledger measures it |
| Recruits 2 and 4 a day | Plan B, Codex, Kimi; against: Gemini, Grok | 1 and 2 stay until a campaign shows empty garrisons |
| A minimum of walls and food for a fort just captured | Gemini, Kimi | Not now: `walls=` and `food=` at the siege start show whether forts fall twice |
| "Walls that fell stay an open door" | Grok, its main attack | Wrong: the engine repairs 4 percent of the wall points on each day without a siege, and the wall bonus is gone only while every section is at 0 |
| "Both keys at 1 give the engine's rules back" is not true | Kimi | True: the four food levers stay on. The text is corrected |

**Small realms.** The maintainer's rule of the same day: Evil armies are large and weak for their size, so storming is easy for them,
and the realms with few forts must be the hard ones. A realm of at most six forts on day 1 has the culture trait Last Stronghold
([siege-clock.md](../features/siege-clock.md) section 8). Scored on the 51 measured sieges of those realms:

| Plan | Captures of 100 sieges | Castle storm, median day | Town storm, median day |
|---|---|---|---|
| Engine's rules | 59 | 4 | 6 |
| Plan B, no trait | 25 | 16 | 28 |
| Walls +25 percent, half the people's food | 17 | 19 | 35 |
| **Walls +50 percent, half the people's food (built)** | **14** | **21** | **38** |
| Walls +50 percent, a quarter of the people's food | 11 | 20 | 38 |

## When does a relief march? (2026-12-03)

**The fault.** An AI relief party attacks the camp only when the strength beside the camp, with every party that has the same order, is
above 1.2 times the whole camp. The garrison is not in that sum, and the 1.2 is fixed in engine code. Our ladder did not know it:

- Every fort got a relief from half of the camp on. An army of 0.5 to 1.2 goes, stands beside the camp, and the fort can fall while it looks on.
- One army of 1.0 "covered" the fort and sent all others away. So one army of 1.1 could be worse than two of 0.7.

**The model.** A scratch simulation moves every army of every realm over the real map with the real scores of `ladder_sim.py`: they
march, besiege, relieve, wait, fight and rest. The script is not in the repository. With the rules of the measured campaign it gives, in 100 days, 231 starts (measured 202),
155 storms (126), 56 reliefs (45), 47 of them won by the fort (37), 23 camps that left (35) and 118 captures (97). It is an estimate. It takes no
gathering of armies, no village raids and no player into account, and it makes too few towns fall.

**Debate.** Plan A: all armies on their way together cover a fort from 1.25 times the camp. Plan B: no relief unless the army, the armies
on their way and the free armies in reach have 1.25 times the camp, except for a crown and the last fort. Codex, Gemini, Kimi and Grok
each attacked both plans and offered a better one. All four said that plan A leaves the useless wait, and that a free army in plan B is no promise.

Each row is the mean of 40 to 80 simulated campaigns. The plans ran over 100 days first, and the best ones again over 200 days.

| Rule, 200 days | Captures | Reliefs, won by the fort | Army-days beside a camp with no battle | Storms with a relief over half of the camp beside it |
|---|---|---|---|---|
| Before (0.5 for all, one army of 1.0 covers) | 41 | 71, 61 | 300 | 10.4 |
| Plan A's cover alone | 40 | 71, 61 | 304 | 10.0 |
| Grok: own strength over 0.85, or help within two town gaps makes 1.25 | 52 | 66, 58 | 114 | 5.6 |
| Normal castle 1.0, cover as before | 61 | 67, 57 | 116 | 3.3 |
| **Normal castle 1.0, cover 1.25 by all armies together (built)** | **58** | **66, 58** | **98** | **2.1** |
| The same, and a wait ends after 4 days | 59 | 66, 58 | 67 | 1.5 |
| Normal castle 0.85 / 1.2, cover as before | 53 / 74 | 69, 59 / 55, 49 | 139 / 81 | 4.5 / 1.8 |

| Rule, 100 days | Captures | Reliefs, won by the fort | Army-days beside a camp with no battle |
|---|---|---|---|
| Before | 17 | 33, 29 | 154 |
| Plan B | 23 | 29, 26 | 22 |
| Gemini: 0.65, cover 1.25 with lone lords, a wait ends after 4 days | 18 | 33, 29 | 62 |
| Kimi: 0.5, cover 1.20 with lone lords, cap 1.25, a wait ends after 3 days | 18 | 34, 29 | 82 |
| Codex: 0.5, cover only by armies that arrived, a wait ends after 3 days | 16 | 33, 29 | 79 |
| 1.0 for every fort, cover 1.25 | 24 | 28, 25 | 18 |

**Decision.** A normal castle (no key fort, no crown, not the last fort of the realm) gets a relief only when the army and the armies on their way
have the strength of the camp. A town, a key castle, a crown and the last fort keep the limit of one half. All armies on their way together cover a fort from 1.25
times the camp. This is the maintainer's order in numbers: "defend a town in any condition", "defend a castle when it is possible".
It needs no saved state and no path search.

**After the review.** The engine's 1.2 is measured in another unit than our 1.25: it counts the camp's cavalry higher (`DefaultMilitaryPowerModel`), by up to about 8 percent
over the lords' party templates (a count of the review). And an army that marches can fall under the limit and turn back. Both went into the model (camps up to 8 percent stronger for the engine, every strength
drifts by 1.5 percent a day), 30 campaigns of 200 days each:

| Rule | Captures | Reliefs, won by the fort | Army-days beside a camp with no battle | Relief armies that turn back |
|---|---|---|---|---|
| Before | 41.5 | 71.6, 61.8 | 328 | 24.0 |
| **Built** | **54.3** | **66.6, 58.3** | **99** | **18.2** |
| Cover 1.30 | 55.7 | 64.3, 56.5 | 107 | 18.3 |
| Cover 1.40 | 54.7 | 64.8, 56.6 | 113 | 16.2 |
| Cover 1.30, and an army with the order keeps it from 0.85 on | 56.6 | 65.1, 57.5 | 116 | 15.0 |

No change is better than the built rule, so it stays.

A third point of the review: the cover counts armies that are still far away, so an army beside the fort can leave for two that come later. With the rules of before this happens
3.3 times in 200 days on the whole map, with the built rule 1.9 times, and with "only armies that are not farther from the fort count" not at all (60 campaigns). That rule changes no
other number (56 captures against 54, 112 waiting days against 106), so it is not built.

| Point | Who wanted it | Decision |
|---|---|---|
| A wait ends after 3 or 4 days | Codex, Gemini, Kimi | Not built: it needs a state per army and siege for 30 fewer army-days of 5,000. The limit for castles takes away 200 |
| Free armies count | Plan B, Grok (within two gaps) | Not built: it asks for a path search for each army, and the simple limit gives more captures (58 against 52) and as many reliefs |
| `DefenderOddsCap` 1.25 | Plan A, Kimi | Refused: it draws armies from attacks and changes nothing in the model |
| Lone lords count for the cover | Gemini, Kimi, Codex | Refused: no better numbers, and lords come and go |
| A home siege that the army may not relieve does not take its attack bonuses | Gemini | Refused: 57.0 captures against 58.1, no effect |
| Two armies of equal strength go to one siege and not to one each | all four named it as the price | Accepted: together they win, apart they wait. Scenarios h and i say so now |

**What proves it wrong.** In the war ledger of a campaign: captures outside 20 to 40 in 100 days, or more than one storm in ten with a relief of 1.0 to 1.2 times the camp beside it (the key `rel` of the storm line, which comes in a change of its own).

**Undo.** `CastleReliefMinOdds` 0.5 and `CoverOdds` 1 in the `Ladder` object of `army_targeting.json`. (The cover then still counts the armies together, not one alone.)

## The run of the tester build (2026-12-03, 100 days)

Build `d0d0b9d2d`: garrisons, storm rule, walls and Last Stronghold, without the relief limit of the section above. New campaign, Gondor, nobody plays.

| | Campaign of 2026-12-02 (old rules) | Tester build |
|---|---|---|
| Sieges started (towns) | 212 (29) | 108 (9) |
| Storms, before day 10 | 126, 121 | 38, 16 |
| Forts taken (towns) | 97 (11) | 30 (3) |
| Median siege day of a taken castle | 5.2 | 13.1 |
| Sieges ended by a relief battle | 37 of 202 | 38 of 97 |
| Camps that left without a battle | 35 | 21 |
| Homeland forts of the twelve small realms, taken of besieged | 11 of 24 (days 4 to 7) | 5 of 20 (days 12 to 23) |
| Garrison men on day 100 | 106,120 | 154,480 |

150 armies ended: 91 lost their leader, 59 had no goal any more, none while it was in a siege, none by hunger or cohesion. The goal (20 to 35 captures, 3 or more towns) is met, so the build stays as it is.

**The 38 storms by cause.** 26 had a camp of 1.5 to 3.9 times its strength at the start: a second or third army of the realm had joined. All 26 were at castles, and 11 of the 16 storms before day 10 are among
them. In 4 the garrison had gone out to a relief battle and was lost there (two of the three taken towns). 8 came from one army alone.

## Who may join a siege, and from which day a castle is stormed (2026-12-03)

**The fault.** The engine asks for odds only at the start of a siege. After that, an army of the same realm may choose the fort until the camp has 5 to 6 times the men inside. Two or three armies then meet at one
weak castle, the storm rule sees 6 to 8 times the defenders, and the castle falls in the first week. Our ladder multiplied that score and had no rule of its own.

**Debate.** Plan A: a castle siege that has 1.5 times the men inside takes no second army. Plan B: the storm caution at a castle falls over 28 days and not over 21. Gemini, Codex, Kimi and Grok each attacked both
plans and gave a better one. Each wrote that 1.5 is too low to finish a siege, and that B only moves a huge camp by a day or two.

**The model.** The scratch model of the section above, with armies that join, set to the tester build: 112 sieges started (the run: 108), 43 storms (38), 22 before day 10 (16), 32 captures (30), 2.2 of them towns
(3). The relief limit, which the run did not have, frees armies for attacks, so the model expects more early storms on trunk than the run had.

| Rule, 100 days, 32 campaigns | Captures (towns) | Storms before day 10 | Homeland forts of the small realms | Median castle storm, day |
|---|---|---|---|---|
| Before | 44.5 (1.3) | 35 | 7.9 | 8 |
| Plan A, limit 1.5 | 29.2 (2.0) | 13 | 3.6 | 13 |
| Plan A, limit 2.0 | 31.4 (1.8) | 16 | 4.0 | 12 |
| Plan B | 36 (1.2) | 20 | 6.0 | 11 |
| Gemini: walls and armies on their way count, a full siege keeps 4 percent of its score | 42.6 (1.5) | 27 | 7.8 | 10 |
| Codex: no storm before day 10 (castle) and 30 (town) | 36.6 (0.8) | 0 | 8.4 | 10 |
| Kimi: the storm rule counts at most 4 times the men inside, town caution 35 days, `AttackTown` 6 | 28.6 (2.1) | 0.8 | 5.4 | 15 |
| Grok: camp and newcomer together under 4 times, no castle storm before day 10 | 25.8 (1.7) | 0.2 | 4.2 | 14 |
| **Limit 2.0, no castle storm before day 10 (built)** | **24.4 (1.9)** | **0.3** | **3.6** | **14** |

One hundred days are not enough to choose. A fort that changed its owner has few men, and after day 100 such forts are stormed again and again:

| Rule, 200 days, 24 campaigns | Captures (towns) | In the second hundred days | Storms before day 10 | Homeland forts of the small realms |
|---|---|---|---|---|
| Limit 2.0 alone | 73.8 (3.4) | 42 | 47 | 9.2 |
| Limit 3.0 alone | 79.9 (3.6) | 43 | 48 | 13.2 |
| No castle storm before day 10, alone | 79.9 (3.6) | 43 | 1 | 16.4 |
| Limit 2.0, the storm rule counts at most 6 times the men inside | 53.5 (3.3) | 29 | 7 | 7.2 |
| Grok's plan | 56.6 (2.9) | 30 | 0.7 | 8.5 |
| **Limit 2.0, no castle storm before day 10 (built)** | **54.8 (3.9)** | **30** | **1.0** | **7.5** |
| The same with day 7 / 12 / 14 | 58 (2.8) / 50 (2.0) / 47 (3.2) | 31 / 28 / 23 | 27 / 0.4 / 0.9 | 9.0 / 7.9 / 6.3 |
| The same, and no town storm before day 10 / 14 / 21 | 54 (3.1) / 54 (2.9) / 51 (2.9) | 30 / 29 / 28 | 0 | 7.4 / 7.5 / 7.1 |
| The same, and a weak siege of a town is allowed | 52.2 (5.5) | 28 | 1.2 | 8.9 |

One campaign differs from the next by about 9 captures, so differences of 3 in these means say little.

**Decision.** Both rules together: `CastleJoinOdds` 2.0 in the ladder and `stormEarliestDayCastle` 10 in the siege clock. The limit is the cause's own cure and holds the small realms; the day is the maintainer's rule "not
in the first week". Neither alone is enough over 200 days. The day needs one comparison and no sum, where Kimi's cap needs the strength of both sides and the exponent of the engine's formula for the same result.

| Point | Who wanted it | Decision |
|---|---|---|
| 1.5 is too low | all four | Taken: 2.0. An army that started with the full odds has about 2 to 3 times the men inside, so it is alone there unless it loses men |
| No castle storm before day 10 | Codex, Grok | Taken, for a castle that still has food. The storm debate had refused a fixed day, because it also stops a camp of 5 times the defenders. The run shows that such a camp is mostly two armies at a castle of about 200 men |
| A fixed day for towns, 10 to 30 | Codex | Refused: it brings nothing for the early storms and perhaps costs towns (3.1 against 3.9 in 200 days, which is about the noise of the model; with 30 days 0.8 against 1.3 in 100). A town storm in the first week happens when the garrison was lost in the field, and then the town should fall |
| Camp and newcomer counted together, limit 4 | Grok | Refused: the same captures, fewer towns (2.9 against 3.9) and more homeland forts lost |
| Armies on their way count | Gemini, also my first plan | Refused: 70.5 captures against 73.8, no clear effect, and one more pass over the realm's armies |
| A full siege keeps a small score (4 percent) | Gemini | Refused: an army that has no other target still joins, 42.6 captures |
| The storm rule counts a camp as at most 4 to 6 times the men inside | Kimi | Refused: the same result as the fixed day at a higher price (two sums and the exponent at each storm check) |
| `AttackTown` 6 and a town caution of 35 days | Kimi | Refused: they change little in the model (2.1 towns against 1.8 with the limit on the count alone) |
| The player | Codex, Kimi, Grok | The limit leaves out a siege that a player or a player's clan leads, so the armies of his realm still come to him. The day binds each camp whose leader the AI moves, a party of his clan and a lord who took over his siege too |

**The traps that they named**, and what watches them: one small realm that dies while the means look good (Codex: the war ledger names each fort); a fort that changes hands again and again (Gemini: the sieges of one fort
within 25 days); an empty fort after the garrison was lost in a relief battle (Grok: `rel=` and `dstr=` of the storm line).

**What proves it wrong.** In the next campaign of 200 days: a storm at a castle that has food before day 10, under 40 or over 70 captures, fewer than 6 towns, or a fort under siege by its stronger neighbour that nobody
finishes (camps that leave without a battle over 70).

**Undo.** `CastleJoinOdds` 6 in the `Ladder` object of `army_targeting.json` and `stormEarliestDayCastle` 0 in `siege_clock.json`; restart the game.

## Campaign B1: 200 days without the castle rules (2026-12-03)

Build `d18f57577`: the tester build plus the relief rule of "When does a relief march?" and the key `rel`, without the two rules of the section above. New campaign, Gondor, nobody plays. Read with `tools/analyze_war_ledger.py`.

| | Tester build, 100 days | B1, 200 days |
|---|---|---|
| Sieges started (towns) | 108 (9) | 265 (27) |
| Forts taken (towns) | 30 (3) | 100 (6) |
| Storms, before day 10 | 38, 16 | 116, 58 |
| Early storms at a castle with food and men inside | 13 | 48 |
| Castle storms whose camp grew above 1.5 times its start | 26 of 35 | 77 of 110 |
| Median siege day of a taken castle | 13.1 | 12.4 |
| Homeland forts of the small realms, taken of besieged | 5 of 20 | 9 of 15 |
| Armies ended, of them with no goal left | 150, 59 | 363, 189 |

In its first 100 days B1 took 51 forts (2 towns) with 56 storms, 22 of them before day 10. The model of the section above expected 44.5 captures and 35 early storms for this build. In the second hundred days the early storms rose to 36: a fort that changed hands has few men, and two or three armies storm it again. 49 of the 58 early storms had a second or third army in the camp, and 48 were at castles that still had food and men inside. These are the storms that the two castle rules stop. Campaign B2 runs on the trunk that has them.

- **Relief:** 1 of 116 storms had a relief of 1.0 to 1.2 times the camp beside it. The defenders won 67 of 82 relief battles.
- **Small realms:** 9 of 15 besieged homeland forts fell, each after 12 to 24 days. That share is higher than on the rest of the map (91 of 250), so the trait buys time but not the outcome while several armies can join one camp. B2 shows whether the join limit closes that gap.
- **Towns:** 27 sieges, 6 taken. Three fell after the camp won a relief battle, two after 27 and 37 days, one on day 22 to a camp that other armies had joined.
- **Armies:** 189 of 363 armies ended because they had no goal left. The join limit sends more armies away from a castle, so B2 watches that number.

## Campaign B2: 200 days with the castle rules (2026-12-04)

Build `7b85a38ee`, which contains the two rules of "Who may join a siege" (`6de907bf1`). New campaign, Gondor, nobody plays, 200 days in 19 minutes. Read with `tools/analyze_war_ledger.py`.

| | B1, 200 days | B2, 200 days |
|---|---|---|
| Sieges started (towns) | 265 (27) | 317 (16) |
| Forts taken (towns), first 100 days | 51 (2) | 33 (2) |
| Forts taken (towns), 200 days | 100 (6) | 85 (6) |
| Storms, before day 10 | 116, 58 | 109, 32 |
| Early storms at a castle with food and men inside | 48 | 0 |
| Castle storms whose camp grew above 1.5 times its start | 77 of 110 | 24 of 104 |
| Median siege day of a taken castle | 12.4 | 14.8 |
| Sieges ended by a relief battle | 67 | 101 |
| Camps that left without a battle, of them while a home fort was besieged | 60, 51 | 88, 78 |
| Homeland forts of the small realms, taken of besieged | 9 of 15 | 12 of 37 |
| Armies ended, of them with no goal left | 363, 189 | 377, 183 |

**The two rules hold.** No AI camp stormed a castle that still had food before day 10, and castle camps no longer grow: the median camp at a storm is 1.03 times the camp at the start. All 32 early storms were at castles whose food was gone; 27 of them came in the second 100 days, at castles that had changed hands with an empty store (a quarter of the castle sieges started with under 140 food). In the first 100 days the AI took 33 forts with 5 early storms, inside the goal of 20 to 35. The turned-away armies did not end more often for lack of a goal (183 against 189).

**What did not go as the model said.** Over 200 days the AI took 85 forts (the model: 40 to 70). The castle rules free armies, so more sieges start (317 against 265) and more of them end by a relief battle (101) or because the camp went home (88; 78 of those left while a fort of their own realm was besieged, so mostly the home defence). The small realms were besieged 37 times and lost 12 homeland forts: a smaller share than before (32 percent against 60; the rest of the map 26 percent), but more forts. Town sieges fell to 16, 8 per 100 days, with 2 towns taken in the first 100 days: both under the trigger of the next section, so the weak town siege comes now.

**Open:** the small realms' share is still above the rest of the map; 36 of the camps that left went home only for a younger siege of a normal castle (the case of `OlderCampStays`, which the first run did not support); castles that change hands start the next siege with an empty store.

## Too few town sieges? (2026-12-03, built 2026-12-04)

Before the run a model without joined armies said that the AI would start 2 town sieges in 100 days. Four outside models debated two cures (`TownAttackOdds` 1.0; `ArmyShareOfWarParties` 0.5). The run then had 9 town
sieges and 3 taken towns: the column of the packet was wrong, because that model had no armies that join a siege and moved
fewer armies than the game has. The debate's best answer is ready as a design and not built: a town may be besieged from 1.0 times
the engine's estimate on, with a rung of 2.25 under every defence, and not at a homeland fort of a small realm. It gives about 1.6 more towns in 200 days. It comes when a campaign shows fewer than 3 towns or fewer than 10 town sieges in 100 days.

**Built (2026-12-04), after campaign B2.** B1 took 2 towns in its first 100 days and 6 in 200; B2, with the castle rules, took 2 in its first 100 days and 6 in 200, with 16 town sieges. Gemini rebuilt the rung on the trunk of the castle rules. Codex, Kimi and Grok reviewed it blind, and their main finding held: once a camp stands, the engine asks no odds (`DefaultTargetScoreCalculatingModel`, the gate sits inside `if (targetSettlement.SiegeEvent == null)`), so a weak camp and every army of its realm scored it as a normal town attack, above the defence of a castle. The repair:

- A standing siege of the own realm at a town is classed by its own odds: the camp, and an army that would join it, against the normal odds times the defence estimate (the strength inside times 1 + 0.33 times the wall level). Below them the camp keeps the weak rung, or rung 1 at a Last Stronghold.
- A standing weak camp holds its siege by `WeakCampFactor` (0.65) in place of the engine's factor of 4. New scenarios: it leaves for an own castle besieged in reach and for an own town besieged (y), but not for another weak town or a castle attack (z). All 26 scenarios pass from 0.55 to 0.75.
- The deep review found that this hold first sat in the target score, which the engine also reads as `CurrentObjectiveValue` to decide when an army buys cohesion: a camp that must wait 35 to 50 days for hunger would have bought less. The hold now sits in the `Patch22` postfix beside the travel term, which only the hourly choice reads; the score keeps the hold of a normal standing camp.
- The class of a standing camp uses the strength inside times the walls. The engine's own estimate adds a realm term (about 7 percent of it for the camp's own siege) and takes off the lords' roll and boldness (up to 0.3 times the defenders), so near the normal odds the class can differ from the entry probe. The next campaign shows whether that matters.
- Castles, and towns with the rule off, keep the old way. Gemini's first repair also classed castles; a castle camp that started at 2.5 times the men inside (walls of level 2) and shrank under it would have dropped from factor 4 to 0.65, and the join limit stops castle camps at 2.0 times. That part was removed before any test pinned it.
- The weak rung goes only to the entry that the weak probe made; an aggression attempt keeps rung 1 when the rule is off or when the multiplier alone made the entry.
- The Last Stronghold test caches one culture adapter per culture, so it allocates nothing on a hit.

**Refused:** the normal question first (the engine computes the navigation distance, the defenders and the realm term before its odds gate, and most town candidates fail it, so the weak question first costs one call where the other order costs two); classing an aggressive realm's retake at 1.0 to 1.2 as weak (the retake rule takes the larger of the multiplier and 1.2 and keeps its rung, before and after this change).

**Undo:** `StarveTownOdds` 1.5 in the `Ladder` object of `army_targeting.json`; restart the game.

**Dead ends of that debate:** larger armies (more captures of castles, not of towns), armies that gather to a fixed strength, a town caution of 32 or 35 days, `AttackTown` 6, a rung of 3.4 or 1.5 for the weak siege.

**A camp that does not go home for a younger siege** (`OlderCampStays`) was built on a branch and dropped: the run had 21 camps that left, and only 8 of them went to a younger siege of a normal castle.

## Campaign B3: 200 days with the weak town siege (2026-12-04)

Build `aed2271e0`, which contains the weak town siege (`8c5a2636d`). New campaign, Gondor, nobody plays, 200 days in 18 minutes. Both columns come from one script (`brows.py` in the session scratch, the same counts as `tools/analyze_war_ledger.py` where both have them), so the B2 column differs a little from the table above.

| | B2 | B3 |
|---|---|---|
| Sieges started (towns) | 317 (16) | 407 (131) |
| Forts taken (towns), first 100 days | 35 (2) | 16 (2) |
| Forts taken (towns), 200 days | 85 (6) | 52 (5) |
| Median siege day of a taken castle | 14.8 | 13.9 |
| Early storms at a castle with food and men inside | 0 | 0 |
| Sieges ended by a relief battle | 107 | 124 |
| Camps that left without a battle, of them while a home fort was besieged | 88, 76 | 196, 177 |
| Of those, left under half a day after the start | 7 | 96 |
| Homeland forts of the small realms, taken of besieged (the rest of the map) | 12 of 37 (73 of 280) | 7 of 39 (45 of 368) |

**The fault.** 74 of the 131 town sieges ended under half a day after their start with no battle, and 72 of those while the besieger had a fort of its own under siege. One Gundabad camp started and lifted the siege of an Arthedain town 23 times, every few game hours, only while one of Gundabad's castles was besieged (days 65 to 77 and 83 to 99); between those windows it held the town for 6.2 days. The castle sieges that ended that way rose from 7 to 22.

**The cause.** A standing weak camp held its siege by `WeakCampFactor` 0.65, so its score to stay was 0.33 to 0.50 of the score with which the same siege starts (the simulator, a town camp at 1.0 to 1.49 times the defence estimate). The start score is high because the entry probe asks the engine at 2 times the army's strength, where the power term `min(2, strength / estimate)` reaches its cap, and the engine adds 1.3 for the party's own target. Any option between the two scores makes the camp leave; then the town scores at its start value again, and the camp comes back. Scenario y passed because it judged only the first choice: 7 of its 12 cases leave and then lose to a restart.

**The fix** (`fix/weak-camp-hold`): `WeakCampFactor` 2.0. A standing weak camp now holds at least the score that started it: the stay is 1.03 to 1.53 times the best start in the simulator. The review found that the MCM scale of evil aggression (0.5 to 3.0) lifts Mordor's and Isengard's factor above 2.05, where 2.0 no longer covers a rung-1 camp, so the hold is now the larger of `WeakCampFactor` and the value that keeps the stay at the start for the realm's own factor. A test pins the rule on the defaults (`WeakCampHoldTerm_DefaultConfig_StandingWeakCampHoldsTheScoreThatStartedIt`). With it, the weak camp of scenario y stays for an own castle 1 to 2 gaps away and leaves for an own town 1 gap away. Whether a weak siege must give way to a siege of an own fort in reach went to the debate of the next section.

## A weak town siege beside a siege of an own fort (debate, 2026-12-04)

**The question.** With the hold at 2.0, a standing weak camp stays at its town while an own castle 1 to 2 gaps away is besieged and the army could relieve it (scenario y fails 14 of 24). Must a weak town siege give way, and how, without a flip? In B3, 79 of the 131 town sieges started while the besieger had an own fort under siege somewhere, and a realm had one on most days: Rohan 90 percent of the 200 days, Gondor 76, Mordor 31, Dol Guldur 0.

**The plans.** Plan 1 (mine) and plan 2 (a fresh architect that never saw plan 1) were one idea: under a home siege in reach (8.02 travel days), a weak town siege may not start or be joined. They differed on the standing camp (score 0, or a hold of 0.65), so they became plan A. Plan B, the strongest different lever: the same, but only when the army can relieve the fort (its relief score is above 0). Gemini, Codex, Kimi and Grok each attacked both and gave a plan of their own.

Single choices in the simulator, one Gondor army of 3,000 in a weak camp at a median Mordor town at 1.2 times its defence estimate, an own median castle or town besieged 1, 2 or 4 gaps away by a camp of 2.5, 1.33, 1.0, 0.8 or 0.5 times the army (30 cases). "Standing": the camp's choice, and whether a restart from the camp then beats it (a flip). "Fresh": an army 1 gap from the town with no target.

| Plan | Standing camp | Flips | Fresh army | Scenarios that fail |
|---|---|---|---|---|
| Change nothing (hold 2.0) | stays 27, relief 3 | 0 | weak siege 17, relief 13 | y, 14 of 24 |
| A: no weak start or join under any home siege in reach, hold 0.65 | stays 16, relief 14 | 0 | idle 9, relief 21 | none |
| A with the standing camp at 0 | idle 9, relief 21 | 0 | idle 9, relief 21 | none |
| B: as A, only when the army can relieve | stays 16, relief 14 | 0 | weak siege 9, relief 21 | none |
| Codex: weak score capped at 0.9 times the best uncovered relief | stays 9, relief 21 | 0 | weak siege 9, relief 21 | (not in the scenario code) |
| **Gemini: weak town score times 0.35 within 2.5 days of an own besieged fort, rising to 1.0 at 5 days (built)** | **stays 16, relief 14** | **0** | **weak siege 16, relief 14** | **none** |

"Idle": no option above 0, the 9 cases where no relief is possible. Kimi's and Grok's plans add per-party memory; the scenario code holds neither, and Grok's own count says it fails y 8 of 24.

**Decision.** Gemini's damper, for towns only. The same factor multiplies the stay and a restart from the camp, so it cannot flip; it idles no army; it needs one more loop over the open sieges per party and think, which the existing cache already pays. A siege that a player or a player's clan leads keeps the engine's rule for an army that would join it (Gemini and Grok named the harm; the castle join rule has the same exception). `HomeSiegeWeakScale` 1.0 turns it off.

| Point | Who | Decision |
|---|---|---|
| A blacks out weak sieges of realms under pressure (Rohan 90 percent, Gondor 76) and idles armies that cannot relieve | Codex, Kimi, Gemini, Grok | Taken: A refused |
| A covered relief still scores above 0 (`CoveredReliefMultiplier` 0.04), so B fires on sieges that others cover | Codex, Gemini, Grok | Confirmed (`TargetLadderService.cs:158`); B refused |
| B swings with other armies' orders: `ReliefOnTheWay` counts only armies with the order to defend that fort | Kimi, Gemini, Grok | Confirmed (`SiegeSituation.cs:151`) |
| A zero score is also the army's objective value for cohesion | Gemini, Grok | Confirmed (`target-ladder.md:51`); the damper never makes a score 0 |
| A relief that passes the 0.5 or 1.0 march odds may only wait beside the fort: the battle starts above 1.2 times the camp | Kimi, Grok | Confirmed (`target-ladder.md:45`); the damper does not depend on it |
| A standing camp classed weak can restart as a normal siege, because the class leaves out the engine's boldness and food terms | Gemini | Confirmed in the code (`TargetScorer.cs:180`, `SiegeSituation.DefenceEstimate`); the B3 flips were all at 0.93 to 1.51 times the strength inside, far from that band. The quick-lift line of the report watches it |
| Cap at 0.9 times the best uncovered relief | Codex | Refused for now: right in the table, but it needs per-think state over the engine's score list (`PartyThinkParams.SetBehaviorScore`) and a coverage test per relief |
| Raise the relief and remember the town that a party left; a latch per party | Kimi, Grok | Refused: per-party memory with a session-reset duty, for no better row |
| Armies disband after 48 idle hours | Gemini, Grok | Wrong: the cited line (`target-ladder.md:55`) says no such thing |

**The trap they named.** A town siege waits 35 to 50 days for hunger, and a realm under pressure has a home siege on most days, so any yield rule can keep weak camps from ever reaching hunger (Gemini, Grok). The damper reaches full strength only within 2.5 travel days; B4 shows whether weak camps still take towns.

**What proves it wrong** (campaign B4, 200 days): more than 5 town sieges lifted under half a day with no battle, fewer than 6 towns taken, forts taken outside 40 to 70, or camps that leave without a battle at 70 or more.

**Undo.** `HomeSiegeWeakScale` 1.0 for the damper, `WeakCampFactor` 0.65 for the hold (which brings the flips back), in the `Ladder` object of `army_targeting.json`; restart the game.

## Campaign B4: 200 days with the hold fix and the damper (2026-12-04)

Build `52ebcba7e`. New campaign, Gondor, nobody plays, 200 days in 19 minutes. Same script as the B3 table (`brows.py`), plus `tools/analyze_war_ledger.py` for the quick lifts.

| | B2 | B3 | B4 |
|---|---|---|---|
| Sieges started (towns) | 317 (16) | 407 (131) | 299 (51) |
| Town sieges lifted under half a day with no battle | 0 of 15 | 74 of 130 | 0 of 49 |
| Castle sieges lifted that way, restarted within a day | 7, 6 | 22, 21 | 8, 4 |
| Town sieges started while the besieger had an own fort under siege | 4 | 79 | 4 |
| Forts taken (towns), first 100 days | 35 (2) | 16 (2) | 32 (3) |
| Forts taken (towns), 200 days | 85 (6) | 52 (5) | 61 (6) |
| Median siege day of a taken castle | 14.8 | 13.9 | 15.4 |
| Early storms at a castle with food and men inside | 0 | 0 | 0 |
| Sieges ended by a relief battle | 107 | 124 | 111 |
| Camps that left without a battle, of them while a home fort was besieged | 88, 76 | 196, 177 | 95, 84 |
| Homeland forts of the small realms, taken of besieged (the rest of the map) | 12 of 37 (73 of 280) | 7 of 39 (45 of 368) | 9 of 30 (52 of 269) |
| Armies ended with no goal left | 183 | 164 | 148 |

**The fix holds.** No town siege flipped, and the castle flips are back at the level before the weak siege. Weak town sieges no longer start beside a siege of an own fort (4 of 51, against 79 of 131). The AI took 61 forts in 200 days, inside the goal of 40 to 70, and 6 towns, the goal's floor.

**What the run does not show.** The weak siege starts town sieges (51 against 16 before it), but it takes no more towns than before (6 in each run): a town siege lasts a median of 5.6 days. Of the 49 that ended, 27 ended in a relief battle that the town's side won, 12 were lifted with no battle and 4 after a sally the town won. The 6 towns taken fell after 2.9 to 29.5 days (median 22.5), 5 of them by a storm that began at a median siege day of 17.3, with 4.8 times the strength inside. No town was taken after its food ran out.

**Still open.**

- Camps that left without a battle: 95, above the goal of 70 (B2 had 88 before the weak siege; 84 of the 95 left while a fort of their own realm was besieged, which is the home defence).
- Towns fall by storm after about 3 weeks, not after 1 to 3 months by hunger (decision `1bb2` expected 42 days).
- The small realms lose a larger share of their besieged homeland forts than the rest (30 against 19 percent; decision `de2e` expected the reverse). They are besieged less often than in B2.

## Decisions after B4 (2026-12-04)

The maintainer's wishes (towns that hold 1 to 3 months, small realms that are hard to take) are a preferred end state, not fixed rules. For each open point the question was whether it is possible, and whether it should be built. The answer for all three: no value change (decision `d-20261204160552-59b6`). The scripts are in the session scratchpad: `towns_b4.py`, `should.py`, `town_storms.py`, `score_b4.py`.

**Town sieges of 1 to 3 months: possible, not built.** No AI camp stood at a town longer than 29.5 days in B4. Of the 49 town sieges that ended, 27 ended in a relief battle (18 of them within 7 days), 12 with no battle and 4 after a sally. At the rate their stores fell, the median town store would have lasted about 96 days (23 sieges with a measurable fall). The 5 storms that took a town came on siege days 14.7 to 23.8, with 4.05 to 8.74 times the strength inside and 1,057 to 1,435 food in store, after the camp had grown a median of 2.42 times. A rule against the storm of a fed town would ask a camp to stand about twice as long as any did, through the relief battles. The AI would then take almost no towns, and the player, whose sieges keep the old rules, would be the only one who takes them. If a longer town siege is wanted later, simulate a join limit at towns first (`CastleJoinOdds` is the one at castles). Decision `1bb2` (towns about 42 days): corrected; the 42 days are now the simulator's target for a siege that no relief breaks.

**Small realms hard to take: met; the measure was wrong.** The share of besieged forts that fell is biased: weak camps avoid these realms and their homeland towns get no weak siege, so most sieges they get are strong ones. Per fort they lose about as many as the rest, or fewer:

| Run | Small realms' homeland forts lost to the first owner at least once | Other forts | Homeland forts held on day 200 |
|---|---|---|---|
| B1 | 9 of 58 (16 percent) | 37 of 222 (17 percent) | 49 of 58 |
| B2 | 9 of 58 (16 percent) | 32 of 222 (14 percent) | 51 of 58 |
| B3 | 5 of 58 (9 percent) | 25 of 222 (11 percent) | 55 of 58 |
| B4 | 7 of 58 (12 percent) | 34 of 222 (15 percent) | 52 of 58 |

In B4 they had 0.52 sieges per fort against 1.21 elsewhere, and their storms came on a median siege day of 14.9 against 11.9. The losses fall on Blue Craig (to Ered Luin and Lindon) and Rivendell (to Gundabad and the Misty Mountain orcs). Decision `de2e` (the trait Last Stronghold): held. The claim "Last Stronghold" in `tools/ingame_checks/1688.toml` now counts per fort.

**Camps that leave with no battle: the goal is dropped.** The goal of under 70 was not the maintainer's; this review set it from B2. 84 of the 95 camps left while a fort of their own realm was under siege, which is the rule that defence comes before attack. In 42 of those 84 a home fort fell anyway; the ledger does not show whether the army came too late or went elsewhere. The fault that was fixed stays watched: town sieges lifted under half a day with no battle (0 of 49 in B4).

**No more 200-day campaigns for these points.** The runs differ too much to measure a small change: the small realms' share of besieged forts that fell went from 18 percent in B3 to 30 in B4.

**The claims B4 answers** (`tools/ingame_checks/1688.toml`, read from the war ledger):

| Claim | B4 | Verdict |
|---|---|---|
| A second army at a castle | 11 of 66 castle storms came after the camp grew over 1.5 times (26 of 35 before the rule) | PASS |
| Weak town siege | 51 town sieges in 200 days; 3 towns taken in the first 100 days; no siege of a small realm's homeland town; how weak camps end: 0 by hunger, 5 by storm, 27 in a relief battle, 12 with no battle, but the army end lines carry no fort, so the camps that broke up are not counted | UNVERIFIED (last part) |
| War ledger order | 0 lines out of order; after 45 of 45 captures the next siege at that fort names the new owner, after 180 of 180 lifted sieges the old one | PASS |
| Siege length | Towns: no town siege reached its food's end (the new text). Castles: the 37 taken after their food ran out fell after a median of 15.5 days, not 26 to 32; they began the siege with a median of 348 food (all castle sieges 518, none empty) and starved a median of 5.6 days before the fall | FAIL (castles) |
| Storm caution and walls | Storms before day 10: 0 at towns, 17 at starving castles, 0 at fed or empty castles. Walls at 0.00: 3 castles, which began with damaged walls or held out to day 38.5, and Edoras (level 2), full on the first day and broken by siege day 19.7 | FAIL (Edoras) |
| Last Stronghold (per fort) | 12 against 15 percent lost; storms at median day 14.9 against 11.9 | PASS |
| No frozen map | 61 captures; fief changes in 18 of the 21 ten-day buckets of the report | PASS |
| After a sally, a relief still comes | All 22 sieges with a sally ended the same day (21 sallies won by the fort) | NOT REACHED |

The other claims need a person in the game, a console command, a co-op session or the tick time with a part on and off.

**Castles, decided the same day** (decision `d-20261204161700-c992`): the castle part of "Siege length" now asks for a median of 14 days or more, not 26 to 32. The castles begin a siege with part of their store, so they starve before the simulator's full store would; castles that fall before towns match the order town above castle. **Edoras:** no change unless another AI camp breaks standing walls of level 2 or 3 before day 30; then the ledger needs a wall line between the start and the storm to find the cause.

## Campaign B5: the decision tested (2026-12-04)

Run 0 of PERF's slot 9: build `146599b5e` (it holds `print_clan_income` and `print_garrison`), new Gondor campaign, nobody plays, 201 days, saves on days 50, 57, 65, 80 and 200 (`taom.save_probe`). Folder `E:/Temp/scenario-runs/20261204-132223`. Another session's tests shared the CPU from about day 7 to 90; that changes the wall-clock time, not the campaign.

| | B4 | B5 |
|---|---|---|
| Forts taken in 200 days (goal 40 to 70); first 100 days | 61; 32 | 52; 33 |
| Town sieges lifted under half a day with no battle | 0 of 49 | 0 of 50 |
| Town sieges ended by relief, no battle, sally, capture | 27, 12, 4, 6 | 24, 14, 6, 6 |
| Longest town siege | 29.5 days | 38.9 days |
| Castles taken after their food ran out, median (n) | 15.5 (37) | 18.1 (32) |
| Small realms' homeland forts lost at least once, the rest | 12 against 15 percent | 12 against 14 percent |
| Small realms' homeland forts held on day 200 | 52 of 58 | 51 of 58 |
| Camps that left with no battle, of them during a home siege | 95, 84 | 82, 79 |
| First capital lost; kingdoms destroyed | day 143; none | day 171; none |

Decision `d-20261204160552-59b6` expected 40 to 70 captures and no town quick lift: both hold. The 38.9-day siege was Dunland at Grimslade (Rohan): the camp waited while the store fell from 1,300 to 420 and stormed on siege day 34.0 with 3.62 times the defence. One fed town fell to a storm before day 10 (Mordor at Aldburg, Rohan, day 7.9, 9.08 times); a town has no earliest storm day by design.

**Walls, the second case.** Vorgavuld (level 2), full when Erebor's camp of 2,749 arrived, had walls 0.00 at the storm on siege day 16.8, after the camp grew to 5,557. With Edoras in B4 (19.7 days) that is two level-2 towns broken in about half the simulator's 31 days. Not the cause: more than four ranged engines (`SiegeEvent.MaximumAttackerRangedSiegeEngineCount` is 4), other damage values (only the base game's `siegeengines.xml` loads), or the ledger's wall value (the mean of all sections, as the simulator's both sections). The likely cause is the engineer's perks, which the simulator leaves out: reload +25 percent (Architectural Commissions), accuracy +10 percent (Foreman), fire engines +20 percent damage (Stonecutters or Siege Engineer), 1.65 times together and more with Masterwork. Which perks these two camps had is not in the log. No wall line is added to the ledger: it would show only which camp had which perk, and the perks are the game's own rule. The claim "no AI camp breaks standing walls of level 2 or 3 before about day 30" in `1688.toml` does not hold for a camp with a skilled engineer; changing it waits for the maintainer.

**Claims B5 answers** (same method as B4): second army at a castle PASS (9 of 55 above 1.5 times); weak town siege PASS (52 town sieges, 3 towns in the first 100 days, no siege of a small realm's homeland town; how weak camps end UNVERIFIED); ledger order PASS (0 out of order; 35 of 35 captures and 173 of 173 lifts consistent); siege length PASS (castles 18.1 days; town storms at 3.62 to 9.08 times); storm caution and walls FAIL (Vorgavuld, above); Last Stronghold PASS (12 against 14 percent; storms on median day 18.9 against 12.4); no frozen map PASS (52 captures; fief changes in 16 of 21 ten-day buckets); after a sally NOT REACHED (all 20 sieges with a sally ended that day).

## Day 200 of B5: clan income and garrison lines (2026-12-04)

PERF's slot 9b loaded the day-200 save of B5 (build `146599b5e`) for one day and ran `taom.print_clan_income` and `taom.print_garrison` (the ten default forts and eight that changed hands). Folder `E:/Temp/scenario-runs/20261204-135944`, output in its `commands.txt`.

**Clan income (#1689): FAIL.** `[ClanIncome] day=200 town_clans=91 town_median=14239 castle_clans=102 castle_median=3005.5 ratio=0.21 nofief_clans=57 nofief_median=0 towns_zero_gold=0/100 castle_villages_no_trade=3/461 town_fief_median=12898 castle_fief_median=2441.5 fief_ratio=0.19 unreadable_clans=0`. The claim asks 0.50 to 0.90. The fief income alone gives the same 0.19, so the realm's support and the tribute do not cause it. The band does not follow from the design: the +25 percent castle village bonus was sized on village goods, where the median castle reaches 0.95 of the median town ("Decisions from the research", the castle village bonus line), and a town's lord also takes the town's tax and tariffs, which a castle has no match for. The other two signals pass: no town at zero gold, and 0.7 percent of castle villages with no trade bound (limit 5). What to do about the band waits for the maintainer.

**Garrison lines.** The rank lines show where they should: Crown of the realm, Key fortress and Fortress garrison. The order holds in Gondor: crown 1,426, key 1,180, a standard town 1,039, a standard castle 558. Every wage shows "Garrison quarters", and Rivendell's crown town, at 57 percent of its limit, shows "Local levy" +2. The culture lines match the feats to the cent: Mordor food -0.25 x men / 30 (Barad Dur -7.71 with 925 men), Rivendell food +0.2 x men / 30 (+5.37 with 806), no food culture line at Blue Craig, Mirkwood size -15 percent (-114.84 of 765.6). Edoras, held by Mordor on day 200, shows Mordor's food line and `fort_culture=mordor`. Two lines merge feats, as the review of the command said: Gondor's size line is 17.5 percent (Strong Walls 15 and the party size feat 2.5) and Umbar's wage line is 23 percent (Paid Guards 15 and another 8), so the claims that name 15 percent for them cannot pass as written. Ready Muster was not reached: the one Mordor castle in the list was above 60 percent of its limit.

## Three checks decided (2026-12-04)

The maintainer accepted the three recommendations that followed B5 and its day-200 save. Each changes a check in `tools/ingame_checks/1688.toml`; no game value changes.

| Check | Was | Now | Why | Decision |
|---|---|---|---|---|
| Walls | no AI break of level 2 or 3 walls before about day 30 | before about day 14 | the camp engineer's perks make the bombardment about 1.65 times as fast as the simulator's; B4 and B5 broke level 2 walls on days 19.7 and 16.8 | `d-20261204212209-a839` |
| Garrison traits | Gondor's size line and Umbar's wage line at 15 percent | 17.5 and 23 percent | the tooltip shows all feats of one culture as one line: Standing Armies 2.5 joins Strong Walls, Corsair Greed 8 joins Paid Guards | `d-20261204212209-8617` |
| #1689 income | castle-only clans at 50 to 90 percent of town clans | no town at zero gold, at most 5 percent of castle villages with no trade bound, the ratio at most 1.10; below that the ratio is information | the bonus was sized on village goods (0.95 of a town), and no village bonus can match a town's tax and tariffs; the order is town above castle | `d-20261204212210-f910` |

On the day-200 output already recorded, the trait check and the income check pass as written now. The testers are asked whether castles feel weak.

**Tick cost, first runs.** PERF's slot 11 loaded the day-80 save of B5 for 20 days three times on trunk `4b8e83daf`: all on (A), the ladder, garrison strength and the siege clock's starve clock, storm caution and wall hits off (B), and all on again (A2). The campaign tick took 59,558, 53,132 and 55,852 ms. The two A runs differ by 6.4 percent, and B had half the open sieges (a mean of 6.0 a 5 s window against 12.6 and 12.4). A fit over the 60 windows gives about 19 ms of campaign tick a window for each open siege; with that term, B and A2 differ by -13 +- 55 ms a window. One run a side cannot settle a cost (`docs/ai-includes/perf-method.md` section 3), so a series of five runs a side was asked for (decision `d-20261204211021-52ca`). The TAOM column of the profiler counts listeners and views only, so it cannot show these three parts: they run in patches and models inside the engine's campaign tick.

**Tick cost, ten runs (2026-12-05).** PERF's slot 13 ran the same day-80 save for 20 days ten times on trunk `3b904e038` (the code of `cb2b5ae1b`), A and B alternated, five a side, each with 20 of 20 days and one `[MapProfileSummary]` line. Per 5 s window the campaign tick took a median of 2,597 ms with all on (A) and 2,559 ms with the three parts off (B): B is 1.5 percent faster, inside the 13.9 percent spread of the A runs. With the open sieges taken out (A had 13.2 a window, B 6.1), B is 0.8 percent slower. A fit over the 200 windows gives B -2 +- 116 ms a window. The fifth A run had about half the frames of the others and another process used the CPU just after it; without that pair B is 3.3 percent slower than A, inside a spread of 6.1 percent. So the ladder, garrison strength and the siege clock together have no cost this method can see, which is the A/B half of `perf-method.md` section 8 (no gap past spread). It does not prove the green band: the per-call budget of each part is still unmeasured, and a gap of a few percent would hide in this spread. No split by part follows, because no gap passed the spread (decision `d-20261204211021-52ca`, held). Script: the scorer `slot13_fit.py` (per-run table, window fit with run-clustered errors, medians against the A spread); runs `E:/Temp/scenario-runs/20261204-173430` to `20261204-185846`.

## Open

- How the engine picks the winning behaviour (`AiPartyThinkBehavior.cs`): the highest score wins and
  the first one added wins a tie (`:78-91`); a gather of an army needs a score above 0.2, because its
  threshold is 0.1 doubled (`:98-99`), but only when a party to engage is near: without one the engine sets the compared score to 1 (`:94-97`); a DefendSettlement gather skips the second random roll
  (`:138`).
- Siege engine build costs for any siege-tempo change: not read.
