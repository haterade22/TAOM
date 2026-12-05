# Player crash files

## Overview

After a crash, the TAOM launcher collects the files we read when the game crashes on our own PC: the TAOM debug log,
the engine's rgl, errors and watchdog logs of the crashed session, and the engine's crash dump. It removes private
details from the text, asks the player, and sends one zip to the report server. The player posts the short code in
Discord, and `tools/fetch_crash_report.py <code>` unpacks the report on our PC in the player's folder layout and runs
the native crash triage on the dump. Issue #1757.

## Why This Exists

- **Vanilla behavior:** the engine's Watchdog writes a dump and a TaleWorlds crash window offers to send it to
  TaleWorlds. After a successful send, that window deletes the crash folder.
- **TAOM requirement:** we need the same files from a player's PC that we read on our own: the taom_debug log, the rgl,
  errors and watchdog logs, and a dump.
- **Without this feature:** players do not find the right files. They send the wrong log or none, and a native crash
  without a dump leaves us one rgl line.

## Architecture

### Design Challenge

- **No live watch.** The launcher does not start the game; it only checks whether the game process runs. It finds a
  crash at its next start.
- **No Windows dump.** The Watchdog attaches to the game as a debugger (its log: `Waiting for an exception event...`,
  `Debuggee message`). A crash held by a debugger does not reach Windows Error Reporting, so a `LocalDumps` setting
  for `Bannerlord.exe` gives nothing for engine crashes. That setting also needs admin rights. Not used.
- **The dump waits for Yes.** After an engine crash the Watchdog shows a Windows message box (owned by `csrss`, title
  `*_*`): "The application faced a problem. We need to collect necessary files to fix this problem. Would you like to
  proceed?" The Watchdog log says `Crash occurred. Asking for dump.` No is the default button. On No the Watchdog
  writes `User canceled dump and report generation!` to its log and writes no dump and no crash folder. On Yes it
  makes the crash folder, named by the UTC time of the answer.
- **One big dump.** The Watchdog writes `crashes\<yyyy-MM-dd_HH.mm.ss>\dump.dmp` twice ("Writing stack only dump...",
  then "Writing dump...", each followed by `Dump file created at <path>.`), at the same path. The second pass is the
  large one: 1,145,282,229 bytes in the proof run of 2026-12-04 local time (crash folder `2026-12-05_01.12.07`, a
  live Fords match), and 428 to 741 MB in the TaleWorlds uploader's logs on the maintainer's PC
  (`CrashUploader.<pid>.txt`, "Error report raw size"). The report server takes 8 MB per zip.
- **The watchdog log moves.** Every Watchdog start deletes every `watchdog_log*` file in the engine logs folder, so a
  game started again after a crash removes the crashed session's watchdog log. After Yes, the Watchdog copies its log
  into the crash folder, so that copy stays.
- **The crash folder holds more than the dump.** After the dump, the Watchdog copies into it every `rgl_log*` file of
  the engine logs folder, its own watchdog log, the top-level files of the player's Configs folder, `user_config.txt`
  when it exists, and the newest save. In the proof run that was 31 files: config files whose names hold another
  PC's name (OneDrive conflict copies), `LauncherData.xml`, the rgl logs of five other game sessions, and a 22 MB save.
- **The TaleWorlds window deletes the dump** only after a successful send, or always in its automatic mode
  (`CrashUploader.Base.UI` `Uploader.ProcessFiles`, `Cleanup`). A player who closes that window keeps the folder: in
  the proof run, Close left all 31 files.

### Solution Approach

1. **Find the crash.** At start, with the game not running, the launcher reads the `taom_debug_*.log` files in
   `<game>\bin\Win64_Shipping_Client\Logs`. If another process still writes the newest log, the game runs (the
   player may start it through a program with another name), and the launcher stops. Otherwise it checks the newest
   10 logs of the last 7 days, newest first, skips the logs it offered before, and takes the first one without
   `[Shutdown] clean module unload`. A log without that line is a crash, a freeze that was ended, or a kill. So a
   crash followed by one clean session is still offered. "Send my logs" sends the same files without a crash.
2. **Collect.** The crashed taom_debug log; the `rgl_log_<pid>`, `rgl_log_errors_<pid>` and `watchdog_log_<pid>` of
   the session nearest in time; four files of the crash folder (`crash_tags.txt`, `module_list.txt`,
   `engine_config.txt`, `BannerlordConfig.txt`); then the session before. When the logs folder has no
   `watchdog_log_<pid>.txt`, the launcher also takes the crash folder's copy of that name whose time is at or after
   the rgl log's time minus 1 minute, the nearest one. It takes no other file of the crash folder. (The crash box can wait for the player: in the proof run
   the copy was 7.5 minutes newer than the rgl log.) The dump is only the one the watchdog log names (`Dump file
   created at <path>.dmp`): with no watchdog log there is no dump, so the launcher never attaches another session's
   dump. The crash line is the watchdog log's `ExceptionCode:` line with its `ExceptionAddress:` line.
   - **Why a dump is missing.** The panel tells the player one of three causes. The watchdog log has the No line: the
     player pressed No, and next time they press Yes. The log names a dump whose folder still exists: the game could
     not write the dump (the Watchdog deletes a failed dump and keeps the folder), or someone deleted it; the panel
     names both. The folder is gone: the TaleWorlds window sent it, and next time they close that window without Send.
   - **Not collected.** The in-game crash and bug report zips (`taom_crash_*.zip`, `taom_report_*.zip`, written by
     `CrashBundleWriter`) hold copies of the same TAOM and engine logs, and their text would go into the report
     without the cleaner. The launcher sends the logs themselves instead; the TAOM log also holds the crash report
     block.
3. **Small dump.** A copy of `dump.dmp` with every memory range blanked except each thread's stack near its stack
   pointer: from 16 KiB below to 1 MiB above for the faulting thread, from 4 KiB below to 64 KiB above for the others,
   and never outside the thread's own stack. The file keeps its length and every byte outside memory data, so each
   reader opens it as before, and the zeros compress to almost nothing. `native_crash_triage.py --dump` needs only the
   exception, the module list, the thread contexts and the stacks. In the proof run the copy kept all 422,680 stack
   bytes of 200 threads, the report zip was 1,881,187 bytes, and the triage of the copy named the exception, the
   registers and the return addresses on the faulting thread's stack. A dump over 2,000,000,000 bytes gets no small
   dump (`taom_crash_summary.json` names it with the reason `too big`): the copy keeps the dump's length, and the
   report server refuses a report that names a file over that size. The full dump can still go.
4. **Clean.** Text loses the Windows user and PC names, Steam ids, IPv4 addresses (not the `Version=1.0.0.0` of an
   assembly name), e-mail addresses and passwords. A log over 4 MiB keeps its first 256 KiB and its last 3.75 MiB.
   The dump holds game memory and is not cleaned; the player's consent covers it, and the panel says so. The kept
   part of the small dump still holds the Windows account id (the token stream) and any module path under the user
   profile: in the proof run, one module of 301.
5. **Budget.** The zip stays at or under 7,864,320 bytes; lower-priority files are left out first and named in
   `taom_crash_summary.json`.
6. **Send.** `POST https://reports.lotraom.com/crash` as tool `taom`. The server keeps the zip 30 days, files an
   issue in the private crash report repository, and answers a `CR-XXXXX` code.
7. **Full dump (optional tick).** The launcher zips the full dump and sends it in 50 MiB parts to R2 through the
   report worker (`/crash/<code>/dump/start`, `/part/<n>`, `/complete`). R2 deletes it after 26 days, before the
   report code can be used again. The proof run's full dump zipped to 455,919,597 bytes; the launcher sends at most 2 GiB.
8. **Clean up.** After the server accepts a crash report, the launcher deletes that crash folder when the report
   holds the small dump and the full dump was not ticked, or when the ticked full dump went up, as the TaleWorlds
   window does after its own send. Otherwise the folder stays: a ticked full dump that did not go up (cancelled,
   failed, or no dump key), or a report without the small dump (a dump the trimmer cannot read, or one over the size
   limit), leaves the folder with the only full copy. It deletes only a folder directly in the engine `crashes` folder whose name has the form
   `2026-12-05_01.12.07`, and the panel says the files were deleted. "Send my logs" never deletes one. At each check
   the launcher also deletes its own `pending-*` files older than 1 day in `%LOCALAPPDATA%\LOTRAOM\crash-reports`
   (the report zip and the full-dump zip of a send that a closed launcher left). The zips of "Open the files" stay
   for the player.
9. **Our side.** `python tools/fetch_crash_report.py <code> [--full]` fetches and triages the report.
10. **Clean up after the fix** (#1761). `python tools/fetch_crash_report.py <code> --done "<note>" --apply`
   sends `DELETE /crash/<code>` (the same access as the download), which deletes the full dump (or aborts an
   unfinished upload), its upload keys and the zip, and answers the report's repository, which the tool prints.
   Then it closes the open issue whose title ends with `[<code>]`, with the note as its comment (`--not-planned`
   when there is no fix), only comments on an open issue that names the code elsewhere (once: a second run sees
   its comment), and deletes `<out>/<code>` (never a link, a junction or a folder outside `<out>`). Any answer
   but 200 stops it before the issue and the local steps, a 404 too: for a GitHub login a 404 can also mean
   that the login may not read the report. A contributor check that could not run (the address limiter,
   GitHub) answers 503. The server deletes only once, so when an earlier run deleted the copy, or the report
   expired after 30 days, `--repo <repository>` lets a second run do the issue and the local steps. Any failed
   step gives exit 1, and the same line run again finishes the job. Without `--apply` it only prints the three
   steps. The `/player-crash` skill runs the whole path, from the code to this cleanup.

### Component Diagram

```
player's PC                                    report worker (reports.lotraom.com)        our PC
taom_debug log  ─┐                             POST /crash ── KV crash:<code> (30 days)
rgl/errors/      ├─ launcher: find, collect,   │             └ issue in the private repo
watchdog logs   ─┤  clean, small dump, budget ─┤                                          fetch_crash_report.py
crashes\<time>\ ─┘                             └ /crash/<code>/dump/* ── R2 (26 days) ──── unpack + native_crash_triage
                                               DELETE /crash/<code> ◄──────────────────── --done after the fix
```

## Configuration

None in TAOM. The launcher keeps two settings: `CrashReportInstallId` (a random id the server counts reports by;
never the telemetry id) and `CrashReportsOffered` (the newest 20 taom_debug log names already offered). The report
worker's limits are in its README ("Full crash dumps").

## Key Files

| File | Purpose |
|------|---------|
| `tools/fetch_crash_report.py` | Download, unpack, summary, engine build check, triage; `--done` cleanup |
| `.claude/skills/player-crash/SKILL.md` | The workflow from a player's code to the cleanup |
| `tools/native_crash_triage.py` | `--dump` reads the small dump |
| TAOM launcher (`haterade22/LOTRAOM`, `launcher/src`, branch `dev`, launcher 2.2.19) | Find, collect, clean, small dump, send |
| Report worker (`haterade22/TAOM-Updater`, `coop-tools/server/mod-reports-worker/src/dump.js`, `crash.js`) | Full dump upload in parts; `handleCrashDelete` for the cleanup |
| Co-op tools (`haterade22/TAOM-Updater`, `coop-tools/src/BannerlordCoopLauncher.Core/Support/CrashDumps.cs`, `MinidumpShrinker.cs`) | The same trimmed dump in the co-op crash reports, for a dump up to 2,000,000,000 bytes |

## Dependencies

- The report server's crash endpoint and the private crash report repository.
- The GitHub login approved for TAOM report downloads, or the worker's admin key, on our PC.

## Tests

- `tools/tests/test_fetch_crash_report.py`: the code check, the access header, the safe unpack, the engine build
  check, a whole fetch with a fake server and triage, and the `--done` cleanup: the dry run, each server answer
  (a 200 that is not this delete and a network error included), the issue close, the tracking comment and its
  second run, the issue list limit, each failed issue step, and each local folder guard.
- The launcher and worker tests live in their repositories.

## How to verify in game

**Preconditions:** the TAOM launcher with this feature, a game that crashed in the engine.

1. When the crash box titled `*_*` shows, press Yes (No is its default button and gives no dump). In the TaleWorlds
   crash window that opens next, press Close, not Send.
2. Start the launcher after the crash. The Troubleshooting panel shows "TAOM ended without a clean exit".
3. Click "Send crash report". The launcher shows a `CR-XXXXX` code and says the crash files on the PC were deleted.
4. On our PC run `python tools/fetch_crash_report.py CR-XXXXX`. Pass: it prints the crash line, unpacks
   `programdata/crashes/<time>/dump.dmp`, and its `dump.dmp.triage.txt` names the exception and the faulting module.
5. After the fix, run `python tools/fetch_crash_report.py CR-XXXXX --done "<note>" --apply`. Pass: it exits 0,
   the report's issue is closed with the note, `<out>/CR-XXXXX` is gone, and a second fetch of the code
   answers 404.
