# Checklist: design and standards (runs when routing.toml names it, or when the owner asks)

First read what already exists, then judge.

1. **DS-1** **Does it exist already?** In the library, in this code base, as one line into something that is there? Can it be deleted with the same
   behaviour?
2. **DS-2** **Is it what was asked?** Quote the request. Name what is missing, what nobody asked for, and what looks done and is not.
3. **DS-3** **Structure:** the rules of this repository that no linter holds. Write them here, each with its source, and delete a line as soon as a gate
   holds it: `<rule, source>`.
4. **DS-4** **Names and texts** that mislead the next reader; comments that say what the code should say.
5. **DS-5** **Untrusted input:** where does text from outside enter, and what can it reach?

A proposal has its win and its cost in one sentence each. Propose only when the win is clearly larger. Nothing "for later", no new layer with one
caller, no change of style.

OUTPUT: each proposal as file:line, now, better (a sketch), win, cost, same or changed behaviour, the test that covers it.
