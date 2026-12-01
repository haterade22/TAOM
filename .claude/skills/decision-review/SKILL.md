---
name: decision-review
description: Use at the end of a harness retro, or when asked to review the agent's recorded decisions. Sorts the ledger, builds the review page, records verdicts, proposes rule changes.
---

# Decision review

Turn the decision ledger into better rules. The records, the marks and the store are described in
**[docs/features/decision-ledger.md](../../../docs/features/decision-ledger.md)**: read it first.
The maintainer judges; this skill only sorts, records and proposes.

## Phases

1. **Evidence.** Run `python tools/decisions.py coverage`, then
   `python tools/decisions.py review --since <days since the newest docs/reviews/decision-review-*.md, or 7>`.
   Keep the two numbers coverage prints. Exit 3 from coverage means UNCHECKED: say so and go on.
   Done when you have the paths of `pack.json` and `review.html`.
2. **Sort.** Read `pack.json`. The tool compares forks by their text, so find what it cannot:
   records that answer the same fork in different words with different choices, a reason its
   evidence does not support (open the path or run the command the record names), and a
   prediction that the later commits show false. Record a finding the files prove with
   `decisions.py outcome <id> --result ...`. Run `review` again with `--add <id>` for each record
   you add. Keep the short list at 15 or fewer, strongest mark first; say how many you left out.
   Done when the page holds the final short list.
3. **Present.** Give the maintainer the full path of `review.html` and one line per mark count.
   He chooses a verdict on each card and pastes the answers text into the chat.
   Done when his answers are in the chat.
4. **Verdicts.** For each answer line run
   `python tools/decisions.py verdict <id> --verdict <verdict> --words "<his words>"`.
   Done when `review --stats` counts every answered record.
5. **Promote.** Each verdict other than `good` is a finding. State its root cause in one sentence,
   then propose where the correction goes: CLAUDE.md "Where new knowledge goes" picks the tier,
   and harness-retro.md phase 4 "Form, cheapest first" picks the form. One proposal per message
   (what, pros, cons, recommendation). Edit only on his approval, then run `verdict` again with the
   same verdict and `--promoted <path>`. A finding with no promotion says why in the record.
6. **Narrow.** From the second review on, read `review --stats`. A kind with ten or more verdicts,
   all `good`, is a candidate to leave the capture rule in AGENTS.md: propose it as in phase 5.
7. **Record.** Write `docs/reviews/decision-review-<YYYY-MM-DD>.md`: the window, the coverage
   numbers, the mark counts, and one table row per judged record (`id | fork | chose | marks |
   verdict | promoted to`). Paraphrase the maintainer's words; the repo is public, so run
   `python tools/check_public_text.py` on the file.
