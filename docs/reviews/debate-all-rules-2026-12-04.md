# Debate: all standing rules made general (2026-12-04)

**Question.** Can the rest of TAOM's standing rules (AGENTS.md "Always", "Git and commits" and
"Documentation duty", and the seven unscoped files in `.claude/rules/`) become the smallest set of
general rules, each core at most 400 characters, that works in any repository and any AI client?

**Result.** Yes: 22 rules in five groups, 8,199 core characters, in
[general-agent-rules.md](../reference/general-agent-rules.md) beside Rules A and B, tested on
[189 scenarios](../reference/general-agent-rules-scenarios.md). In each group's last round all four
models accepted every remaining change and wrote `NEW: NONE`.

| Group | Source texts | Rules | Core characters | Scenarios | Rounds |
|---|---|---|---|---|---|
| G1 Shared work | Preserve others' work, Branch first, Leave nothing running, working-discipline.md | 5 | 1,810 | 43 | 7 |
| G2 Truth | Evidence, evidence-over-claims.md, Out of reach, Research first, Untrusted input | 4 | 1,563 | 39 | 8 |
| G3 Deciding | think-before-coding.md, simplicity-criterion.md, Record decisions | 3 | 1,165 | 35 | 8 |
| G4 Quality gates | TDD, Reviews, Architecture, Banned constructs, Blast radius, environment-failures.md | 5 | 1,734 | 31 | 8 |
| G5 Communication and tools | output-style.md, Human prose, Git and commits, Documentation duty, Outside models, model-effort-selection.md | 5 | 1,927 | 41 | 8 |

Out of scope: path-scoped rules and skills, which load only for their own files or work.

## Method

- **Facts per group.** The verbatim source texts, with names and machine paths removed, and six points
  Mike fixed: general wording, the 400 and 120 limits, the agent as subject-matter expert that acts on
  its own recommendations, least resources, no loosened gate, and Rules A and B as given.
- **Two plans.** Plan A was the current text. Plan B came from a fresh architect that saw only the
  facts. Gemini wrote the first 15 or 16 scenarios per group (asked for at least a third as traps); Claude
  checked each and changed two (one made unambiguous, one dropped as one project's mechanics).
- **Round 1.** Gemini, Codex, Kimi and Grok each attacked both plans and had to write a better set,
  with a behaviour map and a scenario table: 20 answers.
- **Rounds 2 to 6 (open).** Each model attacked the current candidate and answered CHANGE (exact old
  and new words and the scenario fixed) or NO CHANGE. One architect per group checked every claim,
  measured every count with Python and wrote the next candidate; Claude spot-checked each candidate
  and its load-bearing claims before the next round.
- **Rounds 7 and 8 (vote).** Mike's rule from the first debate: a change goes in only when all four
  models accept it; Claude decides a split. Proposals went out unsigned.
- 156 model answers in all; no run failed.

## Decisions Claude made as senior

| Group, round | Decision | Why |
|---|---|---|
| G1 after r3 | Put "stronger" back in "consult an authorized stronger advisor once" | The merge took Gemini's "not in the source" as confirmed; the source names its top tier and says "never at the same tier" |
| G3 after r4 | Recommended fixes are assigned "unless reserved or excluded by request" | The merge refused it as narrowing Mike's wish; a read-only request is the requester's limit, and G1 and G4 had settled the same case |
| G4 r7 | Refused "ship on an open risk" and "files you add" (3 to 1 each) | Grok showed the first blocks work that meets its contract and the second takes in credential files; its narrower words passed 4 to 0 in r8 |
| G2 r7 | Refused "while a look shows" (2 to 2) | It made a look a precondition with no doubt; two models proposed "when unsure, look first" on their own, which passed 4 to 0 |
| G1 r7 | Refused a full-disk cut (3 to 1) and an "already in motion" clause (3 to 1) | The cut was claimed "same meaning" and was not; the existing words already passed the scenario |
| G5 r7 | Refused "wait for done or a failure" (2 to 2) and "once fixed, rerun" (3 to 1) | All four showed the first still waited for a word; the second hid who fixes a missing tool. Replacements passed 4 to 0 |
| G3 r7 | Refused "Keep or insistence grants no reserved act" (3 to 1) | Codex quoted the passing words, and it could deny a requester who is the approver |

Each split refused in round 7 was replaced by a wording that all four accepted in round 8, except in
G1 and G3, where no replacement was needed (G3's round-8 vote carried a new fix for S35 instead). Fits made to stay inside 120 words changed no meaning, as each
vote packet stated in advance.

## What the debate changed against Plan A

- A branch goes in a separate copy, and the shared checkout never switches (both plans failed this).
- A process the person asked to keep is the one exception to stopping what you launched.
- "Run it now" gave way to proof read this turn and still valid, with a look first when unsure.
- A search proves absence or completeness only where it can find a match.
- The breaking-change hold applies only to dependents beyond reach, so an agent migrates what it
  controls.
- Rejected work ships only when its requester, told the win and the cost, still insists.
- A missing tool is not bad output and does not climb model tiers.

## Errors caught

- Kimi claimed 397 characters for a round-1 core of 404, and misquoted Plan A ("A failed read is a
  stop sign" has no "or empty").
- A round-2 merge scored G5 S25 as passing; all four models scored it FAIL in round 3.
- Two merges accepted or refused a point on a wrong reading (the two senior decisions above).

## Dead ends

- Several runs were started as detached shell jobs and sent no completion notice; a watcher replaced
  them, then a wrapper that waits for all four.
- G4's round-8 packet lost scenario S31, which existed only in a change list; the runs were stopped by
  process id and the builder now reads scenarios from every change list.
- G5's round-8 packet cited S41 without containing it; stopped and rebuilt the same way.

## Owed

- TAOM's own rules are unchanged. Folding the general text into AGENTS.md and the unscoped rules needs
  room in the always-loaded budget and is a separate change.
- Decision ledger: d-20261204181510-5482 (scope and protocol).
