# RCA: player crash files (#1757, 2026-12-05)

## Top-line

The `/deep-review` of #1757 confirmed one HIGH: a crash report with a dump over 2,000,000,000 bytes would be refused
whole by the report server. The co-op data-flow lens (lens 5) found it in the co-op tools; I found the same defect in
the TAOM launcher while I checked its siblings. Both are fixed with tests, before any commit. Before the deep review,
Codex's blind reviews of the Gemini-built code confirmed nine HIGH findings in the launcher and three in the report
worker; all were fixed in the build rounds and are listed below for the lessons they carry.

## The deep-review HIGH

| # | Sev | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|---|
| 1 | HIGH | The trimmed dump keeps the dump's length, so its size in the report summary is the full dump's size. The worker refuses a summary that names a file over 2,000,000,000 bytes (`crash.js:212`, `f.size > 2_000_000_000` answers 400 `file size`), and the client then has no report at all. Co-op: `CrashDumps.MaxTrimRawBytes` was 4 GB, above the `LogZipBuilder.MaxDumpBytes` of 2,000,000,000 that the same project already held. Launcher: no raw limit at all; `CrashReportUploader.cs:102` sends `f.KeptSize`, the full length. | Cross-repository contract; a size-keeping transform | The trim feature raised the co-op raw limit from 512 MB to 4 GB and reasoned only about the zip budget (the zeros compress away). The per-file limit lives in a third repository. The launcher lenses and Gemini never saw `crash.js`, and the worker lens never traced what a client puts in `files[].size`. | Co-op: `MaxTrimRawBytes = LogZipBuilder.MaxDumpBytes`, with the test `A_minidump_over_the_report_servers_file_limit_is_too_big_even_trimmed`. Launcher: `CrashReportPackager.MaxDumpBytes = 2_000_000_000` and the build option `MaxDumpBytes`; a bigger dump goes into `dropped` as `too big`, the report still goes, and the full dump can still go to R2. Tests: `MaxDumpBytes_IsTheReportServersFileLimit` (pins the number) and `BuildZip_DumpOverTheFileLimit_IsDroppedAsTooBigAndTheReportStillBuilds` (red before the fix). Co-op contract test: `The_worker_takes_a_file_of_MaxDumpBytes_and_refuses_one_byte_more` runs the worker's own `validateSummary` with node. |

**Root cause.** One number, the worker's per-file limit, governs two clients in two other repositories, and each
client carried its own idea of the dump limit. A transform that keeps the file length (the trimmed dump) passes every
compressed-size check and still reports the raw length, so a check of the zip budget cannot catch it.

**Repeat of a recorded cause.** The minidump trimmer lives in two places (the launcher and the co-op tools, the same
code). That is the pattern of the lesson "A tool kept in two places drifts" in
`docs/reviews/lessons/build-tooling-workflow.md`: the two copies of the code stayed equal, but the limits around them
did not. The co-op repository holds the worker, so a contract test there now runs the worker's own `validateSummary`
with node: a file of `LogZipBuilder.MaxDumpBytes` passes and one byte more gets `file size` (a changed expectation
fails it, checked on 2026-12-05). The launcher repository holds no worker; its pin test names `crash.js` beside the
number, so a change of the worker limit reads as a change of a pinned constant there. `FOLLOW-UP` no issue: the
launcher cannot run `crash.js` from its own repository, and no place builds both.

### Why each lens missed it

- **Lens 5 Data flow (launcher, worker):** each run got the files of one repository. The launcher run's
  list held no worker file, and the worker run's list held no client file, so no run had both ends of `files[].size`.
- **Lens 2 Engine behaviour:** its scope is the engine and the Watchdog, not the server contract.
- **Gemini's review and Codex's blind reviews of the launcher:** Gemini's packet names no worker file, and Codex's
  review folders held only the launcher's files and diff, by the privacy and scope rules.
- **Lens 5 on the co-op tools found it** because `LogZipBuilder.MaxDumpBytes` sits in the same project as the trimmed
  copy. The launcher sibling was found by the sibling search of that finding, not by a lens.

## Build-phase HIGH findings (Codex blind reviews, fixed before the deep review)

| # | Codex heading | Where | Fixed in |
|---|---|---|---|
| B1 | Watchdog paths can collect unrelated files | launcher `CrashSessionLocator.LocateDump` | round 1 fix 1: the dump path is used only inside the crashes folder |
| B2 | Entire stack descriptors bypass the stack windows | launcher `MinidumpShrinker` | round 1 fix 2 |
| B3 | Password redaction misses structured text and leaks suffixes | launcher `CrashTextCleaner` | round 1 fix 4, round 2 fix 1 (escaped quotes, CDATA) |
| B4 | UTF-16 text bypasses redaction | launcher `CrashTextCleaner.ReadAndTruncate` | round 1 fix 5 |
| B5 | Player notes skip redaction entirely | launcher `CrashReportPackager` | round 1 fix 8 |
| B6 | Archive names and summary filenames disclose identities | launcher `CrashReportPackager.SanitizeZipEntryName` | round 1 fix 9, round 2 fix 2 (a name next to `_`) |
| B7 | Truncating before redaction exposes password fragments | launcher `CrashTextCleaner` | round 1 fix 6 |
| B8 | A modest crafted dump causes billions of uncancellable comparisons | launcher `MinidumpShrinker` | round 1 fix 3 |
| B9 | An acknowledged report can be presented as failed and sent again | launcher `CrashReportService.SendReportAsync` | round 1 fix 14 |
| B10 | Dump quotas fail open | worker `dump.js` | `underDumpLimit` fails closed; a broken counter costs only the full dump |
| B11 | Concurrent starts can retain two uploads and overwrite one id | worker `dump.js` | a start that cannot keep its id answers 503, and the launcher retries (decision d-20261205002948-809d) |
| B12 | Dump counters lose concurrent increments | worker `dump.js` | kept: KV has no atomic add; the comment at `underDumpLimit` states the bound, and the address limiter on `POST /crash` holds it |

**Root-cause pattern (B3 to B7).** The cleaner was written for file contents in UTF-8. Player text also leaves the PC
in other encodings, in file and zip entry names, in the player's own note, and in the part kept by truncation. Each
review found one more channel. The lesson "Clean every channel by which player text leaves the PC" records the list.

## Feedback memories to codify

None. Both lessons go to `docs/reviews/lessons/build-tooling-workflow.md`.
