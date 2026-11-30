# Cross-examination

A finding is a hypothesis until a second reviewer has tried to refute it. In the reviewer benchmark
this step removed a false finding and corrected the orchestrator's own verdict on two of six findings.

## Procedure (`/deep-review` Step 2d, `/review-gemini` Phase 3)

1. **Outside findings:** check each against `.ai/review-reference.md` "Known intended states", then
   launch one `deep-reviewer` with the text below and the outside finding list.
2. **Each Claude CRITICAL or HIGH:** save the text below with the finding as a prompt file under
   `docs/reviews/raw/` and send it to Gemini (`python tools/gemini_review.py`, one run). Only that
   class is costly enough to earn the second provider.
3. **A REFUTE with a quoted line** that you re-read and agree with drops the finding: name it in the
   report under REFUTED with that line. When the refuted claim can come back (the reviewer lacked a
   project rule), add one line to "Known intended states".
4. **A split verdict** (one side CONFIRM, one REFUTE, both quoting real lines) is not settled by a
   vote. Re-read the code; if it stays open, it goes to Mike as one question.
5. **A HIGH or CRITICAL names the caller or path that makes the fault visible to a player.** One that
   an outer handler or a guard contains is rated lower.

## The text

```
ROLE: cross-examiner. Another reviewer reported the findings below on the change in scope. You do
not know who. Test every finding against the code in this checkout and give a verdict. Try to refute
each one. Agreement between reviewers is not evidence: a finding is true only if the code shows it.

Read-only. No build, no tests, no network. Read `.ai/review-reference.md` "Known intended states"
and "Intentional Patterns" first: a finding that names one of those is REFUTE.

Verdicts:
- CONFIRM: the code shows the claimed defect. Quote the line, with path and line number.
- REFUTE: the claim is wrong, or it describes intended, unchanged or harmless behaviour. Quote the
  line or the project rule that shows it.
- UNVERIFIED: it cannot be decided from this checkout (for example it depends on engine behaviour).
  Say what evidence would decide it.

For each CONFIRM give your own severity. A HIGH or a CRITICAL needs the caller or path that makes the
fault visible to a player; if an outer handler or a guard contains it, rate it lower and quote that line.

OUTPUT, one line for each finding, then nothing else:
<finding id> | CONFIRM / REFUTE / UNVERIFIED | <severity or -> | <path:line "quoted line"> | <one or two sentences>

FINDINGS:
<paste the finding list: id, severity, path:line, claim, evidence>
```
