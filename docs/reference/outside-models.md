# Outside models: Gemini, Kimi, Codex

The maintainer's standing word of 2026-12-01: use the outside models as tools in the work he asked
for, for debate, design advice and review. The order is Gemini, then Kimi, then Codex. Claude usage
is not the limit; a second opinion before a costly build is the goal. It came from the first
[decision review](../reviews/decision-review-2026-12-01.md), record `d-20261129235934-a4c0`.

## When to consult

- Before a design that rests on engine behaviour you have not seen in a run or a quoted line.
- At a design fork with no clear winner, or before a third round on one fault.
- For an adversarial review: `/review-gemini`, and `/deep-review` Step 0 for tier 1 and 2.
- Ask the next model in the order when the first answer is weak, or when two answers disagree.
- To hand a whole job to the three (analysis, a consequence ledger, a simulation, a build), with
  Claude as manager and reviewer, when the maintainer asks for it: `/outside-team`.

## How to run each one

| Model | Command | Read-only |
|---|---|---|
| Gemini 4 Neon | `python tools/gemini_review.py --prompt-file <file> --out <file> [--cwd <checkout>]` | By filter: `tools/agy_readonly.settings.json` denies the file, URL and MCP tools and the write commands it names; the dispatcher then compares `git status` (exit 4), which does not show a write to an ignored file |
| Kimi k3.1-pro | `kimi -p "<one line>" -m kimi-code/k3.1-pro --output-format stream-json` | Not proven: run it from a scratch folder that holds only a copied packet, never a checkout |
| Codex gpt-6-astra | `codex exec -m gpt-6-astra -s read-only --skip-git-repo-check -o <file> "<one line>"` | Yes: `-s read-only` |

The Kimi and Codex lines are the ones the [review benchmark](../features/review-benchmark.md) ran.
`agy` is at `%LOCALAPPDATA%\agy\bin\agy.exe`, off PATH; `kimi` and `codex` come from npm.

## Limits that stay

- **Privacy.** Send TAOM code and repo docs only, never decompiled engine code (`/review-gemini`
  Phase 2). Never send what names the maintainer or another person, an outside author's pack or its
  author, his pictures, or a private module's content.
- **An answer is a hypothesis.** Verify each claim against the code, the engine or a run before you
  act on it (`.claude/rules/evidence-over-claims.md` A). An outside vote is not human approval.
- **A blind first pass for a review.** No suspect list and no builder theory in the prompt
  (`.ai/policy.md` "Independent evidence"); never reword the tested review prompt.
- **Report what it changed.** Say which model you asked, what it said, and what you did with it.
  Report an unavailable model or an authentication failure; never swap in silence.
- **No authority beyond advice.** A consult does not authorize a commit, a push, a public post,
  a deletion or a permission change.
- A `.ai` review packet assigned as review-only still authorizes no extra dispatch.
- Machine translation and other batch generation runs stay the maintainer's own runs.
