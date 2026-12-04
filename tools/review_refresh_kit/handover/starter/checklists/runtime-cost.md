# Checklist: run-time cost

Review what the change costs while the program runs: the steady cost, single long pauses, start and load time, memory that stays. Write
the limits of your project here, with the measurement they come from, for example: `<steady budget>`, `<longest pause>`, `<load>`, `<memory>`.

**Build the cost table first.** One row for each path the change adds or changes: the trigger and the line that proves it, the calls in the
worst supported case, the work per call, the thread, what it allocates, the limit. Follow the callers up to the real trigger; a name proves
nothing. Then judge.

1. **RC-1** **Bursts.** Work for everything that comes due together. It needs a limit for each step, and the limit holds for the largest single piece
   of work too, not only between two pieces. A handler that causes its own event again multiplies.
2. **RC-2** **Growth.** For each loop, recursion and query: with which number does it grow, and which input makes it worst? Look for a recursion that
   keeps no result, a query inside a loop, and a search over everything in a call that runs often.
3. **RC-3** **A shared loop at its new size.** When the change adds members to a list that something else walks often, cost that walk too.
4. **RC-4** **Before the early exit.** In a hot method everything above the first cheap exit is the steady cost. With the feature off it is one test.
5. **RC-5** **Read the body** before you call something cheap or expensive. Cost both the old and the new path before you believe "faster".
6. **RC-6** **Hot paths allocate nothing in steady state** and take no contended lock. Elsewhere a saved allocation is no finding.
7. **RC-7** **Caches:** the key holds everything the answer depends on, an event clears it, it has a size limit, and it saves more than it costs.
8. **RC-8** **Memory that stays** after its screen, request or session ended, and collections that grow with events.
9. **RC-9** **Diagnostics** that are on by default: their cost, and who removes them.

OUTPUT: the table; each finding as file:line, the arithmetic (calls times cost) or the measurement, the severity by the project's limits, the
correction, cheapest first (do not do it, do it once, do less, do it later, spread it, do it cheaper), and the test that proves it. A cost
without a number is UNVERIFIED, with the run that would measure it.
