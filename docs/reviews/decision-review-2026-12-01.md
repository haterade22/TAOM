# Decision review 2026-12-01

The first review of the [decision ledger](../features/decision-ledger.md), run with
`/decision-review`.

- **Window:** 7 days to 2026-12-01 (`decisions.py review --since 7`).
- **Coverage:** decision records in 11 of 23 sessions that edited files in the trunk checkout.
- **Records:** 215. Marked: 49 (29 outcome-bad, 13 weak-basis, 11 deviation; a record can carry
  two marks). Judged: 14 here, plus 2 from the build session of 2026-11-29.
- **Left out:** 35 marked records. Most were Kit art method corrections in one session; card
  `0658` stands for them. The tool cannot cut its short list, so the page showed all 49 and the
  maintainer judged the 14 named in the chat.

## Verdicts

| id | fork | chose | marks | verdict | promoted to |
|---|---|---|---|---|---|
| `d-20261129235807-8205` | Hold a staged Kit set until a detail pass is done | hold it for one final import | outcome-bad | wrong: go on, update the piece later as its own task | `.claude/rules/think-before-coding.md` |
| `d-20261130003859-6c03` | Go on without a one-action Kit import, or ask for it | go on, import later | outcome-bad, deviation | wrong: asking for a one-action step costs little | `.claude/rules/think-before-coding.md` |
| `d-20261130000111-376b` | Build a shelter mode for archers inside a spear square | build it now | outcome-bad | make-rule: state a fact only after the research | `AGENTS.md` "Research first" |
| `d-20261130011923-23e9` | A PR body names work its head lacks | merge the head, ask for a new PR | outcome-bad | make-rule: stop a stale fetch from recurring | `.claude/skills/review-outside-pr/SKILL.md` batch step 4 |
| `d-20261201141459-4f24` | Copy kingdom tiers to split troop functions | copy the parent's tier | outcome-bad | good: the maintainer wanted that part by hand | none |
| `d-20261129235304-8a32` | Start of the minimum war length | derive it, no save key | outcome-bad | weak-reason: saving is critical to the game | `docs/reviews/lessons/state-lifecycle-save.md`, `.claude/rules/traps/campaign.md` |
| `d-20261130203602-89e1` | Findings in a contributor's native PR | send them back to the author | outcome-bad | wrong: fix them ourselves | `.claude/skills/review-outside-pr/SKILL.md` batch step 4 |
| `d-20261129235934-a4c0` | Overnight PR batch: helper agents or main session only | up to four agents | outcome-bad | make-rule: use all outside models as tools, Gemini first | owed: decision on the provider list |
| `d-20261130155326-8790` | Check 60 library sources | four web agents, spot-check 8 rows | outcome-bad | make-rule | `.claude/rules/evidence-over-claims.md` A.4 |
| `d-20261129230041-b6c9` | "Read every diff line" over 18,611 lines | red-flag scan, own read of high-risk code | deviation | make-rule: the step must be one a session can meet | `.claude/skills/review-outside-pr/SKILL.md` batch step 4 |
| `d-20261130210110-ad14` | Rock moves over the lead's own 0.01 mm limit | accept them by name | deviation | make-rule | `.claude/rules/evidence-over-claims.md` B |
| `d-20261130003948-1b07` | One sliver refused by the package check | a class exception until a later stage | deviation | make-rule: no gate loosens without human approval | `.claude/rules/evidence-over-claims.md` B |
| `d-20261130010215-0d98` | Kit materials written by a tool | write them by tool, on the maintainer's order | deviation | make-rule: tools must keep up with format changes | owed: the tool is outside the repo |
| `d-20261130013212-0658` | Method of the great gable rebuild, round 2 | swept ribbons from an outside model's advice | outcome-bad | make-rule | owed: the correction is not yet stated |
| `d-20261129032738-ba85` | `AGENTS.md` capture row wording | full wording | outcome-bad | wrong (2026-11-29) | none |
| `d-20261129032738-ad00` | Ledger scope | every decision | none | weak-reason (2026-11-29) | none |

## Findings

1. **Holding work for a small step.** Two sessions stopped or skipped a one-action step from the
   maintainer in opposite ways. The rule now: go on, and ask for that step at the same time, or
   make the piece its own task.
2. **A guess stated as a fact.** A design rested on "the square is hollow in the engine", which a
   review found false. "Research first" now asks for the quoted line before a design rests on it.
3. **Gates loosened by the agent.** Two records accepted their own failures by name. No gate,
   limit or tolerance changes without the maintainer's approval for that case.
4. **Outside PRs.** A stale fetch led to a wrong report; design-level findings went back to the
   author; a step demanded a read no session can hold. Batch step 4 of `/review-outside-pr` now
   covers all three.
5. **Spot checks.** An 8-row check found 3 rows to correct, and the rest stayed unchecked. A spot
   check that finds one error now leaves the batch unchecked.

## Owed

- `a4c0`: the outside-model rule changes the paid dispatch policy in `AGENTS.md` and
  `.ai/policy.md`; the provider list waits for the maintainer.
- `0d98`: the Kit material tool lives in the kit workspace, outside git; its owner session gets
  the requirement.
- `0658`: the fix for the art method rounds is not yet stated.
- The always-loaded rules are at 15,990 of 16,000 bytes, and `AGENTS.md` near its 8,192 byte
  limit. The next standing rule needs a cut in the same change.
