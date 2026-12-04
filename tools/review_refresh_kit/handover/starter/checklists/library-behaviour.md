# Checklist: what the library or framework really does

The compiler proves that a member exists. Review what it does, when it runs and what arrives. Read the source of the library in the
installed version, or its decompiled code; a document or a name is no proof.

List the library facts that the change rests on ("this event fires once", "this returns the current user", "this is never null"). For
each one quote the line that makes it true, or mark it UNVERIFIED. A design that rests on an unproved fact is a finding.

1. **LB-1** **Effect.** For each call whose effect matters, quote the line that produces it, and read what happens right after it returns: a cache
   that is not refreshed, a value that the next step overwrites.
2. **LB-2** **When it runs.** For each override, hook, subscription and callback open the caller. On which paths does it never run? What runs before
   it? What is not initialised yet?
3. **LB-3** **What arrives.** List the kinds that an argument, a query or a collection can hold, and what each field is for each kind. Read the line
   that fills the collection, not its name.
4. **LB-4** **Replaced or skipped code.** For each patch, override without the base call, and middleware that ends the chain: what does the skipped
   code write, clear or save? Which special values (0, -1, null, empty) does the caller branch on, and which input makes the new code return
   them? What does the caller do in the next line?
5. **LB-5** **A state the library never makes itself.** Which loops, cleanups and readers does it have for that state? A loop whose exit the state
   never meets is a hang.
6. **LB-6** **Who else is there.** Other plugins, patches and subscribers of the same member: in which order, and what when one of them stops the chain?
7. **LB-7** **Reached by name.** Reflection, string keys, routes and configuration keys: what fails when the name changes, and which test notices?

OUTPUT: the list of facts, each VERIFIED with its line or UNVERIFIED with what would settle it; then each finding as file:line, the quoted
library line, what a user meets, severity, the correction.
