# Fort production: consequences beyond the first effect (#1689, 2026-12-05)

The maintainer asked, of the castle village bonus and the kingdom production traits that shipped in
v2.0.43: how they change the economy, how that reaches every other system, how it moves balance, and
whether we want those changes. This page holds the consequence ledgers, the claims checked against the
code, the measurement and the decision for each part.

The parts under study ([fort-production.md](../features/fort-production.md)):

- The castle village bonus: +25 percent on every good of a village whose castle has at least 50 men and
  no siege (`fort_production.json`).
- Production traits by the owner clan's culture: Gondor food +15, Rohan horses and pack animals +15,
  Isengard iron and wood +40, Mordor food and war goods +15 (it replaced grain +20). Older: Erebor all
  goods +10 (also on Ered Luin), Gundabad grain +15.

## Two consequence ledgers

One packet (`docs/reviews/raw/consequences.prompt.md`, gitignored) went to Gemini 4 Neon and, as a blind
second answer, to Grok 4.7. Both read only this checkout; no engine code left the machine. Their reports
are `docs/reviews/raw/gemini.report.md` and `grok.report.md` (gitignored).

| Part | Gemini | Grok |
|---|---|---|
| Castle bonus +25 | keep | keep |
| Isengard war goods +40 | keep, watch Orthanc's gold | keep, watch Orthanc's gold |
| Mordor food and war goods +15 | keep | keep |
| Gondor food +15 | cut to +10 | keep |
| Rohan horses +15 | cut to +10 | keep |
| Erebor all goods +10 | narrow it, or take it off Ered Luin | keep |
| Gundabad grain +15 | broaden it or remove it | keep |

Both name the same medium risks: the gold of towns that take the goods of many castle villages (Umbar,
Orthanc, Dol Guldur, Rivendell), more market food in a besieged town (a longer town siege), and a town
whose gold falls far enough to stop its workshops. Neither found a high risk that the two campaigns
already measured: no town was at zero gold on day 85 or day 200.

## Claims checked

Each claim a decision rests on, read in this checkout:

- The castle part of a village's output is base x 0.25: the engine sums factors
  (`ExplainedNumber`: result = base + base x sum of factors), and the bonus is one factor
  (`FortProductionService.cs`). CONFIRMED, also by `FortProductionServiceTests` (150, not 154).
- `taom_erebor_production` is on Erebor (`taom_spcultures.xml:227`) and on Ered Luin (`:6863`). CONFIRMED.
- Forts by realm (`fort_values.json`): Gondor 11 towns and 16 castles, Rohan 7 and 7, Isengard 1 and 3,
  Erebor 4 and 9, Ered Luin 3 and 5, Umbar 2 and 8, Dol Guldur 1 and 5. CONFIRMED.
- Horses are 53 percent of Rohan's goods value and 25 percent of Gondor's
  ([garrison-siege-ai-2026-12-02.md](garrison-siege-ai-2026-12-02.md), "Horses carry much of the village
  value"). CONFIRMED as the review's script output.
- The side totals of that review (Free 205,985 and Evil 190,524 denars of goods a day; per fort Evil 3.2
  percent ahead by value) were computed with these traits included. CONFIRMED in the same section.
- Castle food and castle siege length do not read village production: fort food is hearth based
  (`settlement_food_config.json`, `TaomSettlementFoodModel`). CONFIRMED by both ledgers' quotes.
- UNVERIFIED (engine code, not sent out): how a town's price answers more stock, how much of a sale
  becomes the owner's tax, and whether a raid takes more from a village with more goods.

Gemini's case for the cuts is that the traits widen the Free over Evil gap. The side totals above already
include them, and per fort Evil leads by value, so that case rests on fort count, not on the traits. The
Erebor and Gundabad feats are older than #1689.

## The tool

The town gold ledger cannot judge the castle bonus: it keeps one `VillagerDelivery` total per town and
names no village (run `20261204-215637`). `taom.print_village_output` (this change) reads each village's
output from the game's own production model, splits out the castle part, and sums it by owner culture
and by trade town. Its review: a Gemini pre-review (nine findings, all fixed: the off counts now always
sum, one sign on negative values, no NaN in the text, case-blind ids, the top 10 trade towns said, a
`> 0` gate) and the data flow lens (the 7-day ledger window and the share wording here, both fixed).

## The A/B pair (2026-12-05)

Two unattended runs from the same day-80 save, 20 days each, on one build (trunk `90d5130be` plus this
change, deployed once): A with the castle bonus on (`20261204-231445`), B with `fort_production.json`
set to `"enabled": false` (`20261204-231915`; the file was backed up and restored byte-equal). Both
passed 20 of 20 days with a clean unload. The traits stayed on in both. Each run ended with
`taom.print_village_output`, `taom.print_clan_income`, `taom.print_siege_clock`,
`taom.print_caravans town_isengard` and `taom.print_town_ledger` for seven towns (`--after-command`).

**First order, from the production model (exact for the state it reads).** On day 100 of A, 427 of 461
castle villages had the bonus and 34 did not, all of them under siege. The bonus added 60,875 denars a
day at base item value: 10.5 percent of all village output (577,620), or 11.8 percent more than the output
without it. These are the production model's values: they come before the warehouse limit (a village whose
stock is at 1.5 times its warehouse makes nothing more) and leave out the food that hearths make. Median output over base: castle
villages with the bonus x1.31, castle villages without it x1.05 (x1.06 in B), town villages x1.11.

**Second order, one pair (the town numbers carry the noise of two campaigns that part after day 80).**

| Reading, day 100 | A (bonus on) | B (bonus off) |
|---|---|---|
| Towns at zero gold | 0 of 100 | 0 of 100 |
| Paid to villagers in the last 7 days, seven towns together | 149,153 | 130,453 |
| Town where `VillagerDelivery` is the largest drain | none of the seven | Umbar |
| Lowest town gold of the seven | Minas Tirith 21,205 | Orthanc 4 |
| Castle-only clans, median income (ratio to town clans) | 2,120 (0.19) | 1,936.5 (0.19) |
| Castle villages with no trade town | 2 of 461 | 2 of 461 |
| Open sieges at the end | 16 | 12 |

Town by town the villager bill moved both ways (Dol Guldur 13,702 against 6,774, Umbar 36,517 against
38,947). Together the seven towns paid about 14 percent more with the bonus, near its 10.5 percent share of
output. The drain that emptied a town was trade, not villagers: in B, with the bonus off, Orthanc fell
to 4 gold after a trade drain of 183,364 against 29,447 for villagers; in A, Minas Tirith fell to 21,205
after a trade drain of 104,299 against 4,862. That drain is #393.

**Not reached:** no besieged town had an empty food store in either run, so the market food that a
food trait adds to a town siege was not measured; `taom.print_siege_clock` reads it when it happens.
Kingdom strength over a long war is out of reach of 20 days; the 200-day campaigns B4 and B5, which ran
with these traits on, are the evidence there (review page of 2026-12-02).

## Decisions

The maintainer asked whether we want these changes. The recommendation, and what was done:

| Part | Decision | Why | What would change it |
|---|---|---|---|
| Castle bonus +25 | Keep | Is 10.5 percent of all village output (11.8 percent more than without it), exactly 0.25 on a castle village; no town at zero gold with it on; castle-only clans stay at 0.19 of town clans, far below the 1.10 overshoot | A town at zero gold whose largest drain is villagers |
| Isengard war goods +40 | Keep | Both ledgers keep it; Orthanc's gold was emptied by trade with the bonus off, not by its villagers | Orthanc's `VillagerDelivery` above its trade drain in a later ledger |
| Mordor food and war goods +15 | Keep | Both ledgers keep it; Barad-dur paid 13,070 and 13,653 to villagers and gained gold in both runs | Evil more than about 10 percent ahead per fort by goods value |
| Gondor food +15 | Keep | Gemini's cut rests on a Free lead that comes from fort count; the side totals already include the trait; Minas Tirith's villager bill is the smallest of the seven (4,862 in 5 days) | Median market food above 200 in Gondor's town sieges |
| Rohan horses +15 | Keep | Same reason; Edoras gained gold with the bonus on and lost it with it off, so no drain pattern | Horse stocks that do not sell while caravans park, from `taom.print_caravans` |
| Erebor +10, Gundabad grain +15 | Keep, out of scope | Older feats, not part of #1689 | A balance issue of their own |

No value changed. Decision record `d-20261205045656-9dae`.

## Follow-ups

- #393 (town market gold drains): the A/B pair adds evidence that trade, not villagers, empties a town;
  a comment with both runs went to the issue.
- Owed: the market food reading of a besieged town with an empty store (`taom.print_siege_clock`), the
  next time a campaign run reaches one.
