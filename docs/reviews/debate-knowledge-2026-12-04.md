# Debate: knowledge and documentation upkeep made general (2026-12-04)

**Question.** Can TAOM's knowledge process (what each session writes down, how it corrects stale or
wrong documentation, how lessons change later work, and how the record stays small enough to read)
become at most 5 general rules of at most 400 core characters each, plus one session procedure of at
most 8 steps and 150 words, that leave the documentation correct, current and complete enough that
anyone can pick up any feature or project later?

**Result.** Yes: four rules, 1,424 core characters, and a procedure of 7 steps and 150 words, as group
G6 Knowledge in [general-agent-rules.md](../reference/general-agent-rules.md), tested on
[35 scenarios](../reference/general-agent-rules-scenarios.md). In the last round all four models
accepted both remaining changes; Gemini, Codex and Grok wrote `NEW: NONE`, and Kimi's one new proposal
was refused as a repeat of a settled point (below).

| Rule | Core characters | Detail words |
|---|---|---|
| G6.1 One home per fact | 399 | 120 |
| G6.2 A record anyone can pick up | 278 | 120 |
| G6.3 Leave every fact true | 398 | 120 |
| G6.4 A lesson must fire | 349 | 118 |

Source texts (Plan A): CLAUDE.md "Where new knowledge goes", AGENTS.md "Documentation duty", the
orientation's lessons line, working-discipline.md (write the record after each result; edit scope),
the completion workflow's feature-doc and close-out steps, the lessons index, the technique store's
folder rules, the harness-retro and decision-review phases, Mike's words of 2026-11-24 on updating
docs throughout a run, the feature doc template's headings, and where unfinished work is tracked.

## Method

- **Facts.** The verbatim source texts, with names and machine paths removed, measured facts (the
  lessons archive at 2,314 entries and 3.2 MB; 541 of 2,008 commits in 30 days touched a lessons
  file; the always-loaded budget nearly full), and nine fixed wishes: the five of the earlier debates,
  Mike's three of 2026-12-04 (update every necessary and recommended doc and correct stale ones;
  lessons must change later behaviour; a record anyone can pick up with who, what, when, where, why
  and how), and the adopted rules G1.4, G1.5 and G5.4 standing unless a scenario forces a change.
- **Two plans.** Plan A was the current text. Plan B came from a fresh architect that saw only the
  facts. Gemini wrote the first 20 scenarios; Claude edited two (S9, S10) to make their correct action
  unambiguous.
- **Round 1.** Gemini, Codex, Kimi and Grok each attacked both plans and wrote a better set, with a
  behaviour map and a scenario table.
- **Rounds 2 to 6 (open).** Each model attacked the current candidate and answered CHANGE or NO
  CHANGE. One architect per round checked every claim against the packet, measured every count with
  Python and wrote the next candidate; Claude checked the quotes each review relied on before the next
  round went out.
- **Rounds 7 and 8 (vote).** A change went in only when all four models accepted it; Claude decided
  each split.
- 32 model answers in all, plus Gemini's scenario run; no run failed.

| Round | Kind | Verdicts | Result | Scenarios |
|---|---|---|---|---|
| 1 | Open | 4 sets of rules | Merged set, four rules, 1,415 core characters, 8 steps | 20 to 23 |
| 2 | Open | 4 CHANGE | 13 changes | 26 |
| 3 | Open | 4 CHANGE | 8 changes | 27 |
| 4 | Open | 4 CHANGE | 4 changes; steps 3 and 4 merged (7 steps) | 28 |
| 5 | Open | 4 CHANGE | 4 changes (step 3 and three details), no core change | 31 |
| 6 | Open | 4 CHANGE | 16 proposals checked, 5 changes put to the vote | 35 |
| 7 | Vote | C2, C3 4 to 0 | C4 applied 3 to 1; C1, C5 refused | 35 |
| 8 | Vote | C1, C2 4 to 0 | Both applied; 3 of 4 `NEW: NONE` | 35 |

## Decisions Claude made as senior

| Round | Decision | Why |
|---|---|---|
| 7 | Refused C1 (3 to 1), "Sweep rules and lessons too, with other names, units, number forms" | Grok showed the units clause can bind only to rules and lessons; its own wording, reworked, passed 4 to 0 in round 8 |
| 7 | Applied C4 (3 to 1), one qualifier for every kind of result | Codex rejected it as not needed for S25 and named no harm; the change is shorter and removes a second reading |
| 7 | Refused C5 (3 to 1), "Read any record ... Fill each gap from evidence" | Grok showed "any record" reads as every record in the repository, and S35 still needs a gap marked unknown or undecided; Grok's and Gemini's fix, merged, passed 4 to 0 in round 8 |
| 8 | Refused Kimi's N1 ("judge a stronger trigger by cost") and ended the debate | S7 passes as written: the procedure makes a stronger trigger a follow-up, and G1.5 judges each follow-up "by its gain against the complexity and resources it adds". It was the sixth round (2 to 6, and 8) to raise the point with no new failing scenario |

The last decision leaves one dependency: a repository that adopts G6 without G1.5 loses the cost check
on follow-ups. The adoption steps in the rules doc now name it.

## What the debate changed against Plan A

- The sweep for facts a change made false covers docs, rules and lessons, and the same fact in other
  names, units or number forms; a hit is fixed only when it states the false fact (S21, S32, S33).
- A stale or wrong doc a session finds is checked at its source and fixed if wrong; "unverified" is
  only for a claim nobody could check (S2, S3). Plan A had no rule for a wrong doc found in passing.
- A record starts at the first result and is updated after each one, with the docs that result makes
  false (S28), so a run cut off at any moment leaves no false doc behind. It names who asked and
  decided (a role or public handle), where the work lives, what is open, the dead ends and the next
  step, and marks a gap with no source unknown or undecided (S35).
- Lessons are searched by the work's terms before work, not read by listing headings; one entry per
  confirmed root cause; duplicates merge under one title with the stronger prevention; an entry is
  retired with its reason and never by age; names never change. Plan A kept the lessons append-only.
- An entry names the check or code that enforces it, or says it only advises and what would make it
  act (S29).
- No hand-kept totals; a shared list is one file per item or a view printed on demand, committed only
  if it ships (S13, S27). A public repository alone reserves no doc edit (S18).

## Errors caught

- Kimi claimed 395 characters for a round-1 core of 402.
- Grok proposed "user-facing" as the reserved class (undefined in the packet) and wrote an undecided
  next step as "unknown" where S35 wants "undecided".
- Gemini scored S20 as FAIL in five rounds (2 to 6); each time the text passed on the settled lessons
  search.
- Codex's round-1 claim that S12 forces a change to G5.4 was wrong: S12 needs no record at all.

## Dead ends

- The Bash tool halves `\\`, which broke two inline scripts that wrote `\n` into Python sources (the
  vote-tool adaptation and the doc builder). Both were redone through files written with the Write and
  Edit tools.
- A packet rebuild and its dispatch went out in one message, where they can run at the same time. The
  file times showed every model started after the rebuild; a rebuild now always finishes first.

## Owed

- TAOM's own texts are unchanged. Folding G6 into them (the always-loaded files with no net added
  bytes, the feature doc template, a lessons search, the session procedure, and an amendment to
  ADR-011's append-only line) is #1759.
- Decision ledger: d-20261205002824-029b (scope), d-20261205032705-961d (round 7 splits),
  d-20261205033800-0f33 (end of the debate), d-20261205022925-3377 (the census for #1759).
