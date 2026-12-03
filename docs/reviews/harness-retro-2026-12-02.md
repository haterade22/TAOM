# Harness retro, 2026-12-02

Run on Mike's word (claim `harness-retro`, branch `docs/harness-retro-2026-12-02`, a sibling worktree).
Five proposals were presented. Mike approved all five on 2026-12-02 and left the choices inside them to the
session. They are applied on the branch; what was done differs from the proposal only where the text under
the table says so.

## Window and coverage

- **Window:** 2026-11-25 to 2026-12-02. `python tools/harness_retro.py`: 41 main sessions, 1,734
  subagent transcripts, 2,490,666 records, 6 parse failures, 832 compactions (59, 1,029, 842,889, 6 and
  172 last window). This retro's own session (`4f6ba667`) is inside the window and was not excluded.
- **Where the work was:** three sessions of asset work on kits and chariots (`36836af8`, `b8435c17`,
  `286e7781`) hold most of the subagent requests. Many counts below follow from their long agent runs.
- **Claude Code versions seen:** 2.1.330 (3 sessions), 2.1.331 (5), 2.1.332 (39). The newest version a
  fact in `.claude/rules/harness-*.md` names is 2.1.322.
- **Extra scans, mine, read-only:** every cancelled hook with its time after the tool call; every
  `check-bash-length` deny by agent type; what an agent did in the four calls after a refused
  `TaskStop`; the interpreter flags behind each missing-module error; hook run time per Bash call;
  the size and the source cards of the note that the compaction hook prints.
- **Reviewer accuracy** (`python tools/analyze_reviews.py --summary --no-plot`): 94 reviews, 338 real
  bugs, 26 false positives, 50 misses. Lens yield reads 553 findings from 34 of 747 RCA files.

## Signals

**Hooks killed or cancelled.** The machine was under heavy load from 2026-11-26 to 2026-11-30.

| Event | Registered limit | Killed at the limit | Notes |
|---|---|---|---|
| SessionStart | 10 s (`point-worktree-rules.sh` 5 s) | 19 | `session-start.sh` 14, `upstream-watch.sh` 2, `detect-docs-gaps.sh` 1, `point-worktree-rules.sh` 1, one unnamed |
| Stop | 10 s | 10 | `check-verification-evidence.sh`; 10.1 to 14.3 s |
| SubagentStart | 10 s | 6 | `log-agent.sh`, a log only |
| PreToolUse | 30 s | 27 | 23 of them in one stall, 2026-11-30 00:07 to 00:08 UTC |
| PreToolUse, `block-trunk-edit.sh` | 10 s | 2 | Both on 2026-11-25, before its limit went to 30 s |
| PostToolUse and PostToolUseFailure | 5 s (`check-polearm-shield-parity.sh` 20 s) | 436 cancelled | Write 187, Edit 151, Bash 80, Read 13, others 5; 170 transcripts in 13 sessions; 3 last window |

The PostToolUse records carry neither the hook's name nor a timed-out mark. Each of the 433 I could pair
with its call was cancelled 5.5 s or more after the call started, and the 13 on Read, a tool with almost
no run time of its own, at 6.1 s in the middle. That fits a kill at 5 s; it is an inference. What such a
kill loses: the note that names the path rules, the session's edit record, and the mark that a build
or test ran (13 of the 80 Bash cancels were on a build or test command). I looked for a Stop block
caused by a lost mark in two sessions and proved none.

**Hook denies and blocks.**

| Signal | Count | Sessions | Notes |
|---|---|---|---|
| `check-bash-length` denies | 355 (311 plus 44 under another label) | 12 | 70 in 12 last window. 271 transcripts; 84 were a repeat inside one transcript |
| by agent | `implementer` 132, `kitbash-architect` 86, `architect` 59, main 26, others 52 | | `deep-reviewer` 0 in 287 transcripts |
| `check-commit-subject-version` 9, `validate-push` 6, `block-trunk-edit` 5, `check-moduledata-validation` 4, `config-protection` 3, `check-doc-config-drift` 2, `block-no-verify` 1 | 30 | 1 to 5 each | |
| `check-verification-evidence` Stop blocks | 20 | 9 | 25 in 17 last window |
| `check-subagent-verification` blocks | 1 | 1 | |
| No fires | `check-claude-files-tracked` | | A guard for a rare event; keep |

**Tools an agent does not have.** `TaskStop` was refused 70 times in 31 transcripts (22 in 3 sessions last
window): `kitbash-architect` 41, `implementer` 27, `architect` 1, `deep-reviewer` 1. Their definitions
list `Monitor` and a shell that starts background jobs, and no tool to end one. In 18 of the 70 cases the
agent then killed a process by its number within four calls. Agents with every tool used `TaskStop` with
success 72 times (`general-purpose` 55, workflow agents 17), so it works inside a subagent.
`Write` was refused to `architect` 34 times in 33 transcripts, on 24 `.py`, 8 `.md` and 2 `.sh` files.
The same agent type met the Bash length gate 59 times in 50 of its 188 transcripts.

**Rule delivery by checkout.**

| Where | Kind | Transcripts | A path rule loaded | Hook named rules | Read a rule file |
|---|---|---|---|---|---|
| Main checkout only | main sessions | 4 | 4 | 0 | 1 |
| Main checkout only | subagents | 63 | 36 | 0 | 6 |
| Sibling worktree only | main sessions | 4 | 1 | 2 | 1 |
| Sibling worktree only | subagents | 676 | 1 | 359 | 190 |
| Both | main sessions | 24 | 23 | 23 | 14 |
| Both | subagents | 69 | 17 | 53 | 23 |

Last window, 26 of 292 subagents that worked only in a worktree read a rule file (9%); now 190 of 676
(28%). My scan also counts a rule read through the shell: of 414 subagents the hook named rules to, 256
read at least one (62%). By type: `feature-builder` 35 of 36, `architect` 29 of 35, `implementer` 33 of
50, workflow agents 73 of 110, `general-purpose` 19 of 29, `deep-reviewer` 64 of 150.

**The note after a compaction.** `session-start.sh` prints the "Dead ends" of every memory card edited in
the last two days. 700 of these notes went to subagents and 120 to main sessions, about 8,400 characters
at the median. The chariot card was in all 820, also in the sessions on Rivendell and on the Erebor gate.
22 notes (9 main, 13 subagent) were over the harness limit and arrived as a 2 KB preview.

**Tool errors.** All 20 top signatures recur in three or more sessions. Missing Python modules: 43 errors
(`numpy` 25, `PIL` 13), and 30 of them, in 4 sessions, came from `python -I`. That flag hides the
user's own package folder, the only place where `numpy`, `Pillow` and `scipy` were installed on this
machine. I ran the forms before the install recorded under Proposals: `python -c "import numpy"` worked,
`python -I -c "import numpy"` failed and `python -P -E -c "import numpy"` worked. The kit handover docs of
three kingdoms each carry this trap.
Edit "File has not been read yet" fell from 40 in 13 sessions to 16 in 8. After a compaction the plain
error rate is 1.5% against 1.0% before (1.2% and 0.8% last window).

**Runaways and corrections.** Seven runaway runs of three or four, one of them the harness refusing
`SubagentHandback` outside auto mode (`286e7781`; also seen last window). Nine messages were counted as
corrections, in six sessions. Four were art or data direction (`36836af8` twice, `b8435c17` twice), one
was a scope choice (`da86be63`), one stopped a loop (`36836af8`) and one was no correction (`41b50ed0`).
Two were about process: merge, do not open a PR (`20f074ed`, 12-02), and no Codex run while its usage was
needed elsewhere (`26af10b5`, 11-27). Neither repeats.

**Banners against the skills they name** (sessions printing, invocations, sessions that ran the command):
GAME VERSION DRIFT 0, 0, 0; ARMORY ART DRIFT 5, 2, 3 (33, 3, 4 last window, before the banner printed once
per drift state); UPSTREAM AHEAD 1, 0, 0; HARNESS RETRO DUE 8, 2, 2.

**Usage.** Skills: `verify` 27, `deep-review` 26, `issue` 17, `localize` 7, `adopt-external` 6. No
invocation: `audit-rule-reach`, `blender-asset`, `channel-sync`, `coop-upstream`, `delete-comment`,
`engine-bump`, `freeze`, `groom-hair`, `improve`, `manage`, `security-scan`, `ship`, `unfreeze`,
`upstream-review`. Spawns by type: `deep-reviewer` 220, `kitbash-architect` 200, `implementer` 94,
`architect` 53, `general-purpose` 34.

**Memory.** `MEMORY.md` is 9,423 B and 66 lines against the cap of 4 KB and 40 lines (7,081 B and 41 lines
last window). `python tools/memory_audit.py` keeps 29 of 29 in-flight cards: each has open or unpushed
work. Those lines alone take 3,959 B. The 34 machine-local lines take 5,279 B. 88 feature cards are older
than 21 days (9 last window); most share one age, 28 days, so one bulk write on 11-04 crossed the line.

**Cost at list prices** (a proxy; 15,502 requests on `claude-fable-5-2` have no list price and count as $0).

| Measure | 2026-11-17 to 11-25 | 2026-11-25 to 12-02 | #1078 target |
|---|---|---|---|
| Total | $3,876.85 | $14,565.30 | |
| Spend share, `kitbash-architect` | no such agent | 38.4% | |
| Spend share, `implementer` | 41.3% | 25.9% | |
| Spend share, `general-purpose` | not recorded | 14.0% | |
| Spend share, `deep-reviewer` | 21.5% | 3.2% | |
| Spend share, main session | 17.8% | 4.3% | |
| Main session mean context | 350,102 tokens | 414,638 | under 300,000: not met |
| Main cache rebuilds after an idle hour | 68, mean 282,335 | 62, mean 285,760 | |
| Subagent cache rebuilds, idle 5 min to 1 h | not recorded | 499, mean 254,405, $561.32 | |
| `deep-reviewer` tool calls per request | 1.18 | 1.13 | 1.6 or more: not met |
| Requests per lens, median | 28 | 33 | under 60: met |
| Cost per lens, median | $1.35 | $1.64 | |
| Review runs | 96 runs, 407 lenses | 61 runs, 249 lenses; 3 lenses at the median, 7 at p90, 29 at most | |
| Cost per review run | $5.34 median, $20.95 p90 | $5.09 median, $13.73 p90, $64.31 at most | |

Cache read is 98.1% of input over 192,665 requests, with 842 cache breaks.

**Token growth** (share of cache creation plus output): `general-purpose` on Opus went from 1.8% to 12.6%.
22 of its 24 Opus spawns are armour and cart work of one session (`b8435c17`), each with a named model.
**Model overrides:** `implementer` is defined `sonnet` and ran 24,639 requests on Opus (10,286 last
window): 12,841 in workflows of `36836af8`, 11,756 in spawns of `b8435c17`. `feature-builder` ran 1,430 on
Opus; `kitbash-architect`, defined `opus`, ran 3,556 on Sonnet.

**Hook run time, a first baseline.** The transcripts hold 1,007,411 PreToolUse runs for 143,915 Bash calls.
The slowest gate of a call took 132 ms at the median, 762 ms at p90, 353 ms on average, 14.1 hours in
total over all parallel agents. 4.2% of the commands held the word `git`.

**Tool output size** (section 9): 545,463,110 characters (197,443,196 last window). Bash 53.1%, Read 42.7%,
Grep 1.9%.

| Shell family | Results | Chars | Share of all output | Share of shell |
|---|---|---|---|---|
| `sed` | 13,439 | 51,551,728 | 9.4% | 17.7% |
| `grep` | 24,510 | 49,214,587 | 9.0% | 16.9% |
| `python` | 30,845 | 47,202,791 | 8.6% | 16.2% |
| `cat` | 13,860 | 36,319,938 | 6.7% | 12.5% |
| `ls` | 9,426 | 20,617,505 | 3.8% | 7.1% |
| `echo` | 1,996 | 7,218,274 | 1.3% | 2.5% |
| `wc` | 1,821 | 6,663,148 | 1.2% | 2.3% |
| `git diff` | 868 | 4,312,865 | 0.8% | 1.5% |

| Growth since 2026-11-25 | Then | Now | Grew by |
|---|---|---|---|
| `python` | 4.5% | 8.6% | 4.2 points |

No file grew by 2 points of Read output. The most read file is a Rivendell survey outside the repository
(172 reads, 69 whole, 2.1% of Read). The `python` growth goes with the mesh and render scripts of the
asset sessions; its mean result is 1,530 characters, below `sed` and `cat`.

**Files two sessions edited within 24 hours:** none of 15,710 (none of 5,070 last window). The measure
keys a file by its path, so one file changed in two worktrees does not count.

## Verdicts

| Change | Observed | Verdict |
|---|---|---|
| `point-worktree-rules.sh` (last retro P1, `0e92a28f9`, on trunk 11-26) | Subagents in a worktree that read a rule file: 9% to 28%; 62% of those the hook named rules to read one. Live notes now proven. Some notes were lost to the 5 s limit | helped; six days old, but the situation it targets occurred 676 times |
| `block-trunk-edit.sh` at 30 s (last retro P2) | Kills: 2 on 11-25 at 10 s; after the change 1 named, in a 33 s stall | helped |
| Armory banner once per drift state, drift check in `/game-run` (last retro P3) | Sessions printing 33 to 5, invocations 3 to 2 | helped: the noise fell and the audit still ran |
| Harness debloat (last retro P4, `7217b7336`, `ce12141e2`, 11-26) | No signal isolates it; the work of the window is different | too early |
| Stop reminder per session (11-13, narrowed 11-17) | 25 blocks in 17 sessions to 20 in 9 | helped |
| RCA only for CRITICAL, HIGH, player-reached or repeat causes (11-17) | RCA files per window: 36 to 13, with 61 review runs against 96 | helped, partly confounded with less review work |
| UPSTREAM AHEAD at most once in seven days (11-17) | One session printed it; no invocation, third window | helped on noise. The skill has no use in three windows: a question for Mike, not a defect |
| `deep-reviewer` at the session's effort (11-18) | Cost per lens $1.35 to $1.64, requests 28 to 33 | helped against the $2.99 before it; flat since. The batching target (1.6 calls per request) is missed for a third window |
| `MEMORY.md` limit warning (`3ea14a730`) | 5,476 B, 7,081 B, 9,423 B over three retros, and the audit tool it names finds no card to delete | no observed effect, third retro: P5 |
| Memory audit tool (`20a1b9786`, 11-18) | 29 of 29 kept | no observed effect, second retro: P5 |
| `check-bash-length.sh` (10-21) | 355 denies in 271 transcripts, each one a command the Bash tool would have cut | helped. Growth follows script work. `deep-reviewer`, whose definition gives the split recipe, had none |
| Manager session (11-18) | `/manage` 0 invocations (3 last window) | too early |
| `/issue` searches closed issues (`c6d55878a`, `502e8c336`) | 17 invocations, no duplicate issue reported in the window | no observed effect (no signal measures it) |
| PR checks and batch merge (`8b9cc1f74`, `357dda88c`, 11-22) | `/review-outside-pr` used 3 times | too early |
| ADR-009 ratchet (`7d6c226ac`, `673bf8dff`, 11-20) | `/delete-comment` 0 invocations; the ratchet test ran with each full suite | a guard; keep |
| Work claims (11-13) | No shared edit, no wrong-session message | helped, confounded with worktrees |
| `kitbash-architect` (`52d052523`), Gemini reviewer, decision ledger, `/marshal`, push judge fixes, exits for rules (11-26 to 12-01) | Younger than seven days | too early |
| `check-claude-files-tracked`, `block-no-verify`, `validate-push` | 0, 1 and 6 denies | guards; keep |

## Proposals

| # | Proposal | Evidence | Form | Decision |
|---|---|---|---|---|
| P1 | Register the Stop, SubagentStop, SessionStart and PostToolUse hooks at 30 s, the value of the PreToolUse gates. Their inner time budgets stay as they are | 10 Stop and 19 SessionStart kills, and 436 PostToolUse cancels (3 last window) in 170 transcripts. Last retro's same change to `block-trunk-edit.sh` cut its kills | settings | approved 2026-12-02 (Mike) |
| P2 | Add `TaskStop` to the tools of `implementer`, `kitbash-architect` and `feature-builder` | 70 refusals in 31 transcripts; 18 were followed by a kill by process number. The tool worked 72 times for agents that have it | three agent definitions | approved 2026-12-02 (Mike) |
| P3 | Add `Write` to the tools of `architect`, for scripts and reports in the scratchpad or where the brief says | 34 refusals in 33 transcripts and 59 length denies in 50. CLAUDE.md tells every agent to write scripts with `Write`, and this one cannot | one agent definition | approved 2026-12-02 (Mike) |
| P4 | The compaction hook prints no "Dead ends" note to a subagent, and cuts each line to 200 characters for a main session | 700 notes of about 8,400 characters to subagents, all with another job's card; 22 notes arrived cut | hook, less output | approved 2026-12-02 (Mike) |
| P5 | Remove the `MEMORY.md` size line from the session start; keep the numbers in this retro's report. Fold the art feedback cards of the index under one line | Printed at every start for three windows while the index grew each time; its own tool finds nothing to delete; 29 live cards fill the 4 KB alone | deletion | approved 2026-12-02 (Mike) |

Applied on the branch on 2026-12-02:

- **P1:** 13 registrations in `.claude/settings.json` went to 30 s, the PostToolUseFailure copy of
  `mark-verification-run.sh` included. `log-agent.sh` (SubagentStart) stays at 10 s, because it only writes a
  log line. `tools/test_hooks.sh` 2a fails on a new registration under 30 s.
- **P2:** `TaskStop` is in the three definitions. On this machine it can leave the shell script that a job
  started running (seen again during this retro), so `implementer` and `kitbash-architect` also say to check,
  and to stop only a process known to be their own.
- **P3:** `architect` has `Write`, with one sentence that limits it to its own scripts and reports.
- **P4:** a compaction inside a subagent prints nothing at all. The proposal named only the "Dead ends" note.
  The claim list went too: the main session holds the claims, and a subagent never got that list at its
  start. For a main session a line is cut at 200 characters and the list stops at 5,500; a real note
  measured 8,773 bytes with the claims. That the payload carries `agent_id` was read in the installed 2.1.334
  client and is now in `harness-facts.md`. Four new rows and one extended loop in `tools/test_hooks.sh` (7n
  and the claims rows).
- **P5:** the size line is gone from `session-start.sh`, with its test rows. ADR-011's limits stand, and
  `tools/context_budget_scan.sh`, `tools/memory_audit.py` and this retro's miner still report the numbers. On
  the machine, 15 art and asset lines moved word for word into `art-index.md`, which `MEMORY.md` names
  in one line with the work that must read it: 68 lines and 9,602 B became 54 lines and 7,246 B.

Added on Mike's second word of the same day, to go on with every recommendation:

- **`point-worktree-rules.sh` at a subagent's compaction.** It deleted the main session's state file, not the
  subagent's. The main session was then told its rules again, and the subagent, which had lost the rule text,
  was not. 711 of the window's 832 compactions were in subagents. It now deletes the file of the context
  that compacted; two new rows in `tools/test_hooks.sh` 7r.
- **Gitleaks baseline.** `/security-scan` after the settings change found 8 new matches in the history of
  2026-11-14 to 2026-11-29. Each line was read and none is a secret; `.gitleaksignore` names them.
- **Decision review:** [decision-review-2026-12-02.md](decision-review-2026-12-02.md). Eight cards, judged by the
  session on Mike's word; one changed a trap row.
- **Python packages for all users**, installed at Mike's request: `numpy` 2.3.4, `Pillow` 12.1.1 and `scipy`
  1.16.3 are now in the `site-packages` folder of the Python install itself. `python -I` imports all three
  from there, and `python -I -m pip check` finds no broken requirement. Plain `python` still loads the copies
  in the user's own folder, at the same versions, so an upgrade must change both.

**Considered and not proposed:**

- **One dispatcher for the ten gates on each Bash call, or the `if` field.** It could save part of the 14.1
  hours of wait, but that is spread over many parallel agents, and a wrong filter disables a safety gate in
  silence. `harness-facts.md` defers the `if` form until each gate has its own proof. The numbers above are
  the baseline. Decision record `d-20261202173120-bdaf`.
- **More text about long Bash commands.** The rule is written and the gate answers each attempt.
- **A rule that makes `deep-reviewer` read the rules the hook names.** 64 of 150 did. A lens gets its
  criteria from its prompt, and nothing in the window ties a missed bug to an unread rule.
- **The Opus `implementer` and `general-purpose` requests.** The main session named the model each time,
  under the standing word of 2026-11-05.
- **A longer cache lifetime for subagents.** Rebuilds after 5 to 60 idle minutes cost $561, 3.9% of the
  window; a longer lifetime makes every cache write dearer.

## Owed items, worked off the same evening

Mike asked for the rest of the owed list the same day. Decision records: `d-20261202232002-89d6`,
`d-20261202231953-9a59`, `d-20261202231953-0fb4` and `d-20261202231953-37cd`.

- **Live proof of P2 and P3:** done after the merge, in fresh headless sessions from the main checkout:
  `implementer` ended a background job with `TaskStop`, and `architect` wrote a file with `Write`. A session that
  was open before the merge keeps the old tool lists until it restarts.
- **Live proof of P4, subagents:** 13 compactions inside subagents between the merge (19:54 UTC) and 22:58 UTC, and
  none got a note. From 12-01 to the merge it was 16 of 16, on the same client version.
- **P4 was not enough for main sessions, now fixed.** 3 of their 17 notes in those three hours still arrived as a
  2 KB preview (10,639 to 10,978 characters). P4 limited the "Dead ends" part to 5,500 characters and left the claim
  list without a limit; it grew from 11 claims to 31 that evening. `session-start.sh` now reads the claims first,
  cuts them at 6,500 characters, and gives the "Dead ends" what is left of 9,500. On the real data the old hook
  printed 11,434 characters and the new one 9,478, both with all 34 claims. Two new rows in `tools/test_hooks.sh`
  failed on the old hook.
- **The PostToolUse cancel records are kills at the limit.** A headless session on 2.1.332 ran one PreToolUse and
  one PostToolUse hook of 12 s, each with a limit of 5 s. The PreToolUse record held the command, the duration and
  `timedOut`. The PostToolUse record held none of them, which is the shape of the records counted above. Since the
  merge there were 0 such records in 4,710 tool calls, against 10 in 24,452 from 12-01 to the merge. That is an early
  sign only, because the load was far lower than from 11-26 to 11-30. `harness-facts.md` and the miner's report
  now say that a 0 under "Timed out" proves nothing for these hooks.
- **Harness facts on Claude Code 2.1.325 to 2.1.334:** re-checked. I filtered the changelog of the ten versions on
  the subjects of the three fact sheets, and searched 12 pages of the docs for the facts. One fact was wrong since 2.1.334: the
  window `auto` is now 400K on a 1M model, not 1M. New rows or sentences: the limit of 10,000 characters per hook
  output, calls the client asks about in bypass mode, the header fault of files with Windows line ends, what a
  compaction no longer brings back, and the question before a scheduled skill that declares tools or hooks. Both
  lists of frontmatter fields are unchanged.
- **The second-occurrence rule (G8-048), decided: yes.** A cause that is already recorded now needs a gate in the
  same change, or the RCA says why a machine cannot check it. It is in `rca-format.md`, so it costs nothing until an
  RCA is written. Of the 149 RCAs since 2026-11-10, at least ten record a cause that came back.
- **The lens 5 deletion item (G8-A03), decided: yes, as one sentence.** Item 13 of lens 5 (2026-11-28) already judges
  each new test. It now also asks for the test that fails when a new guard is deleted. The item stood under the
  heading for the output format, and now stands with the others.
- **`review.js` line 262:** it still asked for an RCA for any confirmed finding. It now names the findings of
  `/deep-review` Step 3e.
- **`point-knowledge.sh`:** a compaction inside a subagent now deletes that subagent's markers only; before, it
  deleted the main session's. Its planned registration is 30 s, because `tools/test_hooks.sh` 2a refuses 10 s. Mike
  had it registered later the same evening ([knowledge library](../features/knowledge-library.md#the-registration)).

## Owed

- **The PostToolUse count under heavy load:** the next retro compares it with the 436 above.
- **A `/loop` or a scheduled task whose prompt is a skill with `allowed-tools` or `hooks`:** whether the question of
  2.1.325 also appears in bypass mode is UNVERIFIED.
- **`review.js` still names the retired Codex review.** The change to Gemini is uncommitted in the worktree of
  `feat/improve-gemini`, and it edits the same line as the fix above.
