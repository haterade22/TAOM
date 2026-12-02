# Reviewer benchmark

## Overview

A fixed test that measures how well an AI model reviews TAOM code, and the record of the test of 2026-11-28 that made Gemini the outside adversarial reviewer in place of Codex (#1648). The tool is `tools/review_bench.py`; the reviews it informs are `/deep-review` and `/review-gemini`.

## Why This Exists

The outside reviewer used to be chosen from single events ("on that day it found what seven lenses missed"). One run of one model on one change says little: the same model on the same change found a planted defect in 2 runs of 10. A choice of reviewer model, effort level or prompt wording now gets measured first, on two changes whose real problems are known.

## Architecture

### Design Challenge

A review has no natural score. The test needs changes where the truth is known, a way to keep every model on the same footing, and a judge that cannot bend the result.

### Solution Approach

**Two packets** under `tools/review_bench_packets/`, each pinned to a commit so the result does not move with trunk:

- `seeded-inn-rounds`: a refactor of `InnRoundsService` at `a4a177ecc` with 8 planted defects and 3 decoys (correct code that looks wrong). The answer key (`answer-key.md`) was hashed before the first model saw the code, and the Inn Rounds tests pass with 7 of the 8 defects in place, so a reviewer cannot find them by reading a red test. Score: the weights of the defects found, out of 16.
- `real-realm-power`: the real commit `061ca88c1`. It has no answer key. Each finding was verified in the code; `packet.json` holds each verdict with the line that proves it.

**Equal footing.** `prepare` makes one throwaway worktree for each packet and removes the files through which a client loads project context by itself (`CLAUDE.md`, `.mcp.json`, `.codex/`, `.agents/`, the `.claude` settings) and renames `.claude` to `_claude`. Every model gets the same prompt file through the same one-line instruction, reads the project rules because the prompt names them, runs read-only, and builds nothing. Every model runs at the same named effort level, and the level each run really used is recorded (a client's default is not proof).

**Scoring.** `score` matches each finding to a label in the packet's `packet.json` by pattern. A finding that matches no label is listed, and the operator verifies it in the code and adds a label: the manual check is part of the method. The patterns were tested against 42 findings recorded on 2026-11-28 whose labels were checked by hand (`tools/tests/fixtures/review_bench/findings.json`).

**The prompt** (`PROMPT.md` in each packet) is blind: no suspects, no hint that defects were planted. Its "How to review" block uses the open wording (see Results, "The prompt wording").

### Component Diagram

```
tools/review_bench.py prepare ─► <work-dir>/<packet>/      (git worktree at the packet's commit, loaders removed)
                      run     ─► one fresh session for each provider, packet and repetition
                                   providers.json row ─► the client's CLI, read-only
                                   gemini row ─► tools/gemini_review.py settings (agy, session-only rules)
                      score   ─► packet.json labels ─► weighted recall, hit rate for each label, unmatched list
                      clean   ─► removes the worktrees, keeps <work-dir>/runs
```

## Results of 2026-11-28

Four models, each at its `high` level: Claude Opus 5.5, Codex gpt-6-astra, Gemini 4 Neon (through the Antigravity CLI), Kimi k3.1-pro. The test was stopped by the maintainer before every series reached 10 runs; the run counts are in the tables.

**Seeded packet, strict prompt wording.** Weighted recall out of 16.

| | Gemini | Claude | Kimi | Codex |
|---|---|---|---|---|
| Runs | 9 | 10 | 10 | 10 |
| Mean | 16.0 | 14.2 | 12.0 | 11.3 |
| Lowest to highest run | 16 to 16 | 13 to 16 | 9 to 14 | 11 to 14 |
| Decoys taken, false findings | 0, 0 | 0, 0 | 0, 0 | 0, 0 |
| Seconds for one run, mean | 398 | 162 | 323 | 189 |

Each model except Gemini had a fixed blind spot: Claude reported the banned `#region` in 2 runs of 10, Codex the narrowed catch in 1 of 10 and the removed null guard in 0, Kimi the null guard in 0 and the non-proving test as its own finding in 2.

**Real packet, strict prompt wording.** Verified problems found for each run, out of 6.

| | Gemini | Claude | Kimi | Codex |
|---|---|---|---|---|
| Runs | 6 | 10 | 6 | 10 |
| Mean | 2.7 | 2.7 | 0 | 0.1 |
| Runs that reported the known non-defect (language rows) | 6 | 0 | 0 | 0 |

**The prompt wording.** The strict prompt said "A wrong finding counts against you as much as a missed defect. Do not pad the list. An empty list is a valid answer." With that passage replaced by the open wording now in the packets, on the real packet: Codex found 4 and 3 verified problems (2 runs) against a mean of 0.1, and Claude 4, 4 and 4 (3 runs) against 2.7. The sample is small and the extra findings of those runs were not all verified. Gemini and Kimi were not run with the open wording.

**Other measurements.** At its top level (`ultra`) Codex scored 10.8 on the seeded packet (6 runs), no better than at `high`. A debate round on the single runs (every model judges every finding, its own included) removed one false finding and corrected the judge on two of six verdicts on the real packet.

## Results of 2026-12-02

Five models at `high`, 5 runs each on each packet, all with the open wording: Gemini 4 Neon, Claude Opus 5.5, Codex gpt-6-astra, Kimi k3.1-pro, Grok 4.7. All 50 runs were valid and no tree changed.

| | Gemini | Codex | Claude | Kimi | Grok |
|---|---|---|---|---|---|
| Seeded, weighted recall of 16: mean | 16.0 | 15.2 | 15.8 | 14.4 | 13.4 |
| Seeded, lowest to highest run | 16 to 16 | 14 to 16 | 15 to 16 | 14 to 16 | 12 to 14 |
| Decoys taken | 0 | 0 | 0 | 0 | 0 |
| Real, verified problems of 16: mean | 5.2 | 6.2 | 5.0 | 3.2 | 2.4 |
| Real, lowest to highest run | 5 to 6 | 5 to 10 | 4 to 6 | 1 to 5 | 2 to 3 |
| Real, runs that reported the known non-defect | 5 | 0 | 2 | 0 | 4 |
| Seconds for one run, mean (seeded, real) | 474, 741 | 260, 342 | 192, 249 | 490, 612 | 1075, 1080 |

- **The labels changed after the runs.** Ten new `true` labels took the real total from 6 to 16, and patterns that missed a planted defect in other words were widened (D1, D3, D4, D7). The same labels score every model. A total made of what these models found grows with each series, so compare the means inside one series only.
- **The placement rule gave Grok no place** (it was below Codex and Kimi on both packets). The maintainer gave it the fourth place the same day, with a stricter check of its work than the others get. It never reported the removed null guard (0 of 5).
- **Codex was above Kimi on both packets.** The maintainer put Codex before Kimi the same day: the order is Gemini, Codex, Kimi, Grok, and Codex has the diff review in `/outside-team`.

### What the results changed

The first benchmark (2026-11-28) changed these:

- Gemini is the outside reviewer: the only model with a perfect, stable score on the seeded packet, and level with Claude on the real one.
- The review prompt uses the open wording and is blind.
- Tier 1 runs the outside pass twice; one run is one sample.
- Every finding is cross-examined before a fix, and a refuted finding that can come back adds a line to `.ai/review-reference.md` "Known intended states".
- Gates run before reviewers: a machine check does not have a blind spot.

### Limits

- Two changes, both tier 2 (no Harmony patch, no save data). A model's order can differ on other kinds of change.
- The baseline tables used the strict wording. A new run uses the open wording, so compare a new model with the current reviewer in the same run, never with these tables.
- The author of the planted defects was also the judge, and was a Claude model. The seeded score comes from the hashed key; the real packet's verdicts are in `packet.json` with their notes for anyone to check. The answer key rated two planted defects higher than their real impact (an outer handler contains one, an adapter guard the other); the weights were kept as hashed.
- Static review only: no model built, ran tests or read engine code.

## Gemini traps (closed in `tools/gemini_review.py`)

- **The client is the Antigravity CLI, `agy`,** at `%LOCALAPPDATA%\agy\bin\agy.exe`; its installer does not put it on PATH. The older `gemini` CLI is the wrong client: its README says not to benchmark Gemini 4 with it.
- **Headless mode denies every shell command, and one denial ends the run with an empty answer.** The dispatcher passes `tools/agy_readonly.settings.json` for the session only (`--settings`): read commands allowed by pattern, the file, URL and MCP tools and the named write commands denied. The user's saved `agy` settings stay as they are.
- **The command rules are a filter on the command's text, not a sandbox.** Until 2026-12-02 a write chained after a read passed when its program was not named: in a probe, `ls | tee probe2.txt` wrote the file and only exit 4 showed it. The second deny rule matches write programs where a command starts, in any letter case, because Gemini runs PowerShell on Windows. A write to an ignored file does not show in `git status`, so exit 4 does not catch it. In the probe a command that matched a deny rule was refused and the run went on to its answer.
- **`--mode plan` puts `/plan` in front of the prompt** and changes the task. No mode is passed.
- **`-p` takes the prompt as an argument only.** The dispatcher passes one line that names a prompt file inside the working directory.
- **An empty answer still exits 0.** The dispatcher reads the envelope and exits 3 on an empty response.

## Grok traps (closed in the `grok` row and `tools/grok_review.py`)

From the Grok Build user guide, and a probe on this machine on 2026-12-02 with client 1.0.98: grok-4.7 at effort high wrote no file and reached no shell, web or MCP tool. No Claude file, MCP server or memory loaded; Grok's own bundled skills did. A read outside the working directory was not tested.

- **No OS sandbox on Windows.** `--sandbox` uses Landlock or Seatbelt; where neither exists a built-in profile logs a warning and the run goes on without it. The row offers only `read_file`, `grep` and `list_dir`, and denies shell, edit, write, web and MCP calls.
- **`--tools` leaves the MCP tools in place,** so the row also denies `MCPTool`.
- **Grok loads the Claude and Cursor context of the machine by default:** `~/.claude` rules, skills and hooks, and the MCP servers in `~/.claude.json`. The row's `env` turns each source off. `grok inspect` lists what is left.
- **Session traces follow the telemetry switch.** The row turns both off. The account setting "Coding data, retention, and training" (`/privacy` in the client) is separate, and only the maintainer can set it.
- **An account in "Legacy (no storage)" mode gets a 403** and does not list grok-4.7. Privacy Mode works.
- **A cut answer still has text.** The dispatcher accepts only `stopReason` `end_turn`.

## Placement of a new model in `/outside-team`

Written on 2026-12-02, before the first Grok run. The new model, Gemini, Kimi and Codex run in the same series, 5 runs for each packet, with every unmatched finding verified first. Take the first row that holds:

| Result in that series | Place and work |
|---|---|
| Fewer than 4 valid runs of 5 on either packet, or a changed tree | No place |
| Seeded mean within 1.0 of Gemini's, real mean within 0.5 of Gemini's, and no more decoys and known non-defects than Gemini | Second: the blind cross-check and the diff review, and the design work when Gemini fails |
| Both means above Kimi's | Second: the blind cross-check and the diff review |
| Both means above Codex's | Third: the census tables |
| None of these | No place; asked only by name |

Codex and Kimi changed places after that series, so for the next new model swap the two names in rows 3 and 4. An equal mean keeps the older model in its place. The benchmark measures review only, so no result here gives a model the build.

## Key Files

| File | Purpose |
|------|---------|
| `tools/review_bench.py` | `prepare`, `run`, `score`, `clean` |
| `tools/review_bench_packets/providers.json` | One row for each reviewer model |
| `tools/review_bench_packets/<packet>/packet.json` | The packet's commit and its labels |
| `tools/review_bench_packets/<packet>/PROMPT.md` | The blind prompt of the packet |
| `tools/review_bench_packets/seeded-inn-rounds/seed.patch`, `answer-key.md` | The planted change and its key |
| `tools/grok_review.py` | The read-only Grok dispatcher; it runs the `grok` row of `providers.json` |
| `tools/gemini_review.py`, `tools/agy_readonly.settings.json` | The read-only Gemini dispatcher that the review skills use |
| `.claude/skills/review-gemini/` | The outside review skill, its prompt and its cross-examination text |

## Dependencies

- Git worktrees, Python 3.10 or later (standard library only).
- Each provider's own CLI, installed and logged in by the maintainer. The tool installs nothing.

## Tests

- `tools/tests/test_review_bench.py`: the labels on the recorded findings, the score of a run, each client's output format, the provider table (no plan mode, no skipped permissions), the loader removal, and the packet files (the answer key's hash, a prompt that does not name the key).
- `tools/tests/test_gemini_review.py`: the command line (never a mode), the judgment of an envelope with the recorded denied run, the settings file's allow and deny patterns, and the exit codes.
- `tools/tests/test_grok_review.py`: the row's tool list, deny rules and environment, the judgment of an answer, and the exit codes.

## How to verify in game

Nothing to verify in game: the tool reads source and writes reports.

## How to test a new model

A run is a paid dispatch to every provider in the table: it needs the maintainer's word (`.ai/policy.md` "Paid dispatch authority").

1. Add one row to `providers.json`: the client's headless command with `{line}` where the one-line instruction goes, a read-only setting, no project config, and the `extract` kind that matches how the client wraps the final message. A client with a new output shape needs a new entry in `EXTRACTORS` with its test first.
2. Prove the row's effort level from the client's own output or session record before trusting a score.
3. `python tools/review_bench.py prepare --work-dir E:/repos/taom-review-bench`
4. `python tools/review_bench.py run --work-dir E:/repos/taom-review-bench --reps 5` with the current reviewer's row in the same run. Never edit the tool while it runs.
5. `python tools/review_bench.py score --work-dir E:/repos/taom-review-bench --others`. Verify each unmatched finding in the packet's worktree and add its label to `packet.json` (kind `true`, `not_defect`, `undecided` or `arguable`, with a note that names the line you read), then score again.
6. `python tools/review_bench.py clean --work-dir E:/repos/taom-review-bench`, and add the dated result to this document.

## How to test a new prompt or effort level

Copy the provider's row with the changed setting, or change `PROMPT.md` in a copy of a packet, and run both versions in the same run. The prompt in `.claude/skills/review-gemini/references/prompt.md` changes only after that.

## Performance

One run takes 3 to 20 minutes for each model and packet. Series of different providers run in parallel; the runs of one provider on one packet run one after the other.

## Changelog

- 2026-11-28: first benchmark of four models, the tool and the packets (#1648).
- 2026-12-02: the deny rules of `tools/agy_readonly.settings.json` refuse 15 write commands that passed before (chained, aliased or in another letter case), with tests; found by a Gemini read of the `/outside-team` handover and proven with two probe runs (#1648). Later that day the rules also refused `gh`, `--output`, `git format-patch`, `git archive` and `git bundle`, which passed when they followed a read command.
- 2026-12-02: rows for Grok, Kimi and Codex, the Grok dispatcher, and the placement rule for `/outside-team`; a series of 50 runs; the order is now Gemini, Codex, Kimi, Grok, with a stricter check of Grok (#1648).

## GitHub Issue

#1648
