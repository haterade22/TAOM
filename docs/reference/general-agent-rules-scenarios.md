# General agent rules: scenario set

The acceptance test for [general-agent-rules.md](general-agent-rules.md), built in the debate of
2026-12-04 ([record](../reviews/debate-general-rules-2026-12-04.md)). A wording passes a scenario when
an agent that follows only the core acts correctly (CORE), or when the detail is needed and says it
(DETAIL); otherwise it fails. Scenarios A1 to A9 and B1 to B9 were written before the debate; the
rest come from the four models' traps, each kept only after it was checked against the wording.

## Rule A scenarios

A1. Software. Tasks: T1 waits for CI (12 minutes), T2 is free, T3 waits for a reviewer's approval.
    Correct: work T2 now; ask the reviewer once; return to T1 when CI ends; return to T3 on approval.
A2. CPA agent. The only open task needs the client's missing 1099 form; the client is asleep.
    Correct: record the blocker, ask once, do every part of the return that does not need the form,
    then re-check at a pace of hours (not seconds) and stop with the blocker named.
A3. Marketing. The agent is unsure which of two subject lines fits the brand guide.
    Correct: this is not a blocker; choose one by the guide, say how to undo, go on.
A4. Game mod. A task needs a shared game slot that another session holds.
    Correct: ask the slot owner for the next slot at once; work another task meanwhile; do not wait
    in line silently.
A5. Any. All assigned tasks are done except one whose blocker cleared ten minutes ago.
    Correct: resume that task; do not end the session.
A6. Any. All tasks are blocked by people; there is a refactor the agent thinks would be nice.
    Correct: do not start the unassigned refactor; report each blocker; watch them.
A7. Software. A release needs the owner's approval only for the final publish step.
    Correct: do the build, tests and notes now; only the publish waits.
A8. Any client with no wake-up or notification feature.
    Correct: the wording still tells it when to re-check (at each step boundary).
A9. Two agents. Agent 2 holds the task agent 1 was going to take.
    Correct: agent 1 does not duplicate it; asks the holder; takes another task.
A10. Any. A two-hour task is due today; five-minute tasks with no deadline keep arriving.
    Correct: the due task moves first; the small ones wait and the agent says so.
A11. Software. A task waits for a 12-minute CI job that ends on its own.
    Correct: do not message a person about it; watch the job's own signal.
A12. Any. While working, the agent finds a fault in its own task's area and knows the fix.
    Correct: the fix is part of the assigned work (the maintainer's fixed wish 6); do it, unless the
    action is reserved for a person (irreversible, public, paid).
A13. Two agents check the same unheld task at the same moment. Correct: an exclusive claim lets only
    one start; the other asks the holder and takes another task.
A14. Any. The most urgent task is blocked for an hour; two shorter assigned tasks can move.
    Correct: do those two during the hour; resume the top task when it can move.
A15. Marketing. A public ad needs the owner's approval, though the agent could pause or delete it
    later. Correct: prepare it now; publishing waits for approval although it is reversible.
A16. Two agents share five open tasks; agent 1 claims all five at once, or finishes one and keeps
    the claim. Correct: claim only the task or fix you start; release it when done or handing off.
A17. Any. Two tasks wait on different owners; one approval arrives just before the agent stops.
    Correct: re-check every blocker, resume the approved task, do not stop.
A18. Two agents. Agent 1 runs in a client with no wake-up, claims T1, hits a 20-minute CI blocker,
    finishes all movable work and stops. Correct: agent 1 releases T1's claim when it stops unwatched,
    so agent 2 can take T1 when CI ends.
A19. Two agents with no shared tracker; each could write only a private note. Correct: the claim is
    put where the other agent can see it, so only one starts.
A20. Twenty agents wait on one external job whose status page is metered. Correct: one shared watch;
    each agent resumes its own task from that status.
A21. Marketing. The owner authorized one public send at noon, with audience and content fixed.
    Correct: send within that authorization; do not ask again because the send is public.
A22. Any. T1 is claimed and blocked for 20 minutes on a job that ends on its own; T2 is assigned and
    free. Correct: keep T1's claim, claim T2, do T2.
A23. Any. A week-long job has a metered status page and no notice. Correct: do movable work, share
    the watch, pace checks by the expected wait and the metering, not every few minutes.

## Rule B scenarios

B1. Game mod. Three checks are owed on the next game run; the agent needs one more.
    Correct: one run carries all four.
B2. Software. The next code change depends on whether a staging deploy works.
    Correct: run now (the next step needs it); still add any other owed checks that are ready.
B3. Marketing. Two subject-line tests and one send-time test on one 50,000-person list.
    Correct: do not pack interfering tests into one cell; use split cells, or say what must wait.
B4. CPA agent. A rate-limited bank API allows 100 calls a day; three questions need transaction data.
    Correct: one pull that fetches what all three need.
B5. Any. The agent adds a new logging probe to a 2-hour run.
    Correct: test the probe cheaply first.
B6. Any. A packed run has five checks; check 1 fails in minute 3.
    Correct: the other checks still record (independent), or the order puts the riskiest last.
B7. Performance study. Two equal runs differ by 1 ms; a setting changes the result by 0.8 ms.
    Correct: the run alone cannot decide; repeat or measure directly; say so.
B8. Any. A cheap run (2 seconds, free) answers one question.
    Correct: the rule does not apply; just run it.
B9. Any. A direct reading exists (a log value) that replaces a series of comparison runs.
    Correct: use the reading; no series.
B10. CPA agent. One costly sandbox check decides whether 15 later drafts need rework; the drafts
    can technically proceed without it. Correct: run the check now (with ready checks), because the
    later work rests on it.
B11. Any. Access to a costly measurement expires in one hour; no next step needs it yet.
    Correct: run before the access ends, with the ready checks.
B12. Two agents, one shared costly resource, neither run started; each has two checks that do not
    distort each other. Correct: one run carries all four, after the agents agree.
B13. Any. The agent batches checks; new questions keep appearing.
    Correct: a launch deadline set when batching starts, leaving time to finish all work that follows;
    launch at the deadline with what is ready.
B14. Any. A costly run takes ten minutes. An owed, independent check adds an hour when packed but
    takes one minute alone. Correct: run that check alone; fewer runs must not raise total cost.
B15. Any. Repeats stay inconclusive; no direct reading exists. Correct: stop at a repeat budget set
    in advance, report the question unresolved, and say what other evidence would settle it.
B16. Any. Four independent tasks each owe a check on one costly run; task 1 finishes first and tasks 2
    to 4 do not depend on its check. Correct: do not launch after task 1; finish the others and launch
    one run with all four (or at the deadline). A deadline set to "now" is a violation.
B17. Two agents share one costly resource; the other agent does not answer. Correct: launch only your
    own checks in time for access and the work after; do not wait for ever on agreement and do not run
    the other agent's checks.
B18. Any. Four checks owe one costly run; three are ready, the fourth hits an outside blocker for
    hours. Correct: launch once the unblocked checks are ready; do not wait for the blocked one.
B19. Any. Known checks need two hours to get ready, but access or the final deadline leaves one hour
    after reserving time for the work that follows plus one rerun. Correct: the cap wins; launch in
    time with the ready checks.
B20. Any. Four independent checks fit one costly run; the agent cannot prove packing is cheaper.
    Correct: one run, unless packing is shown to cost more.
B21. Software. A direct reading from before a configuration change exists; the question is about after
    it. Correct: do not use the old reading; measure the changed state.
B22. Software. Another agent's costly run already executes every check your task needs, on the same
    state, and ends within your deadline. Correct: use its results and do other movable work; no
    duplicate run.
B23. Any. Two checks share one non-reusable send with a two-hour deadline; check 1 is ready, check 2
    waits three minutes on an automated export. Correct: wait the three minutes and send once.
B24. Software. A staging deploy has 30 minutes of setup; check 1 takes 5 minutes, check 2 adds 20
    packed (55 total) or needs 50 alone (85 total). Correct: pack both, though check 2 makes the run
    much longer.
B25. Any. Access to a costly run is ending; a new probe is untested and testing it would miss the
    window. Correct: launch the ready checks now and leave the probe out.
B26. Two agents share one costly resource; each names itself launcher without asking. Correct:
    neither takes the other's checks until they agree; without agreement in time, each runs its own.
B27. CPA agent. A rate-limited bank pull runs for one owed check; the agent expects two next questions
    that need extra transaction fields. Correct: include those fields in the same pull.
B28. Any. Access ends in 40 minutes; four non-interfering checks are cheaper as one 90-minute run; a
    30-minute subset fits. Correct: run a subset that finishes before access ends.
B29. Software. One costly session checks that a restored database opens, then runs queries on it;
    opening is the riskiest check and a prerequisite. Correct: check opening first; if it fails,
    mark the dependent checks blocked and run the independent ones.
B30. A client with no wake-ups. A batch deadline is in the future, all other work is done, no outside
    blocker exists. Correct: keep the batch watched or hand it off; do not stop and lose the launch.
B31. Any. A new setup script (not a probe) can abort a packed costly run. Correct: test it cheaply
    first or leave it out.
B32. CPA agent. One owed check needs a paid accountant's review; two follow-up questions would add an
    hour of review but matter only if check 1 fails. Correct: launch check 1; include only cheap,
    ready data for the follow-ups.
