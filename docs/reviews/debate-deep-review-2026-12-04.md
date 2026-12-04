# Debate: the deep review process of the review-refresh package, 2026-12-04

The maintainer asked for a debate of the handover package (`tools/review_refresh_kit/handover/`, exported to
`review-refresh-handover-2026-12-03`): every outside model attacks its concepts and must offer better ones, and the end state is the
most fully worked-out deep review process we can get. Method: `/debate`. Facts, plans, scripts, the four answers and the blind
reviews are in the gitignored `docs/reviews/raw/debate-deep-review-2026-12-04/` of the desktop checkout; the packet is
`docs/reviews/raw/debate-deep-review.prompt.md`.

## The question

The package claims that a refresh makes the review better. The proof was 2 replay cases, one run of the old checklist against up to
two of the new one, judged by a regex over the whole answer. How should the review run, and how should it learn, so that a change to it
is judged by numbers that mean something?

## Plans and answers

- Plan 1 (this session) and plan 2 (a fresh `architect` that never saw plan 1) were the same idea: a ledger of every finding, escape
  records, held-out and clean cases, repeated runs. They became plan A. Plan B was the strongest different lever of the two lists: spend
  the runs on a second model in each review, and keep the refresh light.
- Gemini 4 Neon (319 s), Codex gpt-6-astra (high), Kimi k3.1-pro and Grok 4.7 (705 s) answered. All four answers were complete.

## The numbers

**Replay decision rules** (`sim.py`, exact sums or a seeded Monte Carlo; each run finds the defect with a fixed chance; runs
independent; the judge never errs). "better" is the chance that the rule reports the new text as better, "worse" the chance that it
stops the run as a loss. The script reproduces the boundary cases (`check()`), and the bootstrap rows use 2,000 to 4,000 trials.

| Rule | Runs per changed checklist | Equal texts, 0.5: better / worse | Real loss 0.5 to 0.2: worse | Real gain 0.2 to 0.5: better |
|---|---|---|---|---|
| Today (old 1 try, new 2) | up to 6 | 0.375 / 0.125 | 0.320 | 0.600 |
| Plan A (8 x 3, pooled margin 3, 3/3 to 0/3 stops) | 48 | 0.153 / 0.225 | 0.893 | 0.877 |
| Plan 2's own rule (stop at any pooled drop) | 48 | 0.273 / 0.581 | 0.989 | 0.880 |
| Kimi (any pooled drop or 3/3 to 0/3 stops) | 48 | 0 / 0.47 | 0.98 | not claimed |
| Gemini (trigger case >= 2/3, 3 held-out cases) | 36 | 0 / 0.07 | 0.20 | not claimed |
| Grok (4 x 4, margin 3, 3/4 to 0/4 stops) | 32 | 0 / 0.15 | 0.74 | not claimed |
| Codex (case bootstrap, +-10 points, 95 % interval) at 8 x 3 | 48 | 0.05 / 0.05 | 0.64 | 0.63 |
| The same at 4 x 3 | 24 | 0.06 / 0.07 | 0.46 | 0.46 |
| The same at 2 x 3 | 12 | 0.12 / 0.11 | 0.42 | 0.43 |

With equal texts and 6 cases under today's rule, at least one case reports "better" in 94 % of refreshes.

**Two runs joined** (`union.py`: the benchmark series of 2026-12-02, real packet, 16 verified problems, 5 runs per model, scored by
`tools/review_bench.py`'s matcher; it reproduces the published single-run means 5.0, 6.2, 5.2, 2.4 and 3.2). Mean distinct verified
problems of two runs: Claude + Codex 8.24, Codex + Codex 8.10, Claude + Gemini 6.80, Claude + Claude 6.70, one Claude run 5.00. One
change, labels written from these models' findings: a direction, not a measurement of other kinds of change.

## Claims checked

Every claim used below was read in the file. Wrong or overstated:

- Grok: "the exported tier table still ships the failure" of the cost lens. WRONG: `starter/skill.md:26` runs runtime-cost in tier 1's
  first wave, as TAOM's skill does since 2026-12-03. True parts: design-and-standards is in no tier row, and the tier is prose.
- Grok: `starter/checklists/runtime-cost.md:16` is the allocation rule. WRONG line (16 is "Read the body"); the rule is item 6. Its
  deletion rests on TAOM's 0.12 % garbage-collection figure, which does not hold for every adopter: refused.
- Gemini and Plan B's union argument: Codex's point holds. Codex + Codex (8.10) nearly equals Claude + Codex (8.24), so the gain
  comes from the second reviewer's strength on that change, not from a different family as such.

Confirmed and new to this session:

- The career case can count a restated question as a find: lens 5 check 5g asks whether "a migration or a repair run for every record
  ..., or only for the player", the case's pattern matches that sentence, and its `redact` list is empty (Gemini, Grok).
- A regex list over the whole answer lets a file name in one finding and a mechanism word in another count as one find (Gemini).
- The refresh executes tests and check scripts that the unattended editor wrote, with the user's logins, before a person reads them
  (`HANDOVER.md:184-185`, TAOM's `also_editable` holds `TAOM.Tests/**/*.cs` and `tools/check_*.py`). All four answers raised it.
- After a repair round the critic does not run again; a configured outside critic that answers nothing is a note (`review_refresh.py:
  671-679`). The repair prompt lets the editor dismiss a critic finding (`repair.md`, item 3).
- The editor writes the record, its summary included, before the replay runs (`review_refresh.py:587-600`); `HANDOVER.md:205` asks
  for a case that the old text missed, so a refresh is pushed toward that result (Grok).
- "One quoted line that refutes it ends it" (`HANDOVER.md:167`) drops a finding on one guarded caller of several, and nothing checks
  that the quote is in the file (Codex, Grok).
- "A class that two readers found on their own is strong" (`editor.md:26`): both read the same records (Codex).
- "Cut text that no record ever used" (`editor.md:34`) deletes checks of a checklist that never ran (Codex, Grok, Kimi).
- The starter reviewer has Bash (`starter/agent.md:4`), so read-only is an instruction, not a tool limit (Grok).
- The silenced-test pattern sees removed test methods and added skips, not removed assertions inside a test (Gemini).

## Decision

The process the package ships from now on. Undo: revert the build commit; the package export then returns to the version of
2026-12-03.

**One change, from scope to merged fix** (`starter/skill.md`, `starter/agent.md`):

1. Scope as today, frozen at a base and a head.
2. Gates. A gate that is red on the base too is a baseline failure: it is recorded and the review goes on. A gate that the change turns
   red is fixed before any reviewer starts (Codex).
3. Routing by a script: `tools/review_route.py` reads `routing.toml`, prints the tier and the checklists with the rule that chose each.
   A path no rule names is tier 1; tier 3 needs every file to match a documentation rule (Codex, Gemini, Kimi, Grok, plan 2).
4. One reviewer per routed checklist and, at tier 1 and 2, one whole-change reviewer with no checklist, blind, whose model is a
   configured value chosen by a measured joined gain (Codex, Kimi, Gemini, Grok, plan B). Reviewers get Read, Grep and Glob only.
   Each finding names a stable check id (`DF-4`) or `whole`.
5. Every CRITICAL, HIGH and MEDIUM goes, in batches of at most eight, to one fresh verifier (another model family when configured)
   that answers CONFIRMED (with the trigger and the path), REFUTED (with a quote that covers every route the finding names) or
   UNVERIFIED. `tools/review_quote_check.py` checks each quote word for word in its file; a failed quote voids the verdict and the
   finding stands. An UNVERIFIED CRITICAL or HIGH blocks the merge until a test or a person settles it (Codex, Grok, Gemini, Kimi).
6. Fix with a test that fails first; the fix of a severe finding is read once more by the checklist that found it (Grok, Gemini).
7. `tools/review_ledger.py add` appends one line per review to `docs/reviews/ledger/<yyyy-mm>.jsonl` (all five sources).
8. An escape (a defect found after its change passed review) gets a small `docs/reviews/escapes/<date>-<slug>.toml` that a person
   commits: introducing and fixing commit, files, severity, mechanism, reached_user, review id or `unknown`, `exposed` (did the
   checklist that should have found it run), `should_have` (a check id, `new-mechanism` or `unknown`). It replaces the prose "why each
   checklist missed this" as the refresh's input (all five).

**The refresh** (`tools/review_refresh.py`, the kit prompts):

1. Due at `due.escapes` new escape files, or at one CRITICAL escape that reached a user, or after `due.days` with at least one;
   record counts stay an optional fallback (all four).
2. The pack adds the escapes and the ledger statistics per check. Readers count an incident once (Codex).
3. The editor changes the checks of at most one checklist in substance, plus routing, gates and name corrections anywhere (Grok, Kimi,
   Codex, Gemini). It cannot write or read the cases. A deleted check names what replaces it (Grok, Codex).
4. Model-written code runs only as `gate.untrusted` allows: `stop` (the package default), `draft` (a draft pull request; the CI runs
   it), or `run` (today's behaviour) (all four).
5. After a repair round the critic reads the final diff once more; a CRITICAL or HIGH then stops the run for a person. A configured
   outside critic that answers nothing stops the run (Gemini, Codex, Kimi).
6. Replay: the same number of runs for both texts (`replay.runs`, 3). With 4 or more cases for a changed checklist, a case-level
   bootstrap gives better, worse or inconclusive (worse stops the run); with 1 to 3 cases only a case that falls from 3/3 to 0/3 stops
   it, and the verdict is "too few cases". (Changed after `/deep-review`: at any number of cases, a case that the old text found and
   the new text never finds is `worse`, the rule of the gate that this one replaced; see "Build".) Each case also runs once per text on its fix commit (`fixed`); the run stops when the new text
   reports the fixed defect there at least twice more often than the old one. A case counts as found only when one finding block names
   one of its files and matches its pattern; `not_samples` hold wrong answers that must not count. The script, not the editor, writes the
   record's replay section and the verdict line of the summary (Codex, Grok, Gemini, Kimi, plans A and 2).
7. A leak gate stops the run when the new checklist text holds a case's `redact` string or a `samples` line (plan 2, Grok).
8. The silenced-test pattern of the example configuration also catches removed assertions (Gemini).

## Refused, and why

- Atomic YAML rules assembled per diff (Gemini, Kimi, Codex): stable check ids in the markdown checklists give the same per-check
  attribution without a rule engine for the adopter.
- A model judge for replays (plan A, Gemini, Codex, Kimi): a judge also errs (the benchmark's debate round corrected two of six
  verdicts), and a script judge per finding block with tested samples is deterministic and free.
- Backfilling 775 records with headers by models (plan 2): the accuracy cannot be checked from 30 rows (Codex, Grok); escape files start
  clean.
- Shadow promotion over 30 live reviews (Kimi) and a 154-call experiment with human checks of 20 % (Codex): the cost is out of
  proportion to a refresh every few weeks; the ledger and the escapes after a merge show the effect, and a revert is one commit.
- Deleting the repair round (Grok): without it every red gate ends a run; a second critic pass closes the gap it named.
- Taking lessons away from reviewers (Grok): no measurement shows that they prime a review; the ledger can test it later.
- Switching TAOM's outside reviewer from Gemini to Codex on the union table (plan B): one change of tier 2 with labels from these
  models; `review-benchmark.md` asks for a measured series first.

## Dead ends

- A per-case stop rule at 3 runs each: it stops equal texts in 34 % of runs (`sim.py`, `k3`).
- Any stop on a pooled drop (plan 2, Kimi): 47 to 58 % false stops on equal texts.
- "Clean" negative cases as commits with no report for 60 days (plan A): unverified code, and a better checklist that finds a real
  latent defect there would be punished (Gemini, Codex, Kimi, Grok). The fix commit of each case is the verified negative.

## Build (#1736)

Gemini wrote the build as two diffs, the tests first and then the code. Claude applied them, saw the new tests fail, then pass.
Claude then changed three parts of Gemini's code: the second critic pass read a quoted HIGH in a checklist line as a finding (only
the severity that starts a finding counts now), the leak gate stopped on text that a person had written before (it now stops only
when a change adds such text), and a repair could dispute a finding with no stop (a `## Disputed` section now stops the run). The
line numbers in Gemini's two case files did not exist at those commits; Claude replaced them with lines read by `git show`.

Codex and Grok each reviewed the diff blind, with no word of the builder's view. Claude read the code behind each claim.

| Reviewer | Findings | Confirmed and fixed | Not applied | Refuted or by design |
|---|---|---|---|---|
| Codex | 29 | 27 (F1 to F5, F7 to F25, F27 to F29; F8 in part) | F6, F26 | F8 in part |
| Grok | 10 | 9 (G1 to G6, G8 to G10; G1, G2, G3 and G9 are Codex F5, F13, F11 and F20; G5 after the lenses) | G7 (Codex F6) | none |

- The worst ones: a resumed critic stage could publish code that never passed the gates (F1); an outside critic's cut or old
  answer could approve a run (F3, F4); a report that said `FINDINGS: none` and then listed a HIGH was read as clean (F5, G1); the
  replay compared with a trunk that had moved while a stopped run waited (F2).
- F8: the leak gate counts on purpose (a person's old text may stay, decision d-20261204155026-3d8a). The valid part: the
  replay hid the `redact` strings of such text, not its sample lines. It hides both now (d-20261204164023-58bb).
- G4: a guess written as a question counted as a found case once it named a case file. A line that ends with `?` counts for
  nothing now, and each shipped case has such a question in `not_samples`.
- G5: an edited escape counts as new. Claude first kept it, because the spec counts escapes "like new records"
  (d-20261204164027-cb99). Both `/deep-review` lenses then showed the cost: `escape.example.toml` asks a person to fill in the
  `fixed` commit later, and each such edit put the escape back into the pack. Escapes now count only when added; that decision is
  marked reversed.
- Not applied: F6 and G7, a sandbox for an outside critic when hidden cases exist. It is a guard for a security case, so it waits
  for the maintainer; TAOM sets no `hidden_dir`, and the handover tells an adopter to sandbox the outside critic. F26 (test
  fixtures that break on a temporary folder with a space in its path) is older than this change.

The `/deep-review` gate then ran at tier 2 with the Data flow and Tooling lenses. They found 2 HIGH, 12 MEDIUM and 17 LOW
findings, all fixed except four LOW ones; the [RCA](rca-review-refresh-v2-2026-12-04.md) lists them. The two HIGH: a stop that is
a verdict (a severe second critic pass, a `worse` replay, a dispute) was asked again on the next scheduled night, so a new model
sample could let the change through; and the quote check skipped a made-up `QUOTE` line in a list or in backticks, the form the
brief itself shows. One MEDIUM was Claude's own: the new replay verdict refused less than the gate it replaced, so that gate's
rule is now a floor (d-20261204173657-7b4e).

The two HIGH called a second wave (Runtime cost, Completeness, Design), and Codex re-reviewed the fixes blind. Both HIGH came
back in forms the first fixes missed: a verdict held only through the attempt counter, so the 7-day pause between scheduled runs
ended the hold; and a made-up quote still passed when bold or code marks broke the look-alike pattern. Seven MEDIUM and seven LOW
findings came with them, among them replay prompts whose paths named the case (and so the defect) and replay answers that a stop
threw away. All are fixed; three proposals were not applied, each with its reason in the RCA. After the fixes, 40 fix lines of
all rounds were broken on purpose, one at a time, and a test failed for each.

The two suites of the review tools pass: 235 tests, one skipped (`python -m unittest tools.tests.test_review_tools
tools.tests.test_review_refresh`). The skipped test reads TAOM's own `.claude/skills/deep-review/routing.toml`, which comes with
the first follow-up below.

## Follow-ups

- TAOM's own `/deep-review` takes the per-change steps 2 to 8 (its outside pass, cross-exam and lenses differ): a separate change.
- A random audit of reviewed changes each month (Codex, Kimi) gives escapes a denominator.
- A union series of the reviewer benchmark on changes of other kinds (a save migration, a hot path) before the outside reviewer changes.
- A sandbox for an outside critic when `replay.hidden_dir` is set (Codex F6, Grok G7): the maintainer's decision.
- The refresh tests find the draft and the lens by `\S+`, so a temporary folder with a space in its path breaks them (Codex F26).
- Decided on the maintainer's word (2026-12-04): `gate_policy.untrusted` for TAOM is `draft`, and
  `run --overrule REASON` goes on past a verdict that a person judges false, as a draft pull request.
- The Codex blind review of that change found these, not fixed there: before code it predates, `gave_up()` writes run state
  before the lock and in a dry run (F3); the critic's diff file is written in text mode, so CRLF lines double on Windows (F7);
  `claude.read_commands` does not quote a root path with spaces (F8); two tests cannot fail as written
  (`test_m10_a_draft_left_by_a_stopped_round_is_not_adopted_later`, F10; `test_h1_a_checkout_that_cannot_be_removed_is_no_stop`,
  F11). All five are fixed in #1752.
  Not applied (#1753 asks for that decision):
  a race of two overrules at once (F1: the second must stall for the first's whole run between its check
  and the lock) and a run started under `run` that publishes after the policy changes (F6: no TAOM run exists).
- The Grok blind review of the same change: the publish commit runs the git hooks, and the commit-msg hook runs the
  worktree's `tools/check_commit_msg.py`, which `tools/check_*.py` let the editor change, so under `draft` model code
  could still run there (fixed: each script a hook runs, or imports from `tools/`, is locked, and a test walks the hooks).
  Two doc sentences were wrong (fixed). Wrong: the help test passes on the docstring alone (without the argument it is red).
  Not applied: a checkout folder left without its `.git` file (the run stops at its next git call, overrule or not); a pull
  request a person opened by hand while a verdict waits stays ready; `status` offers `--overrule` for a wait recorded before
  this version, which the command refuses with a pointer to `run --now`.
- No TAOM tool writes an escape file yet; until one does, a person writes it from `handover/escape.example.toml`.
- Not applied from the second wave: parallel replay runs and one checkout for the decoy (Lens 3), one `git status -z` parse
  (Lens 6). The first waits for a measured replay time.
- The traps the answers named, which no number here shows: guards that hide broken invariants (Gemini), a review that changes the
  records it is judged by (Codex), and instrumentation that changes what authors submit (Kimi).
