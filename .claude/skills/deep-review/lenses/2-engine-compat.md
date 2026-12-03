# Agent 2 lens: Engine behaviour

Review what the engine really does with this change. That a member exists is already proved: by the compiler,
`HarmonyPatchBindingTests` (every patch target in the engine), `HarmonyPatchParameterBindingTests` (the names a
patch method binds), `GameModelOverrideBindingTests` and `ReflectionSiteBindingTests`.
The defects that passed review were in what a member does, when it runs, and what arrives.

FILES: the list in your spawn prompt.

**Source of truth:** the INSTALLED DLLs, with `pwsh tools/taom-src.ps1 path <Full.Type.Name>`. The dump at
`E:\Decompiled_Bannerlord\` can lag an engine bump: browse it, never quote it as proof. Native behaviour (below an
`[EngineMethod]`, or how the engine parses action sets, monster usage or skins) comes from
`python tools/native_decompile.py --engine-method <name>` or `--string <text>`; without that it is UNVERIFIED.

**List the engine facts the change rests on,** from the code, its comments and the author's description: "X is raised
once", "this getter returns the target", "vanilla never passes null". A name, a signature or a doc line proves none of
them. For each fact quote the line that makes it true, or mark it UNVERIFIED. A design that rests on an unproved fact is
a finding.

CHECK:

1. **Effect.** For each engine call whose effect matters (damage, validity, ammo, ordering, a flag), quote the line that
   produces the effect, and read what the engine does right after the call returns: the next line of the method, the
   next tick, the cached value it did not refresh. `Mission.AddCustomMissile` passes no launcher damage,
   `WorldPosition.IsValid` tests no navmesh, `Formation.SetMovementOrder` clears the target that its own
   `ChargeToTarget` just set, and `PartyBase.PartySizeLimit` is keyed on a counter that not every change moves.
2. **When it runs.** For each overridden lifecycle virtual, subscribed event, menu callback and session-launch write,
   open the caller or the raise site and quote the condition. Then answer: on which paths does it never run (a menu
   stops `TickEvent`, `MBSubModuleBase.OnGameLoaded` skips a new campaign, `OnBehaviorInitialize` never fires for a
   behavior added in `SubModule.OnMissionBehaviorInitialize`)? What runs before it (listeners run newest first, and a load repeats the day of the
   save)? Which listeners do not exist yet?
3. **What arrives.** For each callback argument, query and collection, list the kinds it can deliver (soldier, mount,
   riderless creature, dead victim; mobile party, settlement party, caravan; town, castle, hideout) and the value of
   each field the change reads for each kind. Read the line that fills a collection, not its name: `Town.AllTowns`
   holds no castle, a mount has no team, an event argument can be null at one of its raise sites, and a victim killed
   by the blow has already dropped his weapons. Custom Battle has no campaign: `Hero.MainHero` throws there.
4. **A patch that replaces, skips or hands back.** For each prefix that can return false, each transpiler that swaps a
   value and each postfix that edits a result, read the whole patched method and its callers, and list:
   (a) what the skipped lines write, clear or save, and what else of that class reads or writes the same state (a screen
   whose load is skipped still saves when it closes);
   (b) each special value the caller branches on (0, -1, null, empty), and every input that makes the new code
   produce it;
   (c) what the caller does in the line after the call, when the new code already ended or removed the object.
   Each item without a decision in the code is a finding.
5. **A state that vanilla never makes.** When the change puts an engine object into a new state (an agent that moves to
   an object without the flag, a faded mount with its rider still linked, a hero in an AI party's roster, a hidden
   gate), list the loops, cleanups and readers of that state and quote one line of each. A loop whose exit this state
   never meets is a hang. A reader that follows a half-made link is a crash.
6. **Who else is on this method.** Search BannerlordCoop (`E:/repos/BannerlordCoop`), without a result limit, for the
   bare name of each engine method the change patches, overrides without `base`, or calls to change the world. Read
   each hit: a Coop prefix that returns false skips a transpiled body, and a Coop patch on the base method is lost
   under an override that skips `base`. Do the same in `docs/reference/harmony-patch-registry.md` for TAOM's own
   patches.
7. **Reached by name.** Each `AccessTools`, `GetMethod`, `GetField`, `GetProperty` or `TypeByName` with a literal has its
   `[DataRow]` in `ReflectionSiteBindingTests` and its row in
   `docs/reference/taleworlds-api-snapshot/reflection-sites.md`. No gate sees a missing row.
8. **One engine type for many variants.** When one `IssueBase` subclass, `MissionBehavior` or similar stands for many
   configurations, find every path of the engine that branches on the runtime type, all of them: the list for issues is
   in `docs/reference/engine/issue-and-quest-system.md` "One engine type for many config variants".
9. **Engine claims in text or tools** (a doc, a rule, a lens, a tool that copies an engine path). Report each as
   VERIFIED (quote the line), WRONG (quote it, the corrected sentence, and every file:line that repeats it) or
   UNVERIFIED (why). Ask also if the described path runs at all.

OUTPUT FORMAT:
- ENGINE FACTS: one line each: the fact, VERIFIED with the quoted line and its place, or UNVERIFIED with what would
  settle it.
- Each finding: file:line, the check number, the quoted engine line, what the player or the server meets, severity, the
  fix.
- UNVERIFIED facts that the change rests on, listed again at the end.

Summary: F facts (V verified, U unverified), N findings.
