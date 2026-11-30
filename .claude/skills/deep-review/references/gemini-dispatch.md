# Outside pre-review dispatch (Gemini)

Step 0 of `.claude/skills/deep-review/SKILL.md` sends you here once the pass is triggered and authorized. Do these in order, then go to Step 1 without waiting. A later outside pass of the same review (a Step 2d cross-examination, the fix-loop re-review) is dispatched the same way with one run.

1. Write the diff to `docs/reviews/raw/gemini-prereview-{feature}-{date}.patch` (`git diff <base> > <path>`; the folder is gitignored) and name any untracked file of the change, because a diff does not show it.
2. Copy `.claude/skills/review-gemini/references/prompt.md` to `docs/reviews/raw/gemini-prereview-{feature}-{date}.prompt.md` and fill its three slots: the base, the patch path, and the author's description in the author's words.
   - **Blind:** no suspect list, no builder theory, no hint of where to look. The reviewer inherits any premise in the prompt and returns it confirmed.
   - **Do not reword the "How to review" block.** Its wording is the measured one: a sentence that punished a wrong finding cut one reviewer's verified findings from 3 or 4 for each run to 0.1.
3. Run via Bash, from the checkout under review:
   ```
   command: python tools/gemini_review.py --prompt-file docs/reviews/raw/gemini-prereview-{feature}-{date}.prompt.md --out docs/reviews/raw/gemini-prereview-{feature}-{date}.md [--runs 2]
   run_in_background: true
   timeout: 7200000  (an unattended run stops a background command at its timeout, 2 h at most)
   ```
   - `--runs 2` at tier 1 (the tier table), so the output is `…-1.md` and `…-2.md`: merge the two finding lists. One run is one sample.
   - A worktree: add `--cwd <worktree>`; the prompt and patch paths are then relative to it.
4. When the job notifies, read the output. Its first lines are the run record; a first line `INVALID:` means no usable answer (exit 3): report the reason and name the pass as owed. Exit 4 means the working tree changed during the run: stop and read `git status` first.
5. Engine-dependent claims arrive in the report's `unverified` list, because no engine code is sent to an outside model. Give them to lens 2, or settle them with `pwsh tools/taom-src.ps1 path <Type>`.

Full dispatch semantics and the traps the dispatcher closes: `.claude/skills/review-gemini/SKILL.md` Phase 2.
