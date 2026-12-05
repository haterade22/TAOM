# Lessons Learned

The canonical, **uncapped** record of every engineering lesson TAOM has distilled from a `/deep-review`, a `/review-codex` adversarial pass, or a root-cause analysis (RCA). One entry per lesson: the rule, why it was missed, how to prevent it, and the source memory + RCA it came from. There is no line limit — this file grows as the codebase teaches us more.

This document **is the index** of the per-category lesson files under `lessons/`. The record is grouped by subsystem so a session can absorb the whole body of hard-won knowledge for the area it is about to touch. Each entry's **Source:** line names the original flat memory file the lesson was distilled from; those `feedback_*.md` files were retired in the 2026-06-24 memory reorg (a snapshot remains in `memory_backup_20260624/`), so the `Source:` is *provenance*, not a live link.

Search it before a task: `python tools/knowledge.py lessons <words>` prints the entries that hold every word, in every category file. Add to it after an RCA. A lesson that lives only in a transcript evaporates; a lesson that lands here stops the same class of bug from shipping a third time.

## How to use

- **Before touching a subsystem**, run `python tools/knowledge.py lessons <words>` with its terms, read the entries that apply, and name them in the brief. Each file is the accumulated trap list for that area (`lessons/gamemodels-services.md` before overriding a model, `lessons/harmony-il.md` before writing a transpiler, `lessons/xslt-moduledata.md` before editing a `*.xslt`, and so on), which is why the record is split per category (split 2026-07-12). The index keeps no lesson counts: nothing computed them, so they drifted, and every merge that touched a lessons file had to recount them. To count, run `grep -c '^### ' docs/reviews/lessons/*.md`.
- **`/deep-review` and `/review-codex` read-before / append-after.** Both review skills consult the matching category file before they start (so an agent knows the known blindspots for the code under review) and append any newly-confirmed lesson there after the RCA (Phase 3e) completes. A confirmed bug's root-cause table is not done until its lesson is in the category file.
- **One entry = one lesson.** Mirror the existing shape: a `### ` rule title, then `**Why missed:**`, `**Prevent:**`, `**Acts:**` and `**Source:**`. `**Acts:**` names the check or code that enforces the lesson, or starts `advisory:` and says why it does not act and what would make it act; `tools/lint_docs.py` refuses a new entry without it. Append to the CATEGORY FILE, not here: this file is the index. Never put a lesson in `MEMORY.md` (ADR-011). **One root cause = one entry:** before adding, search for the root cause's key terms (`python tools/knowledge.py lessons <terms>`). If an entry has the same root cause and the same prevention, add the new case as another instance under it, with its `**Source:**`, and keep that entry's title (other docs cite lessons by title); a new heading only for a new root cause. The same symptom from a different cause stays separate. (From affaan-m/ECC `growth-log`, 2026-09-29; worked example: "A fail-open guard whose failure mode is silence" in `lessons/build-tooling-workflow.md`.)
- **Merge and retire, never delete** (ADR-011, amendment of 2026-12-04). Two entries with one root cause merge under the title kept: it takes every case, every source and the stronger prevention, and the other entry keeps its title with a `**Same cause:** <kept title>` line. An entry that no longer holds keeps its title with a `**Retired:** <date>, <reason>` line. No entry is deleted, renamed or retired because it is old: docs and technique entries cite lessons by title. `tools/lint_docs.py` takes either line in place of `**Acts:**`. Git merges these files by union (`.gitattributes`), which keeps both sides of an edited line: land a merge or a retirement alone on fresh trunk, and reread each entry it touched after any later merge.

## Categories

- [GameModels & Services](lessons/gamemodels-services.md)
- [Adapters & TaleWorlds API](lessons/adapters-taleworlds-api.md)
- [Build, Tooling & Workflow](lessons/build-tooling-workflow.md)
- [Misc](lessons/misc.md)
- [Testing & QA](lessons/testing-qa.md)
- [Data, Content & Cultures](lessons/data-content-cultures.md)
- [Harmony & IL (Patches, Transpilers, Prefixes, Patch Lifecycle)](lessons/harmony-il.md)
- [Animation & Skeleton](lessons/animation-skeleton.md)
- [State, Lifecycle & Save](lessons/state-lifecycle-save.md)
- [XSLT & ModuleData](lessons/xslt-moduledata.md)
- [Campaign Mechanics](lessons/campaign-mechanics.md)
- [Localization & UI](lessons/localization-ui.md)
- [Native C++ Port](lessons/native-cpp-port.md)

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/orientation.md](../ai-includes/orientation.md)
- [docs/features/race-age-system.md](../features/race-age-system.md)
- [docs/modding/README.md](../modding/README.md)
- [docs/modding/troubleshooting.md](../modding/troubleshooting.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reviews/lessons/adapters-taleworlds-api.md](lessons/adapters-taleworlds-api.md)
- [docs/reviews/lessons/animation-skeleton.md](lessons/animation-skeleton.md)
- [docs/reviews/lessons/build-tooling-workflow.md](lessons/build-tooling-workflow.md)
- [docs/reviews/lessons/campaign-mechanics.md](lessons/campaign-mechanics.md)
- [docs/reviews/lessons/data-content-cultures.md](lessons/data-content-cultures.md)
- [docs/reviews/lessons/gamemodels-services.md](lessons/gamemodels-services.md)
- [docs/reviews/lessons/harmony-il.md](lessons/harmony-il.md)
- [docs/reviews/lessons/localization-ui.md](lessons/localization-ui.md)
- [docs/reviews/lessons/misc.md](lessons/misc.md)
- [docs/reviews/lessons/native-cpp-port.md](lessons/native-cpp-port.md)
- [docs/reviews/lessons/state-lifecycle-save.md](lessons/state-lifecycle-save.md)
- [docs/reviews/lessons/testing-qa.md](lessons/testing-qa.md)
- [docs/reviews/lessons/xslt-moduledata.md](lessons/xslt-moduledata.md)

<!-- backlinks-end -->
