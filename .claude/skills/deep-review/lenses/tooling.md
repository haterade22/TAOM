# Tooling correctness lens

TOOLING CORRECTNESS REVIEW for scripts under `tools/` and `.claude/hooks/`, and for the in-game check
manifests `tools/ingame_checks/*.toml`. The C#-centric lenses do not read scripts, and a script bug corrupts live data or reports clean while checking nothing,
silently either way.

FILES: the list in your spawn prompt. Read each script whole, its tests, and the sibling whose
conventions it copies. Read `tools/README.md` "XML I/O convention"; for hooks, read
`.claude/rules/hook-authoring.md`. Scripts spell the interpreter `python`, never the 3-suffixed
name (hook-authoring.md "Never spell it": the Store alias hangs Git Bash).

FOR A SCRIPT THAT WRITES FILES (especially outside the repo, e.g. the live `TAOM_Map` or Armory):
1. Encoding and BOM preservation: detect with `read_bytes().startswith(b"\xef\xbb\xbf")`, decode
   `utf-8-sig`, write `write_bytes((b"\xef\xbb\xbf" if had_bom else b"") + text.encode("utf-8"))`;
   never a U+FEFF string literal, never a plain `utf-8` read of a BOM file; CRLF and non-ASCII kept.
2. Idempotency: a second run changes nothing and corrupts nothing.
3. Dry-run vs apply: nothing is written without `--apply` (or the tool's write flag).
4. Backup before a destructive or external write, never with an `.xml` extension in a globbed folder, and
   named so that `tools/sweep_module_backups.ps1` finds it before a release.
4b. Refuse first: every check that can refuse runs before the first write, for every block and file the run
   rewrites. A writer of a live module refuses while the game or the Kit runs (`_gamedir.game_or_kit_running`),
   copies and never moves the live file, and writes to the live install only when a flag names it. Data that a
   generator owns changes through the generator's spec.
5. Regex over- and under-match: an attribute edit cannot partial-match a larger token.
6. Case-insensitive scene, asset and id comparison, as Windows lookup is.
7. Match-count reporting, so a human can sanity-check the run.
8. Parse the transformed XML before writing it, and refuse to write a document that no longer parses.

FOR EVERY SCRIPT, READ-ONLY GATES INCLUDED:
9. Silent clean: can it report PASS while checking nothing (a missing input folder, a wrong root,
   zero files found, an import that failed, a path the caller passed that does not exist)? A gate
   that checks nothing must say so and must not exit 0. Its input is also the one its consumer reads: all
   files the packager copies, the root its own generator writes, every spelling the engine accepts, not a
   stand-in for them.
10. Exit-code contract: every documented code is reachable and nothing else is; an uncaught
   exception (a traceback exits 1) must not read as a validation failure.
11. Optional dependencies (lxml and the like) degrade loudly, and the tests skip rather than
   error when the dependency is absent (a machine without the dependency must skip, not error). This holds
   for a tool such as lxml only: when the file that a gate guards is missing, that is what the gate is for.
12. Tests: each guard tested in both directions on a synthetic tree; every test asserts what its
   name claims; run them and quote the result. An assertion must not pass by accident: a check
   for `unity` also matches `community`, so assert a distinctive token. The expected values and the list of
   candidates come from another source than the code under test: a verifier that reads its producer's report,
   mapping or intervals can only agree. Measure one produced file with code of your own and compare the numbers.
13. For hooks: the timeout is measured against the slow path, the hook fails open but never
   silent, and a hook that consumes another hook's output has a two-direction case in
   `tools/test_hooks.sh`. Run `bash tools/test_hooks.sh`.
14. A removed parameter, flag or check: name what input it made the tool reject, and run the changed
   tool on such an input. A "nuisance" parameter can be the only guard (#646: dropping
   `-BoneCount` let the skeleton patcher re-point another rig's master; it passed on a one-rig folder). For
   any change that makes a gate accept more, run the old and the new version over the same real inputs and
   explain each one that was refused before and passes now.
15. A consumer of another tool's report validates each record (an error record, a zero, a missing
   field), not only that the key exists: PowerShell reads a missing field as `$null` and `[float]`
   makes it 0.
16. Untrusted input (a checklist item, not a gate; `tools/*.py` and hook scripts): no `os.system` or
   `shell=True` on text built from input; no `pickle`, `marshal`, `shelve` or `yaml.load` on a file the
   tool did not write (`yaml.safe_load` is fine); an `env` map passed to a subprocess never carries keys
   from input (`BASH_ENV`, `PYTHONPATH`, `PYTHONSTARTUP`, `GIT_SSH_COMMAND` and similar); XML from outside
   the repo (a download, a user file) is parsed without entity expansion. The repo's own ModuleData parsed
   with `ElementTree` is fine.
17. A key or setting the tool reads: name what writes it. With no writer, the default branch is what
   every run does, so review it as the behaviour; that default must not be the permissive one.
18. A gate that lists its covered files, skills or ids by hand says nothing about the next one
   added. Derive the set from the repo; if that cannot work, the gate says why and who extends the list. An
   exemption names the fact that excuses the item, with its numbers, not only the item's name.
19. A parser, cache or comparison tool: a cache key holds everything that changes the result when the
   payload bytes are equal (tool version, options), or the doc states why a stale entry is harmless. A
   failure on one item keeps the finished items in the report and says how many were covered; a partial
   result is never cached as complete. A limit and a read failure in one run are both reported, and
   reaching a limit never reads as complete.

20. Where else can it be? For each "bound", "absent" or "tagged" that a gate prints, list every place the thing can
   be (another layer or set, a second block of the same id, a comment, a compressed payload) and run the gate on a
   copy with the fault in each place.
21. An in-game check manifest: give the judge (`python tools/ingame_verdict.py`) three logs that you write: the feature
   removed, a run that stopped early, and an earlier mission in the same process. No row may read PASS on them. The
   feature's own failure lines stand in `fail`, and each pattern matches the line as the logger writes it.

WHY: deep-review 2026-05-28 (scene tooling): BOM handling differed across a new script family and
no core lens saw it (RCA `docs/reviews/rca-scene-tooling-2026-05-28.md`). Deep review 2026-09-18:
a new read-only XSD gate reported PASS on a nonexistent path and on a DOCTYPE the engine loads as
nothing, and the tooling lens had not fired because the script wrote nothing.

OUTPUT: each finding as file:line, severity (HIGH if a gate can pass a broken input or a writer
can corrupt data), the evidence you ran or read, the fix as a code sketch, Behaviour PRESERVING or
CHANGING, Scope APPLY or FOLLOW-UP, and the test that proves the fix. Then the tests you ran and
their result.
