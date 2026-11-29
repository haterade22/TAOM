# Reviewing mattpocock/skills a fifth time: chief-of-staff (2026-11-28)

Procedure: `/adopt-external` ([external-repo-adoption.md](../ai-includes/external-repo-adoption.md)).
**Outcome: one user-only skill, [`/marshal`](../../.claude/skills/marshal/SKILL.md), and one phrase in the spawn
preamble.** No upstream file was copied and nothing was installed.

## Source, and what was read

`mattpocock/skills` at `bbadaa631c37af594e5a05c9cefacd9956136b18` (MIT, plugin version 1.3.2), cloned into a scratch
folder. The earlier review read it at `4ae2317dd` ([record](adopt-mattpocock-skills-2026-11-08.md)).
`git diff 4ae2317dd..bbadaa631` lists 16 commits across 16 files.

| Depth | Files |
|---|---|
| Read in full | Every changed line of the delta except `package-lock.json`; `chief-of-staff/SKILL.md` and its three changesets; the skills it runs or resembles (`retro`, `implement-spec`, `implement`, `research`, `claude-handoff`, `software-factory` with `EXAMPLE-TASKS.md`); `.out-of-scope/subagent-recursion.md`; `package.json`; the plugin manifest |
| Not read again | Every other file. Git shows each one identical to the commit reviewed on 2026-11-08 |
| Never read | `teach`, as in the earlier reviews |

The maintainer's link was a listing page on mcpservers.org. It answered HTTP 403 to the fetch, so nothing in this
record comes from it. A web search showed other listings that still carry the skill's earlier description, so a listing
can lag the repository.

## Security

Safe to learn from: yes. Safe to install: not needed. The skill is in upstream's `in-progress` folder, outside the
plugin, and its install path is an `npx` installer that runs remote code.

- `package.json` has no lifecycle scripts. The plugin manifest lists skills only.
- `python tools/audit_claude_config.py --root <clone> --external` scanned 191 files, the count `git ls-files` gives:
  HIGH 1, INFO 1. The HIGH (`promptleak-reveal`) is the false positive of the earlier review, on
  `diagnosing-bugs/scripts/hitl-loop.template.sh:10`, a file the delta did not change.
- The auditor then stopped with `UnicodeEncodeError` at `report_text` while it printed a snippet that holds an arrow
  character, because the piped output was cp1252. The totals had printed, and the detail of the INFO finding was lost.
  The fault is in TAOM's tool and is not repaired in this change.
- A sweep of all 191 files for zero-width, bidirectional-control and tag characters found none.
- `chief-of-staff` has no script. It tells the agent to read other skills' `SKILL.md` files by relative path "so they
  can stay user-invoked". That method runs a user-only skill without the user, and it was not carried over.

## What chief-of-staff is

Three parts in 55 lines: hand each task to a background subagent with a fresh context and a brief made of pointers;
keep memory in a folder of linked markdown pages (an index, and the operations ingest, query and lint, with a date or
a commit on every claim); and after a workaround or a retry, offer a change to the environment the agents work in.
Between the two reviews upstream softened it three times: "all work in subagents" became "delegate the work", and
questions to the user now stay in the main session.

## Novel against duplicative

| Part | TAOM | Verdict |
|---|---|---|
| Delegate by default | `model-effort-selection.md` says the main session does most of the work (the maintainer, 2026-11-02) | Adopted as a mode only he can start |
| Brief with pointers | `agent-teams.md` "point, never paraphrase", `knowledge.py brief`, the lessons slot of the spawn template | Covered; the skill points at them |
| What is ruled out, in a brief | Absent from `agent-teams.md`, `agent-operating-manual.md`, `CLAUDE.md` and the `/improve` skill (a search for "ruled out", "dead end", "already tried") | Adopted: one phrase in the spawn preamble |
| Relay with the outcome and the decisions first | `output-style.md` | Covered |
| The wiki | ADR-011's routing, the knowledge store and its commit check, the lessons, resume cards | Skipped: a further home for knowledge |
| A date or a commit on each claim | A knowledge entry is proved by `path::text`, which `knowledge.py check` can fail; a date cannot fail | Skipped |
| Wiki lint | `knowledge.py check`, `memory_audit.py`, `lint_docs.py` | Covered. None of the three looks for two pages that contradict each other |
| A retro on one subagent run in five | `/harness-retro` reads every subagent transcript, as totals | Skipped: an agent per retro, and the failed run already gets a retry one tier up |
| After friction | Lessons follow a review or an RCA. No rule named a workaround as the trigger | Adopted, inside the skill |
| Recurring jobs | `/loop`, `/schedule`, `/manage` | Covered; the skill offers them |

## What was adopted

| Source | TAOM change | Reason |
|---|---|---|
| `chief-of-staff`, Delegate | `.claude/skills/marshal/SKILL.md`, steps 1 to 7 | The mode did not exist. It is built from TAOM's own claim tool, tier rule, spawn template and evidence rule |
| `chief-of-staff`, After friction | The same skill, "After friction" | A new trigger for an old duty. A cause outside the repository stays a report (`environment-failures.md`) |
| `chief-of-staff`, "what is already ruled out" | The preamble of "Spawn Prompt Templates" in `agent-teams.md` | A builder that is not told a dead end can walk it again |
| | A row in `doc-lookup.md` | The skill sets `disable-model-invocation`, so no session sees its description |
| | The `disable-model-invocation` row of `harness-skills-agents.md` | It said that no TAOM skill sets the key |

**Calibration.** The skill is user-only: its description adds nothing to the always-loaded context, and a session
cannot start the mode by itself. It names the tasks the main session keeps (a spawn costs more than a short lookup),
keeps every question and every gate in the main session, and writes its records through ADR-011. `/steward` was the
first name considered and is taken by a built-in skill.

**The cost.** A session in this mode spends more tokens for each task and loses detail at each handoff. The outside
evidence found for that is blog posts and one vendor article, with no controlled measurement, and TAOM has no
measurement of its own yet. The next `/harness-retro` after the first sessions that use the mode can compare their
subagent share with the baseline.

## Skipped in the rest of the delta

| Item | Reason |
|---|---|
| `scripts/check-frontmatter.mjs` and its workflow | `tools/test_hooks.sh` 3b parses every skill's frontmatter already |
| Bold glossary terms in `GLOSSARY-FORMAT.md` | TAOM keeps no glossary file |
| The parent's title in a `to-tickets` ticket | `/issue` owns TAOM's ticket format |
| `software-factory` wording | A design vocabulary for a remote agent system. ADR-015 was not read in full for this review, so no comparison with `/manage` is claimed |

## Review of this change

One read-only `implementer` agent reviewed the uncommitted change in place of the `Workflow` the procedure names, as on
2026-11-08, because the change is one short skill and four small edits. It raised no HIGH finding and eleven others.
Each was checked against the files, and nine led to an edit:

- `harness-skills-agents.md` said that no TAOM skill sets `disable-model-invocation`. `/marshal` is the first, so that
  row now names it.
- The skill cited the harness's loop and schedule commands as `/name`, and `external-skill-ports.md` wants every such
  name to resolve to a TAOM skill. No gate reads a bare `/name`. The text now points at `working-discipline.md`.
- The claim step named exit 3 only (`work_claims.py` has exits 1, 2 and 4 as well), and no step released the claim.
- The description was 31 words against the cap of 30 (`context_budget_scan.sh --verbose` reported it too).
- The argument hint had no step that used the argument, and the relay step restated `output-style.md`.
- This record gave upstream's skill as 57 lines (`wc -l` prints 55), and this section was an empty placeholder.
- The two new files had LF line ends where the other skills and records have CRLF.

Two led to no edit: the tier step leaves the `deep-reviewer` exception to the rule it points at, and the budget of the
rules without `paths:` is not touched by this change.

Not covered: no live session has run `/marshal` yet, so the refusal of a model-started invocation and the behaviour of
the mode itself are unproved.
