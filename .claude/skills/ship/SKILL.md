---
name: ship
description: Use when a C# change (2+ files or a feature module) or any XML/XSLT change is ready to merge. Runs /verify, /deep-review, fixes, /review-gemini on a go-ahead, close-out.
argument-hint: [feature-name]
---

# Ship a Feature (completion workflow orchestrator)

Run the **mandatory** completion sequence from [completion-workflow.md](../../../docs/ai-includes/completion-workflow.md) end-to-end. This skill exists because a sequence written only as prose gets steps silently skipped: the RCA history (`docs/reviews/rca-crash-report-2026-05-25.md`) shows a 60-file feature shipped with unfixed HIGH/MED findings because Phases 2 and 4 were skipped.

## When to invoke

- A C# feature or fix touching **≥2 files or any feature module**, or any XML/XSLT change (repo or live install), is ready to merge.
- **Skip for** one-line C# fixes and config/docs-only changes; running the review lenses plus the outside reviewer on those is wasteful. An XML-only change still gets `/deep-review` (CLAUDE.md Skills: every commit touching C# or XML); the outside review on it is the user's call.

## Phases (do not skip any — each exists because the prior proved insufficient)

### Phase 1 — Build & internal review
1. `/verify` — build + tests must pass. If red, stop and fix.
2. `/deep-review $ARGUMENTS`: its Step 2 sets the tier, the lenses and the waves.
3. Handle findings as `/deep-review` requires.

### Phase 2: Outside adversarial review (explicit go-ahead only)
4. `/review-gemini`: writes the blind prompt and dispatches Gemini read-only in the background (two runs at tier 1); tells the user once what was dispatched.
5. The harness notifies on completion: auto-resume, cross-examine and verify each finding against TAOM source (engine claims with `taom-src`), implement confirmed fixes.

### Phase 3 — Self-review of our fixes
6. `/review-gemini` again against the post-fix diff when a fix was for a CRITICAL or HIGH. Verify + fix. Write the Phase 3e RCA for a confirmed bug that is CRITICAL or HIGH, reached a player or repeats a recorded cause; Step 3e in `.claude/skills/deep-review/SKILL.md` has the rule, and a systemic MEDIUM or LOW finding gets a lessons entry only.

### Phase 4 — Close out
7. `/verify` — final build + tests green.
8. The issue exists before the closing commit, opened on Mike's word when work starts (per `/issue`). Close it with the final commit. Work already done without an issue: ask Mike; if he declines, the commit body says so.
9. Write/update `docs/features/<name>.md`, including `## Record` and `## How to verify in game`, and run the [knowledge steps](../../../docs/ai-includes/completion-workflow.md#knowledge) 4 and 5. An in-game check still owed goes there as steps before the issue gets `triage-needs-ingame`.
10. Write the commit body as the changelog entry; `/release` generates `CHANGELOG.md` from it.
11. If the work ran in a worktree, run `python tools/worktree_audit.py` once it lands and report its bucket for that worktree. Remove nothing without Mike's word.

## Gotchas
- `/review-gemini` sends the change to an outside model: confirm with the user before Phase 2 unless they already authorized the ship.
- Do not commit before Phases 1–3 are clean — they are blocking gates.
- This skill **invokes** the sub-skills; it does not reimplement them. Treat each sub-skill's SKILL.md as the source of truth for that step.
