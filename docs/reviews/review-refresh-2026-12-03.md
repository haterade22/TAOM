# Review refresh, 2026-12-03

The first refresh of the `/deep-review` lenses, by hand, on the maintainer's request of 2026-12-02: compare the review with what the
project learned from its bugs, crashes and performance work since the lens files were created on 2026-09-18. The job that repeats it is
[review-refresh.md](../features/review-refresh.md).

## Summary

The lenses of /deep-review now hold what 521 root cause records and the performance runs of 2026-12-02 show.

- The cost lens runs in the first wave of every tier 1 code change. Until now it ran only after another lens had found something severe,
  and no other lens asks what a change costs. Its text is new: a cost table first, then bursts, growth, work before the early exit, memory
  that stays, judged by the bands of perf-method.md section 8, which now also has limits for long frames, loads and memory.
- The engine lens no longer proves that members exist; the compiler and three binding tests do. It asks what a call does, when it runs,
  what arrives, what a skipping patch leaves out, and what BannerlordCoop does to the same method. It also runs for UI at tier 2.
- The data flow lens gains the save contract, campaign and mission state with their readers and ends, the guard on the write instead of on
  one caller, test doubles that are kinder than the engine, and old claims, and it is shorter by almost a third.
- The XML lens gains who else defines an id, copied donor fields, layout, release copies and content cost. The tooling lens gains
  checks for gates and for scripts that write, and it now reads the in-game check manifests.
- Three new gates replace lens text: every patch category is applied, every bandit culture has a clan, no comment inside a live
  settlement. `tools/stale_names.py` lists documents that still name something a change removed.
- Reviewers read the maintainer's settled exceptions, one severity scale and the matching lessons before the code.
- `tools/review_refresh.py` repeats this comparison on a schedule and opens a pull request; nothing is merged by itself. Its `export`
  packs the method for another repository.

## Evidence

- 521 root cause records from 2026-09-18 on, read by two readers (the severe rows, "why each lens missed these" and the pattern sections;
  about 940 KB), and the lessons files, read by two more (all headings, 526 dated entries of the C# files in three depths, 75 entries of
  the data, tool and test files in full). I opened ten of their citations in the lessons and the lines behind each claim below.
- The performance runs of 2026-12-02 and the issues #1693, #1694, #1696, #1697 and #1702.
- Each file, test and tool that the lens files name, checked against the repository by a script.
- The reviewer benchmark of 2026-11-28 ([review-benchmark.md](../features/review-benchmark.md)).

## Classes

The counts are the readers', taken from severe rows and lessons; nobody counted them again, and one incident can stand in two rows.

| Class (mechanism) | Seen | Where it went |
|---|---|---|
| A frame cost that only the cost lens finds, in a lens that did not run | four severe rows found by lens 3 alone (race abilities R20, postern gate 2, co-op gating 1, and E02 of the Eye of Sauron by its check) | tier table |
| Bursts and growth: long single frames, an engine call whose cost grows with what the loop built | #1693, #1696, #1697, #1702 | lens 3 checks 1 and 2; perf-method.md section 8 "In review" |
| What an old save holds; a migration for one record of many | 12 lessons, 10 records | lens 5 check 5g, a replay case |
| Campaign state in an object that lives for the process; a reset after its first reader | 11 lessons, 8 records | lens 5 check 5 |
| Mission state with one exit; agents read at the mission's end | 7 lessons, 6 records | lens 5 check 5 |
| A patch that skips, replaces or hands back more than it means to | 7 lessons, 8 records | lens 2 check 4 |
| A state that vanilla never makes | 7 lessons (a hang, a native crash) | lens 2 check 5 |
| An event, callback or collection that does not hold or do what its name says | 17 lessons, 32 records | lens 2 checks 1 to 3 |
| A method that BannerlordCoop also changes; a co-op predicate copied from a neighbour | 19 lessons | lens 2 check 6, lens 5 check 5f |
| A guard on one caller; a fix that answers the example | 18 records, 9 lessons | lens 5 check 5f |
| A pattern copied without the condition that made it safe | 18 records | lens 5 check 5f |
| A fake that is kinder than the engine | 18 records, 11 lessons | lens 5 check 13 |
| A check that shares the premise of its subject, or reads less than the consumer | more than 50 records, 22 lessons | lens 5 check 13, tooling items 9, 12 and 20 |
| An in-game verdict that a dead feature passes | 14 records | tooling item 21 and its trigger |
| UI faults that lens 2 finds and tier 2 never ran | 11 records | tier table, lens 7 check 5 |
| Copied donor fields, merge order, a second definition | 21 records, 8 lessons | lens 7 checks 3 and 4 |
| The artifact players receive is not the one that was checked | 10 records | lens 7 check 8 |
| Old claims and names in documents | more than 50, most of them LOW | `stale_names.py`, lens 5 check 14 |
| Patch categories that nothing applies | the false rule below | `PatchCategoryApplicationTests` |

## Cut or corrected

- Lens 5 check 9 demanded `TryPatchCategory` in `SubModule.cs` and called a miss HIGH. 53 feature modules declare their categories
  themselves since 2026-09-24, so the rule was false for new code. The gate reads both routes, and it named exactly the three parked
  categories on its first run.
- Lens 5 checks 7 and 12 (sprite names, bandit clans) are gates. The sprite gate reads a C# `GetSprite("X")` too since this change;
  a name in a constant stays a check by hand.
- Lens 3: small allocations outside hot paths, string building, `TryGetValue`, boxing. No severe record names one, and garbage collection
  took 0.12 % of a measured battle.
- The C++ lists in lenses 1 and 3. The repository has two small C programs, and `native-cpp-ports.md` holds the list. Four of its lines came
  from lens 3 (heap use, memory walks and thread-local reads in a hook body, the check of a pattern match).
- Lens 2: the proof that a member exists. The old check also covered the names that a patch method binds, and no test did:
  `HarmonyPatchParameterBindingTests` does now, and the old target gate judges each method of a class by itself.
- Step 2b of the skill could not run, because its lens is not in the first wave. It is one sentence now, for the reviews in which that
  lens runs.
- Step 0 accepted a run of the `GateTests` only. The count pins, settings fingerprints and the co-op role table that went red after a
  review have other names, so it asks for `/verify`.
- The reviewer agent said "do not manufacture findings". The benchmark measured a stronger passage of that kind (a wrong finding
  counts against you, an empty list is valid): verified findings fell, for Claude from 4 to 2.7, on a small sample. The agent has the
  measured open words now, and lens 6 lost its "do not manufacture proposals".
- `.ai/review-reference.md` rated a missing comment as a finding, against ADR-009, and every hot-path cost as MEDIUM.

The three main lenses (2, 3 and 5) went from 35.9 KB to 26.8 KB.

## Replays

Two cases, each with the old and the new lens, the same files and words, no hint. The old lens 5 missed the career migration that ran for
the main hero only, and wrote that it did not file it; the new one reported it. The border redraw was found with both lenses. The new one
also rated the parchment map that is built in one frame (203 to 599 ms by its own document) as HIGH, where the old one said MEDIUM. So the
border case proves that the lens must run, and it guards against a loss.

## Not done, and why

- **The outside reviewer's prompt and the Codex essays in `.ai/review-reference.md`.** `review-benchmark.md` changes that prompt only after
  a measured series, and a series is a paid run.
- **A gate for singletons that hold campaign state.** It needs a list of every mutable field of the container's singletons with a reason for
  each. Lens 5 check 5 asks for it by hand until then.
- **A check of release channels against the live Armory's ids.** `check_release_pair.py` compares TAOM with TAOM_Map only.
- **A live fault that both career reviewers found on the way:** `CareerPersistenceBehavior` clears the career book only for a new campaign,
  so a save without career data that is loaded after another campaign keeps that campaign's careers. It is a bug of its own, #1703, not part
  of this change.
- **The parchment map** belongs to the performance work (#1702's session has the note).

Read up to trunk commit: ea1c543a3bcd2a3442da07bdca58de718c7c8b08
