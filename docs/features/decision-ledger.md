# Decision Ledger

## Overview

A session records each decision when it makes it: the fork, the options, the choice, the reason,
the evidence, a confidence and a prediction. A review step sorts the records and marks a short
list. The maintainer judges that list, and each verdict that is not "good" becomes a gate, a rule
line, a skill line, a lesson or a technique entry. The goal is better decisions by the agent over
time. Nothing in the game changes.

## Why This Exists

- **Before:** the reason for a choice was said once in chat ("Patching X. Assuming a Postfix.") and
  then lost. The [harness retro](../ai-includes/harness-retro.md) counts denies, corrections and
  retries, and its record may not quote a transcript, so it cannot show why a session chose what
  it chose. The lessons files and the [technique library](knowledge-library.md) hold rules, and a
  rule was written only after someone noticed a bad result.
- **With the ledger:** two sessions that answer the same fork differently show up side by side,
  a guess that was never checked shows up as a guess, and a choice every session makes the same
  way shows up as a rule nobody has written yet.
- **A limit to keep in mind:** a reason the agent writes is a report, and a report can be wrong.
  So a record also holds what a reviewer can check: the options, the evidence and a prediction
  (`--expect`). The review compares the prediction with what happened.

Phase 1 improves decisions through what the agent reads (rules, skills, techniques) and the gates
that check it. Records stay complete and structured so that other uses of the data stay possible.

## The rule

AGENTS.md "Record decisions". A decision is a point where a second workable option existed: a
design, a scope cut, an assumption the work rests on, a tool or approach, a step against a rule or
a plan. Capture starts wide on purpose (the maintainer, 2026-11-28): every such point gets a
record, and the review data decides which kinds are worth keeping ("Narrowing" below).

```
python tools/decisions.py log --what "Hook the wage: Harmony patch or model override?" \
  --options "Harmony postfix | model override" --chose "model override" \
  --why "The wage has a GameModel; a patch would run beside two other mods' patches" \
  --evidence "docs/reference/gamemodel-registry.md, PartyWageModel row" \
  --confidence likely --expect "Wage tests pass with no new Harmony patch in the registry" \
  --kind design --issue 1654
```

- `--options` holds two or more options, separated by `|`. `--chose` is one of them.
- `--evidence` names what you read or ran. `none` is allowed and is marked for review.
- `--confidence` is `certain`, `likely` or `guessing`, with the meanings of the reply tags.
- `--kind` is `design`, `scope`, `tool`, `assumption`, `deviation` or `other`.
- A subagent adds `--agent <its name>`. A client with no Claude session adds `--session <name>`.
- The tool prints `recorded <id>`. When the result of that choice returns (a test run, a review
  finding, the maintainer's correction, a revert), record it:
  `python tools/decisions.py outcome <id> --result held|reversed|corrected --ref "<commit, issue or words>"`.

A refused field exits 2 and names the field. Each text field holds at most 1,000 characters.

## Architecture

### Store

One JSON-lines file per session in `<git common dir>/taom-decisions/`, the folder pattern of
[work claims](work-claims.md). Every worktree of the checkout shares it, git never tracks it, and
one file per session means parallel sessions never write the same file. Lines are appended and
never edited. An outcome or a verdict is a later line that carries the record's id, in the file of
the session that wrote it.

A decision line: `v`, `type`, `id`, `ts`, `session`, `agent`, `worktree`, `branch`, `head`,
`claim` (the work-claim keys the session holds), `kind`, `what`, `options`, `chose`, `why`,
`evidence`, `confidence`, `expect`, `issue`, `undo`.

The folder is on the desktop only and has no backup. A line that is not a JSON object with a type
and an id is counted and reported as unreadable, never skipped in silence.

### Marks

`review` marks records, strongest first:

| Mark | Meaning |
|---|---|
| `outcome-bad` | An outcome line says `reversed` or `corrected` |
| `inconsistent` | Another record answers the same fork with another choice |
| `weak-basis` | Confidence `guessing`, or evidence `none` |
| `deviation` | Kind `deviation`: the session went against a rule or a plan |
| `repeated` | Three or more sessions gave the same answer to the same fork: a rule candidate |
| `picked` | Added by the sorting pass with `review --add <id>` |

Two records are the same fork when their `--what` texts match once case, punctuation and spacing
are folded. Forks that differ in wording are found by the sorting pass of `/decision-review`, not
by the tool. The marks are computed over the whole store, so a twin older than the review window
still counts.

### Review

`python tools/decisions.py review [--since DAYS] [--judged] [--add ID] [--out FOLDER]` writes
`pack.json` (every record in the window, joined with its outcomes and verdicts) and `review.html`
(the short list: marked records with no verdict yet). The folder must be outside the repo; the
default is `<temp>/taom-decision-review/<date>`. On the page the maintainer chooses `good`,
`wrong`, `weak-reason` or `make-rule` per card, adds words if he wants, and copies the answers
text into the chat. `/decision-review` records each answer with `decisions.py verdict` and
proposes where each correction goes.

The committed record of a review is `docs/reviews/decision-review-<YYYY-MM-DD>.md`.

### Coverage

`python tools/decisions.py coverage` lists the sessions in this checkout's edit ledger
(`.claude/logs/sessions/*.edits`, which `record-session-edit.sh` keeps for seven days) that wrote
no decision record. It measures how complete the ledger is; it is not a gate. A session keeps its
edit ledger in the checkout where it started, so a sibling worktree with no ledger of its own reads
the main checkout's. A missing ledger prints `UNCHECKED` and exits 3.

### Narrowing

`python tools/decisions.py review --stats` prints verdicts by kind over the whole store. A kind
that only ever gets `good` costs a tool call per decision and teaches nothing, so
`/decision-review` proposes to drop it from the capture rule. That is the path from every decision
to key decisions.

## Key Files

| File | Purpose |
|------|---------|
| `tools/decisions.py` | `log`, `outcome`, `verdict`, `review`, `coverage` |
| `tools/tests/test_decisions.py` | Records, refusals, joins, each mark, the pack, the page, coverage |
| `.claude/skills/decision-review/SKILL.md` | The review procedure |
| `AGENTS.md` "Record decisions" | The capture rule, for every client |

## Tests

`python -m unittest tools.tests.test_decisions`.

## How to verify in game

Not applicable: the ledger is a development tool and changes nothing in the game. Verify it from a shell:

1. `python tools/decisions.py log ...` with the example above prints `recorded d-<time>-<hex>`.
2. `python tools/decisions.py review --out <folder outside the repo>` prints the record counts and
   the two paths; the page shows a card for each marked record.
3. `python tools/decisions.py coverage` prints `decision records in N of M sessions`.

## Performance

One short Python process per decision, with four `git` calls. No hook and no cost to the game.

## Changelog

- 2026-11-28: first version (#1654).

## GitHub Issue

- **Issue:** [#1654: Decision ledger](https://github.com/haterade22/TAOM/issues/1654)
- **Status:** Open
