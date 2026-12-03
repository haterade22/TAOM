---
name: outside-team
description: "Use at the start of a job with much reading, a census, design, simulation or build: Gemini, Codex, Kimi and Grok do that part, Claude checks it."
argument-hint: "[the job, or the folder of a job already dispatched]"
---

# Outside team

Claude is the project manager and the senior reviewer. Gemini, Codex, Kimi and Grok do the heavy reading,
analysis and, on a plan the runs support, the mechanical build. Each owes a defined deliverable;
Claude checks it against the code before any of it is used. The goal is fewer Claude tokens on reading
and writing, and none saved on checking. How to run each CLI and the standing limits:
[outside-models.md](../../../docs/reference/outside-models.md).

## Hard rules

1. **Authority.** The maintainer's standing word of 2026-12-03 covers every phase below in work he asked
   for ([.ai/policy.md](../../../.ai/policy.md) "Paid dispatch authority"). It does not authorize a
   commit, push, deletion or permission change.
2. **Privacy.** A packet holds TAOM code and repo docs only. **No engine code leaves the machine**
   (`/review-gemini` Phase 2): no decompiled file in a packet, no pointer to
   `E:\Decompiled_Bannerlord` or the game install, and each packet says "read only files in this
   checkout" (for Kimi, "in this folder"). A claim about the engine comes back UNVERIFIED, and Claude settles it with
   `pwsh tools/taom-src.ps1 path <Type>`. No path with a user name in it, no person's name, no outside
   author's pack, no private module content.
3. **Evidence or UNVERIFIED.** Every packet demands file, line and quoted line for each behaviour
   claim. An answer is a hypothesis until Claude reads the line (`evidence-over-claims.md` A).
4. **Budget.** One run per model per phase, never a loop. A weak or failed answer goes once to the
   next model whose row below allows that work. When none does, Claude does it: a Gemini design or
   build as an `architect` plan and an `implementer`, a Kimi check as a fresh subagent (it also replaces a diff review that both failed), a Codex census
   as a script. Report each one, and report an unavailable model or an auth failure.
5. **Work location.** A sibling worktree on E: for the job (trunk is shared). Packets and reports go
   in its gitignored `.tmp/outside-team/<job>/`. Kimi runs from a scratch folder that holds only a
   copied packet, never a checkout: it runs commands of its own (it ran Python on 2026-12-02).
6. **Research and simulate before code.** No build phase starts before the consequence ledger
   ([references/consequence-ledger.md](references/consequence-ledger.md)) is reviewed, a design that
   rests on numbers has run in a simulator (phase 6), and the maintainer has been told the
   recommendation. A job with nothing to simulate says so on its review page, with the check that
   replaces the runs: a test, a game run, or a check owed.

## Roles

| Model | Gets | Never gets |
|---|---|---|
| Gemini (strongest) | Design, the consequence ledger, the build plan, and the build itself as a unified diff in its reply (Claude applies it) | Write access (its dispatcher is read-only) |
| Codex (second) | Census tables (every reader and writer of a state, with quotes), checked by script row by row; the blind review of Gemini's diff | A design decision, code; in a blind review, the builder's theory |
| Kimi (third) | A blind cross-check of one narrow question from copied TAOM files; the diff review when Codex fails | A checkout; the builder's theory |
| Grok (fourth, checked the most) | A blind second answer to a question that another model also has; a second blind review of Gemini's diff | A question that no other model has, a design decision, code; the builder's theory |

The trust order is the review benchmark's ([review-benchmark.md](../../../docs/features/review-benchmark.md)), confirmed by
the maintainer on 2026-12-02: Codex was above Kimi on both packets that day and took about half the time. Grok was last on both packets and the slowest
(18 minutes a run); he gave it a place the same day on the condition that its work is checked more than the others'. The benchmark measured review, not building: build quality is
unmeasured, so every applied diff gets the full suite and a blind review. Read every line Kimi,
Codex and Grok produce before it is used.

## Phases

A design question alone (no census, no build by a model) is a debate: follow steps 1 to 3 of
"A debate" in [outside-models.md](../../../docs/reference/outside-models.md) in place of phases 1 to 3,
then phase 4 here and step 4 there. In a debate the design limits of the Roles table do not apply,
because every model must offer a plan.

1. **Frame.** Claim the job (`python tools/work_claims.py claim <key>`), make the worktree, log the
   split (`python tools/decisions.py log`). Write the goal as a testable outcome and list the levers
   (each thing a change could move). Collect the scenarios and the outcome each must have, with
   their source (the maintainer's words, a player report); mark each one you wrote yourself as an
   assumption. Done when the goal, the levers and the scenarios are written.
2. **Packets.** One per model in `.tmp/outside-team/<job>/<model>.prompt.md`. Each states: the
   problem as reported (no builder theory for a blind cross-check), the goal, the owed deliverables
   with their exact shape, pointers (paths in the checkout), "read-only, write nothing", and the
   consequence checklist for a design job. Done when each packet passes rule 2.
3. **Dispatch.** All four in the background, one message, each with `timeout: 7200000`:
   - Gemini: `python tools/gemini_review.py --cwd <worktree> --prompt-file .tmp/outside-team/<job>/gemini.prompt.md --out <worktree>/.tmp/outside-team/<job>/gemini.report.md`.
     Its exit codes are in `/review-gemini` Phase 2.
   - Codex: `codex exec -m gpt-6-astra -c model_reasoning_effort="high" -s read-only --disable plugins --disable apps --disable computer_use --disable browser_use -c mcp_servers.node_repl.enabled=false -c mcp_servers.filesystem.enabled=false -c mcp_servers.git.enabled=false -c mcp_servers.ilspy.enabled=false --skip-git-repo-check -C <worktree> -o <absolute report path> "Read <packet> and do exactly what it says." < /dev/null`
     Without `< /dev/null` a background run can wait for input for ever (log: "Reading additional input from stdin").
     `-s read-only` covers shell commands only. Without the other flags the checkout's `.codex/config.toml` gives Codex
     a file server that reaches the decompiled engine.
   - Grok: `python tools/grok_review.py --cwd <worktree> --prompt-file .tmp/outside-team/<job>/grok.prompt.md --out <worktree>/.tmp/outside-team/<job>/grok.report.md`.
     Exit 2: not installed; 3: no usable answer; 4: the working tree changed.
   - Kimi: make a new empty folder on E: outside every checkout, copy `kimi.prompt.md` into it as
     `PROMPT.md` with the TAOM files it needs at their relative paths, and run from there:
     `kimi -p "Read PROMPT.md and do exactly what it says. Write nothing to disk." -m kimi-code/k3.1-pro --output-format stream-json > <absolute stream path>`.
     The answer is the last event whose role is `assistant`.

   Do not poll. Until Gemini and Grok return, write only under `.tmp/` or outside that worktree: the
   dispatchers compare `git status` before and after, so your own new file ends the run with exit 4.
   Done when each model has a report with an answer, or its failure is reported.
4. **Review.** For each report, list its load-bearing claims and check each against the code with
   Grep or Read: CONFIRMED, WRONG (with the line that disproves it) or UNVERIFIED.
   For Grok, check every claim, not only the load-bearing ones, and read the code for what it missed: it never
   reported the removed null guard in 5 benchmark runs. A claim that only Grok makes is used only as CONFIRMED. One WRONG row in a
   census means every row gets checked. Where two models disagree, read the code yourself; do not
   side with the more confident one. Done when every claim you will use has a verdict.
5. **Data.** Pull the real data the design rests on (map, settlements, troops, items, configs) into
   a table by a script you can re-run, never by hand or by a model's reading. Name each source file
   and module. Done when every number the design uses has a source column.
6. **Simulate.** Before any build of a design that rests on numbers, model the mechanic in a quick
   script and run it. The rules are in [references/simulation.md](references/simulation.md): a
   fidelity check against the engine lines, the scenarios of phase 1, sweeps of every weight, and
   real plus fake data. Claude writes the port of the engine formulas, Gemini writes the rest as a
   diff, a fresh Claude subagent checks the port blind against the engine, and Claude runs it. Done
   when every scenario passes, or the maintainer has been told of each FAIL and its cause before the
   build.
7. **Re-form and synthesize.** Change the recommendation to fit what the runs showed, not the
   reverse. Write the consequence ledger, the run results and the recommendation as a review page
   (`docs/reviews/<job>-<date>.md`), and record each choice in the decision ledger. Then act on the
   recommendation (`think-before-coding.md` "Standing word") and tell the maintainer what you chose,
   the number and the undo. Ask him only where the runs support no recommendation, one item per
   message: what, pros, cons.
8. **Build** (only on a recommendation the runs support, in work he asked to be built). The GitHub
   issue exists first (`/issue`), or his waiver is recorded; move the claim to its number. Brief
   Gemini with the plan, the tests to write first, the paths it may change, the architecture rules
   that apply and the proving command. It returns two unified diffs: the tests against the worktree's
   HEAD, then the code on top of the tests.
   - Ask for a whole file where most lines change. Apply the tests first:
     `python tools/apply_model_report.py <report> --cwd <worktree> --only TAOM.Tests/ tools/tests/` (it keeps each
     file's line ends and corrects hunk counts). See them fail for the stated reason, except where `test-workflow.md`
     says to skip a failure you can name. Then apply the code: the same line with `--skip` for `--only`.
   - Open each changed file with the Read tool, not only the patch: the area rules and trap sheets
     load on that access.
   - Check every engine member the diff uses against the installed DLL
     (`pwsh tools/taom-src.ps1 path <Type>`): the model does not see the engine, so it can call a
     member that is `internal` or does not exist.
   - Run the suite yourself (`dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId=`), give
     Codex the diff, the changed files in full and the callers it needs in a new folder for a blind
     review (without the last three `-c` flags: a folder without `.codex/config.toml` has no such servers), and run the `/deep-review` gate before any commit. An empty
     Codex list does not prove the diff clean. Give Grok the same folder for a second blind review
     (`--cwd <folder>`, the prompt path relative to it; outside git the dispatcher cannot see a changed file), and check each of its findings under phase 4.

   Git stays with Claude, on the maintainer's word.
9. **Record.** Report which model did what, what was wrong, and what you used. Write the outcome of
   each ledger decision. A model that was wrong in a way a packet could prevent: add the line to
   this skill or its reference. Release the claim at the end.
