# Step 3 template

Step 3 of `.claude/skills/deep-review/SKILL.md` compiles the review in this template. Step 4 fills in the three IMPROVEMENTS lists and the VERDICT.

## The compiled review

```
DEEP REVIEW REPORT
===================
Feature: [name or "uncommitted changes"]
Date: [today]

Scope:   [C#/C++, XML/XSLT, scripts, harness, docs; live files swept since <time>]
Blast radius: [N types checked with graphify affected, M callers outside the diff / UNCHECKED (why) / NOT IN SCOPE (XML only)]
Waves:   [which agents ran in which wave]

STANDARDS:     [PASS/FAIL — N violations / NOT IN SCOPE / SKIPPED BY TIER]
ENGINE:        [PASS/FAIL — N findings, F facts (U unverified) / NOT IN SCOPE / SKIPPED BY TIER]
RUNTIME COST:  [PASS/FAIL — N issues (H high, M medium, L low), U unmeasured / NOT IN SCOPE / SKIPPED BY TIER]
COMPLETENESS:  [COMPLETE/INCOMPLETE — list missing items / SKIPPED BY TIER]
DATA FLOW:     [PASS/FAIL — N gaps, N inconsistencies / SKIPPED BY TIER]
DESIGN:        [N KEEP proposals (A apply, F follow-up) / ALREADY OPTIMAL / SKIPPED BY TIER]
XML:           [PASS/FAIL — G gates (F failed, X not run), N findings / NOT IN SCOPE / SKIPPED BY TIER]
TOOLING:       [PASS/FAIL — N findings / NOT IN SCOPE / SKIPPED BY TIER]
GATES:         [green on this diff (which run) / RED: which gate, fixed or in SCOPE NOTES]
OUTSIDE:       [N findings, C confirmed, R refuted in Step 2d / NOT AUTHORIZED (owed before merge) / SKIPPED BY TIER]

─────────────────────────
DETAILS
─────────────────────────

[Agent 1 results — Standards]

[Agent 2 results — Engine behaviour, with the list of engine facts]

[Agent 3 results — Runtime cost, with the cost table]

[Agent 4 results — Completeness]

[Agent 5 results — Data Flow]

[Agent 6 results — Design & Elegance]

[Agent 7 results — XML & ModuleData Integrity, incl. OWED in-game checks]

[Tooling correctness results]

─────────────────────────
ACTION ITEMS
─────────────────────────
1. [Most critical issue first]
2. ...

─────────────────────────
IMPROVEMENTS (Step 4)
─────────────────────────
APPLIED:     [file:line, what changed, the test that proves it]
NOT APPLIED: [file:line, one-line reason each]
FOLLOW-UP:   [pre-existing code outside the change; its issue number, or why none is filed]

VERDICT: READY FOR COMMIT / NEEDS FIXES
```

- If the verdict is NEEDS FIXES, list the fixes needed in priority order.

## The outside review section (Step 0 and Step 2d)

When Step 0 ran, the compiled review holds the outside findings as their own section, after Step 2d:

   ```
   OUTSIDE REVIEW (Gemini, N runs):  [PASS/ISSUES — N findings]
   CONFIRMED:  [finding, severity after cross-examination, the line you read]
   REFUTED:    [finding, the line or project rule that refutes it; "added to Known intended states" when it was]
   UNVERIFIED: [engine-dependent claims and who settles each]
   SPLIT:      [a finding the two sides disagree on, as one question for Mike]
   ```
