# Outside models: Gemini, Kimi, Codex, Grok

The maintainer's standing word of 2026-12-03: use the outside models for as much of each task as they
can do, to save Claude usage and to get the value of the subscriptions he pays for. It covers the work
he asked for, whole jobs included. It widens his word of 2026-12-01, which covered debate, design advice
and review only ([decision review](../reviews/decision-review-2026-12-01.md), record
`d-20261129235934-a4c0`). The order is Gemini, then Codex, then Kimi, then Grok (his order of
2026-12-02, after the benchmark series of that day).

Check Grok's work more than the others': it was last in that
[benchmark series](../features/review-benchmark.md). Read the code behind every claim it makes, the
ones you will not use included, and never let its answer be the only support for a decision.

## The first share

At the start of each task, and again when a new piece appears in it, name the pieces that a model below
can do and send them out in one message, in the background. Do the rest while they run.

| Piece | First | Then |
|---|---|---|
| Read many files and report what they do, with quotes | Codex | Gemini |
| A census: each reader and writer of a state, each place that states a fact | Codex | a script checks each row |
| A design, a consequence ledger, a plan | Gemini | Grok for a blind second answer |
| Code, tests or documents as a diff in the reply | Gemini | Codex and Grok review the diff blind |
| A review of a finished change | Gemini, with the `/review-gemini` prompt | Codex and Grok, with the same prompt |
| One narrow question on a few files | Kimi, from a copied folder | Codex |

Claude keeps the packet, the check of each claim, engine facts and engine code, live modules, builds and
suites, git, public text and the decision. A `/deep-review` lens stays a Claude reviewer: an outside
review is added to the gate and does not replace it.

Keep a piece when the packet and the check cost more than the work: an edit of a few lines, one Grep, a
fact already in the conversation. When the final report names no outside model, it says why in one line.

## When to consult

- Before a design that rests on engine behaviour you have not seen in a run or a quoted line.
- At a design fork with no clear winner, or before a third round on one fault.
- For an adversarial review: `/review-gemini`, and `/deep-review` Step 0 for tier 1 and 2.
- Ask the next model in the order when the first answer is weak, or when two answers disagree.
- To hand a whole job to the four (analysis, a consequence ledger, a simulation, a build), with
  Claude as manager and reviewer: `/outside-team`.

## A debate

The form the maintainer asked for on 2026-12-03: every outside model attacks both plans and must offer a
better one, then Claude reviews them all and builds what it agrees with.

1. Collect the facts first, each with its file and line, in a folder that both planners read.
2. Write two real plans that did not see each other: yours, saved before you open the other, and one from a
   fresh agent that gets the facts and no hint of your idea.
3. Send one packet with both plans, unsigned, to all four models. Each owes three things: the strongest
   attack on each plan with evidence, and a third plan that is better than both, with its cost and its risk.
4. Check every claim Grok makes in the code, not only the ones that matter (the rule at the top of this
   file), and the claims that matter from the other three, then decide. Record what you took, from whom, and what you
   refused and why (`python tools/decisions.py log`), and build. No option list for the maintainer.

## How to run each one

| Model | Command | Read-only |
|---|---|---|
| Gemini 4 Neon | `python tools/gemini_review.py --prompt-file <file> --out <file> [--cwd <checkout>]` | By filter: `tools/agy_readonly.settings.json` denies the file, URL and MCP tools and the write commands it names; the dispatcher then compares `git status` (exit 4), which does not show a write to an ignored file |
| Kimi k3.1-pro | `kimi -p "<one line>" -m kimi-code/k3.1-pro --output-format stream-json` | Not proven: run it from a scratch folder that holds only a copied packet, never a checkout |
| Codex gpt-6-astra | `codex exec -m gpt-6-astra -s read-only --disable plugins --disable apps --disable computer_use --disable browser_use -c mcp_servers.node_repl.enabled=false -c mcp_servers.filesystem.enabled=false -c mcp_servers.git.enabled=false -c mcp_servers.ilspy.enabled=false --skip-git-repo-check -o <file> "<one line>"` | Shell commands: yes, `-s read-only`. Plugins and MCP servers are outside that sandbox, so the flags switch them off. The last three name servers of this repo's `.codex/config.toml`: leave them out in a folder without that file |
| Grok 4.7 | `python tools/grok_review.py --prompt-file <file> --out <file> [--cwd <checkout>]` | By tool list: three read tools and deny rules, no OS sandbox on Windows; the dispatcher then compares `git status` (exit 4) |

The Kimi and Codex lines are the ones the [review benchmark](../features/review-benchmark.md) ran.
`agy` is at `%LOCALAPPDATA%\agy\bin\agy.exe`, off PATH; `grok` is at `~/.grok/bin/grok.exe`; `kimi` and `codex` come from npm.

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
- **No authority beyond the task.** An outside model's answer or diff does not authorize a commit, a
  push, a public post, a deletion or a permission change.
- A `.ai` review packet assigned as review-only still authorizes no extra dispatch.
- Machine translation and other batch generation runs stay the maintainer's own runs.
