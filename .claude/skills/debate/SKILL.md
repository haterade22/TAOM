---
name: debate
description: "Use at a design fork, or when asked to debate: Gemini, Codex, Kimi and Grok attack two blind plans and each offers a better one; Claude checks, simulates, decides."
argument-hint: "[the question, or the folder of a debate already sent]"
---

# Debate

The form the maintainer asked for on 2026-12-03: every outside model attacks both plans and must
offer a better one, then Claude reviews them all and builds what it agrees with. A whole job (census,
simulator, build by a model) is `/outside-team`, which sends its design question here.

## Hard rules

1. **Privacy and evidence** are rules 2 and 3 of [`/outside-team`](../outside-team/SKILL.md): TAOM files
   and repo docs only, no engine code, no pointer to the dump or the game install, no person's name, no
   path with a user name. An engine claim comes back UNVERIFIED, and Claude settles it with
   `pwsh tools/taom-src.ps1 path <Type>`.
2. **Two real plans.** The second one comes from a fresh agent that never saw yours. Two plans by one
   author share one blind spot, and then four models argue inside it.
3. **One run per model.** Never a second round to reach agreement. A failed or empty answer is reported
   by name, and the debate goes on with the others.
4. **No vote.** Four models with the same opinion are one hypothesis. A run, a quoted line or a measured
   number decides.
5. **No option list for the maintainer.** Decide, act, then tell him what, why, the number and the undo. A
   git action, a deletion or a changed gate still needs his word.

## Phases

1. **Frame.** Write the question as one sentence with a number in it, and what the maintainer has fixed.
   Claim the job (`python tools/work_claims.py claim <key>`) unless a claim covers it. Collect the facts in
   `.tmp/debate/<name>/facts.md`, each with file and line or the command that printed it. Done when a
   stranger could plan from that file alone.
2. **Two blind plans.** Save yours as `plan-1.md` first. Then spawn one `architect` with `facts.md` and the
   fixed wishes, and no word about your idea; it writes `plan-2.md`. Each plan names its exact values or
   seam, its cost at run time, its undo and the number that would prove it wrong. When plan 2 is the same idea
   as plan 1, that is a result: merge them into plan A, and plan B is the strongest different lever of the two
   planners' lists (the debate of 2026-12-03 about sieges that too many armies join).
3. **Simulate both, and "change nothing".** For a design that rests on numbers, run the three rows in a quick
   script ([simulation.md](../outside-team/references/simulation.md)). First run it on a case that was already
   measured and show that it comes out near. Before the table goes out, say aloud what each column counts and
   check it in the script: in the first debate a column "camps that leave" also counted camps that a relief
   had destroyed, and three attacks rested on it. Nothing to simulate: write which test, game run or quoted line
   replaces it.
4. **Packet.** Copy [references/packet.md](references/packet.md) to `docs/reviews/raw/debate-<name>.prompt.md`
   (gitignored) and fill it. The plans are unsigned, and the packet never says which one you prefer. Then grep it for
   names, user paths, `Decompiled` and `Steam`. Done when the grep is empty and each path in it exists.
5. **Dispatch** all four in one message, in the background, each with `timeout: 7200000`. The four commands are
   `/outside-team` phase 3: take them from there with this packet's path. Until Gemini and Grok return, write
   nothing in that checkout outside `.tmp/`. Kimi gets a folder on E: with a parent folder, not one at the top of the
   drive, so that it can be deleted later. Do other work and do not poll.
6. **Check.** List each claim that you will use and read its line: CONFIRMED, WRONG or UNVERIFIED. For Grok check
   every claim. A wrong claim drops the argument that rests on it, not the whole answer.
7. **Simulate their plans too,** in the same script with the same seeds, one row for each, next to yours. A
   part of a plan that has no effect is a dead end: write it down with its number. A plan that the script cannot
   hold is judged by the cost it names and by the code it must touch.
8. **Decide.** Take the best row or the best parts; a mix gets its own row before it counts as better. Record it:
   `python tools/decisions.py log` with the plans as options, the numbers as evidence and the expected result. On the job's
   review page write the table, what you took and from whom, what you refused and why, and the dead ends.
9. **Build** what you decided, by the normal rules (an issue, tests first, `/deep-review`, `/verify`). The model that
   wrote the code never reviews it. When the real number arrives, write the outcome of the ledger record, the case
   where you were wrong included.

Final report: the question, the winner with its number, what each model gave (and was wrong about), the undo,
the checks still owed. At the end release the claim and delete the Kimi folder.
