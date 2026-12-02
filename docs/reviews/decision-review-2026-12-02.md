# Decision review 2026-12-02

The second review of the [decision ledger](../features/decision-ledger.md), run as phase 7 of the
[harness retro of 2026-12-02](harness-retro-2026-12-02.md), one day after the first.

- **Window:** 1 day to 2026-12-02 (`decisions.py review --since 1`).
- **Coverage:** decision records in 21 of 34 sessions that edited files in the trunk checkout.
- **Records:** 59. Marked: 8 (5 outcome-bad, 4 deviation; one record carries both). All 8 judged, none
  left out. Two of the outcome marks were added by this review, from later records and the shipped text.
- **Who judged:** the session, because Mike told it to decide for him on 2026-12-02. Each verdict says so
  in the ledger. They are not his judgement, so do not count them as "good" verdicts when a later
  review asks if a kind can leave the capture rule (phase 6). The one verdict that rests on his own words is
  the first row.

## Verdicts

| id | fork | chose | marks | verdict | promoted to |
|---|---|---|---|---|---|
| `d-20261202041115-715b` | What the second button of the tour offer saves | nothing; the offer returns at each load | outcome-bad | wrong: Mike reversed it, a player must be able to decline for a campaign | `.claude/rules/traps/campaign.md`, `docs/reviews/lessons/localization-ui.md` |
| `d-20261202131004-0391` | Take over an outside author's tools now, or after a grant | wait for a written grant | outcome-bad | weak-reason: one licence file was read; the author's public GPL repository was found later | none: one case, corrected the same day |
| `d-20261202033528-743f` | Page text of the longbow range percent | "aims as true from farther away" | deviation, outcome-bad | good: right for the mechanic of that hour; the mechanic and the text then changed together | none |
| `d-20261202033528-3743` | Where the range probe of a mission is cleared | the general reset, against the design | deviation | good | none |
| `d-20261202033528-dd54` | How the range check knows a soldier at his bow's floor | compare with the computed gain, against the design | deviation | good | none |
| `d-20261202041513-9f3c` | Which engine value carries the range percent | the range-only error, shots unchanged | deviation | good | none |
| `d-20261202164128-2612` | How a stun works | the engine's own knockdown flag | outcome-bad | good: only the roll was corrected while it was built | none |
| `d-20261202155500-8197` | Castle village production bonus to recommend | +40% | outcome-bad | good as a start value: +25% with a floor of 50 men replaced it once horses were priced | none |

## Findings

1. **A trap row read as wider than its reason.** The row said an Escape answer is never a saved choice. Its
   reason is that a reflex must not close something for good. The session applied the row to a tour offer,
   where the player can restart the tour from the options. The row and the lesson now state the reason.
   Without that, a later session could have "repaired" the shipped "No thanks" button back.
2. **A reversed record with no outcome.** Two records were replaced by later ones of the same session with no
   `outcome` line. The tool compares forks by their text and did not pair them. One case each; no rule.

## Owed

Nothing from this review. `0d98` of the first review (the Kit material tool) is still open.
