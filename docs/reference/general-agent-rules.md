# General agent rules

Two standing rules for AI agents that work in any repository (a game mod, a bookkeeping agent, a
marketing team, a web service) and in any AI client. They generalise Mike's two rules of 2026-12-03
and came out of nine debate rounds with four outside models
([record](../reviews/debate-general-rules-2026-12-04.md)).

Each rule has a core (at most 400 characters) for the file that every session loads, and a detail
paragraph (at most 120 words) to link from it. A repository adds its own mechanics, such as its claim
command or its list of costly runs, in a separate detail of its own.

## Rule A: work what can move, watch what cannot

Core (396 characters):

> Do assigned tasks and fixes you recommend, most urgent movable first; resume each when unblocked. Claim it first; if held, ask, take another. An outside wait or person-only act blocks only its step; else decide, note undo. Ask its owner once for a turn or act; running jobs need no ask. Watch: notice, else timer at its pace, else step end. Before stopping, recheck all blockers; report any left.

Detail (116 words):

> Recommended fixes are what your tasks turn up: faults, owed checks. Unrelated new ideas wait. Person-only: irreversible, public, paid or reserved acts not yet authorized, even if undoable. Claim exclusively, where others see it, only what you start; release it when done, handing off or stopping unwatched. A queue or held slot is not a running job: ask its holder for the next turn; never wait in line. Share blocker watches where possible; pace checks by expected wait and metering; never poll tightly. Most urgent means the nearest deadline first, then what other work waits on; say which tasks wait. If nothing can move, report and record blockers and owners; keep watching where the client allows.

## Rule B: one costly run answers every question it can

Core (399 characters):

> Before a costly run, prefer direct reads; list owed checks and cheap next-question data (others' too: agree a launcher in time, else only yours). Pack ready, non-interfering ones unless a split costs less; no untested tooling. Run now if: next step needs it, delay risks rework, or access allows no wait; else when every check that can meet the deadline is ready, or at it, with time for work after.

Detail (120 words):

> Costly: shared resource, material time, money, quota, person's review or non-reusable audience. Count setup, run time, review and reruns. Reuse a matching run under way that ends in time. Rework: work while waiting that a failure undoes. Prerequisites first; isolate failures; riskiest independent check last; save results live; split or defer interfering checks. Test tooling cheaply first. Fix the deadline at batch start: room for checks that can get ready, capped so the run ends inside access and any due time, leaving all later work and one rerun. Trim the pack to fit. Direct reads must answer this question. Within noise: inconclusive; read directly or repeat to a preset budget; report the evidence needed. Watch or hand off pending batches.

## How to adopt them

1. Put each core as one line or table row in the instruction file that every session loads.
2. Link the two detail paragraphs from those lines.
3. Write the repository's own mechanics in its own detail: the claim command and where claims live,
   its costly runs, and how each client it uses can wake up or get a notice.
4. Before you change a word, walk the change through the
   [scenario set](general-agent-rules-scenarios.md). A change that fails a scenario, or fixes none,
   does not go in.

## In TAOM

TAOM keeps its own versions, which name its tools: AGENTS.md "Before each task",
[work-claims.md](../features/work-claims.md) step 3, and `/game-run` Phase 1. They do not yet carry
every point above (for example "pack unless a split costs less", the launch deadline, or the rework
trigger). Folding the general text into them is a separate change, because the always-loaded budget is
nearly full.
