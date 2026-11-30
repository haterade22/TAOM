---
name: issue
description: Use when the maintainer asks for a GitHub issue, or a standing word covers the one the work needs. Creating one is public. Writes the required TAOM sections.
argument-hint: "[bug|feature|crash] [brief description]"
---

# Create GitHub Issue

Create a GitHub issue following TAOM's mandatory issue format. Creating one is public, so it needs the maintainer's word. Editing a body or adding a progress comment needs no ask (Mike, 2026-10-16); run `python tools/check_public_text.py` on the text first.

## Type: `$ARGUMENTS`

Determine from `$ARGUMENTS` whether this is a `bug`/`crash` fix or a `feature`.

---

## For Bug/Crash Issues

Write the filled template to a file with the Write tool, run `python tools/check_public_text.py <file>`, then run `gh issue create --title "<title>" --label "<bug|feature>" --body-file <file>`. Sections of the bug/crash template:

- `## Problem`: exact error message or symptom, stack trace if available, steps to reproduce.
- `## Analysis`: root cause, what was examined, why it happened, which TaleWorlds internals were involved. Mark each point **observed** (a log, a run, a dump), **source-derived** (read from code or a decompile) or **hypothesis**. A missing answer is `UNVERIFIED: <what is missing>`, never a guess.
- `## Solution`: what was changed, and why this approach over the alternatives.
- `## Files Changed`: a table of `File | Change`, one line per file.
- `## Testing`: only checks that ran, unit tests added or updated, manual testing steps. Never claim a reproduction that did not happen; an in-game check still owed gets the `triage-needs-ingame` label.

## For Feature Issues

Same procedure, with these sections:

- `## Motivation`: why this feature exists, what problem it solves, specific examples.
- `## Design`: architecture decisions, extension points used (GameModel, Harmony, CampaignBehavior), alternatives considered.
- `## Implementation`: key files, patterns used, configuration format, IoC registration.
- `## Testing`: test coverage summary, how to verify it works in-game.
- For a feature that spans more than one session, add `## Not yet specified` (in-scope questions you cannot yet state precisely; each becomes a task once you can) and `## Out of scope` (work ruled out, with the reason; it returns only if the goal changes).

## Steps

1. Search open and closed issues for the same file, tool, symptom or feature name first: `gh issue list --state all --search "<terms> in:title,body"`. If one matches, update or comment on it (a closed one: say what recurred) instead of filing a duplicate (#922 duplicated #781).
2. Determine issue type from `$ARGUMENTS`
3. Fill in all sections; do NOT leave template placeholder text. Before the work, a section whose facts do not exist yet (Solution, Files Changed, Testing) starts with `Planned:` and is rewritten before the commit
4. Write the body to a file, run `check_public_text.py`, then `gh issue create --body-file`
5. Output the created issue URL
6. Reference the issue number in your next commit message

## After Completing Work

Close the issue when done:

```bash
gh issue close <number> --comment "Resolved in [commit hash]. [One-sentence summary of what was done.]"
```
