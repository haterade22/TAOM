# Perf method

How to make and judge a performance change. The measuring tool is `tools/perf_runs.py` and the
`[MissionPerf]` heartbeat ([mission-perf-heartbeat.md](../features/mission-perf-heartbeat.md), "Reading an A/B").
"It felt faster" is not a result.

## 1. Pick the move: cheapest first

Try these in order; when an earlier one meets the target, stop.

1. Do not do it. Remove work whose result nothing reads.
2. Do not do it again. Cache it, and key the cache on something stable (never `Agent.Index`).
3. Do less. Fewer agents, fewer ticks, a smaller radius.
4. Do it later. Move it off the mission's first frames or the load path.
5. Do it off the hot frame. Spread it across ticks or run it on a timer.
6. Do it concurrently. Engine calls stay on the main thread; a write back goes through `DeferredCallbackQueue.RunOrDefer` ([csharp-architecture.md](../../.claude/rules/csharp-architecture.md)).
7. Do it cheaper. A cheaper algorithm or allocation-free path, last.

## 2. Freeze the harness

Fix one scene, one save or custom battle, one build type and texture quality. The harness prints a
count of the work it did (agents spawned, ticks run, items processed) next to the metric. Do not
change it between attempts; `compare` refuses groups whose `[PerfContext]` build or texture quality
differ.

A test battle for TAOM code holds beasts among many soldiers (about 180 wargs, 2,000 agents in all). A cost that grows
with beasts times soldiers does not show in a battle without beasts, nor in a beast battle of 400 agents (#1717).

Before each timing run, list the busiest processes (`Get-Process | Sort CPU -desc | select -first 8`) and end or wait out
anything that is not the game. End only a process that you started; ask the maintainer about any other. A stray `python` started through the Store alias by a `python3` call ran 26 hours on one
core and made the numbers of a whole day of yotthani's runs provisional, while the structural findings stayed valid (yotthani, `yotthani/MithrilForge` `docs/perf-audit/profiling.md`@ea7a7bfb
lines 72-74, 83-84 and 86-87; [lesson](../reviews/lessons/build-tooling-workflow.md), "A stray process that eats a core"). When kernel
(ETW) sampling loses events, the same file's fallback is a Very Sleepy user-mode capture with module load addresses saved,
mapped to Ghidra function ranges (`python tools/native_decompile.py` is TAOM's side of that lookup).

## 3. The metric

The median of at least 5 runs per side, A and B alternated (A, B, A, B), never one run. The runs come from `/game-run`; when no run is possible, the result is UNVERIFIED, never estimated. The tool
also flags rows from mixed scenes, a metric with fewer than 5 values in a group, and a group that
holds two values of a shown setting (`settings` line: shadow type, filtering, quality) as inconclusive.
Capture with:

```
python tools/perf_runs.py <logs...>
python tools/perf_runs.py compare --a <logs without the change...> --b <logs with it...> --scene <scene id>
```

A gap inside the run-to-run range is no measurable difference.

Measure TAOM's own run-to-run spread before trusting a window that is fixed in time: two identical runs of one scene, same
build. yotthani's two identical runs of 01.10.2026 were 25 % apart in a fixed window because the clash came at different times, and
4 % apart when compared per fight phase (ms per frame, bucketed by active agents: 900 to 1000, 700 to 899, 500 to 699, under
500; a phase counts when every run holds at least 10 s of it) (`docs/perf-audit/scenarios/s1.md`@ea7a7bfb line 30, one scenario,
game 1.5.3). `tools/perf_runs.py` cuts its steady windows from `t >= 30 s` with `active > 0` and does not bucket by agent
count (its header describes no phase bucket). TAOM's own spread, measured on 2026-12-02 over five equal battles of `roles_full` (1,851 soldiers, v1.5.7,
Debug): median `avgMs` 11.97 to 13.18, `p95Ms` 14.77 to 16.77, `mainMs` 9.45 to 10.84. So an A/B of five runs a side sees a gap of about 1 ms a frame, and no smaller one.

## 4. Prove the work ran

Before trusting a number, confirm the work happened inside the timed region: the mission ticked
(steady windows exist, `active` above 0, the heartbeat reached `t=+30s`), and the harness's work
count matches the baseline. A timing for a path that never ran is the usual false win. Check that
the faster path gives the same result against something the change did not touch (a test, the
baseline's output), never against a second copy of the changed code.

Prove the control the same way: name the log line that the "off" side must write, and read it in each of its runs. A switch that was set
is no proof. A trial reads the role options as on, and a data block that stayed in the file held a gate open
([RCA](../reviews/rca-role-effects-control-2026-12-02.md)).

## 5. Stop rule

Pair a target with a floor on attempts, for example "at least 15% lower median `avgMs` and at least
5 attempts", so a lucky first win cannot end the run. Do not relax the target to meet it. Stop early
only when the remaining ideas are marginal, and say so.

## 6. One row per attempt

| id | hypothesis | change | before | after | verdict |
|---|---|---|---|---|---|

The hypothesis names a mechanism ("the AI tick scans every agent past 15 m"), not "try caching".
Keep the change only when the metric moves past noise and the tests stay green. A change that only
"might help" is reverted in full.

## 7. Name the limiter

Say why the number moved or did not: main-thread bound (`mainMs` near `avgMs`), render bound
(`renderMs` near `avgMs`), the frame limiter, GC (`gc2` per minute). A result with no nameable
limiter is reported as inconclusive, with the gap named.

## 8. Worth its cost: the acceptance criteria

Mike, 2026-12-02: "Sometimes things are not worth implemented because the performance or
optimization may be too severely impacted and I think we need a criteria of what that means." A
battle or campaign mechanic ships only when it passes every design gate below and its measured cost
lands in the green or amber band. Looks or depth never buy a red result.

**Design gates**, checked before the first edit and again in review. A design that fails one is
changed before it is built, or dropped:

1. The cost is stated: the trigger (a hit, a frame, a spawn, a timer), the agents it touches, its cap,
   its thread and what it allocates (the csharp-architecture.md row "Runtime cost before design").
2. Off costs nothing. With its setting off or no data row, a hot path does one flag test and no more.
   A unit test proves it.
3. A path that runs per hit, per frame or per agent allocates nothing in steady state: its buffers are
   sized once per mission or per process. A unit test measures it with `AllocationCounter`
   (`Main/Features/MissionPerf/AllocationCounter.cs`) and takes the smallest of a few runs that start from the
   same state: a collection on another thread can add up to 8 KB to one reading.
4. Per-frame work has a fixed cap that does not grow with the battle (a table of N entries, M updates
   a frame). The design names the cap.
5. A per-hit path makes no engine call, no `IoC.Resolve`, no log line and no LINQ or string work. The
   hit callback can run on a thread the engine chooses, so engine writes wait for the main thread
   ([threads](../reference/engine/mission-frame-threads-and-native-costs.md)).
6. A proximity query runs on a timer, never per agent per frame, with a radius of 15 m or less: past
   15 m the engine's search checks every agent on the field (`dread_aura_config.json`,
   `_comment_profile`).
7. An engine recalculation (agent driven properties, a formation arrangement) runs only when its input
   changes, never each frame, with a cap per frame.

**Measured bands.** Two numbers decide the band:

- **The budget.** Per-hit cost is a stopwatch benchmark of the pure path, multiplied by the calls a
  frame counted in a game run. Per-frame cost is the mechanic's own `[TickProfile]` time.
  Together they give the mechanic's main-thread ms a frame in the 900 to 1,000 active agent phase.
- **The A/B** (sections 2 to 5): setting off against on, in the largest battle the mechanic takes
  part in. This catches the cost the budget cannot see, such as engine work that a TAOM call starts.

| Band | Budget at 900 to 1,000 agents | A/B (median `avgMs`, `p95Ms`, hitches) | Verdict |
|---|---|---|---|
| Green | at most 0.1 ms a frame | every gap inside run-to-run spread | Ships |
| Amber | 0.1 to 0.3 ms a frame | every gap inside spread | Ships only when the mechanic is core to its feature. The commit body names the numbers and the trade-off, and Mike is told |
| Red | above 0.3 ms a frame | or any gap past spread, or more hitches than A's spread | Does not ship. Lower its rate, radius or cap and measure again, or drop it |

Why these numbers: a large measured battle ran 15.5 ms a frame
([threads](../reference/engine/mission-frame-threads-and-native-costs.md), line 517), so 0.1 ms is
under 1 percent and 0.3 ms is about 2 percent of it. A battle runs dozens of TAOM mechanics, so the
budget is per mechanic. Run-to-run spread in a game can be 4 percent of a frame (section 3), wider
than both limits, so a green A/B alone never proves a mechanic is cheap; the budget is the finer
check.

**An unmeasured cost** is no reason to drop an idea (Mike, 2026-11-28): build it, name the test or
run that measures it, and take the measurement before it ships. Until then its band is UNVERIFIED,
never green.

### Campaign paths

The battle units above do not fit the campaign map. There the metric is real ms per campaign hour at
the fastest map speed, and each path gets a tier by how often it runs:

| Tier | Runs | Examples | Gates |
|---|---|---|---|
| H1 | per party per campaign hour, or per scored candidate | an AI think, a target score, a party tick; a GameModel override until its callers are counted | No allocation per call; no scan over all parties, settlements or heroes inside the call (cache a map-wide result per hour, day or event); no `IoC.Resolve`, reflection or config read per call; work bounded by a small fixed set (one realm's armies, one fort's villages) |
| H2 | per settlement, village or clan per day, or per UI refresh | a daily settlement update | Bounded by the settlement's own villages, parties and items |
| H3 | per event | a siege start, a war declared, a game load | A whole-map pass is fine; state its size |

Bands: green and amber use the battle levels, 1 and 2 percent of the real ms per campaign hour.
The time one H1 call may take is `0.02 x (real ms per campaign hour) / (calls per campaign hour)`,
with the calls counted by an `OutcomeCounter` (`Main/Core/Logging/OutcomeLog.cs`).

Tooling owed: the map profiler (`[MapProfile]` every 5 s, off by default; Battle Load Diagnostics
settings) times the campaign tick and each listener by owner, but nothing yet turns it into ms per
campaign hour, and `tools/perf_runs.py` does not read it. Until a run can give that number with the
call counts of the AI hot paths, the static gates carry the campaign side.

### In review

Lens 3 of `/deep-review` judges a change with the design gates and the bands above, plus this table
for the costs that a band cannot show. The limits were set on 2026-12-02 for the performance search of
that day; the maintainer can change them.

| Cost | LOW: one line, no fix asked | MEDIUM | HIGH |
|---|---|---|---|
| Steady, per frame | under 0.1 ms | amber band | red band |
| One long frame on a path players meet | under 20 ms | 20 to 50 ms | over 50 ms |
| A load, a save or the start of the game | under 1 s | 1 s or more | it grows with the age of the campaign |
| Memory kept after its screen, mission or campaign ended | under 50 MB | 50 MB or more | it grows without a limit |
| A design gate above that the change breaks | never | always, and fixed in the change | when its cost is in a row above at HIGH |
| Growth with a number that a player, a map or a battle size sets | linear, with a cap | linear, without a cap, on a hot path | faster than linear, and the worst supported case passes a limit above |

A cost with no measurement is arithmetic: the calls in the worst supported case times a unit cost that was
measured or read from the body. It is reported with the test or run that would measure it, and UNVERIFIED
when neither number is known.

**Where the cost was.** Eight recorded runs of 2026-12-02 (optimized build, one fast desktop, recordings in
`E:/Temp/perf-series/2026-12-02`), the code search of that day and the issues named give the weights for a review:

- In battles without many wargs, all mission behaviours in `Mission.OnTick`, the base game's included, took 0.41 ms of
  a 9.1 ms frame with 1,116 agents; the attack trees of 200 creatures among 398 agents took 0.36 ms
  on average. The number leaves out work inside engine
  callbacks (hits, models, patches), and the frame was at the limit of a frame generator, so the true frame
  was shorter. In six battles of 1,850 soldiers on the same day it was 0.54 ms in an optimized build and
  0.70 ms in the debug build that players run, with no difference in frames per second.
- With many wargs among many soldiers the same tick is the largest TAOM cost found in a battle. One player's log (v1.5.7,
  20 battles of 1,000 to 2,032 agents): 0.8 to 1.6 ms a frame without wargs, 2.9 to 7.3 ms with 131 to 228
  ([table](../reviews/engine-modernization-2026-12-02.md#measured-the-same-evening)). By code, each ridden warg collects
  every agent within 60 m in each frame to answer yes or no; its share of the tick is not measured (#1717).
- Garbage collection took 0.12 % of the time in play in the battle and 1.2 % on the map. A saved allocation
  outside a per-hit, per-frame or per-agent path is therefore not worth a finding.
- Players met single long frames: a border redraw of up to 124 ms (#1702: each added triangle made the engine
  scan the whole mesh again, so a tile cost the square of its size; built in parts it takes 8.7 ms). On another PC with game 1.5.3
  (`docs/reference/engine/campaign-tick-time-and-party-ai.md`): culture conversions of 78 ms in one daily tick (#1696)
  and a chain of war votes inside one declaration, 219 ms in the worst second (#1697).
- A siege stood still for 21 s (#1693). An engine search that calls itself for each empty slot and keeps no result
  reproduces the delay; that it was the cause in that battle is a hypothesis.
- A save stops the whole campaign: 2.0 to 3.1 s each in one player's log, 9.6 to 10.6 s in another's, both v1.5.7 (#1713).
- The load: a stylesheet that ran cold (1.5 to 2.4 s, #1696), and one patch parameter, `__originalMethod`, on a
  method that a save calls about 919,000 times (0.15 to 0.29 s, #1694).
- Memory stayed: front-end pictures of up to 120 MB and 112 MB that no code released (#1696).
- Content cost more than code: the life of one scene's ash particles took 2.7 ms of the main thread, and 527
  lights about 2.6 ms of the render thread.

Adapted from backnotprop/pstack (MIT); the independent-check line in section 4 from morluto/rea (MIT).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/mission-perf-heartbeat.md](../features/mission-perf-heartbeat.md)
- [docs/INDEX.md](../INDEX.md)

<!-- backlinks-end -->
