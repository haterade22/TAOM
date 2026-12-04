# Checklist: data flow and state

Trace each piece of data and state from where it is written to everything that reads, clears or saves it. Faults that span files are
the ones a file-by-file read misses. Apply the checks the change reaches; name the ones it does not.

1. **DF-1** **Declared and used.** Each new setting, field, enum value and event has a reader that acts on it at run time, not only one that
   parses or logs it. A switch that promises "off" turns off every path.
2. **DF-2** **One calculation.** Methods that check, charge, limit and show the same thing use the same formula.
3. **DF-3** **Every set has a clear.** For each cache, static and long-lived field the change adds or reaches: name each path that clears it
   (success, failure, cancel, logout, shutdown, a second session in the same process), and each reader that runs before the clear.
   Name what it keeps in memory.
4. **DF-4** **Saved data.** What does data written before this change look like, and what does the new code do with it? Are "no record", "a
   record without this field" and "an older version" three separate answers? Does a migration run for every record, or only for the
   current user? Who else writes the field while loading, and in what order?
5. **DF-5** **The guard sits on the write.** State the harm as one sentence about one write, list every route to it, and look for the route
   without the guard. A rule worded "never" or "only" has its other paths listed.
6. **DF-6** **Siblings.** Compare a new handler with its neighbours: a check they all make and the new one does not is a finding. For copied code
   name the condition that made it safe there, and the line that keeps it true here.
7. **DF-7** **Threads and order.** Which thread runs this, and what else writes the same data? Which events can arrive in another order?
8. **DF-8** **Numbers.** With NaN, `<`, `<=`, `>`, `>=` and `==` are false and `!=` is true: which branch does it take? What happens at zero, at the largest value, on overflow?
9. **DF-9** **Tests.** For each new test: which edit of the code makes it fail? Report a test that cannot fail, and a fake that is kinder than the
   real thing: name one real shape that it never returns (a failure, a second owner, an event argument that is null). For each new guard
   name the test that fails without it.
10. **DF-10** **Old claims.** Search the old value and the old words of what the change alters in documents, texts and tests.

OUTPUT: each trace as source, transform, consumer, with CONNECTED or GAP; each gap as file:line, what a user meets, severity, the smallest
correction, the test that proves it.
