---
name: audit-rule-reach
description: Use when asked to audit rules, skills or procedure docs for demands an agent cannot meet, or after a harness change. Reports steps with no exit, then fixes on approval.
---

# Audit rule reach

Find each instruction that demands a fact, proof or check an agent cannot get, and that names no allowed
way to say so. An agent under such an instruction guesses. The repair is an exit, never a weaker demand.
The standing exit is AGENTS.md "Out of reach"; the first run and its fixes are #1653.

## The test

A finding needs all three:

1. The text is mandatory for the agent ("must", "never", "before", "done when", a checklist line).
2. The fact or check is outside what an agent can reach (the lists below).
3. Neither the text nor a file it links names an exit: UNVERIFIED, NOT RUN, owed with
   `triage-needs-ingame`, the `Not-tested:` trailer, a named owner, or "ask".

A rule that is only strict, slow or costly is not a finding.

**Reachable:** the repo; the managed decompile (`taom-src`, the dump); native code through
`native_decompile.py` (desktop only, no symbols); builds, unit tests and the Python tools; the web;
Blender over its MCP; a file written into the Kit's asset sources; an unattended custom battle, Fords
match, Long Defeat run or N-day scenario under `/game-run` (main session, no game running, 10 idle minutes).

**Not reachable:** campaign screens, towns, taverns, sieges, co-op; a pointer hover or click in game; how
a fight or a clip feels; hand work in the Modding Kit; a native caller, writer or thread seen through a
managed grep; allocation off the main thread; a second machine or player; a fact only Mike holds.

Re-read both lists against `/game-run` and [tools/README.md](../../../tools/README.md) before each run:
a new driver or tool moves a line from the second list to the first, and old findings then close.

## Phases

1. **Scope.** List the files: `AGENTS.md`, `CLAUDE.md`, `.ai/`, `.claude/rules/` with `traps/`,
   `.claude/agents/`, every `SKILL.md` with its lenses and references, `docs/ai-includes/`,
   `docs/features/TEMPLATE.md`. For a run after a harness change, take
   `git diff --name-only <last run's commit>` over those paths instead. Done when the list is printed.
2. **Read.** Read the always-loaded files yourself. Split the rest among at most three read-only
   `implementer` subagents (rules and `.ai`; skills; `docs/ai-includes`). Each brief carries the test,
   both lists, the findings already known, and this report format: file and line, the quoted text, what
   is out of reach, the exit if one exists with its file and line, and a class. Done when every file in
   scope is named as read or as not finished.
3. **Class.** A: no exit anywhere. B: an exit exists in another file and nothing points to it.
   C: reachable only in a named condition (an idle PC, the desktop, a managed caller).
4. **Verify.** Grep every quote in the checkout before you act on it; a subagent's line number is a
   lead. Drop a finding whose check is on the reachable list (web documents and the asset-source route
   were both reported wrongly as out of reach in the first run). Done when each kept finding has a
   quote you read.
5. **Report.** A findings first, then B, then C, each with the cheapest fix. Fix forms, cheapest first:
   a pointer to the existing exit beside the demand; a scope on a completeness word ("every managed
   caller, scope named"); a named owner for a step only a person can do; a `Planned:` or UNVERIFIED
   form for a field that cannot be filled yet. Never delete the demand. A conflict of authority (a step
   that needs a paid or public action the session has no word for) is reported for Mike, not edited.
6. **Fix, on his word.** Branch or sibling worktree first. Apply the fixes, then run
   `bash tools/test_hooks.sh` and `python tools/lint_docs.py --fail-on-drift`. Done when both pass and
   the issue lists each file changed and each finding left open with its reason.
