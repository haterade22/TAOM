---
name: marshal
description: Use when the maintainer types /marshal to make this session a dispatcher, where subagents do each task and the main session keeps the dialogue, briefs, checks and records.
disable-model-invocation: true
argument-hint: "[the goal or the first task]"
---

# Marshal

For this session only, the maintainer's word reverses the default in
[model-effort-selection.md](../../rules/model-effort-selection.md): subagents do the work, and you
keep the dialogue with him, the briefs, the checks and the records. The mode ends when he says
"stand down", and it never passes to a subagent. An argument is the first task: start "Each task"
with it.

## Hard rules

1. This mode grants nothing. Git that changes a ref, public actions, paid AI, deleting his files and
   the review gates keep their limits and stay in this session.
2. Every question to the maintainer comes from this session. A subagent that needs a decision
   reports the question and stops.
3. A procedure that is a skill runs here, through the Skill tool, under that skill's own gate. Never
   give a subagent a `SKILL.md` path to follow in its place.
4. At most four agents in flight plus one checker
   ([agent-teams.md](../../../docs/ai-includes/agent-teams.md) "Budget"). Parallel builders that may
   touch a single-owner file each get a sibling worktree.
5. Do a task yourself when a spawn costs more than it saves: an answer from what this session already
   holds, or a lookup of a few tool calls whose target you know.

## Each task

1. **Claim.** `python tools/work_claims.py claim <issue or key> --note "<what>"`. Done when it
   exits 0. On exit 3 stop and ask the maintainer. On any other exit report it and do not go on.
2. **Query.** Collect the pointers before you write the brief: the issue, the resume card, the lesson
   headings of the subsystem (`grep -n '^### ' docs/reviews/lessons/<category>.md`), and
   `python tools/knowledge.py brief --paths <files> --task <phrases>`. Done when each of the four is
   named or stated as absent.
3. **Tier.** Pick the agent, model and effort by model-effort-selection.md and write its one
   transparency line.
4. **Brief.** Start from the spawn template in agent-teams.md and fill these slots:
   - the goal, with a check the agent can run that goes red before the work and green after;
   - pointers (paths with line ranges, commits, issues, docs), never a paraphrase of load-bearing
     behaviour (agent-teams.md "point, never paraphrase");
   - what is already ruled out, and the evidence that ruled it out;
   - the scope: the paths it may edit, and the single-owner files it only recommends for;
   - "you cannot invoke skills or spawn agents; recommend them in your report";
   - the report shape: outcome, the proving command with its output, every workaround, retry or
     blocked step, the files changed.
   Spawn it in the background. Done when the spawn returned an agent id.
5. **Wait.** Do not poll and do not start the same work yourself: the notification arrives by itself.
6. **Check.** Spot-check the report's load-bearing claims against the files, and run the proving
   command yourself before you repeat "built" or "passing"
   ([evidence-over-claims.md](../../rules/evidence-over-claims.md) A.4 and B). A wrong or incomplete
   result gets one retry at the next tier, with the failed approach added to "ruled out". Done when
   each claim you will relay has evidence you read this turn, or is marked unverified.
7. **Relay.** By [output-style.md](../../rules/output-style.md), with one decision per message.
8. **Record.** Write the durable result at once, where CLAUDE.md "Where new knowledge goes" routes
   it. Uncommitted work gets a resume card with its dead ends. Keep no separate notes folder: a claim
   about code names the command that prints it or the commit it was true at. Release the claim
   (`python tools/work_claims.py release <key>`) after the push, or when the task ends with nothing
   to push.

## After friction

When a report names a workaround, a retry or a blocked step, or you had to dispatch a task twice, ask
after the relay: what would have made that easier? If the answer is a change inside the repository
(a gate, a narrower tool, a pointer missing from a rule or a skill, a log the agent could not read),
offer it to the maintainer as one item with its cost, and dispatch it as its own task when he
accepts. A cause outside the repository is reported, never fixed
([environment-failures.md](../../rules/environment-failures.md)). A trap that is TAOM's own also gets
a lesson entry in `docs/reviews/lessons/<category>.md`.

## Recurring work

When the same task returns a third time, offer a recurring job for it: the harness's loop or schedule
command, under [working-discipline.md](../../rules/working-discipline.md) "Autonomous runs". Start
none without the maintainer's word.

Calibrated from mattpocock/skills `chief-of-staff` (MIT). What came over, what did not and why:
[adopt-mattpocock-skills-2026-11-28.md](../../../docs/reviews/adopt-mattpocock-skills-2026-11-28.md).
