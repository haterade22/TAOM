# Agent 3 lens: Runtime cost

Review what this change costs the player while the game runs: frame time, single long frames, load and
save time, and memory that stays. Other lenses judge whether the code is correct.

FILES: the list in your spawn prompt.

**Read first:** `docs/ai-includes/perf-method.md` section 8. Its design gates are findings when the change
breaks one, its bands and its "In review" table give the severity, and "Where the cost was" gives the
weights: players met long frames, searches that grow, slow loads and pictures that stay. A few saved
allocations outside a hot path are no finding.

**Build the cost table before you judge.** One row for each runtime path the change adds or changes:

| Path | Trigger and the line that proves it | Calls in the worst supported case | Work per call | Thread | Allocates | Cap |
|---|---|---|---|---|---|---|

Follow the callers up to the tick, the event's raise site or the UI refresh; never take the trigger from a
name. Worst case: a battle of 2,000 soldiers with creatures, a map of 3,500 parties and 1,300 settlements, a
campaign of several years.

CHECK:

1. **Bursts.** Work for every item that comes due together: all towns on one day, all allies inside one
   event, every tile after one fief changed, the first frame of a battle or of the map. It needs a limit for
   each frame or each campaign hour, and the limit is tested inside the largest single piece of work, not only
   between two pieces. A handler that causes its own event again multiplies.
2. **Growth.** For each loop, nested loop, recursion and engine query, name the number it grows with and the
   input that makes it worst. Look for an engine call in a loop whose body walks all that the loop built so far
   (`Mesh.AddTriangleWithVertexColors` closes the whole mesh after each triangle), a recursion that keeps no result, a nearby-agent query past 15 m (the
   engine then walks every agent), a `Find` or `FirstOrDefault` over all parties, heroes or settlements inside
   a call that runs often, and a raised engine limit whose consumer scans more for it.
3. **A shared host at its new size.** When the change adds members to a list that something else walks each
   frame (a behaviour tree schedule, an event's listeners, a tracker), cost the host at the new count too.
4. **Before the early exit.** Read each per-frame or per-hit method from its first line and mark the statement
   where the cheap exit fires. Everything above it is the steady cost: a key string, a service resolve, a
   settings read, an engine wrapper, a lock. With the feature off, or with no data row, the cost is one flag
   test.
5. **An engine call costs what its body does.** Open it (`pwsh tools/taom-src.ps1 path <Type>`) before you call
   it cheap or expensive. `FaceGen.GetRaceNames()` clones an array, `MBAgentVisuals.GetSkeleton()` builds a
   wrapper with a lock and a finalizer (1.5 to 2 µs), `InputContext.IsKeyPressed` allocates, and text that is
   resolved allocates. `Agent.Position`, `IsActive()`, `State`, `Health` and `MountAgent` are pointer reads:
   never report those. Costs: `docs/reference/engine/mission-frame-threads-and-native-costs.md`
   sections 4 and 5 (measured) and 9 (estimated).
6. **Patches.** The trigger is the target's: count its callers, the engine's included. A patch that binds
   `__originalMethod` pays about 63 ns and 241 bytes on every call (`__args` builds an array too), so above a few thousand calls
   per session it gets the original only on the rare path. A finalizer adds a try block to every call, and
   PatchShield adds its own. Reflection is resolved once, in a static field.
7. **Per hit, per frame or per agent: no allocation in steady state,** proved by a test with
   `AllocationCounter`. Usual sources: a lambda that captures, `List.AddRange` (a temporary array on .NET
   Framework), LINQ, an interpolated string, `Enum.ToString()`, an adapter built for each question. An MCM
   settings read goes through a cached accessor with a row in `HotPathSettingsProvidersTests` or
   `CampaignHotPathSettingsProvidersTests`; `IoC.Resolve` is cached lazily.
8. **Locks and shared values.** A lock or a `ConditionalWeakTable` lookup (it locks on .NET Framework) inside
   an engine parallel loop, or on a question that thousands of parties ask, is a finding. A value with a
   version is published as one immutable object; a version that is stored before its values gives a second
   thread old values under the new version.
9. **Caches.** The key holds everything the answer depends on, an event that changes the answer clears it, and
   it has a size limit. A cache also needs a win: the time of one call times the calls, against its added code.
10. **Memory that stays.** Pictures, sprite categories, movies and scenes are released when their screen or
    mission ends. A collection that grows with game events has a limit. A static or a singleton that keeps a
    `Hero`, an `Agent` or a campaign object keeps the whole finished campaign in memory, even with a time limit.
11. **Load, save and start.** Multiply the work per record by the records of a late campaign. Work that is slow
    only the first time (a compiled stylesheet, an assembly scan) can run ahead of need, on a thread that writes
    nothing the game reads.
12. **Diagnostics.** A trace that is on by default, or that was added for one report, names its cost while on
    and the issue that removes it. Before you propose a lower log level, say what happens to that line in a hard
    crash: `FileLogger` writes warnings, errors and the tags in `DurableInfoTags` to the OS at once, on purpose,
    and queues the rest. 1,287 durable lines cost 145 ms in one battle load
    (`docs/reviews/rca-battleload-agentbuild-2026-08-03.md`).
13. **Claims.** "Faster", "cheap" and "no cost" in the change, its comments or its commit body need the bodies of
    both the old and the new path, or a measurement in the build that players run. A saving below the LOW limits
    that adds code is rejected (`.claude/rules/simplicity-criterion.md`).

C and C++ files: the list is `.claude/rules/native-cpp-ports.md`; apply it, and checks 1, 2, 4 and 12, to
every function the engine calls. Scripts under `tools/` and `.claude/hooks/`: only checks 2 and 11, for a script
that a hook, a gate or the game start waits for.

OUTPUT FORMAT:
- The cost table.
- Each finding: file:line; the check number; the arithmetic (calls times cost) or the measurement; severity from
  the "In review" table; the fix as a code sketch, cheapest move first (perf-method.md section 1); Behaviour
  PRESERVING or CHANGING with the test that proves it; Scope APPLY (changed code) or FOLLOW-UP (older code).
- UNVERIFIED costs, each with the test or run that would give the number.

With no finding, give the table and say "NO RUNTIME COST FINDINGS".
