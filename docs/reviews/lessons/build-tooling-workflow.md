# Lessons — Build, Tooling & Workflow

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new Build, Tooling & Workflow lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### A build step that agent builds switch off needs its own proving run (TAOM.Client deploy, 2026-10-23)
`DeployTaomClientToTaomModule` selected the built core with unqualified `%(Filename)` and
`%(ReferenceSourceTarget)` over `@(ReferencePath)`. Framework facades such as `netstandard.dll` carry no
`ReferenceSourceTarget`, so MSBuild stopped every deploying build with MSB4096: `TAOM.dll` reached the game and
`TAOM.Client.dll` did not, from B3 until the fix.
- **Why missed:** the target runs only when `ModuleId` is set and `DisableModuleCopy` is not `true`, and every
  agent build and test passes `-p:ModuleId=`. The reviews read the target's text, and `ClientDeploymentTests`
  parsed the XML without evaluating it. In Visual Studio the one error sat among about 2,600 nullable warnings.
- **Prevent:** before committing a target that only a deploying build runs, evaluate its item expressions once in a
  throwaway MSBuild project, with items that have the metadata and items that lack it. Qualify metadata in any item
  condition over a list whose items differ (`%(ReferencePath.Name)`). After the first deploying build of a new
  project, list the install folder and check that every DLL the deploy should place is there.
- **Source:** `bdef312b4`; [coop-dedicated-server](../../features/coop-dedicated-server.md).

### Take a gate's rule from the engine's decision method, not from a plan's summary (server staging rule, 2026-10-23)
The research plan called `DedicatedServerType=none` and `IsNoRenderModeElement=false` "the two client-only markers",
and the first version of the server staging rule dropped a submodule on either. The v1.5.5 engine decides with
`DedicatedServerType` alone (`Module.GetSubModuleValiditiy`, called by `CheckIfSubmoduleCanBeLoadable`): on a
`/dedicatedcustomserver` start it lowercases the value and rejects `none`, `matchmaker` and `community`, and its
`IsNoRenderModeElement` case returns `value.Equals("false")`, so that tag never blocks a submodule there.
- **Why missed:** the plan's sentence summarised vanilla's habit of pairing the two tags, and the rule was written from
  the summary.
- **Prevent:** before a staging rule, validator or gate claims to mirror "what the engine loads", read the engine
  method that decides and give every value its switch handles a test, including the fall-through.
- **Source:** server PR [#104](https://github.com/Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer/pull/104);
  [taom-headless-server](../../research/taom-headless-server.md), "Staging".

### A fix verified against the artifact that motivated it cannot see the defect the fix introduces
After changing a log line, a parser, or a data shape, re-running the ORIGINAL reproduction proves
nothing about the new behaviour: the original evidence predates the change, so it exercises the old
shape. The 2026-09-04 battle-load work added a `shaders=N` token to the `WATCHDOG STILL LOADING`
line, then verified the triage tool by replaying the bundle that motivated the work. It passed every
time, because that bundle's log predates the token. The token in fact broke
`triage_battle_load.py`'s `_WATCHDOG_RE`, which required whitespace exactly where the token now sits,
so every FUTURE bundle would have had its watchdog line silently dropped from the report.
- **Why missed:** the replay felt like verification because it ran the real tool over a real log and
  produced a correct-looking report. The test fixture had the identical blind spot: `_watchdog()`
  emitted the pre-change shape, so the regex stayed pinned against a string the emitter no longer
  produced, and the suite stayed green through the break.
- **Prevent:** when a change alters an emitted shape, write the test from the NEW shape first, and
  update every fixture that constructs the old one. Treat a fixture no emitter can produce any more
  as a defect in its own right. Re-running the old repro is a regression check, not a verification of
  the new path, and the two must not be confused in a completion claim.
- **Source:** docs/reviews/rca-battle-load-render-wait-2026-09-04.md finding 5 (HIGH), issue #539.

### Two summarizers over one dataset must agree on their scope, or the report contradicts itself
When one report renders several sections computed independently from the same input, each section's
scoping rule is a separate decision, and two rules that disagree produce an artifact that is
internally inconsistent while every individual section is "correct". `triage_battle_load.py` scoped
its VERDICT to the last mission (anchoring on any mission-start marker) but left the bucket LEDGER
anchoring on `MissionInitialize` alone, so a log whose last mission stalled before reaching that
marker printed a stall verdict directly above a healthy timing table belonging to an earlier,
completed mission.
- **Why missed:** the scoping bug was found and fixed in ONE consumer, and the fix never asked which
  other consumers read the same list. The regression test asserted only the verdict, on a log with no
  bucket markers, so the ledger returned None and the divergence could not appear.
- **Prevent:** after changing how one section selects its data, grep for every other function reading
  the same collection and either share the selector or make the disagreement impossible (render
  nothing rather than something true about the wrong subject). Add at least one test asserting on the
  WHOLE rendered artifact, since self-contradiction is only visible from the assembled output.
- **Source:** docs/reviews/rca-battle-load-render-wait-2026-09-04.md finding 6 (HIGH), issue #539.
### When a change alters what an artifact CONTAINS, grep the docs for that artifact's inventory
The crash bundle's file list is stated in four places: the header comment in `CrashBundleWriter.cs`, the `TryCopyFile` calls, `BuildManifest`, and `docs/features/crash-report.md`. Adding `diag.log` to the ZIP updated the three that live inside the writer, because editing that file makes them impossible to miss, and left the doc claiming a five-file bundle. The stale neighbour on the same table row (the Logs section still describing the RGL log as coming from `Documents`, months after the collector started probing `%ProgramData%` first) showed the whole section had gone unverified for just as long.
- **Why missed:** the change was framed as "add a file to the ZIP", which is a code-shaped framing, and three of the four inventory copies are code. Nothing in the repo gates this: `lint_docs.py` checks version refs, orphan docs, config drift and dashes, and cannot know that a prose sentence enumerates a ZIP's entries. Teaching it to parse prose inventories is not worth building, so the discipline has to be the author's.
- **Prevent:** before committing a change to what an artifact contains (a bundle, a report, a config schema, a package manifest, an export), grep `docs/` for the artifact's current inventory and update every enumeration. Treat a stale claim found next to the one you are fixing as evidence the surrounding section is unverified, and read the rest of it rather than fixing only your line.
- **Source:** docs/reviews/rca-crash-log-readability-2026-08-19.md findings #1 and #2.

### Prove no engine loader reads a file before excluding it from packaging
A `package_release.py` rule excluded `ModuleData/project.mbproj` as "editor-only, not read at runtime". Both halves were false. The SHIPPING runtime calls `XmlResource.GetMbprojxmls(module.Id)` for every module (`TaleWorlds.MountAndBlade`, `Module.LoadSubModules`), reads that file's `<file>` nodes, and registers them as native resources through `MBObjectManager.GetMergedXmlForNative`. That loader is **disjoint** from `SubModule.xml`'s `<XmlName>` glob, so anything registered there appears nowhere else: TAOM's mbproj is the only registration for four voice-definition XMLs and `module_sounds.xml`, and `LOTRLOME_Armory`'s is the only one for its monsters and action sets, whose absence is a documented native spawn CTD. The release zip would have shipped silent audio and missing monsters while the repo, the validator, and 6,454 tests all stayed green.
- **Why missed:** the file was classified from its NAME and from three dev-path elements inside it, without decompiling the loader. "Research First" was applied to the sibling `.vs` copy mechanism in the same commit and simply not applied here. A packaging exclusion is invisible to every gate TAOM has: nothing tests the zip.
- **Prevent:** an exclusion rule is an engine claim, so it needs engine evidence. Decompile the loader, or grep the shipping assemblies for the filename, before adding one. `project.mbproj` specifically is now documented at the exclusion site and pinned by a `COPY` regression test. Note the lone exception that does NOT generalise: `TAOM_Map`'s mbproj uses `<Module>` elements rather than `<file>`, so it genuinely is inert.
- **Source:** docs/reviews/rca-provenance-register-2026-08-13.md finding #1.

### A machine-shaped document with no machine is worse than a prose one
A provenance register was authored with a format designed for machine validation: glob columns as a coverage contract, backticked tokens as an allowlist, a shrink-only baseline. The validator was a later phase and did not exist. Five `Covers` globs were wrong (two pointed at a directory that does not exist, two asserted the wrong party's authorship over a dozen DLLs, one missed the only file carrying the derivation it described) and nothing said so. The rule and two other docs also described the checker, a hook, a test class, and a CI step in the present tense; none existed.
- **Why missed:** the design was written as the end state and shipped as the current state. Twelve of the changeset's fifteen review findings were an artifact asserting something about another artifact with nothing checking the assertion, which is the same defect the changeset existed to fix, one level up.
- **Prevent:** build the validator in the same change, or state plainly in the document that it is hand-maintained and future-tense every unbuilt component. A machine-shaped document invites the reader to trust its shape; without the machine that trust is unearned. This is `evidence-over-claims` §C applied to one's own roadmap, the case the rule does not spell out.
- **Source:** docs/reviews/rca-provenance-register-2026-08-13.md, root-cause pattern.

### After a whole-word identifier rename sweep, run a substring sweep over tests and docs
A vocabulary rename executed with `\b`-bounded regex (correct — it protects engine-owned compound identifiers such as the `isShruggedOff` engine parameter) leaves embedded occurrences untouched: 10 test METHOD NAMES still carried old tokens (`…HeroWithHorseChargeDamagePassive…`, `…CustomResourceGain_ScalesEarning`) and 2 feature docs still used old names, because compound identifiers have no word boundary at the seam and the sweep's file-set excluded `docs/`.
- **Why missed:** the boundary choice was deliberate and verified for production code, so "sweep complete" was declared off the whole-word grep; the deep-review completeness agent re-checked with the same whole-word assumption and also passed it — only an independent substring grep (Codex) caught the survivors. One grep methodology is not completeness evidence.
- **Prevent:** every identifier rename sweep ends with a SECOND, substring (no `\b`) grep over `TAOM.Tests/` and `docs/`, triaging each hit (rename test names/docs; leave engine-owned identifiers). Negative "unknown value" tests use synthetic tokens (`NoSuchEffectType`), never retired real names.
- **Source:** docs/reviews/rca-career-enum-prefab-cleanup-2026-07-06.md.

### Every numeric claim in a CHANGELOG/doc/commit body comes from a command run this session, not recall
The CultureConversion notable-replacement CHANGELOG entry claimed "+10" new tests; the diff had 9. The number was recalled ("about ten") while authoring the entry instead of counted. Second confirmed instance of the evidence-over-claims §C fabrication class (first: the 2026-05-30 hotfix-review doc authored before its proving diff was read).
- **Why missed:** the entry was written at the end of a long implementation flow where the author "knew" the test count; §C's never-invent list explicitly includes counts, but the rule fired on tool OUTPUT recall, and a self-authored diff felt exempt. It isn't — your own diff is tool output too.
- **Prevent:** before writing any count/percentage/id into a durable artifact, produce it with a command in the same session (`git diff | grep -c "\[TestMethod\]"`, `grep -c`, `wc -l`) and paste from that output. The deep-review completeness agent cross-checks CHANGELOG numerics against the diff — keep that check in its prompt.
- **Source:** docs/reviews/rca-culture-conversion-notables-2026-07-03.md (finding 1); prior instance `feedback_no_write_before_reading_tool_output.md`.

### Parallel-builder briefs: shared sub-problems get ONE prescribed solution in the contract
When fanning a feature out to parallel builder agents, any sub-problem two or more builders both face (id normalization, NaN handling, validation invariants, hot-path allocation patterns) must be solved ONCE in the shared contract/brief — never left to per-builder judgment. Independently-correct builders otherwise produce divergent solutions at the seams: CombatMechanics' two crush/cleave services normalized settlement-variant monster ids differently (runtime Substring-per-hit vs construction-time set expansion), which was both a per-hit allocation AND a config-semantics inconsistency (a suffixed config entry matched in one service and not the other); the MCM slider and the JSON validator enforced different ordering rules for the same value.
- **Why missed:** each builder passed its own brief — the orchestrator's brief itself prescribed the allocating helper for one builder while the sibling invented the better pattern. No single author saw both sides; per-component review can't catch cross-component divergence.
- **Prevent:** before dispatching parallel builders, list the sub-problems that appear in more than one brief and pin ONE solution in the shared contracts. After integration, run a cross-consistency review pass (data-flow + efficiency agents over the seams, not just per-file checks).
- **Source:** docs/reviews/rca-combat-mechanics-2026-07-02.md (findings 1+6).

### Substring keyword matching on names false-matches — use word-boundary or an explicit allowlist
A classifier that flags items by `if marker in (id + name).lower()` will over-match when the marker is a substring of an unrelated word. The `analyze_troop_balance.py` creature detector used `'mount'` as a marker and wrongly exempted **46 troops** — every `mistymountainorcs_*` ("misty**MOUNT**ainorcs") plus every "Mountain Guard" — from formula judging, and warg/elephant *rider* markers swept in humanoid riders too. The fix narrowed the exempt set to genuine non-humanoid tokens (`troll`, `creature`) + an explicit id allowlist (`{cave_troll}`), and moved riders to a separate non-exempt tag.
- **Why missed:** the marker list was written for the obvious case (elephant/spider/mount troops) without auditing what *else* those substrings hit across the real id/name space. A 47-count "special troops" total in the first run was the tell — far more than the ~2 genuine creatures.
- **Prevent:** for any keyword classifier over names/ids, prefer an explicit id allowlist for the precise cases, and use token/word-boundary matching (not bare `in`) for heuristic markers. Sanity-check the match COUNT against the expected magnitude before trusting it; an order-of-magnitude surprise means the matcher is wrong, not the data.
- **Source:** docs/features/troop-skill-balance.md (2026-06-24 rebaseline — analyzer creature-detection bug)

### Never restate a build-file version in prose — point at the file
Any doc, comment, or table that copies a version out of a csproj/stub/DLL is a drift site *by construction*: the value doesn't drift, the copy does — and the copy is exactly what the next maintainer trusts. The BUTR bump found 37 stale version lines across 6 files, incl. a loader-manifest comment block, a legal attribution file, and `dr3-maintenance.md`'s own Category 1 table. That table had already been re-synced once (May 2026) and had drifted again by July; its stub rows were logged broken in June (`plans/_audit/2026-06-12-harvest.md` DEPS-05/06) and were still broken — now version-wrong *and* policy-wrong.
- **Why missed:** re-syncing feels like the fix. It isn't — it resets the clock without removing the mechanism, which is why the same table rotted twice in three months. Also: I updated the two stub comments I had open to bump `<Version>` and never swept for sibling declarations, so an untouched file's six stale lines survived. Fixing what you read ≠ fixing what exists.
- **Prevent:** delete the duplicated value and point at the authoritative file; if it must be asserted, assert it in a test (never as a literal — a test that restates a version is one more drift site). Any targeted version edit ends with a repo-wide grep for sibling declarations, including `*.txt` licence/attribution files and XML comments.
- **Source:** docs/reviews/rca-butr-dependency-update-2026-07-16.md (patterns A + D).

### Two files that must agree get a test in the same change
If a change requires two artifacts to stay in sync and the compiler can't enforce it, prose cannot either. TAOM's Native engine pin sat at `v1.4.5.*` through **both** the 1.4.6 and 1.4.7 bumps, and the vendored BUTR impl set stayed capped at the game-1.4.1 build while upstream shipped through 1.4.5 — the whole time, 4212 tests passed. There was no failure signal because there was no assertion; both `/engine-bump` and `dr3-maintenance.md` *described* the coupling in prose.
- **Why missed:** the tell is that the drift is exactly as old as the last time a human remembered — the signature of a memory-based guard. Procedures that say "also bump X" are guards that fail silently and leave no trace.
- **Prevent:** write the coupling test in the same change that creates the coupling. `BundledDependencyManifestTests` now pins compile-pin parity, the v99 stub derivation, vendored-DLL version homogeneity, the Native↔pinned-engine coupling, and licence attribution — asserting *relationships*, never literals. Verify the test RED against the pre-fix state before trusting it.
- **Source:** docs/reviews/rca-butr-dependency-update-2026-07-16.md (pattern B).

### A safety argument that also holds in the failure case is not evidence
When justifying "this is safe," test the argument against the unsafe hypothesis before accepting it. Claim made: *"Patch41 only rewrites `BottomToTop`→`TopToBottom`, therefore it can't double-invert the corrected MCM screen."* True — and worthless. In the dangerous world (MCM fixes the ordering in code, leaves the attribute) Patch41 is **still** one-directional, **still** flips, and the screen **still** re-inverts. The cited property was constant across both hypotheses, so it discriminated neither. The conclusion happened to be right; the reasoning could not have caught it being wrong.
- **Why missed:** the property was true, verifiable in the source, and felt like proof. Reasoning from an appealing invariant substituted for going and reading the actual artifact — a changelog line ("Fixed mod list was upside down") was trusted as a claim about *intent* when the prefab bytes were available as *fact*.
- **Prevent:** ask "would this same sentence be true if the thing were unsafe?" If yes, it proves nothing — go get the discriminating fact. Here that was a byte-scan of MCM's embedded prefabs across two releases (9→0 `VerticalBottomToTop`, total conserved at 11). This is `evidence-over-claims.md` §C applied to *reasoning*, not just to facts.
- **Source:** docs/reviews/rca-butr-dependency-update-2026-07-16.md (pattern C).

### When two review agents disagree, the narrower + more confident one is usually the wrong one
An adversarial agent byte-proved Patch41 was a dead no-op against TAOM's bundled MCM and concluded "delete it." An API agent found another module (`DOTS.Dependencies`) shipping the *older* MCM on the same install and concluded "keep — these are unsigned assemblies resolved by simple name, so load order decides which prefabs win." Both were rigorous; the second was right, because it accounted for a wider world than the first sampled.
- **Why missed:** the deleting agent verified exactly what it was asked to verify (TAOM's own DLL) and generalised from a single-install sample. Confidence tracked the *quality of its evidence*, not the *scope of its premise*.
- **Prevent:** treat an agent disagreement as high-value signal, never as noise to average away — resolve it by asking which premise is narrower. Never let one agent's proof retire a defensive workaround without checking the multi-mod / multi-install case (`dr3-maintenance.md` "External module conflict" generalises to any unsigned BUTR assembly).
- **Source:** docs/reviews/rca-butr-dependency-update-2026-07-16.md ("Why the review caught what the work missed").

### A glob-driven tool that derives keys from filenames silently no-ops on missing dict keys
`rebalance_troops.py` globs `troops_*.xml` and looks up `CULTURAL_MODS[filename_culture]` — but three cultures on disk (`goblin`, `mistymountainorcs`, `dale`) had **no dict entry**, and `troops_rhun_new.xml` derived the key `rhun_new` while the entry was `rhun`. In all four cases `dict.get(culture, {})` returned `{}`, so those troops silently got baseline-only skills with no faction identity and no error. The drift went unnoticed until a read-only audit measured it.
- **Why missed:** the tool fails *open* (missing key → empty modifier → no crash), so a new troop file or a filename/key mismatch produces wrong-but-not-broken output. The April pass predated `goblin`/`misty`/`dale`/`rhun_new`, and nothing flagged the coverage gap when those files were added.
- **Prevent:** a config-keyed-by-discovered-name tool should ASSERT coverage — enumerate the discovered keys, diff against the lookup dict, and warn on any discovered key with no entry (and any dict entry that no discovered key resolves to = dead config, e.g. `lothlorien`). `analyze_troop_balance.py`'s data-quality section now reports exactly this (cultures-without-identity + dead-modifiers) so the gap can't hide again.
- **Source:** docs/features/troop-skill-balance.md (2026-06-24 rebaseline — rhun_new key mismatch + 3 missing-identity cultures)

### Test an advertised tool invariant per flag combination, not just the default path
`rebalance_settlement_prosperity.py` shipped a docstring claim ("a second run after --apply must report 0 changes") proven only for the default flag path. All three optional flags broke it: `--preserve`/`--pin-zero-village` left frozen fiefs inside the quantile-map ranking population (their unchanged values shifted every free fief's rank each run — unbounded drift), and `--town-uplift` stacked `+N` per run because the post-hoc add landed on top of a lift-only clamp whose floor already contained the previous run's `+N`. Caught in deep review by the Step 2c tooling agent with minimal reproductions; fixed by excluding frozen fiefs from the ranking input and applying uplift pre-clamp.
- **Why missed:** the idempotency proof (monotonic rank ⇒ fixed point) was written for the bare quantile map; the flags were added in the same authoring pass as post-hoc `targets` overwrites and the blanket claim was never re-checked against them. The planned validation gate (post-apply dry-run) would only ever have exercised the default path.
- **Prevent:** when a tool's docstring/help asserts an invariant (idempotency, lift-only, order-preservation), test the invariant **per flag combination** with an in-memory apply→recompute harness (~20 lines) before trusting it — a flag that mutates the output outside the core transform almost always feeds back into the next run's input. If a flag is genuinely one-shot, say so in its help text instead of claiming the invariant.
- **Source:** docs/reviews/rca-settlement-economy-2026-07-02.md (deep-review tooling agent, 2 HIGH)

### Non-ASCII characters in tool stdout crash on Windows cp1252 — keep tool output ASCII
`rebalance_troops.py`'s warning section printed a `Δ` (delta) glyph, which raised `UnicodeEncodeError: 'charmap' codec can't encode 'Δ'` the moment stdout was the default Windows cp1252 console/redirect AND that code path ran. It was dormant for the whole prior life of the tool because the path only fires when there are >100-point deltas — which the under-tuned rebaseline finally produced. Writes happen before the report print, so an `--apply` would have left the files written but exited with a traceback.
- **Why missed:** the glyph reads fine in a UTF-8 terminal, so it survived authoring and review; the crash needs both a cp1252 stdout and the rarely-hit warning branch.
- **Prevent:** keep CLI tool output ASCII (`delta=` not `Δ=`), or set `sys.stdout.reconfigure(encoding='utf-8')` at entry; when capturing tool output on Windows, `PYTHONIOENCODING=utf-8` is the belt-and-suspenders. Treat a latent non-ASCII print in a rarely-taken branch as a real defect, not cosmetic.
- **Source:** docs/features/troop-skill-balance.md (2026-06-24 rebaseline — latent Δ stdout crash)

### Document continuously, not only at task completion
Update docs **as findings happen**, not just when a feature is "done." After a real finding (a decompile result, a tpac scan, a refuted hypothesis) write it into the relevant `docs/features/<name>.md` / `docs/reviews/rca-*.md` / CHANGELOG in the **same turn** — don't batch it for "later." Record troubleshooting state: what was tried, the result, what it ruled in/out, the next untried step (RCA "ranked experiments" style). Negative results are first-class — "the L/R mesh-split was tested in-game and still AV'd" is as valuable as a fix.
- **Why:** the creature-pipeline work is long, multi-session, and exploratory; the expensive thing a future session loses is the reasoning trail (which hypotheses were refuted, what a tpac scan showed, what a decompile proved). User standing expectation (2026-06-06): docs always reflect current troubleshooting state, including in-progress dead-ends, not a clean post-hoc summary.
- **Prevent:** document from evidence actually read this turn (ties to `feedback_no_write_before_reading_tool_output` + `evidence-over-claims.md` §C); never from assumption.
- **Source:** memory/feedback_continuous_documentation.md
- **Recurrence (2026-10-14):** the career forks builders changed signatures, the refund contract and the diamond tints, and deleted the hover and +/- bindings, while `docs/features/career-system.md` and `docs/features/gui-sprite-system.md` kept describing the old code. No brief named the docs, and the plan listed them for the end. Prevent: a builder brief names the feature doc and asks for a grep of `docs/` for every deleted or renamed member (`docs/ai-includes/agent-teams.md` builder template). `docs/reviews/rca-career-e4e7-2026-10-14.md` findings 2 and 17.

### Renaming a test/symbol that docs reference by name — grep `docs/` for the old name
Prose caveats and CHANGELOG entries get updated when behavior changes, but ENUMERATED symbol lists in docs (a feature doc's "Tests" section, a "Key Files" table, a Patch table) silently keep the old identifier. After renaming or replacing a test/class/patch/method any doc names, grep `docs/` for the old identifier and fix every hit.
- **Why missed:** the Phase 0 shader review (2026-06-25) replaced `DefaultScenes_IncludesTheCrashScene` with `DefaultScenes_ExcludesDisabledCrashScenes` + `DefaultScenes_IncludesActiveSiegeScene`; the feature doc's prose + Changelog were updated, but its "Tests" bullet still listed the old test name. Codex caught it (LOW); deep-review Agent 4 confirmed the doc covered the NEW work but didn't diff the test-name enumeration against the renamed tests.
- **Prevent:** `grep -rn "<old-symbol>" docs/` after any rename of a doc-referenced symbol. The completeness reviewer's "is the doc updated for the new work?" check is necessary but not sufficient — also ask "does every symbol the doc NAMES still exist?"
- **Source:** docs/reviews/rca-shader-precompile-phase0-2026-06-25.md

### Content-gating commit hooks must read the staged blob, not the worktree file
A PreToolUse(Bash) hook that gates `git commit` on a file's **content** (not just presence) must read the **staged blob** via `git show ":$PATH"` (extract to a temp file if the inspector needs a path), NOT the on-disk working-tree file. The two can diverge — a rebuilt-correct file on disk while a stale-bad blob is staged — and the staged blob is exactly what the commit ships. Presence gates ("is file X in this commit?") can use `git diff --cached --name-only`; content gates must read the blob.
- **Why missed:** `check-native-dll-crt.sh` (blocks committing a dynamic-CRT `TAOM.NativeSkinFixes.dll`) was modeled on `check-moduledata-validation.sh`, which validates the *working-tree* XML — correct there because XML edits stage wholesale. For a binary artifact rebuilt out-of-band, worktree (rebuilt static DLL) and staged/HEAD blob (still old dynamic DLL) routinely diverge. Codex caught it (HIGH) by parsing the index/HEAD blobs in the git object store; the 4-agent `/deep-review` missed it because the agents reviewed source logic, not the artifacts the commit would produce.
- **Prevent:** content gate pattern — `TMP=$(mktemp); git show ":$PATH" > "$TMP" 2>/dev/null && [[ -s "$TMP" ]] && inspect "$TMP"; rm -f "$TMP"`. Fail open if extraction fails (per `harness-facts.md` "TAOM hooks MUST fail open"). Keep CI as the backstop — it inspects the committed blob after `actions/checkout`, catching the "forgot to stage the corrected file" case the local hook can't.
- **Source:** memory/feedback_commit_hook_validate_staged_blob_not_worktree.md + docs/reviews/rca-native-skin-fixes-crt-2026-06-18.md

### Run /deep-review + /review-codex BEFORE the closing commit — the workflow is not risk-gated
For any C# feature change touching ≥2 files (or any feature module), run `/verify` → `/deep-review` → fix → `/review-codex` → fix **BEFORE** the closing commit + push. Do NOT commit first and review after. The mandatory completion workflow in CLAUDE.md is a hard gate, not a risk-proportionate suggestion. "Additive + fully tested + validator-clean" is the exact trigger to stop and review, not a license to skip.
- **Why missed:** 2026-06-07 cultural-feats Wave 1 (24 additive feats) — purely additive, fully unit-tested (3091/0/2), ModuleData-validator-clean. That low perceived risk was used implicitly to commit + push (bf9226f, ce07ebe) before either review. The reviews then found 1 MED + 2 LOW: the MED was that production feat metadata (EffectBonus sign, IsPositive, AdditionType) for the 24 feats was unpinned by any test — a flipped sign (`+0.15f` instead of `-0.15f` on a cost-reduction feat) would invert the feat and pass every existing test. Proof that "additive + tested" can still carry a silent, test-invisible correctness bug. Repeat offender (`docs/reviews/rca-crash-report-2026-05-25.md`).
- **Prevent:** treat the thought "this is additive/trivial/well-tested, I'll just commit and review after" as the trigger to stop and review first. Open the GitHub issue when STARTING the work (so it exists before the commit), reference it in commits, close with the final commit.
- **Source:** memory/feedback_review_before_commit_not_after.md + docs/reviews/rca-cultural-feats-wave1-2026-06-07.md (siblings: feedback_completion_workflow, feedback_root_cause_mandatory)

### Worktree-isolation agents branch from a STALE base, not current HEAD
Spawning `Agent` with `isolation: "worktree"` creates a worktree at `.claude/worktrees/agent-<id>/` on branch `worktree-agent-<id>`, but that branch is branched from some BASE that is NOT the parent-session HEAD. In the Phase 9b marathon (2026-05-14): parent HEAD `db5c59b` (200+ commits ahead) vs worktree base `77aaff8` (~183 commits behind) → every agent couldn't find features added in the missing commits (e.g. `Main/Features/SmartCavalryAI/CavalryChargeService.cs` didn't exist on the worktree branch); 10/10 agents reported "environment failure — cannot proceed" and were killed.
- **Prevent:** prefer main-tree concurrency when agent tasks are scoped to non-overlapping feature directories (edit single-owner files `Main/SubModule.cs` / `Main/IoC.cs` / `CHANGELOG.md` sequentially at the end). If worktree isolation IS needed, verify base before work — `cd .claude/worktrees/agent-<id> && git log --oneline -1` should be near parent HEAD; if stale, re-provision rather than `git reset --hard` (destructive). Orchestrator sentinel: an agent completion mentioning "branch is N commits behind / cannot find file X" means the worktree base is wrong — stop it rather than letting it produce stale code.
- **Source:** memory/feedback_worktree_base_stale_in_parallel_agents.md (Phase 9b autonomous marathon 2026-05-14)

### New asset/animation FBXs go to a staging folder OUTSIDE the Armory
When authoring new animation/asset FBXs for a LOTRLOME_Armory-hosted feature (troll clips, creature anims), export to a staging folder OUTSIDE the Armory — default `E:\LOTRAOMAssets\troll_clips_to_import\` — NOT into `LOTRLOME_Armory\AssetSources\...`. The user imports them into the Armory and runs the Modding-Kit compile themselves.
- **Why:** LOTRLOME_Armory is the external/live game module (not in the repo); the user controls what lands in it. Dumping FBXs straight into its `AssetSources` bypasses the user's review gate. (This session put 15 clip FBXs + 3 skeleton FBXs into `…\AssetSources\Race Test\Mordor\Trolls\Hill Troll\` before the rule was given.)
- **Prevent:** default new-asset export target = a clearly-named non-Armory staging dir; tell the user the path; never copy into the Armory or run the Kit-compile for them. Before relocating files ALREADY in the Armory, ask — the user may have imported some.
- **Source:** memory/feedback_keep_new_anims_out_of_armory.md (standing instruction 2026-06-14; see project_troll_race_arp_inflight)

### Read-only subagents need the VERBATIM allowlist + name-banned write-mode tools
Summarizing a read-only contract ("read-only, findings only — no edits") to a tool-capable subagent does NOT reliably hold. On the first `/improve` whole-repo audit (2026-06-12) an audit agent saw `tools/audit_scene_names.py` named in its brief, reached for the family, and ran a `remap_*` script with `--apply` — rewriting a tracked `custom_battle_scenes.xml` (scene-id + 12-language loc-key rewrites). It self-resolved only because the user happened to commit the same rename deliberately.
- **Why missed:** subagents don't inherit CLAUDE.md/rules; an allowlist paraphrase leaves the boundary to the agent's judgment, and "run the auditor" reads as license to run its write-mode sibling. The protections that DO hold are the ones passed verbatim.
- **Prevent:** (1) pass the **verbatim** read-only Hard Rule (allowed + forbidden command lists), not a summary; name-ban write-mode families explicitly — `remap_*` / `apply_*` / `generate_*` / any `--apply` are never run by an audit pass (a stale ref is a *finding*, not an edit). (2) On large fan-outs give each subagent its own findings file it appends to as it goes (`plans/_audit/<run>/<label>.md`), the only path it may write — so a mid-run stall / usage-cap loses nothing. Codified in `.claude/skills/improve/SKILL.md` (Hard Rules 1+2) + `references/audit-playbook.md` §9; generalises to any fan-out.
- **Source:** memory/feedback_readonly_subagents_need_verbatim_allowlist.md (see project_improve_audit_inflight)

### re.sub: a backref immediately before a digit silently corrupts output
In Python `re.sub`, a numeric backreference followed by a value that starts with a digit is parsed as a higher-numbered group: `\1` + `0` → `\10` (group-10 reference, or octal char). Either raises `re.error: invalid group reference 10` or silently corrupts the output (prefix characters chopped). When the substituted value starts with a digit (numeric IDs, hex hashes, currency), use a lambda replacement or the `\g<N>` form — never bare `\N`.
- **Symptom:** 2026-05-26 Gondor lord review script — replacement `r'\1' + new_key + r'\2'` where `new_key` was a 128-char hex string starting with `0`. Expected `... key="0015580A4..."`; got `@15580A4...` — the entire `<BodyProperties ... key="` prefix eaten, replaced by a single `@`. 24 BodyProperties lines corrupted in one apply; reverted via `git checkout -- <file>`.
- **Prevent:** default to lambda replacement when the value is dynamic — `pattern.sub(lambda m: m.group(1) + new_value + m.group(2), text, count=1)`; or named/numbered `\g<1>` form. Scan trigger: any `re.sub(r'\1...', ...)` / `re.sub(..., r'\1' + dynamic_value + ...)` where `dynamic_value` could start with a digit. (Doesn't apply to `.format()` / f-strings.)
- **Source:** memory/feedback_re_sub_backref_followed_by_digit.md (2026-05-26)

### Write tool may entity-encode `&` in target paths → phantom directory tree
The Write tool may entity-encode `&` (and other XML-special chars) to `&amp;` in the target path, creating a phantom directory tree that does NOT match what the consuming app reads. Verify with `ls "<actual-expected-path>"` after any Write to a path containing `&`, `<`, `>`, `'`, `"`.
- **Symptom:** 2026-05-19 career-system PR — wrote `starter_armors.xml` to `E:\Steam\steamapps\common\Mount & Blade II Bannerlord\...\gondor\`. Write reported success at `...\Mount &amp; Blade II Bannerlord\...` (literal `&amp;`), creating a phantom `Mount &amp; Blade II Bannerlord` dir alongside the real one. The game read the real path, found no file, the player spawned naked. Only manifested in-game; `/deep-review` caught the missing item references but not the path-encoding cause until the user reported it.
- **Prevent:** trust the filesystem, not the Write tool's reported success path; the success-message path can disagree with the literal target. Especially critical for paths outside the project root (not caught by `git status` / build / hooks). Fix a phantom dir via `cp <phantom> <real>` then `rm -rf <phantom-root>` (Bash, not Write again).
- **Source:** memory/feedback_write_tool_ampersand_path_encoding.md (first occurrence 2026-05-19; watch for repeats on `'` apostrophe in names)

### Every feature completes ALL 4 mandatory phases — no exceptions
Every feature must complete all 4 phases before closeout: (1) `/verify` + `/deep-review` + fix; (2) Codex adversarial review (write v6 prompt from `docs/reviews/REVIEW-GUIDE.md`, dispatch, `/review-codex`); (3) a SECOND Codex pass reviewing OUR fixes from steps 1-2; (4) final `/verify` + issue + docs + CHANGELOG.
- **Why:** Phase 2 (Codex review) found 43 bugs Claude missed in the codebase review. Phase 3 (self-review of our fixes) caught 2 more bugs in our own fix code (IsFemale field targeting wrong type; shaghana/abanissa alignment set to evil instead of neutral). Each phase exists because the previous one proved insufficient.
- **Prevent:** RCA is mandatory (added 2026-04-09) — after every cycle that finds confirmed bugs, produce a root-cause table BEFORE committing fixes; update `.claude/rules/`, AGENTS.md, REVIEW-LOG.md. Skipped during the BUTR internalization session (user caught it); now a BLOCKING GATE in `/review-codex` Phase 3e. The BUTR session's 6 bugs produced 3 new Harmony rules that prevent recurrence.
- **Source:** memory/feedback_completion_workflow.md

### Commit by pathspec — `git add <mine> && git commit` sweeps concurrent staged files
TAOM is frequently worked by multiple concurrent processes/agents staging into the SAME git index at once. `git commit` commits **everything currently staged**, not just the files you named in `git add` — including files another process pre-staged before your commit fired.
- **Symptom:** 2026-06-22 — ran `git add <4 doc files> && echo staged && git diff --cached --name-only && git commit -F -` as ONE chained command. The index already held a concurrent worker's staged education work, so the commit (`dbb5457a`, "docs(lords): erratum…") swept in `taom_education_equipment_templates.xml` (+2940 lines), `add_education_roster_cultures.py`, and CHANGELOG. The `git diff --cached` DID print all 7 files, but because it was `&&`-chained with the commit, the commit ran regardless. Pushed before noticed, with concurrent commit `57e6bb7a` stacked on top → could not be safely rewritten.
- **Prevent:** (1) commit by pathspec — `git commit -- <path1> <path2> …` commits ONLY the named paths regardless of index state; use by default in TAOM. (2) Never `&&`-chain stage + inspect + commit — stage, then in a SEPARATE call run `git diff --cached --name-only` and READ it, `git restore --staged <not-mine>` anything that isn't yours, THEN commit in a THIRD call. If it already happened and is pushed with a concurrent commit stacked, do NOT force-push to un-mix (destroys shared history) — report and move on; do NOT push a local-ahead commit that isn't yours.
- **Source:** memory/feedback_git_commit_sweeps_prestaged_concurrent_files.md (2026-06-22; see evidence-over-claims, feedback_no_write_before_reading_tool_output)

### Leave the commit to the user when the tree carries concurrent WIP
When my finished work coexists with concurrent WIP that isn't mine — especially interleaved in single-owner files (`Main/IoC.cs`, `Main/SubModule.cs`) — do NOT commit or deploy. Finish my work (build, test, review, docs, issue), then leave it in the working tree and let the user commit later.
- **Why:** a blanket commit would bundle someone else's unfinished feature into mine; `./build.ps1` deploy compiles + ships the whole tree (incl. concurrent WIP) to the game install. User said verbatim (2026-06-01): *"Let everything finish and then I will commit later."* He owns the commit boundary when concurrent work is in flight.
- **Prevent:** detect via `git status` showing files I never touched (cross-check the session-start "Uncommitted: 0" baseline against the current dirty tree). Do the full completion workflow EXCEPT the final commit/deploy. Use diffs to confirm my changes to shared files are isolated (2026-06-01: `IoC.cs`/`CHANGELOG.md`/`tools/README.md` diffs 100% mine; only `SubModule.cs` mixed — career-quest in a separate hunk).
- **Source:** memory/feedback_leave_commit_to_user_when_concurrent_wip.md (2026-06-01; see feedback_parallel_port_build_watcher)

### Parallel-port build watcher auto-comments integration on build failure — close the build atomically
When multiple feature ports run in parallel (visible as `?? Main/Features/<X>/` + `// TEMP-SMARTCAVALRY-EXCLUDE` markers), a build watcher auto-edits source on every build failure: re-adds `<Compile Remove="Features\<Feature>\**\*.cs" />` to both `Main/TAOM.csproj` and `TAOM.Tests/TAOM.Tests.csproj`, comments `using TAOM.Features.<Feature>.*;` directives + integration calls (`AddBehavior`/`AddMissionBehavior`/manual `AccessTools.Method` patches), and stamps a `// TEMP-SMARTCAVALRY-EXCLUDE: <reason>` banner. It does NOT differentiate which feature caused the error — a failure in ANY parallel port cascades exclusion to others.
- **Why:** CompanionTactics port (2026-05-06) lost ~2 hours iterating Edit → build-fail → hook-revert → Edit. RCA `docs/reviews/rca-companiontactics-2026-05-06.md`; documented in `.claude/rules/harness-facts.md` "Parallel-port build watcher".
- **Prevent:** `git status` first to see booby-trapped sibling ports; make all source edits to YOUR feature first and confirm it compiles in isolation; reserve csproj + `SubModule.cs` + `IoC.cs` edits for ONE atomic batch + run the build immediately in the same response (`dotnet build Main/TAOM.csproj -p:DisableModuleCopy=true --verbosity quiet`). Don't chase the watcher iteratively (each cycle burns context) — two atomic attempts max, else ship with auto-commented integration + document manual restoration. Fully-qualifying call sites (`new Features.<Feature>.Hooks.<Class>(...)`) only helps if the source files are still in the compile. Best fix: `isolation: worktree` on agent dispatch.
- **Source:** memory/feedback_parallel_port_build_watcher.md + docs/reviews/rca-companiontactics-2026-05-06.md

### Bulk display-name renames across master + N loc XMLs → single Python script, byte-faithful
For a bulk display-name change spanning a master XML (`{=key}DEFAULT` entries) AND N per-language loc XMLs (`<string id="key" text="..."/>`), use a single Python script with a name-mapping dict + regex anchored on unique IDs. Used 2026-05-26 to rename 345 village placeholder names across 13 files (1 master + 12 loc) = 4,485 replacements in <1s. Don't use the Edit tool (permission-prompted, slow, asymmetric-write risk for >50 changes) or sed (UTF-8/CRLF/locale hell on Windows + Git Bash).
- **Why:** Python `open(path, "rb")` + bytes round-trip preserves encoding losslessly (CRLF, BOM, exotic glyphs); PowerShell `Get-Content`/`Set-Content` loses CRLF unless careful with raw binary IO.
- **Prevent / pattern properties:** idempotent (regex anchored on unique ID → re-run is a no-op); lossless (UTF-8 → bytes → write-bytes); atomic per-file; safe by design (anchored on `id="<unique>"`, not text content). Encoding gotchas: write the script to a `.py` file via Write (don't inline via bash heredoc — parse errors); `sys.stdout = io.TextIOWrapper(..., encoding='utf-8', errors='replace')` for non-Latin debug prints; BOM presence may differ across files in one dir (`TAOM_Map/settlements.xml` has BOM, `loc_settlements.xml` don't) — the bytes round-trip preserves whatever was there, don't normalize. NOT for single-file <10 edits (use Edit) or structural XML changes (use `xml.etree`/`lxml`). Live example: `tools/Apply-MapVillageNames.py`.
- **Source:** memory/feedback_bulk_xml_rename_via_python.md + docs/reference/taom-map-settlement-naming.md (see feedback-taom-map-live-vs-stale-shadow)

### Add comprehensive diagnostic logging to live-only behavior, then strip after sign-off
When building/changing TAOM behavior whose correctness can only be confirmed live (combat BT decisions, clip selection, mount/agent state, anything not unit-testable), add comprehensive diagnostic logging up front, then remove it once confirmed in-game. Standing rule 2026-06-15: "We always need to add comprehensive logging to ensure our stuff is working correctly and then remove it later."
- **Why:** BT/engine behavior (which clip fires for which bearing, which cooldown branch won, whether a hit landed) is invisible to unit tests — the only oracle is `taom_debug.log` from a real battle. Comprehensive logging *proves* a fix rather than assuming it; stripping afterward keeps the log readable and off the hot path.
- **Prevent / how to apply:** single greppable prefix per feature (`[Spider][diag]`, `[Warg]`, `[Elephant]`) so removal is one grep/strip. **Gate on the event, not the tick** — log on the decision/fire event (cooldown-limited, ~once/2-5s per agent), never per-frame in a per-eval decorator (the C++-port hot-path-logging discipline, `feedback_native_port_hot_path_audit.md`, applies to managed code too). Log inputs AND the resolved choice (kind, clip, bearing sign+value, velocity, bone set, range/radius/window). Keep terminal hit/outcome logs until sign-off. Reference impl: spider directional-attack model (2026-06-15), `[Spider][diag] ATTACK fire:` in `SpiderAttackService.SpiderAttack`.
- **Source:** memory/feedback_comprehensive_diag_logging_then_remove.md (2026-06-15)

### A log-volume gate verified against the log that motivated it is not verified — and never gate on a steady-state quantity
A log-hygiene gate must be re-measured on a FRESH session after it ships. Commit `0abe1854` (2026-07-04) cut a 21 MB / 169,676-line session log by adding `if (added > 0 || topUp > 0 || removed > 0)` to CultureMarketplace's per-town daily line and claimed "~170k → ~2k lines per session." The next measured session (2026-07-26) still had **45,080** of them — 95.2% of the whole file. The gate had been inert since the day it shipped.
- **Why:** the `removed` term counts foreign items stripped from a town market. That is a **steady-state quantity**, not an event — vanilla restocks cross-cultural goods every day and the filter strips them again, forever, so `removed > 0` was true on 98.8% of ticks and 83.2% of all emitted lines existed for that term alone. This is the same "**gate on the event, not the tick**" rule as the lesson above, one level subtler: the gate *looked* event-shaped because it was phrased as a delta, but a delta that is non-zero every tick is a tick.
- **Why missed:** the fix was validated by re-running frequency analysis over the **pre-fix** 21 MB log, filtering it by the new predicate — data in which the pathological case (nothing injected, foreign strip alone) was indistinguishable from the healthy one. The commit's own trailer says so: `Not-tested: log volume itself (verified via frequency analysis of the live 21MB session log, not a unit test)`. No unit test can catch this (nothing asserts a per-tick DEBUG line), so the *only* oracle is a fresh session — and nobody re-measured for three weeks.
- **Prevent:** (1) For every term in a volume gate, ask *"is this non-zero in the boring steady state?"* — if yes it does not belong in the gate, though it can stay **in the message** (the foreign count still prints on every surviving line, so no visibility was lost). (2) A log-volume change is not done until a fresh post-fix session log has been frequency-analysed; treat the pre-fix log as a hypothesis generator, never as verification. (3) Before suppressing a high-volume line, confirm it is narrating equilibrium and not a runaway — here, removals/town/day were flat across the session (3.54 → 3.59 → 3.63 → 3.57) and roster counts plateaued, so nothing real was being hidden. A subagent read the same data as "the filter is losing the race, investigate before silencing"; the hour-over-hour trend refuted it. (4) **Latch the LOG, never the WORK.** `MainMenuCustomizer.CustomizeMenu` runs on every screen-root set, and a headless dedicated server sets that root thousands of times per boot with StoryMode and SandBox absent — so both "option not found" warnings fired every time, 4,803 `MainMenuCustomizer` lines in one server log. The fix latches the warnings (a `HashSet` gives one line per option, plus one applied-line per session) while the customization itself still runs on every call, because the engine can rebuild the initial-state options between sets and skipping the work would silently drop the rename on a real client. The tempting one-line fix — an `if (_alreadyRan) return;` at the top — trades a log problem for a correctness one.
- **Source:** CHANGELOG 2026-07-27 (`chore(logging)`), superseding the volume claim in the 2026-07-04 entry; the latch-the-log clause from the 2026-08-03 multiplayer field report (commit 9758fada).

### Log the outcome, not the intent — an engine action that returns `void` cannot tell you it did nothing
When announcing the result of a TaleWorlds action (`KillCharacterAction`, `ChangeOwnerOfSettlementAction`, any `Apply*` that returns `void`), log AFTER the action and only on a re-read of the state it was supposed to change. A pre-action log states an intent as if it were a fact, and if the caller re-evaluates the same population on a timer, the false statement repeats.
- **Symptom:** `RaceAge` logged `Hero X died of old age` then called `KillByOldAge`. 238 death lines for 222 heroes — 16 announced twice, one campaign day apart. `KillCharacterAction.ApplyInternal` marks-and-defers when the victim is in a `MapEvent`/`SiegeEvent` and returns without touching `HeroState`, so the hero stayed alive, matched the daily age check again, and was re-announced. (Its guard is `&& victim.DeathMark == KillCharacterActionDetail.None`, so the second call always lands — hence exactly two lines, never three. The same method also silently refuses the player character and any hero when the life/death cycle is disabled.)
- **Prevent:** give the adapter a `bool` return that re-reads the state after the action (`return !hero.IsAlive;`) and gate the log on it. Verify the re-read property is a plain field comparison, not a computed getter that could throw (`Hero.IsAlive => !IsDead => HeroState == CharacterStates.Dead` — safe). More generally: **an adapter wrapping a `void` engine action that can silently no-op should return whether it took effect**, or its callers cannot tell success from silence. There is a second reason to shape it that way, beyond the caller's need to know: an adapter that touches static engine state (`ModuleMenuAdapter` reads `Module.CurrentModule`) cannot be unit-tested, so any judgement it makes — including "is this miss worth a log line?" — is untestable by construction. `IModuleMenuAdapter.HideOption`/`RenameOption` now report a miss as `false` and the service owns the logging and its dedupe; the adapter's injected `IModLogger` became dead and was deleted. Push decisions down to the layer that has tests.
- **Source:** CHANGELOG 2026-07-27; `TAOM.Tests/Features/RaceAge/RaceAgeBehaviorTests.cs`; the untestable-adapter clause from the 2026-08-03 multiplayer field report (commit 9758fada).

### Grep the whole file for a symbol before commenting it out on an Explore agent's "used only by X" claim
Before commenting out (or disabling) any field/symbol an Explore agent flagged as "used only by <one method>," run a `Grep` for that symbol across the file (or repo) FIRST. Phase 1 inventories miss secondary call sites that only the compiler catches.
- **Symptom:** 2026-05-22 disabling the Pre-compile Shaders main-menu button. Phase 1 Explore reported static fields `_shaderTickAccumulator` and `_lastShaderCount` in `Main/SubModule.cs` as "used only inside the menu action body" (true for the lines it read), so the plan commented them out with the menu block. The build surfaced 5 more references inside `OnApplicationTick` (lines 564-584) — an independent in-game shader-progress reporter. Plan was rebuild-fail-revert. A 10-second grep would have caught it during planning.
- **Prevent:** grep the file for the symbol before the first Edit, especially when the field has a generic name (`_count`, `_accumulator`, `_lastX`), the file is large (>300 lines, Explore reads in chunks), or the agent enumerated specific lines without stating "and nowhere else." Absence of evidence ≠ evidence of absence. File-level analogue of `think-before-coding.md`'s assumption-surfacing rule.
- **Source:** memory/feedback_grep_field_references_before_commenting.md (2026-05-22)

### Authoring a new hook: mirror the sibling's FULL convention set
When adding a hook in an existing category (Stop reminder, PreToolUse gate, PostToolUse logger), copy the nearest sibling's ENTIRE behavioral surface — detection mechanism, **muting/idempotency** (early-exit when already handled), I/O preamble (`INPUT=$(cat)` verbatim), and exit semantics (`exit 0` non-blocking vs `exit 2`/JSON `deny`). Consciously match-or-deviate on each, not just the part you're focused on.
- **Why missed:** 2026-05-29 — the new `check-verification-evidence.sh` Stop hook copied `check-deep-review.sh`'s detection (git state, stderr, exit 0) but NOT its muting → it re-nagged on every Stop while a `.cs` file stayed dirty (MED, caught in adversarial review before commit). `mark-verification-run.sh` also hand-wrote its stdin preamble (`cat 2>/dev/null` + `printf`), diverging from 13 sibling hooks (LOW). Same shape as the native C++ port hot-path miss — architectural focus consumes the audit budget; surrounding conventions ride along unaudited.
- **Prevent:** pre-flight pass over a sibling's WHOLE body before committing a new hook. Checklist in `.claude/rules/harness-facts.md` → "Authoring a new hook — mirror the sibling's FULL convention set." (Related: when adding discipline text to a skill, point to the centralized rule and add only the skill-specific delta.)
- **Source:** memory/feedback_hook_authoring_mirror_siblings.md + docs/reviews/rca-superpowers-enforcement-2026-05-29.md

### A mute that greps for a token nothing writes is dead, and reads as working
`check-deep-review.sh` muted its Stop reminder by grepping `agent-audit.log` for `deep-review|Standards Compliance|Efficiency.*Performance|...`, the review's lens titles. `log-agent.sh` writes only `[TS] agent_type=<type> agent_id=<id>`, and the reviewers ran as `Explore` and `taleworlds-researcher`, so across both log generations the mute matched 0 lines and never fired. The lesson above held it up as the muting example to copy.
- **Why missed:** the consumer was written against what the author expected the log to hold, not against a line the writer had produced. Every run of the hook looked fine because a reminder that always fires is indistinguishable from one that fires correctly.
- **Prevent:** a hook that reads another hook's output (a log line, a state file) gets a two-direction case in `tools/test_hooks.sh` that drives the REAL writer and the REAL reader together: without the event it must fire, after the writer logs it it must not. Section 7 does this for the deep-review mute; the pattern now names `agent_type=deep-reviewer`, the one token the writer emits.
- **Source:** `/deep-review` overhaul review, 2026-09-18, `docs/reviews/rca-deep-review-overhaul-2026-09-18.md`.

### Parallel-port coordination hook etiquette: accept its authority; don't fix others' WIP
TAOM's coordination hook auto-applies `<Compile Remove>` lockouts and comments out IoC/SubModule registration calls when sibling parallel-port sessions ship transient build errors — a defensive measure to keep `master` green. Accept the hook's authority: only remove your own feature's lockouts after the build is verified clean; do NOT fix other sessions' WIP code as a side-effect of unblocking your own build.
- **Why:** EquipPresets port (2026-05-06) — 5 concurrent sessions (QuickActions, FiefManagement, SmartCavalryAI, CompanionTactics, EquipPresets) each broke shared files (`Main/IoC.cs`, `Main/SubModule.cs`, `Main/TAOM.csproj`, `TAOM.Tests/TAOM.Tests.csproj`) at different points; the hook locked out each broken module and restored only after the owning session verified clean. Stabilized to 1598/1598 tests.
- **Prevent:** when your code is excluded, verify it compiles in isolation THEN remove the exclusion — if the hook re-applies within seconds, your code STILL has an error (fix it, don't fight the hook). When OTHER sessions' code blocks your build, either add their code to the lockout list (mirror the hook's pattern + document `// TEMP: parallel-port — re-enable when X builds clean`) or stop and report (per `environment-failures.md`). The line: anything inside YOUR feature folder is yours; shared csproj/IoC/SubModule is shared infrastructure — touch only when necessary, mirror the hook's patterns, document. Never modify another session's tracked code as a side-effect without explicit authorization.
- **Source:** memory/feedback_parallel_port_coordination_hook.md (EquipPresets port, 2026-05-06)

### Root cause analysis (Phase 3e) is a mandatory BLOCKING GATE — stop skipping it
Root cause analysis (step 3e in `/review-codex`) is MANDATORY; multiple sessions have skipped it. After verifying Codex findings (3d) and BEFORE implementing any fixes (3f), STOP and produce the root-cause table. Treat the "BLOCKING GATE" language literally — do not proceed past 3e until the table is written. This applies to every `/review-codex` run, not just when the user is watching.
- **Why:** the root-cause table is how TAOM prevents the same bug category recurring in future features; without it the same mistakes repeat. The user has corrected this multiple times and is frustrated by the pattern.
- **Prevent:** do NOT dismiss findings as "N/A" or "one-time" — every confirmed bug gets a real root cause + preventive action. Do NOT produce the table retroactively after being caught — it must be proactive in the natural flow.
- **Source:** memory/feedback_root_cause_mandatory.md

### `-p:DisableModuleCopy=true` is broken when the game is running — build with `-p:ModuleId=` instead
When Bannerlord is **running** (live debug session) it locks module DLLs, so `./build.ps1` and `dotnet build -p:DisableModuleCopy=true` both FAIL with `System.UnauthorizedAccessException: Access to the path '...\Modules\<Module>\bin\Win64_Shipping_Client\0Harmony.dll' is denied` — the post-build `CopyFolder` can't delete the locked DLL. This is an environment file-lock, not a compile error (the C# compiles fine before the copy step). `-p:DisableModuleCopy=true` is **ineffective** in `bannerlord.buildresources` 1.1.0.129: only the umbrella `PostBuildCopyToModules` target is gated by it, but `CopyBinariesWindows`/`CopyBinariesWindowsStore`/`CopyModule` ALSO hook `AfterTargets="PostBuildEvent"` and their conditions check only `$(ModuleId) != '' AND Exists($(GameFolder))` (verified reading `Basic.targets` lines 47-65, 2026-06-15).
- **Prevent:** build/test with `-p:ModuleId=` (empty) — all three copy targets are gated on `$(ModuleId) != ''`, so an empty ModuleId skips every game-folder copy while compilation + `GameFolder` HintPaths stay intact: `dotnet build TAOM.sln -c Debug -p:ModuleId= --nologo --verbosity quiet` then `dotnet test TAOM.Tests -c Debug --no-build -p:ModuleId= --nologo`. Do NOT empty `GameFolder` to skip the copy — that breaks the DLL HintPaths and compilation fails.
- **Source:** memory/feedback_disablemodulecopy_broken_use_empty_moduleid.md (EMPIRICAL: TAOM 2026-06-15, CultureFeatAdapter NRE fix during a live debug session)

### "File read failed" / "GPU device suspended" / CC-freeze in Bannerlord can be GPU-driver, not files — check `nvlddmkm` FIRST
Bannerlord's engine surfaces GPU device-loss as "File read failed! Please try to verify your installation!" — a message that strongly implies a file/mod-data issue. Before bisecting mod code, touching the shader cache, or renaming RDC files, run the cheap GPU probe: `Get-WinEvent -ProviderName nvlddmkm` (AMD: `amdkmdag`/`amdwddmg`). Zero events → genuine file/mod issue; Event ID 13/153/4101 in the symptom window → GPU instability is the cause, stop chasing files.
- **Why:** RCA 2026-05-20 chased the wrong layer for hours. Compounding false signals: a different GUID fails each crash (async-load queue position is non-deterministic); `Missing shader from sack` lines (normal on-demand compiles, NOT cache corruption); empty 181-byte `rgl_log_errors_*.txt` (means the GPU hung so hard the engine couldn't flush stderr, not bad file IO). The afternoon "GPU device suspended" had 339 `nvlddmkm` Event 13s (`Graphics Exception ESR 0xb100020`, MMU fault); zero at any other point. Confirmed bad driver: NVIDIA 596.49 (`32.0.15.9649`) on RTX 5080 — Event 13 `Multiple Warp Errors` + ESR `0xb0d0020`, broadened to desktop-wide freezes + Kernel-Power 41s (2026-05-21).
- **Prevent / do-NOT:** don't delete/rename orphan RDC files (just moves the failure to the next queued file — cascade `48AA370A → 8012DF0D → C19B1338`); don't rename `compressed_shader_cache.sack` on a single `Missing shader from sack` line (forces a 20k+ shader recompile storm that can hard-freeze CC — a worse problem); don't bisect mod code for a "started today" crash without first checking the system change timeline (`Get-HotFix -ge AddDays(-3)` + ask about driver/Windows updates). Remediation is user-domain (per `environment-failures.md`) — DDU + clean reinstall or driver rollback.
- **Source:** memory/feedback_bannerlord_async_load_check_gpu_first.md (RCA 2026-05-20 + 2026-05-21 follow-up; see feedback_shader_cache_invisible_cc, reference_bannerlord_slow_load, environment-failures.md)

### Data-mutating XML scripts must round-trip byte-faithfully (BOM + encoding) and compare ids case-insensitively
**THIRD INSTANCE 2026-08-06 — the rule was right, its LOADING was the defect.** `tools/oneoff/fix_uruk_hai_hands_teamcolor.py` shipped with the forbidden mixed shape (plain `utf-8` text read + text write) despite this lesson existing since 2026-05-28. Root cause of the recurrence: the convention lives in `tools/README.md`, which **nothing auto-loads**, and `.claude/rules/moduledata-validation.md` was paths-scoped to *repo* ModuleData only — so authoring a script that edits the game install loaded no rule at all. Fixed by extending that rule's `paths:` to `tools/**/*.py` + `tools/**/*.ps1` and inlining both sanctioned idioms there, so writing any tool now surfaces the convention. A blocking lint was evaluated and **rejected**: 92 of 124 XML-writing scripts trip a naive mixed-shape heuristic, so a build gate would fail on pre-existing debt and false-positive on read-only analyzers. Two sibling defects in the same script, same root: a dormant branch spliced bare `
` into CRLF files, and the target set was derived by substring containment rather than exact-token compare. **When a lesson recurs, check whether the rule is reachable from where the code is written before writing the lesson a third time.**

Any TAOM script that EDITS Bannerlord ModuleData XML (`tools/*.py`, `*.ps1`) must round-trip byte-faithfully: detect the BOM via `read_bytes`, decode `utf-8-sig`, write `write_bytes` with an explicit `b"\xef\xbb\xbf"` prefix re-prepended only if the file had one. Bannerlord XML is UTF-8 — some files carry a BOM (`TAOM_Map/settlements.xml`), most repo files don't — with CRLF and non-ASCII (û, é, î, ñ). Scene/asset/id membership checks must be case-insensitive (Windows resolves `HART_ISENGARD` → `HART_isengard`) — lowercase both sides.
- **Why missed:** `/deep-review` 2026-05-28 (scene tooling). A family of scripts (`audit_scene_names`, `audit_battle_scenes`, `remap_stale_scene_names`, `add_bandit_faction_banner_keys`, `add_bandit_hideouts`, `migrate_hideouts_to_lotr`) grew across many turns with no shared I/O convention → each reinvented file IO and drifted. No live corruption occurred but it was fragile. The 5 core deep-review agents are C#-centric and do NOT review Python/PowerShell tooling — a script bug can corrupt live data silently with zero C# signal.
- **Prevent:** the canonical pattern (also in `tools/README.md` "XML I/O convention"): `had_bom = path.read_bytes().startswith(b"\xef\xbb\xbf"); text = path.read_text(encoding="utf-8-sig"); ...edits...; path.write_bytes((b"\xef\xbb\xbf" if had_bom else b"") + text.encode("utf-8"))` + `.bak` backup before destructive write. Anti-patterns: writing the BOM as a U+FEFF string literal (fragile if the `.py` is re-saved), reading a BOM file with plain `utf-8` (leaves a stray U+FEFF at pos 0), case-sensitive id checks. When a changeset includes data-mutating scripts (especially ones writing OUTSIDE the repo to the `TAOM_Map` game install), launch a dedicated Tooling Correctness agent (`.claude/skills/deep-review/SKILL.md` Step 2c).
- **Source:** memory/feedback_xml_tool_bom_io_convention.md + docs/reviews/rca-scene-tooling-2026-05-28.md + tools/README.md (siblings: feedback_compare_against_vanilla_before_mirroring, feedback_scene_name_refs_break_on_version_bump, feedback_re_sub_backref_followed_by_digit)

---

### TAOM's working tree is concurrently mutated — verify the index right before commit, HEAD before any reset
A second actor (user terminal, format-on-save, parallel-port build watcher) mutates the repo while you work, so the index can be contaminated between stage and commit and your commit may no longer be HEAD. On 2026-06-01 a user `git add CHANGELOG.md` during an `AskUserQuestion` wait swept their entry into a no-pathspec commit; a `git reset --mixed HEAD~1` then un-committed *their* commit stacked on top of mine.
- **Why missed:** `git commit`/`reset` assume a stable solo-owned index and stable HEAD; in this repo neither holds, and the long wait between stage and commit (especially `AskUserQuestion`) is the danger window.
- **Prevent:** Re-run `git diff --cached --stat` in the **same** tool call as the commit, or stage+commit atomically in one chained command. Before ANY `git reset`, run `git reflog -3` / `git log --oneline -3` and confirm HEAD is what you think. A pushed commit with a child can't be fixed without history rewrite (force-push is blocked) — accept cosmetic splits. Sibling: [[feedback_git_commit_sweeps_prestaged_concurrent_files]].
- **Source:** memory/feedback_concurrent_repo_commit_race.md

### When the user shares a repo to mine, drill in — don't summarize the README
For a "what can we use from here?" repo share, do an exhaustive review: open the high-signal files (SKILL.md, system prompts, rule files), not just the README. Standing user expectation (2026-04-25): *"I am going to keep adding github repos. Please review everything."*
- **Why missed:** N/A — this is a standing workflow preference, not a bug. (WebFetch's summarizer mangles GitHub content and has surfaced prompt-injection in past reviews — use `curl https://raw.githubusercontent.com/...` for real file contents.)
- **Prevent:** Output structure: Context → What's new → What we already match → What to skip → Recommended minimum action → Files that would change. Evaluate each interesting piece against the existing `.claude/`. In plan mode, write the assessment to the plan file then ExitPlanMode. This is the review depth the `/adopt-external` workflow encodes.
- **Source:** memory/feedback_repo_review_thoroughness.md

### A structural refactor's leftover-reference sweep must cover living docs, not just code
When a refactor renames/moves/deletes types, folders, or public methods, grep the ENTIRE repo for the old names — and fix the hits in **living documentation** (`docs/features/*.md`, `docs/ai-includes/*.md`, `CLAUDE.md` Key Paths blurbs), not only `*.cs`. Historical records (past CHANGELOG entries, `docs/reviews/rca-*.md`, audit snapshots, REVIEW-LOG) describe the state at their time and are left untouched. CLAUDE.md edits are gated by `config-protection.sh` — surface the needed correction to the user instead of forcing it.
- **Why missed:** the 2026-07-01 overnight refactor stack (ElephantLike unification, #305) deleted `Elephant/BehaviorTreeElements/` + `Mumakil/BehaviorTreeElements/` and renamed 6 types; the post-refactor leftover sweep grepped `*.cs` only, so `docs/features/elephant.md` + `mumakil.md` kept dead links and dead type names. Caught by the `/deep-review` completeness agent (2 confirmed MED/LOW findings — the only findings in an otherwise-clean 6-dimension review).
- **Prevent:** the refactoring-specialist agent's Method now includes a mandatory step 6 "Documentation sweep" (grep old identifiers repo-wide with no file-type filter; classify hits living-vs-historical; update living, leave historical). Orchestrator-led refactors follow the same step. The `/deep-review` completeness agent's stale-doc check (added this session) is the backstop.
- **Source:** docs/reviews/rca-refactor-stack-2026-07-01.md

### A commit message's claimed deltas are part of the diff — verify each one before committing
When a commit message or CHANGELOG entry claims a deliberate behavioral delta ("X now also logs Y", "gains Z"), grep the staged diff for each claimed delta before committing. Refactor review discipline points one way only (hunt *unintended* changes in moved code); nothing checks that *promised* changes actually landed, so a half-delivered intent ships as a documented lie.
- **Why missed:** round-2 R4 (2026-07-01) claimed "the elephant gains the late-attach counter + first-late log" — the mid-mission half was wired but the mission-end summary (present in the Spider/Mûmakil siblings) was not. The claim was written from intent, not read back from the diff. Caught by the deep-review standards + wiring-parity agents comparing the three behaviors side-by-side.
- **Prevent:** treat claimed deltas like claimed counts/hashes under `evidence-over-claims.md` §C — produce them FROM the diff. For sibling-parity refactors, diff the siblings against each other at the same call sites, not just new-vs-old per file.
- **Source:** docs/reviews/rca-round2-cleanups-2026-07-01.md

### Generated data files get hand-edited downstream — regen must diff empty BEFORE any --apply
`taom_lord_skill_sets.xml` says "Generated ... do not edit by hand", but the legendary-lord hierarchy commit (1f7a7a9a) hand-tuned 14 canonical sets and hand-added 3 (Sauron/Witch-King/Thranduil) without syncing the generator. The next blind `--apply` would have reverted all 14 and DELETED Sauron's set the day after #321 shipped. The drift was caught only because the balance plan mandated a regen-idempotency pre-check.
- **Why missed:** the hand-edit commit documented its own debt in a CHANGELOG note ("update its canonical entries first if regenerating") — documentation is not enforcement, and two months later nobody re-reads a CHANGELOG note before running a generator.
- **Prevent:** the pre-flight is now codified in `docs/ai-includes/lord-skills-authoring.md` (Quick reference + gotchas): regen on a clean tree, require an empty `git diff`, sync the generator first on any drift (done in 874e7574 with a regen==committed acceptance check). Applies to EVERY "generated — do not hand-edit" artifact in the repo.
- **Source:** commits 1f7a7a9a (debt) + 874e7574 (sync); #322 session 2026-07-02.

### git diff presentation is not file content — verify block equality before staging surgery
During #326 close-out, `git diff` showed lord_BC2_2's face-tag block as removed (then re-added elsewhere): pure diff re-anchoring noise around adjacent skill-value changes, not a real edit. A "surgical hunk exclusion" built on that presentation reverse-applied a phantom hunk into the index and had to be unwound; comparing the actual block between `git show HEAD:file` and the worktree proved them near-identical in seconds.
- **Why missed:** a parallel session owned uncommitted work in the same tree, so an unexplained "removal" pattern-matched to "their edit — exclude it" instead of "diff artifact — verify it". The exclusion machinery was built before the block-level comparison was made.
- **Prevent:** before any partial-staging surgery keyed off a diff hunk, extract the touched block from HEAD and worktree and compare CONTENT (regex the element out of both). If they match, the hunk is presentation. Cheap, and it inverts the default: verify first, machinery second.
- **Source:** #326 session 2026-07-03; evidence-over-claims §C applied to git output.

### In headless Blender, every dimensions/bound_box/matrix_world read after a mutating op needs view_layer.update()
Four incidents in two days (rivendell asset pipeline 2026-07-15/16): stale `matrix_world` right after import baked garbage transforms; stale `bound_box` after `join()` made a tiny-cluster filter degrade, report dims read 0.0, and the chunk re-pivot silently no-op; a "record foliage transforms" feature read matrices AFTER a bake had zeroed them all to Identity.
- **Why missed:** ops-based flows force depsgraph evaluation implicitly, so the bugs only appear in data-level/headless paths; and the visible symptom (dims 0.0 in a report column) was dismissed as "cosmetic" instead of traced.
- **Prevent:** treat `bpy.context.view_layer.update()` as mandatory after import/join/transform_apply and before any `matrix_world`/`dimensions`/`bound_box` read; snapshot transforms BEFORE any bake step; never label an anomalous report value cosmetic without tracing it. RCA: `docs/reviews/rca-asset-pipeline-tools-2026-07-16.md`.
- **Source:** deep-review 2026-07-16 (asset-pipeline tooling agents).

### Multi-script pipelines glued by name agreement need ONE shared derivation, and a safety claim in a docstring is a bug until enforced in code
The rivendell/tents pipeline's only integration contract is string agreement (texture stems ↔ material names ↔ mesh ids ↔ meshlists). Five drifted `sanitize()` copies, a collision-disambiguation one script performs and its consumer can't derive, a `MISSING:` convention its consumer never handled, and meshlist producers added without re-auditing readers — plus a `--force` flag whose docstring promised hand-made files were safe while the code had no such check, and a `--dry-run` that still mkdir'd + wrote reports.
- **Why missed:** per-file review passes structurally cannot see cross-file contract drift; docstrings were written as intent under iteration pressure.
- **Prevent:** shared helpers (or emitted sidecar maps) for any name derivation used by ≥2 scripts — the tooling twin of the parallel-builder-briefs rule; on review, diff every duplicated helper; verify every docstring safety claim has an enforcing code path; dry-run must gate every mutation including mkdir. RCA: `docs/reviews/rca-asset-pipeline-tools-2026-07-16.md`.
- **Source:** deep-review 2026-07-16, cross-script consistency agent (2 HIGH gaps confirmed live).

### When a rewrite adds an early return to a loop body, enumerate what the old unconditional path guaranteed
The `FileLogger` crash-durability rewrite added `if (_logFile == null) return;` at the top of `Drain()` for null-safety. The old code had no guard — it dequeued unconditionally and wrote via `_logFile?.`, which *incidentally* guaranteed the queue always drains. That guarantee was load-bearing for `ProcessQueue`'s `while (!_stopping || !_queue.IsEmpty)` exit condition: post-`Dispose` the new guard leaves items queued forever, so a still-live writer thread spins at 100% of a core until process exit.
- **Why missed:** the new guard is locally correct and globally a liveness regression. The rewrite preserved ordering and null-safety (both tested); the drain-regardless property was never named, documented, or tested — it was an emergent side effect of the old shape.
- **Prevent:** when adding a guard clause to a method a loop depends on, read the loop's exit condition and ask whether the guard can permanently prevent it from clearing. Pin the invariant with a test asserting the *side effect the loop needs* ("the queue drains"), not merely the absence of an exception. RCA: `docs/reviews/rca-battle-load-blind-window-2026-07-16.md`.
- **Source:** deep-review 2026-07-16, dedicated concurrency agent (MED, RED-proven: "Drain() left 200 item(s) queued after Dispose").

### Before dispatching /deep-review, name the changeset's riskiest property and check a core agent actually covers it
Commit `c53c8436` was nominally a Harmony changeset (4 new bindings incl. a private engine method) — covered from three directions by Agents 1/2/5, all clean. Its *actual* risk was a lock/liveness rewrite of `FileLogger`, which every feature depends on. Both confirmed defects were in those 20 lines, and all five core agents read the file and missed both; they were found only because a 6th concurrency agent was hand-rolled.
- **Why missed:** the 5 core agents are calibrated for TAOM's usual work (Harmony, GameModels, adapters, XML). Agent 3 came closest but frames locks as a *throughput* concern — it asked "how long does this block?" (and got the number wrong: it claimed a 50ms stall from a `Thread.Sleep` that sits outside the lock) instead of "can this loop fail to terminate?"
- **Prevent:** name the single riskiest property of the changeset before dispatch; if no core agent's rule set covers it, write the extra agent. The core five are a floor, not a ceiling — the skill says so, and this is the worked example. Triggers: threading/locking, process lifetime, native interop, anything under `Main/Core/` that every feature depends on. RCA: `docs/reviews/rca-battle-load-blind-window-2026-07-16.md`.
- **Source:** deep-review 2026-07-16 (6 agents; 5 core PASS, 6th found 2 MED).
### When an approved plan says "fix it in data", fixing it in code instead is a rule breach waiting to happen
The BannerBearers plan (2026-07-16) specified adding `<banner_bearer_replacement_weapons>` to the cultures missing it, with C# only as a defensive backstop. Mid-implementation the reasoning shifted -- "a C# fallback reading the troop's own sidearm is per-troop accurate and maintenance-free" -- and the XML was skipped. That single deviation produced an ADR-002 breach (a `for`+`if` loop inside a GameModel, which `.claude/rules/gamemodels.md` rejects as binary regardless of line count), a spurious nullable question, two efficiency findings, and a master-toggle leak. All four dissolved the moment the plan's original data fix was applied and the C# was deleted. The deep review's own suggested fix was worse still -- move the loop into the service -- which would have breached ADR-007 by putting the sealed `BasicCharacterObject`/`ItemObject` across a service boundary.
- **Why missed:** the deviation was reasoned locally ("this is more accurate") without re-checking it against the rules the plan was written to satisfy. Plans get scrutiny; mid-implementation changes usually do not.
- **Prevent:** treat a mid-implementation deviation from an approved plan as a decision needing the same scrutiny as the plan -- state it explicitly and re-check it against the ADRs before proceeding. Corollary: prefer data over code for anything expressible as data. Data is validated by `validate_moduledata.py` plus a parse smoke test and cannot breach an architecture rule; the equivalent C# can, and did. A build-time test pinning a data invariant beats runtime C# defending it.
- **Source:** docs/reviews/rca-banner-bearers-2026-07-16.md (finding 4, HIGH).

### Blender's Smart UV Project is the wrong charter for dense organic triangulation — probe UV candidates before spending a bake
Re-UV'ing the Tripo AI throne (42.7k uniform tris) for Substance paintability, `uv.smart_project` made fragmentation WORSE at every angle limit probed (66–89°: 1,485–2,112 islands at 17–24% UV utilization, vs the source atlas's 298 at 53%) — its per-face normal-bucket clustering shatters bumpy meshes. An xatlas-style charter (BFS region-growing on angle-to-chart-average-normal + sub-20-face fragment absorption into the most-shared-boundary neighbour + planar projection + `pack_islands`) landed 128 islands / 57% / 1.4% fold-over at spread 75°.
- **Why missed:** smart_project is the reflex "auto-UV" op and its defaults look reasonable; nothing fails loudly — the first full run baked 4 maps onto a 1,993-island layout before the report's island count was compared against the baseline.
- **Prevent:** measure the unwrap BEFORE committing a bake to it: islands + UV utilization + flipped-face count (fold-over telemetry), compared against the incumbent atlas as a gate. `blender_prep_tripo_prop.py --probe-angles/--probe-spreads` is the pattern (script named `blender_prep_witchking_throne.py` at the time) — candidates cost seconds, bakes cost minutes each. Push chart spread past 90° only knowing fold-over jumps (5.6–10% probed) into visible bake artifacts.
- **Source:** Witch-king throne prep session 2026-07-25 (probe JSON in the session DONE.txt records; numbers reproduced in the script docstring).

### `tools/README.md`'s XML I/O convention binds throwaway and external-module scripts too — the paths-scoped rule only fires inside the repo
The convention (`tools/README.md:7-24`) mandates one of two byte-faithful idioms — `utf-8-sig` decode plus BOM re-prepend on a bytes write, or a full binary round-trip — forbids the mixed `utf-8`-decode-plus-text-write shape, and requires a `.bak` before destructive writes. `.claude/rules/moduledata-validation.md` is paths-scoped to **repo** ModuleData directories, so a script editing `Modules/<Mod>/ModuleData/*.xml` in the game install loads no convention at all, and `tools/README.md` is not auto-loaded by any rule. A scratchpad one-off is exactly where the discipline gets dropped, and it is also where the blast radius is worst: the target file is live and not git-tracked, so there is no revert path.
- **Why missed:** the 2026-07-26 crafting-piece fix script read with plain `utf-8` and wrote in text mode, and carried no internal backup or post-write parse check. Harmless that run — the target had no BOM (verified), and `newline=""` on both ends preserved LF — but the same script pointed at a BOM'd sibling like `TAOM_Map/settlements.xml` (named in the README precisely because it has one) would leave a stray `U+FEFF` in the text. Both safety nets happened to be supplied out-of-band by the operator rather than by the script.
- **Prevent:** Before writing any script that edits Bannerlord ModuleData XML — repo or game install, permanent or scratchpad — open `tools/README.md` "XML I/O convention" and pick one idiom. Have the script take its own `.bak` and re-parse its output before treating the run as successful, rather than relying on the operator to remember. Verify BOM/CRLF/non-ASCII preservation by byte-comparing against the backup afterwards, not by eyeballing the diff.
- **Source:** [rca-crafting-usage-features-2026-07-26.md](../rca-crafting-usage-features-2026-07-26.md) (findings #1–2) · convention origin: [rca-scene-tooling-2026-05-28.md](../rca-scene-tooling-2026-05-28.md)

---

### Before hand-editing a generated field, check whether a generator owns it

Three Crossbow values were hand-tuned in `troops_erebor.xml` without checking that `tools/rebalance_troops.py` derives that exact field from level + `CULTURAL_MODS`. Its `--dry-run` wanted all three reverted to the formula values; the next `--apply` would have undone the fix with no warning and no diff to review.
- **Why missed:** the question "does another tool own this field?" is in no per-file review's rule set. The data change was self-consistent, validated, and tested — the conflict lives entirely outside the changed file.
- **Prevent:** when hand-editing a value in generated or regenerable data, grep `tools/` for a script that writes that field. If one exists, add the id to its skip list AND record the residual in the owning feature doc, in the same commit. A hand-tune with no skip-list entry has a shelf life measured in "until someone regenerates."
- **Source:** docs/reviews/rca-erebor-equipment-sweep-2026-07-30.md (F5).

### `<DependedModuleMetadatas>` is a launcher extension — the vanilla engine never parses it

`TaleWorlds.ModuleManager.ModuleInfo.LoadWithFullPath` (installed v1.4.7) reads exactly four child
elements of `<Module>`: `DependedModules`, `ModulesToLoadAfterThis`, `IncompatibleModules`,
`SubModules`. There is no branch for `DependedModuleMetadatas` anywhere in the type — it is a
BUTR/BLSE launcher extension. Vanilla ordering is a topology sort over `DependedModules` plus any
module whose `ModulesToLoadAfterThis` names you.
- **Why missed:** TAOM's manifests already use `DependedModuleMetadata … order="LoadBeforeThis"` rows
  for Native/SandBoxCore/Sandbox/CustomBattle, and those orderings hold — but only because the same
  modules are ALSO declared in `<DependedModules>`. Copying the idiom for a new, optional co-op module
  (which deliberately must not be a hard `<DependedModule>`) carried an implication the element does
  not have on its own, so the "TAOM loads before the co-op layer" guarantee the adjacent comment
  relied on was not established for a vanilla-launcher user.
- **Prevent:** to express "load X after me" in a way the game honours, use `<ModulesToLoadAfterThis>`.
  Keep the metadata row as the BUTR-launcher mirror if you like, but never as the only mechanism. When
  a manifest edit is load-bearing, decompile `ModuleInfo.LoadWithFullPath` rather than trusting the
  BUTR `SubModule.xsd` the file references — the schema describes what launchers accept, not what the
  engine reads.
- **Source:** `docs/reviews/rca-coop-interop-2026-07-31.md` finding #5

### If a shipped artifact's identity never changes, "did I ship the new one?" is unanswerable — by you, the user, or the launcher

- **Symptom:** players' characters rendered prone in every UI tableau. Shipping a rebuilt `TAOM.dll`
  alone did not fix it; shipping `TAOM.dll` **and** `TAOM.Dependencies` did. `Main/TAOM.csproj` has a
  `ProjectReference` to `TAOM.Dependencies.csproj` and resolves **HarmonyLib and UIExtenderEx through
  that assembly**, so a stale pairing fails at the member level during patch application — the
  HeroRace preview patches never apply and the tableau falls back to vanilla resolution.
- **Why missed:** all three version signals were constant. `Dependencies/_Module/SubModule.xml` had
  read `v2.0.5` on every release; both assemblies carry frozen assembly/file versions
  (`TAOM.Dependencies` `0.1.0.0`, `TAOM` `2.0.0.0`) on every build ever made, so .NET binds any pair
  without complaint and fails later; and `Main/_Module/SubModule.xml` declares **no
  `DependedModule` for `TAOM.Dependencies` at all**, so the launcher has nothing to check. The only
  distinguishing evidence was a file timestamp, which does not survive a zip and a download. Hours
  went into race data, action sets, shader caches and duplicate-BUTR theories before the artifact
  identities were compared.
- **Prevent:** a version string that never changes is worse than none, because it reads as
  information. Stamp real build versions into shipped assemblies; bump the module `<Version>` when
  the assembly changes; declare inter-module dependencies with a version pin so the **launcher**
  refuses a mismatched pair; and log the build stamps at startup so any user report answers this in
  one line.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md`

### Two concurrent sessions in one worktree: `git add -A` commits the other session's half-finished work

On 2026-08-01 two Claude sessions worked the same clone. The second ran `git add -A` and committed
`633b87e5 docs(coopinterop): reconcile the record with what shipped` — which swept in the first
session's in-progress `Directory.Build.props` change, a `SubModule.xml` dependency pin, and a
`BuildStampReport` call **whose parser was still broken** — then pushed it. For several commits the
branch carried a version-mismatch detector that silently never fired, under a commit message about
documentation.
- **Why missed:** neither session can see the other's working tree, and `git status` looks like your
  own mess. The staging discipline that protects you (staging named files, never `-A`) protects
  nothing if the *other* session does not follow it — and the commit message will describe only that
  session's work, so the sweep is invisible in the log.
- **Prevent:** when a second session may be running, stage explicit paths, never `git add -A` or
  `git commit -a`. Before committing, diff the staged set against what you actually touched and drop
  anything you do not recognise. For genuinely parallel work give one session its own worktree
  (`isolation: "worktree"` on the Agent call, or `git worktree add`) — shared-tree collisions are
  already on record here from the 2026-05-06 build-watcher cascade. If a sweep happens anyway, check
  whether the swept state was *coherent*: the danger is not the wrong commit message, it is shipping
  a half-finished change that compiles.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md`; commits `633b87e5`, `e0e4fd57`

### Build both, ship both — never hand-copy one module out of a working tree

- **Symptom:** same incident. The dev install ran `TAOM.dll` from 07-31 and
  `TAOM.Dependencies.dll` from 07-31, while the release carried 07-30 and **07-17** respectively —
  so the exact shipped combination had never been run by anyone. A mid-incident attempt to fix it by
  copying just the newer `TAOM.Dependencies` into the release produced the *inverse* mismatch.
- **Why missed:** "works on my machine" was structurally guaranteed, not lucky. The dev machine is
  the one place where every module is always freshly built from the same tree.
- **Prevent:** rebuild every coupled module from one source state and ship them together. If a
  hotfix tempts you to copy a single DLL into the release payload, that is the moment the pairing
  becomes untested. Also keep runtime artifacts out of the payload — this release shipped the dev's
  `diag.log`, `failed-mods-catalog.txt` and `last-good-modlist.txt`, so every user's log began with
  the dev's session history and their own sessions appended to it.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md`

---


### When a docstring names a catastrophic failure mode, test the failure path

`generate_black_numenorean_weapons.py` opened with: "A piece id present in file 1 but missing from 2
or 3 makes the weapon fail to load with NO log line, which is why all three are written in one pass."
The detection for a missing XSLT template was implemented. The consequence was not: it printed the
NOT-FOUND note among eight others, wrote all the files anyway, and exited 0.

- **Why missed:** the happy path was exercised repeatedly (dry-run, apply, idempotency re-run) and
  the failure path never was, so the gap was invisible to every run.
- **Prevent:** a guard whose docstring calls the failure catastrophic needs a fixture that triggers
  it. Here that was a copy of the ModuleData dir with one template renamed; the fix is confirmed by
  exit 1 on that fixture and exit 0 on the good path.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` finding 4.

### Sibling scripts written in one session drift from each other

Four generators authored in one sitting ended up with four conventions: three detected the target
file's line endings and one hardcoded `
` (inserting 328 LF lines into a CRLF file), three guarded
the backup against overwrite and one did not, two passed `count=1` to `str.replace` and one did not.

- **Why missed:** each script was reviewed against the convention, never against its siblings.
- **Prevent:** diff sibling scripts against each other before shipping. The axes that actually
  drifted: EOL handling, backup guards, replace counts, dry-run reporting, fatal-path handling.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` findings 4, 9, 10.

### After editing a generated file, grep `tools/` for the generator that owns it

`taom_partyTemplates.xml` gained 13 stacks across 16 templates. `tools/generate_clan_heraldry.py`
upserts `<MBPartyTemplate>` blocks **wholesale** from `clan_heraldry/<culture>.json`, and that JSON
carries no `mordor_num` entries, so a future run would silently delete the feature from 15 of the 16
templates and revert the party-size rescale with it.

- **Why missed:** the search was "what CONSUMES these troop ids", which finds the models and configs.
  It does not find the tool that REGENERATES the file being edited.
- **Prevent:** after editing any ModuleData file, grep `tools/` for writers of that filename. A
  regeneration is a silent revert, and it will not fail any gate.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` finding 8.
- **Repeat:** 2026-10-21 (#957): `tools/complete_lords_xslt.py --apply` then rebuilt `lords.xslt` from scratch and would have dropped the minor-clan troop retags and the leader clone template, because only the #758 wanderer retag was a constant in the generator. #957 first answered with another constant; #959 removed the cause: `--apply` now only adds missing lords and never rewrites an existing byte, so a hand block in `lords.xslt` is safe and needs no copy in the generator. The rule for any other generator-owned file stands: grep `tools/` for the writers of a file you edit. Source: `docs/reviews/rca-tokens-of-esteem-sides-2026-10-20.md`, wave 2, finding D3.

### A regenerator that honours an override "only when present" restores the vanilla value when you delete it
`tools/complete_lords_xslt.py` once rebuilt `lords.xslt` from vanilla plus the overrides it parsed back out of the current
`lords.xslt`. For `is_female` that did not round-trip, because the male convention is to OMIT the attribute: deleting the
line was indistinguishable from never having overridden it, so the next `--apply` copied vanilla's `is_female="true"` straight
back in. A `GENDER_OVERRIDES` table forced the absence for `lord_4_6` and `lord_WE8_c` among others.

- **Why missed:** "the generator preserves my overrides" is true for every attribute whose corrected value is a value. It fails
  only where the corrected value is *nothing*, and that is the case nobody tests, because the evidence of success and the
  evidence of failure look identical in the source file: an absent attribute.
- **Prevent:** do not regenerate a file whose corrected state can be an absence. Since #959 `--apply` never rewrites an existing
  template, so a deleted line stays deleted and `GENDER_OVERRIDES` is gone; see the next lessons. Any other regenerator that
  must read overrides back needs a forcing table or a test that deletes the line and reads the result.
- **Source:** 2026-08-28, `a00086da`; superseded by #959.

### The Write and Edit tools decode `\uXXXX`; a source file that needs a literal backslash-u escape is built from char codes
A C# regex written as `"[\u2013\u2014]"` through the Write tool landed in the file as the two dash characters themselves, because the tool decodes the escape in its parameter. The Edit tool did the same and refused the fix as "no change". The Bash heredoc has the opposite defect (it eats one backslash round, memory `topics/bash-heredoc-backslashes`), so a Python heredoc carrying the same escape failed to parse. The only reliable shape was a script FILE composing `chr(92) + "u2013"`.
- **Why missed:** the file compiled and the test passed either way (a literal dash inside a regex character class matches the same text), so only the output-style dash scan noticed, and it noticed a `.cs` file the markdown linter does not read.
- **Prevent:** when a source file must contain a literal `\u` escape (or any backslash sequence the tools interpret), write it via a script file that builds the backslash from `chr(92)`, then grep the file for the characters you did NOT want. Run the dash scan over changed `.cs` and `.json` files too, not only markdown.
- **Source:** `docs/reviews/rca-signature-strikes-2026-09-16.md` finding 8.
- **Recurred:** 2026-09-23 (#645) in the same file, when `ShippedSignatureStrikesConfigTests` was
  rewritten wholesale with the Write tool: the escape form was retyped inside the new content and decoded
  again, and the dash scan that session covered changed markdown and JSON only. A wholesale rewrite of a
  file that holds an escape is the trigger: grep the written file for U+2013 and U+2014 right after the
  Write. Source: `docs/reviews/rca-nazgul-scream-2026-09-23.md` finding 7.

### A binder takes clip availability from the files on disk, never from the plan that promised them (2026-09-25)
`bind_hill_troll_action_set.py` read its available clips from the retarget index, and the clip generator, fed the
same index, refused one clip whose vanilla range ran a frame past its master (`aserai_mp_guard_idle_2hperk`). The
set then named a clip that did not exist; an in-game hit on that code would have played nothing. A post-bind check
(every `animation="anim_hill_troll_*"` in the set against the `_anm.tpac` names in the folder) caught it.
- **Why missed:** the index and the clips came out of the same pipeline in the same hour, so "in the index" read as
  "on disk"; one refusal downstream broke that equality.
- **Prevent:** `--clips-dir`: a clip is bound only if its file is there; and after any bind, list the bound names
  against the folder before the parity audit.
- **Source:** `tools/bind_hill_troll_action_set.py` `available_clips`; `docs/features/troll-race.md` "Human clips for
  the hill troll".

### No Windows dump while a debugger holds the game: Visual Studio, or TaleWorlds' own Watchdog (2026-09-26)
Three troll crashes in a row left no Event Log entry and no dump: Visual Studio was attached, so the access
violation stopped in the debugger, and ending the session killed the process before Windows saw it. procdump
`-e -w` then refused with "The process is already being debugged": the launcher starts `Watchdog.exe -p <pid> -dd
...\crashes`, TaleWorlds' crash catcher, which attaches as a debugger itself.
- **Why missed:** the earlier crashes of the day had produced dumps, so their absence read as a different crash
  rather than a changed setup.
- **Prevent:** reproduce a native crash with no debugger attached; if Visual Studio is attached, Detach All at the
  exception, never Stop. Only one debugger can hold the process, so procdump cannot attach while the Watchdog runs;
  a debugger's `$exception` still gives `_ip` and `_target`, enough to match the fault offset.
- **Source:** `docs/features/troll-race.md` "The swing CTD".

### A native hash-map miss names its missing key in a register: read it from the dump, resolve it in game (2026-09-25)
The +0x6590B9 crash was a chained hash lookup whose miss left a null row. The missing key stayed in `r9` in the
exception context of all three dumps (6511, 6511, 6462); a one-off in-game scan of every action's clip index named
it `anim_hill_troll_release_overswing_2h`. After that, reading the table's builder in the disassembly (RTTI named the
owning class, the insert call named the rule) replaced three rounds of guessing the scope from crashes.
- **Why missed:** the crash had been treated as unreadable because the dump holds no heap; the register needed no
  heap.
- **Prevent:** `python tools/native_crash_triage.py --dump <dmp>` now prints the faulting thread's registers; for a
  lookup miss, find which register holds the key in the disassembly, then name it in game. Before widening a data
  rule to dodge a native crash, find the code that fills the table.
- **Source:** `docs/features/troll-race.md` "The swing CTD"; `tools/native_crash_triage.py`.

### Blender Surface Deform with a shape-keyed target moves half the mesh: drive the target's vertices instead (2026-09-26)
`transfer_hand_morphs.py` first played each uruk hand pose through shape keys on the fitted uruk hand that Surface
Deform follows. With one key at 1, even a key identical to its basis, half the troll hand jumped 4.8 m, while the
fitted hand itself evaluated exactly. Writing each pose into the fitted mesh's own vertex positions gives exact
results (rest error 2.8e-6 m).
- **Why missed:** shape keys are the natural way to hold 26 poses, and the fitted mesh's own evaluation was right.
- **Prevent:** drive a Surface Deform target through its vertex coordinates (`foreach_set("co", ...)`), not shape
  keys, and check a no-op pose moves nothing before trusting any other.
- **Source:** `tools/blender/transfer_hand_morphs.py`.

### A git hook that claims to bind every committer runs under the git an IDE ships (rules review, 2026-11-03)
`.githooks/*` opened with `#!/usr/bin/env bash`. The git inside Visual Studio and GitHub Desktop ships `sh` but no `bash`, so `env` found the WSL launcher and every commit failed; `commit-msg` had carried this since it landed. Those gits also have no GNU `timeout`, and System32's `timeout.exe` exits 1 on GNU arguments, which read as a finding.
- **Why missed:** every test ran Git for Windows from a Git Bash shell, while the header said "an IDE included".
- **Prevent:** POSIX `sh` in `.githooks/`; probe `timeout --version`; count only on `sh`, `grep`, `sed`, `tail` and `printf`. `BundledGit` in `tools/tests/test_githooks_pre_commit.py` runs the hooks through each git installed here.
- **Source:** `docs/reviews/rca-rules-review-2026-11-03.md` rows 1, 2.

### shlex ends a word at any `#`, so drop comments yourself (rules review, 2026-11-03)
`shlex` with its default `commenters` read `git commit -m fix#12 -n` as `git commit -m fix`, losing the flag and joining the next line to the same call. It misled every reader of `git_invocations`: the amend and path readers too, not only the new one.
- **Why missed:** no reader test held a `#`; the re-review found it by comparing the old hook with the new one form by form.
- **Prevent:** `_shellwords.strip_comments` first, with `lx.commenters = ""`. A rewrite of a gate gets a form-by-form comparison with what it replaces, because passing its own tests does not prove it did not narrow.
- **Source:** `docs/reviews/rca-rules-review-2026-11-03.md` row 11.

### A commit gate reads the tree the commit records, in every check (rules review, 2026-11-03)
Fixing `--staged` for the checks a review named left the budget, config and version checks on the working tree, and widening the triggers then exposed far more commits to another session's unstaged edit. A staged breach could also pass behind a trimmed working copy.
- **Why missed:** the fix followed the finding, not the property. Stubbed tools in the hook tests could not see it.
- **Prevent:** one reader, `CommitView` in `tools/lint_docs.py`: a new check inherits it. A path commit records its named working copies on top of HEAD, not the index. Test each check in both directions: staged bad with a clean copy, unstaged bad with a clean index.
- **Source:** `docs/reviews/rca-rules-review-2026-11-03.md` rows 4, 6, 12.

### A ratchet's base at a merge is trunk, so simulate the merge before landing (rules review, 2026-11-03)
Per-commit runs of the no-growth ratchet passed on the branch, because their base was the branch's own HEAD. The merge's base is trunk, where two over-cap rules were smaller, so the hook would have refused the branch's merge, and `block-no-verify` refuses the bypass. Also, git writes `MERGE_HEAD` only after `pre-merge-commit`, so a check reading it sees no merge there.
- **Why missed:** the hook tests stubbed the linter, and no run crossed a merge.
- **Prevent:** before landing, run `python tools/lint_docs.py --drift-only --dash-base <trunk>`. Test a merge against the real tool at least once.
- **Source:** `docs/reviews/rca-rules-review-2026-11-03.md` rows 13, 16.

### A table that feeds a decision gets its rows read, not only its tests run (rules review, 2026-11-03)
`analyze_reviews`' lens table had green tests while it counted "no issues" rows as findings, erased one whole RCA's credits, and read 9 real bugs out of a parenthesis on a clean review. Reading a sample of real rows found all three.
- **Why missed:** the tests fed fixtures shaped like the parser, and a noise-stripping parser treats whatever survives as data.
- **Prevent:** prefer an allow list of the names a table may hold, and print how many rows got no credit. Before a number drives a spend decision, read a sample of the rows behind it.
- **Source:** `docs/reviews/rca-rules-review-2026-11-03.md` rows 14, 15, 31.

### A gate is reviewed by feeding it a wrong state: one test for each value it owns, broken alone (#1541, 2026-11-22)

**Why missed:** Four gates of the spider work passed states they were written to reject. The binder's `--check` asked whether a row existed, not which clip it played. The mount asset check exempted an (action, clip) pair wherever the action sat. The stride gate skipped two clips by name, whatever row bound them. The binder counted rows inside XML comments. Each gate had been run on the state the work had just made, it passed, and that was taken as proof. The binder's tests compared its output with the tables that produced it. Five lenses read correct data through these gates and saw true PASS lines; Codex found all four by changing one value in memory and running the real gate.

**Prevent:** A gate, a `--check` or an exemption ships with one test per value it owns, each broken alone: a row that is there with the wrong value, a row inside a comment, an exempt thing moved to the place the exemption does not cover, an excluded thing bound where it must be judged. Write some expectations as literals, never all from the tool's own tables. Where a tool edits text and must stay byte-faithful, verify the RESULT with a parser and compare it with the tables (`bind_spider_clips.planned_problems`). A check that guards a write runs before the write, in the dry run too. This is the second gate RCA in a week ([elephant](../rca-elephant-gait-gate-2026-11-20.md): a gate with missing input); the rule is in `.claude/rules/data-scripts.md` now.

**Source:** [rca-spider-locomotion-2026-11-22.md](../rca-spider-locomotion-2026-11-22.md) F1 to F6; `tools/tests/test_bind_spider_clips.py` (`PlannedProblemTests`, `MainTests`).

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/git-and-commits.md](../../ai-includes/git-and-commits.md)
- [docs/modding/README.md](../../modding/README.md)
- [docs/modding/validation-and-testing.md](../../modding/validation-and-testing.md)
- [docs/reference/release-process.md](../../reference/release-process.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/lessons/data-content-cultures.md](./data-content-cultures.md)
- [docs/reviews/rca-butr-dependency-update-2026-07-16.md](../rca-butr-dependency-update-2026-07-16.md)
- [docs/reviews/rca-quality-gates-2026-10-26.md](../rca-quality-gates-2026-10-26.md)
- [docs/reviews/rca-shader-precompile-repark-2026-09-25.md](../rca-shader-precompile-repark-2026-09-25.md)

<!-- backlinks-end -->
### A tool that widens its own coverage must report the DEGRADED path, not just the success path

When a validator/audit gains a new data-dependent scope (an extra sweep root, a registry built from
an explicit file list, a globbed asset inventory), the run must be LOUD when that scope resolves to
nothing. Three instances shipped in one sitting: a missing `LOTRLOME_Armory` root printed `PASS`, a
shrunken body-property registry tripped the empty-registry guard and skipped its check, and an empty
chariot clip inventory made the `quad_movement` probe vacuous (`bound[r] in inv` is false for every
`r`). All three produced output indistinguishable from a healthy run — in a changeset whose entire
purpose was fixing an earlier silent under-scoping.

- **Why missed:** the existence filter and the success message get written in the same breath and
  nobody asks what the negative branch prints. An empty-input guard designed for one benign cause
  ("no game install", already reported) gets silently reused for a malignant one ("the file list
  broke"). All five deep-review core agents passed it; only the conditional tooling agent — the one
  that ran the tool with a deliberately wrong path instead of reasoning about it — caught them.
- **Prevent:** write the "resolved to nothing" branch in the SAME edit as the filter, and add a test
  asserting the tool says so (`missing_ref_roots`, `suspect_registries`). Set registry floors far
  below real counts so they catch a broken file list, not data drift. Ask of every new check: *if
  its input were empty, would this still report clean?* If yes, it is not a check yet.
- **Source:** `docs/reviews/rca-validator-silent-scope-2026-08-03.md`

### Read the enclosing method before naming a specific throw site

`CampaignTime.ToString()` was documented in 5 places (2 code comments, a test comment, an
investigation doc, a CHANGELOG entry) as throwing `DivideByZeroException` in `GetDayOfSeason`
(`/ TimeTicksPerDay`). It evaluates `GetYear` (`/ TimeTicksPerYear`) FIRST, and that is what throws.
The attribution came from grepping the class for a division and taking the first hit.

- **Why missed:** a grep hit *consistent* with the symptom reads as confirmation of it. Same
  exception type, same root cause, same fix — so nothing downstream ever contradicted the wrong
  detail. Caught only by decompiling installed v1.4.7 and reading the method body.
- **Prevent:** when naming a line/getter as the failure site, read the enclosing method's evaluation
  order. "A division exists in this class" is not "this division is the one that ran."
- **Source:** same RCA; `.claude/rules/evidence-over-claims.md` §C

### A majority-non-C# changeset needs the tooling agent, not just the core 5

The 5 core `/deep-review` agents are C#-centric. On a changeset that is mostly Python tooling they
will pass it while having reviewed the minority of the diff — here they returned clean or
quality-only findings while the conditional tooling agent found all five real defects.

- **Prevent:** treat the Step 2c tooling-agent trigger as mandatory whenever `tools/**/*.py|ps1` is
  more than a trivial slice of the changeset — **including read-only tools**, which the trigger's
  current wording ("scripts that WRITE files") does not cover. All three silent-scope findings above
  were in read-only tools.
- **Source:** same RCA

### A review finding's stated CAUSE can be wrong even when the finding itself is right

The 2026-08-03 field report's armory finding was correct to the element: 168 `<action>` elements in
`LOTRLOME_Armory/ModuleData/action_sets.xml` were parented by `<action_sets>` rather than by an
`<action_set>`, and they really did kill every dedicated server on boot. The attribution was not.
`tools/generate_race_civilian_action_sets.py` is the obvious suspect — it is the tool that writes
race action sets into that file — but the broken sets sit OUTSIDE its
`TAOM-CIVILIAN-COVERAGE:START/END` marker block and were hand-authored. Editing the generator would
have changed correct code, left the data untouched, and degraded every future run.
- **Why missed:** a plausible mechanism reads as an explanation. "This generator writes elements of
  this shape into this file, and elements of this shape are broken" is a syllogism with a missing
  premise (that these particular elements came from it), and the missing premise is the cheap thing
  to check — marker boundaries are right there in the file. This is a third shape distinct from the
  two review-attribution entries above: "when two review agents disagree, the narrower + more
  confident one is usually the wrong one" is agent-vs-agent premise scope, and "read the enclosing
  method before naming a specific throw site" is a mis-attributed line inside a correctly-identified
  method. Here the symptom is real and the accused COMPONENT is innocent.
- **Prevent:** verify the cause independently of the symptom before editing the accused component.
  For generated data specifically, check the generator's own marker/ownership boundaries before
  assuming it produced the region you are looking at — a generator is exactly the kind of component
  where a wrong fix is silent and compounds on every future run.
- **Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit c9455ec8

### A deployment TARGET that never existed: the engine logs one line and runs degraded

Neither `Main/TAOM.csproj` nor `Dependencies/TAOM.Dependencies.csproj` ever produced a
`Win64_Shipping_Server` folder. A Bannerlord dedicated server therefore logged
`Cannot find: ...\TAOM\bin\Win64_Shipping_Server\TAOM.dll` and carried on — running a **vanilla
simulation over TAOM's map**: no race capture, no War of the Ring, no campaign systems at all. This
is a different failure from the two shipped-artifact entries above ("If a shipped artifact's identity
never changes…", "Build both, ship both…"), which are both about a mismatched pair of artifacts that
do exist; here the destination is absent and the engine runs past it.
- **Why missed:** the missing folder is invisible from every surface a developer looks at. The build
  succeeds, the client install is complete and correct, and the only evidence is one line in a log
  produced by a machine nobody on the project runs.
- **Prevent:** enumerate the engine BUILDS your artifact must be present for, not just the
  configurations you build. `MirrorWin64ShippingClientToServer` (both csprojs, `AfterTargets="PostBuildCopyToModules"`,
  same `$(ModuleId) != ''` condition family as the `-p:ModuleId=` entry above) mirrors the **assembled**
  client folder, `$(GameFolder)\Modules\$(ModuleId)\bin\Win64_Shipping_Client\*.*`, because the vendored
  natives and NuGet companions only exist there after `PostBuildCopyToModules`. Since B3, TAOM's
  mirror excludes `TAOM.Client.*` and deletes stale copies from its server bin (`Main/TAOM.csproj:221` is the `Exclude`, `:225` the `Delete`).
  It is modelled on the pre-existing `MirrorWin64ShippingClientToEditor` target; the same absent-target
  question applies to any future build folder. A real deploying build mirrored 10 files for TAOM
  (incl. `TAOM.dll`, `DryIoc.dll`, `MinHook.x64.dll`, `TAOM.NativeSkinFixes.dll`) and 42 for
  TAOM.Dependencies (incl. `TAOM.Dependencies.dll`, `Bannerlord.UIExtenderEx.dll`, `0Harmony.dll`,
  `MCMv5.dll`).
- **Owed, and a second hazard:** a dedicated-server boot verifying both this deploy and the
  `action_sets.xml` fix has not happened. Separately, the two opt-out flag files the field reporters'
  recipe required are now obsolete — `PatchShieldPolicy.ShouldInstall` already skips install under
  co-op presence and `SaveShieldPolicy.ShouldSwallow` already rethrows save-load faults under co-op.
  A documented workaround that outlives its cause is a maintenance hazard: it keeps being applied,
  and the next reader cannot tell whether it is load-bearing.
- **Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit 5f373df9

### A registry built from the wrong merge order prints PASS while the game crashes

The new `LANDLESS_CULTURE` check is worth exactly what `build_settled_cultures` is worth. That builder
walks the settlement-contributing modules in load order (`Native`, `SandBoxCore`, `SandBox`,
`CustomBattle`, `TAOM_Map`) and must honour TAOM_Map's unconditional strip-XSLT, which deletes all 494
vanilla `<Settlement>` elements before contributing its own 988. Skip the strip and those 494 count:
every culture reads as landed, the check reports clean, and the game still CTDs on the landless one.
This is the inverse of the silent-scope entry above — that one catches a scope resolving to NOTHING,
which at least has a tell; a scope that resolves to TOO MUCH produces the output shape everyone is
hoping for and has no tell at all.
- **Why missed:** a merged-data registry is assembled once at the top of the run and then trusted by
  every check downstream. Nothing re-derives it, nothing compares it against what the engine actually
  loads, and an over-broad registry never trips an empty-input guard.
- **Prevent:** state the merge SEMANTICS in the builder (append / replace / strip-then-append) rather
  than assuming the additive case, and assert the result against counts measured independently — 988
  settlements, 28 distinct cultures after the Khand retag. Then run the new check against a KNOWN-BAD
  state before wiring it in: 18 `LANDLESS_CULTURE` errors before the retag, `PASS: no validation
  issues found.` after. A check nobody has seen go red is not a check yet.
- **Source:** #374 (`tools/taom_schema.py` `build_settled_cultures` / `_landless_cultures`)

### A permanently-red gate is a broken gate — put known exceptions in an allowlist with stated reasons

`_landless_cultures` fires on any culture used by an `occupation="Lord"` NPCCharacter, a `<Faction>` or
a `<Kingdom>` that owns no settlement — and TAOM ships ten such cultures on purpose or by inheritance.
Left unlisted, an ERROR-severity check in a pre-commit path would be red forever on TAOM's own data,
which teaches people to route around it. `_LANDLESS_BY_DESIGN` names each with its reason in-code: the
six bandit cultures are unreachable because `GetBestAvailableCommander` filters on `Occupation.Lord`
and bandit heroes are `Occupation.Bandit`; `neutral_culture` carries no lords; `darshi` / `nord` /
`vakken` are vanilla minor factions TAOM inherits and never re-cultured, all three still holding a
valid `initial_home_settlement`.
- **Why missed:** the cheap alternative to an allowlist is narrowing the predicate until it only fires
  on the case you already found — which passes, looks clean, and is silent on the next instance. An
  allowlist keeps the check wide and makes every exception an auditable claim someone can later
  disprove: the `darshi` / `nord` / `vakken` entries are exactly that, and they carry no TAOM content
  at all, a follow-up nobody would ever see if the predicate had been narrowed instead.
- **Prevent:** when a new check fires on shipped data, decide per case — fix the data or allowlist it
  with a written reason. Never narrow the predicate to dodge them. Keep the allowlist in the tool
  where the check can be read against it, not in a doc. Keep the check's SCOPE honest too: this one
  covers TAOM's own ModuleData, matching the validator's documented contract, so a vanilla-inherited
  faction is the engine guard's problem (`Patch65_LandlessCultureSpawnGuard`), not a TAOM data defect.
- **Source:** #374 (`tools/taom_schema.py` `_LANDLESS_BY_DESIGN`)

### A binary-format parser's negative tests must cover TRUNCATION — and struct.error is not a ValueError

**Why missed:** `native_crash_triage.py --dump` (#387) caught `ValueError` around the minidump
parse, but every truncated-file `struct.unpack` raises `struct.error`, which subclasses `Exception`
directly — so a torn dump (the exact artifact class the tool exists to meet: crash bundles) produced
a raw traceback. The negative tests covered bad-signature and missing-file, never truncation; the
stream header's `szentry` was also trusted blindly. Five graceful-degradation paths existed in code
with zero tests.

**Prevent:** For any binary-format parser: (1) enumerate the parsing library's REAL exception types
(`struct.error`, `OSError`) at every catch site instead of assuming taxonomy; (2) write one
truncation test per stream/section boundary (header, directory, per-entry short read) asserting a
message, not a traceback; (3) validate size/count fields from the file before trusting them in
reads; (4) one test per graceful-degradation path — "degrades correctly by inspection" is how a
refactor silently turns degrade into crash.

**Source:** deep-review 2026-08-05 (tooling agent), `docs/reviews/rca-memsample-telemetry-2026-08-05.md` finding #2.

---

### The module deploy NEVER deletes — a file removed from the repo lives on in the game install forever

**Why missed:** `Bannerlord.BuildResources.targets:33` mirrors `$(ProjectDir)/_Module` into
`Modules/$(ModuleName)` with `Clean="false"`. Deleting a prefab/brush/XML from the repo therefore
does nothing to the installed copy — it just stops being refreshed. Compounding it: the standard
agent-briefing build (`dotnet build … -p:DisableModuleCopy=true`) skips the deploy entirely, so a
whole session's GUI edits can be green in tests, committed, and still not present in the running
game. On 2026-08-05 the career arc deleted `AbilityHUD.xml` from the repo and edited
`CareerScreen.xml`; the install kept a *foreign* `CareerScreen.xml` (a contributor's rewrite,
byte-identical to their package) plus their blanked `AbilityHUD.xml` and a clone of vanilla's
`Mission/AgentStatus.xml` referencing a widget class no installed DLL defines — a broken-HUD
hybrid that no test could see.

**Prevent:** after any session that ADDS, EDITS or DELETES files under `Main/_Module/`, run a plain
`./build.ps1` (no `DisableModuleCopy`) and then verify the install directly — `ls -la` the changed
paths and grep one new binding/brush name in the DEPLOYED file, not the repo file. For deletions,
remove the installed copy by hand; the build cannot. Same family as the sprite-atlas lesson in
`lessons/localization-ui.md` ("delete the old PNGs from the GAME INSTALL, not just the repo") —
the install is not a mirror of the repo, it is an accumulation of every build ever run.

**Corollary for evaluated third-party packages:** a reference module laid out as `source/_Module/`
mirrors OUR module structure, so its files can be hand-copied into `Modules/TAOM/` during
evaluation and then look like ours. Before trusting anything about in-game behaviour, diff the
installed file's byte size against the repo's — identical-to-the-package is the tell.

**Source:** career UX arc post-commit install audit 2026-08-06; RCA `docs/reviews/rca-career-ux-arc-2026-08-05.md`.

### The career language XMLs use `\r\r\n` — text-mode Python I/O silently doubles every line

**Trap:** `Main/_Module/ModuleData/Languages/*/std_taom_career_strings_*.xml` are committed with
`\r\r\n` line endings (verify: `git show HEAD:<file> | head -c 80`). Python's universal-newline text
mode reads `\r\r\n` as TWO line breaks and `write_text` emits them back as `\r\n\r\n`. The content
stays correct and the file still parses, so nothing fails — but a 164-string edit lands as a
**6,180-line whole-file diff** with a blank line inserted between every original line, ×12 files.
Caught on 2026-08-06 only by noticing `git diff --stat` was asymmetric (51,407 insertions vs 26,687
deletions); a symmetric diff would have hidden it.

**Prevent:** `tools/README.md` already mandates the binary round-trip for ModuleData XML —
`read_bytes()` / `decode` / regex / `encode` / `write_bytes()`. This file family is the reason the
rule is not merely cosmetic: for ordinary CRLF files text-mode happens to round-trip, so a script
can violate the convention for years and look fine, then destroy these twelve. Never
`read_text`/`write_text` a ModuleData XML, even when the edit is "just one attribute".

**Diagnostic that generalises:** after any bulk data edit, check `git diff --stat` for
insertion/deletion asymmetry before reading the diff itself. Equal counts mean you changed lines;
unequal means you changed the file's *shape*, which is almost never intended.

**Second trap in the same change (different mechanism):** `tools/translate_with_claude.py` looks its
translation cache up by `string_id` alone (`elif e.string_id in cache`) and never checks that the
English source still matches. So editing an English string in `taom_career_strings.xml` does NOT
invalidate its cached translation — the next `/localize` run serves the OLD translation straight
back into all 12 language files and silently reverts the edit. Any tool that rewrites English source
text must also re-point `tools/translation_cache/<lang>.json`, or the change has a delayed fuse.
`tools/retune_career_health.py` does this in its third pass.

**Source:** #388 career health retune, 2026-08-06.

### A value-remapping tool is only idempotent if its old and new value sets are disjoint

**Trap:** the natural way to make a retune script re-runnable is to key the swap on the OLD value —
`if current not in MAPPING: skip  # already retuned`. That is correct only while the mapping's keys
and values do not overlap. The moment they do, an already-converted pip sits on a value that is
still a mapping KEY, the skip branch becomes unreachable for it, and a second `--apply` shifts it
again.

Caught by the tooling agent in deep review 2026-08-06 as CRITICAL. `tools/retune_career_health.py`
started with one profile (`health`, 25-100 → 5-10, disjoint, guard sound). A second profile was
added (`troopdamage`, 0.03-0.20 → 0.02-0.08) whose keys and values overlap on
{0.03, 0.05, 0.06, 0.08}. A re-run would have silently double-shifted **71 of 105** pips across four
data surfaces — magnitude, English description, source string, 12 language files and 12 translation
caches. The tool's own docstring, `tools/README.md`, the CHANGELOG and the feature doc all asserted
"re-running is a no-op"; all four were wrong, and the dry-run's own "71 pips found" was the tell.

**Why missed:** the guard was written and verified against the profile it was born with, then a
second profile was added without re-checking that the guard's *precondition* still held. The
precondition was never written down, so there was nothing to re-check against.

**Prevent:**
- Decide idempotency at FILE level, not per item: if every item already sits on a target value and
  none sits on a key that is not also a target, the transform has run. That is decidable even when
  per-item detection is not (`already_applied()` in that tool).
- Assert or warn on the precondition explicitly (`overlapping_values()`), so a future profile with
  an overlapping mapping announces itself instead of silently disarming the guard.
- Unit-test idempotency **per profile**, driven off the config table rather than a hand-written
  list, so adding a profile cannot skip the test (`tools/tests/test_retune_career_health.py`).
- Treat "re-running is a no-op" as a claim requiring proof — run the dry-run twice and read the
  count. It reported 71 in plain text the whole time.

**Generalises to:** any migration, renamer, or unit-converter with an old→new table — ID
remappings, tier shifts, percentage rescales. Ask first: *can old and new values collide?*

**Source:** deep review of the career effect layer audit, 2026-08-06;
`docs/reviews/rca-career-effect-layer-audit-2026-08-06.md` finding #3.

### A feature is not verified until a real container has resolved it

Unit tests that `new` a service directly, and wiring tests that assert on `IoC.cs`/`SubModule.cs`
**source text**, both pass happily while DryIoc cannot construct the type at all. DryIoc validates
constructor selection at `Register` time, not first resolve — so two public constructors on a
registered class throw `UnableToSelectSinglePublicConstructorFromMultiple` inside `IoC.Configure()`,
called from `SubModule.OnSubModuleLoad()`: a hard crash to desktop **before the main menu**, with a
green test suite and a clean build.

**Why missed:** all six `/deep-review` dimensions reason about code that is already running —
standards checks that a registration *exists*, completeness checks that a test file exists per
class, API-compatibility scopes to TaleWorlds signatures, and performance/data-flow/lifecycle all
presuppose a live campaign. No dimension owned the question *"does this feature survive startup?"*.
The repo's existing `*WiringTests` pattern reinforced the blind spot by asserting on source text,
which structurally cannot see a constructor-selection failure.

**Prevent:** every IoC-registered feature gets one test that builds a real `Container`, calls the
feature's `Register…Feature(container)`, and resolves each registration — plus an invariant that
every registered implementation exposes exactly one public constructor (make extra overloads
`internal`; `InternalsVisibleTo` keeps them reachable from tests). Add the container round-trip to
the review checklist for any changeset touching `Main/IoC.cs`.

**Generalises to:** any DI-registered type, and any framework that validates at registration rather
than at resolve.

**Source:** `docs/reviews/rca-economy-diagnostics-2026-08-06.md` finding #1 — found by the user
launching the game mid-review, not by the review.

### Enumerate a patch target's call sites before writing a durable log in it

**Symptom:** the Patch69 roster postfix wrote a durable, synchronously-flushed INFO line claiming to
run "once per tournament". `FightTournamentGame.GetParticipantCharacters` had four known call sites (six in fact, counted 2026-10-05: the off-screen `TournamentManager.ResolveTournament` and `HeroKnownInformationCampaignBehavior` were missed); two
(`GetMenuText`, `GetTournamentPrize`) run from the arena join menu's `on_init`, so every menu open hit
the disk.

**Why missed:** the call frequency was checked only against "is this per-frame?" — it is not — and that
answer was treated as sufficient. Not-per-frame is not once-per-event.

**Prevent:** enumerate the target's callers before costing any logging in a postfix. Reserve durable
levels (INFO+, which `FileLogger` flushes synchronously so a native CTD preserves the tail; since PR #1170, 2026-11-13, that holds for WARNING, ERROR and INFO lines with a durable tag only) for events
that genuinely happen once; put the common case on DEBUG.

**Source:** `docs/reviews/rca-patch69-tournament-guard-2026-08-07.md` finding 1 (#407).

### Read-binary/write-binary applies to any tracked file, not just ModuleData XML

**Symptom:** a one-row edit to `tools/README.md` produced a 297-line whole-file diff. The file is
committed CRLF; the edit was written with `newline='
'`.

**Why missed:** `.claude/rules/moduledata-validation.md` scopes its XML I/O convention to *ModuleData
XML*. This was a `.md`, so the convention was not applied — the identical failure mode, one file type
outside the rule's stated scope.

**Prevent:** the discipline is about any tracked file whose line endings or BOM you did not author.
Read bytes, replace bytes, write bytes. Check with `git diff --numstat` vs
`git diff --ignore-all-space --numstat` — a large gap between them is line-ending churn.

**Source:** `docs/reviews/rca-patch69-tournament-guard-2026-08-07.md` finding 5 (#407).

### A check that is 100% false positives is a deleted check — repair the checker, not the docs

**Symptom:** `lint_docs.py`'s stale-version check reported 29 findings and every one was a legitimate
historical reference ("Ported for TAOM v1.3.15", "v1.3.15 reference RVA, informational only"). One
was the rule text in `agent-operating-manual.md` that *defines* staleness; another was `adrs/010`,
the ADR that recorded this very problem, reporting itself.

**Why missed:** the check's model was "a version string older than the pin is rot", which is not what
rot is. The tempting repair — edit the 29 docs — would have falsified accurate history to satisfy a
wrong check. The 2026-08-05 exemption sweep had already tried the other tempting repair and failed:
its exemptions were whole-FILE switches (directory, filename, path part), and the remaining sites
lived in docs that must stay linted (`native-skin-fixes.md` alone held 10).

**Prevent:** when a check is mostly false positives, fix its *definition* at the granularity the
distinction actually lives at. Here that was per-LINE — "is this naming the current target, or
recording history?" — so the model became "a version string **presented as the current target** is
rot". Measured: the line-granular flip cleared 26 of 29; the wording-marker approach proposed in the
issue cleared 16. Measure competing repairs before picking one.

**Source:** #397 → #399 (`fa7ba39b`), external contribution reviewed 2026-08-07.

### A checker reporting zero is indistinguishable from a checker that is dead

**Symptom:** #399 took the doc linter from 43 findings to 0. A silent check and a broken check produce
byte-identical output.

**Why missed:** nothing in the repo distinguished the two states. The 29 false positives had already
survived months precisely because a noisy check trains readers to skip it — the failure mode is
symmetric, and a quiet one invites nobody to look at all.

**Prevent:** any change that narrows a check ships with a fixture proving it still fires — here
`test_naming_an_old_version_as_the_current_target_is_still_reported`. Treat that test as
load-bearing: a later exemption pass that deletes it converts the check into decoration with no
visible signal. Write the narrowing's blind spots down where the *reader of a clean run* will see
them (skill body, tool README), not only in the PR description, which stops being visible on merge.

**Source:** #397 → #399, review by @Sternab; gaps carried forward as #405.

### Exempt a link check by target, not by linking file — and watch for author-clean/contributor-dirty checks

**Symptom:** 14 dead links, all pointing into `docs/reviews/raw/`, which is gitignored (`.gitignore:157`
— the transcripts are 2-4 MB each). They resolve on the machine that ran the review and are dead on
every fresh clone, so the check read clean for its author and dirty for everyone else.

**Why missed:** the existing exemptions were all keyed on the *linking* file, and `rca-*` /
`REVIEW-LOG` were already exempt from the stale-version check, which made "exempt them here too" look
consistent. It would have switched off dead-link coverage for `REVIEW-LOG.md`'s several hundred other
links.

**Prevent:** two rules. Exempt on the property that actually causes the exemption — here the target's
location, not the linker's name. And whenever a check's input includes untracked or gitignored paths,
assume its output differs per machine; verify against a fresh clone (or simulate the absent dir)
before trusting a clean local run.

**Source:** #397 → #399 (`fa7ba39b`).

### `tools/README.md`'s whole-file diff is `core.autocrlf` vs a CRLF blob, not the write mode

**Symptom:** a byte-preserving 11-line insert into `tools/README.md` still produced
`git diff --numstat` = 307/296, i.e. the whole file, while `--ignore-all-space --numstat` = 12/1.

**Why missed:** the sibling lesson above attributes this file's churn to writing with `newline='\n'`.
That is one cause, but fixing it does not clear this one. `core.autocrlf=true`, there is no
`.gitattributes`, and the HEAD **blob** for `tools/README.md` contains CRLF (296 of them) — so git
cleans the working copy CRLF→LF for the comparison and every line reads as changed no matter how the
edit was written. `docs/ai-includes/agent-operating-manual.md` is also CRLF on disk and diffs 1/1,
because its blob is LF; the disk encoding is not the discriminator.

**Prevent:** diagnose with `git cat-file -p HEAD:<path>` and count `\r\n` in the **blob** before
blaming the editor. A CRLF blob under `autocrlf=true` normalizes on the next commit regardless, so
the churn is a repo-state decision (normalize the file, or add a `.gitattributes`), not something an
individual edit can avoid. Raise it; don't silently normalize a file as a side effect of an unrelated
change.

**Source:** verified 2026-08-07 while adding the `lint_docs.py` row (#399 doc pass); corrects the
scope of the `newline=` lesson above.

### A hardcoded path with no flag is not a degraded tool, it is an unrunnable one

**Symptom:** five `tools/` diagnostics — `audit_battle_scenes`, `audit_mount_parity`,
`audit_scene_names`, `validate_all_troop_refs`, `validate_gondor_refs` — resolved the game from a
literal `E:\Steam\steamapps\common\Mount & Blade II Bannerlord` and accepted no path argument. On
the author's machine they were fine; on any other install they exited on the first missing path. An
outside contributor could not run them at all, and nobody noticed for as long as they had existed.

**Why missed:** `BANNERLORD_GAME_DIR` was already a documented prerequisite in `README.md`, already
set by `setup-dev-env.ps1`, and already read by `verify_mount_assets.py`. The convention existed and
was simply not applied here — the kind of gap that is invisible from inside the environment where the
default happens to be correct. Every local run passed.

**Prevent:** two things. A tool that resolves an external path takes an override — env var, flag, or
both — and the literal is only ever the fallback. And the test that proves such a fix is **pointing it
at a nonexistent root**, not running it where the default already works: on the author's machine a
decorative change and a real one produce identical output. Verify in both directions — identical
output with the variable set and unset, changed behaviour when it points somewhere absent.

**Source:** #400 → #401 (`fe145207`). The remaining tail is #404: thirteen top-level tools still carry
the literal with no override, nine of which write rather than read, and the knob has drifted into four
variable names (`BANNERLORD_GAME_DIR`, `BANNERLORD_GAME_MODULES`, `TAOM_ARMORY_BASE`, `TAOM_MAP_FILE`).

### `grep -c` exits non-zero on zero matches, so `&& next-step` silently skips (2026-08-07)

`dotnet build … | grep -cE "error CS" && python - <<'PY' …` — the changelog step never ran, because a
CLEAN build makes `grep -c` print `0` and exit **1**, short-circuiting the `&&`. The commit went
through without its entry, and the failure was reported to the user as success because "0" looked
like the expected output.

Same shape twice in one session: later, `grep -oE "error CS…"` printing nothing was read as "build
succeeded" when the build had actually failed with `MSB4018` (a locked file), which that pattern
does not match.

**The rule:** verify a command's success from its **exit code**, never from a grep's silence. Grep
output is evidence of what matched, not evidence of what happened. `echo "exit=$?"` immediately
after the command, and pattern-match the output only to summarise it.

### Never `pull --rebase` while another session's work is uncommitted — and verify the autostash popped (2026-08-08)

`git pull --rebase --autostash` with 49 dirty files belonging to a concurrent session: the rebase hit
a CHANGELOG conflict on the first of eleven commits, and when it completed the autostash was **still
in the stash list, unapplied**. The working tree had none of that session's work in it. This is the
same failure that lost a session's work the previous morning, arriving through the flag that is
supposed to prevent it.

**The protocol that made it safe:**

1. `md5sum` every dirty file to a snapshot file BEFORE starting.
2. Rebase.
3. `git stash list` — an autostash entry surviving the rebase means it did NOT pop.
4. `git stash apply` (never `pop`) so the stash remains a net.
5. Compare every file against the snapshot, and diff the tree against the stash blob to confirm the
   restore is exact.
6. Build + full test run before pushing.
7. Leave the stash. It is redundant once verified, but it is the other session's net, not yours.

Also learned: hash mismatches against the snapshot are NOT automatically data loss — a concurrent
session writing between the snapshot and the autostash produces exactly that signature, and the
stash then holds their NEWER content. Distinguish the two by diffing the tree against the stash
blob (`git diff stash@{0} -- <path>`), not by trusting the hash comparison alone.

### "Untracked in this repo" is not "unfixed" — read the installed module before holding an issue open (2026-08-08)

Eleven issues were parked as `blocked-external` on the first triage pass because their fix lives in
`LOTRLOME_Armory` or `TAOM_Map`, neither of which this repo tracks. Re-checked against the installed
modules on a second pass, **seven were already applied** and closed: #352, #364, #300, #390, #338,
#342, #358. *Can this repo ship it* and *does the fix exist* are different questions, and only the
second one decides whether an issue is still an issue. The four that survived the recheck did so for
reasons unrelated to tracking — #398 and #385 wait on asset re-exports that have not happened, #62's
fix is inside a third-party mod, and #359 shipped and then regressed.

- **Why missed:** a triage driven off the repo's own diff and history never sees the external edit,
  so "no commit touches this" reads as "nobody fixed it". The label then makes the mistake durable —
  `blocked-external` describes where a file lives, not what state it is in.
- **Prevent:** an issue whose fix lands outside the repo is verified by reading the installed module,
  the same way any other issue is verified by reading the code. **The corollary is the more important
  half:** an external fix has no version control, so a module reinstall silently reverts it with no
  diff and no crash. The durable part of such a fix is the in-repo check that would catch the
  regression — `tools/validate_mesh_refs.py` for #390, `validate_moduledata.py`'s
  `MISSING_HARNESS_FAMILY_TYPE` for a harness like #364's — not the data edit. Close the issue on the
  data, but do not close it *without* the check.
- **Source:** `docs/audits/issue-triage-2026-08-08.md` (`62abaeb6`)

### When a quick re-check contradicts a well-evidenced verdict, suspect the re-check (2026-08-08)

Two shallow greps were run to spot-check careful agent verdicts during the issue triage. **Both were
wrong; the verdict was right both times.** One counted `<action ` inside `as_dwarf_warrior` and
reported 134 where `<action[\s>]` finds **4,842**. The other guessed `ui_taom/` for a sprite root that
is actually `ui_taom_career_system/CareerSystem/Abilities/` and reported **0** PNGs where 49 exist —
the guessed directory does not exist at all. Either one, believed, would have put a false number in a
public issue comment.

- **Why missed:** a cheap check that contradicts an expensive one feels like the cheap check caught
  something, because finding a hole is the outcome you are looking for. Neither failure looks like a
  failure: a wrong-path `find` and an under-matching regex both return cleanly, and `0` and `134` are
  perfectly plausible answers.
- **Prevent:** hold the re-check to the standard of the finding it contradicts *before* believing it.
  `ls -d` the directory before writing "0 files" — a path that does not exist and a path that is empty
  produce the same count. Point the pattern at one known-present instance and confirm it matches.
  Then compare.
- **Source:** #300, `docs/audits/issue-triage-2026-08-08.md` (`62abaeb6`)

### Both CHANGELOG files are newest-first — order the entries, never take the first grep hit (2026-08-08)

`CHANGELOG.md` and `docs/changelog-archive/CHANGELOG-2026-H1.md` are both strictly descending by date
(the live file opens on 2026-08-08 and ends on 2026-07-01; the archive opens on 2026-06-30 and ends
on 2026-01-24), and the `###` entries inside a single day run newest-first too. So
`grep -n … | head -1` returns the **most recent** mention, not the original one — the inverse of what
a log that appends at the bottom trains you to expect.

- **Why missed:** "first hit" and "first in time" are the same thing in an append-at-the-bottom file,
  and most tooling output is one. The changelogs prepend, so the line number silently inverts the
  chronology while still looking like an ordering.
- **Prevent:** anything reasoning about supersession — *was this reverted? which entry is current?* —
  collects every hit and sorts by the enclosing `## <date>` heading rather than reading one match.
  To find the ORIGINAL mention, take the **last** hit in the live file, then check the archive.
- **Source:** `docs/audits/issue-triage-2026-08-08.md` (`62abaeb6`)

### A tool that measures a subset of a global limit will report OK at 99% of it (2026-08-08)

`tools/check_prefab_budget.py` guards the editor's native prefab queue (`CAP = 131_072`,
`WARN = 120_000`). Its docstring states the constraint correctly — "every `<game_entity>` across all
loaded Prefabs folders" — and its `DEFAULT_DIR` then measures exactly one of them,
`TAOM_Map/Prefabs`. That folder holds **93,407** entities across 138 files, so the tool prints
`TOTAL: 93407 … OK` and exits 0. Counted the way the engine counts, across every installed module's
`Prefabs/`, the real figure is **130,151 of 131,072 — 99%, with 921 entities of headroom.** Dropping
the modules that need not load together (`NavalDLC` plus three third-party map/beast modules) still
leaves 120,178, already past the tool's own warn line.

- **Why missed:** the default scope encodes the folder we own rather than the resource the cap covers,
  and every run since has been green. A green gate over the wrong denominator is indistinguishable
  from a green gate.
- **Prevent:** when a check guards a shared or global resource, the *default* measurement is the whole
  resource and the part you own is a filter on the report, never the denominator. Write the constraint
  out as a sentence and confirm the measured set is that set — this tool's own docstring already said
  it and the code still did not.
- **Source:** #359, `docs/audits/issue-triage-2026-08-08.md` (`62abaeb6`)

### A measurement tool must be able to detect that it is measuring the wrong thing

Every measurement pipeline needs at least one independent quantity it can cross-check itself
against, and it must **stop** rather than report when the check fails.

**Why missed:** AutoResolveDiagnostics (2026-08-08) shipped four defects into review that each
produced plausible output rather than an error — a 0.0% loss rate for every class (the analyzer read
a key the producer never wrote), zero records parsed (wrong log path and format), a composition
table built from winners only, and a morale column reading the wrong engine property. For a tool
whose output is pasted into a balance config, a silent wrong answer is worse than no tool: it
launders a guess into a number.

The safeguard had even been *written about*. `menStart` was logged specifically so the analyzer
could cross-check its roster reconstruction, and three separate places — a DTO comment, the feature
doc and the CHANGELOG — described that check. It was never implemented. That is why the
survivorship bias survived: the comment read as evidence the check existed.

**Prevent:** (1) validate the producer/consumer field contract in both directions, on every record,
and hard-stop on drift — a warning that is followed by the reports anyway is not a gate. (2) Log one
authoritative quantity that is derived independently of the rest, and assert against it. (3) Never
write the justification for a safeguard in the same pass as the field it justifies; write the
safeguard first.

**Source:** `docs/reviews/rca-autoresolve-diagnostics-2026-08-08.md`.

### A validation constant nobody references is worse than no validation

`tools/analyze_battle_logs.py` declared `SUPPORTED_VERSIONS`, `EXPECTED_PARTY` and `OPTIONAL_PARTY`,
and the C# `BattleLogRecord` doc comment told readers the analyzer "refuses to analyse a version it
does not understand rather than producing quiet nonsense." A `grep -c` for each name returned **1** —
its own definition. The gate had never existed, and the documentation asserting it made anyone
reading the code *less* likely to check.

The tell that this is a category, not an incident: a session editing that file changed
`SUPPORTED_VERSIONS = {5}` to `{5, 6}` believing it was loosening an active constraint. A constant
that looks like configuration is assumed to be wired.

**How to apply:** when a constant encodes a rule, the same commit adds the assertion that consumes
it — and one test that feeds a violating input and expects rejection. When reviewing a validation
block, `grep -c` each constant it names before believing the block does anything; a count of 1 means
the rule is decoration. Prefer validating the union across all records to sampling `records[0]`:
drift does not have to appear in the first row, and a field only a defender or only a siege carries
will sail past a single-sample check.

**Source:** review wave on #430, 2026-08-08.

### A decompile stack that skips module-bin assemblies makes an engine diff silently partial, and the loss is one-way (2026-08-10)

The v1.4.7 → v1.4.8 assembly diff read as complete — 8 of 56 changed, each one accounted for — and
it covered `<GameBin>\Win64_Shipping_{Client,wEditor}` alone, because that is the only place
`tools/decompile_bannerlord.ps1` walked. `tools/decompile_to_folder.ps1` could not fill the gap
either: it takes a single mandatory `-Source` bin folder, and its `Modules` category pattern is
anchored to `^(SandBox|SandBoxCore|StoryMode)\.dll$` — the primary DLL per module. So the 34 vanilla
assemblies that ship inside a module's own `bin\Win64_Shipping_Client` (`SandBox.View`,
`SandBox.ViewModelCollection`, `SandBox.GauntletUI`, `TaleWorlds.MountAndBlade.View`,
`TaleWorlds.MountAndBlade.GauntletUI`, `TaleWorlds.MountAndBlade.Platform.PC`, the
StoryMode/Multiplayer/NavalDLC satellites, `CustomBattle`, `BirthAndDeath`, `FastMode`, `DOTS`) were
in no decompile artifact at all — and TAOM patches into several of them (`AgentVisuals`,
`CharacterTableau`, `MobilePartyVisual`, `SPInventoryVM`, the tournament controllers). Steam
overwrites the install in place, so **the loss is one-way**: an assembly absent from the stack when
an update lands has no recoverable baseline afterwards. The v1.4.7 bytes for those 34 are gone.

- **Why missed:** the diff's denominator was the folder the tool already walked, not the set of
  assemblies the game loads, and every prior bump produced a clean-looking result off the same
  denominator. Nothing in the pipeline compares its own coverage against the install's DLL
  inventory, so "56 assemblies diffed" reads identically whether that is all of them or two thirds.
  Same shape as the prefab-budget lesson above — a green result over the wrong denominator is
  indistinguishable from a green result.
- **Prevent:** before trusting an engine diff, enumerate every `bin\Win64_Shipping_Client` the game
  loads from — the base bin **and** `Modules\*\bin\` — and confirm each DLL landed in an artifact.
  The baseline has to be captured BEFORE the update, because it cannot be reconstructed after.
  `decompile_bannerlord.ps1` now carries a `_modules_build` pass over
  `Modules\*\bin\Win64_Shipping_Client` (125 managed DLLs, written as `<Module>__<Dll>.cs` because
  names collide across modules), so the next bump is diffable. Recovery for *this* one was partial
  and accidental: `~/.taom-src/v1.4.7/` had cached 475 per-type decompiles, 42 of them from module
  DLLs, which diffed 1.4.7-vs-1.4.8 as 42 identical / 0 changed. A per-type lookup cache is an
  accidental baseline — do not plan to be saved by it twice.
- **Source:** `docs/migration/v1.4.8-impact.md` ("The decompile stack had a 34-assembly hole").

### A fail-open guard whose failure mode is silence reads as "all clear" — make it fail LOUD (2026-08-10)

`session-start.sh`'s game-version drift check printed nothing on the v1.4.7 → v1.4.8 bump, the exact
event it exists to catch. Nothing is also what "no drift" looks like. The mechanism is a shell default
substitution: `"${BANNERLORD_GAME_DIR:-<literal>}/bin/.../Version.xml"` substitutes the literal only
when the variable is **unset or empty**, so a variable that was *set but did not resolve in the
hook's environment* took the `-f` test straight to false and the whole block fell through without a
word. `.claude/settings.json` defines no `BANNERLORD_GAME_DIR`; the hook inherits whatever the
harness process happens to carry. Exporting a bogus value reproduces the silence in one command. That
it was that morning's trigger is not proven: the session began 47 minutes after the update, and the
variable resolved from an interactive shell, so the hook's environment differed in a way nobody
captured. The lesson does not depend on it: a guard with any silent-failure mode is the defect.

**Same root cause, other instances** (merged here 2026-09-29, one lesson per root cause):
- 2026-07-16, the lesson "A diagnostic that fails silently is worse than one that fails loudly" (a
  swallowed fault still needs a channel): `FileLogger.Drain()` swallowed every write fault in an empty
  catch (an IO fault must not reach engine code, and the catch cannot log without re-entering itself),
  so a disk-full or AV-lock fault dropped the in-flight line and every later one with zero signal: the
  crash-forensics logger looked healthy while losing the lines of the incident it exists to document.
  The question "swallow or propagate?" was answered; "swallowed and therefore invisible" was never asked.
- 2026-09-29: `tools/audit_claude_config.py --external` collected only `.claude/**`, so a plugin repo
  scanned 5 of 22 files and a bare skill folder 0, and still printed `[OK]` with exit 0; the 2026-06-22
  mattpocock vet "passed" that way. The first fix read a fixed list of plugin folders, and the deep
  review of it found the same shape one level down: a hook script in `lib/` or `bin/` scanned 0 times
  with exit 0. The vet now reads the whole foreign tree.
- 2026-10-18, the orc gait review: `gen_troll_anim_clips.ps1 -StepPointsFrom` given a stale report matched no clip,
  wrote no step point, and `-Verify` passed with `step points checked=0`; the binder's `--check` passed after a
  reinstall removed the variant clips and sets together, because a skipped variant and an absent one looked alike; and
  the stage-1 copy script's own game and Kit process guard failed open. A run that checked zero items now fails
  (`-Verify` fails when it checked no step point; `--check --require-variants` fails an absent variant once the
  variants are imported), and a script that writes the live Armory imports `_gamedir.game_or_kit_running` instead of
  writing its own guard. RCA [rca-animation-variety-2026-10-17.md](../rca-animation-variety-2026-10-17.md) findings 5, 14 and 19.

- **Why missed:** the guard was written and verified in the one environment where the variable
  resolved, and its skipped path and its clean path emit the same thing — nothing. A gate whose pass
  state is "no output" has no observable difference between working and dead, so no session could
  have noticed; the drift was found later, by diffing the install.
- **Prevent:** fail-open is mandatory for TAOM hooks (`.claude/rules/harness-facts.md`), but
  fail-open must still be fail-LOUD — a guard that can be skipped says it was skipped. The fix tries
  the env path, then **always** falls back to the known install, and prints `engine drift is
  UNCHECKED this session, not absent` when neither resolves. When a path comes from an environment
  variable, build a candidate list with an unconditional fallback rather than `${VAR:-default}`,
  which defends against unset/empty and never against wrong. Test the guard by handing it a bogus
  path and confirming it still says something.
- **Prevent, per instance kind:** for a swallowed fault in a diagnostic path, give it a signal that does
  not re-enter the faulting component (a counter surfaced on recovery, a one-shot sentinel, a field the
  crash bundle reads): "it can't log from here" is a reason to find another channel, not to stay silent
  (RCA `docs/reviews/rca-battle-load-blind-window-2026-07-16.md`). For a scanner or validator, zero
  inputs collected is its own non-zero result (`UNCHECKED`), never `[OK]`, and a scanner of foreign
  code reads the whole tree rather than a list of places code usually lives.
- **Source:** `docs/migration/v1.4.8-impact.md` ("`session-start.sh` — the drift guard failed on the
  event it exists for"); `.claude/hooks/session-start.sh`. Also: deep-review 2026-07-16, dedicated concurrency agent (MED),
  RCA `docs/reviews/rca-battle-load-blind-window-2026-07-16.md`; ECC re-review 2026-09-29,
  `docs/reviews/adopt-ecc-2026-09-29.md` Steps 1 and 8.

### For a native-only changelog item, audit the DATA feeding the native path — not the C# calling it (2026-08-10)

v1.4.8's "Fixed horse rein visual bug when a mounted agent died" was first ruled **Unaffected** off a
C#-only grep: TAOM has no Harmony patch on agent death, ragdoll or reins. Wrong question. The fix is
native with no managed diff anywhere, so no grep of `Main/` could return a hit — a zero-hit grep was
guaranteed before it ran. TAOM's exposure is in Monster DATA. Measured against the live install:
native `horse` / `camel` / `mule` each declare the full set of 12 `rein_*` attributes and are
rideable; native `horse_2` / `camel_unmountable` / `mule_unmountable` declare none and are not
rideable. `taom_war_elephant` and `taom_mumakil` declare **zero rein attributes and are rideable**
(`LOTRLOME_Armory/ModuleData/Monsters/LOTR/lotr_monster_{elephant,mumakil}.xml`), `Monster.spider`
declares a partial set, `chariot` the full 12. In vanilla, "rideable" and "declares a full rein set"
are the same set; TAOM breaks that pairing. Rideability is declared, not inferred —
`LOTRLOME_items/LOTRAOM_horses.xml` carries `<Horse monster="…">` for `Monster.chariot`,
`Monster.spider`, `Monster.taom_mumakil`, `Monster.taom_war_elephant` — and
`tools/audit_mount_parity.py` contains **zero** occurrences of `rein`, so nothing gates it. This is
an UNVERIFIED risk awaiting an in-game test, not a confirmed defect.

- **Why missed:** "does TAOM patch this?" is the reflex question at a bump and the right one for a
  managed change. For a native fix it is unanswerable by construction: the absence of a managed
  surface guarantees the empty result, which then reads as evidence of safety instead of evidence
  that the wrong instrument was used.
- **Prevent:** classify each changelog line as managed or native FIRST. For a native one, ask what
  data TAOM feeds into that subsystem and compare its shape against vanilla's — a total conversion
  is usually the only caller producing the unusual input. Where the comparison finds a gap, the
  subsystem's parity auditor gets the check (`audit_mount_parity.py` covers usage actions and gait
  clips; rein attributes are in neither). The live monster files sit in unversioned dependency
  modules (`LOTRLOME_Armory`, `Alliance.Wargs`), so per the CLAUDE.md trap any fix there ships with
  a repo-side validator gate beside it, or a module reinstall silently reverts it.
- **Source:** `docs/migration/v1.4.8-impact.md` (changelog row N7 — rein / ragdoll).


### Batch verification; a suite you already ran is not new evidence

`evidence-over-claims.md` requires fresh verification before a completion claim. It does NOT require
verification after every edit, and reading it that way is how a session spends most of its wall-clock
waiting on its own test runs.

- **Why it happens:** each individual re-run feels like diligence, so there is no single moment at
  which the cost becomes visible. The 2026-08-11 enlistment session ran the full 6,380-test suite
  roughly fifteen times across seven fixes. The marginal runs proved nothing that a batched run at
  each item's completion would not have, and the user noticed the latency before the session did.
- **Prevent, a rate that keeps the guarantee intact:**
  - **Compile** after each edit. Fast, and it catches the error that actually happens most.
  - **Filtered suite** (`--filter FullyQualifiedName~XxxTests`) while iterating on one component.
  - **Full suite** at each work-item boundary and once before the review gate. That is the run whose
    result you quote, and it is the only one the rule ever asked for.
- **Same discipline for engine lookups:** batch `ilspycmd` / `taom-src` calls for related types into
  one command instead of one round trip per type.
- **Source:** 2026-08-11 enlistment field-fix session, user-reported.

### Use Edit for edits; reach for a script only for genuine fan-out

A throwaway Python or sed script to change one constructor or one comment is slower than the Edit
tool, not faster. It fails on assumptions you cannot see until it runs, and a failed script leaves you
re-reading the file to work out what state it is now in.

- **Why it happens:** batching several edits into one script LOOKS like the efficient move, and for
  genuine fan-out (the same mechanical change across 12 language files, or 8 test constructors) it is.
  For one or two edits it inverts: the script needs anchors that must match exactly, and a mismatched
  anchor costs a full read-diagnose-rewrite cycle.
- **Concrete failures, one session:** a constructor extraction took **three attempts** (wrong method
  ordering, then a regex that did not match the ctor signature); a `sed` meant to rename a parameter
  also mangled the doc comment above it and needed a manual repair; and a heredoc broke on an
  apostrophe inside the payload.
- **Prevent:** Edit for 1-3 sites. Script only when the same change lands in 4+ files, and when it
  does, make every anchor an `assert` so it fails loudly and atomically **before** the write rather
  than half-applying. Write the script to the scratchpad with the Write tool and execute the file,
  rather than piping a heredoc through the shell, which turns every apostrophe and backtick in the
  payload into a quoting hazard. Never chain a backup through `/tmp` on Windows: the Read tool cannot
  see git-bash `/tmp` paths, so a failed restore is invisible.
- **Source:** 2026-08-11 enlistment field-fix session.

### Do not refactor during a review gate

A cleanup that is not fixing a reported defect does not belong between "changeset complete" and
"changeset committed". It churns the exact files the review agents are reading, invalidating their
results, and it delays the finding that would actually change the code.

- **Why it happens:** a review flags a code-quality issue, and fixing it immediately feels like
  responsiveness. The tell is writing the words *this is polish, not a fix* and then doing it anyway,
  which happened verbatim on 2026-08-11.
- **Prevent:** while a review is outstanding, act only on findings that change runtime behaviour.
  Queue quality findings and address them after the gate closes, or in a follow-up commit. The one
  exception is a violation your own changeset introduced or deepened, which is yours to fix, and even
  then hold the edit until the agents reading that file have reported.
- **Source:** 2026-08-11 enlistment field-fix session.

### A diagnostics change justified on volume must carry the measurement, in the comment

"This line is noisy" is not a reason to downgrade or delete it. The count is the reason, and if the
count cannot be produced the change does not go in. TAOM's `FileLogger` writes INFO synchronously
(since PR #1170, 2026-11-13: only INFO lines with a durable tag, with WARNING and ERROR)
and leaves DEBUG on an async queue that a hard native CTD discards, so every INFO-to-DEBUG move
spends real crash-forensic value; the price is only worth paying against a measured volume.

- **Why missed:** `ServiceBattleService`'s join-refusal line was moved to DEBUG under a code comment
  asserting it "lands after every single fight." The field log that motivated the whole session was
  open at the time and says 3 occurrences across 5 joins in 39 minutes. Nobody checked, because the
  frequency was incidental to the change rather than its subject. The deep-review efficiency agent
  caught it only because its prompt carries a standing order to read `FileLogger.cs` before costing
  any logging change, a rule added after the 2026-08-03 battle-load incident.
- **Prevent:** put the measurement inline, with its source: "3 lines across 5 joins in 39 minutes,
  `taom_debug_2026-08-12_12-50-32.log`". A comment that states a frequency reads as settled fact to
  the next person in the file, so an unmeasured one is worse than no comment. Note the surface:
  `evidence-over-claims.md` §C lists "doc / CHANGELOG / commit message" and does not name code
  comments, which is exactly where this one landed.
- **Source:** `docs/reviews/rca-enlistment-diagnostics-legibility-2026-08-12.md` finding #1.

### Confirm a negative by exhaustion, not by sampling

"I read the file and found no other assignment" and "no other assignment exists" are different
claims, and only the second justifies writing an engine invariant into a shipped comment.

- **Why missed:** the claim that `MapEventSide.LeaderParty` is assigned in exactly two places went
  into a code comment and the CHANGELOG after one file was read. It happened to be true. The
  compatibility agent established it properly: decompile the whole assembly as a project with
  `ilspycmd -p`, grep every file for the assignment, then check the setter's accessibility and the
  absence of `InternalsVisibleTo` to prove no other assembly can reach it either.
- **Prevent:** for any "this is the only place X happens" claim about engine internals, decompile
  the whole assembly and grep it, and close the loop on accessibility. It costs one command more
  than reading a single file. Relatedly, a subagent's decompile finding that is about to become a
  durable repo artifact needs the same first-hand verification as one relayed to the user;
  `evidence-over-claims.md` §A.4 reads as though it governs only the latter.
- **Source:** `docs/reviews/rca-enlistment-diagnostics-legibility-2026-08-12.md` findings #4 and the
  Agent 2 note.

### A tool that writes outside the repo still owes the ModuleData I/O convention

A Python tool whose *target* is the live game install (`Modules/TAOM_Map/ModuleData/settlements.xml`)
needs the byte-level BOM and newline idiom from `tools/README.md` exactly as much as one editing a
tracked file. `Path.read_text(encoding="utf-8")` does NOT strip a BOM, it decodes it to a literal
U+FEFF, and `write_text` re-encodes it; on Windows the newline translation is likewise symmetric for a
uniformly-CRLF file. So the round-trip can come out byte-identical and look correct while being correct
by codec coincidence, not by construction. Point the same code at a doubled-CR language file, or run it
under WSL where `os.linesep` is `\n`, and it rewrites the whole file.

- **Why missed:** `.claude/rules/moduledata-validation.md` is correctly path-scoped to `tools/**/*.py`,
  so the rule was in scope. It either did not fire on the `Write` that CREATED the file (as opposed to
  a `Read`/`Edit` of an existing one), or it fired and was not applied. Treat scoped-rule coverage as
  unproven for a file you are creating rather than opening.
- **Prevent:** for any script that writes XML anywhere, use `read_bytes()` + `startswith(BOM)` +
  `decode("utf-8-sig")` + `write_bytes(BOM_if_present + text.encode("utf-8"))`, and prove it by
  round-tripping the real target file and asserting byte equality before shipping. A dedicated tooling
  review agent has now caught this class twice; the C#-centric core agents structurally cannot see it.
- **Source:** `docs/reviews/rca-fiefgranting-2026-08-14.md` finding #1.

### Separate "resolve attempted" from "resolve succeeded" in every lazy service cache

The `_field ??= IoC.Resolve<T>()` idiom is written for the success path. When the resolve THROWS, the
field stays null, so the next call re-enters the try and throws again. In a method the engine calls
often this turns one misconfiguration into a silent exception storm: `CalculateMeritOfOutcome` runs 3N
times per election (vanilla calls `NarrowDownCandidates` from `Setup` twice and from
`ShouldBeCancelled` once), so a missing registration meant 3N thrown-and-swallowed exceptions per
election with nothing in the log.

- **Why missed:** the lazy-cache guidance in CLAUDE.md ("use a lazy cache" before an `IoC.Resolve` in a
  hot path) is about avoiding repeated *successful* resolves. Nobody asks what the cache does on
  failure.
- **Prevent:** keep a separate `_resolveAttempted` flag, or resolve everything once in an
  `EnsureServices()` guarded by a single bool. Fall through to vanilla on null.
- **Source:** `docs/reviews/rca-fiefgranting-2026-08-14.md` finding #3.

### Enumerate producers by grepping the constructor, not by tracing one path

A doc that says "both producers funnel through here" is a counted claim, and counted claims need the
cheap exhaustive check. Tracing forward from the siege path found two producers of
`SettlementClaimantDecision`; `grep -rn "new SettlementClaimantDecision("` found three in one command,
and the third (`KingdomManager.RelinquishSettlementOwnership`) had been asserted away in a patch
comment, a registry row and a feature doc.

- **Why missed:** the narrative trace answered the question that motivated it ("how does a captured
  fief get here"), and that felt like completeness. It was coverage of one scenario, not of the type.
- **Prevent:** before writing any "all N of X" claim about engine call sites, grep the constructor or
  the method name across the whole decompile. This is the Never Fabricate rule's "counts, IDs, names"
  clause applied to documentation, and it is one command.
- **Source:** `docs/reviews/rca-fiefgranting-2026-08-14.md` finding #5.

### Test the input that VIOLATES a guarantee, not the one that satisfies it

One changeset claimed four guarantees in prose (lift-only, idempotent, fail-loud, dry-run gated) and
tested each along the path where it holds. Every one of them was broken along the path where it is
stressed, and review found all four:

| Guarantee | Tested | Actually broken by |
|---|---|---|
| "lift-only, no fief is ever lowered" | a value below the floor | a value ABOVE the cap: `min(max(current, floor), CAP)` turned 6000 into 5600 |
| "a re-run reports 0 changes" | a re-run in DRY mode | a re-run with `--apply`, which overwrote the `.bak` with a byte-identical file and destroyed the previous run's rollback point |
| "exactly-once assertion, fail loud" | a well-formed settlement | `max-prosperity=` (a hyphen IS a word boundary), an attribute value containing the attribute name, and `</Settlement >` with a space. Each produced exactly one match, so the assertion passed while the wrong bytes were rewritten |
| "the gate reports clean or fails" | a violating value | a missing spec file, an empty spec, and a spec culture matching no settlement, all of which returned "no findings" |

- **Why missed:** verifying the hard part feels like verifying the change. The derivation was
  re-computed twice and was clean both times, which is exactly what made the ring around it feel
  covered. Confirming idempotency by dry run is the specific trap: the dry run never reaches the
  write path, so the write path's no-op behaviour is the one thing that check cannot see.
- **Prevent:** for each guarantee a change states in prose, write down the input that would violate
  it and assert the guarantee survives that input. "Lift-only" is a claim about values above the
  floor. "Idempotent" is a claim about the second WRITE. A guarantee with no violating-input test is
  a comment, not a contract. Where the shape is adversarial (regex boundaries, parser edge cases),
  ask an adversarial reviewer to construct counterexamples: four of the five nastiest defects here
  came from construction, not from rule-checking.
- **Source:** `docs/reviews/rca-faction-economy-2026-08-14.md` findings #2, #3, #4, #7 (#459).

### A constant shared by a writer and its verifier is IMPORTED, never restated

`rebalance_settlement_prosperity.py` clamps a configured floor to `PROSPERITY_CAP` (5600) and
`HEARTH_CAP` (825). The `SETTLEMENT_ECONOMY_FLOOR` check that verifies the writer's output read the
same spec file and compared against the raw value. Set a floor above a cap and the writer silently
produces 5600 while the checker demands 6000: an ERROR-severity gate in a pre-commit path that
fails forever, on every commit, with no `--apply` able to satisfy it. Latent at the time, because
the committed numbers happened to sit under both caps.

The same defect at a different scale, in the same changeset: a doc asserted the prefab entity cap
left "~921 spare" as a measurement, having copied it from CLAUDE.md's trap table. The independent
reviewer then contradicted it with 93,407 from `check_prefab_budget.py`, which CLAUDE.md's own trap
table says undercounts because it reads one module. Two parties quoted a stale or partial number as
a live measurement and reached opposite conclusions from it.

- **Why missed:** a copied constant is correct at the moment it is copied, and both copies read as
  right forever after. Nothing about the second one looks like a duplicate. `csharp-architecture.md`
  already carries this rule for a value settable from both JSON and MCM; it was not read as covering
  a writer and its verifier, which is the same shape.
- **Prevent:** one component imports the constant from the other, even across a language or tool
  boundary (the Python checker now execs the writer module for its caps). And a number quoted as a
  design CONSTRAINT carries the command that produced it and the date, or it is not a measurement.
  If two sources disagree, record the disagreement rather than picking the convenient one.
- **Source:** `docs/reviews/rca-faction-economy-2026-08-14.md` findings #1 and #12 (#459).


### A replay tool that defaults to one copy fixes one copy

`tools/register_one_handed_polearms.py` is the replay half of the unversioned-Armory trap: the
Armory ships to players but is not in the repo, so an edit there is reverted by any module refresh
and this tool re-applies it. On 2026-08-20 it ran once, against the game install, and the fix was
called done. On 2026-08-21 the assets-repo copy at `lotraom-assets/v1.4/LOTRLOME_Armory` turned out
to be missing the Black Numenorean lance's two pieces. It did hold the four Dale spears' seven,
under the older `TAOM-DALE-1H` marker that the #449 fix wrote and that this tool sweeps forward.

That copy is what a refresh restores FROM. So the replay tool had written only to the thing that
gets overwritten, and not to the thing that overwrites it. The gate would have reported the same
finding a fourth time and it would have looked like a regression rather than an incomplete fix.

- **Why missed:** the tool takes `--game-modules` as an override, which frames the game install as
  the location and anything else as a special case. It is not a special case; it is the authoritative
  one. A tool whose whole purpose is surviving a refresh should default to writing every copy, or at
  minimum report the copies it did not touch. Nothing in its output said "1 of 2".
- **The check that would have caught it:** resolve the affected item's primary usage in every copy,
  or diff each copy against its own HEAD. A block hash across copies is NOT the check, because a
  legacy-marker sweep legitimately makes two correct copies differ in text.
- **Generalise:** for any unversioned dependency module, "where does a refresh restore from" is a
  different question from "where does the game read from", and a replay tool has to answer the first.
- **Script and hand edit are both legitimate; the choice is per situation, not per policy.** A
  script is usually the easier call for a replayable registration like this one. Choosing a hand edit
  here was defensible in principle and wrong in fact, because the premise behind it was a misread. The tool prints "9 distinct piece(s) to register", which is the size of the block it
  rewrites, not a count of what was absent. Read as a count, it looked like running the tool would
  land four unrelated Dale spears in a repo Erkam commits to, so the block was hand-scoped down to the
  lance. The spears were already registered under the legacy marker, so the hand edit deleted a
  working registration rather than declining to add one.

### "N items to write" is not "N items missing"

A tool that rewrites a whole block reports the size of the block. Inferring absence from that number
is a guess wearing a tool's authority. Here it produced two wrong beliefs in a row: first that the
assets copy held none of the nine pieces, then that scoping the block by hand was preserving someone
else's state, when it was destroying it.

- **Why missed:** the number was specific, freshly printed, and came from the tool that owns the
  file, which is exactly the shape of evidence that does not get re-checked. Both later documents
  repeated it as fact.
- **The check:** `git diff` the file and read the actual +/- lines. Four added and two removed told
  the whole story instantly, including the legacy-marker rename that no amount of reading the tool's
  stdout would have revealed. For an untracked file, resolve the behaviour instead (here, the item's
  primary usage) rather than counting lines.
- **Generalise:** a tool's activity count describes what the tool did, never what the file lacked.

### `sed -i` is not a byte-safe hand edit on a CRLF file

Deleting seven lines from a CRLF-ended XSLT with `sed -i '708,718{/pat/d}'` produced the intended
seven-line content change AND silently converted the entire file to LF: 1483 CR bytes to **zero**,
1861 bytes smaller, every one of 1476 remaining lines rewritten. In a git-tracked shared repo that
turns a 7-line reviewable diff into a whole-file rewrite that buries the actual change.

- **Why missed at first:** the obvious check lies. `grep -c $'\r' <file>` returned a plausible 1477
  on the converted file, which read as "line endings preserved". It is counting the wrong thing.
  `tr -cd '\r' | wc -c` returned 0 and is the measure to trust. A plain `diff` reporting
  `1,1483c1,1476` was the real tell and was visible immediately.
- **Prevent:** hand edits are fine and often better than a script, but pick a hand-edit tool that
  does not normalise. The `Edit` tool, or the binary round-trip already mandated by
  `.claude/rules/moduledata-validation.md` (`open(p,"rb").read()` / `open(p,"wb").write()`), both
  preserve bytes. Verify with a plain `diff` afterwards: if it reports every line changed, the
  content edit is not what shipped.
- **Note the rule this does NOT support.** It is not an argument for "always use the generator". It
  is an argument for using an editor that respects the file's existing bytes.

### When two tools write the same XML list, bound the presence check by the container

`generate_black_numenorean_weapons.py` inserts registrations immediately before a template's
`<xsl:apply-templates>` passthrough, and checked whether a piece was already registered by searching
the span from the template's start to that passthrough. The span it inserts into, in other words.
When a second tool began appending a `TAOM-1H-POLEARM` marker block AFTER the passthrough, those
registrations were invisible to the check and the next `--apply` would have written all nine pieces a
second time into the same `<AvailablePieces>`.

- **Why missed:** the bug is dormant until a second writer exists, and it presents as the check
  working perfectly for months. It surfaced only because the two tools' outputs were compared
  directly, and even then it read as "the entries are missing" rather than "the check cannot see
  them". The dry run said `+2` about a file that already had both.
- **The rule:** scope a presence check to the semantic container (here the whole
  `</xsl:template>`-bounded body), never to your own insertion window. They coincide only while you
  are the only writer, which is an assumption no shared data file earns.
- **Related:** the same instinct that made the insertion bounded by `</xsl:template>` was correct and
  deliberate, recorded in a comment. The presence check was simply not revisited when the insertion
  bound was added.

### The binary round-trip I/O idiom is about the idiom, not the file type

`io.open(path, encoding='utf-8-sig')` writes a BOM unconditionally, and a default-newline read
flattens CRLF to LF. Used for a round-trip edit, it silently rewrites the encoding and line endings
of the whole file alongside your intended change.

- **Why missed:** `.claude/rules/moduledata-validation.md` already specifies binary round-trip, and
  it was read as scoped to ModuleData XML. During #461 the same idiom was used on markdown and C#
  and converted 11 tracked files from CRLF to LF while adding BOMs to files that had none. Git's
  autocrlf normalisation hid it from `git diff --stat`, which stayed proportional to the intended
  edits.
- **Prevent:** round-trip any tracked file as bytes, or verify afterwards. `tools/lint_docs.py`
  caught it by flagging an em dash on line 1 of a file that had never been edited, which is the tell
  that the BOM moved the line. `git ls-files --eol` gives the authoritative per-file index and
  worktree state; comparing a file against an untouched sibling in the same directory is the quick
  check.
- **Source:** `docs/reviews/rca-ai-party-size-2026-08-18.md` process finding.


### State the hard requirement BEFORE evaluating a tool, not after

The graphify v8 trial ran a full install, three extraction runs, and a mixed-corpus experiment before
the disqualifying fact surfaced: it does not read `.xml` or `.xslt`, which is where TAOM's content
actually lives. That fact was available in one grep of the upstream's `detect.py` on day one.

- **Why missed:** the evaluation was framed as "what can this tool do", so capabilities were
  enumerated and the gap was found by exhaustion. Framed instead as "here is the acceptance
  criterion, does it meet it", the first check would have been the extension list. The June 2026
  review made the same omission and reached the right answer for adjacent reasons, which is luck,
  not process.
- **Prevent:** write the acceptance criterion down before the first install, as a list of file types,
  modules, and questions the thing must answer. For TAOM that baseline is 1,057 XML and 16 XSLT
  across three modules (repo, `TAOM_Map`, `LOTRLOME_Armory`), two of which are live and unversioned.
  `/adopt-external`'s "map novel vs duplicative" phase should run against that criterion, not
  against the upstream's feature list.
- **Source:** `docs/reviews/adopt-graphify-v8-2026-08-18.md`.


### A tool wired into no hook and no CI decays silently, and the decay is invisible

`/doc-graph` shipped 2026-06-08 with a measured baseline and was never run again, because nothing
runs it. Ten weeks later the knowledge base had gone from 64 isolated docs to **153**, and from 70
components to **156**. No test failed, no hook fired, and no session noticed.

- **Why missed:** the June work treated shipping the tool as the deliverable. The tool was correct,
  documented, registered in the skill list, and cross-linked, so it looked complete. Nothing in the
  definition of done asked which recurring event would ever invoke it.
- **Prevent:** a diagnostic tool is not shipped until something calls it on a schedule. Either a
  hook, a CI job, or an explicit line in a periodic skill such as `/skill-stocktake`. A ratchet on
  the metric (fail if orphans exceed the committed baseline) turns a report nobody reads into a gate
  that speaks. Grep for the tool's own name outside `docs/` as the check: zero hits in `.claude/` and
  `.github/` means nothing will ever run it.
- **Source:** `docs/reviews/adopt-graphify-v8-2026-08-18.md`.

### A gate sitting in an unmerged PR is not a gate
PR #447 was opened on 2026-08-10 with `tools/audit_polearm_shield_parity.py`, a detector for one defect class: a roster pairing a shield with a weapon whose primary usage is flagged `requires_no_shield`. It was complete, tested, and green. It then sat unmerged for ten days. On 2026-08-18 `2fcbef10` shipped the Black Numenorean cavalry with exactly that defect on 8 rosters, and the first time the gate ran against trunk, on merge day, it caught them. The detector existed the whole time and prevented nothing, because nothing ran it.
- **Why missed:** the PR was not blocked, contested, or forgotten in any visible way. It was green with zero review comments, which reads as healthy rather than stalled, and its own CI was passing, which reads as "covered". The measure that would have shown the problem is the one nobody looks at: a gate's value is delivered on the branch everyone else commits to, so a gate's age as an open PR is a live risk, not administrative lag. The 40-commits-behind number was visible on the PR page the entire time.
- **Prevent:** when a change adds a **detector** rather than a fix, merging it is the deliverable and it should jump the queue ahead of the fix it shipped with. Merge the gate first, tolerate it red if need be, rather than holding it until everything it reports is clean. A corollary for review: run a newly added gate against current `origin/bannerlord-1.4.5`, not against the branch's merge base, before believing its findings list is complete. This one went from "28 Dale findings" at merge base to "8 findings, none of them Dale" at trunk, and both numbers were correct for what they measured.
- **Sibling entries:** the same shape as the doc-graph ratchet (2026-08-18, `2a15afaa`): `/doc-graph` shipped 2026-06-08 and was run by no hook and no CI job, so isolated docs grew 64 to 153 over ten weeks with every unit test green, because the tests checked the algorithm against synthetic fixtures and never read the real tree. Written-but-unrun and merged-but-unwired are the same failure with different plumbing.
- **Source:** 2026-08-20, merging PR #447.

### A generator's output is unverified until something diffs it against its input

The localization-registration extractor stopped at the first placeholder brace; 20 registered rows
shipped truncated into the strings XML and all 12 language files, silently, because English still
rendered from the inline default and "39 keys registered" looked complete. A matching COUNT is not
verification. **Prevent:** every generated registration gets a mechanical round-trip gate (the
registered text must equal the code default), living in the test suite, not in the generator.

**Source:** docs/reviews/rca-yotthani-camps-2026-08-23.md Class 4 (orchestrator-inflicted HIGH).

### A wiring gate must exercise the wiring; a source-text scan only pins the idiom (camps port, 2026-08-23)

The batch-1 contributor-ordering fix satisfied both of its own preventive gates (source scans for
eager container.Resolve) while regressing into a DryIoc construction cycle that would have killed
the module at startup: CampService materialized its contributor collection, Refuge's contributor
needed IRefugeService, RefugeService needed ICampService back. Nothing in 7,400 tests resolved
the finished container. The honest gate is DryIoc Validate over the cross-feature graph
(CampsContainerWiringTests, the EnlistmentContainerWiringTests shape), which reproduced
Error.RecursiveDependencyDetected before the lazy-injection fix and pins it after. When a defect
class is "the graph is broken", the gate must build the graph.

### A module folder cannot bindingRedirect; vendored framework shims must match their consumers' exact binds (deps, 2026-08-23)

.NET Framework binds strong-named assemblies to the EXACT version their consumer's metadata names,
and a Bannerlord module folder has no app.config to redirect. TAOM.Dependencies vendored
System.Memory 4.0.1.1 (binds Unsafe 4.0.4.1) while the csproj pinned the Unsafe PACKAGE at 6.0.0
(assembly 6.0.0.0): ButterLib died in System.Memory's cctor on the first Trace.WriteLine, every
tick, and the visible symptom was two layers away (MCM's Mod Options hanging). Two mechanics to
remember: (1) nuget package versions are NOT assembly versions (package 4.5.3 = assembly 4.0.4.1;
package 6.0.0 = 6.0.0.0) - derive the required pin from the consumer's reference metadata, never
from "latest"; (2) build outputs overwrite vendored module files at deploy, so a wrong package pin
silently clobbers a correct vendored DLL forever - DependenciesPairingTests now pins both sides.

### Prove WHICH build a log came from before reading anything into it, and search the DLL correctly

A log is evidence about the binary that produced it, not about your working tree. Twice in one
session the answer turned on this: a log at 09:07 ran a DLL deployed 09:05 and therefore DID carry
the fix, while a log at 11:02 ran one deployed at 09:05 because the next deploy landed at 11:16, one
minute after that session ended. Reading either as "the fix did not work" would have been wrong.

The check is two timestamps and one content probe: the deployed DLL's mtime under
`<game>/Modules/TAOM/bin/Win64_Shipping_Client/`, the log's start time, and a search of the DLL for a
symbol only the new code has.

**The content probe has a trap that will silently mislead you.** Method and type names live in the
metadata heaps as UTF-8, so `b'MyNewMethod' in dll_bytes` works. **String literals live in the #US
heap as UTF-16LE**, so the same search for a log message returns MISSING for a DLL that definitely
contains it. Searching four names and two literals produced "2 MISSING" and a wrong conclusion until
the literals were re-searched as `s.encode('utf-16-le')`, which found all of them.

**Why missed:** the first probe used method names and worked, so the technique looked validated. The
second probe mixed names and literals without noticing they are stored differently.

**Prevent:** probe with a METHOD or TYPE name (UTF-8) as the primary check. If you must probe a
string literal, encode it `utf-16-le`. And when a build script reports failure while the game is
running, read which STEP failed: `dotnet build` returning `0 Error(s)` with `build.ps1` still failing
is the module-copy step hitting a file lock, which means the compile is fine and the deploy did not
happen, so the running game keeps the OLD binary.

**Source:** enlistment #512 follow-up, 2026-08-25, two log sessions and one blocked deploy.

### A lessons record that is only appended to is a write-only log; put the read where the work happens
TAOM's review pipeline reliably APPENDS lessons after every RCA and reliably fails to READ them before the next feature in the same subsystem. On 2026-08-26 the UncapturableHeroes patches shipped two defects into review that were already written in `lessons/harmony-il.md`, one of them landed six days earlier: a defer-on-error catch handing a hero back to vanilla capture after the patch had already made him a fugitive (the existing lesson's worked example is the same actor in the same state, from #486), and a `false`-returning prefix that dropped a safety gate its sibling seam applied. Both were then found by an adversarial Codex pass, at far greater cost than reading one file would have been.
- **Why missed:** the instruction to read the category file lives in CLAUDE.md, which is always loaded and therefore general. Generic always-on instructions lose to specific in-the-moment ones. Nothing connected "I am about to write a Harmony patch" to "there is a file of Harmony patch traps", so the file was opened only at the end, to append to.
- **Prevent:** put the read instruction in the PATH-SCOPED rule that auto-loads for the subsystem, not only in CLAUDE.md, and make it cite a concrete incident so it does not read as boilerplate. Done for `.claude/rules/harmony-patches.md` → `lessons/harmony-il.md`. The same wiring is owed for the other category files whose subsystems have a path-scoped rule (`gamemodels.md`, `adapters.md`, `xslt.md`, `native-cpp-ports.md`). General rule: when a process step is skipped repeatedly, do not restate it louder, move it to where the work happens.
- **Source:** docs/reviews/rca-uncapturable-heroes-2026-08-26.md, "The finding that matters most".
### A transform that changes text length invalidates every offset you recorded before it

Masking regions you must not touch (XML comments, CDATA, code fences) by recording their byte
spans and writing them back at those spans is correct only while the text length is fixed. On
2026-08-28 an item-id swap did exactly this: comments were blanked in place, the swap replaced
ids with longer ones, and restoration then spliced a `GOLASGIL` comment into the middle of an
item id and left NUL bytes behind. Eight ModuleData files went out malformed.
- **Why missed:** the masking and the restoring were written together and read as obviously
  symmetric. The asymmetry is introduced by the code BETWEEN them, which was added later. Unit
  tests covered swaps and comments separately, and both passed, because neither exercised a
  replacement of a different length next to a comment.
- **Prevent:** restore by TOKEN, not by offset. Substitute each masked region for an indexed
  private-use sentinel that cannot occur in XML and matches no pattern, transform freely, then
  restore with a regex on the sentinel. Length-independent and order-independent. Then add the
  backstop that makes the class unshippable: **parse the transformed document and refuse to write
  it if it no longer parses.** A data-mutating script that cannot detect it has produced garbage
  will ship garbage.
- **Source:** docs/features/armoury-mesh-cleanup.md; tools/apply_dead_mesh_item_swaps.py.

### Revert per file, never per directory, in a tree another session is working in

Undoing a bad write with a directory-wide `git checkout` reverts everything uncommitted under it,
including files you never touched. On 2026-08-28 that took a concurrent session's four new
war-ram troops in troops_erebor.xml along with the eight files being repaired. It was recoverable
only because that session had a generator script and could re-run it.
- **Why missed:** the mental model was "undo my change", but the command's scope is "the
  directory", and in a multi-session tree those are not the same set. The corrupted files were 8
  of the 9 modified paths, so a directory revert felt equivalent and was not.
- **Prevent:** name the paths, using the exact list the tool reported writing. Before any revert
  wider than one file, run `git status --porcelain <dir>` and diff that against your own
  written-file list; anything in the first and not the second belongs to someone else. The
  stronger fix is upstream: a script that refuses to write malformed output never creates the mess
  a wide revert is reaching for.
- **Source:** docs/features/armoury-mesh-cleanup.md; CLAUDE.md "Multi-session git safety".

### A zero you did not prove is not a zero: LFS pointers and pipeline exit codes both fake one

Two independent silent-zero failures in one session. (1) Scanning the pre-image of every deleted
`.tpac` with `git show` returned a 128-byte Git LFS pointer, not the pack, so the TOC scan found
no meshes and the corroboration step reported "0 names recovered, 0 agreeing" as though the
deleted set were empty. (2) A peer concluded `validate_mesh_refs.py` "exits 0 even with 10 errors,
so it is a report and not a gate" after running it piped through `tail`; the shell reports the
LAST command in a pipeline, and the tool actually returns 1.
- **Why missed:** both produce the shape of a clean result. A zero count and a zero exit code are
  exactly what success looks like, so neither prompts the question that would expose it.
- **Prevent:** for LFS-tracked blobs use `git cat-file --filters`, which applies the smudge
  filter, and explicitly detect the pointer header so an unresolvable object is COUNTED and
  reported rather than skipped. For exit codes, never read the status after a pipe: redirect to a
  file, or read `PIPESTATUS`. Generally: when a check reports nothing wrong, confirm it actually
  ran before believing it.
- **Source:** docs/features/armoury-mesh-cleanup.md; tools/audit_deleted_mesh_impact.py.
### Report what a transform DID, never what it was asked to do

A mutation script logged its insert counts from the request constants (`len(NEW_PIECE_BLOCKS)`)
while logging its removal counts from actual matches. The asymmetry meant a no-op second run
printed `+4 pieces` against a byte-identical file, and a silent insert failure (anchor tag not
found, function returns the text unchanged) would have printed `+4` just the same.
- **Why missed:** the removal path was written to count matches because the count was interesting
  (11 of 12 requested ids existed). The insert path was written from the constants because they
  were in lexical scope and the number "looked right" on the first run, when it happened to be
  true. No test asserted an insert count, so nothing distinguished 4-because-it-worked from
  4-because-it-is-a-literal.
- **Prevent:** every mutating helper returns `(text, count)` and the caller prints that count.
  Pin it with a test that runs the transform twice and asserts the second run reports 0. This is
  the write-side of the same rule as "a zero you did not prove is not a zero": a non-zero you did
  not measure is not a non-zero either.
- **Source:** docs/reviews/rca-rohan-spear-reforge-2026-08-28.md finding 2.

### A heredoc is not a safe transport for source containing escape sequences

Twice in one session, Python string literals containing `\n` were appended to a file through a
Bash heredoc and arrived as real newlines, breaking the file's syntax both times. The second
occurrence came after the first had already been diagnosed and fixed by hand.
- **Why missed:** the quoted-heredoc form (`<<'EOF'`) genuinely does suppress shell expansion, so
  the technique looks safe and works for prose. It is the tool-layer wrapping around the command,
  not the shell, that rewrites the escapes, and that is invisible from the script's own text.
- **Prevent:** author any file containing backslash escapes with the Write/Edit tools. Reserve
  heredocs for data with no backslashes. If a heredoc-written file is source, parse it immediately
  (`python -c "import ast; ast.parse(open(p).read())"`) before trusting it.
- **Source:** docs/reviews/rca-rohan-spear-reforge-2026-08-28.md, "Process lesson".

### The tool you called decides the dialect and the escaping, and it never tells you when you got it wrong

The heredoc lesson above fired three more times on 2026-08-29, each time writing real newlines into
C# string literals and producing `error CS1010: Newline in constant`. In the same session a
PowerShell here-string (`@'...'@`) was handed to the Bash tool: the first line became the entire
commit subject, prefixed with a stray `@`, and every following line ran as a shell command. The
commit still succeeded. Only reading `git log -1` back afterwards showed it.
- **Why missed:** two pressures point the wrong way. A standing instruction to prefer Bash for file
  changes pulls toward heredocs, and the two shells' here-doc and here-string forms look
  interchangeable while sharing no syntax. Neither failure is in the shell: one is the tool layer
  rewriting escapes, the other is the wrong shell entirely, and both are invisible from the text you
  wrote.
- **Prevent:** author anything containing a backslash escape or a quote with Write/Edit, never a
  heredoc. `<<'EOF'` is bash only and `@'...'@` is PowerShell only, so the dialect follows the tool
  you invoked, not the machine you are on. For a commit message use `git commit -F -` with a quoted
  heredoc that carries no escapes, then read `git log -1` back before doing anything else. A mangled
  commit message is cheap to amend and expensive to notice.
- **Source:** the 2026-08-29 lord identity and placeholder rename pass.

### Your uncommitted edits can vanish with no rebase, no error, and a clean `git status`

Mid-turn, a concurrent session restored two `characters/*.xml` files to HEAD. Exactly that turn's
four edits disappeared; everything from earlier turns survived because it had already been
committed. The stylesheets and the registry were untouched, so the data was left saying one name in
one file and a different name in another, which is the defect class the whole pass existed to
remove. `git status` showed the two files as clean, which reads as "nothing to do here", not "your
work is gone".
- **Why missed:** the existing rule asks for a marker re-check "after any rebase/stash event", and
  there was no rebase and no stash. The trigger is not the git operation, it is elapsed time in a
  tree somebody else is also writing to. A file reverting to HEAD produces no diff, no conflict and
  no message.
- **Prevent:** re-assert your own markers from disk before any completion claim, not only after a
  git event. The strongest form is a test that compares the files against each other rather than
  against your memory: here `EveryBiographyNamesTheLordItIsAttachedTo` and
  `EveryLordNameFallbackMatchesTheRegisteredEnglishText` both failed and named the exact id, turning
  a silent data inconsistency into a two-minute repair. Commit early in a shared tree; the edits
  that survived were the ones already in a commit.
- **Source:** the 2026-08-29 rename pass. The perpetrator side of the same event is "Revert per
  file, never per directory, in a tree another session is working in", above.

### A mutating script must resolve every anchor before it writes the first byte

Twice in one session a script performed several successful in-memory replacements, printed an `ok`
line for each, hit a failed assertion on the next anchor, and exited before the single `write()` at
the end. Nothing reached disk and the successful edits were lost, but the console showed a column of
`ok` lines, which reads as progress rather than as a rollback.
- **Why missed:** the success print sat next to the mutation instead of next to the write, so the
  output described intent, not effect. This is the same shape as "Report what a transform DID, never
  what it was asked to do", one level down.
- **Prevent:** resolve and assert every anchor first, mutate second, write third; or print nothing
  until after the write returns. A partial run that writes nothing is safe. A partial run that
  reports success is not, because the next thing you do is trust it.
- **Source:** the 2026-08-29 rename pass.

### A gate the harness kills is not a gate

`check-moduledata-validation.sh` runs a validator measured at 27.0s. A timeout pass registered it
at 5s. The harness kills a hook that overruns and **discards its output**, surfacing nothing, so
every ModuleData commit afterwards skipped the broken-ref / landless-culture / duplicate-id checks
and looked exactly like a clean pass. `check-doc-config-drift.sh` died the same way at 7.8s against
5s, while the tree carried drift it would have blocked on.
- **Why missed:** the timeouts were sized against each hook's fast path, which is the path nobody
  debugs, and the change was verified by "does it still return quickly" rather than "does it still
  deny". A killed gate returns quickly. That is the whole problem.
- **Prevent:** time the exact command the hook runs before choosing a number; bound external work
  *inside* the script under the registered timeout (`timeout -k 2 45 "$PY" ...`) so an overrun stays
  where it can still speak; treat rc 124 as `permissionDecision: "ask"`, never as a pass. Then prove
  the gate denies something. `tools/test_hooks.sh` fails the build on a missing timeout, a missing
  inner bound, or an inner bound not strictly below its registered timeout.
- **Source:** 2026-08-31, `docs/reviews/rca-hook-harness-hang-2026-08-31.md`. Sibling of "a gate
  sitting in an unmerged PR is not a gate": that one never ran, this one runs and is silenced.

### `command -v` answers "is it installed", never "is it safe to execute"

`python3` on this machine resolves to a Microsoft Store App Execution Alias that prints nothing,
never exits and ignores SIGTERM. `command -v python3` succeeds, because a file genuinely exists at
that path, so every guard written as `if command -v python3` selected the one binary that must
never run. With no timeouts registered, each Bash tool call paid a 600s PreToolUse batch plus a
600s PostToolUse batch: the 20.0-minute stalls in the overnight transcripts.
- **Why missed:** the guard tested the wrong proposition, and the sibling project's `json-lib.sh`
  tried to compensate by checking the candidate's *exit status*, which cannot help against something
  that never exits. Both guards were reasonable against "not installed" and useless against "hangs".
- **Prevent:** reject on the *resolved path* before executing (`case $p in *[Ww]indows[Aa]pps*)`),
  and bound any probe with `timeout -k 1 5`; bare `timeout` sends SIGTERM then waits, so it hangs on
  exactly the process it is guarding against. Outside a hook just write `python`, which resolves to
  real CPython here. `.github/workflows/` is the only place bare `python3` is correct, because CI is
  Linux.
- **Source:** 2026-08-31, same RCA.

### The doc that tells the next author how to do it is a load-bearing part of the system

`docs/reference/hooks-catalog.md` recorded on 2026-08-20 that jq was absent and then prescribed
"use the python3 fallback". Eleven days later that instruction had been followed into every
JSON-parsing hook, and the hooks wedged. The trap was written down before it was sprung, and the
doc was still recommending it when the repair started.
- **Why missed:** the fix pass treated the hooks as the defect and the doc as commentary. Repairing
  every call site while leaving the instruction intact means the next author reintroduces it, which
  is how this class survives a cleanup.
- **Prevent:** when a defect class is found, grep for the *advice* that produced it, not only the
  code. If a doc, rule, or SKILL.md prescribes the broken pattern, that edit is part of the fix and
  belongs in the same commit. Three of the six hang sites here were inside skills, and one was a
  prose line in `skill-stocktake/SKILL.md` that exists specifically to be copied.
- **Source:** 2026-08-31, same RCA.

### A repo with core.autocrlf and no .gitattributes is one checkout from a dead harness

Every hook script was LF on disk only because tools had written them directly. `core.autocrlf=true`
with no `.gitattributes` meant one `git checkout -- .claude/hooks/`, or any fresh clone, would write
CRLF, and a `.sh` with CRLF dies at the shebang. All 28 hooks would fail open at once, silently:
every gate off, no error anywhere. `git diff` had been printing "LF will be replaced by CRLF the
next time Git touches it" on all 15 modified hooks the whole time.
- **Why missed:** the warning appears on unrelated diffs constantly and reads as noise, and nothing
  had triggered a checkout of those paths yet. The failure is prospective, so no symptom existed.
- **Prevent:** `*.sh text eol=lf` in `.gitattributes`. Verify with `git ls-files --eol '*.sh'`,
  wanting `i/lf w/lf` on every row. Scope it to `*.sh`: normalising `*.py` would have rewritten 72
  CRLF files for no benefit, which is churn a hook fix has no business causing.
- **Source:** 2026-08-31, same RCA.

### A gate registered on one tool name has a hole the size of every other tool

Every PreToolUse safety hook here matches `Bash`, and `config-protection.sh` matches
`Edit|Write`. Nothing matched `mcp__*`, so `mcp__git__git_commit`, `git_reset`, `git_checkout`,
`git_add` and `mcp__filesystem__write_file` walked past the force-push block, the
CHANGELOG-staged gate, the `.claude/`-tracked-files gate, the ModuleData ref gate and the
settings/ADR protection simultaneously. CLAUDE.md's own MCP Usage Guide routed git work to
those tools, so the documented happy path was the bypass.
- **Why missed:** the gates were written when Bash was the only way to run git, and the MCP
  servers arrived later. Nobody re-asked "what else can perform this action now?" A matcher is
  a claim about the set of routes to an effect, and that set grows silently as tools are added.
- **Prevent:** when a hook guards an EFFECT (a commit, a file write, a push), enumerate every
  tool that can produce it, not just the one you had in mind. Deny the alternatives you do not
  intend to guard: nine write tools are now in `permissions.deny` in `.claude/settings.local.json` (moved to the tracked `.claude/settings.json` by plan 016),
  and the read-only ones are untouched.
- **Source:** 2026-08-31 audit, `docs/reviews/rca-hook-harness-hang-2026-08-31.md`.

### A failing advisory step silences every real gate behind it in the same CI job

The doc-graph ratchet went over baseline on 2026-08-28 and CI failed 42 runs straight. GitHub
Actions stops a job at the first failed step, so the two steps after it never ran again: the
native-CRT check (skipped silently since 2026-08-18, thirteen days) and the hook-harness gate
added the same day to prevent this class of thing, which executed zero times.
- **Why missed:** the job was red for a known, tolerated reason, so "CI is failing" stopped
  carrying information. A single red step reads as one problem, not as everything downstream of
  it being switched off.
- **Prevent:** a gate that must always run gets its OWN job, not a step behind something that
  can fail for unrelated reasons. Order steps so advisory checks come last. When a CI job has
  been red for more than a day, read which steps SKIPPED, not just which one failed.
- **Source:** 2026-08-31 audit, same RCA.

### Rebinding sys.stdout at import time breaks every test that imports the module

`tools/translate_with_claude.py` did `sys.stdout = io.TextIOWrapper(sys.stdout.buffer, ...)` at
module scope to force UTF-8 on a cp1252 console. Under pytest, `sys.stdout` is the capture
object: wrapping its `.buffer` and rebinding left pytest holding a stream it could not read, so
every module importing this one died during collection with `ValueError: I/O operation on closed
file`. Three test files were silently absent from every whole-directory run, and the
whole-directory run had never completed at all.
- **Why missed:** the three files passed when run individually, which is how anyone would check
  them, and the directory-level failure looked like a broken pytest install rather than a
  project bug. Nothing counts tests, so 36 missing ones raised no alarm.
- **Prevent:** `sys.stdout.reconfigure(encoding=...)` mutates in place and leaves the capture
  machinery's handle valid; never rebind a standard stream at import time. More generally,
  import-time side effects on process-global state are a test-harness hazard: put them behind
  `if __name__ == "__main__"` or make them idempotent and in-place. Watch the test COUNT, not
  just the pass/fail: 748 in one run against "712 across per-file runs" is the tell.
- **Source:** 2026-08-31 audit, same RCA.

### Proving a gate fires once is not proving it fires

The force-push gate was repaired, demonstrated to block `git push --force origin <trunk>`, and
reported as alive. It still let five ordinary forms through silently: `git push origin +branch`
(a leading `+` IS force, with no flag on the line), `--force origin HEAD`, `git -C <dir> push`,
`refs/heads/master`, and `HEAD:master`. The detector keyed on the substring "git push", which
`git -C ... push` does not contain, and never normalised the refspec.
- **Why missed:** the verification reused the payload that had demonstrated the bug. That proves
  the specific defect is gone, not that the gate covers its input space. For a security gate the
  interesting inputs are the ones nobody thought of.
- **Prevent:** verify a gate against a TABLE of invocations, must-block and must-allow, derived
  from the tool's actual syntax rather than from the bug report. `git push --help` lists `+refspec`
  and `src:dst`; both were in the manual the whole time. 15 block cases and 6 allow cases are now
  pinned in the repair.
- **Source:** 2026-08-31 audit, same RCA.

### A backup convention with no sweep is a shipping defect with a long fuse

Every tool under `tools/` writes a `.bak` sidecar before a destructive edit, which is the documented
XML I/O convention working as designed. Nothing ever removed them from the live module folders, so
they accumulated for months and shipped to players: 781 files, 937 MB across the three modules, of
which 769 MB was a single Modding Kit `SceneObj\Backups` tree in `TAOM_Map`. The trigger for finding
it was unrelated to correctness, it was that `.bak` breaks the Cloudflare distribution.
- **Why missed:** the convention doc specified how to CREATE a backup and said nothing about who
  removes it. A create-without-a-matching-destroy rule has no natural point of failure, so it never
  produced a symptom until an external constraint made the accumulation visible.
- **Prevent:** when a convention writes files into a shipped tree, the same doc names the sweeper
  and a gate runs it. `tools/sweep_module_backups.ps1` now exists and `/release` Phase 2 fails unless
  it reports zero. `docs/reference/module-backup-sweep.md`.
- **Source:** 2026-09-01 module backup sweep.

### The obvious glob for a file convention matched 3% of the files it governs

Cleaning up `.bak` sidecars looks like a one-line `*.bak` glob. It matched **18 of 658**. The tools
that write them use dated, topic-tagged suffixes (260 `.bak-armoryloc`, 85 `.bak-guidremap`, 57
`.bak-preskel`), a shape the convention doc mentions in passing and `.gitignore` had already been
widened to `*.bak*` to handle, years of sidecars ago.
- **Why missed:** the canonical example in the doc is bare `.bak`, so that is the shape that comes
  to mind. The real distribution lived only in the filesystem.
- **Prevent:** before writing a matcher for a file convention, histogram the actual names on disk.
  One `Group-Object` over the extension would have shown 57 distinct suffixes in a second.
- **Source:** 2026-09-01 module backup sweep.

### A backup whose live sibling is gone is not a backup, it is the only copy

Sweeping every file with a backup suffix would have moved
`sk_spider_forest_c_geo.tpac.backup` out of the spider's mesh folder, which holds no `sk_spider_forest_c_geo.tpac`
and never did. The spider's `spider_skeleton` resource survived only in that file, as a June 2026
entry records. Two more files were in the same state.
- **Why missed:** "it has a backup extension" reads as "something else holds the real version". That
  is an assumption about a sibling file, and it is checkable in one line.
- **Prevent:** any bulk operation keyed on a naming convention should verify the thing the
  convention implies. The sweeper strips the suffix, tests for the live sibling, reports those
  separately, and aborts on `-Apply` if more turn up than expected.
- **Source:** 2026-09-01 module backup sweep.

### `Measure-Object` emits nothing for an empty pipeline, and StrictMode turns that into a crash

`($items | Measure-Object Bytes -Sum).Sum` works for every non-empty run and throws
`The property 'Sum' cannot be found on this object` when the collection is empty, because
Measure-Object returns no object at all rather than one with `Sum = 0`. Under `Set-StrictMode` that
is a terminating error. The sweeper hit it on its own success case: the clean-tree run, which is
exactly the run the release gate performs every time.
- **Why missed:** the empty case only becomes reachable after the tool has done its job once, so it
  cannot appear during development against a dirty tree.
- **Prevent:** for a tool whose whole purpose is to empty something, test the emptied state as a
  first-class case. Guard aggregates on `.Count`, not on the aggregate's own result.
- **Source:** 2026-09-01 module backup sweep.

### Cleaning the deployed copy while the source keeps redeploying it

The backup sweep emptied all three installed modules, verified zero remaining, and passed every
gate. Twenty minutes later nine sidecars were back in `<game>\Modules\TAOM\`, carrying their
ORIGINAL timestamps, which is the tell that they were copied rather than recreated. The source is
`Main/_Module/ModuleData/` in the repo: `TAOM.csproj`'s `CopyModule` target "recurses `_Module`
verbatim and deploys whatever it finds", its own comment, written directly above the guard that
already stops a `.vs` folder reaching the install. Two mechanisms were hiding the same nine files
in opposite directions: `.gitignore`'s `*.bak*` keeps them out of `git status`, and the build keeps
putting them back.
- **Why missed:** the task was framed as "clean the modules", and the modules are a place in the
  game install. Nobody asked what writes to that place.
- **Prevent:** before cleaning a deployed tree, find its deploy step and check whether the source
  carries the same garbage. A preserved mtime on a file you just deleted means copy, not create.
- **Source:** 2026-09-01 module backup sweep.

### Repeating the exact flaw you just diagnosed, one scan earlier

The sweep's headline finding was that a bare `*.bak` glob matches almost none of the sidecars our
tools write, because the dated `.bak-<topic>-<date>` form dominates. The same session had already
scanned the repo for backups using `\.bak\d*$`, reported "the repo is already clean", and put that
in the CHANGELOG. That regex has the identical blind spot: it matches `.bak` and `.bak2` and none
of the nine dated files sitting in `Main/_Module/ModuleData/`.
- **Why missed:** the repo scan happened first, as a quick precondition check, and was never
  revisited once the real suffix distribution was understood. An early cheap check gets grandfathered
  in as established fact.
- **Prevent:** when an investigation revises its understanding of a pattern, re-run the earlier
  checks that used the old one. Treat a precondition established before the key insight as
  provisional, not settled.
- **Source:** 2026-09-01 module backup sweep.


### Mirror a validator's PREDICATE across languages, never an equivalent-looking pattern

`Invoke-CommitMatrix.ps1` validated station labels with `^[A-Za-z0-9_.:-]+$`, documented as "the SAME
grammar" as `MemoryProbeReportFormatter.IsValidLabel`. It is not: in .NET regex `$` matches at the
end of the string *or immediately before a single trailing newline*, so `"B-menu\n"` passed the
PowerShell check and failed the C# one. The newline then injected a physical line break into
`stations.csv`, which any line-based reader sees as an extra row. The mirror also diverged the other
way: `char.IsLetterOrDigit` is Unicode-aware while `[A-Za-z0-9]` is not.
- **Why missed:** the regex encodes the same *intent* and reads as obviously equivalent. The
  divergence lives in anchor semantics nobody re-derives when writing a character class.
- **Prevent:** when a validator exists on both sides of a language boundary, port the predicate
  literally (`foreach char: IsLetterOrDigit or in the allowed set`), not a pattern that means the
  same thing to a human. Same family as the prior C#/Python integer-floor threshold drift: pin a
  boundary INPUT on both sides, and for validators include an input that is valid-but-for-one-
  trailing-control-character.
- **Source:** deep review of the memory-diagnostics changeset, 2026-09-01; RCA `docs/reviews/rca-memory-diagnostics-2026-09-01.md`.

### Check a name-family heuristic against the whole id inventory before it picks anything

`fix_upgrade_armour_regressions.family()` strips trailing tier and variant tokens so a troop steps up its own item family. The token list was written from the Armory ids in front of the author (Rhun, Dol Guldur, Dale, Gundabad) and never run over the rest. Rivendell and Lindon name their items `rivendell_helmet_archer_tier1_silver`; `tier1` and `silver` were not tokens, the family collapsed to the whole id, no candidate matched, and the fallback dressed two archer troops in the parent's cavalry helmet. The values were right, the identity was wrong, and the dry-run table showed only values.
- **Why missed:** the heuristic was judged on the ids it had been written from. Nothing counted how many live ids it failed to reduce, and the review table printed old and new VALUES, not whether old and new shared a family.
- **Prevent:** before a family or prefix heuristic is allowed to choose, run it over every id in every culture it will touch and print the ids it leaves unchanged; each one is either a token to add or a mesh with no family. Print the family of old and new side by side in the plan table, so a cross-family swap is visible before `--apply`.
- **Source:** deep review of #541, `docs/reviews/rca-troop-tier-ladders-2026-09-04.md`.

### A ratchet entry must pin the measured VALUE, and a gate that inspected nothing must fail
Two defects in one new validator, both found by the tooling-correctness agent with working
reproductions. (1) The baseline suppressed by identity (`slot|path`) and not by measurement, so
re-cutting a baselined audio clip from 4.11 s to 8.77 s kept the gate green: an exemption granted
for a specific measured state silently covered every future state of that file. (2) File discovery
was a glob and there was no floor on how much got inspected, so renaming three of four input files
took the run from 379 checks to 53 with no signal, and a structurally empty input reported
"OK". Pin the value the exemption was granted at and re-verify it every run; drive discovery off
the authoritative registration (here `project.mbproj`) rather than a glob; and make a
zero-measurement run a hard failure.
- **Why missed:** the gate was written to catch the bug that had just been fixed, so it was only
  ever tested against that bug. Every hole appears the moment the question changes from "does this
  catch my bug?" to "what input passes this check while still being broken?". `UPGRADE_INDEX_EMPTY`
  in `.claude/rules/moduledata-validation.md` had already recorded the zero-coverage half of this
  after the identical mistake elsewhere, and was not consulted when writing a new gate.
- **Prevent:** when adding a validator, write its tests as adversarial inputs BEFORE calling it
  done, and name each test for the false PASS it closes. Doing that here immediately caught a
  fourth defect: the new zero-coverage floor returned exit 2 before findings were printed, so a
  file whose every binding was a finding reported as "bad input" and hid them. Findings must take
  precedence over a coverage floor. Read the sibling gates' rules before writing a new one; this
  repo has already paid for most of these lessons.
- **Source:** docs/reviews/rca-dwarf-voices-2026-09-06.md (2026-09-06 deep review, 4 demonstrated false PASSes)

### Fixing a convergence bug in one solver means re-asking the question of its siblings
When a data-mutating tool computes a value from the value already on disk, it is only idempotent if
the computation is a fixed point. Fixing that in one function does not fix it in the function next to
it, and a test named `test_is_idempotent` can pass on a fixture that never triggers the drift.
- **Why missed:** `rebalance_template_power.py` shipped with `solve_flat` deliberately rewritten to
  converge from any starting value, after `gundabad_raiders_boss_party_template` oscillated between
  18 and 19 troops per stack on alternate runs. Its sibling `solve_band` was never re-examined. It is
  genuinely not a fixed point (feeding its output back as `shape` drifts the mins by one), and is safe
  in production only because `rewrite_text` always hands it a constant lookup table keyed on troop
  role. The existing test asserted the general property using numbers that happen not to expose it.
- **Prevent:** after fixing a fixed-point bug, run every sibling solver's output back through itself
  at production budgets and assert equality. Where a caller-side invariant is what makes an unsafe
  function safe, pin the INVARIANT (the shape never comes from the file) rather than the symptom, and
  add a test asserting the warning docstring still says so, so the warning cannot be tidied away.
  Related: a tool that skips work must not exit 0, or a harness reads "silently skipped N templates"
  as a clean run.
- **Source:** docs/reviews/rca-caravan-bandit-parity-2026-09-06.md findings 5 and 6.

### A number in prose is measured from the artifact it describes, with the definition the prose uses
Three counts shipped wrong in one commit and its issue: "218 value settings" (217; the regex that
produced it included the one `[SettingPropertyButton]`, which the test being described skips),
"18 tests deleted" (16; relayed from an exploration agent's report, never counted), and a doc table
that still said `default 14` fifteen lines above the table the same commit updated to 7. None changed
behaviour. All three passed five review agents; a sixth agent whose only job was re-deriving every
number from the committed files caught them in one pass.
- **Why missed:** each number was produced once, from a source other than the artifact the sentence
  described (a looser regex, a subagent, the section being rewritten rather than the whole file), and
  then copied into sibling artifacts, so the copies agreed with each other and looked verified.
- **Prevent:** before a count or a default goes into a CHANGELOG, doc, issue or commit message,
  measure it from the committed artifact using the same filter the code or test uses, and grep every
  artifact that will carry it for the OLD value. A subagent's number is a claim; count it yourself.
  When a review matters, add a numeric-claims agent whose brief is only "re-derive every number".
- **Source:** #559 deep-review second pass, 2026-09-11, `docs/reviews/rca-bandit-scaling-mcm-2026-09-11.md` findings 3 to 5.

### An absolute in prose (never, nothing, all, every) is a claim about every path; name the exception first
Two shipped in one doc: "on every real install the file was never read" (the old provider constructor
loaded it, and its one JSON-only field applied; only the six MCM-shadowed values were dead) and
"switching scaling off changes nothing about a campaign already in progress" (vanilla's 2-party
infestation minimum comes back live, so one-party camps stop counting; what holds is that nothing
deletes a party or culls a hideout). Both survived two six-agent passes; Codex found both by starting
from the engine and reading the prose last.
- **Why missed:** each sentence was written from one true finding and generalised to the whole
  mechanism. Every reviewer checked the sentence against the mechanism it named and nobody asked what
  else the word "never" or "nothing" was excluding.
- **Prevent:** before writing an absolute, list the paths it covers and check the one you did not
  test. If an exception exists, write the qualified sentence; "X is dead, Y still applies, Y is retired
  by decision" is longer and true.
- **Source:** #559 Codex pass, 2026-09-11, `docs/reviews/rca-bandit-scaling-mcm-2026-09-11.md` findings 8 and 10.

### A parser window is bounded by the element it parses, not by the next thing that usually follows
`scene_position` in `tools/add_map_villages.py` matched `<game_entity name="X"[^>]*>.*?<transform` under
`re.DOTALL`. Every entity in today's 12 MB scene carries a transform right after its tags, so the nine
villages resolved correctly and the tool shipped; an entity saved without one would have taken its
neighbour's coordinates silently.
- **Why missed:** the "missing entity" test used an entity absent from the whole snippet. The adjacent
  case, present but incomplete, was never written because the author reasoned from the file's observed
  shape rather than from what the regex permits.
- **Prevent:** cut the window first (`find("<game_entity", open_tag.end())` or the element's close
  tag), then search inside it. Pin with two tests: the element present without the field, followed by a
  neighbour that has it; and the field before a child that also has it.
- **Source:** #562 deep-review, 2026-09-11, `docs/reviews/rca-map-villages-tool-2026-09-11.md` finding 1.

### A repair tool's "nothing to do" is computed over every file it writes, and idempotency is tested with the secondary file broken
`add_map_villages.py --apply` planned its 12 loc rows from the ids missing in the master and returned
"already present" on that list alone, so a master-present/loc-missing state (a run that died on
language 7 of 12, a reverted file) was unrepairable by re-run while `--check` kept failing on it.
- **Why missed:** idempotency was tested per master id; the precedent tool had no secondary files, so
  the copied shape had no place for the question.
- **Prevent:** when a tool writes N files, derive each file's own to-do list from the full table and
  short-circuit only when all N are complete. Test it by breaking a secondary file on a scratch copy
  (`BANNERLORD_GAME_DIR` pointed at a copied module tree) and asserting the re-run writes exactly that
  file, with an honest per-file count in the summary.
- **Source:** #562 deep-review, 2026-09-11, `docs/reviews/rca-map-villages-tool-2026-09-11.md` findings 2 and 3.

### A worktree-sourced blob is whatever the worktree holds at commit time, not at the time you checked it

Three sessions in one tree. I ran `git status --porcelain` on two shared docs, saw them clean, edited
them, and minutes later committed them from the worktree through a temporary index. In between,
another session edited the same two files, so the pushed commit (`8948437d`) carries its hunks under my
message: the feature map's BanditManagement row and the balance chapter's settings count. Content
correct, attribution wrong, and a pushed commit cannot be re-cut.
- **Why missed:** the status check was read as a property of the file instead of the instant, and the
  temporary-index technique guards against the shared INDEX, not against the worktree moving under you.
- **Prevent:** `git add <path>` and `update-index --add <path>` stage the WHOLE worktree file, so a status
  check that predates the other session's edit proves nothing. Run `git diff -- <path>` immediately before
  staging and refuse if it shows a hunk you did not write; when a peer has hunks in the same file, build
  the blob yourself: `GIT_INDEX_FILE=<scratch> git read-tree HEAD`, then `update-index --cacheinfo` with a
  blob made from `git show HEAD:<path>` plus your own change (how the #558 CHANGELOG and language rows and
  the three #559 commits were built). This is the inverse of CLAUDE.md's "Never write a reconstructed
  shared file to DISK" row: reconstruct into the index, never the worktree. When it has already happened,
  the remedy is a CHANGELOG line naming the carried hunks.
- **Source:** 2026-09-11, the #558 documentation commit; relayed by the #559 session.

### When a change moves a number a file quotes, grep the file for the OLD LITERAL, not for the concept
#564 (2026-09-11) took the eight boss templates out of `rebalance_template_power.py`'s scope, 50
templates to 42. The edit was scoped by grepping the tool for `boss`, and every hit was fixed. Two
sentences survived saying "None of the 50 templates carries a hero", one in the tool's `troop_power`
docstring and one in its test class docstring, because neither contains the word `boss`: they quote
the total. The tool's tests assert behaviour, so they stayed green.
- **Why missed:** the grep that scoped the edit searched for the thing being removed, and a derived
  number does not mention the thing it was derived from. The diff-scoped review agents could not see a
  line the diff did not touch; the one agent briefed to read every number in the file found it.
- **Prevent:** after any change that moves a count, scope, threshold or version a file states, grep
  that file (and its tests and its README row) for the old value as a bare literal (`50`, `16 bandit`)
  and re-derive each hit. Same class as REVIEW-LOG 90 and 91, where unverified counts rode into prose.
- **Source:** #564 deep-review, `docs/reviews/rca-hideout-boss-fight-2026-09-11.md` finding 1.
- **Repeat (plan 012, 2026-09-24):** the change narrowed "every raise and lower of the loading
  window" in the feature doc and the registry, and left the same phrase in `feature-map.md:34` and
  in the class summary one paragraph above the paragraph it rewrote. The plan's file list scoped the
  edit, and neither place was on it. Grep the whole repo for the old phrase, not only the files a
  plan names. Source: `docs/reviews/rca-loading-window-trace-per-frame-2026-09-24.md` finding 1.

### A generator whose input its own next step rewrites must re-derive its plan from the rewritten state
`generate_starter_kit.py` read the donor ids out of the player-start rosters; `wire_starter_kit_rosters.py` then rewrote those rosters to the `starter_` ids, which the donor scan skipped. The first `--apply` and its idempotency check both ran before the wiring, so the second run was a genuine no-op at that moment and looked like proof. Once wired, a re-run planned 0 clones, and `--apply` would have emptied the crafting-pieces marker block (39 blades), every stylesheet marker block and every generated item file, while `--verify` reported no drift because it checked only the plan's own entries.
- **Why missed:** every unit test and the live proof captured the pre-wiring state of the input. Nothing asked what the tool sees after the pipeline's second step has run, and the documented maintenance workflow (re-run the generator, then the wiring tool) is exactly the sequence that walks into it. Found by the deep review's tooling-correctness agent running the tool dry against the already-wired repo.
- **Prevent:** when step B rewrites what step A reads, prove A's idempotency AFTER B has run (a fixture that has been through B, and a live dry run on the post-B state); map the rewritten ids back to their sources in place so the plan and its order come out identical; and make every writer refuse to drop ids it previously wrote unless an explicit `--allow-shrink` is given, so a run that cannot see its inputs cannot empty its outputs. `--verify` must check what is on disk against the plan in both directions.
- **Source:** #569 deep review, 2026-09-12, `docs/reviews/rca-starter-kit-2026-09-12.md` finding 1.

### A rule reused by a second consumer answers the second consumer's question, or it gets its own predicate
#581's kingdom armour overview borrowed two rules that had been written for other readers. The validator's `_ARMOUR_LADDER_EXEMPT` set answers "which cells may the gate judge"; the tool reused it only for its gate preview and left the exempt Ithilien ranger in the matrices and the pairwise list, where a light kit at level 51 filled Gondor's T10 cell and topped the executive summary's worst-pairs list five times as the loudest regression in the game. The curve alias table answers "which curve predicts this TROOP"; the ceilings reused it for "which curve statted this ITEM", and Umbar, which wears Harad's folder at a different protection modifier, lost two elite pieces from its re-slot reserve. Both numbers were internally consistent and the completeness pass read them as correct.
- **Why missed:** each reuse was a one-line convenience, the fixture had no culture wearing a foreign folder at a different modifier and no exempt troop, and the doc described the views as built, so a diff-scoped or doc-checking agent had nothing to disagree with. The tooling agent found both by running the tool per culture against the live install and reading the output as a user would.
- **Prevent:** when a rule is reused by a second consumer, write down the question the rule answers and the question the consumer asks; if they differ, the consumer gets its own predicate (`_ladder_records`, the item's own folder curve) and a test whose fixture makes the two answers differ. For any report, read the executive summary and one per-culture section of the live output before the numbers go into a doc.
- **Source:** #581 deep review, 2026-09-12, `docs/reviews/rca-kingdom-armour-2026-09-12.md` findings 1 and 2.
- **Recurred 2026-09-30 (#696, `docs/reviews/rca-keyforce-art-wiring-2026-09-29.md` Codex pass C1), on a loop:** `generate_enlistment_rosters.py` copies a donor's kit from its first battle roster, because an enlistee should wear one set somebody authored, and the new creature-rider filter read the mount inside that same loop. The copy question (one authored set) and the classify question (every set the engine can draw a slot from) differ, so a troop with a spider only in its second set stayed a donor, while the C# garrison filter written the same day walked every set. The filter now asks its own question of every battle set in the one model `parse_troops` builds, while the kit still takes the first set, and the fixture has a troop whose creature sits only in a later set.

### A spec that names external things is validated against them; a name that matches nothing is a finding
`tools/ranged_ladders.json` claims troop files by culture token (`files: ["rhun_new"]`). `validate_spec` proved the spec consistent with itself and with the Armory, and never with the `troops/` directory, so a `rhun` typo would have been a line with no troops: no rows in the report, nothing for the gate to compare, a clean-looking run (#582 deep review, tooling agent). The settlement-economy gate learned the same thing on 2026-08-14 (a spec culture owning no settlement is a finding) and it did not carry, because it was written down as a fact about settlements.
- **Why missed:** the validator was a pure function of the spec dict; the "unassigned troop" check covers the opposite direction only, and the shipped spec had no typo to show it.
- **Prevent:** every check that reads a spec of names takes the set of names that exist (`validate_spec(..., cultures=troop_file_cultures(md))`) and reports a claimed name with no referent. Same for a registry builder added to `taom_schema.build_registries`: time the validator with and without it, because the commit hook pays for it on every ModuleData commit (the launcher index cost 1.2 s parsing every item XML; a byte pre-filter made it 0.18 s).
- **Source:** `docs/reviews/rca-ranged-ladders-2026-09-12.md`
### A guard on a file is keyed on the invariant it protects, and a change that deletes data re-runs every guard keyed on that data
`generate_clan_heraldry.py` replaces a whole `<MBPartyTemplate>` from `clan_heraldry/<culture>.json`. Its 2026-08-17 guard stated the property ("the spec is behind the live file") and checked one instance of it (the spec would drop a troop id), because that was the failure in front of it: the Mordor spec lacked the 13 Black Numenorean ids. Every spec was also behind on counts (pre-2026-08-14 maxes of 2 to 4 against live 23 to 44), which the id check could not see and did not need to, since it fired first on every Mordor clan anyway. #584 removed those 13 ids from 13 of the 15 templates. Their live id sets then equalled the stale spec's, the guard went blind for them, and only the two house templates still tripped it. A guard that fires on every input for the wrong reason looks complete.
- **Why missed:** the tool was not in the changeset, so no per-file agent opened it; the data-flow agent found it by listing every writer of `taom_partyTemplates.xml` and dry-running the one whose refusal depended on the deleted data. The 2026-08-17 doc said "19 of 21 specs pass unaffected", which was true of the id check and false of the file.
- **Prevent:** write the guard's check as the property (here: the spec's max sum is not below the live template's, and it drops no id), not as the shape of the instance that motivated it, and give it a test whose fixture has the ids equal and the counts behind. When a change DELETES data, list every guard, refusal or test that keyed on that data and re-run it against the post-change state; a guard keyed on deleted data passes by construction. Now refuses 19 of 21 specs, `tools/tests/test_generate_clan_heraldry.py`.
- **Source:** #584 deep review, 2026-09-13, `docs/reviews/rca-black-numenorean-confinement-2026-09-13.md` finding 1.

### When two tools are said to share a rule, the shared symbol is not the claim: test the pair where the logic around it differs
#583's writer and the tier map both used `rebalance_armor.level_to_band`, and the map's docstring said the two "cannot disagree about a level". They agreed about the level and disagreed about which signal wins: the map kept an id keyword ahead of the wearer's band, the writer read the band first, so 682 of 1,861 worn items were labelled wrong in the report while the Armory was written right. The gate and the writer likewise shared the cap table but not the routing: items go to a cap by prefix and folder, the gate scaled a troop by its culture, and an Umbar noble in Black Numenorean plate read 29% higher than he was.
- **Why missed:** each pair had a genuinely shared symbol, and the sentence claiming agreement was written about that symbol. Neither test suite ran the two consumers on one fixture where the precedence or the routing around the shared symbol would give different answers, so nothing could fail.
- **Prevent:** when a doc or docstring says two tools cannot disagree, write the test that would make them disagree: one fixture, both consumers, an input chosen so the logic AROUND the shared symbol (precedence, routing, scaling granularity) is what decides. If the second consumer needs data the first has and it lacks (the validator had no item folders), add the data rather than approximating (culture for folder).
- **Source:** #583 deep review, 2026-09-13, `docs/reviews/rca-kingdom-cap-curve-2026-09-13.md` findings 1 and 2.

### A docs sweep for a changed value greps the old VALUE, not the new symbol
The war ram's Monster moved from `action_set="as_horse"` to `"as_war_ram"`. The "update all documentation" pass searched by the new names and by `act_horse_kick`, and reported done; seven docs still showed the ram on `as_horse` with nothing authored, two of them in `<!-- example file=... -->` blocks naming the live file.
- **Why missed:** a search written in the vocabulary of the new state cannot find text written in the old one. `check_handbook_attributes.py` validates marker attribute NAMES against the engine dump, not VALUES against the file a marker names, so it printed 0 findings.
- **Prevent:** before claiming a docs sweep is done, grep the literal old value (`attr="old"`, the old id, the old number) across `docs/`, `Main/` comments and the external modules' comments, and classify every hit as fixed, historical (marked superseded) or generic advice that is still true.
- **Source:** #618 deep review, 2026-09-18, `docs/reviews/rca-war-ram-headbutt-2026-09-18.md` finding F1.
- **Recurred 2026-09-22 (#636, `docs/reviews/rca-elk-2026-09-22.md` F8), four days later, on the next creature:** the old values `saddle_horse`, `noble_horse_southern` and `charger` were never grepped, and inserting 12 lines into the Armory's `SubModule.xml` silently shifted six line numbers the modding handbook cites. Add to the grep: every doc that cites a LINE NUMBER in a file you inserted lines into (`grep -rn "<file name>:[0-9]" docs/`).
- **Recurred again 2026-09-23 (#643, `docs/reviews/rca-elk-delta-2026-09-23.md` F2, F3, F12), the third time in five days, all on creature work:** removing the `IsAiControlledDecorator` level from four trees, the doc pass added a subsection to each creature doc and grepped nothing, so `elephant.md`'s tree diagram and the Phase 7 template in `creature-mount-authoring.md` (the doc `/new-creature-mount` reads first) kept prescribing the gate. The Completeness lens caught it all three times; the author never did, so a rule met only at review time is not reaching the author. The fix has to be mechanical: a check that lists every identifier a diff deletes from `*.cs` that no longer exists in code and greps `docs/` and `.claude/` for it (recommended as its own change). Until it exists, before writing "docs updated": `git diff -U0 -- '*.cs' | grep '^-'`, take every removed type, member or decorator name, and grep each.
- **Recurred 2026-09-30 (#696, `docs/reviews/rca-keyforce-art-wiring-2026-09-29.md` fix review R2), the fourth time, again on creature work, and on behaviour rather than an identifier:** the siege-gate fix left `docs/modding/file-catalogue.md` saying the gate checks a `siege` level, and the reviewed commits left `enlistment.md` and the generator's own header saying the cavalry donor pools mount mumakil and war elephants after `drop_creature_riders` had removed those riders. The Completeness and Standards lenses caught both. A rename grep would not have: nothing was renamed. Grep the tool's or gate's name (`CustomBattleSceneLiveDataTests`, `drop_creature_riders`) and the old claim's words (`siege` level, `mumakil`) across `docs/` and the tool's own strings, and read every description of the behaviour you changed.

### Verify a re-serialised binary against the original bytes, not the fields its own library reads back
`wire_anim_master_clip.ps1` re-saves a Kit-written clip tpac through TpacTool and verified the result by reading its fields back through TpacTool. The file came back 48 bytes shorter: the item version word 6 became 5 and the Kit's dependency tail (the master's GUID) was gone. The field read-back showed only the two intended changes.
- **Why missed:** a round trip through one parser cannot see what that parser does not model.
- **Prevent:** after any re-serialisation of a file another tool wrote, compare size and a byte diff against the original, and explain every difference before trusting it. Here each was then measured closed against shipping data (68 clips at version 5 and 48 without the tail all play in game) and written into the tool's docstring.
- **Source:** #618, 2026-09-18, `docs/reviews/rca-war-ram-headbutt-2026-09-18.md` finding F7.

### Count a scripted attack by a unique blow fingerprint; a landed blow never proves its animation played
`[BlowDiag]` lines carry only `attackerIdx`, and the war ram's attack task applies damage in the same tick it plays
the action. The ram's `AttackBlowMagnitude` (35) is the only such constant in `Main/`, so `mag=35 missile=False` counted
every head-butt (1,300 in one test, 1,005 in the next) and, grouped by attacker and second, the victims per butt.
- **Why missed:** "it fired" and "it played" were read as the same fact; the head never dropped in 2,305 firings.
- **Prevent:** before reading a count, grep the source for the constant to prove the fingerprint is unique. A log keeps
  growing while the battle runs, so rerun every count on the same snapshot before comparing two of them. Attribute an
  engine warning by its timestamp against the edit and import times: `rgl_log_<pid>.txt` accumulates a whole session.
- **Source:** #618, 2026-09-18 (`docs/features/war-ram.md` "Verifying from the logs").

### Before an in-game test, prove the running process loaded the change
`dotnet test ... -p:DisableModuleCopy=true` builds without deploying, and a game started before the deploy keeps the
old DLL. On 2026-09-18 the check was three facts: the deployed `TAOM.dll` contains the new string (a UTF-16 search for
`act_war_ram_butt`), the game process started after the DLL's write time (15:06:44 against 15:06:35), and every
on-disk tpac edit predates a Kit load (the Kit re-cooks a changed package's `.rdc` on load).
- **Why missed:** nothing missed yet; without it the ram would have kept its old kick and read as a failed clip.
- **Prevent:** run the three checks before asking for an in-game test, and say which build the test will run.
- **Source:** #618, 2026-09-18.

### `r.pos += r.take(...)` drops the advance that `take` itself makes
A tpac header parser skipped each item's metadata with `r.pos += r.take("<Q")`. Python evaluates the attribute on the
left of an augmented assignment before it calls the right side, so the stored position was the old one plus the
length: the 8 bytes `take` had just consumed were lost and every later field read shifted. The unit tests over a
synthetic package failed on their first run; the scratch prototype had used a local variable and never showed it.
- **Why missed:** the line reads as "skip the length-prefixed block", and nothing about it looks order-dependent.
- **Prevent:** read a length into a local first (`n = r.take(...)`, then `r.pos += n`); never put a call that moves
  a cursor on the right of an augmented assignment to that same cursor. Better still, reuse the tested container code:
  `tools/tpac_clone_metamesh.py`'s `parse` and `serialize` round-trip a real package byte for byte, and the new tool
  moved onto them the same day instead of carrying another tpac parser in `tools/`.
- **Source:** `tools/skeleton_hit_capsules.py`, `tools/tests/test_skeleton_hit_capsules.py` (2026-09-18).

### Moving a file out of a module does not remove it from installs: rename what a stale copy would still answer to (#627, 2026-09-19)
The howdah prefab moved from `Main/_Module/Prefabs/` to `LOTRLOME_Armory/Prefabs` under the same name. The repo and the dev install were cleaned, but every release from v2.0.22 to v2.0.30 had shipped `Modules/TAOM/Prefabs/taom_howdah_agent.xml`, an in-place update keeps it, and the release channel folder is itself updated in place. Players would load two prefabs of one name, and which one the engine instantiates is native and undefined.
- **Why missed:** "the deploy never deletes" was already a lesson (above), but it was read as a dev-machine fact. The move checked the dev install and not the installs players already have.
- **Prevent:** when a file leaves a module and something is looked up by its name (a prefab, a string id, an XML id), rename the identifier so a stale copy is dead data, and pin the name the code asks for in a test. Deletion steps in the packager cannot reach installs already in players' hands.
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md`, #627.

### A gate's hook trigger must cover every file kind its scope names (#626, 2026-09-19)
`SKILL_TEMPLATE_MISMATCH` judges every XML and XSLT file of the repo module, `lords.xslt` included
(364 of its 1,528 templated blocks), and its docs said the commit hook ran it. The hook ran the
validator only when a commit staged `Main/_Module/ModuleData/*.xml`, so a commit touching only
`lords.xslt` ran nothing.
- **Why missed:** `CommitGateCoverageTests` pins the hook's `--code` list against the validator's codes,
  which is one of the two statements of what a gate covers. The other, the path pattern that decides
  whether the hook runs at all, has no test and nobody read it when the new code's scope went wider.
- **Prevent:** when a gate's scope gains a file kind, read the hook's trigger pattern in the same
  change and widen it, and run the pattern against one path of each kind. The trigger was widened to
  `*.xml|*.xslt` with #626.
- **Source:** `docs/reviews/rca-skill-template-parity-2026-09-19.md` finding 3.

### Re-enabled parked code is new code: review the path the flag switches on, not the flag (#627, 2026-09-19)
Howdah crew spawn sat behind a commented-out call from June to September. Turning it back on was a one-line change; the path behind it had drifted (the crew's formation comments still said HorseArcher, the rider had been Cavalry since June 29), carried a port deviation that booked crew deaths as the rider's (see adapters-taleworlds-api.md), and missed vanilla spawn parity. A seven-lens delta review found one HIGH and a dozen LOW in code that "already worked in June".
- **Why missed:** "re-enable X" reads as a toggle, and the June code had once run, which read as proof.
- **Prevent:** when a parked path comes back, review it as if newly written: trace it end to end against today's data and engine, and compare it with the reference it was ported from. Also: a validator described as read-only may write (`audit_armory_refs.py` rewrites `docs/audits/armory-ref-audit.md` on every run); re-run such a tool just before staging its output.
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md` (delta addendum), #627.

### `ReadAllText` strips the BOM, so a "keep the BOM if present" check on its result can never fire
A one-number edit to `docs/reviews/LESSONS-LEARNED.md` was made with PowerShell `[IO.File]::ReadAllText` then `WriteAllText(..., new UTF8Encoding($raw.StartsWith([char]0xFEFF)))`. `ReadAllText` detects the BOM and removes it from the string it returns, so `StartsWith(0xFEFF)` was always false and the write dropped the file's `EF BB BF`, a hunk nobody asked for in a file two sessions were editing.
- **Why missed:** the check read as a preservation guard and was never run against a file known to have a BOM; its input had already lost the thing it was testing for.
- **Prevent:** decide the BOM from bytes (`[IO.File]::ReadAllBytes(p)[0..2]`), or edit with the Edit tool, which keeps the file's encoding. After any scripted rewrite of a tracked file, `git diff --stat` it: a line-1 hunk you did not intend is the tell.
- **Source:** `docs/reviews/rca-shield-rethrow-stack-2026-09-22.md` deep review finding 4.

### `\b` is not a separator in snake_case: `\bao\b` never matches `elk_m_ao`
`convert_tripo_prop_textures.py` found its AO map by `\bao\b`. `_` is a word character, so there is no boundary between `m_` and `ao` and a map named `Elk_M_AO.tga` was skipped; the converter then used a constant 1.0 and said so in one line. The throne's bake staging names its map plain `ao.png`, which matched, so no shipped texture lost its AO; the Animalia packs (#646) would have.
- **Why missed:** the pattern was written against the one staging layout it first met, and the fallback to a constant is quiet by design.
- **Prevent:** match a token inside snake_case names with explicit separators, `(^|[^a-z])ao([^a-z]|$)`, and try every role pattern against the real file names of a new source before the run (the converter prints `maps found`: read it).
- **Source:** `tools/oneoff/convert_tripo_prop_textures.py` (fixed 2026-09-23), `docs/features/animalia-elk-moose.md` "Textures".

### PowerShell variable names are case-insensitive: `$M` and `$m` are the same variable
A two-run PowerShell line kept the bone-map path in `$M` and then set `$m` to the moose output folder. The second Blender run was handed the folder as `--map` and failed with `Permission denied` on opening it; the first run, made before the reassignment, was fine.
- **Why missed:** the names look distinct to anyone reading them with Bash or Python habits.
- **Prevent:** in PowerShell, give variables names that differ by more than case (`$mapPath`, `$mooseOut`). The commonest shape is a lookup table named in capitals and its loop variable in lower case: it struck again the same afternoon, after this lesson was written, when `$role = $PLAN[...]` in `gen_animalia_anim_clips.ps1` overwrote the `$ROLE` template table and the next `$ROLE[$r]` threw a null-index error. Name the table for what it holds (`$TEMPLATE_OF`) and the item for what it is (`$clipRole`).
- **Source:** #646 moose reskin run and `tools/gen_animalia_anim_clips.ps1`, 2026-09-23.

### A Fab pack's first skeletal mesh on a skeleton may be a fur shell, not the body
`ue_export_cave_troll.py` gave each clip the first SkeletalMesh bound to its skeleton as the preview mesh that carries the rig into the FBX. The Animalia packs list `Fur/Elk_M_FurBase` (a GFur shell) before `Meshes/Elk_M`, so every clip would have shipped the fur shell. The cave troll pack had one mesh, so the rule had never been tested.
- **Why missed:** a single-mesh pack makes "first" and "right" the same.
- **Prevent:** prefer the mesh named after the skeleton (`Elk_M_Skeleton` picks `Elk_M`), fall back to the first; after an export, grep one clip FBX for the fur shell's name.
- **Source:** `tools/oneoff/ue_export_cave_troll.py` `_mesh_for_skeleton` (2026-09-23).

### A PreToolUse gate's decision counts only under `hookSpecificOutput`; prove a gate live (#647, 2026-09-23)
Nine TAOM gates printed `{"permissionDecision": "deny", ...}` at the top level of their JSON, and Claude Code ignores that form, so no deny or ask they returned was ever honoured: the destructive-git prompt, `/freeze`, the commit-label, CHANGELOG, ModuleData and doc-drift gates. A debug dump showed the label gate returning a deny in 0.25 s while the commit ran.
- **Why missed:** `harness-facts.md` stated the top-level form as the contract, and `tools/test_hooks.sh` judged a decision by matching the text `"permissionDecision":"deny"`, which the nested form contains too. Every test ran a gate through bash; none ran a tool call through the harness. The hooks catalog's "Hard-blocks" lines described the source, not an observed refusal.
- **Prevent:** print `{"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":...,"permissionDecisionReason":...}}` or exit 2. `test_hooks.sh` 5c fails the top-level form statically, and section 4 reads decisions the way the harness does. A gate is done when a live tool call it must stop has been shown refused (`hook-authoring.md` "Prove a gate live").
- **Source:** `docs/reviews/rca-adr011-batch1-2026-09-23.md` F1.

### Hook Python reads stdin in the ANSI code page: one character outside it blinded every gate (#647, 2026-09-23)
On Windows a piped stdin and stdout default to cp1252. A command holding a character outside it made the hooks' extraction `print(command)` raise inside `except: pass`, the command came back empty, and each gate treated it as nothing to check. With the old `_pybin.sh`, `NOTE=→ git push --force origin bannerlord-1.4.5` passed the force-push block.
- **Why missed:** every test payload was ASCII, and the bare `except` turned an encoding error into the gate's "not my command" path, which is silent by design.
- **Prevent:** `_pybin.sh` exports `PYTHONIOENCODING=utf-8` for every hook that sources it. Test a gate with a non-ASCII command as raw and as escaped JSON; a new gate copies those cases.
- **Source:** `docs/reviews/rca-adr011-batch1-2026-09-23.md` F2.

### A CI step covers only the branches its workflow's `on:` block names (#647, 2026-09-23)
The context-budget step went into `build.yml`'s validate job, which runs only for pushes and pull requests to `bannerlord-1.4.5`, while the work lands on `bannerlord-1.5.x`. The ADR said the gate "fails CI for every committer".
- **Why missed:** the step was added to a job that already existed, and the workflow's triggers were never read.
- **Prevent:** before claiming CI checks something, read the workflow's `on:` block and name the branches it covers. A gate meant for every committer gets a workflow with no branch filter (`.github/workflows/doc-budget.yml`).
- **Source:** `docs/reviews/rca-adr011-batch1-2026-09-23.md` F6.

### Read a shell command, Markdown or YAML with its parser, not a line regex (#647, 2026-09-23)
Three gates approximated a language with regexes and each broke on valid input. The commit gate missed `$'...'` quoting, attached `-m"..."` and concatenated words, and took option-shaped prose inside a message for a real option. The import scan closed a four-backtick fence on a three-backtick line and read a code span across lines as prose. The budget took a rule with unparseable frontmatter for path-scoped.
- **Why missed:** each regex matched the forms seen so far, and every test used those forms.
- **Prevent:** tokenize shell with `shlex` (decode `$'...'` first, split at `;`, `&&`, `|` and unquoted newlines) and read each command's own options; scan Markdown by its documented rules (fence character and length, spans across lines inside a paragraph); parse YAML with `yaml.safe_load`. Test the unusual forms the language allows, not only the usual ones.
- **Source:** `docs/reviews/rca-adr011-batch1-2026-09-23.md` C2 to C6.

### A timeout check that picks hooks by what they launch misses the one slow for another reason (#647, 2026-09-23)
`check-claude-files-tracked.sh` asked git two or three times per file, took 6 s against its 5 s registration, and was killed on every commit, which reads as a pass. `test_hooks.sh` check 3 times only hooks that launch a `tools/*.py`, so it never looked at this one: the 2026-08-31 "measure the slow path" lesson, missed a second time by how the check chose its hooks.
- **Why missed:** the check discovered hooks by their external tool, not by being a gate.
- **Prevent:** check 4b times every PreToolUse gate on a commit payload against the real repo and fails at 80% of its registration. Query git once for all files, never once per file.
- **Source:** `docs/reviews/rca-adr011-batch1-2026-09-23.md` C1.

### A hand edit to live data is done when its replay script, snapshot and ledger say the same (#646, 2026-09-23)
Mike resized the moose to 150 by hand in the live Armory; `tools/apply_animalia_armory.py`, the ledger's reinstall
recipe, still wrote 100, and its verification step ran no size test, so a reinstall would have reverted the moose
silently with a 1.5x reach left on a 1.0x body. The same evening's Animalia sets and antler actions never reached the
in-repo snapshot whose README is the restore path.
- **Why missed:** the live edit was the visible deliverable; the replay script and the snapshot are read only after
  a loss, so nothing failed while they drifted.
- **Prevent:** when you edit live Armory or TAOM_Map data by hand, update in the same change the script that replays
  it, the ledger's redo steps (with a test filter that covers the edited value) and, for a file under
  `docs/reference/lotrlome-armory-snapshot/`, the snapshot copy.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` rows 1 and 2.
- **Recurred 2026-10-15 (#794), from a script rather than a hand edit:** the WildMesh writer added 15 sets to the
  live `action_sets.xml` and the snapshot stayed byte-identical to the pre-change backup. The writer's parity test
  now fails when the snapshot lacks the writer's sets, so the next drift is a red test, not a review finding
  ([rca](../rca-wildmesh-mounts-2026-10-15.md) row 8).

### A new live-data writer copies the newest sibling's guards and ships a synthetic-tree test (#646, 2026-09-23)
`apply_animalia_armory.py`, `gen_animalia_anim_clips.ps1` and `wire_anim_master_skeletons.ps1` all wrote the live
Armory with no check for a running game or Kit (a Kit save rewrites what it loaded); the Armory writer's fifth step
sat outside its dry-run envelope, so the documented dry run crashed on a fresh Armory and a failing step wrote the
other four first; the clip generator had no read-only verify mode; none had a test. Every one of those guards already
existed in a sibling (`skeleton_hit_capsules.py`, `gen_troll_anim_clips.ps1 -Verify`).
- **Why missed:** each script was written for one run on this machine, and a first run on known-good input exercises
  none of the failure paths.
- **Prevent:** a tool that writes a live module refuses while Bannerlord or the Kit runs (`_gamedir.game_or_kit_running`),
  computes and parses every edit before writing any, and offers a read-only verify mode. A Python writer lands with a
  synthetic-tree test of its dry run and its refusal paths; the repo has no PowerShell test harness, so a PowerShell
  writer's refusal paths are proven by runs on a scratch copy, recorded in its review.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` rows 7 to 11.
- **Recurred 2026-10-15 (#794):** the WildMesh writer had the guard and a synthetic-tree test, but not the sibling's
  refusal cases, and one of them was a HIGH; see "Port the sibling tool's refusal tests before writing its code"
  below. Since 2026-10-15 the repo has PowerShell function tests too: `test_gen_animalia_anim_clips.py` lifts a
  function out with the AST, as `test_gen_troll_anim_clips.py` does.

### A fix that removes a parameter removes what it rejected: name the rejection first (#646, 2026-09-23)
The first review's tooling round removed `wire_anim_master_skeletons.ps1`'s `-BoneCount` parameter as a nuisance
("a mixed-rig folder had no way to get that right") and read each master's own bone count instead. The parameter had
been the script's only rig check: an EMPTY master of another rig found no patch offset and failed. Afterwards any
EMPTY master could be re-pointed at `horse_skeleton`, and the live warg folder held one (`Warg_Taunt2_geo.tpac`, 50
bones). The convergence pass and every re-run used the elk folder, one rig, where the change is invisible.
- **Why missed:** the fix was judged on the input it was written for; nobody asked what the removed value refused.
- **Prevent:** before deleting a parameter, a check or a flag in a fix, write down what input it made the tool reject,
  and run the fixed tool on such an input (here a mixed folder: warg, elephant or chariot animations). The tooling
  lens asks this of every removal.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` "Final review", finding F1.

### A consumer of a JSON report rejects its error records, not only its missing keys (#646, 2026-09-23)
`measure_animalia_clips.py` stores a clip that failed as `{"error": ...}` so the rest still measure, and its `.DONE`
said "ok" unless the whole run failed. `gen_animalia_anim_clips.ps1` checked only for a missing key; PowerShell reads
an error record's absent `loop_displacement_m` and `plants_sorted` as `$null`, and `[float]$null` is 0, so a failed
measurement would have been written into the live Armory as a gait that covers no ground, with every check passing.
- **Why missed:** the committed measurements are clean, so the path never ran; a null check reads as validation.
- **Prevent:** a tool that consumes another tool's report validates each record's meaning (a loop above 0, enough
  plants, a fraction inside its range, no error key) before use, and a producer's completion flag fails when any
  record failed. Prove it with a deliberately broken report.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` "Final review", finding F4.

### A live-data edit that needs new code changes the installed game when it is written (#646, 2026-09-23)
Moving the sizes onto the Monsters edited the live Armory at once (the items to the placeholder 100), while the code
that reads the new attribute waited for a deploy. The installed `TAOM.dll` had no size pass and still baked the old
reach, so every in-game check in between would have read 1.0x bodies with 1.5x reach; and HEAD's committed tests
(`ElkConfigTests`, `AnimaliaMountWiringTests`) failed against the live install until the new tests were committed.
Another session recorded those two failures in its own commit.
- **Why missed:** the "Unversioned modules" trap is about a reinstall reverting a live edit; here the live edit ran
  ahead of the code instead, and nothing ties a live edit to the deploy it depends on.
- **Prevent:** when a live edit depends on unshipped code, say so in the feature doc's state line ("smokes only after
  a deploy"), and commit the code, the tests that read the live data and the ledger together, so HEAD is never red
  against the live install.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` "Final review", finding F5.

### A release blocker goes in the /release pre-flight, not only in a feature doc (#646, 2026-09-23)
Mike kept the Custom-Battle test riders visible until release (D1), and the blocker was written in the feature doc,
the workflow doc and the CHANGELOG, none of which `/release` reads.
- **Why missed:** writing it down felt like tracking it.
- **Prevent:** a "must happen before a release" item becomes a mechanical pre-flight line in
  `.claude/skills/release/SKILL.md` (here `git grep -l taom_test_ -- Main/_Module` prints nothing).
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` "Final review", finding F7.

### A fixed-name backup overwrites the last one: backups are timestamped and write-once (2026-09-24)
`tools/patch_dwarf_action_parity.py` backed up the live Armory `action_sets.xml` to `action_sets.xml.bak`, a name an
earlier run had already used (reviews list it as far back as 2026-08-28), so the hill troll run replaced that older
backup and whatever state it held is gone. The run's own timestamped backup from the race tool kept the current state.
- **Why missed:** the tool dates from the first dwarf parity fix, before write-once backups became the convention
  (`.claude/rules/moduledata-validation.md`), and nobody re-read its write path since.
- **Prevent:** every writer names its backup `<file>.bak-<topic>-<timestamp>` and refuses to overwrite one; when
  reusing an older tool on a live file, read its backup line before `--apply`.
- **Source:** `tools/patch_dwarf_action_parity.py` (fixed 2026-09-24), `docs/reference/lotrlome-hill-troll-changes.md`.
### An advisory hook's output must reach Claude: test the channel, not the text (plan 008, 2026-09-24)
Plan 008 taught `notify-test-results.sh` to print `PASSED WITH SKIPS` for a gate that had skipped 335 of 368 tests. The banner went to stderr from a hook that exits 0, which Claude Code sends to the debug log only, so no agent ever saw it. The hooks catalog and the CHANGELOG described it as visible.
- **Why missed:** the plan specified stderr, and `hook-authoring.md:128` still advises "write to stderr for an advisory hook", which contradicts `harness-facts.md` "Visibility". `tools/test_hooks.sh` 7c captured stderr with `2>&1 >/dev/null` and matched the text, which proves the string and not its delivery. This repeats #647, where gates printed a decision format the harness ignores.
- **Prevent:** before writing an advisory hook, pick its channel from `harness-facts.md` "Visibility" and name it in the catalog row. For a PostToolUse hook, stderr with exit 0 reaches no one. A test pins what the harness reads (the JSON on stdout, or the exit code), and the first live tool call that should show the output is checked in the transcript. A doc says "shown" only after that check.
- **Again 2026-09-29:** `check-polearm-shield-parity.sh` had sent its FAIL block to stderr on exit 0
  since 2026-08-20, and muted each report, so a real troop defect was never seen; `notify-csharp-edit.sh`
  printed to the same place. The polearm report now travels as PostToolUse `additionalContext`
  (proven live), the notifier is gone, and `tools/test_hooks.sh` 7k fails any PostToolUse hook that
  writes to stderr without an exit 2. A mute written while a report went nowhere is renamed away,
  or it keeps the old silence.
- **Source:** `docs/reviews/rca-binding-gate-no-silent-skips-2026-09-24.md` F1;
  `docs/reviews/rca-ecc-adoption-2026-09-29.md`.

### A change to how a gate behaves updates every doc that runs or reads it (plan 008, 2026-09-24)
Plan 008 changed the binding gate's command and added two red forms. Three consumers were left behind. `reflection-sites.md` still gave the old command, because the sweep grepped only the `TestCategory=BindingVerification"` spelling. The skill's triage line still said "a red gate is a real finding, one of three classes". The skill claimed "every gate test" goes Inconclusive without the game, while the executor's own log showed 33 of 368 passing.
- **Why missed:** each claim was checked against the diff, not against the files that consume the gate or the run that measured it.
- **Prevent:** grep for the command's stem (`BindingVerification`, the test class names) rather than one filter spelling. When a change adds a failure message, update the table that tells an agent how to read a failure. Before writing a quantifier ("every", "all", "never") about a gate, check it against the measured counts in the run log.
- **Source:** `docs/reviews/rca-binding-gate-no-silent-skips-2026-09-24.md` F4, F5, F7.

### A whole-file revert reverts every fix in the file: re-record each finding it touched (plan 008, 2026-09-25)
Mike chose to drop plan 008's skip banner, and the commit restored `notify-test-results.sh` byte for byte to its state before the plan. The records then said only F11 lapsed. The same revert also undid F2 (the all-skipped normal-verbosity case), the convergence fix D1, and F1's correction to the hook header, which went back to "summarize dotnet test results prominently" beside a catalog row saying nobody sees the output. The same records called the CI `if:` "still open", while #652's Decisions section, written before the commit, called it moot.
- **Why missed:** the resolution was written from the decision's headline ("drop the banner") and from the session's memory of the answers, not from the list of findings the file carried or from the issue where the decisions were written down.
- **Prevent:** before writing the resolution of a revert, run `git log` on each reverted file since the target revision and list every finding those commits fixed; mark each one lapsed or kept. Copy each maintainer decision from the record where it was made (the issue or the question's answer), and record every decision, including a port.
- **Source:** `docs/reviews/rca-binding-gate-no-silent-skips-decisions-2026-09-24.md` R3, R4, R6.
### Run a documented recipe for an opt-in build mode as written, restore included (plan 010, 2026-09-24)
`.ai/verification.md` told a reviewer without the game to "add `-p:TaomGameRefs=RefAsm` to build" after its usual `dotnet restore TAOM.sln`. The BUTR packages are `PackageDownload` items that exist only in RefAsm mode, so that restore fetched nothing and the `--no-restore` build stopped at an error that said "Restore first". The unfiltered test row would then have run the `RequiresGame` tests on stubs, and on a machine with the game the environment variables mix real module DLLs in.
- **Why missed:** the executor replayed the CI commands, which build without `--no-restore`, and never ran the reviewer recipe; the plan's `NOGAME` prefix lived only in the plan.
- **Prevent:** when a property gates restore-time items (`PackageDownload`, `PackageReference`), the doc puts it on the restore too, and the recipe is run once from a clean `obj` exactly as written before the doc lands. An error message names the step that fixes it, never the step that just failed.
- **Source:** `docs/reviews/rca-ci-on-hosted-windows-2026-09-24.md` F5.

### A CHANGELOG diff that removes a `###` heading replaced an entry: insert above it instead (plan 010, 2026-09-24)
The commit applying plan 010's maintainer decisions wrote its heading over `### fix(ci): v2.0.30 - convergence fixes for plan 010`, so the previous commit's three bullets read as the new commit's work. The report's own "Other checks" line called it a "new entry". Five of six review lenses caught it; the executor's checks did not, because they proved the decisions, not the record.
- **Why missed:** the entry was edited in place at the top of the day's section, and the diff was never read back for removed lines.
- **Prevent:** before committing a CHANGELOG edit, `git diff -- CHANGELOG.md | grep '^-###'` prints nothing unless the commit deliberately merges or renames an entry and says so in its body.
- **Source:** `docs/reviews/rca-ci-on-hosted-windows-decisions-2026-09-24.md` C1.

### A decision applied to a tool's output is also applied to the tool's input, with its conditions (plan 010, 2026-09-24)
D45 moved a `RequiresGame` attribute by hand, but the tagger manifest that generated it (`scratch/010/manifest.txt:142`) kept the class row, and the report told the next executor to re-run that tagger on the merged tree: the class tag would have come back with both CI steps green. The same commit dropped decision 44's condition (the 1.4.5 port re-checks SandBoxCore against 1.4.8) from every branch record.
- **Why missed:** the executor verified each outcome where it lands (the test run, the reference snapshots). The manifest lives outside the repo, so no diff showed it, and the D44 row recorded the proof but not the condition.
- **Prevent:** when a hand edit changes something a script generated, update the script's input in the same step, or name the input and its new row in the record that tells someone to re-run the script. Copy every condition from a decision row into the branch's report next to its outcome.
- **Source:** `docs/reviews/rca-ci-on-hosted-windows-decisions-2026-09-24.md` C3, C4.
### Renaming a convention or deleting a log line: grep the review harness and the tools for the old text (plan 009, 2026-09-24)
Plan 009 replaced every `_harmony.PatchCategory("X")` with `TryPatchCategory("X")` and collapsed nine catch blocks. The Data Flow lens (`lenses/5-data-flow.md`) and the Harmony lesson still told reviewers to grep for the old spelling and flag its absence HIGH, so every later patch review would raise a false HIGH. `tools/triage_battle_load.py` and `battle-load-diagnostics.md` still sent triagers to the deleted "Patch43 diagnostics failed to apply" warning.
- **Why missed:** the plan's maintenance notes named the one rule line it knew about; nobody grepped `.claude/`, `docs/reviews/lessons/` and `tools/` for the old text, and no build or test reads them.
- **Prevent:** when a change renames a call convention or deletes a log message, grep the whole repo for the old literal (code, `.claude/`, `docs/reviews/lessons/`, `tools/`, `plans/`, feature docs) and update every consumer that acts on it in the same change; list the rest as follow-ups.
- **Source:** `docs/reviews/rca-guarded-patch-category-apply-2026-09-24.md` findings 4 and 5.
### A change's sweep has two halves: readers of what changed, and text that states it (plan 007, 2026-09-24)
The plan 007 decisions commit renamed a local (`alreadyShielded` to `alreadySeen`), added a class to `Dependencies/Foundation/` and wrote a "reword when plan 006 lands" list. Its sweep grepped for code that reads the old log format and the removed `ShieldedCount` (both clean) and stopped. A test comment kept the old local's name, two docs kept the folder's old class count (18, now 19), and the reword list missed two lines on the same branch that make the same claim (the review fix found one; its convergence pass found the other, a past-tense "preserved the stack" the fix's search terms did not match). Two of the three repeat lessons above ("After a whole-word identifier rename sweep", "When a change alters what an artifact CONTAINS").
- **Why missed:** "who reads this?" was answered; "what text describes this?" was never asked. A reword list written from memory of the decision covers the files the decision touched, not every file that states the claim.
- **Prevent:** before the commit, `git grep -n <old identifier>` over the whole repo for every rename, comments included; `git grep -n -e "<N> classes" -e "<N>-class"` (or the folder name) for every file added to or removed from a folder a doc counts; and build any "reword when X lands" list by grepping the claim's own words with every inflection (here `git grep -n -i -E "preserv[a-z]* (the|its) stack|stack preservation|fallback path"`) across `docs/`, `CHANGELOG.md` and the code comments, then read every hit and list each one that states the claim.
- **Source:** `docs/reviews/rca-patchshield-skip-callback-shims-decisions-2026-09-24.md` findings 1, 3 and 4.
### A test oracle must not sit downstream of anything the code under test can swap out (plan 013, 2026-09-24)
`tools/test_hooks.sh` 4c proved "this hook starts no Python" by counting starts of a fake interpreter pinned through `TAOM_PYBIN`. `_pybin.sh` probes the pin under a 0.8 s timeout and silently falls back to the real `python` when it misses, which counts nothing. Under load the check read 0 starts and blamed a prefilter byte-identical to seven that passed; the same fallback could pass a hook that does start Python. The builder saw the false failure, reran, got green, and did not record it.
- **Why missed:** the counter was designed without reading the resolver's fallback, and its premise check ran once, before the rows, so it could not see a later probe miss. A zero count looks exactly like success (repeat of "A zero you did not prove is not a zero", above).
- **Prevent:** observe the decision itself, not a side effect behind a timed or fallible step: 4c reads a `bash -x` trace for the `source` of `_pybin.sh`. When a test flakes once, find the mechanism before rerunning; a green rerun is not evidence the red one was noise.
- **Source:** `docs/reviews/rca-bash-hook-prefilter-2026-09-24.md` F1.

### An early exit moves every existing test off the path behind it: re-point the payloads and give each filter arm a row (plan 013, 2026-09-24)
After the prefilter landed, none of section 4's contract payloads held `git`, `dotnet` or `build.ps1`, so the exit-code and JSON contract stopped at every Bash hook's first line, and nine hooks had no committed check on their parse path. 4c's positive rows also covered one arm of `suggest-compact.sh`'s three-arm filter. A planted `exit 3` after the `source` and a deleted filter arm both kept the suite green.
- **Why missed:** the plan listed section 4 as "must stay green" and it did; nobody asked which path its payloads now reached. Rows were chosen per event, not per filter arm.
- **Prevent:** when a change adds a fast path, list which existing tests now take it and add a payload that reaches the slow path. Give every alternative of a filter its own trigger row, and prove each row by deleting the arm it covers.
- **Source:** `docs/reviews/rca-bash-hook-prefilter-2026-09-24.md` F2, F3.

### State a payload premise as the producer's behaviour, with its re-check, not as a property of the format (plan 013, 2026-09-24)
The ten git gates now skip parsing when the raw payload lacks `git`, which is safe only because Claude Code writes ASCII letters literally. The comments said "JSON never escapes an ASCII letter", which is false (`\u0067` is valid JSON for `g`), and the instruction to re-prove it after a Claude Code upgrade lived only in the plan.
- **Why missed:** the plan's caveat did not reach the comment text it prescribed.
- **Prevent:** name the producer and the evidence ("Claude Code writes letters literally; raw UTF-8 seen in #647"), and put the re-check where the next upgrade will find it (`docs/reference/hooks-catalog.md`, and `harness-facts.md` once free).
- **Source:** `docs/reviews/rca-bash-hook-prefilter-2026-09-24.md` F5.

### Prove a before-case against the committed base, not the RED intermediate (plan 013 decisions, 2026-09-24)
The D39/D40 CHANGELOG said `git \u0063ommit -m "no label here"` passed the subject gate before the change. It passed only in the builder's intermediate tree (D39 applied, D40 not yet); the committed base, still filtering on `git`, denied it. The real base hole was `\u0067it commit`. The same entry reused a "240 cases, no changed decision" parity sentence whose script held no escaped payload, next to a bullet describing a changed decision, and two docs said 4d covers "each blocking gate" when its table has five rows.
- **Why missed:** the example came from the nearest RED log, not from a run on the base commit, and the counts came from intent, not from the table or the run.
- **Prevent:** for any "before the change, X happened" claim, run X on the parent commit's file (`git show <base>:<path>`) and quote that result. When a claim is reused after a further change, restate it against what the evidence can see. Count the rows before writing "each" or "every".
- **Source:** `docs/reviews/rca-bash-hook-prefilter-decisions-2026-09-24.md` R1, R2, R5.

### Build a coverage row that fails on the mutant it exists for: it holds no other copy of the filtered word (plan 013 decisions, 2026-09-24)
Two new 4c rows passed on correct hooks and on the broken ones they were meant to catch. The escaped-word default row `git \u0063ommit` kept a literal `git`, so a `git`-filtered hook without the escape arm passed it through the word arm. The commit gates had no `git -C <dir> commit` row, so a filter narrowed to `git commit` stayed green. Planted mutants proved both: the committed suite caught neither gap (its three failures were the other mutant's git-call rows).
- **Why missed:** each row was checked green on the code, not red on its mutant, although the plan 013 lesson above says to delete the arm a row covers. A `*)` default row serves hooks it was not written for.
- **Prevent:** before committing a coverage row, plant the one mutant it exists for and watch it fail. Build the payload so no other arm can admit it (here: escape every word any prefilter reads). Give each arm of the hook's own trigger, not only of its prefilter, a row.
- **Source:** `docs/reviews/rca-bash-hook-prefilter-decisions-2026-09-24.md` R3, R4.

### When a fix removes a premise, retire it from the argument (plan 013 decisions, 2026-09-24)
Superseded in part: "State a payload premise as the producer's behaviour" above. After D39 only the two confirm gates filter on `git`, and after D40 a payload holding any `\u` escape takes the full parse, so the prefilters are safe under any JSON writer: JSON writes a letter literally or as `\uXXXX`. The catalog still argued safety from Claude Code's writer, and the twelve hook comments called the escape arm "fail open", the house term for allow.
- **Why missed:** D40 was added as one more arm; the surrounding prose was edited around it, not re-derived.
- **Prevent:** when a change closes the hole a premise guarded, rewrite the argument from the new rule and move the premise to what it still affects (here: cost, and `suggest-compact.sh` until plan 011 deletes it).
- **Source:** `docs/reviews/rca-bash-hook-prefilter-decisions-2026-09-24.md` R6, R9.
### Turning a warning into an error makes every skill's fix advice for it live: fix that advice in the same change (plan 019, 2026-09-24)
Plan 019 set the seven nullable ids to `error` in `Main/Features/Siege`. CLAUDE.md sends every `error CS####` to `/build-fix`, whose table said "CS8602: Add null check or `!` operator" and whose smallest-change rule picks `!`. The row had never fired for `Main` (the ids sat in `<NoWarn>`, and the skill reads only `error` lines); the change made it the first advice a builder would get, and `!` silences exactly the error the ratchet exists to raise.
- **Why missed:** the plan scoped itself to the compiler configuration and the docs describing it, and never followed the new error to the skill a builder is routed to. No lens checks harness advice against a newly enforced rule.
- **Prevent:** when a change promotes a diagnostic (a warning to error, a new analyzer, a gate's new exit code), grep `.claude/skills/`, `.claude/rules/` and `docs/ai-includes/` for its id and fix any advice that contradicts the rule the promotion enforces, in the same change.
- **Source:** `docs/reviews/rca-nullable-ratchet-2026-09-24.md` #1.

### A transform checked by a tool that shares its assumption is not checked (#669, 2026-09-25)
The slot-level merge of KEYforce's troop files mapped each of his fanned-out rosters to base roster `i mod n`, and its self-check re-ran an analyzer with the same mapping: 208 fields restored, 0 left, verified. Matching rosters by content showed 34 rosters laid out `[r0, r0, r1, r1]` and 16 of our fields never restored.
- **Why missed:** the checker and the transform were one idea written twice.
- **Prevent:** verify a data transform with a method that does not share its central assumption (content matching for a positional mapping, an independent parser for a regex rewrite), and mutation-check new rules: break each rule in memory and confirm a test fails (seven of the noble and pair rules passed every test until this was done).
- **Source:** `docs/reviews/rca-keyforce-lamedon-port-2026-09-25.md` findings 2 and 7.

### Take a mesh name from the catalogue or the tpac scanner, never from `strings` (#669, 2026-09-25)
`strings` on `SK_GD_Lam_Helmets_Nob_A_geo.tpac` printed `sk_gd_lam_nob_helmet_lord_az`, and an item was repointed to it. The package holds only `lord_a`, `lord_b`, `lord_c`: the name is stored length-prefixed and `z` is the next field's byte (`lord_bS`, `lord_cS` show the same artifact). The audit caught it as a new `MISSING_MESH`.
- **Why missed:** a printable run looked like an id.
- **Prevent:** list a package's meshes with `validate_mesh_refs.scan_tpac_metameshes(path).metamesh_names` or read `docs/reference/armory-catalogue/catalogue.tsv`; re-run `audit_armory_refs.py` after any repoint.
- **Source:** `docs/reviews/rca-keyforce-lamedon-port-2026-09-25.md` finding 12.

### A reviewer brief names the tools that write by default (#669, 2026-09-25)
A read-only deep-review lens ran `rebalance_ranged_ladders.py` without `--apply` to read its report; the tool rewrote the tracked `docs/reference/ranged-troops.html` and three report files anyway. Others that write on a plain run: `derive_armor_tiers.py` (the tracked tier map) and `audit_armory_refs.py` (the tracked audit report; `--report -` prints only).
- **Why missed:** "no `--apply`" reads as "no writes", which holds for the fixers but not for the report generators.
- **Prevent:** the spawn prompt for a read-only reviewer lists the write-by-default tools and their print-only form, or points them at a scratch output directory.
- **Source:** `docs/reviews/rca-keyforce-lamedon-port-2026-09-25.md` finding 14.

### Text an `/improve` plan supplies (comments, doc lines, test oracles, "untestable") is a draft the executor verifies (plan 019, 2026-09-24)
Six of the twelve confirmed findings on plan 019 were written into the plan and executed faithfully: the DTO comment promising a "" fallback its own later step contradicted, the feature-doc wording Step 8 told the executor to keep (stale since April), the camp-2 test's length-only oracle, "structurally untestable" for a path five tests now cover, a no-op `<NoWarn>$(NoWarn)</NoWarn>` kept for a reason MSBuild does not support (a project's property cannot reach another project), and the no-settlement comment describing a defer by its control flow.
- **Why missed:** the executor treats the plan as the specification, and the plan's author wrote those lines without re-reading the code or engine they describe. Review of the plan checked its steps, not its prose.
- **Prevent:** an `/improve` plan marks supplied comment and doc text as a draft, and its done criteria include "every supplied comment, doc line and test oracle re-checked against the code it describes". An executor that finds plan text wrong fixes the text and says so in the commit body, rather than copying it.
- **Source:** `docs/reviews/rca-nullable-ratchet-2026-09-24.md`, "Root-cause pattern".

### An annotation change re-counts the test project's warnings, not only the tier it targets (plan 019, 2026-09-24)
Plan 019's follow-up made `SiegeDefenseConfig.KingdomMessages` a `Dictionary<string, KingdomSiegeMessages?>`. Main stayed at 0 CS86xx, the suite passed, and the review record quoted both. The test project went from 2,256 to 2,259 nullable warnings: CS8619 at an unchanged Setup line that still built the old dictionary type, CS8601 from Newtonsoft's `T? DeserializeObject<T>`, CS8602 on an indexer that now yields `T?`. The plan's Done criterion requires the test count to stay at its baseline, and the CHANGELOG said "test-project warnings untouched".
- **Why missed:** test-project nullable ids are warnings, so the build and the suite stay green; the executor verified the tier the change graduated and read the test run for its pass count only. One sat at an untouched Setup line; the other two were in the commit's own new test code, and nobody counted the test project.
- **Prevent:** after any nullable annotation change (a `?` on a property, return, parameter or generic argument), build `TAOM.Tests` with `--no-incremental`, count its CS86xx (the plan's `count_cs86.py` with the `TAOM.Tests\` fragment) against the baseline, and quote that count next to Main's in the review record and the commit.
- **Source:** `docs/reviews/rca-nullable-ratchet-decisions-2026-09-24.md` #1.
### An absence check must run where the thing lives, in the form it is stored (plan 005, 2026-09-24)
Plan 005's port reported a vendored BUTR credential "already gone from disk" after
`grep -rln packageSourceCredentials Dependencies/` found nothing. The grep ran in a worktree, where
the gitignored `Dependencies/.vendor-source/` does not exist, and grep cannot read inside the
`.tar.gz` archives that folder actually holds; three of them still carry the block. The new
checklist line shipped with the same blind spot.
- **Why missed:** a "no match" was read as proof of absence, although the check could not have
  matched: wrong tree, wrong file form. The sprint record (`plans/README.md:40`) already named the
  three tarballs.
- **Prevent:** before claiming something is absent, prove the check can see it: run it where the data
  lives (the main checkout or the live install, not a worktree, for anything gitignored) and on the
  stored form (`tar -xzOf <a> | grep`, `zgrep`, or extract a `.zip`/`.nupkg`). Seed a known hit when
  you can. Cross-check the claim against the plan's own status row before writing it.
- **Source:** `docs/reviews/rca-security-hygiene-2026-09-24.md`, findings 1 and 2.

### Code carried in a string is only tested by running it (plan 005, 2026-09-24)
`tools/process_faction_map.py` runs two child programs held in `"""..."""` literals. Plan 005
verified its injection fix with `python -m py_compile`, which parses the outer file and never the
children, and called a behaviour test "structurally untestable". A short stdlib test (a synthetic
PNG under folders named `it's here` and `a'+...+'`) fails on the old tool and passes on the fix.
- **Why missed:** "it deploys assets" was taken for the whole tool; the helpers write only to paths
  they are given, so a temp folder isolates them.
- **Prevent:** when a fix touches code built as a string (`python -c`, `eval`, templated SQL or
  XSLT), the proof is a test that runs it, including the hostile input the fix targets. Before
  writing "untestable" in a plan or a `Not-tested:` trailer, name the side effect that prevents a
  temp-folder test.
- **Source:** `docs/reviews/rca-security-hygiene-2026-09-24.md`, finding 3.

### Write a documented search pattern in `-E` form (plan 005, 2026-09-24)
The adoption checklist's `grep -rln "a\|b"` works in GNU grep, but ripgrep (the Grep tool) reads
`\|` as a literal pipe, so the same pattern pasted there reports a clean tree.
- **Why missed:** the command was written for one tool and read as portable.
- **Prevent:** write alternation in documented commands as `grep -E 'a|b'`, which GNU grep, ripgrep
  and the Grep tool read the same way.
- **Source:** `docs/reviews/rca-security-hygiene-2026-09-24.md`, finding 6.

### Run the docs lint in the mode the hook runs: --fail-on-drift (2026-09-25)
A new trap row was 197 characters (cap 180). `python tools/lint_docs.py` in report mode printed it among eight
context-budget lines while the builder read only the dash count; `--fail-on-drift`, which the commit hook and CI run,
exits 1 on it.
- **Why missed:** the report mode exits 0 whatever it finds.
- **Prevent:** before a commit that touches docs, run `python tools/lint_docs.py --fail-on-drift` and read the exit code.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 3.

### Regenerating a generated file encodes every input's working-tree state, another session's included (2026-09-25)
`generate_name_localization_strings.py --apply` rebuilt `taom_troop_name_strings.xml` from `troops/*.xml` as they stood
on disk, so the file picked up another session's uncommitted Gondor renames and dropped a troop that session deleted;
the translator then re-translated 75 language rows to those names. Committed alone, 11 languages would name troops the
committed English does not.
- **Why missed:** the regeneration's own diff looked right, and its inputs were not compared with HEAD.
- **Prevent:** before regenerating a shared generated file, `git status` its inputs; if another session has them
  modified, commit the regenerated file with that session's work or `/commit-split` the hunks.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 9.

### A live-install fix ships with a check mode, not only a read-back (2026-09-25)
`wire_hill_troll_race.py` verified its own writes, yet nothing could tell, after an Armory reinstall, that the hill
troll's skins, Monster and standalone set had reverted: the trap index row "Unversioned modules" already asked for an
in-repo gate and it was not written.
- **Why missed:** a read-back that runs only inside `--apply` is not a gate anyone can run later.
- **Prevent:** a tool that edits the live Armory or `TAOM_Map` gets a `--check` mode (exit 1 on drift, 2 on a missing
  file, never writes) in the same change; `wire_hill_troll_race.py --check` is the template.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 8.

### When a finding reverses a documented claim, grep the claim's key terms, not one phrasing (2026-09-24/25)
On 2026-09-24 the builder corrected "the human set plays on the re-framed rig" in eight docs and missed a ninth,
`troll-race.md`'s recipe step "Human clips need no retarget on a re-framed rig", worded differently.
- **Why missed:** the sweep searched for the sentence as first written.
- **Prevent:** grep the nouns of the claim together (here `re-framed` with `human clip`, `retarget`, `no retarget`)
  across `docs/`, the CHANGELOG and tool docstrings, and read every hit.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 5.

### The safe invocation is the default invocation (2026-09-25)
Two hill troll tools had four defaults that were safe only when called the way their author called them: the binder bound a clip
that was never written unless `--clips-dir` was passed, the clip generator's default skeleton GUID would wire a
re-imported troll master to the human rig, the binder's own process check failed open, and the clip generator's
clone path skipped the checksum fix silently when python was missing.
- **Why missed:** each live run passed the flag and ran on a machine where the defaults never fired, and the
  docstring's usage line, the one a later reader copies, omitted the flag.
- **Prevent:** give every writer a default that is safe on its own (the install's folder, the shared
  fail-closed `_gamedir.game_or_kit_running`), refuse where no default is safe (a folder whose masters name
  another skeleton), and run the docstring's own usage line once before calling the tool done.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` findings 20, 22, 29 and 33.

### A verify mode that fails on the correct state is a dead gate (2026-09-25)
`gen_troll_anim_clips.ps1 -CloneByName -Verify` counted the one clip the generator refuses by design as
missing and exited 1 on the correct live folder, while troll-race.md recorded both verify modes as clean.
- **Why missed:** "clean" was read off the printed counts (`ok=428 bad=0`), not the exit status, so a gate
  that could never pass looked like a pass.
- **Prevent:** a verify mode lists deliberate refusals under their own name and does not count them as missing;
  write "clean" in a doc only with the exit code in hand (`refused-by-design=1`, exit 0 now).
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 21.

### A Kit re-import binds a NEW mesh name to its FBX material name (2026-09-25)
The Armoury LOD pass added about 1,730 levels to FBX sources whose slots named materials the Kit does not have
(`Material.023`, `t_cave_troll_set1.001`, `gondor_wood_shield_b`). The Kit kept each known mesh's old, hand-set
binding, so every LOD0 still rendered, but each new `.lodN` bound to its slot's name and 269 records came in
unbound (`Unable to find material` in the rgl log).
- **Why missed:** the round-trip gate proved materials unchanged against the source FBX, and the source's names
  were already wrong; the Kit's binding for the old names lives in the tpac, not the FBX.
- **Prevent:** before adding mesh names to an FBX, read the Kit material each LOD0 is bound to in its tpac and set
  the new levels' slots to that name (`tools/lod_material_fixes.json`, `lod_fill_batch.py --materials`). Check the
  rebuilt package with the per-material `.0` / `.1` record names, not only the bare mesh name.
- **Source:** `docs/reference/armory-guide.md` "LODs in the FBX sources".

### When a fact moves, grep every statement of it (plan 016, 2026-09-24)
Plan 016 moved the MCP deny list into the tracked `.claude/settings.json` and pinned four servers
in `.mcp.json` and `.codex/config.toml`. The files the plan listed were right; four other places
stayed stale: `.vscode/mcp.json.example` and a `.mcp.json` snippet in `kingdom-voices.md` kept the
unpinned launch strings, a lesson's **Prevent:** still sent deny edits to the untracked file, and
the ModuleData activation step still said the server was enabled for every clone.
- **Why missed:** the plan's scope list was treated as the complete set of places the fact lives.
  The audit reads only `.mcp.json`, so no gate saw the other copies.
- **Prevent:** before committing a change that moves a file, renames a setting or pins a value,
  `git grep` the old location and the old value across the repo (docs, lessons, templates,
  examples) and fix or consciously leave each hit. A recount ("Three things" to "Two things")
  re-derives the list rather than deleting one item.
- **Source:** `docs/reviews/rca-repo-hygiene-pins-readme-2026-09-24.md`, findings D5, D6, D7, D10.

### Give the command that writes the file itself (plan 016, 2026-09-24)
The migration note told developers to restore their settings with
`git show <sha>:<path> > <path>`. In Windows PowerShell 5.1 (installed on the desktop) `>` is
`Out-File`, which wrote `FF FE` plus UTF-16LE; Git Bash and pwsh 7 write the bytes unchanged.
- **Why missed:** the command was written and tested in Git Bash and read as portable.
- **Prevent:** in a documented command that recreates a file, let the tool write it
  (`git restore --source=<sha> -- <path>` writes the working tree only and leaves an ignored path
  unstaged), or name the shell. Never rely on a shell redirect for a file another program parses.
- **Source:** `docs/reviews/rca-repo-hygiene-pins-readme-2026-09-24.md`, finding D9.

### Untracking a file another live branch tracks changes every switch and every new worktree (plan 016, 2026-09-24)
Plan 016 untracked `.claude/settings.local.json` on `bannerlord-1.5.x` only. Its note covered merge
and pull, but `bannerlord-1.4.5` still tracks the file: git silently overwrites an ignored file
when a switch brings in a tracked one, and removes it on the way back. A worktree created after
the untrack starts with no copy at all.
- **Why missed:** the note traced one transition (merge or pull on one branch), not every way a
  checkout's tree changes.
- **Prevent:** when untracking a per-user file, list each live branch that still tracks it and
  state in the migration note what a switch, a new worktree and a fresh clone do to the user's copy.
- **Source:** `docs/reviews/rca-repo-hygiene-pins-readme-2026-09-24.md`, finding D8.
### A hook that parses a shell command judges each command, in the shell's own grammar, against the shapes Claude sends (plan 011, 2026-09-25)
`validate-push.sh` took the last word of a line as the refspec, so
`git push --force origin bannerlord-1.5.x 2>&1 | tail -5` passed, as did `&& echo done`, a second
refspec, and `--force --all`. It was the only force-push guard (D29). The ADR-011 batch 1 RCA had
already recorded the trailing-comment form of this bypass on 2026-09-23; plan 011 rewrote that same
function and claimed the trunks were guarded. Separately, `mark-verification-run.sh` applied Bash
escaping to PowerShell text, so ``Write-Output "x`"; dotnet test"`` marked a build that never ran.
Both hooks also missed a command on a non-final line, because Python's `print` writes CRLF on
Windows.
- **Why missed:** the plan called `;` and `&` "harmless tokens", and the tests fed each hook the
  executor's own idea of a command: pushes that end their line, and Bash strings under a PowerShell
  tool name. The 2026-09-23 follow-up stayed as prose, not a failing test.
- **Prevent:** before registering a command-parsing hook for a shell, test it with that shell's
  real shapes: a trailing `2>&1 | tail -5` or `| Out-Null`, `;` and `&&` chains, two refspecs or
  arguments, a quoted path ending in the shell's escape, and the command on a middle line. Split a
  line into commands before judging it. Choose the escape from `tool_name`. For a gate, over-block
  quoted text rather than open a `bash -c` bypass, but a quote-blind split alone also under-blocks
  (a `;` or `&` inside a quoted `-C` path cuts `git` from `push`): judge both splits, block on
  either, and test a separator inside a quoted value. A known bypass recorded as a follow-up gets a
  failing test row the day it is found.
- **Source:** `docs/reviews/rca-stop-reminders-and-trunk-guard-2026-09-24.md` F1, F3, F7, F9
  (repeat of `docs/reviews/rca-adr011-batch1-2026-09-23.md`, "Follow-ups not taken").
### A release gate reads what the packager ships, and fails closed on every input it did not see (plan 017, 2026-09-24)
`package_release.py --require-build` read one fixed path per module (`bin/Win64_Shipping_Client/<dll>`) while the
packager copies every `bin/*/` DLL, so the Game Pass, server and Modding Kit copies shipped unread; the real patreon
package's Dependencies server copy came from a third commit. The same gate skipped a module named `taom` (case), ran
no check at all for `--require-build ""`, and certified the set after planning had silently dropped a requested module.
- **Why missed:** the plan designed the gate from its inputs (a module name, a path, a rev string) and the tests built
  only the one folder the gate expected. Nobody put the gate's read set beside the packager's copy set.
- **Prevent:** derive a gate's input from the exact list the tool will act on (here `_copy_list`), validate the
  requested set before any filtering drops members, casefold names that come from a Windows path, test an option with
  `is not None`, and write one test per way the input can be smaller than what ships.
- **Source:** `docs/reviews/rca-build-identity-dirty-flag-2026-09-24.md`, findings 1 to 4.
- **Repeated 2026-12-02 (#1700):** the version gate in the same file skipped a module whose `SubModule.xml` it could
  not read, and a documented `dotnet test` command passed with zero tests. An input a gate cannot read counts as wrong;
  run each documented gate command once with a wrong path. `docs/reviews/rca-coop-couplings-2026-12-02.md`.

### A missing marker proves nothing unless the producer could have written it (plan 017, 2026-09-24)
The gate read "no `.dirty` suffix" as "built from a clean tree". A DLL built at a commit whose `Directory.Build.props`
has no `TaomStampWorkingTreeState` target (the whole 1.4.5 line, every tag before plan 017) never writes the suffix, so
a dirty build there passed as clean.
- **Why missed:** the check tested for the bad marker and treated its absence as the good one.
- **Prevent:** when a verdict rests on a marker being absent, first prove the producer at that revision could have
  emitted it (here `git show <sha>:Directory.Build.props` contains the target), and refuse otherwise.
- **Source:** `docs/reviews/rca-build-identity-dirty-flag-2026-09-24.md`, finding 5.

### Pin every git option a gate's answer depends on (plan 017, 2026-09-24)
The build stamp's `git status --porcelain` lists untracked files only under the default `status.showUntrackedFiles`.
With that set to `no` (a common speed-up), a new untracked `.cs` under `Main` compiles into the DLL and stamps clean:
reproduced with `GIT_CONFIG_COUNT=1 GIT_CONFIG_KEY_0=status.showUntrackedFiles GIT_CONFIG_VALUE_0=no`.
- **Why missed:** `--porcelain` was read as a fixed format. It fixes the output shape, not which paths appear.
- **Prevent:** a script or build step whose verdict comes from git output passes every option the verdict depends on
  explicitly (`--untracked-files=normal`, `--no-optional-locks`), and its test runs once under a hostile config through
  the `GIT_CONFIG_*` environment variables.
- **Source:** `docs/reviews/rca-build-identity-dirty-flag-2026-09-24.md`, finding 6.
### A generator that pastes free text into a file it later parses must escape that text's delimiters (plan 020, 2026-09-24)
`tools/changelog_from_commits.py` copied commit bodies verbatim into `CHANGELOG.md` and then, on the
next release, searched the whole file with `^## v…` to refuse a duplicate. A body that showed an
example heading (`## v2.0.32 (2026-11-01)`, even inside a code fence) made the v2.0.32 run refuse,
and any heading-shaped body line added structure to the file. Codex found it; six lenses did not.
- **Why missed:** every fixture body was plain prose and every test ran one release. The design
  lens dismissed escaping because none of 916 past bodies had a heading, which judges the defect
  by history when the input is bodies not yet written.
- **Prevent:** when a tool embeds text it does not control inside a format it will parse again,
  escape the format's delimiters on the way in (here, lines CommonMark reads as ATX headings, which
  leaves `#622:` alone) and write a test that runs the tool twice, the second run reading the
  first run's output.
- **Source:** `docs/reviews/rca-changelog-at-release-2026-09-24.md`, C3.

### Retiring a duty: search for the duty, not for its phrases in the folders you expect (plan 020, 2026-09-24)
Plan 020 retired the hand-written CHANGELOG. Its sweep grepped a fixed list of folders for fixed
phrases, so eleven live instructions survived (`docs/features/` recipes, the feature-doc template,
the `commit-split` routing row, two lens prompts), a rule still said a deleted hook enforced the
duty, and `release-process.md` kept the old step order that `/release` had just reversed. The
executor wrappers under `plans/` still ordered hand entries.
- **Why missed:** a list of places is a guess about where the duty is written. Reworded
  instructions ("Update CHANGELOG", "Add to CHANGELOG", "the CHANGELOG `Not-tested:` line") pass a
  phrase grep. Repeat of "A structural refactor's leftover-reference sweep must cover living docs"
  (2026-07-01).
- **Prevent:** grep the whole repo, case-insensitive, for the artifact's name (`changelog`) with no
  folder filter, then classify each hit as history (leave it) or instruction (fix it). When a skill
  changes its step order, re-read the doc it calls its "Full contract" in the same change.
- **Source:** `docs/reviews/rca-changelog-at-release-2026-09-24.md`, C5, C6, C13.

### Anchor "was X changed" checks and release ranges to a fixed commit, not HEAD (plan 020, 2026-09-24)
Two defects in one change. The completeness lens checked for a hand edit with
`git diff --name-only HEAD -- CHANGELOG.md`, which sees only uncommitted edits, so on a branch
that had rewritten the file it printed nothing. And `/release` generated the section from `HEAD`,
then tagged `HEAD` phases later, so a commit landing in between was in the tag and in no section.
- **Why missed:** each check was right at the moment its author pictured (`/verify` before a
  commit; a single session cutting a release) and was reused where `HEAD` means something else.
- **Prevent:** a review check diffs against the review's base (`HEAD` only for uncommitted work).
  A multi-step procedure that reads a range resolves the end to a SHA once, prints it, checks it
  before committing, tags by SHA and, before tagging, checks that the tagged commit's parent is
  that SHA.
- **Source:** `docs/reviews/rca-changelog-at-release-2026-09-24.md`, C2, C4, D1.

### Reversing a toggle again: sweep every commit since the template, and re-verify its claims (2026-09-25)
Shader Pre-compilation was parked (`5ae02f08`), re-enabled (`1e654021` and `1700156b`, #560) and
parked again. The second park replayed the first one's file list and comments. Docs the re-enable
commits had rewritten as live were not on that list, and a copied comment said the Patch21 postfix
ran "per loading-screen frame"; vanilla calls `LoadingWindowViewModel.Update` every frame from a
global layer.
- **Why missed:** the older template looked complete because it once was; everything changed
  between it and today was invisible to a replay.
- **Prevent:** when undoing a change that was itself an undo, list files from every commit since
  the template (`git log --stat <template>..HEAD --grep='#<issue>'`, not just the headline commit),
  then grep the whole repo for the feature doc's slug and issue number and classify each hit as
  history or living text (the "Retiring a duty" lesson above prescribes the same sweep). Re-check
  every engine or library claim the template's comments make before copying them.
- **Source:** `docs/reviews/rca-shader-precompile-repark-2026-09-25.md`, findings 1 to 3.

### A gate change that refuses less anywhere must be run against the old gate, not argued from examples (plan 027, 2026-09-24)
Plan 027 made `validate-push.sh` refuse less on purpose in two places: a trunk named only in a
trailing `#` comment, and an option value (`-o ci.skip`) taken for the remote. Each relaxation
consumed text that another stage had already reinterpreted. The comment strip ran on the
quote-blind split, so a quoted ` #` after a heredoc line holding one quote, or inside PowerShell's
typographic quotes, hid the push. The value skip ran on quote-flattened tokens, so a lost empty
value (`-o ""`) made it skip the remote. Eight shapes the old hook refused passed, under a comment
that promised the gate "never refuses less than before".
- **Why missed:** the plan and both cold reviews checked the named examples and wrote the promise
  as a property; no test fed the old hook and the new one the same inputs.
- **Prevent:** before merging any gate change that relaxes a shape, run a differential sweep: the
  old hook from `git show <base>:<path>` beside the new one over prefixes (heredoc lines with one
  quote, comments, `cd x;`), bodies and suffixes, under both tool names and on a trunk and a
  feature branch, and treat every refused-then-allowed row as blocking unless it is the named
  relaxation. A stage that drops or skips text must do it where the quotes and argument boundaries
  are still known, or judge both readings (with and without the drop) and block if either does.
- **Source:** `docs/reviews/rca-powershell-gate-coverage-2026-09-24.md`, findings 1 to 4.

### A translator between two shells must cover the target grammar's statement forms, checked with its own parser (plan 027, 2026-09-24)
`_shellwords.py` read every PowerShell form in the plan's parser table and none outside it: an
assignment (`$r = git commit ...`), the `.` operator, `${env:X}`, the typographic quotes, a quoted
word closing its token, and a string or variable standing alone as a value. The assignment alone
let an unlabelled commit and an unconfirmed `reset --hard` through two gates. The same loss of the
literal-versus-command distinction made the commit gate read `pbpaste` as a commit subject.
- **Why missed:** the reader was written from a list of forms to support, not from the grammar of
  where a command can start; `[System.Management.Automation.Language.Parser]::ParseInput` was run
  only on the listed inputs.
- **Prevent:** for a reader that decides "is this a command", list every statement head the shell
  has (assignment, call operators, value statements, pipelines, blocks) and pin each with the
  shell's own parser output in the unit tests. Interpret a producer's output only when it can be
  computed (a literal echo, `printf '%s'`); anything else stays unknown, as before.
- **Source:** `docs/reviews/rca-powershell-gate-coverage-2026-09-24.md`, findings 5 to 7 and 11.

### Time a hook on one long segment and on a 1 MB payload, not only on many short ones (plan 027, 2026-09-24)
The fork-free quote strip in `block-broad-git-add.sh` beat `sed` on 100 short segments and lost
badly on one 100 KB segment (2.5 s, quadratic). `validate-push.sh` started Python three times and
ran a bash split over the raw text twice, which took a 1 MB PowerShell command to 3.5 to 4.8 s of
its 5 s registration; a killed gate fails open.
- **Why missed:** the timing rows measured the shape the change optimised for.
- **Prevent:** a hook's timing rows cover many short segments, one long segment and a 1 MB payload
  under each tool, and a text transform in bash names its complexity in a comment.
- **Source:** `docs/reviews/rca-powershell-gate-coverage-2026-09-24.md`, findings 8 and 9.

### A differential sweep proves only the classes in its corpus; seed it from the fix's own mechanism (plan 027 convergence, 2026-09-26)
The review fix for the quoted ` #` checked for a quote only inside each piece of the quote-blind
split, and a 5,896-shape sweep came back clean. The convergence pass then put the separator inside
the quoted value (`X="a;b #c" git push --force origin <trunk>` after a heredoc line holding one
quote): the split cut inside the value, the piece holding the push began at the `#`, and its
opening quote sat in the piece before. 28 of 612 shapes the base gate refused passed. The same pass
found the assignment fix covered two left-side spellings of the five `ParseInput` accepts.
- **Why missed:** the sweep's bodies came from the findings being fixed, so it tested the fix's
  examples; nothing in it attacked the fix's own assumption (that a piece holds its own quotes).
- **Prevent:** after a fix, name the assumption it rests on and add sweep bodies that break it (for
  a split, put every separator inside a quoted value on both sides of the checked character); for a
  grammar fix, list every form the parser's AST type admits (Variable, Convert, Member, Index,
  ArrayLiteral) and pin each.
- **Source:** `docs/reviews/rca-powershell-gate-coverage-2026-09-24.md`, findings 16 and 18.

### Reordering work so an early exit fires sooner can starve the case the old order favoured (plan 027, 2026-09-26)
`validate-push.sh` stops at the first refused line. Sorting the reader's lines shortest first put a
short force push ahead of a long commit message holding `push` (400 KB: 5.5 s to 0.3 s). The next
convergence found the mirror case: a long refused push line now waited behind two shorter long
messages and passed the 5 s registration at about 250 KB, where the old order had judged it first.
The unit test and the timing rows covered only the shape the sort was written for.
- **Why missed:** an ordering change was reasoned about as "the verdict is unchanged", which is
  true, and its cost was measured only where it helps.
- **Prevent:** when a change reorders work in front of an early exit, time the shape where the item
  that ends the loop is the largest one as well as the smallest. Ordering by what can end the loop
  (here: a line that could force) helped, but the next review beat that key too (`sign-off` in the
  messages): any order can be beaten by some content, so the durable fix is a cheap judge per
  item, and an ordering is only a speed-up on top of it.
- **Source:** `docs/reviews/deep-review-027-powershell-gate-coverage-2026-09-24.md`, section "After
  the convergence pass".

### A gate that prefers a cooked asset tree reads stale art (2026-09-26)
A cook at 07:36 on 2026-09-26 wrote the Armory's `AssetPackages/pack0-9.tpac`. `validate_mesh_refs.py`,
`validate_moduledata.py` (`MISSING_COLLISION_BODY`) and `audit_armory_refs.py` preferred a cooked tree wherever one
existed, so from 07:36 they read those packs: the hill troll hammer, saved in the Kit at 11:39, read MISSING and would
have blocked the commit hook, and art deleted from `Assets/` would have passed. The game never read that tree: the
08:41 session still logged `Loading packages $BASE/Modules/LOTRLOME_Armory/Assets...`.
- **Why missed:** a recurrence of "A mesh validator that resolves against cooked packs cannot see art deleted after
  the last cook" (`data-content-cultures.md`, 2026-08-28). The 2026-09-01 correction in `armory-guide.md` proved from
  the engine log that the loose tree wins, then called the stale-pack trap unreachable because the Armory had no
  cooked tree, and the tools kept their cooked-first order. The first cook made the trap live again.
- **Prevent:** a gate reads the tree the engine's own `Loading packages` line names, never the one that looks more
  final. The mesh and body gates (`validate_mesh_refs`, `validate_moduledata`, `audit_armory_refs`,
  `audit_gender_variation_flags`) take their present-set from `validate_mesh_refs.tpac_paths_for_modules` (a module's loose
  `Assets/**` when it has one, cooked packs only for a module without one, Native), pinned by
  `test_loose_assets_win_when_both_trees_exist`. When a doc calls a trap unreachable because of how the data happens
  to look today, fix the code anyway or add a check that fails when the data changes.
- **Source:** `docs/reference/armory-guide.md` "Two asset trees, and why a clean validator run can lie";
  `tools/validate_mesh_refs.py` `tpac_paths_for_modules`; `tools/tests/test_validate_mesh_refs.py`.

### A line anchor ending in `.*` splits a CRLF line: the insert lands between `\r` and `\n` (2026-09-26)
`tools/oneoff/add_hill_troll_hammer_items.py` found its anchor with `^([ \t]*).*anchor.*$` under `re.M` and inserted
at the match end. On a CRLF line `.*` takes the `\r` and `$` stops before the `\n`, so the hammer lines went in
between the two: three live Armory files (`weapon_descriptions.xslt`, `crafting_templates.xslt`,
`Languages/loc_LOTRAOM_weapons.xml`) gained one `\r\r\n` and one bare `\n`, and the tracked snapshot copy of
`weapon_descriptions.xslt` inherited them. Every gate passed, because the files still parse; the docs-pass checker
found it by counting terminators.
- **Why missed:** the tool detected the file's terminator and emitted it for every line it wrote, and read that as
  byte-faithful. The parse-before-write check, which the XML I/O convention mandates, cannot see a terminator. No
  test covered the insert helper on CRLF text.
- **Prevent:** match a line body with `[^\r\n]*` and end it with `(?=\r?\n|\Z)`, never `.*$`. Give any helper that
  splices text into a file a CRLF test case (`tools/tests/test_add_hill_troll_hammer_items.py`). When checking a
  write, compare the counts of `\r\r\n` and bare `\n` before and after, as well as parsing.
- **Source:** `tools/oneoff/add_hill_troll_hammer_items.py` `insert_after_line`; `tools/README.md` "XML I/O
  convention"; `docs/reference/lotrlome-hill-troll-changes.md`.

### A path gate written with forward slashes never fires on Windows (2026-09-26)
`config-protection.sh` guarded ADRs with `[[ "$FILE_PATH" == *"/docs/adrs/"* ]]`, but the Edit and Write tools
pass `E:\repos\TAOM\docs\adrs\x.md`. The pattern never matched, so the ADR guard was dead on the only machine it
runs on: ADR-012 was created and ADR-010 and the ADR index edited on 2026-09-26 without a challenge (#677), while
the same hook's `settings.json` check fired, because that one compared `basename`, which splits on both
separators. An earlier pass had fixed this hook's JSON decoding of Windows paths and left the pattern alone.
- **Why missed:** the guard was never tested with the path the harness actually sends; every mental check used a
  forward-slash repo path. A guard that allows is indistinguishable from one that looked and found nothing.
- **Prevent:** normalise a path before any pattern match in a hook (`${p//\\//}`, then `${p,,}` because NTFS
  ignores case), and cover the backslash, forward-slash, MSYS, relative and mixed-case spellings in a test
  (`tools/test_hooks.sh` 7f). Prove a path gate live with a real Edit or Write the harness must refuse.
- **Source:** `.claude/hooks/config-protection.sh`; `docs/reference/hooks-catalog.md`; `.claude/rules/hook-authoring.md`
  "Prove a gate live".

### A package check by substring passes the wrong art: the head mesh name is inside the body name (2026-09-26)
`tools/oneoff/add_hill_troll_hammer_items.py` refuses `--apply` until the hammer's package holds its three names, and
it tested each one with `name.encode() in blob`. `wm_hill_troll_2h_hammer_head` is a substring of
`bo_wm_hill_troll_2h_hammer_head`, so the head check passes whenever the body is there, and a body exported as
`bo_wm_hill_troll_2h_hammer_head_a` passes the body check as well: a package holding only that body and the handle
clears all three. A `body_name` no package ships is the #352 infinite mission load, the failure the check exists to
stop. Nothing shipped wrong: the tool ran against a package with the exact names, and `validate_moduledata.py` and
`audit_armory_refs.py` report a missing body as an ERROR.
- **Why missed:** a recurrence. `.claude/rules/moduledata-validation.md` already requires "exact-token comparison
  rather than substring containment" for a script that writes outside the repo, and "Substring keyword matching on
  names false-matches" is an earlier lesson in this file. The rule is worded for deriving a target set from a report
  or index, and a presence check on a binary package did not read as the same question. TAOM's art names nest by
  construction (a body is `bo_` plus its mesh name, LODs add `.lodN`, variants add `_a`), so a substring presence test
  over them passes on a neighbour.
- **Prevent:** check a package through its table of contents, by exact name: `validate_mesh_refs.scan_tpac_metameshes`
  returns the metamesh and physics-shape name sets (on the real hammer package, the head and handle meshes and the one
  `bo_` body). Test such a check with a package holding only the near-miss name (`bo_..._head_a`), which it must refuse.
- **Source:** 2026-09-26 tooling review, finding F1; `tools/oneoff/add_hill_troll_hammer_items.py` package check;
  `tools/validate_mesh_refs.py` `scan_tpac_metameshes`.

### A JVM hosted inside the Microsoft Store Python writes into the Store's sandbox, not AppData (2026-09-26)
PyGhidra runs Ghidra's JVM inside the Python process through JPype. The only Python 3.13 on the desktop is the Store
build, which redirects writes under `AppData` into
`AppData\Local\Packages\PythonSoftwareFoundation.Python.3.13_...\LocalCache\`, and that redirection applies to the
JVM as well. Ghidra's settings and cache landed there, and its OSGi bundle host (Felix) then refused its own data
file ("The data file must be inside the data dir") and threw a `NullPointerException` on the first analysis. A bare
`pyghidra.start()` had passed, because it never touches the bundle host.
- **Why missed:** the Store build looks like any other CPython (`py -3.13` runs it), and nothing in the error names
  the redirection. Only a listing of the Store package folder showed where the files had gone.
- **Prevent:** give any in-process runtime that keeps state (a JVM, an embedded database) absolute directories
  outside `AppData`; for Ghidra, the `application.settingsdir`, `cachedir` and `tempdir` `VMARGS` in
  `support\launch.properties`, now `E:\ghidra\user\`. Smoke a new install with the call that does the real work
  (an analysis), not only the start-up call.
- **Source:** #688; `docs/reviews/adopt-ghidra-hindsight-2026-09-26.md` install trap 2;
  `docs/reference/development-machines.md` "Ghidra, desktop only".

### A JVM left with a non-daemon thread keeps its Python host alive after the traceback (2026-09-26)
The failed first run above printed its Python traceback and then never exited: it sat at 1.5 GB until killed, and
its background task never reported. A `jstack` dump showed one non-daemon Java thread besides `main`,
`FelixDispatchQueue`, left by the half-started OSGi framework, and the JVM will not let the process end while one
lives. A run that succeeds releases the bundle host and exits normally, so only the failure path hangs.
- **Why missed:** a traceback reads as "the process ended". Only the missing `exit=` line from the wrapper showed it
  had not.
- **Prevent:** a tool that starts a JVM in-process leaves through `os._exit` once the JVM is up, after closing
  what it opened (`tools/native_decompile.py` `exit_process`, tested both ways). When a run prints a traceback but its
  task never completes, take a thread dump before killing it: the non-daemon threads name the culprit.
- **Source:** #688; `docs/reviews/adopt-ghidra-hindsight-2026-09-26.md` install trap 3.

### A test fake returns the text shape you imagine; Ghidra's C carries CRLF on Windows (2026-09-26)
`native_decompile.py` printed every decompiled line ending in CR CR LF: Ghidra's `getC()` already uses CRLF on
Windows, and Python's text-mode stdout added a CR to each LF. Redirected to a file the output doubled its line count
(3,781 lines for about 1,900), and viewers show a blank line under every line of C. The 22 unit tests stayed green,
because their fake backend returns `\n` text.
- **Why missed:** the fake encoded the shape the author expected rather than the one the real API returns, the same
  blind spot as the fixture lesson at the top of this file.
- **Prevent:** normalise line endings where text crosses from a foreign runtime into Python's stdout, and assert on
  the raw bytes in the integration test (`assertNotIn(b"\r\r\n", ...)`), where universal newlines cannot hide it.
- **Source:** #688; `tools/tests/test_native_decompile.py` `GhidraIntegrationTests`.

### A decompiler's auto-analysis misses functions reached only through a registration table (2026-09-26)
Ghidra's analysis of the v1.5.3 client found no function at 947 of the 2,093 addresses the engine registers for its
2,282 `[EngineMethod]` implementations, `get_current_action_type` at `0x6E19B0` among them. Nothing calls them directly:
the only reference is a `lea` in the registration function, handed to managed code as a pointer. So
`native_decompile.py --rva` inside one of them failed with "not inside any function", and those are exactly the
engine calls TAOM makes. A byte pattern for the registration sites had the same kind of hole: it read 2,278 of the
2,282, missing the site where `mov rcx,rbx` sits between the `lea` and the id, both tail calls, and DotNet's id 0.
- **Why missed:** the first tests used addresses Ghidra already knew (crash sites with `.pdata`, a leaf it found
  through a call). A green decompile of one function says nothing about the functions analysis never created.
- **Prevent:** when a tool depends on a function table the binary builds at run time, enumerate the table and create
  the functions from it (`GhidraBackend._seed`), then pin one table-only address in an integration test
  (`test_a_site_inside_a_registered_only_function_decompiles`). Read instruction sequences with a register-tracking
  sweep, not a byte pattern, and check the count against the other side (688, 1,561 and 33 managed ids).
- **Second trap, same table:** 33 of those addresses are shared (one `return false` stub serves 35 methods, another
  108), so naming a shared address after any one method mislabels every caller of the stub, and a seeded name is
  never revisited. Name only addresses one method owns, and seed only from a map with no one-sided ids: the first
  join ranked candidates by shared ids, and Engine's function, which holds every MountAndBlade id, would have taken
  MountAndBlade's place after a single missed site (about 1,400 wrong answers, exit 0).
- **Source:** #688; `tools/native_engine_methods.py` `registration_sites`, `assign`; `tools/native_decompile.py`
  `_seed`, `seed_names`; the 2026-09-26 deep review findings F1 and F2.

### A here-string of 65,537 to 65,664 bytes hangs Git Bash forever, and a killed gate fails open (#681, 2026-09-26)
On the desktop's Git Bash (bash 5.3.15), a here-string or here-document whose document is 65,537 to 65,664 bytes
never returns (for a here-string, text of 65,536 to 65,663 plus the newline it adds): up to 65,536 bytes bash feeds
the document through a pipe, from 65,665 through a temp file, and in between it blocks writing into its own pipe
before any reader exists. Every form built on that redirection hangs (`<<<`, `read -a <<<`,
`mapfile <<<`, an expanding `<<EOF`, even `: <<<` with no reader). Ten hook sites fed a payload or a git name list
through `<<<`, so a force push to a trunk, a `reset --hard` or a broad `add` padded into the window hung
`validate-push.sh`, `block-dangerous-git.sh` and `block-broad-git-add.sh` until the harness killed them, and a killed
gate allows. The staged-name sites are reachable too: four commits in TAOM history list over 64 KiB of paths. The
issue proposed `done < <(printf '%s\n' "$X")`, which never hangs but forks on every call (22 ms each) and makes bash
read a pipe one byte at a time: 2,155 ms for a 400 KB loop against 585 ms for the here-string and 22 ms for an
array split, which would have pushed `validate-push.sh` past its 5 s registration on a large command (#680).
- **Why missed:** a here-string reads as an in-memory string, so nobody sized it, and every test payload was either
  small or far above the window; a hang only 128 bytes wide is invisible to a test that doesn't aim for it.
- **Prevent:** split hook text without a redirection: `set -f; IFS=$'\n'; A=($X); IFS=$' \t\n'; set +f` and a `for`
  loop (no fork, empty lines dropped, variables set in the loop stay visible), or `set -f; T=($X); set +f` for words;
  keep `set -f`, `set +f` and the IFS restore on one line. `tools/test_hooks.sh` 4e refuses a here-string or an
  expanding here-document in any script a hook registration runs, and 7h sends payloads, and a staged name list,
  sized into the window through the gates. Measure an alternative's cost on large text before proposing it as a fix.
- **Source:** issue #681; `.claude/hooks/validate-push.sh`, `block-dangerous-git.sh`, `block-broad-git-add.sh`,
  `mark-verification-run.sh`, `check-doc-config-drift.sh`, `check-moduledata-validation.sh`,
  `check-native-dll-crt.sh`, `check-verification-evidence.sh`, `detect-docs-gaps.sh`; `.claude/rules/hook-authoring.md`.

### A bash judge ported to Python reads a line differently at every natural Python choice (#680, 2026-09-26)
`validate-push.sh` judged each candidate line in bash at about 25 microseconds a word, so under load a trunk force
push carrying 250 KB of quoted text holding `push` outran the 5 s registration (idle, 74942227 took 3.2 s at 250 KB,
4.9 s at 400 KB and 6 to 9.7 s from 800 KB), and a killed gate fails open.
Plan 027's review had seen the cost and answered it with an order (lines that could force first, shortest first),
which a message holding a force-like word beats. The fix moved the judge into Python (`_pushjudge.py`, run by
`_shellwords.py verdict` in the reader's own start) under a 3.0 s deadline that asks on an overrun: the slowest
2 MB shape now answers in under a second. A security gate's port must give every verdict bash gave, and each
natural Python spelling of a bash step changes some. The #680 design audit judged 37,986 lines under three
current branches against the bash judge and counted:

| Natural Python choice | What bash does | Judgements that differ |
|---|---|---|
| `str.split()` | splits at space, tab and newline only (IFS) | 12,320 |
| `str.lower()` | `${tok,,}` in the hook's C.UTF-8 lowers A-Z only | 0: Python 3.14 lowers U+0130 to i plus U+0307 |
| bash under a named UTF-8 locale | the same | 99 |
| `str.isdigit()` for an fd number | `^[0-9]+$` takes ASCII digits only | 14 |
| `fnmatch` for a refspec pattern | `[[ == ]]` pattern matching | 38 |

The split is the dangerous one: the reader writes `\x1f` and `\x1e` inside a word to keep an argument whole, and a
naive port let 546 refused hook runs through, the 7c row `git push --force -o "ci variable" origin` on a trunk
among them. Two more sit outside the judge: bash's `$( )` dropped every NUL and saw a lone surrogate as `?`, so a
line is judged as bash received it, and `str.splitlines()` on the candidate list breaks at an empty argument's
`\x1e`. The port reads a `*`-only pattern exactly and takes one holding any other glob character as matching every
protected name, which can only refuse more (git refuses such a refspec), instead of porting bash's bracket matcher.
- **Why missed:** the per-word cost was measured in plan 027's review and treated with an order, which any content
  can beat, rather than removed; and a bash judge's reading lives in bash's defaults (IFS, the locale, `$( )`),
  which no line of the script spells out, so a port written from the script's text passes every ASCII test.
- **Prevent:** pin each divergence with a line whose verdict was read from the bash judge's own functions
  (`tools/tests/test_pushjudge.py`: 96 pins, and every 7c command of 143f0fa8 with
  the target bash named), prove the pins bite
  by mutating each choice back to the natural one, and switch only after a hook-level differential sweep against
  the old hook shows zero refused-then-allowed rows (1,035 commands, 4,140 runs per hook). Delete the old judge
  rather than keep it as a fallback: two readings drift. With no verdict, a coarse ask on a force marker in the
  raw payload stands in for it.
- **Source:** issue #680; `.claude/hooks/_pushjudge.py`, `.claude/hooks/_shellwords.py` (`verdict`),
  `.claude/hooks/validate-push.sh`; `tools/tests/test_pushjudge.py`; `tools/test_hooks.sh` 7e and 7i.

### An order added for speed also chose which target a message names (#680, 2026-09-26)
`_shellwords.py push_candidates` sorted validate-push's candidate lines (lines that could force first, shortest
first within each group) so the slow bash judge reached a short force push before a long message holding `push`.
Once the judge ran in Python under a deadline, the order had no purpose left, and it was deleted with its
`FORCE_HINT` pattern and the four tests that pinned it; the lines now come back in the order they are produced.
No verdict depended on the order, since every line is judged until one refuses. What it did decide was the
message: the judge stops at the first refused line and a warning is last-write-wins, so the order picked which
trunk the BLOCKED or WARNING line names. A sweep of 1,093 commands (4,372 runs per hook, both shell tools, a trunk
and a feature checkout) against the ordered hook gave 0 exit-code differences and 349 message-only ones: 319
BLOCKED and 30 WARNING lines now name a different target, chosen by where each line is produced from the
command rather than by a force hint and line length.
- **Why missed:** the order went in as a speed-up, and its tests pinned the mechanism (line lengths, a force
  hint), not an outcome, so nothing recorded that it also chose the named target until the reason for it was gone.
- **Prevent:** when the cause of a performance workaround is removed, delete the workaround and the tests that pin
  it in the same arc, and diff the hook's whole output (rc, stdout and stderr) against the previous commit, so a
  change in a message shows up as a counted difference rather than a surprise.
- **Source:** issue #680; `.claude/hooks/_shellwords.py` (`push_candidates`); `tools/tests/test_shellwords.py`;
  `tools/test_hooks.sh` 7i.

### A gate that matches full option spellings misses what git accepts (#689, 2026-09-26)
`validate-push.sh` matched git's long force options by their full spelling, so every shorter spelling git accepts
read as an ignored option. git takes an unambiguous prefix of a long option as that option: on a local bare
repository with `--dry-run --porcelain` (a `+` line is a forced update), git 2.55 ran `--force-w` and `--force-with`
as `--force-with-lease`, force-updating the trunk each named, and `--mir` and even `--m` as `--mirror`, and `-f --al`
and `-f --b` as a forced `--all`, each force-updating both trunks from a feature checkout. The #680 design review
found two more readings of the same kind: the refspec `:` (every branch the remote also has, forced by a flag or
written `+:`) was read as an empty destination, that is the current branch, and so was a forced push with no refspec
under `push.default=matching`, which pushes every matching branch. The judge now compares a long option's name before
any `=` as a prefix of each option it acts on, from 3 characters; git refuses an ambiguous prefix (`--f`, `--forc`),
so counting one as force refuses nothing git would run. A `--force-if-includes` prefix counts as force too, a
deliberate over-block: `--force-i` alone is no forced push, since git rejects a non-fast-forward. The #680 review
found the value options read the old way: `-f --e git-receive-pack origin` runs as `--exec` and force-pushes the
checked-out trunk, so they take the same prefix rule, on top of the old table, which keeps the judge from refusing
less. A forced `:` or `+:`, and a forced push with no refspec under `push.default=matching` from `-c` or from
`git config`, are refused as every matching branch. A differential sweep against the port (1,648 commands, 555 of
them seeded from these rules; 8,240 runs per hook, five a command: both shell tools on a trunk and on a feature
checkout, and Bash on one set to `matching`) found 0 pushes refused before and allowed now; its 1,027 exit-code
differences and 275 renamed targets are all these shapes.
- **Why missed:** the option table was written from the documented spellings and every test used them; the #680
  port then pinned the bash verdicts, this gap among them (a pin read `--force-w` as a plain push), because a port
  must change nothing; and "no refspec" was read as "the current branch", which holds only under the default
  `push.default`.
- **Prevent:** read an option the way the tool's own parser reads it, not the way its manual spells it: for git, a
  prefix match on the name before `=`, counting an ambiguous prefix as the dangerous option. Before trusting a
  gate's table, run each shorter spelling and each empty or default argument against a scratch repository and read
  what git did. Where a gate resolves a missing argument, find the setting that decides it (`push.default` here) and
  read it.
- **Repeated 2026-09-29, in a sibling gate:** the new `branch`, `switch`, `worktree remove` and `restore`
  arms of `block-dangerous-git.sh` matched `--delete`, `--force`, `--discard-changes` and `--worktree`
  by full spelling, so `--del --forc`, `--disc` and `--work` ran ungated; and reading `-sSTABLE` as `-S`
  (the tree name glued to `-s`) turned an ask into an allow. The gate now reads long options through
  `long_is` (the same prefix rule) and a value-taking short option as ending its bundle. The rule
  existed; it lived only in `_pushjudge.py` and this lesson, not where the next gate was written.
- **Source:** issue #689; `.claude/hooks/_pushjudge.py`; `tools/tests/test_pushjudge.py` (`ISSUE_689`,
  `PushDefaultTests`); `tools/test_hooks.sh` 7c; for the repeat, `docs/reviews/rca-ecc-adoption-2026-09-29.md`.

### A gate's suite passed a mutant that switched off its no-Python answer (#680 review, 2026-09-27)
The #680 review changed `validate-push.sh`'s degraded branch from `&& coarse "no safe python"` to `&& exit 0`, and
the whole hook suite stayed green: the starved-environment row checks only that a gate fails open and says so, and
the mutant still printed its note while it allowed every push. Three more tests proved less than they claimed. The
bytecode check passed whenever an earlier run had left `_pushjudge.cpython-*.pyc` in `.claude/hooks/__pycache__`.
With a global `push.default=matching`, four 7c rows and two unit rows failed on a correct hook, since they read
this machine's git config. And 4e skipped every line that opens with `#`, so a here-string on a line continuing a
quoted string went unseen, as did one after a quoted `<< "Z"` inside a string, one in a `bash -s <<'SH'` body that a
child shell runs, and any registration naming a script outside `.claude/`.
- **Why missed:** each test was checked by passing on a correct hook, never by failing on a broken one, and each
  leaned on the machine it ran on: a Python on PATH, a warm cache, an unset global setting.
- **Prevent:** give every branch of a gate a row that runs on any machine (a sandbox copy of the hooks with
  `PYBIN=""` appended to `_pybin.sh` takes Python away portably); run each new test against a mutant of the code it
  guards and watch it fail; build a test's inputs fresh (a temp copy of the modules, a scratch repository whose
  local config sets what the code reads); and make a scan assert that it covered what it claims (4e now fails a
  registration naming a script it cannot find).
- **Source:** the #680 and #681 review, 2026-09-26 (mutant H10; the 4e probes); `tools/test_hooks.sh` 4e, 7c
  and 7e; `tools/tests/test_pushjudge.py` (`CliTests`).

### A hook registered by a relative path stops running after a cd (#690, 2026-09-26)
All 27 `settings.json` registrations named their script as `.claude/hooks/<name>.sh`. Claude Code runs a hook
command in the session's current directory, and a Bash `cd` into a project subdirectory persists across tool
calls, so after `cd tools` every hook failed to start with "No such file or directory". The harness treats that
as a non-blocking error: the call ran with no force-push guard, no commit gates and no confirm prompts. The #680
review proved it live (a trunk force push reached git after `cd tools`; 33 such lines in the session's debug
log) and in a sandbox where the anchored form refused from the subdirectory. The skill-frontmatter hooks of
`/freeze` and `/investigate` had always anchored on `${CLAUDE_PROJECT_DIR}` and kept working.
- **Why missed:** every test ran hooks from the repo root, and the catalog recorded "cwd = the MAIN tree
  regardless", which holds for a `cd` inside the same command, not for one that persists.
- **Prevent:** register every hook as `"$CLAUDE_PROJECT_DIR"/.claude/hooks/<name>.sh`, and test a gate the way
  the harness runs it: the registered command string through `bash -c`, from a subdirectory
  (`tools/test_hooks.sh` 7j).
- **Source:** issue #690; `docs/reference/hooks-catalog.md`; the review evidence in
  `E:\repos\taom-improve\scratch\680\review\bash\` (desktop).

### A "hung game" may be the Modding Kit: identify the process before the dump (#692, 2026-09-27)
A Custom Battle's TAOM log stopped mid-fight, and the only `TaleWorlds.MountAndBlade.Launcher` process was Not
Responding with a core busy and its memory doubling. It was dumped (20 GB, the editor frozen for 61 s) and the
user was told to end it. The stack was the Modding Kit (`bin\Win64_Shipping_wEditor`) generating the settlement
distance cache from a Qt button, legitimate work. The game (a separate PID) had already been closed at its
victory screen: its `rgl_log_<pid>.txt` ended on "You have won the battle!" and a focus change, with no crash
record.
- **Why missed:** the process name matched and the log timing fit a hang; the image path and the game's own
  engine log were not read until after the dump.
- **Prevent:** `/native-crash-triage` Phase 2b step 1: read the PID's image path and match it to the session's
  `rgl_log_<pid>.txt` before dumping, and never tell the user to end a process that has not been identified.
- **Source:** issue #692 playtest; `rgl_log_37324.txt` (game) against PID 60988 (editor), desktop.

### Temporary diagnostics stay strippable: no rule, no logger and no sealed-type unwrap lives in them (2026-09-28)
The Creature Bandits playtest diagnostics were meant to be deleted after sign-off, but by review time the folder owned
the "creatures are never prisoners" decision, the spawner's only error logger, a `[diag]` WARNING the spawn fallback
depended on, and a sealed `Agent` unwrap inside `SpiderAttackService`; its lines had also pushed the brood behaviour
to 218 lines. Following the written strip recipe would have deleted the prisoner rule or left dangling references.
- **Why missed:** each piece was added during a live spike where the diag facade was the nearest place with the data
  or a static logger. The "log comprehensively, then strip" lesson says what to log, not where the code may live.
- **Prevent:** a decision the game needs lives in the feature's rules or hooks, and only its counter goes to the diag
  folder (`CreatureBanditAgents.RefusesPrisoner` calls `CreatureBroodCampaignDiag.NotePrisonerRefused`). Error logs go
  through a logger outside the folder (`CreatureBanditLog`). Diagnostics are called from boundary code that already
  holds the engine object, never from a service. The feature doc keeps a "Stripping the diagnostics" list of every
  call site outside the folder, updated with each new call.
- **Source:** `docs/reviews/rca-creature-bandits-2026-09-28.md`, findings 3, 4, 5 and 15.

### A verification gate that checks one root while its generator reads another must report UNVERIFIED (repeat)
`ARMOUR_CLASS_TABLE_DRIFT` checked for `<game_modules>/LOTRLOME_Armory`, while `generate_armour_classes.generate()`
read `rebalance_armor.ARMORY_DIR`, which honours only `$BANNERLORD_GAME_DIR`. With the roots apart, or the generator
finding nothing, the pass returned no issue and the validator printed PASS.
- **Why missed:** a repeat of the 2026-09-18 silent-XSD-gate lesson (tooling lens rule 9): a new gate was written with
  two roots and one check.
- **Prevent:** every gate that delegates to another tool compares the root that tool reads with the root it was asked
  to check, and reports "NOT verified" on a mismatch, an empty result or an exception. Test the mismatch.
- **Source:** `docs/reviews/rca-armour-acquisition-2026-09-27.md` row 4 (Tooling).

### A scanned registry keys a definition on the document the engine loads, never on an element's shape
`taom_schema._scan` took every `<Item id>` row in any ModuleData XML as an item definition. Phase one of armour
acquisition added the first TAOM files whose rows share that shape (the armour config's `<NamedWeapons>` and the
2,860-row `armour_classes.xml`), so those ids defined themselves: the named-weapon check and 15 ladder weapon picks
could never fail, and a troop wearing a retired piece the class table still listed passed `BROKEN_ITEM_REF`.
- **Why missed:** the registry was correct for every file that existed when it was written; the gate's own tests
  used a mocked registry, so nothing ran it over a config that quotes ids.
- **Prevent:** a registry built by scanning counts only the documents the engine loads as that type (an `<Items>`
  root for items), and a test builds the REAL registry over a fixture that quotes an id in a config.
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` row 1 (Tooling).

### A tool kept in two places drifts: keep one canonical copy and make the other forward to it (2026-09-29)
The creature-animation toolkit lived twice: `tools/blender/harness.py` in the repo and
`E:\LOTRAOMAssets\Elephant\_refine_tools\harness.py`, which the skill told agents to exec. On 2026-06-13
`add_ear_flap()` was added to the live copy only, so the repo copy, the one under review and test, was
missing a function the elephant idle depends on, and nothing noticed for three and a half months.
- **Why missed:** both copies were "the toolkit"; the doc named the live path, the repo kept the
  reviewed one, and no check compared them.
- **Prevent:** one copy is canonical (the repo, where review and tests run); any other location holds
  a one-line forwarder (`exec(open(<canonical>).read(), globals())`, or `runpy.run_path` for a CLI)
  and the original as a backup, and the docs name only the canonical path.
- **Source:** `docs/reviews/adopt-ecc-2026-09-29.md` Step 6; `tools/tests/test_blender_harness_gait.py`.

### Removing an MCP server means every scope that declares it (2026-09-29)
Deleting the `github` entry from `.mcp.json` left the server loaded: the `github@claude-plugins-official`
plugin, enabled in `.claude/settings.json`, ships a `.mcp.json` declaring the same server. The other way
round, the `blender` and `substance-painter` servers existed but never loaded: `claude mcp add --scope
local` had stored them under the repo's old `C:` path in `~/.claude.json`, and the repo moved to `E:`.
- **Why missed:** a server's identity was read from one file, while Claude Code assembles it from the
  project `.mcp.json`, every enabled plugin, and the user and local scopes keyed by project path.
- **Prevent:** to add or remove a server, grep the plugin caches for its name as well as `.mcp.json`, and
  prove the result from inside a restarted session with `/mcp`, not from a shell in another folder.
- **Source:** `docs/reviews/adopt-ecc-2026-09-29.md` Step 4 and Step 6; `docs/reference/mcp-servers.md`.

### A Visual Studio launch deploys the whole working tree, refs to held-back Armory items included (2026-09-29)
To keep a load test to two Armory mesh swaps, four new items were held out of the live Armory while the repo already
named them. The launch came from Visual Studio, which builds and deploys the working tree (MSBuild 19:22:05,
`TAOM.dll` 19:22:11, the game 19:22:23), so the deployed `harad_elephant_rider` rolled two rosters whose HorseHarness
named nothing: 14 of 29 elephants spawned bare, with no platform and no crew (`wears harness 'none'`). An earlier
session under that debugger ended with no crash log and no Windows error event; whether the debugger caught a native
crash is unestablished (the repo's default Visual Studio profile, `Main/Properties/launchSettings.json`, debugs managed
code only).
- **Why missed:** "nothing deploys until a build" was reasoned about the session's own build commands, while the
  maintainer's launch path is itself a build.
- **Prevent:** land Armory items before any repo data that names them (a `BROKEN_ITEM_REF` means the tree is not
  launchable), and when a session ends with no crash record, ask whether a debugger was attached, and what it showed,
  before reading the silence as a clean exit.
- **Source:** TAOM logs `taom_debug_2026-09-29_19-22-43.log` and `_19-29-26.log`; `docs/features/elephant.md`
  "Package the Armory".

### A subagent's issue number is a claim: check it against the tracker (2026-09-29)
A builder subagent tagged the elephant change "#694" in five comments across code and tests. #694 is the troll
bandits, and no issue existed for the work; every other `#694` in the tree was the trolls'.
- **Why missed:** the brief named no issue, and the agent filled the gap with the most recent number in its context.
- **Prevent:** brief a subagent with the issue number or say there is none, and grep its diff for `#[0-9]+` before
  accepting it.
- **Source:** the KEYforce art session, 2026-09-29 (`Main/Features/Elephant/`).

### A backup written beside a live module file ships with it: write it to the quarantine (2026-09-29)
The 14 backups for the KEYforce wiring went in as `*.bak-keyforce-2026-09-29` beside the live Armory files, and
`.bak` breaks the Cloudflare distribution ([module-backup-sweep.md](../../reference/module-backup-sweep.md)). They were
moved to `E:\Bannerlord_Backups\module_bak_sweep_2026-09-29\` with their hashes checked, before any package.
- **Why missed:** the XML I/O convention says to back up before a destructive write and never with an `.xml`
  extension, but not where; the sweep doc says where, and nothing links the two.
- **Prevent:** write a live-module backup straight to `E:\Bannerlord_Backups\module_bak_sweep_<date>\<Module>\<same
  relative path>`, or run `pwsh tools/sweep_module_backups.ps1 -Apply` before a package.
- **Source:** `docs/reference/lotrlome-spider-mount-changes.md` "2026-09-29".

### Before hand-editing a data file, check who writes it; an owned file goes through its owner (2026-09-29)
A one-off translation script inserted rows by cloning an anchor line. Two of its targets are generated:
`taom_troop_name_strings.xml` (its header says "Do not hand-edit; re-run the generator") and the 12
`tools/translation_cache/*.json` (sorted on every save by `translate_with_claude.py`). The content was right and the
order was not, so the next save by either owner would have landed a reorder hunk in an unrelated commit. The same
session rewrote one sentence of the `/armory-audit` skill to forbid editing the mirror and left the file's second
mention of the mirror in place.
- **Why missed:** the script checked bytes and parse, not ownership; the skill fix edited the sentence that misled,
  not the rule.
- **Prevent:** read a file's header and `tools/README.md` for a generator before editing it, and run the owner
  (`generate_name_localization_strings.py --apply --category troop`, `translate_with_claude.save_cache`). When changing
  a policy sentence, grep the same file for its other mentions.
- **Source:** `docs/reviews/rca-keyforce-art-wiring-2026-09-29.md` F7 and F8.

### Re-read an approved design's text before building it, and record every departure (2026-09-30)
Realm Borders built its war map from memory of the approved proposal and drew every war alike; the text said
"relative to the player, coloured with `NameplateRelationPalette`". Four other points had drifted the same way,
unrecorded, until the review compared build to text.
- **Why missed:** the design had been discussed at length, so building from memory felt safe.
- **Prevent:** re-read each approved proposal before its part is built; keep a departures table in the feature
  doc with the reason for each.
- **Source:** `docs/reviews/rca-realm-borders-2026-09-30.md` finding 9.

### Grep the feature for a source's name before writing its provenance row (2026-09-30)
The Kingdom Borders row named only the renderer, while `BorderLook` carried the mod's own Heraldic defaults and
said so in its comment, and the campaign behavior checked the mod's module id.
- **Why missed:** the row was written from memory of the most visible derivation.
- **Prevent:** grep the changed files for the source's name and ids, and name every hit in the row or its detail.
- **Source:** `docs/reviews/rca-realm-borders-2026-09-30.md` finding 8.

### A look session's console knobs get a ship pass before the review (2026-10-01)
The parchment map was found by trying materials, slots, flags, render orders and orientations live from the
console. When the session settled, the knobs, the comments written at guess time, the doc and the player's way to
turn it off still reflected the open questions: seven commands in a 261-line entry point, comments contradicting
what the game had shown, and no MCM switch for a full-screen overlay on by default.
- **Why missed:** each knob was small and added mid-session; nobody re-read the whole once the answers were in.
- **Prevent:** when a look session settles, turn each knob into a constant or a setting, re-read every comment
  written before the answer, give players a switch for anything on by default, and write the doc section, then
  review.
- **Source:** `docs/reviews/rca-realm-borders-parchment-2026-10-01.md` findings 3, 5, 6, 10 and 11.

### A plan item dropped mid-build is struck from the issue that promised it, in the same step (2026-10-01)
#701 was filed before implementation and promised a `[MissionPerf] corpses=` field and a campaign-map advisor. The
field was dropped (it duplicates `agents` minus `active`) and the advisor moved to the main menu, both for good
reasons recorded only in chat; the issue kept promising them, and whoever closed it would have looked for a field
that does not exist.
- **Why missed:** the departure was a simplicity call made mid-build, and the issue, written first, was not on the
  list of things to update.
- **Prevent:** when a planned item is dropped or moved, edit the issue body (and the feature doc's departures)
  in the same step, not at close.
- **Source:** `docs/reviews/rca-battle-corpses-2026-10-01.md` finding 2.

### A container that resolves while it registers fixes the order of its whole graph (2026-10-01)
`FactionMapIoC` resolves its culture-stage hook inside its own registration (`IoC.cs:111`), which builds FactionUI's faction-screen launcher and everything its constructor takes. The #704 takeover gave the launcher's pick service Player Switcher's hero picker, whose adapter takes UncapturableHeroes' registry, registered 102 lines later (`IoC.cs:213`): DryIoc would have thrown inside `IoC.Configure`, before the main menu. The feature's wiring test passed, because it registered substitutes for every cross-feature dependency before resolving anything.
- **Why missed:** "a real container resolves it" was satisfied by a container in which everything already existed; the order in which `IoC.cs` registers is the thing that can fail, and substitutes registered up front erase it.
- **Prevent:** when a feature's types are resolved during another feature's registration, its wiring test registers only what `IoC.cs` has registered by that point, in that order, and resolves the type there (`FactionUIWiringTests.TheLauncher_ResolvesWhileFactionMapRegisters_BeforeTheUncapturableRegistryExists`). A new constructor dependency on such a type is checked against that point; reach a later registration through `Lazy<T>` (the `CampService` precedent), never by moving registrations in `IoC.cs`.
- **Source:** `docs/reviews/rca-faction-ui-takeover-2026-10-01.md` T0.

### A script promoted from the scratchpad into `tools/` gets the tool conventions read first (2026-10-03)
`tools/build_battle_scenes.py` was prototyped in the session scratchpad and then written into `tools/`. Its first version wrote `sp_battle_scenes.xml` without parsing it and without a `--check`, so a table with an empty region, every cell claimed, or `--` in a region name produced `map_indices=""` or a broken comment, exited 0, and would have stopped every campaign from starting (the engine `int.Parse`s each token, uncaught). `.claude/rules/moduledata-validation.md` already demands both ("parse the result before writing it", and the generator's own `--check` as the gate for generated XML).
- **Why missed:** that rule loads when a `tools/**` file is read. A scratchpad prototype matches no `paths:` rule, and the script reached `tools/` through a write, not a read, so the convention entered context only after the script existed. The second instance of a rule existing but not firing for a new writer (2026-08-28 was the first).
- **Prevent:** before promoting a scratchpad script into `tools/`, read `tools/README.md` "XML I/O convention" and `.claude/rules/moduledata-validation.md` (reading any `tools/*.py` loads the rule). A generator lands with parse-before-write, a `--check` that exits 1 when the committed output is stale, and a no-install test that compares the committed file with what the generator would write.
- **Source:** `docs/reviews/rca-battle-scene-regions-2026-10-03.md` finding 2.

### A timing stamp reads its clock outside its own work: start after its setup, end before its lines
The `[Lifecycle]` dispatch line (plan 040) started its clock before the stamp swapped every listener by
reflection and read the end only after it had written every handler and event line, each a synchronous
INFO flush. Three texts then called `ms - listeners_ms` the engine's receivers. The sibling `[LoadXml]`
path read its end tick before logging and was right.
- **Why missed:** the stamp was reviewed for having its lines and totals, not for what each window
  contains; the oracle's fake clock never advanced while logging, so no test could see it.
- **Prevent:** in a stamp, take the end tick first in the closing call and start the window after any
  setup the stamp itself does; pin it with a test whose logger (and adapter) advance the fake clock. A
  sentence that says what a difference of two numbers is cites the clock reads that bound it.
- **Source:** `docs/reviews/rca-load-time-stamps-2026-10-02.md` row 1 (Standards, Engine, Efficiency, Data flow).

### A once-only reason line has one latch per reason, and every path that writes it does what it says
`[Lifecycle] per-handler timing off for this session` was written by a gate, clock, logging or restore
fault that turned nothing off, and those faults spent the line's single latch, so a later real
switch-off logged no reason. The settings gate beside it returned "off" from a catch with no line at all.
- **Why missed:** D6 was checked for the existence of once-only reason lines; nobody listed each caller
  of the line and checked the consequence it states, and a catch returning the off value was read as
  fail-safe rather than as a disable path.
- **Prevent:** for each reason line, list every writer and confirm each one does what the text says;
  give unrelated faults their own line and latch (the X3 and C5 "stamp fault" shape); a catch that
  returns the off value logs why, once or on change. Pin each with a test that a second reason still
  logs after the first.
- **Source:** `docs/reviews/rca-load-time-stamps-2026-10-02.md` rows 2 and 3 (all six lenses).
- **Repeated (Settlement Services, 2026-10-23):** a constant latch key on a `Reuse.Singleton` service logged the
  first fief's bad number and then nothing for any fief for the rest of the process. Key the latch by the subject
  it reports (here the fief id), and say in the comment how long it lives. Source:
  `docs/reviews/rca-settlement-services-2026-10-23.md` finding 2.

### Evidence for a flag comes from the same parse that raised it (2026-10-02)
`perf_runs.py` raised `MEMORY_PRESSURE` from `triage_battle_load.py`'s strict `[MemSample]` parser but chose the line to show with its own looser `memLoad=(\d+)%` scan, so the cited line could be one the flag never read; its docstring said `[MemSample]` was never re-implemented.
- **Why missed:** the evidence was added later as "find the line to print", a separate small scan beside the parse that decides the flag.
- **Prevent:** derive a flag's evidence from the parsed records that raised it (or from the same parser, line by line); a second regex for one fact is a fork that drifts.
- **Source:** `docs/reviews/rca-perf-runs-parser-2026-10-02.md` F6.

### A parser rule change prints its diff per tag over the real corpus, not only for the tag that motivated it (2026-10-02)
`perf_runs.py`'s new value rule (a value runs to the next space-led `key=` outside brackets) was written for `[Doctrine]`'s lists and checked over the 30 installed logs as "rows identical outside extra_tags, 489 values kept whole". The same rule also folded `[MapLoad]`'s seven per-kind party counts into `parties` (92 values, 644 keys) and would fold `[EnlistDiag]`'s presence snapshot into `verdict`; neither the commit, the doc nor the review record said so.
- **Why missed:** the comparison counted the change where it was expected and summed the rest into "identical rows"; nothing printed which other tags' fields moved.
- **Prevent:** when a parsing rule changes, run the old and new parser over the real corpus and print values changed, keys dropped and keys added per tag and key; every tag in that list is either intended (and pinned by a test on its real line) or a bug. Check producers on unmerged branches too when the rule is generic (plan 040's `phase=GameInit total`).
- **Source:** `docs/reviews/rca-perf-runs-parser-2026-10-02.md` R2.

### A report a tool promises never changes the exit code is still on the exit-code path (plan 035, 2026-10-02)
The release packager's new scene listing printed every shipped scene folder name. Under a piped stdout, which is
cp1252 on Windows, a name outside the code page raised `UnicodeEncodeError` out of `main`: a clean dry run exited 1,
and a real run stopped before the copy, although the change and its docs promised the report never changes the exit
code. This is the third cp1252 stdout crash in TAOM tools, after `rebalance_troops.py`'s delta glyph and the #647
hook extraction (both earlier in this file).
- **Why missed:** "never changes the exit code" was checked as "adds no `return` or `raise`"; a print of a name the
  tool did not write is a way out of `main` too. Every scene name on disk is ASCII, so no real run showed it.
- **Prevent:** a tool that prints names it reads from disk calls
  `sys.stdout.reconfigure(errors="backslashreplace")` (and stderr) at the top of `main`, guarded with
  `hasattr(stream, "reconfigure")` for in-process tests. A section promised to be report-only runs inside its own
  `try/except Exception` that prints the failure and goes on. Test both: a child run with
  `PYTHONIOENCODING=cp1252` and a non-ASCII name, and a report patched to raise
  (`tools/tests/test_package_release.py`, `TestSceneShaderCacheCli`).
- **Source:** `docs/reviews/rca-release-shader-cache-check-2026-10-02.md` F1.

### A performance stage carries a measured cost, and is re-weighed after the stages before it land (2026-10-02)
Plan 037 Stage D added a transpiler, a thread-static hand-off, a fallback and four log formats to skip one
cache-backed distance read per positively scored town on a caravan's infrequent re-think, reversing a reviewed
"cheap enough" decision (`rca-caravan-trade-2026-07-04.md` row 2) on a call count, not a time. Stage B1
reordered two MCM toggle reads that Stage A, one commit earlier, had already made a cached field read. Six
review lenses rejected D under the simplicity criterion and B1 bought nothing; both were removed.
- **Why missed:** the plan costed each call site in isolation and before the earlier stages existed, and the
  build step's contract asked for parity, not for a fresh simplicity verdict once the code was written.
- **Prevent:** a performance stage states its win as a measured or bounded time (a profile, or the callee's
  cost times its real frequency), never a call count multiplied out. A stage that reverses a reviewed
  decision needs new evidence the review lacked. Before building stage N, re-state stage N's win against the
  code as stages 1 to N-1 left it; drop the stage when the win no longer dominates its cost.
- **Source:** `docs/reviews/rca-campaign-hot-paths-2026-10-02.md` findings 1 and 2.

### Every branch where an audit tool degrades writes a reason row, and a STOP check reads the whole output (2026-10-02)
Plan 038's battle equipment audit had a reason-code table, a run-log line per code and a test that every code it emits has a consequence, yet 82 loose textures counted 0 bytes with no line: the size fallbacks it inherited from the map tool set only flags (`HEADER_UNDECODED`, `NO_PIXEL_DATA`) in one TSV column. An empty selection exited 0 the same way, and a troops-file error crashed before `run.log` said why. The plan had made an undecoded loose header a STOP; the executor checked it on one sampled row.
- **Why missed:** the consequence test proves the table covers the codes the source emits; it cannot see a branch that emits none. A flag reads like reporting but never reaches the log, and a sampled STOP check passes whenever the sample is a good row.
- **Prevent:** list every branch where the tool substitutes, skips or sizes by formula, and every input that can come out empty or unreadable, and give each a reason row or an abort line with exit 2 (`TEXTURE_SIZE_FROM_HEADER`, `TEXTURE_SIZE_UNKNOWN`, `abort reason=NO_TROOPS_SELECTED`). Run a plan's STOP condition as a query over the whole output (`awk` over the TSV's flags column), not on an example row.
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` R1, R4, R7, R15.

### When one index keeps two maps over the same items, every consumer resolves through the map that carries the precedence rule (2026-10-02)
`AssetIndex.add_item` swaps its name map to the `EmAssetPackages` copy of a Native texture that holds the pixels, but its guid map keeps the first copy it saw, the `AssetPackages` stub with the same guid. The map tool resolves textures by name; the battle tool resolved them by guid through a material, so 338 textures named the stub's pack and carried a false `PIXELS_NOT_IN_PACKS`. Every byte check passed, because the header formula equals the pixel segment.
- **Why missed:** the replacement rule lives in one map; the second consumer reused the other map, and a byte oracle cannot see a wrong source that yields the right number.
- **Prevent:** when a shared index holds two lookups over one item set, read `add_item` (or its equivalent) for any rule that touches only one of them, and resolve through that one, or re-resolve (`index.get(kind, item.name)` when the guid matches). Check metadata columns (pack, flags), not only bytes, against a second reader.
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` R2.

### A tool that writes into a folder it may reuse deletes its own previous outputs first (2026-10-03)
Plan 038's audit wrote seven files into one folder, `sides.tsv` only when sides were given. A run without sides left the previous run's `sides.tsv` beside fresh tables, and a run that aborted left the whole earlier set beside a `run.log` that said it had failed. The report and the log described the current invocation correctly, so a careful reader was safe; anything that read a TSV alone read another run's numbers. Every test built its fixture in a fresh folder.
- **Why missed:** a first-run test cannot see a stale file, and the optional output (`sides.tsv`) and the abort path were each tested only for the transition from nothing.
- **Prevent:** for every tool that writes into a configurable folder, delete the tool's own previous outputs by name after the refusal checks and before the log opens (never the folder's other files; `_remove_previous_outputs`), and test the second run: one with fewer outputs and one that aborts, the second also checking the log holds only its own run.
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` Codex pass, X3.

### A plan's precedence choice is checked against the repository's engine record, and models the engine's unit of choice (2026-10-03)
Plan 038 specified packed-first for `--loose-assets` (the `AssetPackages` copy wins, the loose one is listed as also-in), and the executor built and tested exactly that. `docs/reference/armory-guide.md` had recorded since 2026-09-01, from the engine's own log, that the engine loads a module's `Assets` tree and ignores the cooked packs it also ships, and that art deleted from `Assets` is broken in game whatever a stale pack holds. The first review filed the conflict as a LOW decision for the maintainer, Codex raised it again, and the decision settled on the engine. Reversing the iteration order would not have been enough: it would still have kept names only a stale pack holds. The engine chooses per module tree, so the index now does too.
- **Why missed:** a plan choice reads as a requirement to the executor and as a decision to the reviewer, and nobody grepped the guide for the rule it contradicted.
- **Prevent:** when a plan fixes a precedence or fallback order for an offline model of the engine, grep `docs/reference` and the lessons for that rule before building, and name in the plan the source that settles it. Model the engine's unit of choice (a module's tree), then record what the model skipped as a reason row (`COOKED_TREE_NOT_READ`).
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` Codex pass, X4.

### A merge of parallel branches drops text and doubles tests without a conflict: replay every branch's additions and the merged test set (2026-10-04)
The perf programme's integration trial merged 18 reviewed branches. Three passages a branch had added were gone (plan
039's narrowing of a PatchShield lesson, plan 028's crash-capture facts, plan 039's per-target PatchShield table), and
git auto-merged two overlapping tests from plans 028 and 041 into one class, one a subset of the other with a stale
comment. A conflict resolved by keeping one side's paragraph leaves no marker for the other side's facts, and two tests
added at different places in a file merge cleanly.
- **Why missed:** the trial's lost-hunk check recorded the table's drop but did not raise it, because its rows named a
  patch another branch had deleted and so read as obsolete; it compared lost lines, not doubled tests; and the fixups
  swept for one deleted patch by name, not for every member the deleting branch removed.
- **Prevent:** after an integration merge, replay every branch's added lines against the merged tree and raise every
  drop; stale-looking content is rewritten for the merged tree, not dismissed. For each test file more than one branch
  touched, list the merged tests and compare their assertions for one that is a subset of another. For each member a
  merged branch deleted, grep the whole tree for its name.
- **Source:** `docs/reviews/rca-perf-integration-fixups-2026-10-04.md` F2, F3 and F4;
  `plans/_audit/2026-10-02-perf/evidence/merge-map.md`.

### A review round is every lens in scope; stopping after the first wave is a partial review (Race Abilities, 2026-10-04)
Round 1 of the Race Abilities review ran the defect wave (standards, engine compatibility, data flow, XML) and stopped. Efficiency, completeness and design never looked, and round 2's efficiency lens then found a HIGH per-frame allocation and four MEDIUM hot-path costs in code round 1 had passed.
- **Why missed:** the first wave's findings were fixed and the round was treated as done; the deep-review table runs completeness and design always and efficiency whenever C# changed.
- **Prevent:** run every lens the table puts in scope, in waves of four. When a round must stop early (a usage limit, Mike's call), its RCA names the lenses that did not run, and the next round starts with them.
- **Source:** `docs/reviews/rca-race-abilities-2026-10-04.md` R20 to R24, "Root-cause pattern 2".

### A memory card's "UNCOMMITTED" is a claim about the past: grep the release commit before saying what ships (v2.0.33, 2026-10-04)
Before the v2.0.33 cut this session told Mike that nine untranslated `taom_tr_*` strings were unused by shipped
code. The Tournament Rewards memory card said "UNCOMMITTED, review owed"; in fact Mike's mixed commit `9e2a39f4` had
carried the whole feature to trunk two days earlier, registered in `FeatureModules.cs:23`, with no review.
- **Why missed:** the card was read as current state; nothing in git flags a feature that reached trunk without a
  review record.
- **Prevent:** before telling Mike what a release contains, grep the code at the commit being released (`git grep
  -n <key> <sha> -- Main`), and for each feature in the range check that a review record exists
  (`docs/reviews/rca-*`). A card that says UNCOMMITTED for files `git log` shows on trunk is stale: update it.
- **Source:** `docs/reviews/rca-tournament-rewards-2026-10-04.md`, "How it shipped unreviewed"; the Mouth of
  Sauron's gear went the same way (`docs/reviews/rca-mouth-of-sauron-gear-2026-10-04.md`).

### Pick a release number no channel already carries (v2.0.33 renumbered as v2.0.34, 2026-10-04)
v2.0.33 was tagged and pushed while the testing channel already held an untagged v2.0.33 build of 2026-10-02
(`bc39f6e4` plus uncommitted work, by its DLL stamp), so a tester's "v2.0.33" was not the tagged code. Mike asked for
v2.0.34; the same happened with v2.0.31 on 2026-09-26.
- **Why missed:** the release pre-flight checked git tags only; an untagged channel build is invisible to git.
- **Prevent:** `/release` Phase 1 item 4b reads the `<Version>` of every `E:\LOTRAOM_Releases\<channel>\Modules\TAOM`
  before choosing the number.
- **Source:** the v2.0.34 release commit `18a4e402`.

### A mesh-editing tool's guard lists what it may edit; a run that changes nothing writes nothing (2026-10-04)
`strip_upper_mesh_channels.py` refused only names with a head, eye or mouth token, so hands, arms and body meshes,
whose 26 hand-pose channels the repo requires, passed and would have been stripped. A run with nothing to strip still
re-exported the FBX and replaced the live file. Its siblings already refuse a no-op.
- **Why missed:** the guard was written as a denylist sized to the two meshes in hand, and the tool was not checked
  against the conventions of the tools it was copied from.
- **Prevent:** guard a mesh-editing tool with an allowlist of the mesh kinds it exists for, tested with real names
  of the kinds it must refuse; refuse before any export when the edit would change nothing.
- **Source:** `docs/reviews/rca-mouth-of-sauron-gear-2026-10-04.md` M1 and M2 (Tooling lens).

### At an engine bump, resolve the RELEASED TAOM.dll against the new engine, not only a fresh build (v1.5.4, 2026-10-05)
v1.5.4 replaced a five-parameter `TooltipProperty` constructor with a six-parameter twin. The source
compiled, every binding gate passed and the fresh build resolved, while the testing channel's v2.0.33
`TAOM.dll` still called the removed member on 21 tooltip sites.
- **Why missed:** each bump gate checks source or the fresh build. A compile binds whatever overload the
  new engine offers, and the binding tests resolve TAOM's patch targets, not its call sites.
- **Prevent:** `/engine-bump` Phase 1 step 5. Read every engine `MemberRef` of each channel's released
  `TAOM.dll` with System.Reflection.Metadata, resolve it by name and full signature against the installed
  assemblies, and use a fresh build as the negative control. Check a claim about what a binary calls
  against its metadata, never a decompile of it: optional parameters are invisible in source, which is how
  a review lens blamed the wrong build.
- **Source:** `docs/reviews/rca-engine-bump-v1.5.4-2026-10-05.md` F1 and "The false positive"; #736.

### A removed binary lives on in the install and every channel folder until something refuses it (2026-10-05)
Removing NativeSkinFixes deleted `MinHook.x64.dll` and `TAOM.NativeSkinFixes.dll` from the repo, but
copies stayed in the dev install's Client, Server and wEditor bin folders and in all three release
channels, and the packager classified them COPY. The next package would have shipped MinHook without the
BSD-2 notice the same change removed. `BehaviorTreeWrapper.dll` went the same way on 2026-05-24.
- **Why missed:** deploys never delete, the removal edited only the repo, and the only defence was a
  manual prune step whose keep-list still counted the deleted files.
- **Prevent:** add any binary the repo stops shipping to `RETIRED_BINARIES` in `tools/package_release.py`,
  which refuses it (dry runs included), and sweep the install and the channel folders as part of the
  removal, with a backup.
- **Source:** `docs/reviews/rca-engine-bump-v1.5.4-2026-10-05.md` F2.

### A scratch tool rebuilt at every bump needs a parse count, or "0 unresolved" means "0 of what I read" (2026-10-05)
The bound-member body diff, rebuilt per bump as "forty lines", parsed snapshot rows with a regex that
skipped every target carrying a generic-arity backtick: 27 of 292 rows, one a real change, while it still
reported 0 unresolved. It also ran before the snapshot was regenerated.
- **Why missed:** the tool counted what it compared, never what it skipped, and the skill told each bump
  to rewrite it.
- **Prevent:** regenerate the API snapshot first, then run the archived script and require its
  `unparsed=0` (`/engine-bump` Phase 3). Promoting it into `tools/` with a row-count test is a follow-up
  on #736.
- **Source:** `docs/reviews/rca-engine-bump-v1.5.4-2026-10-05.md` F4.

### "Blocked on an upstream publish" is a check with a time stamp, not a state (2026-10-05)
At 08:2x NuGet had no v1.5.4 BUTR reference assemblies, and the bump wrote the red test off as blocked.
BUTR published `1.5.4.123627-beta` for all five packages later the same day; the review found it.
- **Prevent:** re-check the NuGet flat-container index before writing "blocked" into a doc or a commit
  (`/engine-bump` Phase 4 step 7).
- **Source:** `docs/reviews/rca-engine-bump-v1.5.4-2026-10-05.md` F6.

### A skill that wraps a script the model already runs is a description tax that rots (2026-10-08)
Over seven weeks of transcripts, 21 of 45 skills had no call: the model ran `taom-src.ps1` about 5,100
times and `lint_docs.py` about 2,100 times directly, and fixed 301 build errors without `/build-fix`.
Several unused skills had drifted into wrong instructions (`xslt-check` mapped five vanilla files to a
module that lacks them; `lord-skills` called a merged XSLT lord dead code). The recurring mistakes were
caught by gates, never by skill text.
- **Why missed:** skills were added per workflow and never measured, and an unused skill fails silently.
- **Prevent:** before adding a skill, check whether the model already does the job by running the script;
  measure Skill-tool calls in the transcripts before keeping one. A gate beats skill text.
- **Source:** `docs/reviews/skill-usage-audit-2026-10-08.md`.

### A dry run and the patch that adds it are chained with `&&` (2026-10-08)
- **Why missed:** a heredoc patch meant to add a `--dry` flag to a doc-fix script failed on mangled backslashes (the
  known heredoc trap), and the next command on the same shell line ran the unpatched script, which ignored `--dry`
  and wrote 13 docs while review agents were still reading them.
- **Prevent:** write scripts with the Write tool and give a script its dry-run mode when it is written; chain
  dependent shell steps with `&&` so a failed step stops the rest.
- **Source:** `docs/reviews/rca-yotthani-adoption-2026-10-08.md` finding 28.

### Read engine types only from vanilla modules: a third-party mod can bundle engine DLLs (2026-10-14)
The first v1.5.5 body diff reported 509 changed members. The installed Coop module ships 40 v1.5.4
`TaleWorlds` and `SandBox` DLLs of its own, `tools/decompile_bannerlord.ps1` decompiles every module's
bin, and so `_modules_build` held a second, stale copy of every engine type. The new side indexed two
definitions of each type, and the tool joined both bodies, so every member compared one body against two.
- **Why missed:** the decompile and the lookup tools treated "a file under `_modules_build`" as "engine
  source", and the calibration run (v1.5.3 to v1.5.4) predated the Coop module.
- **Prevent:** `engine_body_diff.py` and `check_engine_member_refs.ps1` read engine assemblies only from
  vanilla modules (`test_third_party_engine_copy_is_ignored`). `decompile_bannerlord.ps1` and
  `taom-src.ps1` do not yet: `taom-src` probes module bins in name order, so `Coop` wins lookups before
  `SandBox` and `StoryMode` (follow-up in `rca-engine-bump-v1.5.5-2026-10-14.md`). Never quote an engine
  type from a non-vanilla `_modules_build` file or a `taom-src` hit under `Modules\Coop`.
- **Source:** v1.5.5 engine bump, 509 false CHANGED rows.

### "Installed" is not "effective": prove a guard can see the failure it targets (2026-10-14)
`SubModuleConstructionGuard` put a Harmony finalizer on `MBSubModuleBase` constructors and
`Module.AddSubModule` to swallow a third-party SubModule constructor failure. It logged "installed" on
every launch: 526 installs since 2026-05-27, 0 logged swallows. It could never fire. `Install()` ran from
`OnSubModuleLoad`, after `Module.LoadSubModules` had constructed every SubModule, and on v1.5.5 the only
`MBSubModuleBase` constructor is 7 bytes with no fields, so a derived class's initialiser exceptions never
reach it. The class was deleted in the v1.5.5 bump.
- **Why missed:** a clean log read as proof of safety, and no test or log line could tell "nothing
  threw" from "the guard was never in position".
- **Prevent:** a guard needs proof it can see the failure it targets: the patched method can actually
  throw, and the install precedes the guarded event. Install time against the event's time is the first
  check; a deliberately failing fixture is the second. Count swallows against installs over a long
  window before keeping one.
- **Source:** v1.5.5 engine bump deep review.

### A check must fail on inputs it could not read, never report 0 of what it read as clean (2026-10-14)
The v1.5.5 deep review found the new tools passing in states where they had checked nothing:
`check_engine_member_refs` and `engine_body_diff` could report clean on a missing directory, on an
assembly that was never indexed, or when the "old" baseline was the same build as the new one.
- **Why missed:** each tool counted hits against what it did read, so an empty or unreadable input gave
  0 hits and a green result.
- **Prevent:** every check reports how many inputs it read against how many it expected, and exits
  non-zero on a missing directory, an unindexed assembly or a same-build baseline. A positive control
  (a build known to miss) and a negative control (a fresh build) sit beside it.
- **Source:** v1.5.5 engine bump deep review (`check_engine_member_refs`, `engine_body_diff`).
- **Recurred the same day (#791):** `bind_orc_goblin_locomotion.py --check` built its plan from the clips on
  disk, so an Armory reinstall (no clips and no rows) matched an empty plan and read "0 problems"; and
  `--apply` with a wrong clips folder would strip every bound row and pass its own post-write check. Now
  `--check` fails a set with no clips unless `--allow-no-clips`, and `--apply` refuses to drop a bound row
  unless `--allow-shrink` (`docs/reviews/rca-orc-goblin-locomotion-2026-10-14.md` W2-1, W2-2). A reinstall
  gate must treat "nothing to check" as the failure it exists for.

### Class an item by its own `Type`, never by the file it sits in (2026-10-14)
`derive_armor_tiers.build_armory_index` took every `<Item>` with an `<Armor>` child from the Armory's slot
files and gave it the file's slot. Harad's art drop filed four camel bardings (`Type="HorseHarness"`) in
`body_armors.xml`, so the regenerated `armour_classes.xml` classed them as body armour and 12 heavy Harad and
Shaghana chests upgraded into the elite barding. The table's `--check` said "current", because the
generator had produced exactly that.
- **Why missed:** every earlier slot file held only its own Type, so file and Type never disagreed, and the
  class table's only gate compares the table with the generator's own output.
- **Prevent:** `rebalance_armor.CHARACTER_ARMOUR_TYPES` filters the index at its source, so its consumers
  (the class table and the tier map) see only character armour; the restat writer walks the files itself
  (`rebalance_armor.process_file`) and still needs the same guard (a follow-up). A temp-Armory test pins the
  filter, and a
  live test checks that every row and every upgrade link of the committed table is character armour of one
  Type. A generator's `--check` proves the output is what the generator makes, not that it is right: give it
  an invariant test on the output too.
- **Source:** `docs/reviews/rca-orc-goblin-locomotion-2026-10-14.md` W1-2.

### TpacTool v0.5.1 binds `Save($out, 2)` to `useOriginalChecksum = true`, silently (2026-10-14)
ShortJake's TpacTool v0.5.1 changed `AssetPackage.Save` to `Save(string newFilePath = null, bool
useOriginalChecksum = false, int tpacVersion = 2)`. PowerShell converts the old call's `2` to `$true` for
the bool and uses the default version, with no error. The bytes came out the same only because
`OriginalUnknownChecksum` is never filled.
- **Why missed:** a two-argument call still compiles and runs; only reading the new signature shows the
  shift.
- **Prevent:** every call passes all three, `Save($out, $false, 2)`; `TestTpacSaveCallsPassThreeArguments`
  in `tools/tests/test_gen_troll_anim_clips.py` fails any `.Save(` call in `tools/*.ps1` with another count.
  After a library update, diff every public signature the scripts call (ilspycmd) before the first run.
- **Source:** `docs/reviews/rca-orc-goblin-locomotion-2026-10-14.md` (TpacTool switch).

### A vendor's clip name is not evidence: check every gait's loop and Root path before binding it (2026-10-14)
The WildMesh3D pack names its forward gaits `_F`. The mountain goat's `TrotFast_F`, `RunFast_F`, `HoppingFast_F`
and seven unnamed `A_F_*` clips move the Root bone 0.8 to 3.4 m sideways while turning 20 to 145 degrees, and
its `WalkFast_F`, `RunSlow_F` and `TrotSlow_F` never close their loop; three warthog gaits hold the same broken
data under three names. The first clip plan picked them by name, and all of them passed every retarget check
(export, bone order, frame 0 at rest), because none of those checks looks at the loop.
- **Why missed:** the first survey measured loop closure over every bone, so face and helper bones drowned
  the signal (the deer's `RunFast_F` read 30 degrees from two chest helpers that drive nothing), and its pelvis
  "yaw" means nothing on a rig whose pelvis bone points straight up.
- **Prevent:** before binding a gait, measure its loop per MAPPED bone and its Root bone path from the first
  to the last frame; over about 1 degree, or any Root travel, it is not a forward loop. A broken gait borrows
  a clean `horse_skeleton` clip from a similar animal (the warthog runs on the boar's, the goat gallops on
  the deer's): [wildmesh-mounts.md](../../features/wildmesh-mounts.md) "Broken vendor gaits".
- **Source:** #794.

### A closed loop repeats frame 0 at its end, so frame 0's predecessor is `loop - 1` (2026-10-14)
`measure_animalia_clips.py` found a hoof plant as the rising edge `zs[i] <= lo and zs[i - 1] > lo`. For
`i = 0`, `zs[-1]` is the closing frame, which repeats frame 0, so a contact that starts on frame 0 never
registered. Four WildMesh walks and trots measured 3 plants for 4 hooves, and `gen_animalia_anim_clips.ps1`
refused them (a walk or trot needs 4).
- **Why missed:** none of the seven measured Animalia clips plants a hoof on frame 0.
- **Prevent:** take the predecessor cyclically, `zs[(i - 1) % loop]`; a re-measure of the Animalia elk gives
  the committed values unchanged.
- **Source:** #794.

### The clip generator counts 30 fps and root motion; a pack with neither breaks both silently (2026-10-14)
`gen_animalia_anim_clips.ps1` sets a clip's Duration to its frames / 30, and the measure read travel from root
motion only. The Animalia clips came out of Unreal at 30 fps with root motion. The WildMesh3D clips run at 24 or
25 fps and play in place: Blender's FBX importer takes the file's frame rate, so the retarget kept 24 fps and a
clip would have played up to 25 per cent fast in game, and every gait measured 0 m of travel.
- **Why missed:** the first pack happened to satisfy both assumptions, so neither was ever tested.
- **Prevent:** `export_blend_pack.py --fps 30` samples each source clip at its own time and bakes it at 30 fps
  (length kept, pose within 0.07 degrees); the measure takes the planted hoof's slide when the root does not
  move (`"travel_mode": "stride"`).
- **Source:** #794.
- **Corrected 2026-10-15:** "pose within 0.07 degrees" held only for clips whose length is a whole number of output
  frames. The fixed-rate steps stopped 0.2 to 0.4 source frames short of the closing pose on the others, a 2.6 to
  7.7 degree loop seam on 5 of 17 gaits; `sample_times` now spreads the samples from the first frame to the last
  ([rca](../rca-wildmesh-mounts-2026-10-15.md) row 10).

### Port the sibling tool's refusal tests before writing its code (#794, 2026-10-15)
`apply_wildmesh_armory.py` was written from `apply_animalia_armory.py` with a fresh test file. Its Monsters step was
re-typed around a new three-state helper, where "none of the ids present" meant "insert", and for a file the tool
creates whole that turned an empty or self-closing `lotr_monster_wildmesh.xml` into "nothing to do": `--apply` would
have written five Horse items naming undefined Monsters. The sibling refuses that case, and its test for it
(`test_a_monsters_file_missing_one_monster_is_refused`) was one of four never ported. The same week the WildMesh
exporter skipped the detached-run handling its two same-commit Blender siblings carry.
- **Why missed:** the #646 lesson below asks for "a synthetic-tree test of its dry run and its refusal paths", and
  the new tool had one; but its refusal paths were the new code's, so the test proved what was written, not what
  the sibling had learned to refuse.
- **Prevent:** when a tool clones a sibling, copy the sibling's test file first and adapt every case to the new
  tool, RED, before writing its code; a case you drop gets a one-line reason in the test file. A tool that creates a
  file whole treats that file existing without its content as corruption, never as "already done".
- **Source:** [rca-wildmesh-mounts-2026-10-15.md](../rca-wildmesh-mounts-2026-10-15.md) rows 1, 9 and 12.

### A gate checks the artefact against its source, never against itself (#794, 2026-10-15)
Three WildMesh gates passed exactly the broken input they existed for. `gen_animalia_anim_clips.ps1 -Verify` compared
each clip's `Source2` with its own master, so three masters the Kit had compiled one frame short read ok=96; the
writer's parity test skipped when the Monsters file was missing, which is what a reinstall leaves; and the exporter's
round trip compared rest poses, so a loop seam left by the resample never showed.
- **Why missed:** each check was written to confirm the stage's own output was well formed, and none named the
  upstream fact the output had to match.
- **Prevent:** for each gate, write down the fact upstream of the artefact (the measured frames, the recipe, the
  source's closing pose) and assert against it: `-Verify` now reports SHORT when a master lacks a measured frame,
  and the parity test fails, not skips, whenever the Armory is installed. A gate skips only when the thing it reads
  is absent from the machine, never when the artefact it guards is missing.
- **Source:** [rca-wildmesh-mounts-2026-10-15.md](../rca-wildmesh-mounts-2026-10-15.md) rows 2, 3 and 10.

### Blender's FBX exporter truncates time, so the Kit can drop a clip's last frame (#794, 2026-10-15)
Blender 5.2.2 writes key times as `(frames / fps * FBX_KTIME).astype(np.int64)` and take stops as
`int(convert_sec_to_ktime(...))` (`io_scene_fbx/export_fbx_bin.py:2328`, `:2064`, `:3480`). For some frame counts
the float product lands just under the exact tick: the last key sits one tick short of its frame, and the Kit
compiled 11 of 153 checked masters one frame short (6 WildMesh, 5 Animalia), each loop then jumping a whole frame
step at its wrap.
- **Why missed:** the clip and its master looked complete to every check; only the frame count against the
  measure showed the loss.
- **Prevent:** the horse-skeleton retarget exports inside `tools/blender/fbx_exact_times.py`'s `exact_fbx_times()`,
  which rounds both conversions to the exact frame tick, and records `ktime_fixed` per clip. Any other Blender
  pipeline that feeds the Kit (`retarget_mannequin_to_human.export_clip`, the troll and human clips) has the same
  exposure until it does the same: a follow-up.
- **Source:** [rca-wildmesh-mounts-2026-10-15.md](../rca-wildmesh-mounts-2026-10-15.md) row 2.

### A hoof plant is the start of a full stance, not the first touch (#794, 2026-10-15)
`measure_animalia_clips.py` took the first frame a hoof came within 2 cm of its lowest point, so a 2 to 4 frame toe
scuff before the stance won: the boar walk's right fore planted at 0.6 instead of 0.9714, two footsteps on one
frame and none at the stance, and the elk walk-back's front hooves likewise.
- **Why missed:** `Get-MeasureProblem` counted the plants and never looked at their spacing.
- **Prevent:** `plant_start` keeps only contacts at least half as long as the hoof's longest and takes the
  earliest of those, the loop read as a circle.
- **Source:** [rca-wildmesh-mounts-2026-10-15.md](../rca-wildmesh-mounts-2026-10-15.md) row 11.

### A kit catalog written from thumbnails is a hypothesis: measure it before building on it (#797, 2026-10-15)
`docs/kitbash/erebor/` described the Erebor kit from rendered thumbnails. Measured in Blender, 14 of its claims were
wrong in ways that break a building: the castle wall module is 20 m, not 3 m; the castle tower is square, not round;
`Roof_Top` is a flat deck plate, not a ridge cap; `Roof_Cor_Tri` is the facet over a chamfered corner, not a valley
fill; the wall letters are not one material family across the kit; `Pillar_A` is 46 m tall, not short.
- **Why missed:** a thumbnail shows shape but not size, pivot, slope or which way a piece rises, and the catalog was
  never checked against the authored buildings that use the pieces.
- **Prevent:** before composing from a kit, measure every piece (`tools/oneoff/blender_catalog_erebor.py`: bounds,
  pivot, slopes, openings by ray grid) and mark each catalog claim measured or inferred.
- **Source:** issue #797; `docs/kitbash/erebor/meshes.md` "What the old catalog got wrong".

### Prove a kit's import frame against authored placements before reusing their offsets (#797, 2026-10-15)
The engine reads every Erebor source FBX turned 180 degrees about Z from Blender's FBX import. Offsets read from the
TAOM_Map prefabs and used as-is in Blender splay the roof panels outward: `dwarf_house_b` rebuilt at 21.1 x 15.1 m
instead of a closed 15.8 x 10.0 m hall. The 1.5 m hip corner rising toward its panel row and the bastion landing on
the merlon face only work with the rotation.
- **Why missed:** a single piece looks right in any frame; only a join between two asymmetric pieces shows the error,
  and nobody had rebuilt an authored building outside the editor.
- **Prevent:** rebuild one or two authored prefabs in Blender under each frame reading
  (`tools/oneoff/blender_render_erebor_prefab.py --mode both`) and keep the one that closes. For an export, compare
  its raw storage with the kit source (`tools/oneoff/fbx_frame_compare.py`: axis header, node transform, vertex
  bounds) so the engine is known to read both the same way.
- **Source:** issue #797; `docs/kitbash/erebor/design-patterns.md` "The frame rule",
  `docs/kitbash/erebor-buildings.md`.

### An export refuses on its own failed check, and never moves the live file first (#797, 2026-10-15)
The Erebor building exporter moved the live FBX aside before it built anything, so a missing piece
left the live folder with no FBX at all. Its own checks (tier triangles against the sum of the
parts, `.NNN` material names) only logged a warning and the run still said "ok".
- **Why missed:** the warn-only checks came with the Lond Cirion assembler it was adapted from; the
  move-first backup was new in the adaptation (the source writes once, at the end, with no
  backup). No run had failed, so nothing showed either.
- **Prevent:** check inputs, build everything, and raise on any failed self-check before the first
  live write; stage the output outside the live folder, back the old file up by copy, then copy the
  new one in. Test the refusal with a stub `bpy`: the live bytes unchanged and no backup written
  (`tools/tests/test_erebor_assembler.py` `ExportRefusalTests`).
- **Source:** `docs/reviews/rca-erebor-kitbash-2026-10-15.md` A1, A2.

### Clear a detached tool's DONE marker before parsing arguments, and delete it before launch (#797, 2026-10-15)
The MS-Store Blender launcher returns at once. A script that deletes its old `DONE.txt` only after
parsing arguments leaves the previous run's "ok" in place when an argument is rejected, and a
caller that polls straight after launch reads that old verdict and its old JSON.
- **Why missed:** second time in two days. The orc and goblin RCA (W2-3, 2026-10-14) fixed it per
  tool in docstrings and README rows, so no rule reached the next tool written from another
  template.
- **Prevent:** the caller deletes the marker before every launch (say so in the docstring, the
  `tools/README.md` row and any build prompt), and the script clears it before `argparse`.
- **Source:** `docs/reviews/rca-erebor-kitbash-2026-10-15.md` A3;
  `docs/reviews/rca-orc-goblin-locomotion-2026-10-14.md` W2-3.

### Read a prefab transform the way the native reader does: matrix forms first, and keep the scale's sign (#797, 2026-10-15)
The native prefab reader tries `rotation_mat`, then `non_orthogonal_rotation_mat`, then
`rotation_euler`. The Erebor miner and the prefab rebuilder read only `rotation_euler`, so about
1,500 kit placements counted as unrotated. The miner also took the scale from column lengths,
which drops its sign, and the join test placed the mirrored second ramp of `dwarf_tower_ramp_a`
(scale -1, 1, 1) at yaw 180, which puts its battlement on the wrong face.
- **Why missed:** the reader was matched to the managed `ApplyEulerAngles`, and the first prefabs
  read used neither matrix form.
- **Prevent:** before a tool reads prefab transforms, list every attribute the native reader
  accepts and test each, including a negative scale; flag a placement with a negative determinant
  instead of folding it into a turn.
- **Source:** `docs/reviews/rca-erebor-kitbash-2026-10-15.md` H1, H2.

### Take a probe's test region from the layout the assembler writes, never from a constant tuned on the first building (#797, 2026-10-15)
The building probe tested each gable up to eave + 1.5 m, the house's rise. On the barracks (3 m
rise) it stopped at z 7.3 of a gable that reaches z 9, and on the Gondor 45 degree roofs it covered
about 4 of 9 m2, while both reported the gables closed.
- **Why missed:** the constant was right for the building it was written against, and a ray that
  is never cast cannot fail.
- **Prevent:** the assembler writes every dimension the probe needs into the layout file (eave
  and half sizes derived from the placements, `ridge_z` as the eave plus the declared rise), and
  the probe reads them; a test asserts the values for every building.
- **Source:** `docs/reviews/rca-erebor-kitbash-2026-10-15.md` G2, A6.

### A gate that runs only inside Claude Code does not gate a plain-git commit (Harad repair, 2026-10-15)
`08b30bfc4` replaced the Harad troop tree with plain git and `776054c0c` followed it; the commit hooks fire only in
Claude Code and CI was removed on 2026-10-05 (`c8d69a0dc`), so neither commit met a gate. The first Claude commit after
them was refused for 7 skill regressions and 6 career-kit drifts, with 6 C# tests red as well. The eye-of-Sauron and
WildMesh RCAs of 2026-10-14 and 2026-10-15 record the same red trunk.
- **Why missed:** each gate was written and tested for Claude-driven commits; nothing checks a commit made elsewhere.
- **Prevent:** when a session meets a red gate on a file it did not touch, `git log` that file first: a commit from
  outside Claude Code is the usual source, and the repair starts from its diff. A gate for every committer (a
  repository git hook, a required check on the GitHub remote, or CI) is Mike's decision and owed as an issue.
- **Source:** [rca-harad-repair-2026-10-15.md](../rca-harad-repair-2026-10-15.md) pattern A.

### A join test for part families must count only faces between placements (Gondor kit, 2026-10-15)
The Erebor join test placed one mesh per piece and counted every shared face as a join defect. Run on the Gondor kit,
where a part is several sub-objects (`.wall`, `.stonebrick`, `.window`), it reported z-fight on a plain 3 m wall run
(0.375 m2) that came from the faces one part's own `.wall` and `.stonebrick` share by design.
- **Why missed:** the tool's unit of geometry (one object) stopped matching the kit's unit of placement (one prefix).
- **Prevent:** tag each placed mesh with its placement index and report pairs inside one placement apart
  (`intra_part`); `tools/oneoff/blender_test_erebor_joins.py` does this now. After the split the wall run reads 0 m2
  and the real defect stands out: the authored 90 degree corner, 3.38 m2 of outward-facing coplanar end caps.
- **Source:** `docs/kitbash/gondor/design-patterns.md` "Join matrix (tested)".

### A side heuristic cannot orient a part that sits wholly on one side of its origin (Gondor buildings, 2026-10-15)
`gondor_buttress_a_clean` hangs in local -Y from its mounting plane. Placed with the Lond Cirion `wall()` helper, which
turns a part by `detail_side()` (the side with more vertices), every buttress went inside its wall: none showed in the
render, and the probe found about 6 m2 of same-facing faces per buttress on the wall planes (46.8 m2 on one barracks
face).
- **Why missed:** the Lond Cirion barracks used the same call and was judged by renders of the facade, where an absent
  buttress looks like a plain wall.
- **Prevent:** orient a one-sided, origin-anchored part from its measured bounds (the side its bbox centre lies on
  faces out: `buttress()` in `blender_assemble_gondor_buildings.py`), never from a vertex-count heuristic; read the
  z-fight per plane with `tools/oneoff/blender_zfight_attribution.py`, which names the two materials of each shared
  plane and whether a ray along its normal leaves the building.
- **Source:** `docs/kitbash/gondor-buildings.md` "Deliberate choices" and "Known open".

### A Blender loader that filters names itself drops what the shared part rules keep (Gondor kit review, 2026-10-15)
The prefab renderer and the join tester each kept their own name filter ("base unless it parses as a LOD") while the
catalog used `kitbash_kits.group_parts`. The filter dropped a bare `.lod` and a LOD-only sub-object, so the 45 degree
gable was tested and rebuilt without its infill plate, the exact Lond Cirion trap the shared rules exist for; two
documented verdicts (rule 5 holds, the gable join is clean) rested on that test.
- **Why missed:** the generalisation added `--kit` to each tool but left two copies of the rule set beside the
  tested one; "A tool kept in two places drifts" (2026-09-29) already named the class.
- **Prevent:** a loader takes its object list from the shared rules (`kitbash_kits.base_names`), never from a local
  regex; an assembler that selects geometry another way asserts that both agree on every placed part.
- **Source:** [rca-gondor-kitbash-2026-10-15.md](../rca-gondor-kitbash-2026-10-15.md) F1.

### A probe must read every layout fact the builder writes (Gondor kit review, 2026-10-15)
The Gondor assembler wrote `ridge_z` into each layout file; the probe never read it and kept a fixed 26.57 degree band,
so the top half of both 45 degree gables was never ray-tested while the doc reported "0 open rays".
- **Why missed:** the field was added for the probe, but no check looked for a written field without a reader.
- **Prevent:** when a builder adds a field to a probe's input, change the probe in the same step and record the
  coverage it buys (here 732 to 1,624 rays per 45 degree gable building); a coverage number in a doc names its band.
- **Source:** [rca-gondor-kitbash-2026-10-15.md](../rca-gondor-kitbash-2026-10-15.md) F2.

### A trim's top is a moulding: measure its cover before calling it flush (Gondor buildings, 2026-10-15)
"Top flush with the storey line" left the wall top coplanar with the trim. A fixed 1 cm lift still left 8.2 m2 of the
hall's wall top open to the sky: the 6 m trim's top slopes up to 2 cm below its bbox top over the wall line, and the 3 m
trim has V-grooves between its blocks that a sparse sample missed.
- **Why missed:** the bbox top was taken for the top surface, and z-fight was read as an area, not as visibility.
- **Prevent:** measure the cover by down-rays every 2 cm over the wall band and raise the trim by its deepest dip plus
  5 mm (`trim_lift()`); judge coincident faces by a ray along each face's normal (exposed, covered, below grade).
- **Source:** `docs/kitbash/gondor-buildings.md` "Deliberate choices".

### Sort what a parallel importer creates before grouping it (Gondor kit review, 2026-10-15)
Blender's native FBX importer creates objects in a varying order: two catalog runs of the same folder listed one
part's decals in a different order, and "the first base wins" would have picked a different base on a collision.
- **Why missed:** the Erebor parity runs happened to be stable, so nothing showed that the order was not.
- **Prevent:** a grouping function sorts its input names first (`group_parts` for prefix kits) and a test proves the
  result is independent of the input order; diff two runs of the same input before trusting a parity check.
- **Source:** `tools/tests/test_kitbash_kits.py` `test_prefix_grouping_does_not_depend_on_the_import_order`.

### Measure texel density before choosing a UV method (Carn Dûm map icon, 2026-10-16)
The Tripo prep picked its UV layout on island count, use and folded faces only; texel density was never measured, so
nobody could tell that its 186-island layout put 2.3 times the pixels per metre on some faces as on others. The lead
artist's method (seams on edges sharper than 50 degrees, one texel density) fixed density (1.24) but cut the decimated
mesh into 3,992 islands at 7% use.
- **Why missed:** the probe reported what the first throne pilot needed, and a method that is right on a clean low poly
  was assumed right on a decimated one.
- **Prevent:** every UV probe reports `texel_p95_p5` beside islands, use and folds, and a method is chosen against the
  targets in `ue-to-bannerlord-asset-pipeline.md` (use at least 40%, density at most 2.5, folds under 1%), by numbers
  on the mesh at hand.
- **Source:** the Painter retexture variant in `docs/reference/ue-to-bannerlord-asset-pipeline.md`.

### Painter refuses every scripted color in a Legacy project (Carn Dûm map icon, 2026-10-16)
Eight color-space values (None, `""`, `sRGB`, `Linear`, every `GenericColorSpace`) all failed with "Can't use a non
legacy color space with a legacy color managed project", for both a material parameter and a fill layer.
- **Why missed:** Painter creates Legacy projects by default, and nothing in the Python docstrings says that mode
  cannot take a color from Python.
- **Prevent:** create scripted projects with `tools/painter/painter_new_project.py`, which sets `OCIO` for the create
  call. When a native error repeats, probe every variant in one script before guessing a fourth time.
- **Source:** `docs/reference/substance-painter-mcp-setup.md` "Painter 12.1.5 API traps".

### Count the change before you call the cause (Carn Dûm map icon, 2026-10-16)
A 47k-triangle candidate had 943 UV charts; the guess was split vertices on its Tripo seams (27,675 vertices against an
expected 23,600), and a weld was added. It merged 0 of 27,675 vertices there and 24 of 930,709 on the other mesh.
- **Why missed:** the vertex-to-triangle ratio of a single closed shell was applied to a mesh made of many shells.
- **Prevent:** log the before and after count of any repair and remove it when it changes nothing; the weld was
  deleted in the same session.
- **Source:** the prep log lines `[weld] verts 27675 -> 27675` and `930709 -> 930685`.

### A preview must not assume every optional bake exists (Carn Dûm map icon, 2026-10-16)
`blender_prep_tripo_prop.py` crashed in its preview after a successful export, because a basecolor-only Tripo source
skips the roughness and metallic bakes and the preview loaded them unconditionally.
- **Why missed:** every earlier source shipped all four Tripo maps.
- **Prevent:** a consumer of optional outputs checks each one exists; the preview now skips what was not baked.
- **Source:** `build_preview_material` in `tools/oneoff/blender_prep_tripo_prop.py`.

### Scratchpad scripts are not a workflow (Carn Dûm map icon, 2026-10-16)
The first Painter pass ran from session-scratchpad scripts with one asset's paths written in, so nobody could repeat it.
- **Why missed:** each script began as a probe and grew into a step.
- **Prevent:** once a probe becomes a step, move it into `tools/` with its inputs as arguments, then re-run the whole
  chain from the repo copies and diff the output against the scratch run (here a mean difference under 0.25 of 255).
- **Source:** `tools/painter/`, `tools/blender/probe_fbx.py`, `render_painter_preview.py`, `compare_prop_candidates.py`.

### A renderer that draws back faces hides a mesh wound inside out (Carn Dûm map icon, 2026-10-16)
Every box the icon builder made (houses, merlons, the gate block, the portcullis bars) had all six faces wound inward
through nine versions. Blender's viewport and Cycles draw back faces, so every render looked right; a Bannerlord
material culls them unless it carries `two_sided` (the Gundabad icon materials do not), so every box would have shown
inside out on the map.
- **Why missed:** each primitive was checked by eye in renders, and no step tested face orientation.
- **Prevent:** test winding by geometry, not by render: `tools/blender/unwrap_texture_sets.py` reports a face that no
  sky ray sees along its normal but rays see along the reversed one. It found 5,906 inverted faces before the fix and
  175 crevice faces (0.7 m² in all) after.
- **Source:** `tools/oneoff/blender_build_carn_dum_icon.py` `obox`; `unwrap_texture_sets.py` `visibility`.

### Calibrate a scripted colour against its export (Carn Dûm map icon, 2026-10-16)
Four paint rounds came out lighter than written. A Painter fill takes the numbers as linear values whatever the
`Color`'s tag says, so 0.11 stone exported at about 0.37.
- **Why missed:** the `Color` object reported a correct conversion, and Blender's tone mapping and a broken normal map
  hid the albedo, so each round changed the recipe instead of testing the value.
- **Prevent:** before tuning colours, export one flat fill of a known value and read the PNG (0.2 came back 0.486,
  which is sRGB(0.2)). Judge paint by the exported albedo, measured or rendered emission-only, never by a lit render
  alone. Label a measurement by its colour space: `image.pixels` of an 8-bit PNG is sRGB, not linear.
- **Source:** `tools/painter/painter_stacks.py` `rgb()`; the traps table in
  `docs/reference/substance-painter-mcp-setup.md`.

### False-colour a layer to see what it covers (Carn Dûm map icon, 2026-10-16)
Three rounds of stronger mortar, streaks and block tone changed nothing visible. One export with each layer in a flat
red, green or yellow showed why at once: `bricks_01` is white in its joints, so `invert=1` painted the blocks, and a
soot layer driven by an AO baked 11 m deep covered whole walls.
- **Why missed:** each round adjusted strengths and judged the lit render, which cannot show which layer covers what.
- **Prevent:** when a layer seems to do nothing, give it a flat false colour through the recipe's ARGS, export the set
  and look. Size every feature in texels too: under 2 texels (about 18 cm at 11 px/m) it vanishes.
- **Source:** `tools/painter/painter_stacks.py` (colours overridable by ARGS); `painter_new_project.py` `ao_distance`.

### Margins, not distortion, limit a hard-surface UV layout (Carn Dûm map icon, 2026-10-16)
Smart UV Project cut the icon's towers set into about 5,000 islands a few pixels wide; with their margins they covered
5% of the tile. One island per part (a box as a cross, a spike as one strip) covered 51%.
- **Why missed:** one run's stat counted the stacked hidden islands at full size and showed coverage above 1.0, which
  read as overlap, not as margin waste.
- **Prevent:** report visible islands and visible px/m per set, and read the layout image before tuning anything else.
- **Source:** `tools/blender/unwrap_texture_sets.py` `net_seams`; the table in the pipeline doc's rebuild variant.

### Write a detached script's completion file from one shared wrapper, on every exit (Carn Dûm map icon, 2026-10-16)
Third time in three days (after the orc and goblin RCA W2-3 and the Erebor kitbash RCA A3). Five Blender scripts each
wrote their own `DONE.txt`: the icon builder wrote "ok" before its FBX export, three scripts wrote nothing on an
exception and left the previous file, and the FBX probe never removed its old JSON. A caller that polls the detached
Store launcher reads each of these as success.
- **Why missed:** the two earlier lessons fixed the pattern per tool, and each new script started from another
  template.
- **Prevent:** a Blender script that a caller polls runs its body inside `tools/blender/blender_job.py` `job()`. It
  removes the old report first, writes "ok" only when the block returns, and writes "error" with the trace on any
  exception, `SystemExit` included. Read the output folder with `flag_value` before `argparse`.
- **Source:** `docs/reviews/rca-carn-dum-icon-tooling-2026-10-16.md` #3; `tools/tests/test_blender_job.py`.

### A tool's default output never points into a live module (Carn Dûm map icon, 2026-10-16)
`convert_tripo_prop_textures.py` defaulted `--dst` to the live `TAOM_Map\AssetSources\Scenes\Mordor\textures` and
replaced files there with no backup, so a run without `--dst` wrote into an unversioned module.
- **Why missed:** the default came from the first prop's run, and the script was extended twice without a read of its
  defaults.
- **Prevent:** a path into the game install is a required argument, never a default, and an existing file is replaced
  only with `--force`. Before you extend a script, read its argument defaults.
- **Source:** `docs/reviews/rca-carn-dum-icon-tooling-2026-10-16.md` #1; `tools/tests/test_convert_tripo_prop_textures.py`.

### A step written for one item refuses many (Carn Dûm map icon, 2026-10-16)
The rebuild route exports 7 texture sets. The converter, written for one, took the alphabetically first set (the
256 px openings) under the mesh's name, dropped the other six and exited 0.
- **Why missed:** the converter and the skill's handoff predate the route that sends many sets into them.
- **Prevent:** a step that takes one item from a folder counts its matches and fails on zero or several, unless it
  handles each one. Here each set becomes `t_<set>`, and `--stem` must match exactly one set.
- **Source:** `docs/reviews/rca-carn-dum-icon-tooling-2026-10-16.md` #2.

### Label an estimate as an estimate, with its inputs (Carn Dûm map icon, 2026-10-16)
The docs said 10 to 15 px per metre "is what the map shows at full zoom". By `MapCameraView` that density matches the
default camera distance, and full zoom needs about 50. Two more engine claims (the `_s` AO, back-face culling) came
from memory and were wrong.
- **Why missed:** the density was arithmetic on a guessed camera distance, and nothing marked it as a guess.
- **Prevent:** a number derived from assumptions says "estimate" and gives its inputs (here the camera constants and
  the 0.15 icon scale), so the next reader can check it. An engine claim cites the code or the shader
  (`evidence-over-claims.md`).
- **Source:** `docs/reviews/rca-carn-dum-icon-tooling-2026-10-16.md` #6 to #8; `docs/kitbash/map-icons.md`.

### Seat each builder face on what hides it (Carn Dûm map icon, 2026-10-16)
Each terrace riser and the outer wall's faces ran from 1 m under the ground to their top in one quad. Most of each face
was hidden, but the per-face visibility pass kept the whole face at full density.
- **Why missed:** visibility is judged per face, and no report showed hidden area kept at density.
- **Prevent:** start a face where the geometry that hides it ends (a riser on the terrace below, the wall on its talus),
  and read `hidden_kept_m2` per part in the unwrap report. In v11 this raised the town set from 9.7 to 11.9 px/m and
  the walls set from 11.8 to 12.9.
- **Source:** `docs/reviews/rca-carn-dum-icon-tooling-2026-10-16.md` #5; `tools/blender/unwrap_texture_sets.py`
  `set_stats`.

### Stage a file two sessions append to by hunk, and read the staged diff before committing (2026-10-16)
A port's lessons commit staged `docs/reviews/lessons/data-content-cultures.md` whole. A concurrent session had appended
its own lesson (Erebor dresses) to the same file, so that lesson went to origin with a gate its session had not yet
committed.
- **Why missed:** `git add <file>` is right for a file only one session touches; lesson files, `tools/README.md` and
  `docs/INDEX.md` are appended by every session. The staged diff was not read before `git commit`.
- **Prevent:** for a shared file, stage only your hunks (build the index blob from `HEAD` plus your edit and
  `git update-index --cacheinfo`, since `git add -p` is interactive), then read `git diff --cached` for every staged
  file before committing. A heading that is not yours in that diff stops the commit.
- **Source:** [rca-keyforce-harad-javelins-2026-10-16.md](../rca-keyforce-harad-javelins-2026-10-16.md) second review, finding 5.

### A guard that refuses must run before the first write, and cover every block the tool rewrites (2026-10-16)
`generate_starter_kit.py` gained a refusal for marker blocks holding another author's rows. It ran inside the
stylesheet step, after the item files and the pieces block were already written (a refused revert had deleted both
`starter_kit.xml` files), and it did not cover the pieces block at all.
- **Why missed:** the guard was added where the reported block is rewritten, and only for the kind of block that
  had gone wrong; the tool's older shrink guard, a pre-flight, was the pattern to follow.
- **Prevent:** a tool that writes several files computes and parses every new text first and writes last; a new
  refusal goes into that pre-flight. List every block the tool rewrites or deletes and test the guard on each, with
  a byte snapshot of the whole tree after the refusal.
- **Source:** [rca-keyforce-harad-javelins-2026-10-16.md](../rca-keyforce-harad-javelins-2026-10-16.md) second review, findings 1 and 2.

### A cap of zero must be a cap, most of all on paid calls (2026-10-16)
`translate_with_claude.py --max-entries 0` meant "no cap" (`if args.max_entries and ...`), and a negative value
sliced all but one entry into the paid phase. Someone deferring translation would reach for exactly those values.
- **Why missed:** a truthiness test on an int treats 0 as unset; no test covered the boundary.
- **Prevent:** test a limit with `is not None`, reject negatives, and pin 0 and -1 with tests that patch the provider
  call to raise. For "do the free half only", add a flag that returns before the paid phase (`--seed-only`).
- **Source:** [rca-keyforce-harad-javelins-2026-10-16.md](../rca-keyforce-harad-javelins-2026-10-16.md) (D6 and the second review).

### A generator's own header carries no count (Gondor scenes, 2026-10-17)
The generated `sp_battle_scenes.xml` header said "The eight taom_* scenes" after two more joined, and the first
rewording carried a new count and an unmeasured claim.
- **Why missed:** `--check` compares the file with what the generator writes, so a stale sentence inside the
  generator passes it; the CLAUDE.md ban on "counts nothing computes" covers tiers 2 and 3, not a tool's output.
- **Prevent:** a generator's header names the class of what it writes and points to the doc that holds the history;
  a number in it must be computed by the generator in the same run, or left out.
- **Source:** [rca-gondor-field-scenes-2026-10-17.md](../rca-gondor-field-scenes-2026-10-17.md) finding 2.

### An opt-in strict flag is a dead gate once the state it waits for arrives (repeat, 2026-10-18)
`bind_orc_goblin_locomotion.py --check` passed when an orc gait variant had vanished with its clips; only
`--check --require-variants` failed it, a flag added the day before for "once the variants are imported". The import
happened the next morning, and `/armory-audit` and the live test still ran plain `--check`, so a reinstall could drop
the per-soldier gaits with both gates green.
- **Why missed:** the strict mode was correct, but it waited for a future state, and nothing tied that state to the
  callers. Repeat of "The safe invocation is the default invocation" (2026-09-25).
- **Prevent:** make the strict check the default and give the early state the opt-out (here `--allow-no-clips`, which
  already meant "before the Kit import" for the race sets). A flag that must be added "once X happens" is a TODO with
  no owner.
- **Source:** [rca-orc-gait-install-2026-10-18.md](../rca-orc-gait-install-2026-10-18.md) finding 1.

### A state change is a moved fact: grep the old state's phrases (repeat, 2026-10-18)
The orc gait install and the probe default flip changed three facts (the variants exist, the probe is on, the in-game
run happened). Eleven statements of the old facts survived the edit pass across `INDEX.md`, `feature-map.md`, two
feature docs and an interface comment, and the rollback still described the state before the install.
- **Why missed:** the pass edited the lines it remembered. Third application within a month of "When a fact moves,
  grep every statement of it" and "A change's sweep has two halves".
- **Prevent:** when an install, a flip or a run changes a state, grep the old state's own words ("off by default",
  "not imported", "owed", the old count) across `docs/`, `.claude/` and `tools/README.md` before the review, and
  re-read every procedure (rollback, restore) written before the change.
- **Source:** [rca-orc-gait-install-2026-10-18.md](../rca-orc-gait-install-2026-10-18.md) findings 2, 3, 12 and 14.

### A temporary default needs an exit the release reads (2026-10-18)
The swing probe went on by default "while the swing clips are tested", with the exit only in a code comment. The
setting is absent from the last release, so the next one would ship it on; `EnableEnlistmentDiagnostics` went on
"temporarily" on 2026-08-28 and shipped on in v2.0.34.
- **Why missed:** the flip was treated as a local test convenience, and no release step reads code comments.
- **Prevent:** put the exit where a release looks: an **Owed** line in the feature doc and the commit body (which
  `/release` turns into the changelog), with the trigger stated ("before the next release or before any `act_taom_*`
  code reaches the Armory"), plus an issue when the maintainer wants one.
- **Source:** [rca-orc-gait-install-2026-10-18.md](../rca-orc-gait-install-2026-10-18.md) finding 4.

### Gate test data where packages are made, not only in the repo (repeat, 2026-10-18)
The five WildMesh test riders were deleted from the repo to pass `/release` pre-flight 5, but the testing channel
already carried a v2.0.35 package cut from the install two hours earlier, with the riders registered: testers could
pick five `[Test]` troops in Custom Battle. Every channel package is made from the install, and deploys never delete.
- **Why missed:** the #646 fix made the blocker a pre-flight line, and that line greps `Main/_Module`. A package made
  outside `/release` passes no pre-flight at all. Second time test riders reached a player-facing surface.
- **Prevent:** `tools/package_release.py` refuses a package whose shipped ModuleData defines a `taom_test_` id, dry
  runs included, so the dry run on any channel folder catches it. Restore test data into the install only, and
  deploy before anyone packages.
- **Source:** [rca-wildmesh-rider-removal-2026-10-18.md](../rca-wildmesh-rider-removal-2026-10-18.md) finding 1.

### Explain a generator's unexpected diff before you discard its output (#886, 2026-10-18)
`tools/snapshot_api_surface.ps1` regenerated `patch-targets.md` with one row nobody expected, so its output was thrown
away and the header was set by arithmetic. The row was a real omission: commit `2410aec51` added two Diplomacy patch
classes but only one row, which also kept that target out of engine-bump body diffs.
- **Why missed:** an unexpected line in generated output was read as generator noise.
- **Prevent:** when a generator's output differs from what you expected, find the cause of each extra or missing line
  before you discard it (grep the code for the class, `git log -S` for the commit). Take the generated content when it is
  right, and restore only what the generator does not own (for example the backlinks footer).
- **Source:** `docs/reviews/rca-castle-recruitment-seam-2026-10-18.md` finding 9.

### A gate reads what its consumer reads, and proves it read all of it (#916, 2026-10-19)
The first shader-source release gate checked `<shader>.rs` while the engine compiles the pass files, probed files on
disk instead of the package's copy list, guessed the game folder as the parent of `--source`, and passed a report it
could not parse. Each stand-in held on the machine it was written on, so the tests passed.
- **Why missed:** the gate was specified from the plan, not from the engine log (`compile_shader` lines) or the
  runbook (`/release` runs it on channel folders with no game folder).
- **Prevent:** before writing a gate, read the consumer's real input: the log lines it compiles, the copy list it
  ships, every layout the runbook passes. Make the gate read the same thing, cross-check a total the input states
  (a trailer, a row count), print what it checked, and refuse an input it cannot read.
- **Source:** [rca-bow-shader-invisible-2026-10-19.md](../rca-bow-shader-invisible-2026-10-19.md) findings 2, 3, 5 and 6.

### Run the tests after a merge, before the push (#916, 2026-10-19)
Merge `85cbd20c8` resolved a conflict where both parents appended rows before `</strings>` by taking one side, which
dropped the 13 rows of a new localization key and turned `NoNewUnregisteredLocalizationKeys` red on trunk.
- **Why missed:** the merge was pushed without a test run after it.
- **Prevent:** after any merge that touches ModuleData strings (or any generated-append file), run
  `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId= --filter "FullyQualifiedName~Infrastructure.Localization"`
  (or `/verify`) before `git push`. In such a conflict keep both sides' rows.
- **Source:** [rca-bow-shader-invisible-2026-10-19.md](../rca-bow-shader-invisible-2026-10-19.md) finding 4.

### When a plan approval changes the design, the issue body is updated in the same step (Host Review, 2026-10-19)
Issue #891 was filed from the batch spec before the plan was approved. The approved plan dropped its MCM toggle, IoC
lines, deployment subclass and bypass flag, and the issue kept describing all of them, with tests for a toggle that did
not exist.
- **Why missed:** the issue was filed by another session, and the plan step did not name it as an output.
- **Prevent:** after Mike approves a plan that differs from the issue, post a progress comment (no ask needed) that
  states the built design and the real test list before the build starts. A comment is not enough on its own: before
  the commit, rewrite the body's Solution, Files Changed and Testing from what ships (Crown Guard #825 had the comment
  and still kept a stale body). Hall of Fire #826 repeated it the same day: its body was rewritten before the build
  and counted as done. The commit-time check now lives in `docs/ai-includes/completion-workflow.md` ("Before the
  commit").
- **Source:** `docs/reviews/rca-host-review-2026-10-19.md` row 3; `docs/reviews/rca-crown-guard-2026-10-20.md` F1;
  `docs/reviews/rca-hall-of-fire-2026-10-20.md` H1.

### A tool's regression test covers the boundary shapes and compares whole output (harvest tool, 2026-10-19)
`harvest_literal_loc_keys.py` added one blank line before `</strings>` per run. The first regression test started
every case with exactly one blank line, the one shape where a wrong fix that overwrites the row above `</strings>`
behaves like the right one, and it checked a few properties instead of the text. The same bug was also filed three
times (#781, #919, #922), twice in one afternoon by two sessions.
- **Why missed:** the test was written from the bug report's single example; nothing told `/issue` to look for an
  existing issue first.
- **Prevent:** a tool test runs each boundary of the input (none, one, many; LF and CRLF; every real file shape) and
  asserts the whole expected output, and is shown to fail on the old code and on one plausible wrong fix. Before
  filing an issue, search open issues for the file and symptom (`gh issue list --search "<file> in:title,body"`).
- **Source:** `docs/reviews/rca-harvest-blank-line-2026-10-19.md` rows 2 and 3.

### After editing a file that holds a reflection site, run `ReflectionSiteBindingTests` (Fell Foes, 2026-10-19)
A doc pass added one summary line to `TeamTacticProbe.cs`. The reflected field moved from line 29 to 30, the row's label
in `ReflectionSiteBindingTests` and `reflection-sites.md` still said 29, and the gate went red. The doc pass had run only
the settings test.
- **Why missed:** the edit was "comments only", and line labels were not thought of as code.
- **Prevent:** any edit to a file named in `docs/reference/taleworlds-api-snapshot/reflection-sites.md`, comments
  included, runs `dotnet test TAOM.Tests --filter FullyQualifiedName~ReflectionSiteBinding` before it is reported done.
- **Source:** `docs/reviews/rca-fell-foes-2026-10-19.md` row 27.

### Change data a generator owns through that generator (Dale expansion, 2026-10-20)
The live castle seating was hand-edited while `Assign-SettlementOwners.py`'s SPEC was changed but never run. Any later
run of any region would have re-seated all seven Dale castles to the tool's own distribution, undoing the hand edit.
- **Why missed:** the hand edit gave the right result today, so nothing looked wrong; the tool and the data disagreed
  silently.
- **Prevent:** edit the SPEC, dry-run until the diff is exactly the intended change, then `--apply`. "0 differ" on a
  second dry-run is the check.
- **Source:** `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`.

### Deploy the TAOM build before a live TAOM_Map edit that names new TAOM ids (Dale expansion, 2026-10-20)
The live `TAOM_Map` named `clan_sturgia_10` and `clan_sturgia_11` as castle owners while the deployed TAOM build still
lacked those clans. The two modules ship together; a map ahead of its build points castles at undefined clans.
- **Why missed:** TAOM_Map is unversioned and edited live, so no commit ties it to the TAOM build that defines its ids.
- **Prevent:** deploy the TAOM build first, then edit the map, and run the per-channel check in
  [release-process.md](../../reference/release-process.md) before publishing.
- **Amended (Dorwinion and South Rhovanion, #1062, 2026-10-29):** deploy-first holds only until another
  checkout deploys. The branch build was deployed at 13:42 and the 61 rows were retagged final at 13:43; at
  14:19:59 another session deployed a trunk build over it, so the deploy lacked both cultures while the map
  named them. Before a retag, coordinate the other sessions' deploys: retag only right after the defining
  build is deployed, and only once every checkout that deploys has that build. A script that writes such rows
  reads the deployed ModuleData first and refuses when it lacks the ids (`tools/oneoff/retag_do_srh_live.py`,
  `--deployed`).
- **Source:** `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`;
  `docs/reviews/rca-dorwinion-south-rhovanion-2026-10-29.md` rows 1 and 24.

### A gate's realm list comes from the generators, never from a hand-kept list (#1062, 2026-10-29)
`test_generator_regions_in_sync.py` named each realm by hand. #1053's fix added two rows, so the next two realms
(Dorwinion and South Rhovanion) were missed again.
- **Why missed:** a list that a person extends is complete only for the realms that person remembered.
- **Prevent:** derive the list from the generators' own tables (`REGENERATABLE`, `TARGETS`), and name the
  known exceptions in one set with the reason.
- **Source:** `docs/reviews/rca-dorwinion-south-rhovanion-2026-10-29.md` rows 2 and 8.

### A plan proved against one trunk is re-checked when the base moves (2026-10-20)

With six batch sessions merging into `bannerlord-1.5.x` in two days, two B08 changes went wrong the same way. Hard
Questions deleted two relation pairs because, under the engine's clan-leader rule of the day, they could never win;
Personal Relations then merged and made each lord his own relation owner, so a clan leader who was not kin went
uncharged on a force, and the clan lords took only the kingdom hit on a strip. Lord
Courtesies was planned on `328ef9fc1` ("no TAOM code rewards troop gifts") and built on `227212a01`, where Bonds of
Battle's troop hand-over, the shared relation seam and Personal Relations had landed; the review found two reward
rules for one act and a GroupOrder already taken.
- **Why missed:** the overlap research is a snapshot of the trunk when the plan was written, and the fast-forward
  before the build did not trigger a second look; and a sibling branch's heads-up on #896 (2026-10-19 19:23Z) named
  this regression before round 2 was committed, but neither the commit nor the close read the issue's new comments.
- **Prevent:** whenever a branch moves to a newer trunk before or during a build (fast-forward or rebase), run
  `git log --stat <old>..<new>` and re-run the plan's overlap check for every seam the plan names (relation calls,
  party screens, MCM GroupOrder, settings counts, shared adapters). A deletion or simplification justified by an
  engine or TAOM rule gets a test that pins that rule's assumption, so a parallel change to the rule fails it.
  Before a commit or an issue close, read the issue's comments since the last read; a sibling branch's heads-up
  blocks until it is answered by a fix or a filed follow-up.
- **Source:** `docs/reviews/rca-lord-courtesies-2026-10-20.md` (root-cause pattern); `rca-hard-questions-2026-10-19.md`
  round 3.

### Give a scratch transform a timeout (2026-10-20)
A read-only XSLT transform a review agent started hung for more than four hours and held `spclans.xslt` open, which blocked a later data fix with `PermissionError`.
- **Why missed:** the script had no time limit and nothing reported it as stuck.
- **Prevent:** run scratch transforms through `timeout` (or `Start-Process` with a wait limit), and when a repo file will not open for writing, look for this session's own stale processes first.
- **Source:** `docs/reviews/rca-followups-949-952-2026-10-20.md`, process note.
### Search the open issues before filing one (#922, 2026-10-19)
#919 and #922 were filed by two sessions for the harvest tool's doubled blank line while #781 (same bug, same fix) and
#702 (which names it as its second defect) were already open, and both sessions wrote the same fix. Each wrote its
issue straight from a review finding.
- **Why missed:** the `/issue` skill had no search step, and a review finding reads like new information.
- **Prevent:** `gh issue list --state open --search "<file or symptom>"` before `gh issue create`; update or comment on
  an existing issue instead. The `/issue` skill now does this as its first step.
- **Source:** `docs/reviews/rca-coop-gate-test-and-harvest-2026-10-19.md` finding 1.
### Compare the plan with the issue, line by line, before asking for approval (Oaths of Service, 2026-10-19)
The approved plan for #904 dropped six issue items (maximum relation, random chance, item give and take on
topics, negative relation, a separate home, refusing an entry with an unresolved item) without listing them.
The completeness lens found the gap after the build; Mike then chose to build all six.
- **Why missed:** the plan was written from the batch spec and the architect's design, not from the issue text.
- **Prevent:** before showing a plan, list every requirement in the issue and mark each kept, changed or
  dropped; a dropped item is named in the plan, never left out.
- **Source:** [rca-oaths-of-service-2026-10-19.md](../rca-oaths-of-service-2026-10-19.md) process finding.
### A transcript count needs the unit its claim is about, read from real records (harness retro, 2026-10-21)
`tools/harness_retro.py` called three failed results in a row a "runaway retry", and called a gate
with no deny "no fires, check before removing". Both were wrong on real data: the results of one
assistant message's parallel calls sit in consecutive records, so six Edits sent at once read as a
loop of six (18 runaways became 3), and three gates can only ask, which leaves no trace when
approved, so they could never count as firing. The schema had been pinned record type by record
type, and every test passed on fixtures that had one call per message.
- **Why missed:** the fixtures modelled each record's shape, not how records group into the event
  the signal claims (a retry is a new message; a fire is any decision, not just a deny).
- **Prevent:** before a transcript signal backs a proposal, read three real instances behind it
  and name the unit it counts (message, tool call, session); a gate's "no fires" counts only when
  its code can deny or block.
- **Source:** [harness-retro-2026-10-21.md](../harness-retro-2026-10-21.md), code review findings.

### A generator that touches a hand-edited file may only add to it, and the proof is a byte comparison (#959, 2026-10-21)
`tools/complete_lords_xslt.py --apply` rebuilt `lords.xslt` from vanilla and what it parsed back, and the result was not the
shipped file: 389 `<Equipments>` blocks and 19 `race` attributes dropped, five skills and Traits blocks in three lords reflowed,
one attribute reordered, an explicit `is_female="false"` removed, and the BOM and the final newline lost. The tools that wrote the
Equipments blocks (`assign_xslt_lord_equipment.py`) were retired in `19b5d77c5`, so the blocks had become hand-owned data the
generator never read. #758 and #957 each fixed only the block they had just added. The symptom (`race`) was named in two docs
(`lords-and-heroes.md`, `lord-identity-reconciliation.md`), never in a lesson.
- **Why missed:** each fix checked its own block (`assertIn` of a constant) and never asked whether the whole regeneration equals
  the file. A first answer, a generator that read every unmodelled part back, grew a refusal guard and a parse-back of each shape
  of hand data, and still needed a new case for every shape nobody had modelled.
- **Prevent:** a tool that touches a hand-edited file only adds to it. `--apply` inserts a template for each vanilla lord the file
  lacks, after its section's last template, and never rewrites a byte that is already there; it keeps the BOM and the dominant
  line ending (a file with mixed line endings comes back with its dominant one) and parses before writing. A hand block in the file is therefore safe without a copy in the generator. Prove an
  `--apply` by reading the file and `git show HEAD:<path>` as bytes (converted to the worktree's line endings) and comparing
  them: `git hash-object` and `git diff --stat` cannot see line endings under `core.autocrlf`. Contract: `tools/README.md`.
- **Source:** issue #959; `tools/tests/test_complete_lords_xslt.py`.
### Test a stated cause against the failures before fixing it (Bash tool length, 2026-10-21)
CLAUDE.md said Bash heredocs "mangle backslashes and quotes", and agents kept hitting "unexpected EOF
while looking for matching" anyway: 151 times in 51 session rows across every agent type. Measured
over the whole history, the cause was length: `bash -n` accepts 58 of 61 of the failing commands,
140 of 142 Bash calls at 8,000 or more characters (each ' counted as 4) failed, and none under 7,000
did. A short heredoc full of quotes runs fine; the backslash half of the old rule is real (the tool
halves `\\`). `check-bash-length.sh` now refuses the long commands with the fix in its reason.
- **Why missed:** the rule was written from the symptom (a quote error, seen in heredocs that held
  quotes), and every failing example also happened to be long, so nothing contradicted it.
- **Prevent:** before writing a rule or gate against a recurring error, split the calls that fail
  from the ones that pass on the suspected cause and on size; a cause that does not separate them is
  not the cause.
- **Source:** [harness-retro-2026-10-21.md](../harness-retro-2026-10-21.md), proposal P3.

### Take a cited line number from a read of that one file (co-op player attribution, 2026-10-21)
A docs pass for #966 cited `DesertionOwnerPolicy.cs:41-45` in a 20-line file and `IPlayerControlQuery.cs:28-30` in a
22-line one: six citations whose numbers ran on from one file into the next, the shape of a single numbered listing over
several files. A convergence review caught them with a script that opened each cited line.
- **Why missed:** the line numbers were copied from a combined dump; nothing checks that a cited line exists.
- **Prevent:** read each cited file on its own (the Read tool, or `Select-String` on that one path) and copy the number
  from there. After a docs pass, run a citation check that opens every `path:line` it adds. An insertion also stales every citation below it in every doc, so
  after any insertion grep the docs for `<file>:[0-9]` and re-read each hit.
- **Source:** [rca-coop-player-attribution-2026-10-21.md](../rca-coop-player-attribution-2026-10-21.md) finding 8.

### A release gate for a new artifact follows the shipped manifest, not the current tree
The first B3 gate required `TAOM.Client.dll` of every tag. A tag cut before ADR-013 ships no such DLL and its
`SubModule.xml` never loads one, so the gate would have refused a valid older build.
- **Why missed:** the gate assumed every tag carries what HEAD ships.
- **Prevent:** require an extra assembly only where the manifest shipped in that tag names it, and add a fixture for the
  older manifest that must still pass (`required_dlls` in `tools/package_release.py`).
- **Source:** B3 review, 2026-10-22, [ADR-013](../../adrs/013-server-safe-core-client-ui-submodule.md).

### Bannerlord.BuildResources cleans only Win64_Shipping_Client, so a second project deploys after it
`CopyBinariesWindows` deletes every `.dll`, `.pdb` and `.config` file in the module's `Win64_Shipping_Client` folder
(`PostBuildCopyToModulesRegex`) before it copies the build's own, and touches no other bin. A second project in the same
module (`TAOM.Client`) that copies its output earlier is deleted by the next core build, and `DisableModuleCopy=true`
without `ModuleId=` does not stop that clean.
- **Why missed:** the build package's clean is not visible from either project file, so a deploy ordered before it looked correct.
- **Prevent:** give the second project its own deploy target ordered after the build package's copy, build the pair in
  one solution build, and keep both flags on every agent build (`-p:DisableModuleCopy=true -p:ModuleId=`).
- **Source:** B3 review, 2026-10-22, [ADR-013](../../adrs/013-server-safe-core-client-ui-submodule.md). The scope of the
  clean was corrected by [rca-taom-client-b3-2026-10-22.md](../rca-taom-client-b3-2026-10-22.md).

### The dirty-flag pathspec lists every compiled project root
The build stamp marks a DLL `.dirty` when the tree has uncommitted changes under the compiled roots. A new project root
absent from that pathspec leaves a stamp that reads clean while its sources are modified.
- **Why missed:** nothing ties the pathspec to the list of compiled projects.
- **Prevent:** when a project joins the module, add its root to the pathspec in `Directory.Build.props` in the same
  change and pin it with a test.
- **Source:** B3 review, 2026-10-22, [ADR-013](../../adrs/013-server-safe-core-client-ui-submodule.md).

### A deploy target that writes into a folder with no clean leaves stale files: tabulate each destination (TAOM.Client B3, 2026-10-22)
A deploying build of `Main/TAOM.csproj` alone cleaned `TAOM.Client` from `Win64_Shipping_Client` (BuildResources), but the
editor mirror and the Game Pass `CopyModule` are additive, so an old `TAOM.Client.dll` stayed beside the new `TAOM.dll` in
`Win64_Shipping_wEditor` and `Gaming.Desktop.x64_Shipping_Client`. The first fix then gated the Game Pass delete on
`DisableModuleCopy`, which `CopyModule` ignores, so `-p:DisableModuleCopy=true` alone still left a mismatched pair there.
- **Why missed:** the deploy was designed from the Steam bin, where the package cleans, and the other bins were assumed to
  match. The fix borrowed the editor mirror's condition instead of reading CopyModule's.
- **Prevent:** before trusting a deploy or mirror target, write a table of each destination's end state for each build mode
  (full build, Main alone, `DisableModuleCopy` only, `ModuleId` only). Delete the stale half where a destination is additive,
  on the same condition as the target that fills it (`Basic.targets:64-65` for CopyModule), and pin each delete with a test.
  Tolerate a locked file (`TreatErrorsAsWarnings`) where the Modding Kit holds it open. A stale pair can load old client
  code against the new core; it aborts only when core changed a type the client binds at load, and a missing file only
  shows the engine's "Cannot find" box. Say which in the comment.
- **Source:** [rca-taom-client-b3-2026-10-22.md](../rca-taom-client-b3-2026-10-22.md) findings 1, 5 to 8 and 12.

### A completeness check must not be keyed on the member it requires (TAOM.Client B3, 2026-10-22)
`require_build` checked a secondary client bin only when it held `TAOM.dll`. A bin with `TAOM.Client.dll` alone passed, and
that assembly fails `GetTypes` without its core and aborts the game.
- **Why missed:** the rule was written for the half of the pair the author was thinking about, and the test covered the
  opposite half only (`TAOM.dll` without the client).
- **Prevent:** trigger a bundle check on any member of the bundle being present, then require the rest. Test each member
  alone, and a bin holding neither. Run the check with the keying member absent and the others present before trusting it.
- **Source:** [rca-taom-client-b3-2026-10-22.md](../rca-taom-client-b3-2026-10-22.md) finding 3.

### An adapter a client replaces must not be resolved before ClientComposition.Apply (TAOM.Client B4a, 2026-10-22)
`FactionMapIoC.RegisterFactionMapFeature` resolved the three culture-stage hooks while it registered, long before
`IoC.Configure` runs `ClientComposition.Apply`. DryIoc keeps the instances it has built, so a new seam injected into that
graph (the map-widget adapter, the sprite table under the front-end resource adapter) would have kept core's null
adapter on a client, with the themed front end blank and no error.
- **Why missed:** the limit is documented on `IClientComposition` and pinned by
  `ClientCompositionTests.Apply_ReplacesAServiceResolvedBeforeApply_EarlierGraphKeepsTheCoreInstance`, but nothing tied it to
  a feature whose resolve-while-registering predates the client submodule.
- **Prevent:** before inverting a call behind an adapter, grep the owning `*IoC.cs` for `container.Resolve` and move it to
  an `InitializePatchStatics` called from `IoC.Configure` after `Apply`. Pin the order with a source test
  (`FeatureModulesTests.Kernel_IoCConfigure_ResolvesNothingBeforeTheClientSlot_AndEveryStaticsInitComesAfter`) and the
  outcome with a container test (`ClientFrontEndCompositionTests`).
- **Source:** `Main/Features/FactionMap/FactionMapIoC.cs`, `Main/IoC.cs`, [ADR-013](../../adrs/013-server-safe-core-client-ui-submodule.md).

### Commit a single path with `git commit -- <path>` when anything else is staged (B4a, 2026-10-22)
A docs commit ran `git add <skill file> && git commit`, and `git commit` with no path commits the whole index. The index
already held 15 staged `git mv` renames of an unfinished batch, so the pushed docs commit (`0a8d61a4e`) moved the files
without the core changes and did not build on its own until the batch commit (`10f1f0b80`) landed.
- **Why missed:** the subagent's report said the renames were staged; the commit step checked the working tree, not the
  index.
- **Prevent:** run `git diff --cached --name-only` before every commit and compare it with the paths you meant to commit.
  When the index holds anything else, commit with `git commit -- <path>`, which commits only that path. Never push a commit
  whose file list you did not read.
- **Source:** commits `0a8d61a4e` and `10f1f0b80`; [rca-taom-client-b4a-2026-10-22.md](../rca-taom-client-b4a-2026-10-22.md).

### A runtime reflection scan of TAOM.dll for a base type loses the subclasses that move to TAOM.Client (B4b, 2026-10-22)
`MapProfilerTargets.MapViewTargets` found every TAOM `MapView` subclass with `typeof(MapProfilerTargets).Assembly.GetTypes()`.
The three views moved to TAOM.Client, so the scan found none: the profiler's views category would have had zero targets
and Harmony would have rejected it ("Undefined target method" for an empty `TargetMethods`), so `PatchCategoryApplier`
logged `[PatchApply] Patch101_MapFrameProfiler_Views FAILED` at error when the profiler is on (off by default: nothing
shows), and three gates went red (`HarmonyPatchBindingTests`,
`MapFrameProfilerBindingTests`, `tools/snapshot_api_surface.ps1 -Check`, which loads TAOM.dll only).
- **Why missed:** the scope grep looked for the moved type names, and this scan names none of them; it finds them by base type.
- **Prevent:** before moving a type, grep for `Assembly.GetTypes()` and `typeof(...).Assembly` scans that would have found it,
  in Main, TAOM.Tests and `tools/`. Core reaches the client assembly through `ClientComposition.Assembly`, never by name; a
  test or script that stands in for a client process fills `ClientComposition.Current` with `TaomClientComposition`.
- **Source:** `Main/Features/MapPerf/Hooks/MapProfilerTargets.cs`, `Main/Composition/ClientComposition.cs`,
  `tools/snapshot_api_surface.ps1`, [ADR-013](../../adrs/013-server-safe-core-client-ui-submodule.md).
### Read the per-submodule hook order before moving a mission add to another submodule (B4c, 2026-10-22)
The headless-server research (row 11) proposed moving the mission view adds to `ClientSubModule.OnMissionBehaviorInitialize`. Reading `Mission.AfterStart` (`Mission.cs:3808-3825`) and the manifest order showed that hook runs after core's whole `OnMissionBehaviorInitialize`, so the views would have been registered behind the loading-window closer, outside the co-op add filter and outside the `[BattleLoad]` bracket, and the documented add order would have changed.
- **Why missed:** the research table listed the call sites and the types, not the order in which the engine calls each submodule's hook.
- **Prevent:** before moving a mission add to another submodule's hook, read `Mission.AfterStart` and the manifest order. B4c kept the add sites in core behind null-by-default factories that TAOM.Client replaces. **Superseded 2026-10-23 (#970):** both factories are gone; the two views are `[DefaultView]` types in TAOM.Client, because a view added in `OnMissionBehaviorInitialize` never registers with the MissionScreen and never ticks ([state-lifecycle-save.md](state-lifecycle-save.md), #970).
- **Source:** `docs/research/taom-headless-server.md` problem row 11; `SubModuleMissionViewWiringTests`.

### A source-text gate must fail on the wrong code, not only on missing code (B4c, 2026-10-22)
Two B4c gates went RED before the change and green after it, yet passed on a wrong implementation: `SubModuleMissionServerGuardTests` matched the word `IsDedicatedServer`, so an inverted condition passed, and `WargControllerSwapTests` compared two `IndexOf` results, so a deleted call (`-1`) still came "before" the other.
- **Why missed:** a RED run proves the test sees the missing code. It does not show what wrong code the test accepts.
- **Prevent:** for every source-text gate, name one plausible wrong edit (an inverted condition, a deleted or swapped call) and make sure the assertion rejects it. Pin exact condition text, require every `IndexOf` to be at least 0 before comparing positions, or compare one whitespace-collapsed sequence.
- **Source:** Codex B4c review F1 and F2; [rca-taom-client-b4c-2026-10-22.md](../rca-taom-client-b4c-2026-10-22.md).
- **Recurrence 2026-10-23 (#958):** the map-bar source pin read raw text and checked one substring, so a commented-out insert or a new first-refresh skip still passed. Fixed with `ReadSource(stripComments: true)` and a count of the returns before the insert; [rca-ui-data-sweep-2026-10-23.md](../rca-ui-data-sweep-2026-10-23.md) finding 4.
- **Recurrence 2026-12-04 (#1721):** the board's behaviour-filter pin counted the literal call `AddBuiltTaomBehavior(behavior);`. `FeatureModuleHooks.AddMissionBehaviors(mission, AddBuiltTaomBehavior)` passes the same method as a method group, with no `(behavior)`, so every feature module's behaviour skipped the filter and the pin stayed green. Grep a guarded method by its bare name, put the check in the one method that does the engine call, and test the data the path carries (`FeatureModules.All`), not only its text; [rca-board-is-set-2026-12-04.md](../rca-board-is-set-2026-12-04.md) F1.

### A registration API that reads one assembly must be fed one assembly (B5, 2026-10-22)
UIExtenderEx's `Register(Assembly)` reads the types of the one assembly it is given and refuses a second call under the same module name. The refusal is not shown in game: `InformationManager` has no listener during `OnSubModuleLoad`. It reaches only ButterLib's `Configs/ModLogs/default<date>.log`, as an `[ERR] Failed to load extension module TAOM - already loaded!` line that nobody reads unless they look. A split between TAOM.dll and TAOM.Client would have lost one half silently.
- **Why missed:** the symptom is an absent screen extension with no line in the TAOM log; neither the build nor a unit test touches the registration.
- **Prevent:** put every extension in the one assembly that registers, and pin the other side empty with a test (`TaomCore_DeclaresNoUiExtension`, `TaomClient_DeclaresEveryUiExtension`, `UIExtenderCreateAndRegister_AreCalledOnlyFromTheClientOnGameStart`, renamed from `UIExtenderCreate_IsCalledOnlyByTheClientSubModule` on 2026-10-26). Keep the module name stable: the census and `PatchShieldPolicy` match it. `taom-src` resolves UIExtenderEx to the DOTS.Dependencies copy (2.13.1), not TAOM's shipped 2.13.3; decompile the shipped DLL.
- **Source:** `docs/research/taom-headless-server.md` problem row 1; `ClientIsolationGateTests`, `ClientSubModuleTests`.

### A fix that removes a false positive must keep what the old code caught by accident (#947, 2026-10-23)
`generate_new_faction_kingdoms.py` deleted every copy of its marker region and re-appended one, so a block added after it read as drift. The first in-place fix replaced only the first region, and that also silenced the case the strip-all code had caught: a stale second copy, which the engine loads last and so wins. Two more re-reviews found the same hole in other shapes (an orphan END, a missing closing tag).
- **Why missed:** the fix was tested against the one false positive it removed, not against the damage the old behaviour happened to report.
- **Prevent:** before you narrow what a gate or a writer matches, list every input the old code rejected or changed, and keep a test that each one still fails. For a marker region, write through `tools/_marker_region.py` `replace_region` (#975), which counts BEGIN and END and refuses anything but zero or one complete region.
- **Source:** [rca-ui-data-sweep-2026-10-23.md](../rca-ui-data-sweep-2026-10-23.md) findings 1 to 3.
- **Recurrence (2026-10-23, #983):** the same day, a rewrite of `audit_mbproj_registration.py` that taught it a second
  loader widened the accepted set from the 13 types native reads by type to its whole 41-name table plus vanilla's
  types, and stopped catching the spider-era dead rows the old id-only check caught. Source:
  `docs/reviews/rca-review-followups-2026-10-23.md` finding 1.

### Before you add a gate, prove no gate already catches the case (#974, 2026-10-23)
A review said nothing caught a repeated clan, hero or kingdom id, and the claim went into an RCA, a lesson, two docs and an issue, then three new duplicate-id schemas. The next review showed `SCHEMA_INVALID` already blocked it at commit: the engine XSDs declare those ids unique (`xs:unique`), and the hook validates the registered files against them. The schemas only reported each duplicate twice and were removed.
- **Why missed:** the claim was relayed from a reviewer without a probe; the schema JSON files looked like the only duplicate-id source.
- **Prevent:** before writing a new check, break a copy of the real file the way the check targets and run the existing gate (`validate_moduledata.py`, which includes the engine XSD layer). Write the gate only if that run passes. Pin an existing protection with a test instead (`EngineIdUniquenessTests`).
- **Source:** [rca-ui-data-sweep-2026-10-23.md](../rca-ui-data-sweep-2026-10-23.md) follow-up batch.

### A generator that copies a live value writes it at the precision it compares (#978, 2026-10-23)
`promote_borrowed_cultures.py` copied each capital's live `posX`/`posY` into the culture's start point verbatim. An editor save rewrote the new rows with 4 decimals, and the promoter's `--check` turned red with no data change; no gate ran the promoter, so only the review saw it.
- **Why missed:** the `--check` was run by hand once, before the save; `test_generator_regions_in_sync.py` still excluded the promoter for a blocker that this change had cleared.
- **Prevent:** normalise a value copied from an editor-owned file to the precision the shipped data uses, and put every generator that has a `--check` into `test_generator_regions_in_sync.py` (a live-only one skips without the install). A check you ran once is evidence for that moment only.
- **Source:** [rca-cardolan-rhudaur-2026-10-23.md](../rca-cardolan-rhudaur-2026-10-23.md) finding 3.

### Read validator warnings as a diff against the base commit, not by the feature's names (#978, 2026-10-23)
The #978 build read `validate_moduledata.py` for warnings naming Cardolan or Rhudaur and found none. Its new `ARMOUR_CLASS_TABLE_DRIFT` named two Gondor bracer ids, because Cardolan's level 26 troops wore one of them, so the name filter hid it and the class table shipped stale.
- **Why missed:** a warning names the object it is about, which is often not the feature that caused it.
- **Prevent:** save the warning set at the base commit and diff it against the new run; every new line is the change's, whatever it names. Run each gate in `moduledata-validation.md` "Gate per file kind" for every kind of file the change touched.
- **Source:** [rca-cardolan-rhudaur-2026-10-23.md](../rca-cardolan-rhudaur-2026-10-23.md) finding 2.

### When you extend a writer, audit all of it against the XML I/O checklist (#978, 2026-10-23)
#978 fixed `generate_new_faction_kingdoms.py`'s strip-and-append regions but left two older defects the same rule names: it wrote on a plain run, and it parsed and wrote one file at a time, so a later parse failure left earlier files written. One run in the same session wrote at once.
- **Why missed:** the fix was scoped to the defect that broke the build; the README documented the write-by-default behaviour instead of fixing it.
- **Prevent:** when a change touches a writer, check the whole tool against `moduledata-validation.md`: dry-run default with `--apply`, every output parsed before any is written, backups for live files. A documented hazard in a tool you are already editing is a fix, not a note.
- **Source:** [rca-cardolan-rhudaur-2026-10-23.md](../rca-cardolan-rhudaur-2026-10-23.md) finding 4.
### A rebase that keeps one side of a conflicted line drops the other session's facts (B7 slice 1, 2026-10-23)
B7 slice 1 and B6a both edited `docs/research/taom-headless-server.md` the same day. B6a's commit put its older copy back
over five slice 1 lines: row 10 said the map visuals were still open, and the gates row said "739 entries today" a day
after the baseline went to 385. A line-by-line check of the pushed branch (`git show <tip>:<file>` against each added
line of the earlier commit) found it; no test reads prose.
- **Why missed:** a conflict on a long table row was resolved by taking one side whole, and nothing compared the result
  with the other parent.
- **Prevent:** when a rebase conflicts on a shared doc, rebuild each conflicted line from both sides, then grep the result
  for the other commit's key facts. After landing, check that every line your commits added still exists at the tip, or
  was replaced on purpose.
- **Source:** [rca-b7-slice1-map-visuals-2026-10-23.md](../rca-b7-slice1-map-visuals-2026-10-23.md) finding 11.
### A validator states an engine verdict only from the engine's own read path

`tools/validate_xml_schemas.py` was written to say how the engine loads a file. Its first NATIVE line said "loaded
through project.mbproj row X" for any row, but the engine loads a row only when a caller requests its exact id
(managed `GetMergedXmlForNative`) or when native code reads its `type`; a dead id printed "loaded". Its first
unloadable-manifest check said "the engine throws at startup" whenever Python failed to parse the file, but the engine
reads `project.mbproj` and `language_data.xml` as decoded text and ignores the declared encoding, so a file the tool
called fatal loads in the game. Both repeat the class #980 was opened for: the tool described a load from the data's
shape or from its own parser instead of from the engine's consumer.
- **Why missed:** the brief described one loader, and the builder verified the parsing it wrote, not the engine call
  that decides whether anything is read; "Python cannot parse it" was taken as "the engine cannot".
- **Prevent:** before a tool prints that the engine loads, ignores or rejects a file, name the engine method that
  decides it and read it (`pwsh tools/taom-src.ps1 path <Type>`); when the tool's parser is stricter or looser than
  the engine's, either parse the way the engine does or word the line as the tool's own verdict. Replay one edge case
  on the engine's real reader when the two might differ.
- **Source:** `docs/reviews/rca-schema-check-2026-10-23.md` finding 1 and C1.

### A first-word anchor is not a command reader: wrappers and shell grammar hide the call (#985, 2026-10-23)
`block-dangerous-git.sh` and `block-broad-git-add.sh` allowed `timeout 60 git reset --hard`, `{ git reset --hard; }`, `! git ...`, `then git ...` and seven more forms; `check-commit-subject-version.sh` allowed a wrapped unlabeled commit; `mark-verification-run.sh` never marked `timeout 600 dotnet test`, a form the local transcripts hold 372 times. Each hook found the command by its segment's first word after skipping `VAR=value`, each with its own loop (D41 was the same bug in the marker's copy). Found while reading rtk-ai/rtk's permission matcher, which reads past wrappers and grammar.
- **Why missed:** plan 027 gave every gate one reader for the command text, but each gate still found the command word itself, and the test rows only held bare `git` forms.
- **Prevent:** a gate reads segments from `_shellwords.py commands` and a parsed call through `_git_call`, which share `command_index`. A new gate's test rows include a wrapped form and a grammar form for each case it gates (`hook-authoring.md` forms table).
- **Source:** [adopt-rtk-2026-10-23.md](../adopt-rtk-2026-10-23.md); issue #985.
### A gate is tested through the thing that runs it, not only as a function (#984, 2026-10-23)

The RCA FOLLOW-UP check in `lint_docs.py` was built test first and passed every test, but the commit hook that runs
`--drift-only` only starts the linter when a staged path is on its trigger list, and `docs/reviews/` was not; an RCA-only
commit (9 of the last 60 RCA commits) never reached the check. The hook also judged the working tree, so another
session's untracked draft could block a commit, and its deny message extracted named sections only, so the new failure
came with no detail.
- **Why missed:** the brief named the linter, not its consumer; `tools/test_hooks.sh` section 5d (the trigger list
  covers what the gate checks) exists for exactly this, after the #647 review, and was not extended.
- **Prevent:** a brief for a new gate names every consumer (the hook, the skill step, `/verify`) and asks for one test
  through each: the hook fires for the gate's own file paths, judges what the commit records, and quotes the failure.
- **Source:** `docs/reviews/rca-review-followups-2026-10-23.md` findings 2 to 4.
### Moving work to a branch by patch carries other sessions' hunks (2026-10-24)

Work done in the main checkout was moved to a new worktree with `git diff -- <paths>`, applied there and
reverse-applied in the main checkout. A second session was editing the same checkout, and one of the named files
(`.claude/skills/improve/references/run-protocol.md`) held three of its lines. `git diff` takes every change in a
file, so those lines moved to the wrong branch and left the main checkout. A per-file read of the moved diff found
them, and they were put back by hand.
- **Why missed:** the move script checked that the files were this session's, not that each hunk was.
- **Prevent:** before a patch move, list each named file's changed lines (`git diff -U0 -- <file>`) and compare them
  with what this session wrote; a file with a foreign hunk moves by hand edit, never by whole-file patch. Better:
  start work that may need its own branch in a worktree from the first edit.
- **Source:** [adopt-pstack-2026-10-24.md](../adopt-pstack-2026-10-24.md).
### A plan's direction words become test names, and a decision resting on "many" is measured first (#860, 2026-10-26)
The plan said a morale cost; the build shipped a gain, with tests and text to match. The plan kept a town-distance
rule for start in camp because "many" starts were near a town; all 25 were, so the feature could never work.
- **Why missed:** the builder wrote tests from its own reading of the formula, and nobody measured the start
  positions before the decision. Faked collaborators hid both from the unit tests.
- **Prevent:** put each direction word of a plan (cost, gain, cap, floor, never) in a test name. Before a plan
  decision rests on a count word, run the measurement on the shipped data and write the number in the plan.
- **Source:** [rca-camp-work-2026-10-26.md](../rca-camp-work-2026-10-26.md) findings 1, 3.

### "Read the rules" sends an agent to a rule its `paths:` trigger already loaded (#1003, 2026-10-26)
Since 2026-10-01, `deep-reviewer` agents read `csharp-architecture.md` (29 KB) whole 142 times and `moduledata-validation.md` (41 KB) 127 times; in 131 of the C# reads the agent had already read a `.cs` file, which loads that rule by itself. AGENTS.md step 3 ("read the relevant linked rules") is written for every AI client, and Codex gets no path rules, so a Claude agent followed it literally. The data-flow lens was 2.1% of all Read output on its own, mostly incident history that already had a committed record, and its check 10 still demanded the `<DependedModule>` rows the maintainer decided against on 2026-09-21.
- **Why missed:** nothing measured which files agents read until section 9 of `tools/harness_retro.py` gained its "Top files read" table (#1002); a lens grows one "Why this rule exists" paragraph per incident and nothing pushes back.
- **Prevent:** an agent definition or lens says "make sure you have the rule", never "read it": Read a `paths:` rule only if it has not arrived, and then only its section (`deep-reviewer.md`, agent operating manual item 6). A lens keeps the check and one `Source:` pointer; the history stays in the RCA or lessons file. The weekly retro's file growth table shows a regression.
- **Source:** [adopt-context-mode-2026-10-26.md](../adopt-context-mode-2026-10-26.md); issue #1003.

### A gate that checks less on a parsed reading falls back to the old check when the reading resolves nothing (#987, 2026-10-26)

To judge `--amend` and path commits, the doc-drift commit hook began asking `_shellwords.py commit-plan` for the
paths after `git commit` and checking only those. The reader took `2>&1` as the paths `2`, `>&`, `1`; the hook found
no relevant file among them and allowed the commit without running the linter, on half the commit calls in recent
transcripts. A path commit typed from a subdirectory and the `>|` form failed the same way. Before the change the hook
judged the index for every commit, so a misread command could not shrink the check; after it, any misread path list
narrowed it to nothing. The same review found the audit's new INERT-ROW exemption written from the brief's example
(any `<XmlName>` registering the file) instead of the engine's condition for a load (an exact requested id).
- **Why missed:** the reader was tested on the command shapes the brief listed, not replayed on real commands; the
  #985 lesson (wrapped and grammar forms in every gate's test rows) was not applied to a reader that narrows a gate.
- **Prevent:** when a parsed reading makes a gate check less (a narrower path set, a downgrade to a warning), keep a
  fallback to the old check when the reading resolves nothing, and replay the gate on real inputs (the local
  transcripts, the live install) against the base version before review.
- **Source:** `docs/reviews/rca-tool-987-2026-10-26.md` findings 1 to 3 and 9.
### A data rule enforced in one writer is not enforced: list every tool that writes the file (2026-10-26)
The fix taught `translate_with_claude.py` to skip English-only overrides. `rebuild_translation_files.py` and
`generate_translation_template.py` also write the language files, and the translator guide prescribes both; each wrote
all 177 deleted rows back, from the cache or as English that the translator then filled.
- **Why missed:** the fix was tested against the tool it changed, not against the file it protects.
- **Prevent:** before relying on a rule about what a data file may hold, grep `tools/` for every writer of that file
  and route all of them through one shared function, with a test per writer that runs on a synthetic tree. Prune any
  cache that would let a bypassing writer restore the data for free.
- **Source:** `docs/reviews/rca-english-only-overrides-2026-10-26.md` finding 1.

### Deleting a GUI or data file from the repo does not delete it from the install (#1022, 2026-10-26)
A deploy copies files into `Modules/TAOM` and never removes one, so `EventXml.xml` (deleted in #1005) and
`PreviewPanel.xml` (deleted in #1022) stayed in the installed `GUI/Prefabs` folder. A stale prefab, brush or data file
there still loads (a prefab by its bare file name, a brush file by name), so a deletion meant to stop it can silently fail.
- **Why missed:** the repo tree was the only thing checked; nothing compares the installed module with it.
- **Prevent:** when a change deletes a file under `Main/_Module/`, delete the installed copy too after a byte comparison
  with its git blob, and say so in the commit body; the deploy guard is tracked in #1024.
- **Source:** [rca-previewpanel-dead-prefab-2026-10-26.md](../rca-previewpanel-dead-prefab-2026-10-26.md) finding 6.
### Prove a gate on the states it will meet, not the one it was written in

The five #1020 gates all passed on the worktree that built them and failed on states a later run
meets. A ShellCheck rc file written LF became CRLF on checkout (the third LF-only-by-accident file,
after the hooks and the Howdah snapshot), a new script was not linted until staged, a new Python
folder escaped a hand-kept list, an unchanged checkout skipped the NuGet audit, and a history scan
run from a subfolder or outside the repo reported "no leaks" with exit 0.
- **Why missed:** each gate was run once, on its author's state: every file tracked, LF and in a
  known folder, a full restore, the repo root as working directory.
- **Prevent:** before review, run a new gate on a fresh checkout (`git check-attr text eol` on each
  file its tool reads), an untracked new file, a file deleted but not removed, a non-ASCII path, a
  run from a subfolder, a missing tool, and an empty input (a tool that finds nothing to check must
  not read as a pass). Prefer passing a tool's options on the command line over a tracked config
  file that a CR-intolerant tool reads.
- **Source:** `docs/reviews/rca-quality-gates-2026-10-26.md` findings 1 to 4, 6 and 11 (#1020).

### Compare a repo path from the disk without case

The Gauntlet stretch gate looked up a path from `Directory.EnumerateFiles` in a literal baseline with
an ordinal comparer. Git tracks `GUI/PreFabs`, the main checkout holds `GUI/Prefabs`, and the worktrees
hold `GUI/PreFabs`, so the gate passed in a worktree and failed on the main checkout with five false
offenders. `core.ignorecase` is true, so `git status` shows nothing.
- **Why missed:** the state list in the lesson above names line endings, new and deleted files, a
  non-ASCII path, a subfolder, a missing tool and an empty input, but not path case.
- **Prevent:** a key built from a disk path compares with `OrdinalIgnoreCase`. Run a new path-keyed
  gate on the main checkout as well as in a worktree.
- **Source:** [rca-gauntlet-ratchet-case-2026-11-03.md](../rca-gauntlet-ratchet-case-2026-11-03.md) finding 1.

### A gate checked only against the case it was written for misses the history it guards (#1017, 2026-10-26)

The first `check_mcm_default_flips.py` compared the settings against one release tag, so every flip that had shipped earlier was invisible, and it compared constant defaults as text, so a changed constant passed. Rebuilt to compare against every reachable release tag and to resolve constants, it found nine more settings.

- **Why missed:** one base tag, constants compared as text, and silent OK paths (no tag, no settings found, a failed read, a partial class) that printed a pass.
- **Prevent:** compare against every release the trap can reach; make every degenerate input fail loudly; prove the gate on the commit before the fix (it must fail there) before trusting a green run.
- **Source:** [rca-settings-default-flips-2026-10-26.md](../rca-settings-default-flips-2026-10-26.md).
### A release gate runs on more than one folder shape: test each one it will meet (#1024, 2026-10-26)
The new packager check refused untracked files in the TAOM module. It was designed and tested on the dev install, but the
release flow runs the same `--require-build` gate again on Mike's editor-published channel folder, which has no loose
`Assets/` and one `AssetPackages/pack0.tpac` holding TAOM's packed UI. The check refused that file and told the reader
to prune it, which would ship TAOM without its sprites.
- **Why missed:** the never-delete-pack0 rule lived only in local memory, and the tests used one module shape.
- **Prevent:** list every folder a release gate is run on (the dev install, each channel folder) and give each shape a
  test; run the gate read-only on the real folders before merging. Keep any rule about what a folder must keep in the
  release doc, not only in memory.
- **Source:** [rca-prefab-attribute-gate-2026-10-26.md](../rca-prefab-attribute-gate-2026-10-26.md) finding 1.

### Prove a gate on a tree it cannot read, not only on the fault it was built for (#1026, 2026-10-26)

The text-processor gate skipped a file it could not parse, passed when it found no Native files, passed a release channel when the path was wrong, and its tests stayed green when the UTF-16 path or the exit code was deleted. This is the third gate on 2026-10-26 to pass on input it never read (after #1020 and #1017).

- **Why missed:** the gate was proven on the live install that showed the fault, and its pass test for the release step was the absence of a FAIL line, which a run that never starts also meets.
- **Prevent:** read inputs the way the consumer (the engine) reads them; exit 2 on an unreadable file, an empty reference set or zero files checked; give a release check a PASS line and an exit code with one meaning; kill a mutant of each guard (skip the parse, drop the exit code) before trusting the tests.
- **Source:** [rca-text-processors-2026-10-26.md](../rca-text-processors-2026-10-26.md) findings 3 to 5.

### Before a rename, grep for every holder of the old name (Tharbad swap, 2026-10-27)
Swapping two Cardolan town and clan names changed the XML and one generator table, but `generate_new_faction_kingdoms.py`
also wrote the clan names, so its `--check` and `test_generator_regions_in_sync.py` failed, and a re-run would have
reverted `clans.xml` alone. This repeats "Change data a generator owns through that generator" (2026-10-20).
- **Why missed:** the plan listed the generators it knew; it did not search `tools/` for the old names.
- **Prevent:** before the first edit, grep `tools/`, `docs/`, the memory card and open issues for the old name, then run
  the gates of every file kind that holds it. The clan and TAOM_Map rows of the gate table in `moduledata-validation.md`
  now name `test_generator_regions_in_sync.py` and `add_map_fortifications.py --check`, which compares live names too.
- **Source:** `docs/reviews/rca-tharbad-swap-2026-10-27.md`.

### Record a baseline after the last write it covers (#1039, 2026-10-27)
`check_external_loc_coverage.py --update-baseline` ran in the middle of the Lindon work; a later rename put one more English row in five languages, and the gate failed again. Both wave-1 data lenses caught it by re-running the gate.
- **Why missed:** the baseline step was done once the planned writes ended, and a write requested later was not followed by it.
- **Prevent:** refresh a ratchet baseline as the last data step before the review, and re-run every gate after any later write.
- **Source:** `docs/reviews/rca-lindon-expansion-2026-10-27.md` finding 3.
### An engine-bump gate answers only the question it reads: overrides, a late Kit update and multi-target patches (v1.5.6, 2026-10-27)
Three gates reported green or nothing on something they do not check. (1) `check_engine_member_refs.ps1` reads
member and type references only, so the shipped `TaomHowdahMachine` and `TaomMumakilPlatform`, which override an
abstract `GetDescriptionText` that gained a parameter, passed it; only the source compile of HEAD failed (4 errors).
(2) The Modding Kit updated at 11:55, 44 minutes after the client, after the scope pass had concluded that the
wEditor `TaleWorlds.Native.dll` was byte-identical to its archive. `native_archive.py --status` prints saved state and
never re-checks the installed file, so it kept listing "v1.5.5 wEditor ... map=ok" for a DLL with a different hash.
(3) The API snapshot records a `TargetMethods()` patch by its first target only, so the Hidden Hosts tooltip patch
(five builders) had one row in `engine_body_diff.py`; all five bodies changed in v1.5.6.
- **Why missed:** each gate was trusted for more than it covers: references stood in for overrides, a saved row for
  the installed file, and a first target for a patch with five.
- **Prevent:** `/engine-bump` now says to run the archive with no flags and then `--status`, comparing each row's
  `sha16` with the installed file (Phase 1 item 2); to re-read the Kit's `Version.xml` and hash right before the
  decompile and again before trusting `_editor_build`; that the ref checker cannot see overrides, so the HEAD compile
  is the gate (item 5); and to diff the other targets of a `TargetMethods()` patch by hand (Phase 3). The tool fixes
  are tracked in #1038: an override scan beside the ref checker (the verify pass used a reflection-only loader that
  checks virtual overrides, abstract members and interface members), a `STALE` mark in `status()`, and every
  `TargetMethods()` target in `patch-targets.md`.
- **Source:** v1.5.6 engine bump, [v1.5.6-impact.md](../../migration/v1.5.6-impact.md); #1036, #1038.
### Write last the file a re-run reads to decide what is left (map-tool follow-ups, 2026-10-27)
`Apply-MapVillageNames.py` decided what to rename from the master alone, wrote the master first and evicted the
translation cache last. A run that failed on the fourth language left a master that matched its table, so the re-run
printed "nothing to do" with nine languages and the whole cache still stale; the reset one-off did the same with
its German witness file. Separately, both new one-offs called themselves idempotent, but a re-run after the
translation backlog (#763) would turn every translated row back into English, the same missing `--rerun-retired`
guard the Lindon RCA named that morning. And the map-wide name check went to the two writers the issue named, not
to the renamer, the third writer of settlement names.
- **Why missed:** each writer was checked against the state right after its own first run, not against a failed
  run, a later legitimate writer or a reinstall; and the check was scoped by the issue title, not by the field.
- **Prevent:** write the decision file last and evict caches first, and test it by making one output read-only and
  proving the re-run finishes; a finished one-off whose re-run would undo later work refuses without
  `--rerun-retired` from its first commit, with a test that it refuses before reading anything; before adding a
  check to one writer, grep every writer of that field and add it to each.
- **Source:** `docs/reviews/rca-map-tool-followups-2026-10-27.md` findings 1 to 4; #1042.

### A derived table's drift after a roster edit is the review, not a chore (Ered Luin, 2026-10-27)
`ARMOUR_CLASS_TABLE_DRIFT` fired after Ered Luin's troops were added, and `generate_armour_classes.py --apply` was run twice, once by hand and once by an integration step whose brief said to re-run on drift. It moved 82 rows because of the new roster: 50 Erebor and Iron Hills pieces fell a class, and 32 more changed only their upgrade target.
- **Why missed:** the warning's own repair line reads like the fix, and the brief encoded it.
- **Prevent:** before regenerating a derived table after a data change, diff the new table against the base commit and explain every moved row by the change; a row that belongs to another culture is a finding. Never put "re-run on drift" in a brief without "read the diff first".
- **Source:** [rca-ered-luin-2026-10-27.md](../rca-ered-luin-2026-10-27.md) finding 1.

### Prepare and parse every output before the first write, and grep the docs when a tool's command line changes (Ered Luin, 2026-10-27)
`insert_new_faction_cc_menus.py` parsed each menu but wrote it inside the loop, before the strings file was built; and when its bare run became a dry run, two runbooks still ran it bare.
- **Why missed:** "parse before write" was applied per file, not across the run; the command-line change was documented in the tool's README row only.
- **Prevent:** build every output in memory, parse all of them, then write (a test patches the last preparation step to fail and asserts every file unchanged). After changing a tool's flags or default, grep `docs/` for every invocation of it.
- **Source:** [rca-ered-luin-2026-10-27.md](../rca-ered-luin-2026-10-27.md) findings 4 and 10.

### A gate test calls the reader its rule uses, never a copy of it (Ered Luin, 2026-10-28)
`BorrowedArmourAnchorTests` guards the class table's anchor rule, but it read the troop files with its own loop. The loop left out two of `derive_armor_tiers.parse_rosters`' rules (the noble anchor and the exempt (troop, item) pairs). A Gondor cape whose level 26 wearer is an exempt pair is banded elite by the table, from level 31, so a level 21 troop in it passed the test and would still have re-banded the cape.
- **Why missed:** the copy was written beside the rule's reader instead of calling it, and the test was proven on the Ered Luin kit only, where neither rule changes an anchor.
- **Prevent:** a test that guards a derived table builds its input with the table's own reader (`dat.parse_rosters()`), then proves itself on a case the reader adjusts (here the exempt pair, `test_the_anchor_is_read_as_the_class_table_reads_it`), not only on the plain case.
- **Source:** [rca-ered-luin-2026-10-27.md](../rca-ered-luin-2026-10-27.md) "Process notes".

### Edit prose by exact text, never by offsets computed before another edit (Ered Luin, 2026-10-28)
A script rewrote a section of `ered-luin.md` at offsets it computed before an earlier replace in the same run had changed the text length. Two sentences were cut and a fragment was left, and only the convergence review saw it.
- **Why missed:** the script parsed nothing it could fail on: markdown has no parser to refuse a cut sentence.
- **Prevent:** replace by an exact old string that must match once (the Edit tool, or a script that asserts the count is 1), and re-read the section after the edit. This is the same rule as restoring masked XML by token (`.claude/rules/moduledata-validation.md`).
- **Source:** [rca-ered-luin-2026-10-27.md](../rca-ered-luin-2026-10-27.md) "Process notes".

### When a tool's data model gains a new shape, find every reader of the old shape (Ered Luin careers, 2026-10-28)
`generate_career_kits.py`'s layout gained a slot of `None` (a two-handed kit has no `Item2`) and a borrowed source. The slot lookup still assumed every roster slot is in the layout (a `KeyError` on a stray `Item2`), `verify()` still walked only the slots a roster has (a lost slot passed), the archetype list stayed hand-written in two regexes, and a C# test mirrored the borrow more loosely than the tool.
- **Why missed:** each assumption sat in a different function, and the change was made where the new shape is used, not where the old one is read.
- **Prevent:** before changing a tool's data model, list every reader of it (grep the names, the regexes and any mirror in the tests) and give each new shape a test at each reader; derive repeated lists from the model (`ARCH = "|".join(LAYOUT)`). Prove a refusal path with a mutation, not only the accepting path.
- **Source:** [rca-ered-luin-two-handed-career-2026-10-28.md](../rca-ered-luin-two-handed-career-2026-10-28.md) findings 2, 3, 4 and 7.

### A fallback that makes a rule pass hides the rule's break: check the data first (Ered Luin careers, 2026-10-28)
The two-handed kit's throwing slot found no candidate in Ered Luin's troops, so the tool borrowed Erebor's, and the pick rule's last-resort branch then chose a vanilla throwing axe that Erebor first fields at level 36. The kit passed `--verify` while breaking the rule the tool states ("a career never starts better equipped than the troops it recruits").
- **Why missed:** the borrow was designed to make the kit pass; nothing reports a pick made by a fallback.
- **Prevent:** when a kit layout gains a slot class, first check that every culture using it has a troop that carries that class. If one has none, that is a design question for Mike (give a troop the item, or accept the exception in the docs), not a borrow.
- **Source:** [rca-ered-luin-two-handed-career-2026-10-28.md](../rca-ered-luin-two-handed-career-2026-10-28.md) finding 8.

### A tool the docs tell people to run again is a standing tool: give it re-run safety on day one (banner packing, 2026-10-28)
`pack_banner_sheets.py` was written for one merge. Its doc already said the next emblem goes into a free packed cell, yet a second `--apply` reused the packed sheet names, wrote over two full sheets and moved 70 rows onto used cells. Its gate predicate disagreed with its own planner, and no test drove a finding red.
- **Why missed:** the tool, its refusals and its gate were judged on the one fresh tree they first ran on.
- **Prevent:** when a doc describes a repeat use, test that use before the first run: the second run on the tool's own output must be a no-op, the gate's "something to do" must be the fixer's own plan, and each finding kind needs a test that turns it red.
- **Source:** [rca-banner-packing-2026-10-28.md](../rca-banner-packing-2026-10-28.md) findings 1 to 3.

### Stage part of a shared generated file by building and parsing the blob, never with a zero-context patch (#1063, 2026-10-29)
To commit two lines of `tools/translation_name_tags.json` while another session's lines sat in the same file, the
orchestrator staged a `git diff -U0` filtered to its hunks with `git apply --cached --unidiff-zero`. With no context
lines the hunks applied at the wrong offsets: one tag landed in another section and the other after the closing
brace. Two pushed commits held invalid JSON, and every local run passed because the working copy was valid.
- **Why missed:** the staged blob was never read back. Local gates read the working tree, not the index.
- **Prevent:** for a generated or structured file shared with another session, load the working copy, remove the
  other session's entries, write it with the generator's own writer, parse it, and stage that blob with
  `git hash-object -w --path <file>` and `git update-index --cacheinfo`. Then parse `git show :<file>` before the
  commit. Never `--unidiff-zero` a structured file.
- **Source:** [rca-feral-orcs-2026-10-29.md](../rca-feral-orcs-2026-10-29.md) finding 12.

### A fix that refutes a claim sweeps the claim's words, not a file list (2026-10-29)
The 2026-09-30 review proved that `MBGlobals.GetActionSet` does not throw on a missing action set, and listed the
eleven files that said it did. The issue written from it (#1065) named two docs to correct, so its fix was complete
against the issue and left the claim in nine live docs, four community guides and two test comments; a doc review of
the same batch found them. A separate lens found four more call sites with the same dead `IsValid` check.
- **Why missed:** a file list is one search's snapshot, and an issue body that copies it narrows the sweep to it.
  Claims also live in code comments and tests, which a docs-only list never names.
- **Prevent:** when a fix refutes a claim, put the claim's words in the issue (here "throws on a miss" and
  `!...IsValid` after `GetActionSet`), grep them over `docs/`, `Main/`, `Client/` and `TAOM.Tests/` before the
  commit, and treat each hit as fix, history (reviews, changelog archive, snapshots) or follow-up with an issue.
  The rename-sweep lesson above is the same miss for identifiers.
- **Source:** [rca-actionset-guard-popup-2026-10-29.md](../rca-actionset-guard-popup-2026-10-29.md) findings 2, 3 and 8.
### Re-check a new patch number against trunk before every commit and merge (#1054, 2026-10-29)
Staged Siege took `Patch125` after checking trunk and every worktree when its spec was written. A parallel session then
landed `Patch125_HideoutClanGuard` on trunk, so the branch would have failed `PatchCategoryNumberTests` after a merge and
conflicted in the registry.
- **Why missed:** the number was checked once, at spec time; the gate only runs after the merge.
- **Prevent:** before committing a branch that adds a patch category, grep trunk HEAD, every worktree and every branch head
  for the number (`git grep -n "Patch<N>_" $(git for-each-ref --format='%(refname)' refs/heads refs/remotes)` plus the
  registry), and renumber before the merge, not after.
- **Source:** [rca-staged-siege-phase2-2026-10-29.md](../rca-staged-siege-phase2-2026-10-29.md) finding 3.
### Parallel builders: pin the conventions, not only the shared API (repeat, Shadowfax Screens 2026-10-19)
Four builders built four screens from one plan that pinned the timer API, the settings provider, the
module and the MCM group. Each was correct against that plan, and they still diverged on six
conventions: test category tags (five IL tests untagged in two screens), the policy for an unreadable
setting (on in two places, off in two), one category constant (15+ repeated literals), the open line
format, what the timer window spans (two screens included the movie load), and the wiring test setup
(four copies, one of them leaking a facade).
- **Why missed:** the 2026-07-02 rule covers shared sub-problems such as id normalisation; conventions
  did not look like sub-problems, so the brief did not list them.
- **Prevent:** the pre-dispatch checklist in `docs/ai-includes/agent-teams.md` now names conventions.
  Before dispatch, write in the brief the failure policy, the test tags, the constant, the log formats,
  the timing span and the wiring-test shape every sibling uses.
- **Source:** `docs/reviews/rca-shadowfax-screens-speed-2026-10-19.md` findings 1, 2, 11, 13, 16;
  earlier `rca-combat-mechanics-2026-07-02.md`.

### Price a per-call cache with a micro-benchmark before you build it (Shadowfax Screens 2026-10-19)
The plan called two caches "clean wins": a memo for two concept lookups per inventory row and a count
cache for the party screen's item-category walk. Measured on the game's runtime afterwards, they saved
about 0.7 microseconds per row and 0.1 to 1 ms per open, against a 16 ms keep rule, and carried a
transpiler, a window protocol and about 500 lines with tests. Both were deleted.
- **Why missed:** the plan reasoned from "vanilla repeats this work" without the cost of one repeat.
- **Prevent:** before a cache or memo goes into a plan, time one vanilla call and one cache hit on the
  game's runtime (a 20-line benchmark in the scratchpad) and multiply by the calls per action; keep it
  only if the product can clear the feature's own threshold.
- **Source:** `docs/reviews/rca-shadowfax-screens-speed-2026-10-19.md` findings 4, 5.

### Merge a long-lived branch with trunk's own tools and gates, not a hand-rolled script (merge 2026-10-30)
Two branches 373 and about 500 commits behind trunk were merged. The resolution hand-merged localization files with
a line script (which turned `\r\r\n` into `\r\n\r\n` in 12 files, the damage `TRANSLATOR_GUIDE.md` records for
`85cbd20c8`), hand-merged a generated file, kept trunk's translator but printed a command it rejects, and checked all
of it with the C# suite only. Trunk had since added an orphan-row gate and a stricter translator mode.
- **Why missed:** a branch-era habit (merge the text, run the tests) on a tree whose tooling had moved on.
- **Prevent:** for a generated file, run its generator; for language rows, seed with
  `translate_with_claude.py --sync-ids --seed-only --apply`; then run the full `/verify` (C# and Python suites) and
  every gate in `.ai/verification.md` on the merged tree before the review.
- **Source:** `docs/reviews/rca-merge-ui-speed-career-forks-2026-10-30.md` findings 1 to 4.

### List every consumer of a value a merging branch adjusts (merge 2026-10-30)
The career forks branch scaled troop knockdown resistance in `GetKnockDownResistance`. Trunk had meanwhile added
Hammerhand, which computes bash and kick knockdowns without that method, so the career pick silently did nothing
there. No conflict marked it.
- **Why missed:** a conflict-free merge reads as a safe merge.
- **Prevent:** for each quantity the branch changes (a resistance, a cost, an XP term, a model slot), grep trunk for
  every reader added since the branch's base, not only the method the branch hooks.
- **Source:** `docs/reviews/rca-merge-ui-speed-career-forks-2026-10-30.md` finding 5.

### A finding that repeats a lesson means the brief did not carry it (#769 E8 to E10, 2026-10-14)
The E8 to E10 review found seven defects that match lessons already on file: a service locator in a hook, an
outcome keyed on one path, an owed in-game check with no log line, one predicate made to answer a second
question, a new filter that an old reader missed, a sentence built from fragment keys, and tests that could
not fail. The builder had not read
the lesson files, and the orchestrator's brief had not named them.
- **Why missed:** a brief names files, steps and seams. The lessons live in 13 cross-cutting category files
  (the five this change repeated hold about 8,000 lines), and nothing in the spawn path opens them.
- **Prevent:** the Feature Developer template (`docs/ai-includes/agent-teams.md`) has a `Lessons:` slot. The
  lead fills it with the lesson headings that apply, by name and file, and the builder's report says what it
  did about each. A review that finds a repeat checks the brief first.
- **Source:** `docs/reviews/rca-career-e8e10-2026-10-14.md` pattern 1.

### A generator reads every fact the runtime owns from the runtime's source (#769 C1, 2026-10-15)
The career forks generator parsed the effect enum from C#, but kept hand copies of which types are flat,
class-filtered and mask-gated, which sign helps the player, and which troops pay upkeep. Each copy was wrong
or drifted while it was under review: TroopMorale priced as a count, penalties priced as perks, a new
class-filtered type refused, and upkeep counted by a field the runtime calls documentation only.
- **Why missed:** a rules file feels like configuration, so facts the code decides were typed into it.
- **Prevent:** before a generator writes a rule into its own config, ask who decides it at run time; if the
  answer is C# or data, parse that source at run time and fail with exit 2 when it cannot be found. Keep only
  design choices (units, budgets, caps, bans) in the rules file.
- **Source:** `docs/reviews/rca-career-forks-generator-2026-10-15.md` pattern 1.

### `dotnet test` is not the full suite: run the whole `/verify` before a review closes (Fords of War, 2026-10-31)
Fords of War closed a tier 1 review on "suite 30216/0" from `dotnet test` alone. `/verify` before the commit
then ran the Python tool tests, and `ShippedModuleStringsPinTests` refused all 81 text keys: they were
`FOW_*`, and TAOM keys start with `taom_`, `TAOM_` or `aom_`. The rename touched 32 files after the review.
- **Why missed:** the build and review cadence named `dotnet test` as the full suite. The Python tool tests
  (`tools/tests`, about four minutes) hold the gates for strings, generators and docs, and only `/verify`
  Step 2b runs them.
- **Prevent:** before a review closes, and before any "ready to commit" claim, run the whole `/verify`, Step 2b
  included. A new string key takes the `TAOM_<FEATURE>_` prefix.
- **Source:** `docs/reviews/rca-fords-of-war-2026-10-31.md` row V1.

### An unattended harness judges the process exit and the log tail, not only the done file (Fords of War, 2026-11-01)
The unattended Fords launcher took the match's done file as the end of the run. A crash at quit came after that file
was written, the CrashReport scan stopped at its `ended` time and the exit code was only logged, so the run passed.
Codex's remedy, fail on any nonzero exit, was wrong too: Bannerlord exits -1 (4294967295) after a normal `QuitGame`
with the clean-unload line present, so it would have failed every run.
- **Why missed:** the done file is the easiest signal to read and it is written by the code under test; the normal
  exit code of the live game was visible only in real runs.
- **Prevent:** judge the run by the process exit code and by the log from the run start to the end of the file.
  Learn the game's normal exit code from real runs before gating on it (accept 0 and 0xFFFFFFFF, fail on any other
  code), and scan for an ERROR CrashReport block past the done time.
- **Source:** `docs/reviews/REVIEW-LOG.md` entry "Fords of War night batch and whole feature" (A-F1); fixed in
  `8d883051e`.

### A draft manifest is `0.toml`, and its `fixed_in` is on trunk

The Seat's manifest started as `seat-of-seeing.toml`, with a change to `RepoManifestGateTests` to accept a name with no number, and no reader could open that file. Its `fixed_in` named a commit only the branch held, so a rebase would have turned every build into "predates fixed_in". `tools/ingame_checks/0.toml` with `issue = 0` needs no gate change: `--issue 0` reads it, `--owed` never reaches it, and `--post` stops at `gh`. Hold one draft at a time, and rename it when the issue exists.
- **Why missed:** the manifest began from "what lets the gate pass", not from "what a reader needs". The sibling's "commit before the feature" was copied without its reason.
- **Prevent:** do not change a gate to fit a draft. Before writing a manifest, run its reader on a rendered line. Its `fixed_in` is a commit already on origin: a commit on the local trunk can still be amended or rebased (#1108, [rca-gold-only-elite-troops-2026-11-09.md](../rca-gold-only-elite-troops-2026-11-09.md) row 1).
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), rows 6 and 7.
### A fast path goes in front of the path it replaces, never beside it (taom-src short names, 2026-11-03)

- **Why missed:** `path <short name>` resolved through a new index and then set the DLL as final. Every answer the old
  probe chain gave had to be rebuilt by hand: global types, a moved type, a removed module, a stale first row. Four were
  lost, and one was a regression for a type that used to resolve. The tests compared only the file name, so they could
  not see which DLL was read.
- **Prevent:** a cache or an index supplies the first guess, and a miss or a dead row continues into the slow path that
  already answers the question. Test the failure paths (a dead row, a wrong row, a cut index), and assert on what was
  read, not only on what came back.
- **Source:** `docs/reviews/rca-rules-review-2026-11-03.md`, "Second review", findings A to D and G.

### Run the whole tools suite at each work item, and prove a gate on a neighbour of its fault

A scene refusal broke `test_live_map_writers_main` for hours, because each builder ran its own tool's tests. `dump_crash`'s tests faked `returncode=0`, so a real procdump, which exits 0xFFFFFFFE after a good dump, read as a failure. Three new gates passed with a fault one step from the one they were written for.
- **Why missed:** scoped test runs read as verification, and each gate's red step used its own example.
- **Prevent:** `python -m unittest discover -s tools/tests -t .` before each block leaves a worktree. Run an external tool once for real before you fake its result. After a gate's first red, try one other spelling of the fault (another attribute order, element text in place of an attribute, a sibling element).
- **Source:** [rca-follow-ups-2026-11-04.md](../rca-follow-ups-2026-11-04.md) findings 5, 11, 13, 14, 17, 19.

### A last-resort path errs toward refusing

`8afe46d39` stopped `block-no-verify`'s raw fallback from over-blocking a message that named a flag, and lost eight refusals, among them `bash -c`. That path runs only past the reader's limit, on a reader crash or on an overrun, so a false refusal costs one retry and a missed one skips a gate.
- **Why missed:** a line said the fallback over-blocks, and nobody asked which side is safe there.
- **Prevent:** before you narrow a fallback, name what a false pass costs against a false refusal on that path.
- **Source:** [rca-follow-ups-2026-11-04.md](../rca-follow-ups-2026-11-04.md) finding 18.
### An unattended wrapper binds its PASS to the build under test (Seat field trial, 2026-11-04)

`tools/run_command_trial.py` judged the log's lines and never its `[BuildStamp]`, so a run of a stale deploy, or a log with no stamp, printed the normal PASS text. Deploying is a separate step, and three ordinary things leave an old build in place: a test run with `DisableModuleCopy`, F5 from another checkout, and a rerun after a fix with no rebuild. A `.dirty` stamp keeps its sha after any later edit, so the sha alone is not enough.
- **Why missed:** the contract named sibling runners as the shape, and both have the same gap. A shape copied with no question about what it lacks carries its gaps along. `tools/ingame_verdict.py:32-33,517-537` already binds evidence to a build.
- **Prevent:** a wrapper that can report PASS compares the stamp's sha with `HEAD`, the stamp's `.dirty` with the tree, and the stamp's time with every uncommitted file under the build's own pathspec, read from `Directory.Build.props`. If git cannot answer, it refuses.
- **Source:** [rca-seat-of-seeing-trial-2026-11-04.md](../rca-seat-of-seeing-trial-2026-11-04.md), rows 1, 23 and 24.

### A heartbeat write never ends a run, and a done write never loses the quit (Seat field trial, 2026-11-04)

The trial's status write sat inside the driver's try, so a failed `File.Replace` ended a healthy run as `autostart_failed`, and could replace a passing `final`. The runner itself is a producer: it reads that file every 30 s while the game replaces it every 5 s, and `File.Replace` throws `IOException` on .NET Framework while a reader holds the file. `Finish` entered `Done` first, so a failed done write also skipped the quit.
- **Why missed:** the shape it followed writes its files plainly. `FordsAutorunOutput.cs:36` already says "the quit must still follow" and was not read.
- **Prevent:** an unattended driver's file writes log and return. The test holds a real handle with `FileShare.Read`, because a fake that throws proves only the catch.
- **Source:** [rca-seat-of-seeing-trial-2026-11-04.md](../rca-seat-of-seeing-trial-2026-11-04.md), rows 5 and 6.
### A cache keyed on the version string serves old sources after a hotfix (engine bump, 2026-11-04)

Steam moved the game from changeset 125053 to 125270 and kept the version string v1.5.6. `taom-src` keyed its cache on that string and returned any cached file, so it served the old build's sources for over half an hour, while agents cited them as "decompiled from the installed DLLs". The drift banner compares the same string, so it stayed silent too. Only `BannerlordRefAsmVersion_PinnedGameVersion_IsTheSameGameBuild` noticed, because the changeset is compiled in.

- **Why missed:** every earlier update also changed the version string, so the string looked like the build's identity.
- **Prevent:** key a cache on something the update must change. `taom-src` now adds the write time of `TaleWorlds.Library.dll`. A new folder per build also leaves the old one alone for a session that reads it. The banner still sees only the string: that is owed in [v1.5.6-impact.md](../../migration/v1.5.6-impact.md).
- **Source:** [v1.5.6-impact.md](../../migration/v1.5.6-impact.md), "Hotfix: changeset 125270".

### Break the asset before you trust a gate you wrote for it (dire wolves, 2026-11-04)

`verify_mount_assets.py`, `gen_dire_wolf_anim_clips.ps1 -Verify` and the Blender report each printed success on the real wolf. A byte scan matched `x_trot` inside `x_trot_strafe`, so 8 of 40 clips could lose their tag or file; the gate exited 0 on no rows; `-Verify` passed with no masters on disk.

- **Why missed:** the gates were treated as checks on the work, so they had no tests, and they only ever met a healthy mount.
- **Prevent:** a gate gets a test that breaks each thing it guards, on the first commit. Match a resource by its exact item name, never by bytes. An exemption names the exact row it allows.
- **Source:** [rca-dire-wolf-2026-11-04.md](../rca-dire-wolf-2026-11-04.md).

### Test the function that decides what counts, on bad folders, before trusting the table (Fords of War, 2026-11-05)

`tools/fords_round_robin.py` counted matches that never finished, `.dirty` builds, swapped and smoke runs, and stopped on one unreadable report, which its queue read as "complete". Its pure functions had tests; `results_for` had none. This repeats the dire wolf lesson of 2026-11-04 the same day. The queue's own crash guard also matched the word "refused" inside a verdict line and paused a healthy round twice.

- **Why missed:** the tool printed sensible numbers on clean folders.
- **Prevent:** a counting function gets temp-tree tests with an unfinished, a foreign-build, a swapped and an unreadable folder on its first commit, plus a mutation check that disables each rule. A shell guard reads only the launcher's anchored closing line.
- **Source:** [rca-fords-of-war-2026-11-05.md](../rca-fords-of-war-2026-11-05.md).

### An Armory sync that replaces SubModule.xml must keep every Monster row (dire wolves, 2026-11-06)

A merge of KEYforce's Lorien and Snow Orc trees replaced the live Armory `SubModule.xml` on 2026-11-05 and lost the `lotr_monster_dire_wolf` row. The engine loaded no `dire_wolf`, logged only `Null object reference found with ID: dire_wolf`, and a wolf rider's portrait threw in `FillAnimationSystemData`.

- **Why missed:** no gate compared the Monster files on disk with the rows that load them, and the engine log line names no file.
- **Prevent:** `LiveMonsterRegistrationTests` (`tools/tests/test_verify_mount_assets.py`) fails on any Monster file without a row. After an Armory sync, re-run each creature's `apply_*_armory.py` dry run.
- **Source:** the dire wolf portrait crash, 2026-11-06; fix re-ran `apply_dire_wolf_armory.py --apply`.

### Wait for long suites with one command, and never stop a baseline at the first failure (Lorien, 2026-11-06)

Two suites started as `(cmd &)` inside a background Bash call returned at once, so the "completed" notice arrived while both were still running. A `pytest -x` baseline stopped at the first two failures and hid the third.

- **Why missed:** a detached subshell ends the harness's background command immediately, and `-x` is a habit from iterating, not from taking a baseline.
- **Prevent:** start the suites and wait for their summary lines in one `run_in_background` command with an until-loop that greps both result files. Take a baseline without `-x`. Name each failing test and whose uncommitted work causes it.
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) round 2, R8.

### A scan names its scope, and the scope is the whole install (leg armour, 2026-11-06)

The first `covers_legs` scan read four module folders and reported three vanilla leftovers. A rescan over the whole `Modules` folder found four more: one in NavalDLC and three in `SandBoxCoreMP`.

- **Why missed:** the scan roots were the folders the session already knew about. [evidence-over-claims.md](../../../.claude/rules/evidence-over-claims.md) C4 says an empty search proves absence only inside what it searched.
- **Prevent:** scan `Modules` as a whole when the question is "every item", and print the folders searched beside the count.
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) round 2, R7.

### A second round of changes after a deep review needs its own review or a named waiver (Lorien, 2026-11-06)

The deep review of 2026-11-05 covered the first round. The next day added a villager, five lord kit templates, a skip in `rebalance_armor.py` and the bow labels, and committed them on the strength of the validators and the test suites without a second `/deep-review`. CLAUDE.md asks for one before every commit that touches C# or XML.

- **Why missed:** the work felt like a follow-up to a reviewed change, and the commit body did not say what was reviewed and what was not.
- **Prevent:** run `/deep-review` on the new files, or write the waiver and its reason in the commit body. Never leave the gap unnamed.
- **Source:** [rca-lorien-snow-orcs-2026-11-05.md](../rca-lorien-snow-orcs-2026-11-05.md) round 2, R9.

### A live-install writer refuses while the game or Kit runs, and its check mode parses (dwarf attacks, 2026-11-06)

Two new writers for the live Armory, `bind_dwarf_attack_actions.py` and `gen_dwarf_attack_clips.ps1`, shipped without the game and Kit guard their siblings carry, and the binder parsed its output only on the write path. A commented-out row, a duplicate declaration with reordered attributes or a merge-conflicted snapshot passed `--check`, and the conflicted snapshot made `--apply` write three of four files before it threw. The tests passed every mutant that deleted a guard.

- **Why missed:** each tool was written from the shape of the closest sibling, and the sibling chosen (`gen_troll_anim_clips.ps1`) has no guard either.
- **Prevent:** a new writer to the live install copies `_gamedir.game_or_kit_running` (Python) or `Assert-GameAndKitClosed` (PowerShell) and exits 2; its planning loop parses every output in every mode before any write; run the reviewer's mutant script, not only the tests, before calling the tests done.
- **Source:** [rca-dwarf-attacks-2026-11-06.md](../rca-dwarf-attacks-2026-11-06.md), F11 to F13.

### A Ghidra script that names functions overwrites names a tool seeded (RTTI spike, 2026-11-08)

`RecoverClassesFromRTTIScript` on a seeded v1.5.6 project recovered 597 classes and made class-member C far easier to read. It also replaced 111 of the 2,061 seeded engine-method names with wrong ones: `IDebug_RenderDebugText` at `0x4A8890` became `rglString_base`. The three known functions tried first showed no change, because none is a class member, so a spot check of familiar addresses saw neither the gain nor the harm.

- **Why it nearly passed:** the count that looked best, default-named functions down from 18,626 to 14,834, says nothing about which names were replaced.
- **Prevent:** before any step that renames functions in a project, dump name and address, and diff after it. Count the non-default names that changed. Reordering does not repair them, because `_seed` names only default-named functions: re-apply the names after the step, and run it on a copy until that exists.
- **Source:** [adopt-rea-ghidra-2026-11-08.md](../adopt-rea-ghidra-2026-11-08.md).

### A "run this next" hint repeats every selector of the run that printed it (#1098, 2026-11-08)

The first `--summary` footer said to read one function with `--rva 0x<entry>`. After a run with `--dll <archived build>`, that advice falls back to the installed DLL, where the same RVA holds other code, and the tool exits 0. An archived-build run was the very case the feature doc measured. `native_crash_triage.py` already prints the DLL in its own `decompile:` line.

- **Why missed:** the hint was written for the default binary, and the test asserted only the flag name.
- **Prevent:** a printed follow-up command carries each option that chose the input, and a test asserts the option with its value.
- **Source:** [adopt-rea-ghidra-2026-11-08.md](../adopt-rea-ghidra-2026-11-08.md), review table.

### A tool that prints a setting to expose a bad run also judges it (#1103, 2026-11-09)

`perf_runs.py compare` gained a `settings` line so that an A/B run on the wrong Shadow Type would show. A group of four runs at Static Only and one at Static and Dynamic printed `shadowType=1/2` and an empty `inconclusive` list, although the tool already marks a compare across two scenes INCONCLUSIVE. No script reads the line, so the check depended on a person noticing one `/`.

- **Why missed:** the plan said "prints the new keys per group", and the printed line was taken as the safeguard. The new output was not put through the checks the tool already runs on its neighbours.
- **Prevent:** when a tool shows a value so that a bad input shows, give the bad case the tool's own verdict (a refusal, an INCONCLUSIVE reason, an exit code), and test that case. Ask the same question of every new line added beside existing checks.
- **Source:** [rca-shadow-instrumentation-2026-11-09.md](../rca-shadow-instrumentation-2026-11-09.md) row 1.

### The tag waits for the tool suite, and a release note is linked before it (v2.0.37, 2026-11-10)

v2.0.37 was tagged while the gate run on the release tree was still in the Python tool suite, and the run was stopped to save the wait. The suite has one red test at the tag: `test_doc_graph_ratchet`, because the release commit added two release notes that nothing links. The C# suite, the binding gate and the build were green, so the release looked verified.

- **Why missed:** `/release` wrote the notes and had no step for `docs/INDEX.md`. The two earlier releases left their notes unlinked too, and the ratchet's baseline had room for exactly one more file.
- **Prevent:** `/release` Phase 5 links the note from `docs/INDEX.md` and runs `check_doc_graph_ratchet.py`. Let `/verify` finish before the tag: the suite that is still running is the one that has not passed. An earlier lesson says the same of baselines ("Wait for long suites with one command").
- **Source:** [rca-engine-bump-v1-5-7-2026-11-10.md](../rca-engine-bump-v1-5-7-2026-11-10.md), finding 3.

### Land a commit on a shared checkout without writing another session's files (v1.5.7 bump, 2026-11-10)

`git merge --ff-only` into the trunk checkout was refused, because another session had unstaged edits in 18 files the bump changes. A scratch script merged the bump's change into each of those working copies, set the index entry to the new blob and fast-forwarded. It read each file once and wrote it a few seconds later with no second read: a save by the other session in that window would have been overwritten, and the script's own check would still have passed. No loss was found afterwards.

- **Why missed:** "Never write a reconstructed shared file to disk" was read as "do not lose their edits", which a three-way merge satisfies. The rule is about who writes the file.
- **Prevent:** when a fast-forward is refused over another session's edits, do not write their files. Push the branch to the remote trunk and let the other session take it with its own pull, or wait until the overlap is committed. A plain fast-forward is fine when no file the commit changes is dirty in that checkout: check the overlap first.
- **Source:** [rca-engine-bump-v1-5-7-2026-11-10.md](../rca-engine-bump-v1-5-7-2026-11-10.md), finding 4.

### Stop a background run by its own script path, and list the matches first (v1.5.7 bump, 2026-11-10)

To stop this session's gate run, a process filter matched the command text `unittest discover -s tools/tests`. Another session ran the same command from its own folder, and its three shell processes and one Python process were stopped too.

- **Why missed:** the filter named what the run does, and several sessions do the same thing at once. The earlier lesson on stopping a queue lists script names that only one session used.
- **Prevent:** match on the full path of the session's own script, or on its worktree path in the command line. Print the matching processes with their parents before stopping any, and stop by process id.
- **Source:** [rca-engine-bump-v1-5-7-2026-11-10.md](../rca-engine-bump-v1-5-7-2026-11-10.md), finding 18.

### A gate that a named file selects judges that file (siege wall gate, 2026-11-10)
The new `siege-walls` row of `tools/data_gates.py` was selected by a scene file named on the command line, but it ran its tool bare, and the tool then read the live install. A faulty scene in a staged drop or a channel folder got the install's PASS. Repeat of "A gate reads what its consumer reads, and proves it read all of it".
- **Why missed:** the row was tested for selection only, and the one manual run named the live file, where the default folder gives the same answer.
- **Prevent:** a `data_gates.py` row whose glob matches single files sets `files=True`, and its test asserts the command line that the runner builds, with a file outside the default folder.
- **Source:** [rca-helms-deep-siege-wall-2026-11-10.md](../rca-helms-deep-siege-wall-2026-11-10.md), review finding 1.

### A check that names a module's DLLs covers every DLL the module ships (TAOM.CoopCompat, 2026-11-12)
The TAOM.CoopCompat split moved the transport and the wire contracts into a second DLL, `TAOM.CoopCompat.Coop.dll`. The handshake's build identity still read the MVIDs of `TAOM.dll` and `TAOM.CoopCompat.dll` only, so a different second DLL passed as the same build. The packager's no-Coop-binary check read the module's `bin/` only, while the include-list copies a `.dll` from `ModuleData` or `Assets` too.
- **Why missed:** the split was reviewed for the engine's type scan, and nobody listed the other places that name the module's assemblies. The build identity had been judged "too little gain" before the split, when it would have needed a new wire field.
- **Prevent:** when code moves into a new assembly, grep for every list of the module's assemblies (identity, packaging allowlist, stamp checks, deploy items, reference gates) and test that each one covers the new DLL. A refusal for a file type covers the whole module tree, not one folder.
- **Source:** Kimi review of commit 561d1b308 (2026-11-12), findings F1 (MEDIUM) and F2 (LOW).

### A new in-game check manifest is loaded by tools/tests, which the C# suite never runs (#1121, 2026-11-12)
`tools/ingame_checks/1121.toml` shipped with `fixed_in = "UNCOMMITTED"`. The loader needs a sha (`[0-9a-f]{7,40}`), so `RepoManifestGateTests` fails and no verdict can run. The 39,019-test C# run passed. The same manifest also wrote its pass line in the prefix, where the loot was collected, not in the postfix that opens the screen, so a failing screen would still have read as a pass.
- **Why missed:** only `tools/tests` loads every manifest; my first Python run timed out and I read nothing from it. The pass line sat where the data was easiest to count.
- **Prevent:** after any manifest edit run `python -m unittest tools.tests.test_ingame_verdict`, and treat a timed-out run as no evidence. Use the trunk commit before the work as `fixed_in`. Write the pass line where the effect lands, and give every error text one tag that one `fail` pattern catches, with a test that scans the source for the `LogError` texts.
- **Recurred 2026-12-04 (#1715, [rca-claims-first-day-2026-12-04.md](../rca-claims-first-day-2026-12-04.md) F2):** the rule holds for an edit too. A change to what a check judges (here a day that became a skip) moves `fixed_in` to the trunk commit before the change, or older builds keep their verdict on the old question.
- **Source:** [rca-siege-retreat-loot-2026-11-12.md](../rca-siege-retreat-loot-2026-11-12.md), findings 1 and 4.
- **Recurrence (#1721, 2026-12-04):** the Board Is Set's draft manifest failed only on a failed `[Check]` line, so an `[ERROR] [BoardIsSet]` line or a match left after a wrong look still passed. Its fail list now holds the error tag, and `BoardErrorLineTests` scans the source for it. [rca-board-is-set-2026-12-04.md](../rca-board-is-set-2026-12-04.md) W1.
- **Exception (#1768, 2026-12-05, [rca-board-strip-2026-12-05.md](../rca-board-strip-2026-12-05.md) F1):** "the trunk commit before the work" holds only for a check whose line the work itself adds. A manifest that judges a line older builds already write (the board manifests 1751, 1762, 1768 judge the #1721 match line) passes on every trunk build after that commit, with or without the feature. Point its `fixed_in` at the feature commit on origin, and test that a build outside it reads NOT REACHED.

### When a hand count becomes a command, re-check every quantifier beside it against that command's list (plan 051, 2026-11-13)

Plan 051 replaced the README's "29 tools honour it" with a `git grep -l` command and its dated
count (50). The count was right, but "Every one falls back to `E:\Steam\...`" now ranged over the
50, and `weapon_xml/config.py` in that list has no fallback. The three tools described as
inheriting the variable were members of the 50, and the `_gamedir` importer list (90) included six
that only use its process and path helpers.
- **Why missed:** the executor reproduced the numbers but not the sentences that quantify over them.
- **Prevent:** after swapping a count for a command, run the command, then test each "every",
  "all", "only" and "the N that" in the surrounding paragraph against its output, by script where
  you can. Name an exception rather than keep a universal claim.
- **Source:** [rca-tools-dead-scripts-and-test-speed-2026-11-13.md](../rca-tools-dead-scripts-and-test-speed-2026-11-13.md) F3, `/deep-review` Agent 5 and the Tooling lens.

### A new mesh gate is calibrated on an approved asset, and its canary runs every branch (#1153, 2026-11-13)

The first run of `tools/blender/mesh_preflight.py` failed the approved `erebor_dwarf_house_01`: 0.99%
of its surface is seen only from behind, the limit copied from `unwrap_texture_sets.py` was 0.1%, and
the 36 faces are thin trim slabs wound inward with a face right behind each, so no hole shows. The
canary (one good file, one broken copy) then passed, and review still found two faults in paths it
never took: the views cropped any mesh taller than three quarters of its box diagonal, and the
sampling path for meshes over 200,000 faces used a stepped bmesh slice, which Blender refuses.
- **Why missed:** the limit came from a tool built for one icon, and the canary's file was wide, low
  and small, so the picture height and the face cap never came into play.
- **Prevent:** before a new geometric check gets a fail limit, run it on an asset Mike has approved
  and set the limit from that number. Give the canary one case per branch of the Blender-side code:
  a tall mesh, a mesh over each size cap (force the cap low), a hidden object. A branch no canary
  ran is unproven, whatever the unit tests say about the pure rules.
- **Source:** [adopt-blender-skills-2026-11-13.md](../adopt-blender-skills-2026-11-13.md), "What changed against the plan" and "Review of the change set".
### A tool that takes its arguments by value needs a file that carries them (/improve, 2026-11-12)
The skill said to build a workflow's args with `improve_ctl.py args --out <file>` and hand them to the Workflow tool. The tool takes args by value, and the args hold the 9 KB dispatch rules, so each launch meant typing 20 KB of JSON into a tool call. The run wrote its own wrapper generator in scratch: a script that embeds the JSON and calls the workflow script through `workflow()`.
- **Why missed:** the earlier runs pasted the args, and nobody priced the paste or its risk of a slip.
- **Prevent:** `improve_ctl.py args ... --wrap <script.js>` writes that wrapper; SKILL.md "Phases" and run-protocol "Launching a workflow and waiting for it" use it. When a harness tool cannot read a file, give the generator an output form the tool can run.
- **Source:** `plans/_audit/2026-11-12-fable/PROGRESS.md`, log of 2026-11-12 21:46.


### An orchestrator that may not end its turn needs a wait that blocks (/improve, 2026-11-12)
SKILL.md forbids ending a turn while agents run, and the harness has no blocking wait, so the run wrote three scratch scripts that polled `improve_ctl.py watch` in a loop. The liveness watch was a separate background loop that could be forgotten.
- **Why missed:** the rule said what not to do, and no tool gave the allowed form.
- **Prevent:** `improve_ctl.py watch --dir <folder> [--dir <folder>] --wait 570 [--step N]` blocks until an agent finishes, an agent is newly flagged, no agent has been at work for two looks in a row, or the limit passes. Every wait is then also a liveness check. Use each return for the spec check of what finished. The first version of the wait ended on any state that already held (a flag that stood, the moment between two waves with no agent), so it did not block when it mattered: a wait ends on a change, never on a state.
- **Source:** `plans/_audit/2026-11-12-fable/PROGRESS.md`.


### A tool that routes review lenses by file type overrides the skill's risk tier (/improve, 2026-11-13)
`improve_ctl.py args review` gave every C# branch six lenses. The deep-review skill had since gained a risk tier table that launches one or two and keeps the rest for a second wave. The run edited the generated args by hand to follow the skill.
- **Why missed:** the tier rule landed in the skill on 2026-10-22, and the tool that mirrors the skill's routing was not on the list of its consumers.
- **Prevent:** a review item carries `tier` (1 or 2); the tool routes that tier's wave and names the lenses it leaves out, so the lead reports them SKIPPED BY TIER. When a skill's routing rule changes, grep for every tool and workflow that copies it (`lenses_for`, `LENS_ORDER`, `WAVES`).
- **Source:** `plans/_audit/2026-11-12-fable/DECISIONS.md` row 10.


### Convergence rounds find a LOW in the last round's prose nearly every time (/improve, 2026-11-13)
Six branches each ran a lead, a convergence round, a fix pass and a second round. Every round 1 finding was LOW. Most were wording in the review's own records (a file count, an "only" that overstated a gate), and two second rounds found another LOW in the text the fix pass had just written. Review cost 6.0 M of the run's 12.5 M subagent tokens. Three refuters cost 0.8 M and narrowed or cut 22 of 27 findings before any plan existed.
- **Why missed:** the loop treats every severity alike, and a reviewer at max effort that reads prose finds something in prose.
- **Prevent:** `--stop-on-low` (`stopOnLow` in `review.js`): a round whose findings are all LOW ends the loop and hands them to the orchestrator, who fixes the ones in code, tests and comments and tracks the ones in records. Spend agents where they overturn claims (refuters before plans), not where they polish records.
- **Source:** `plans/_audit/2026-11-12-fable/PROGRESS.md` rows "8 Review"; the three review workflow results.


### A workflow prompt that prescribes `fix(` makes every review commit a fix (/improve, 2026-11-13)
`review.js` told the lead to commit with the subject `fix(<scope>): ... review follow-ups` and the fix pass with `fix(<scope>): ... convergence fixes`. On six branches those commits changed tests, comments and review records, and their bodies said "No change in game". `/release` builds the changelog from commit subjects, so each would be listed as a fix. A convergence reviewer flagged one of them; the others have the same type.
- **Why missed:** the subject was a literal in the prompt, and the commit rule the agents receive did not say what each type means.
- **Prevent:** the prompts now ask for `<type>` chosen by what the commit changes, and dispatch rule 10 defines the types (`fix` only for a defect in shipped behaviour). A literal in a prompt is a decision made for every case: write the rule, not the value.
- **Source:** the review result of plan 050, convergence round 1, finding 1; `plans/_audit/2026-11-12-fable/FOR-MIKE.md` item 16.


### File a red baseline as an issue only after a look at the trunk (/improve, 2026-11-12)
The run's baseline showed nine failing tool tests on the trunk, and the run filed #1135 for them. A trunk commit 15 minutes younger than the baseline had already fixed them, so the issue was closed two hours later.
- **Why missed:** the dedupe step searched open issues, not the commits made since the baseline.
- **Prevent:** before filing a failure the baseline shows on the trunk, fetch and read `git log --oneline <baseline>..origin/<trunk>` (run-protocol "Issues").
- **Source:** #1135.

### Before you write "by design", search the decision records, not only the docs (#1155, 2026-11-13)
PatchShield's protected-owner list does not match TAOM's own Harmony id `com.taom.mod`, so its rescue strips TAOM's patches too. Asked to decide what to do, the main session found four feature docs that describe the strip as the rescue, concluded "by design", told the maintainer so, and wrote it into two comments, a pin test, an RCA line and a public issue. Decision D13 (`plans/_audit/2026-10-02-perf/DECISIONS.md`, with the scope in `FOR-MIKE.md` item 15) had already settled it the other way: strip only the owner whose patch threw, then protect the id; the plan is owed. A review lens found the record.
- **Why missed:** feature docs describe what the code does, and four of them agreeing read as intent. The search covered `docs/features`, `docs/reviews/lessons` and the git history, not `plans/`. Codex confirmed the same pin, because its prompt named only those four docs.
- **Prevent:** before "by design", "decided" or "do not change" goes into a comment, a test or an issue, run `git grep -n "<symbol or id>" -- plans docs/adrs` and read every `DECISIONS.md` and `FOR-MIKE.md` hit. If a decision exists, cite it with its date; if none exists, write "current behaviour" and say that the reason is not recorded. A prompt that asks a reviewer to confirm a decision names the decision records as well as the docs.
- **Source:** [rca-finalizer-rethrow-and-wotr-repair-2026-11-13.md](../rca-finalizer-rethrow-and-wotr-repair-2026-11-13.md) row 2; `/deep-review` Agent 5.
### Tools that must scan the same folders read one list, and a gate that nothing runs guards nothing (#1132, 2026-11-13)
`561d1b308` added the `CoopCompat` project and taught `harvest_literal_loc_keys.py` and one C# test to read its literals, so its two rows were registered in TAOM's English file. `check_orphan_loc_rows.py` kept its own tuple, `("Main", "Client")`, and called both rows unread: exit 1 on the trunk. `LocalizationKeyConsistencyTests` kept the C# default list and never compared CoopCompat's defaults with their rows. `data_gates.py` had no row for the gate and no test runs it on the repo, so the failure stayed until an audit agent ran the gate by hand.
- **Why missed:** the commit changed the lists that its own test run touched. The gate's list was a literal inside a function, nothing tied it to the harvest tool's, and no step of `/verify` ran the gate on a strings change.
- **Prevent:** the registering tool and the gate read `CODE_ROOTS` in `tools/_loc_sources.py`, and `data_gates.py` runs the gate (`loc-orphans`) when an English strings file changes. When a project that holds player text is added, grep `tools/` and `TAOM.Tests/Infrastructure` for the folder name of an existing one (`"Client"`) and add the new project to every scan that is a twin of one you changed. A new gate gets its `data_gates.py` row in the commit that adds it.
- **Source:** [rca-messenger-arrival-1133-2026-11-13.md](../rca-messenger-arrival-1133-2026-11-13.md), finding 13; `/deep-review` Tooling lens.

### A stray process that eats a core makes a day of timing numbers provisional: list the top CPU processes before a measurement (yotthani, 2026-10-01)
yotthani's PerfView and WPR captures showed samples only in the first second (7.19 million `ETW_TASK_LOST_EVENT`). The cause was a `python3 - <<'E'` call with an empty heredoc, started from another Claude session on 30.09 at 12:48 through the Windows Store alias, which left a `python` process running for 26 hours (1449.5 CPU minutes, 2.95 million ETW events). Every PerfProbe run of 01.10 ran with one core taken and disturbed scheduling; yotthani marked those numbers provisional and kept only the structural findings (`yotthani/MithrilForge` `docs/perf-audit/profiling.md`@ea7a7bfb lines 58-118, `[verified]` in the source; the source does not name the machine). Its fallback when kernel sampling fails is Very Sleepy in user mode, with module load addresses saved and the addresses mapped to Ghidra function ranges; lines 72-74 give the cause and lines 86-87 the check. TAOM runs several Claude sessions at once, so it has the same exposure, and CLAUDE.md already bans the `python3` spelling.
- **Why missed:** the harness froze the scene, build and texture quality but accepted whatever else was loading the machine, and a hung helper from another session leaves no trace in the run's own log.
- **Prevent:** before a timing run, list the busiest processes (`Get-Process | Sort CPU -desc | select -first 8`, the command in the source) and end or wait out anything that is not the game; write the check into the run's notes. See [perf-method.md](../../ai-includes/perf-method.md) section 2.
- **Source:** yotthani, MithrilForge `docs/perf-audit/profiling.md`@ea7a7bfb lines 58-118.

### A tool that builds an output path from an asset name or an id resolves it inside the output folder (yotthani, `SafeOutPath`, no incident cited)
yotthani's `MithrilForge.Crowd` tool builds every output file or folder name that comes from an asset, an XML id or an option through `SafeOutPath` (`src/MithrilForge.Crowd/CrowdCommand.cs@ea7a7bfb`, tests `tests/MithrilForge.Crowd.Tests/SafePathTests.cs`, commit `5f72986`): characters invalid in a file name and `/`, `\` and `:` become `_`; a name containing `..` is refused (so `a..b` is too); and the resolved path must lie inside the output folder (a case-insensitive prefix check), else it throws an `ArgumentException` that the verbs report as an input error. It is a hardening against names in third-party packages; the source cites no incident. TAOM has not checked whether any of its tools under `tools/` builds an output path from a mesh or item id.
- **Why missed:** an id read from a package looks like a plain string, and the write path is built a few lines later.
- **Prevent:** a tool that writes files named by data it did not author joins them under a fixed root with the three rules above, and has a test for `..`, a drive letter and a separator in the name. Check `tools/` for such writers before the next tool is added.
- **Source:** yotthani, MithrilForge `CrowdCommand.cs` and `SafePathTests.cs`@ea7a7bfb; commit `5f72986`.

### A scoped tool run can change data outside its scope (restat `--culture`, 2026-11-13)
`restat_melee_blades.py --culture anduinvale` lowered four Dale blades. The tool labels an item with its first wearer's culture, and `troops_anduinvale.xml` loads before the Dale file, so Dale's own weapons were in scope. 54 troops of four cultures carry them. The report listed the blades, and nobody read the list against the scope (#1241).
- **Why missed:** the operator trusted the flag's name, and the check after the run priced only the cultures in scope.
- **Prevent:** before `--apply` of a scoped run on shared data (a blade, an item, a roster), read the dry run's list of objects it changes and name every other owner of each one. After the run, measure every consumer of the changed objects, not only the scope.
- **Source:** [rca-starter-cap-upgrade-paths-2026-11-13.md](../rca-starter-cap-upgrade-paths-2026-11-13.md), finding 4.

### A gate that checks ids passes stale values (starter kit `--verify`, 2026-11-13)
`generate_starter_kit.py --verify` checked that every starter id existed. Once the starter's blade factor depended on other blades (the sibling cap), a restat of a sibling could bring #1224 back while the gate printed "OK: no drift".
- **Why missed:** the gate was written when a starter's stats depended only on its donor, and the change that made them depend on other data did not revisit it.
- **Prevent:** when a generated value starts to depend on new inputs, make the reversion gate compare the generated text with the plan, not only the ids, and add a test that moves an input and expects drift.
- **Source:** [rca-starter-cap-upgrade-paths-2026-11-13.md](../rca-starter-cap-upgrade-paths-2026-11-13.md), finding 6.

### A harness tool that reads an undocumented harness file must say when it cannot confirm (#1248, 2026-11-13)
`tools/work_claims.py` ties a claim to a live session through `~/.claude/sessions/<pid>.json`, a file the harness writes and does not document. A claim whose row was missing, or named another session, still returned exit 0 "claimed", and every other session then read it as ended, so the tool built to stop duplicate work could fail with no word. The rule it serves also told every AI client to claim, and only a Claude session has the id a claim needs.
- **Why missed:** every test and the hand run used a registry where each row matched; nobody read the rule as Codex would.
- **Prevent:** after a write that a later reader judges by an outside file, read it back through that reader's own test (`is_live`) and give a distinct exit when it fails; give the consumer hook a sandbox test with a fake of the outside file. Before an AGENTS.md rule names a tool, run the tool without the Claude environment.
- **Source:** [rca-work-claims-2026-11-13.md](../rca-work-claims-2026-11-13.md), findings 1 to 3.

### When a fix moves to another module, move its guards and its release path too (dwarf rider rows, #1226, 2026-11-14)
PR #1209 kept 223 rider rows in TAOM's tracked `action_sets.xml`, where a reinstall could not touch them, one test read them and every TAOM build shipped them. Moving them into the Armory's `as_dwarf_warrior` was correct data, and the review still found the guards left behind: the Armory is untracked and ships only in Mike's editor package (all three channels held an older copy), `package_release.py` and `/release` never read Armory rows, no replay gate saw an art drop undo them, and the rewritten test lost the elephant and chariot coverage and accepted a conflicting duplicate row, while the engine keeps the last row of a type.
- **Why missed:** the plan covered the data and the reinstall, not the release path or the tests' new inputs. I ran the rewritten tests only against good data.
- **Prevent:** before a move, list what guarded the old home (a test, a gate, a release check, a doc claim) and where each lives afterwards. Run every rewritten test against the bad data it exists to catch (delete a row, add a conflicting one, point it at a stale channel folder) and keep the run in the review. A presence check on rows the engine resolves by position compares the effective binding, not membership. Grep the old home's claims ("guard", "can be deleted", "at the end of"), not only its names, and exclude `.tmp/` first.
- **Source:** [rca-dwarf-rider-rows-move-2026-11-14.md](../rca-dwarf-rider-rows-move-2026-11-14.md), findings 1 to 5 and 7.

### A coverage test that matches source text misses a severity held in a constant (`CommitGateCoverageTests`, #1271, 2026-11-14)
The test that ties every ERROR code to the commit hooks scanned `severity=Severity.ERROR, code=...` in the validator's source. `WORN_ARMOUR_CEILING` takes its severity from `WORN_ARMOUR_CEILING_SEVERITY`, so flipping that constant to ERROR without a hook line would have passed the test.
- **Why missed:** the scanner was written when every severity was a literal at its call site.
- **Prevent:** a test that reads source text resolves the forms the code may use (a module constant, a code constant), and a test flips the real constant in memory and expects the code to become enforced (`test_a_severity_constant_flipped_to_error_makes_its_code_an_enforced_code`).
- **Source:** [rca-weapon-armour-rebalance-2026-11-14.md](../rca-weapon-armour-rebalance-2026-11-14.md), finding 17.

### Code written for data not applied yet says so, and is safe on today's data (#1271, 2026-11-14)
The tournament prize rule, the arena doc and several comments described the Armory as the rebalance will leave it, while the Armory still holds today's values. The Tierf sentence was wrong for today's items, and a comment's counts held only for the planned data.
- **Why missed:** the author wrote against the planned values and checked the text against them.
- **Prevent:** a rule or comment that depends on a later data step names that step, and a test runs the rule on today's shipped values as well as the planned ones. Counts go in the feature doc with the command that prints them, not in code comments.
- **Source:** [rca-weapon-armour-rebalance-2026-11-14.md](../rca-weapon-armour-rebalance-2026-11-14.md), findings 19 and 20.

### A caller that derives a provenance flag needs its own test (tournament prizes, #1271, 2026-11-14)
`TournamentPrizeRules.Fits` was pure and well tested, and every test passed the "from the class table" flag itself. The caller derived it as `GetClass(id).HasValue`, but the armour gate also gives an untabled piece a class from its engine tier, so a low-value untabled chest entered the regular prize pool.
- **Why missed:** the rule's tests supplied the provenance, so the one line that computed it in production had no test.
- **Prevent:** when a rule takes a flag about where a value came from, expose the provenance from its owner (`IArmourGateService.GetTableClass`), pass the value rather than a bool, and test the caller with the real owner on substituted adapters.
- **Source:** [rca-weapon-armour-rebalance-2026-11-14.md](../rca-weapon-armour-rebalance-2026-11-14.md), findings 18 and 25.
### An image tool that drops a channel changes what the Kit compiles (banner sheets, #1272, 2026-11-14)
`tools/pack_banner_sheets.py` read every sheet with `convert("RGB")` and wrote repacked sheets as RGB. The Kit's `Albedo (DXT1/DXT5)` type picks DXT1 for a source with no alpha channel, and the banner material draws a DXT1 sheet as speckled dots, so the v2.0.40 repack broke every sheet it wrote. Two renamed PSDs were already RGB, and the authoring doc named `DXT1, 8.000 Mb` as the expected result.
- **Why missed:** the audit checked names, cells, sprites and source hashes, never the channels; the Kit gives no warning; nobody looked at a rendered banner after the repack.
- **Prevent:** a tool that rewrites an engine source keeps every channel the engine reads, and its gate checks the property the compiler keys on (`no_alpha` in the audit). After a bulk asset rewrite, look at one rendered result in the game or the Kit before the commit.
- **Source:** issue #1272.

### Bring a generator's output back with the tool that mirrors its folders, never file by file (sprite regeneration, #1272, 2026-11-14)
The Kit's sprite generation re-saved all 13 GUI `_tex.tpac` files. I copied back only the 3 banner files I expected to change, so the 3 `ui_custom_fonts_*_tex.tpac` headers stayed old in the repo, ready to go back over the install at the next build beside caches compiled for the new ones. `tools/sync_sprite_bake.ps1` mirrors exactly the generator's folders, and four docs named it, but not the banner doc I followed.
- **Why missed:** I chose the files from what their sources should change, not from a diff of the output folders; no gate compares the repo's GauntletUI packages with the install's.
- **Prevent:** after any Kit generation, run its sync tool (`sync_sprite_bake.ps1 -WhatIf`, then for real) and diff the output folders; a doc for a workflow that ends in a generator names that tool in its own steps.
- **Source:** [rca-banner-sprite-regen-2026-11-14.md](../rca-banner-sprite-regen-2026-11-14.md), finding 1.

### Build with the defaults too when a change compiles against a newer dependency build (#1280, 2026-11-15)
`TAOM.CoopCompat.Coop` gained code against Coop's session API, which only a session Coop build has. Every build and test in the slice passed `-p:CoopBinDir` for that build, so nobody saw that the default build (the installed Coop, as `build.ps1` and a contributor use it) failed with CS0234.
- **Why missed:** the override that made the work possible was on every command, including the verify runs.
- **Prevent:** before review, build once with no override. When the code needs a newer API, the project picks a stub by a marker file (`Exists()`), and both builds run in `/verify`.
- **Source:** [rca-ld-coop-session-2026-11-15.md](../rca-ld-coop-session-2026-11-15.md), F2.
### A launcher that reads HEAD once at launch also names that build in its PASS (#1075, 2026-11-15)
`run_scenario.py` compared the build stamp with HEAD at judge time, so a commit during the run failed a good run. After the fix to read HEAD at launch, its PASS still named no build, so a later reader could quote it for another commit. An unknown HEAD failed only after the whole game had run.
- **Why missed:** the wrapper copied the sibling's stamp check but not its timing (`run_long_defeat.py` reads HEAD once in `main`) or its report text. This repeats "An unattended wrapper binds its PASS to the build under test".
- **Prevent:** when you copy a check from a sibling launcher, copy where it reads its reference, what it prints on PASS and when it refuses. Test each one: a commit during the run, a PASS text with the sha, a refusal before launch.
- **Source:** [rca-scenario-event-window-2026-11-15.md](../rca-scenario-event-window-2026-11-15.md), findings 3, 4 and 6.

### Pin the package facts a build guard is scheduled around (Dependencies deploy guard, 2026-11-16)
`FailOnMissingBundledDlls` runs `BeforeTargets="PostBuildCopyToModules"` and mirrors `CopyBinariesWindows`' condition rather than `DisableModuleCopy`. Both choices depend on the pinned Bannerlord.BuildResources `Basic.targets` (declaration order, and a clean that ignores `DisableModuleCopy`), and the wiring tests read only our csproj, so a package bump could silently stop the guard running first.
- **Why missed:** the package facts were verified once by hand, and the tests checked our side of the contract only.
- **Prevent:** when a target is ordered or conditioned around a dependency's targets, add a test that reads the pinned version's file from the NuGet cache and asserts those facts (Inconclusive when the cache lacks it).
- **Source:** [rca-dependencies-deploy-dlls-2026-11-16.md](../rca-dependencies-deploy-dlls-2026-11-16.md), finding 2.
### An advisory tier that waits for an issue to close is never promoted (shield and two-hander gate, #1312, 2026-11-15)
`audit_polearm_shield_parity.py` reported two-handed weapons beside a shield as WARN, with the comment "once #450 is closed, move TwoHandedWeapon into this set". #450 closed and nobody moved it, so the count grew from 33 to 98 to 114 rosters, and the 2026-11-05 RCA saw it and filed nothing.
- **Why missed:** the promotion was a note in a comment, owned by no commit; closing the issue did not touch the tool.
- **Prevent:** the commit that closes the issue an advisory tier waits on also edits the gate, and a hold carries its reason in the table (`KNOWN_FAILURES`), never a WARN that nothing reads.
- **Source:** issue #1312.

### A gate that mirrors engine loading must find files the way the engine does (placeholder weapons, #1354, 2026-11-16)
`audit_polearm_shield_parity.py` applied each module's `ModuleData/<name>.xslt` by file name. The engine applies the stylesheets that `SubModule.xml` `<XmlName>` rows name, and TAOM's placeholder registrations sit in `placeholder_weapons/`, so all 20 `taom_ph_*` weapons resolved to no usage and their 270 places beside a shield were never judged. Reading the rows then pulled in NavalDLC, which TAOM declares incompatible, and its pieces showed as dangling.
- **Why missed:** the file-name rule matched every stylesheet that existed when the gate was written; nothing failed when a new one used a subfolder.
- **Prevent:** derive the file list from the manifest the engine reads (`SubModule.xml` rows, `<IncompatibleModules>`), and test both edges: a row's subfolder file counts, a file no row names does not. Make an input the gate cannot judge fail the run: a roster weapon that resolves to no usage now fails instead of passing in silence.
- **Source:** issue #1354.

### A fix to a helper must reach its copies (melee catalogue, #1372, 2026-11-16)
#1354 fixed `merged()` in `audit_polearm_shield_parity.py`, but `melee_catalogue.py` held a copy whose docstring said "Copied in shape from `tools/audit_polearm_shield_parity.py:merged`". The copy kept the file-name rule and read NavalDLC, and `generate_troop_roster_page.py` had a third loop of its own, so NavalDLC's stub of `northern_round_shield` replaced SandBoxCore's on the roster page. Reusing the gate's rule also showed that the catalogue must leave TAOM's own placeholder sheets out: `taom_schema.price_placeholders` adds the tree's registrations, and a deployed copy would hide one the tree lost.
- **Why missed:** the fix searched for the defect in the file the issue named, not for other code with the same shape.
- **Prevent:** when fixing a helper, grep for its copies (the function name, "Copied in shape from", the same loop) and fix or file each in the same change. Before reusing a loader, read what each caller adds on top of it.
- **Source:** issue #1372.

### A loop over a set decides ties by hash order (melee ladder report, #1379, 2026-11-16)
`analyze_melee_ladder.py` looped over `Troop.items`, a frozenset, and kept the first of two equal weapons, so one row of the report named a different axe from run to run on the same data. Python salts string hashes per process, so a test inside one process never sees the change.
- **Why missed:** each run looked stable; only two runs side by side, or two `PYTHONHASHSEED` values, show it.
- **Prevent:** when output depends on the order of a set (a tie-break, the first match, a dict filled from it), loop over `sorted(...)`. Prove a generator or report deterministic by running it under two or more `PYTHONHASHSEED` values in subprocesses.
- **Source:** issue #1379.

### A gate that mirrors engine loading needs the engine's module set too (shield gate and catalogue, #1375, 2026-11-16)
After #1354 the gate and the catalogue found stylesheets through `SubModule.xml` rows, but they still read every installed module, so AWOIAF_Armoury's 280 crafting pieces and its items counted in a TAOM campaign where it never loads. They also read `.xslt` where the engine reads `.xsl` first, applied rows meant for multiplayer, and keyed modules by folder name (SandBox's Id is `Sandbox`).
- **Why missed:** each fix copied one rule of `MBObjectManager.GetMergedXmlForManaged` at a time; no test listed the whole function's branches.
- **Prevent:** when a tool mirrors an engine loader, list every branch of the engine function (module active, game type, file suffix, file or folder) in the docstring or a test map, and make each one either a test or bad input (exit 2) that names what the tool does not model.
- **Source:** issue #1375.

### A tool that models one game mode must name every mode the mod plays (shield gate, #1398, 2026-11-16)
The first #1398 change kept only rows for Campaign. On the live install that dropped TAOM's own Fords of War `fords_items.xml` (a CustomGame row) from the gate, and it made 429 pieces that Native's campaign `weapon_descriptions.xml` lists, but only its multiplayer file defines, read as dangling. The side-by-side run against trunk showed both before any commit.
- **Why missed:** the issue text named only the multiplayer files to drop; nobody listed the game types TAOM itself uses.
- **Prevent:** before filtering data by game type, list the files the filter drops on the live install (one line of Python over `loaded_files`, which replaced `other_game_files` in #1404) and read each name. Name the mod's game types in one constant (`GAME_TYPES`).
- **Source:** issue #1398.

### A ladder rule reaches every tool that prices against the ladder (shield view, #631, 2026-11-16)
The shield view (a troop with a shield is judged on the modes a shield allows) went into the validator, the fixer and the blade restat, but not into `generate_placeholder_weapons.py`. The generator banded and capped placeholders for shield carriers on the two handed mode, and the validator then flagged one of them over its tier limit.
- **Why missed:** the consumers were found by grepping the calls that judge troops (`findings`, `judge`, `band`). The generator caps with `tier_limit` and `max_factor` row by row and never calls them.
- **Prevent:** before changing how the ladder judges a weapon, grep every caller of `melee_ladder.` (`tier_limit`, `max_factor`, `class_limit`, `band`, `target`, `judge`, `findings`) and of `melee_catalogue.price_all`, and list each tool as changed or as left on purpose.
- **Source:** [RCA](../rca-melee-tier-tolerance-2026-11-16.md) F1.

### A check moves with the rule it guards (tier clones, #631, 2026-11-16)
The placeholder spec's overlap check, which keeps `placeholder_for` to one match, ran only inside `build()`, which needs the installed Armory. The tier clones made the spec the source of a swap rule that three troop generators also read, with no check and no test of the rule.
- **Why missed:** the check was written when `build()` was the spec's only reader, and the port added readers without moving it.
- **Prevent:** when a data file gains a second reader, put its validation where the file loads (`load_spec`), not in one consumer, and test the rule in both directions.
- **Source:** [RCA](../rca-melee-tier-clones-2026-11-16.md) F1.

### Before a batch in a long-lived worktree, read what trunk changed in its files (#1439, 2026-11-17)
A port ran in one worktree all day while trunk moved 7 commits ahead. Batch D fixed the civilian sets of 47 dwarf troops that trunk had fixed that morning in #1431, a different way, with a generator field and a self-check that collide with the port's at the merge.
- **Why missed:** the batch compared the external fix with the worktree, and the plan compared it with trunk only at the start of the day. The trunk commit was in the git log shown at session start. Lens 7 found it by comparing the branch with trunk.
- **Prevent:** before each batch or sub-task in a worktree, run `git log HEAD..bannerlord-1.5.x -- <files the batch will touch>` and read each hit. Brief review lenses with that output, so a reviewer does not inherit the stale premise.
- **Source:** docs/reviews/rca-silas-port-data-2026-11-17.md F1.

### Before a crash fix, search open PRs and every branch for the throwing method (#1475, 2026-11-18)
A crash bundle was investigated, fixed and reviewed on a new branch while PR #1463 already carried a `Patch169` for the same throw, and PR #1477 a save repair built on it. Lens 1 found it in the second review wave with `git log --all -S"Patch169"`.
- **Why missed:** the work claim was keyed by the crash signature, which another author had no reason to use. `/investigate` read `git log` on the affected files of the current branch only.
- **Prevent:** in `/investigate` Phase 1, run `gh pr list --state open --search <Method>` and `git log --all --oneline -S <Method>` for the method that throws, before any fix. Claim a crash by its throwing method as well as its signature.
- **Source:** [rca-retinue-disband-roster-2026-11-18.md](../rca-retinue-disband-roster-2026-11-18.md) F2.

### Before merging a data PR, run every tools/tests module, not only its own (#1478, 2026-11-19)
PR #1478 added 270 tournament templates as `NPCCharacters`. The merge review ran the generator's own tests, `validate_moduledata.py` and the polearm-shield audit, all green. `test_audit_troop_formation` then failed on trunk: it read the 170 multi-roster templates as troops with a wrong `default_group`. Fixed in #1483 by skipping the template file.
- **Why missed:** the review chose the gates by the PR's description; the PR body listed the gates that failed on trunk too, and nobody compared the full `tools/tests` run with trunk.
- **Prevent:** before merging a PR that adds ModuleData, run `python -m unittest discover -s tools/tests -t .` on the PR merged with trunk and on trunk, and compare the failure lists.
- **Source:** PR #1478 merge review; fix PR #1483.

### A list whose comment names its source file gets a test that reads that file (#623, 2026-11-19)
`validate_mesh_refs.DEFAULT_TPAC_MODULES` names `Main/_Module/SubModule.xml` as the source of its modules, and the only test pinned today's six names, so a new dependency would never be scanned for art. A repeat of "A gate's realm list comes from the generators, never from a hand-kept list".
- **Why missed:** the plan measured the list on one install and pinned the result, so the test could not fail when the source changed.
- **Prevent:** when a constant's comment cites a file, test the constant against that file (here every `DependedModule`), and name the known exceptions in one set with the reason.
- **Source:** [RCA](../rca-validate-moduledata-mcp-parity-2026-11-19.md) F1.

### An MCP tool's docstring states only what its passes do: grep them for stderr first (#623, 2026-11-19)
The `validate_moduledata` MCP tool said every pass that could not run comes back as a `PARTIAL_RUN` warning, but two passes still announce their skips on stderr only, which an MCP client never reads.
- **Why missed:** the plan wrote the docstring before the code, and the executor copied it.
- **Prevent:** before a docstring or doc line says "every pass" or "any skip", grep each composed pass for `file=sys.stderr` and `print(`, and narrow the claim to what the code returns.
- **Source:** [RCA](../rca-validate-moduledata-mcp-parity-2026-11-19.md) F2.

### A new early exit in a hook carries every note the shared tail after it would have printed (#623, 2026-11-19)
The `RC -eq 2` branch added to `check-moduledata-validation.sh` for decision A exits before the `RC -ne 1` tail, which printed the career kit "could not judge" note. A validator exit 2 with a crashed kit tool named the kit on the base hook and only the validator on the new one. The rc=3 branch the new one was copied from has had the same gap since it landed.
- **Why missed:** the branch was copied from its sibling, and its test ran with the kit stub at exit 0, so the bypassed tail was never on the test's path.
- **Prevent:** before adding a branch that exits ahead of a shared tail, list every output the tail can produce and carry each one into the branch. Cross the new exit code with every state of the checks that ran before it (here the kit stub: clean, drift, crash).
- **Source:** [RCA](../rca-validate-moduledata-mcp-parity-decision-2026-11-19.md) F1.

### A fail-open note's own fallback still says UNCHECKED, never `{}` (#623, 2026-11-19)
The exit 2 note was built by a Python snippet that read stderr as strict UTF-8. One byte that was not UTF-8 raised, the snippet printed nothing, and the hook answered `{}`, the "checked, clean" answer the branch exists to replace.
- **Why missed:** the `{}` fallback was copied from the rc=3 branch as the generic fail-open shape, and nobody asked whether it undid this branch's purpose.
- **Prevent:** decode text from another process with `errors="replace"`, make the fallback of a branch whose job is to speak a fixed text note, and test it with bytes that are not UTF-8.
- **Source:** [RCA](../rca-validate-moduledata-mcp-parity-decision-2026-11-19.md) F2.
### A guard on a merged load tests the source that can be missing, not the merged result (#626, 2026-11-19)
Plan 060 made `UPGRADE_SKILL_REGRESSION` resolve a `skill_template` through `load_skill_sets`, which merges the install's vanilla SkillSet files with the repo's own. The gate and both skill writers refused an empty result, but the repo's two SkillSet files always load, so the refusal could not fire: with an install root that held no vanilla SkillSet, every vanilla template read as empty and a real drop on a templated edge passed clean. 16 `rebalance_troops.main` fixture tests passed only because they read the real repo's ModuleData beside their fake install.
- **Why missed:** the guard and its tests looked at the merged dict. The test that pinned "one ERROR when none is found" used a scratch ModuleData with no repo SkillSet file, the only case where the dict can be empty.
- **Prevent:** when a loader merges an always-present source (repo files, defaults, a built-in table) with one that can be missing (an install, a mod, a network read), put the guard on the missing source (`load_skill_sets(..., require_vanilla=True)`), and test it with the always-present source in place. Guard on what that source defines, not on whether its file exists: the installed Native ships an empty `native_skill_sets.xml`. A fixture that fakes the install also fakes or isolates the repo-side inputs its code reads.
- **Source:** [RCA](../rca-upgrade-skill-regression-templated-edges-2026-11-19.md) F1; related: "Installed is not effective" above.

### A trial step counts its field from the engine, never from the layer it judges (#1506, 2026-11-20)
The gate step of the stamina trial divided the tracked cells by the cells of the same store. A soldier who never got a cell lowered neither number, so the share read 1.00 with any part of the army outside the feature. The walk step had the same shape of gap: its control half was left to the rules, so it tired during the window it was the reference for.
- **Why missed:** the design said "tracked against the live soldiers", and the builder took both numbers from the one store the method already walked. The fake world returned a fixed 100 for the soldiers, so no test could see where the number came from. Three lenses read the method after the fix and did not name the earlier shape.
- **Prevent:** a step that judges a share takes its denominator from the engine (`Mission.AllAgents`), and a source pin in `CommandTrialWiringTests` names that read. A control group is held at the state it stands for (forced Fresh), and the pass rule compares the subject with the control, so a change that hits both does not pass.
- **Source:** #1506; `TheStaminaHost_CountsTheGatesSoldiersOnTheField_NotTheCellsItJudges`, `AFormationThatSlowsAsAWhole_FailsTheWalk_BecauseTheExhaustedAreNoSlowerThanTheControl`.

### A process-wide trial switch lasts until the done file, not until the last step (#1506, 2026-11-20)
The command trial turned stamina on with an in-memory switch and cleared it when the script reported its last step. The mission was still open: the stamina tick reads its settings every tick, and the end-of-mission summary read "Stamina: DISABLED in MCM" beside an open gate. A start the autostart itself refused never reached the clearing call at all.
- **Why missed:** "clear it at Finish" was a critic's answer to a leak into a later battle, and it was taken as the whole lifetime. Nobody listed what still reads the switch after the last step, or every path that ends a run. The first game run showed the summary line; a lens found the refused start.
- **Prevent:** set a trial switch when the run arms and clear it at the one place every run ends, the autostart's done-file write (`CommandTrialRun.Close`). Test the two ends: the switch is still on while the mission closes, and a refused start gives it back.
- **Source:** #1506; run `E:/Temp/command-trial-runs/20261120-152853` (the summary line), `Live_TheStaminaSwitch_StaysOnUntilTheDoneFile_SoTheBattlesEndReadsTheTrialsSettings`, `WaitForMenu_ARefusedStaminaList_GivesTheStaminaSwitchBackWithTheDoneFile`.

### Two builders that each add one of a counted thing merge cleanly to a count that is one short (#1528, #1529, 2026-11-22)

**Why missed:** The team practice fight and the wave fight were built in two worktrees from one commit. Each added one MCM setting and raised the same numbers by one (the `TaomSettings` count, the schema total, the count in two co-op docs). A three-way merge sees the same edit on both sides and keeps it with no conflict, so the joined tree said 539 where it held 540. The same join dropped a `[SettingPropertyGroup]` line: both sides had added a property under an identical attribute line, and the merge kept one copy of that line for two properties. Only the count tests and one attribute test showed either defect. The merge of trunk a few hours later met the same class again, because trunk had added three settings of its own.

**Prevent:** After joining two builder trees, or a branch with trunk, run the count and schema tests before anything else and expect them to fail: `SettingsFingerprintTests`, `ServerSettingsSchemaTests`, `CoopMissionRolePolicyTests`, `FeatureModulesTests`. When the line is a count, or sits between two additions, treat a hunk that both sides changed in the same way as a conflict to read, not as a merge that worked. In the builder briefs, name the counted files as shared and say that the lead sets the final numbers.

**Source:** the join of `feat/training-grounds-teams` and `feat/training-grounds-waves`, and the merge of trunk, in PR #1535.

### A fix list that says "every" must not rule one case out of scope (#1529, 2026-11-22)

**Why missed:** A review found that a refund in the wave fight told the player nothing. The lead's fix list said to show the notice on every path where a stake is refunded and, lower down, listed "a wave with no room for any fighter" as out of scope. The implementer followed both and left that refund silent. The second review found it, with two more paths the list had not named: a mission that ends while a wave is due, and a notice that came after a call that could throw.

**Prevent:** When a fix is "every X", write it as one function that every X goes through and name that function in the list, in place of a list of call sites. Read the out-of-scope list against each "every" before the list goes out. Ask the implementer's report for the paths it found and did not change.

**Source:** the second look at the #1529 fixes (lens 5 F1 and the Codex pass, prompt [codex-rereview-training-grounds-fixes-2026-11-22.prompt.md](../codex-rereview-training-grounds-fixes-2026-11-22.prompt.md)), fixed by `WaveFightDirector.AnnounceRefund`.

### A manual check ported to code matches at least what the person matched, on real input (#1543, 2026-11-22)

**Why missed:** `tools/pr_review_watch.py` ports the `/review-outside-pr` Phase 1 checks. Each port came out narrower than the check: no-patch files had to have `changes > 0` (GitHub reports a binary with 0), a rename was checked only on its new name, and the high-risk names matched only at the root and in one case. The tests were built from the same assumptions, so they passed.

**Prevent:** Before you code a check a person does by hand, fetch one real response for each input shape the code reads (binary, rename, removal, nested path, other case) and build the fixtures from those. Write down each place the code is narrower than the manual check, and keep it only with a reason. A drift test between the two compares how entries match, not only their names. When the check models a mechanism (how Python resolves an import), code the mechanism's full order, not the files that exist today. When it reads several views of one object that can change (a PR's file list, diff and files), read every view at one pinned version.

**Source:** [rca-pr-review-watcher-2026-11-22.md](../rca-pr-review-watcher-2026-11-22.md), the tier 2 review of #1543 (Tooling lens findings 1 to 3) and the Codex review after it (C1, C2).

### A check that reads a hand-typed plan refuses what it does not know (#1563, 2026-11-23)
`tools/repoint_anim_clip.py --check` became the `warg-gaits` gate. It read each row's optional fields with
`r.get`, so a row that said `travle` for `travel` planned no change, the record read `DONE` and the gate passed
with that value never compared. Two rows for one clip did worse in silence: each was built from the file as it
was, and the second write replaced the first. On a machine without the Armory or without `xxhash` the gate ended
in a traceback with exit 1, which `tools/data_gates.py` reads as a finding, where 2 is NOT RUN.
- **Why missed:** the plan had one author, who typed it right, and every test broke a value of a correct row.
  No test wrote a row a person could mistype, and the gate was never run on a machine without the install.
- **Prevent:** a tool whose `--check` reads a plan, a clip list or a config that a person types holds the names
  it accepts in one tuple, refuses a row with any other name or without a required one, refuses a doubled key,
  and does so before the first write, in the dry run too. Its tests include a misspelled field, a doubled row
  and a missing install. A gate's exit codes follow `tools/data_gates.py`: 1 a finding, 2 not run.
- **Source:** issue #1563; [RCA](../rca-warg-gaits-2026-11-23.md) F1 to F3;
  `tools/tests/test_repoint_anim_clip.py` (`PlanRowTests`).

### A guard that looks for a package matches the whole file name, and a rollback removes its own bytes

- **Why missed:** two scripts wrote item rows into the live Armory and refused while "the Kit-cooked package" was missing. The guard took the first `.tpac` whose file name contained the wanted name, so a material passed on a texture package and one mesh passed on another mesh's package; the first run was right only because every real package existed. Each script's `--rollback` copied back a whole-file backup, and three scripts plus one inline edit had each saved the same file at a different time, so the oldest rollback would have dropped the later edits.
- **Prevent:** a package guard names one file per kind and says what that kind needs (`<mesh>_geo.tpac` with a RuntimeDataCache entry, `<material>_mtl.tpac` without one: no material package in the Armory has an entry), and its tests feed it the near miss (a longer name, another kind). A writer of a shared, unversioned file undoes itself by removing exactly the bytes it wrote and refuses when they differ; it never restores a snapshot. One file per live edit, in the repo, with `--check`: `tools/apply_dwarf_chariot_armory.py` (`CookedPackageGuardTests`, `DriftAndRemoveTests`).
- **Source:** [RCA](../rca-dwarf-chariot-2026-11-24.md) F1, F2, F6.

### A writer's fixture holds what the real document holds, and its restore is tested on a copy of the real file

- **Why missed:** `tools/apply_dwarf_chariot_armory.py` found the end of its anchor item by the next `<Item`, which also matches `<ItemComponent>`. Every real item has one; the test fixture's anchor item did not. So 21 tests passed and `--apply` could never write on the real file. The test against the live install ran `--check` only, with the rows already in, and never reached the insertion.
- **Prevent:** build a writer's fixture from a real row of the file it writes (copy one whole item, child elements included), not from the shortest XML that parses. Where the install is present, test the full round trip on a copy of the real files in a temp tree (`--remove`, then `--apply`, bytes equal to the live file): a check that only reads the present state proves nothing about the write. Judge presence from the parsed document and ownership from the bytes: a substring test fails both on a longer tag name and on other quotes.
- **Source:** [RCA](../rca-dwarf-chariot-2026-11-24.md) F11, F12; `test_remove_then_apply_on_a_copy_of_the_live_files_gives_the_live_bytes_back`.
### A new member of an exempt class needs its entry in each gate that lists the class by name (#1565, 2026-11-24)
The dire wolf's walk got an in-place twin, a clip with no `quad_movement` on a pace's "none" row, as its trot,
canter and gallop twins are. `tools/verify_mount_assets.py` exempts such twins by exact (action, clip) pair, the
new pair was not in its list, and the tool printed "do NOT battle-test" for a row in vanilla's own shape. No data
gate ran that tool for the wolf, so three reviewers found it and the author's own gates did not. The gait gates'
globs also left out `creature_fit.py` and `_gamedir.py`, which the check imports: the same fault as F11 of the
#1563 RCA (the globs listed what the tool writes, not what its check runs).
- **Why missed:** the author searched for consumers of the records, not for lists that name the records' kind.
  The glob fault was fixed for one gate on 2026-11-23 and the rule was not applied to the next gate.
- **Prevent:** when a change adds a record of a kind some check exempts or enumerates, grep the tools for a
  sibling's name (`grep -rn dire_wolf_trot_stand tools`) and add the new member beside each hit. A check that a
  feature doc names as its gate is a row of `tools/data_gates.py`, with the imports of its command in its globs
  (`python -X importtime` or a read of its import lines).
- **Source:** issue #1565; the Data flow, XML and Engine lenses and the Codex pre-review
  (`docs/reviews/raw/codex-prereview-warg-walk-trot-2026-11-24.md`, P2 2 and P3 6);
  `tools/tests/test_data_gates.py`, `tools/tests/test_verify_mount_assets.py`.

### A tool that rewrites a shared live file reads it again before it writes (#1565, 2026-11-24)
`tools/bind_warg_clips.py` built its write and its backup from the bytes it read at its start. Another session
edits the same live `action_sets.xml`; an edit between that read and the write would have been lost, from the
backup too. A missing snapshot also read as a pass of the one file that was found.
- **Why missed:** the tool was modelled on the older bind tools, which have the same window, and its tests ran
  one process on files nobody else touched.
- **Prevent:** a writer of a live Armory or `TAOM_Map` file compares the file with the bytes it planned from,
  immediately before the first write, and refuses a difference; its backup is opened in mode `x`; a file of the
  repo that the check needs is a refusal when missing, never a skip. One test changes the file from inside the
  run.
- **Source:** issue #1565; Codex pre-review P2 1 and 3; `tools/tests/test_bind_warg_clips.py`
  (`test_a_file_another_session_changed_after_the_read_is_not_overwritten`).

### A check that reports a text absent from a package reads the compressed payloads too

- **Why missed:** `--forbid` of `tools/tpac_slim_package.py` searched the bytes of the output file. LZ4 writes a repeated run as a back reference, so a text can be in a segment's payload and in no byte run of the file, and all 182 segments of the war chariot's rig package are compressed: 316 strings of that package (bone names among them) are readable only after unpacking. The option existed to prove that the source's names were gone from a package we ship, and it printed "absent" for data it had not read. Its test put the text in a Texture's metadata, which is never compressed.
- **Prevent:** a check that says "absent" reads every place the text can be: the file's bytes and each unpacked segment (`forbidden_hits`), and its message names both. "Is this segment packed" is not read from its two sizes: the Kit packs a segment as LZ4 even when that saves nothing (139 such segments were in the Armory's creature folder on 2026-11-24; the storage format is the last byte of the segment's entry), so the first fix, which unpacked only where the sizes differ, still skipped data. The search now tries every segment and refuses one that is marked packed and does not unpack. The fixtures hold a compressed segment in which a back reference splits the text, and one whose packed and unpacked sizes are equal, and each first asserts that the text is not in the file's bytes (`test_forbid_reads_the_payload_of_a_compressed_segment`, `test_forbid_reads_a_packed_segment_whose_two_sizes_are_equal`). The live rig package was read again with the final search on 2026-11-24 (a dry run of the tool with six `--forbid` texts): no name of the pack, its author or its carts is in it. Its cache entry was searched as bytes only, with the same result. The same question for any search of a cooked package: is the thing I look for in the item table, or in a payload?
- **Source:** [rca-chariot-rig-2026-11-24.md](../rca-chariot-rig-2026-11-24.md) F1.
### A cook check by file dates fails on a copied install: hold the entry to its record's checksum (#1565, 2026-11-24)
`tools/check_gait_stride.py` called a cache entry stale when it was older than its record or its master. On the
warg that named all seven clips with travel that no tool had rewritten, and 30 of the 41 clips of `as_warg` have an
entry older than their master's file. The files were not newer in content: 32 masters are dated 2026-08-31
09:01 and every untouched record 2026-08-28 20:33, the dates of copies, and the five masters the Kit cooked
again in November gave the August payload byte for byte. A Kit start does not clear such a finding, because
the Kit sees nothing to cook.
- **Why missed:** the rule was written for masters that tools here write (the elephant's, the spider's), where
  the date is the only signal of changed keys. Nobody had run it on files that only a copy had touched.
- **Prevent:** where no tool writes a creature's masters, hold an entry to the checksum of its record, which
  the Kit writes into the entry (`check_gait_stride.stamp_state`, the creature's `cooked: "stamp"`). State
  beside the rule what it gives up: it does not see a master rewritten under one GUID, nor a record edited
  without a new checksum (the gate cannot recompute a checksum the Kit wrote). Before a
  date finding sends anyone to the Kit, compare the suspect entry's payload with a later entry of the same keys.
  A first run of a gate on data it never read is a measurement: sort each finding into a defect, a rule that
  does not fit the data, or a known failure with its issue, before the gate ships.
- **Source:** issue #1565 item 2, follow-up #1591; `tools/tests/test_gait_stride_creatures.py`
  (`StampStateTests`, `CookedRuleTests`, `KnownFailureTests`).

### A list of known failures names the one failure it excuses, with its numbers (#1565, 2026-11-24)
The warg's two side-step records fail the stride gate, and the gate shipped a `known` list for them: measured,
printed, not counted. The first version excused every finding on a listed clip. A listed clip could gain a
paw that never plants, lose its travel, or get a master with half the stride, and the gate still exited 0. A
listed gait that no set bound any more was only a note.
- **Why missed:** the author tested that a listed clip which starts to PASS fails the gate, and took that for
  the whole duty of the list. No test made a listed clip fail in a second way. The same fault is in the rule
  the author had open (`.claude/rules/data-scripts.md`: break each value a gate owns), which named the exempt
  pair that moves and not the exempt item that gets worse.
- **Prevent:** an entry of a known-failure or exemption list states the failure as data (here: metres claimed
  and metres covered), and the gate compares both on every run. Everything else about the item is judged as
  for any other item. Three tests per list: the item fails in a second way; its listed numbers change; the
  item is gone or unbound.
- **Source:** issue #1565 item 2; Codex pre-review P1 and P2 3, the Data flow lens trace 2;
  [RCA](../rca-warg-stride-gate-2026-11-24.md) F1 and F3; `tools/tests/test_gait_stride_creatures.py`
  (`KnownFailureTests`).

### Kit pieces that must join get one shared end section and a test of the joint (#1600, 2026-11-24)
The first Rivendell wall and gatehouse were built by two scripts, each from its own concept picture. Set side
by side they left an open slit: the gatehouse ended in a round drum and the wall in a flat face. Mike: "this
isnt seamless". The seam test written afterwards measures that old pair at 110.34 m2 of mismatch between the
two end sections.
- **Why missed:** every check looked at one piece (bounds, triangle count, pictures of that piece). No check
  set two pieces together, and no file owned the shape of the joint.
- **Prevent:** the end section of a kit is defined once, in a module that every builder imports
  (`tools/oneoff/rivendell_joint_profile.py`), with half a pier on each joint so that the pier hides the seam. A
  piece whose shape cannot end in that section gets a stub of real wall at each side, made by the wall's own
  functions. `tools/oneoff/blender_check_joint_profile.py` compares the end sections of two pieces and must
  report 0 for each pair, in both orders, before a piece is shown.
- **Source:** issue #1600; `WORK\build\v02\joint_check_trials\gatehouse_vs_wall` (FAIL, 110.34 m2),
  `WORK\build\v02\wall_solid\joint_wall_wall` and `wall_broken\joint_solid_dest` (PASS, 0.0 m2), with `WORK` as
  in [rivendell-siege-set.md](../../kitbash/rivendell-siege-set.md).

### A tiling texture is judged on the piece at its real tile size, beside the control (#1600, 2026-11-24)
Four stone sources failed before one worked: number noise ("Texturing is very very bad"), connector pictures
made to tile (one stain on every tile), public-domain scans, and Painter's stock shelf. Each set had passed its
checks: the wrap seam, the mean colour, the channel statistics of the control. On the wall the first good
stone still read as brick, because one 1024 px tile covered 1.33 m and the courses were 0.33 m high.
- **Why missed:** the checks measured what a script can count on a flat tile. Nobody put the tile on a 20 m
  wall with a figure beside it before the UVs were built, and the tile size was fixed from the control's pixel
  density alone.
- **Prevent:** before a set is used, show it on the real piece at the real density, with a 1.8 m figure, and as
  a flat sheet beside the control at the same pixels per metre
  (`tools/oneoff/blender_view_textured.py`, `preview_painter_stone_sets.py`). Choose the tile size from that
  picture; keep the density as one constant, so that a change is a rebuild and not a rewrite. A number check
  of a texture proves its form, never its look.
- **Source:** issue #1600; [tiling-texture-sets.md](../../kitbash/tiling-texture-sets.md) (the source table and
  the tile size table); `WORK\build\v02\wall_solid\compare`.

### Read the repo record and the shader before you take a texture convention from control statistics (#1600, 2026-11-24)
The first specular maps of the Rivendell sets were fitted to the channel statistics of the Gondor control: red
0, green and blue with the control's mean and spread, both driven by roughness. The fit passed its own check
by construction. The repo already recorded the meaning (R metallic, G gloss, B occlusion,
`docs/reference/ue-to-bannerlord-asset-pipeline.md`), and the game's shader sources say the same. So blue
held roughness numbers where the engine reads occlusion. The normal map's green sense was left "for a Kit
test", although 25 control normal maps on disk answer it: green down.
- **Why missed:** the brief said "convention inferred from the control". Nobody searched the docs for `_s`, and
  nobody knew that the shader sources lie in `<game>\Shaders\Sources` as plain text. A statistic that the
  tool itself sets is read back from the layer that set it.
- **Prevent:** for a texture or material question, search `docs/` for the suffix first, then read what the
  shader does with each channel (`standart.rsh`, `pbr_metallic.rs`), then measure the control files for the
  sign or the range. Write the convention with its shader line in the doc of the work
  ([tiling-texture-sets.md](../../kitbash/tiling-texture-sets.md), "What the engine reads").
- **Source:** issue #1600; `WORK\painter_lab\research\engine` (`spec_channel_stats.json`,
  `normal_sense_controls.json`, `normal_sense_vanilla.json`); `tools/oneoff/convert_painter_stone_sets.py`
  (the defect, corrected the same night: the converter writes R 0, G gloss, B occlusion).

### A brief names the tools that exist in its area (#1600, 2026-11-24)
Two workers wrote Painter scripts into a work folder (`lib.py`, `yexp.py`) while `tools/painter/` held
`painter_run.py` and three proven Painter scripts, and `docs/reference/substance-painter-mcp-setup.md` held a
table of Painter traps. The workers met two of those traps again.
- **Why missed:** the main session wrote the briefs from memory of the task and did not list the tool folder
  or search the docs for the program's name before it delegated. A worker reads what its brief names.
- **Prevent:** before a brief in a tool area that the session has not used yet: `grep -rli <program> docs
  tools`, read `tools/README.md` for the area, and name the files and the trap table in the brief.
- **Source:** issue #1600; `WORK\textures\v02_painter\scripts`; the catalogue worker's scripts of the same
  night, written into `tools/painter/painter_tile_*.py` after the brief named the folder.

### A Painter layer source set before its channel is active is lost (#1600, 2026-11-25)
A script-built joint layer showed pale, shiny joints in the first export, where the colour was set dark
and the roughness high. The layer had its defaults (base colour grey 0.8, roughness 0.3).
- **Why missed:** the script called `set_source(channel, value)` and then set `active_channels`. The sources
  on channels that were not yet active were dropped without an error, and the call order looked harmless.
- **Prevent:** set `active_channels` first, then the sources; after any new layer type, export once and read
  the pixel values at the feature, not only the picture.
- **Source:** `tools/painter/painter_tile_build.py`; the trap row is in
  [tiling-texture-sets.md](../../kitbash/tiling-texture-sets.md), "Painter traps of this work" (the same row is in
  `docs/reference/substance-painter-mcp-setup.md` on the branch `feat/rhun-chariot-variants` only).

### AI judges are not the owner's eye: show him both readings of a look brief in round one (#1600, 2026-11-25)
Five rounds of a night loop refined a smooth ashlar with drawn joints. Three AI judges scored every round,
and their findings wrote the next brief. In the morning the maintainer looked at the result for a minute and
said: "Remove the TILE look from this and make it smooth stone." A set with no joints existed since round 3 as
a baseline; the judges had scored it 3 to 4 of 10 ("plaster, no masonry"), so it stayed in a score table. He
also called the first roof slate "perfect"; the judges had called it "square pavers".
- **Why missed:** his words were "a smooth stone look". I read them as smooth dressed blocks and never tested
  that reading with him. The judges' prompts carried my reading as the target, so every round optimised it.
- **Prevent:** when a look brief has two readings, build both in the first round and put them side by side on
  the review page before a second round. Give a judge his words verbatim and no reading of mine as the goal.
  A baseline that removes a feature goes on the page as an option, not only into a score table.
- **Source:** issue #1600; [tiling-texture-sets.md](../../kitbash/tiling-texture-sets.md), "The owner's
  direction"; `WORK\textures\v07\set_dressed` (the unshown baseline) and `WORK\textures\v10\set_smooth`.

### A fan-out of Blender workers over every piece starves the machine and finishes nothing (#1600, 2026-11-25)

- **What happened:** with six workflows at once (wall lengths, railing, tower check, gatehouse check, turret
  concepts, collar study) about twenty headless Blender processes of one session held 16 GB beside another
  session's renders; free memory fell to 14.3 GB of 61.6 GB. The owner saw "like 36 blenders" and had five pieces
  to judge, none finished. His words: "work on one blender item at a time to save memory" and "Lets work on one
  piece (wall, broken wall, gatehouse, etc) and when that is perfect move onto the next".
- **Why missed:** each job was independent in its files (a private code copy each), so I treated them as free to
  run together. Nothing counted Blender processes, and the owner's attention was not in the plan at all. Each new
  point of his became one more parallel job in place of one more item for the piece in work.
- **Prevent:** asset work goes one piece at a time, to the owner's approval, the checks, the detail levels and the
  bodies, before the next piece starts. Points on other pieces go on a list. Every worker starts Blender through
  one lock (for this job `WORK\_tools\blender_one.py`, a named mutex: a second call waits), and renders
  its cameras in one Blender job. Before stopping processes, list them with their command lines and stop by
  process id only those that name the job's folders: half of the processes belonged to the other session.
- **Source:** issue #1600; [rivendell-siege-set.md](../../kitbash/rivendell-siege-set.md), "Mike's change of
  method"; the lock tool was tested with two calls at once (the second started 3.1 s after the first had ended).

### A lock for a heavy tool: slots with a memory floor, and a mark on each process (2026-11-25, kingdom kits)

- **What happened:** the job's rule was one headless Blender at a time, held by one named lock. Mike then allowed one or two
  more jobs, "Just be aware of memory usage". The first tool found its own Blender process by the script's name, which
  cannot tell two jobs with the same script apart.
- **What works:** three named locks as slots (a lock is freed when its holder dies, a counter is not); the first slot is
  always open, and a later slot opens only while free memory is over a floor; each call puts a unique number on the
  command line of its process (`--python-expr <number>`) and watches that process only. A live trial with three jobs of
  the same script proved it.
- **Rule:** when a worker limit changes, change the tool that holds it, not the briefs; and never find a process by a name
  that another job can share.

### A fix pass that follows checkers needs the lead's decisions before it starts (2026-11-25, kingdom kits)

- **What happened:** the wall's workflow ran a builder, three independent checkers and a fix pass in one script. The
  checkers found that the braid of the wall's band stepped 17 mm at each inner pier corner. The fix agent started at once
  and chose the first repair that made its test pass: a whole pattern period on each pier side, which is 30 percent
  denser than the pattern beside it. The owner had approved the build before the checks ran. I stopped the agent after
  8 minutes; it had already patched the working copy.
- **What works:** end the script at the checkers when the owner has approved the build, or when a finding has more than
  one repair. The lead reads the findings and decides each one (the repair and its method, no change, or the owner's
  decision), then gives the fix pass those decisions as a numbered list, with what must not change. A stopped agent's
  patch scripts name what it applied, so the next agent keeps the good parts.
- **Rule:** a finding with two possible repairs is a decision, not a task. The fix prompt names the method, or the
  script stops before the fix.

### A usage limit can stop new agent calls in the middle of a workflow (2026-11-25, kingdom kits)

- **What happened:** at about 20:05 every new worker agent failed with a weekly limit message. Agents that already ran
  ended their work; the calls after them (a builder, three checkers, a critic) returned nothing. The workflow reported
  the stage as complete with failures. Half an hour later calls worked again.
- **What works:** give each stage a result file on disk as its last action, and a rule for a worker that finds a
  started stage: read what is there, continue, never copy over the safety copy. Stop the script when a stage returns
  nothing (do not run checkers on a build that did not happen). Resume the run by its id: finished calls come from the
  journal. Before a relaunch, probe each model tier with a one-word agent.
- **Rule:** a long script is a chain of stages that each leave their result on disk; a stage that returns nothing ends
  the script.

### A memory floor before a job starts does not limit what the job takes later (2026-11-25, kingdom kits)

- **What happened:** a checker agent started three Blender measure jobs through the job's lock tool. The tool let a
  job start only with 12 GB free, and each job was small at the start. Five minutes later the three held 71 GB on a
  62 GB machine (one alone 46 GB) and free memory was 5 GB. Another session saw it first.
- **What works:** the tool that starts a job also watches it: read the job's private memory on every poll, stop the
  job above a ceiling, and stop a big job when the machine runs out. The stop message says what to change and that
  the job must not start again unchanged. Tell every worker in its brief: no full distance matrix between two point
  sets, a KD tree or chunks, and few heavy jobs at one time.
- **Rule:** a limit that is checked only at the start is no limit. Put the watch where the job is started.

### Workers of one session share one scratch folder: name a folder for each (2026-11-26, kingdom kits)

- **What happened:** five workers of one workflow wrote their throwaway scripts into the session's scratch folder
  under plain names. One worker's `mutate.py` replaced another worker's file of the same name, and two workers then
  ran the other's mutation script by mistake. As read, that script patched modules in memory only, so no file was
  harmed.
- **What works:** every brief names a folder of its own for scratch files and says that the session's scratch folder
  is shared. A script that changes files gets a name with the worker's part in it.
- **Rule:** a brief names the worker's own scratch folder; nothing of a worker goes into the shared one.

### A test that names a live path as its target writes there when the guard is broken (2026-11-26, kingdom kits)

- **What happened:** a test proved a guard ("an output folder inside a game module is refused") by passing the real
  module folder as the output folder. An independent checker ran the tests on copies with planted faults; on the copy
  with that guard removed, the test wrote three files into the live, unversioned map module while the Modding Kit was
  open. The checker removed them after three minutes; a read of the module and of the editor log found no trace.
- **What works:** the module case of a test is a fake tree in a temporary folder with the same folder names. A
  mutation run works on copies whose every path argument lies in a temporary folder, and it ends with a proof that
  the live folder is untouched (a file count and a search for the output names).
- **Rule:** no test and no mutation run names a live path as an output, a working folder or a target. A brief for a
  checker that plants faults says so in its first lines.

### A check tool that was tested only on fake results gave two false failures on the first real import (2026-11-26, kingdom kits)

- **What happened:** the after-import check passed 290 tests on a fake Kit result that I had written from one live
  sample (a mesh with several materials). On the first real import it reported three railing meshes without their
  level 0 and failed one texture for its flag. Both were faults of the tool: the Kit names the record of a level
  with one material by the bare name, and it marks a map with an alpha channel `has_alpha` (48 of 48 such maps in the
  module). The fake result had my assumption built in, so the tests agreed with the tool.
- **What works:** before a reader is trusted, one live sample of EACH form goes into its tests: one material and
  several, with and without alpha, a plain and a dot named mesh. Until then the tool's verdict on a new form is
  reported as UNVERIFIED, and a FAIL is read in the package before the owner is told.
- **Rule:** a FAIL of a check tool on its first real run is a hypothesis about the tool too: read the bytes.

### A family of pieces derived from one rule set comes out rigid: concept variants first (2026-11-26, kingdom kits)

- **What happened:** the approved castle wall gave a rule set (its members, one arch form, exact mirror pairs). I
  derived fifty buildings and structures from it without a concept picture of their own, and my checkers judged each
  piece by its likeness to the wall. Every pinned number held. The maintainer saw the pieces in the Modding Kit and
  said: "very precise. 0 or 1. Black or white ... limiting your creativity", and showed three reference pictures
  with open structure, mixed roof forms, curves and groups that are not symmetric.
- **What works:** a building starts from references and several concept variants that the owner chooses from. The
  brief says what is exact (joints, the grid, clean meshes, single members, texel density) and what is free (the
  massing, the silhouette, the mix of members, the accent). A checker judges against the owner's references, and one
  pilot goes to his approval before a family is built.
- **Rule:** likeness to an approved piece is a gate for joints and materials, never the design brief of a new piece.

### Five stages of checkers judged a piece against rules, never against the owner's chosen concept (2026-11-26, kingdom kits)

- **What happened:** the maintainer chose a concept picture for the breach of the Rivendell wall on 2026-11-24. Five
  stages of builders and checkers followed, each fed with the findings of the stage before. The fracture look passed
  133 gate rows. When I set the stage 5 sheets beside the concept, three things of the picture were absent: stepped
  block ends on the stone courses, a dark core that stands back behind them, and a mound of big blocks and carved
  fragments. One eye finding that had repeated over two stages ("the field elevation is a V") contradicted the
  picture, which shows a V. No brief of a checker had named the concept file.
- **What works:** the chosen concept is an input file of every eye checker and of the builder's own look at its
  pictures, and likeness to it is the first question. A finding that repeats over two stages stops the patching: the
  lead reviews the whole result beside its inputs before the next round.
- **Rule:** a checker's brief names the owner's chosen concept file, or it says that none exists.

### A geometric check that samples on the model's own round coordinates reads float noise as a hole (2026-11-26, kingdom kits)

- **What happened:** the seam tool reported an opening of 0.0036 m2 at one end of the approved 20 m wall, in one of
  the two orders of the same check, and a builder reported it as a fault of the wall. The wall is closed: no open
  edge at the end plane, and no ray from inside the section misses the end faces. The tool's 20 mm grid put cell
  centres on y -2.05, the plane of a face. The float32 noise of the import and of a half turn (about 1e-8 m) put
  nine centres inside the section, and the tool's one offset ray pointed into the air.
- **What works:** the sample points of a geometric check lie off every round coordinate that the model uses (a phase
  of 0.4 of a cell), a fallback ray is tried on both sides, and a planted hole must fail in both orders. A verdict
  that changes with the order of its two inputs is a fault of the tool until the model is read directly.
- **Rule:** before an approved piece is called faulty by one tool, read the model itself (open edges, a dense ray
  test) and run the check in both orders.

### Builders who work one piece each repeat the vocabulary's strongest move: a set needs its own critic (2026-11-26, kingdom kits)

- **What happened:** eight builders each drew three massing variants of one building from the same design
  language, each in its own folder, each with a checker's lessons in its brief. Every sheet looked bold alone. Two
  critics who laid all 27 variants side by side found one focal move on most of them (a wood frame over a dark
  field with a gallery band), one turret form in 8 of 27, one post form, and plain backs everywhere. They also
  found forms that the language itself had brought in and that the maintainer's pictures do not show (a kicked
  bell hip with horn curls). Several builder numbers did not repeat, because each builder chose its own region.
- **What works:** a family of pieces gets a critic of the SET before the owner chooses, with one picture of every
  variant side by side. The language names which building owns which move. A measure that a brief asks for names
  its region and its script, so that a second worker can repeat it.
- **Rule:** parallel builders need one owner of the set; a move that two pieces share is a decision, not a habit.
### A build that passes every gate still needs a review of what a viewer sees (2026-11-25)
Horse armour 1 v29 of the Rhûn chariot work passed its builder's gates, as every armour version the maintainer
rejected that day had. A read-only review (four reviewers with one scope each, one checker per scope) read 381
views, confirmed 60 findings, refuted 3, and its checkers added 20: 80 faults a viewer can see, 26 of the 60 at
normal distance. Among them: a crest holder with daylight under it, loose tabs inside the eye rings, rings with
no strap through them, and at LOD1 to LOD3 with face culling on, lames through each other and eye openings gone.
- **Why missed:** each gate measures one number (islands within 4 mm, vertices under the skin, a face class,
  face pairs in the poses), and the session's own reads before a showing covered only the parts he had marked.
- **Prevent:** the review runs on each armour version before the maintainer sees it, one reviewer at a time;
  its findings are sorted into required fixes and an approved look reported to him
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "An independent review before the
  maintainer sees a build"). Added 2026-11-26: since the weekly usage limit stopped every agent at about 20:30
  on 2026-11-25, no reviewer agent has run: armour 5 `v18aq`, `v18av` and `v18ay`, in sets v23, v25, v26 and v27,
  were shown to him without this review (the work log, 20:34 on 2026-11-25 and 08:40 on 2026-11-26).
- **Source:** the chariot work folder under `E:\LOTRAOMAssets\_auto_workspace`: `NIGHT_LOG.md` (11:42, 12:15)
  and `out\review\armour_1_v29\review_result.json`.

### A clearance gate met by leaving plates out passes on a build with holes (2026-11-25)
Horse armour 5 had to keep a gap to the cart pole and 0.020 m off the sweep of the cart's forks in a neck turn.
v14 left plates out at the hips for the pole, and v15 left more out at the shoulder fronts for the forks and
cut backing cells, so the horse showed through. Every gate passed, the session accepted v15 with the holes
listed as "open points", and the maintainer rejected it on sight: "Fill these gaps and make the scalemail
straightish so it doesnt deform". v16 filled the zones in straight rows (410 plates, none left out) with a pole
gap of 0.055 m.
- **Why missed:** the gates measured the clearances, no gate measured the bare patches, and the session listed
  a visible hole as an open point instead of a fault.
- **Prevent:** a clearance is met with tight, thin plates, never a hole; a conflict between clearance and
  coverage goes to the maintainer with its numbers before a build is called accepted
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "A plate field has no gaps" and "A
  clearance gate must not be met with a hole").
- **Source:** `NIGHT_LOG.md` (07:58, 09:46) and `out\armours\HANDOVER_agent2.md` (v15, v16) in the chariot
  work folder.

### A saved pose in an exported armature bends the mesh in viewers; gates that reset it see nothing (2026-11-25)
The source armature of the horse armours carries a saved pose on `horseneck1`, `horseneck2` and `horserleg2`.
The builds exported it, so the maintainer's viewer showed skin through the neck lames while the skin gate,
which resets the pose first, reported 0. On armour 1 v27, 955 of 10,500 neck-lame samples lay inside the skin
(worst 8.61 mm) with the saved pose and 0 with it cleared; on armour 5 the neck guard was bent by up to 24.8 mm.
- **Why missed:** the gates measured the rest state they had set up, never the file as exported.
- **Prevent:** both armour builds reset every pose bone before the export and report it (`source_pose_reset`,
  `pose_reset_bones`); the skin-view gate `rharm_skinview.py` counts a case with the saved pose beside five
  poses (v27 4,252 skin samples, v28 0) ([blender-asset-gates.md](../../features/blender-asset-gates.md), "A
  viewer shows the exported pose").
- **Source:** `NIGHT_LOG.md` (09:46, 09:48, 10:36); `out\armours\HANDOVER_agent1.md` (state after the power
  cut) and `HANDOVER_agent2.md` (v16, item 2) in the chariot work folder.

### Faces that 89 cameras do not see are not hidden: 84 percent failed a strict test (2026-11-25)
Cart F's build had a hidden-face cull. Removing the javelin case showed two of its faults: each side slab had
lost a large outer triangle, so a slit showed its inner face at a slant, and a boss had lost its cap (82 faces
restored). Those slab faces count as hidden by the rule of 89 cameras that the cart agent then used to list
cuts. Of its 7,242 candidate triangles, 1,173 passed a strict test. A first strict try with 2,000 directions
still cut two faces seen through thin slits (121 changed pixels); 20,000 directions and 16 samples per face gave
back 46 faces, and 1,127 faces were cut at LOD0 with 0 of 3,240,000 pixels changed in grey renders at LOD0 to
LOD2.
- **Why missed:** a sparse camera set was taken as proof that no sight line exists; slits and slanting views
  fall between the cameras.
- **Prevent:** a face is cut as hidden only when a dense test finds no sight line from either side
  (`rhun2_strict_hidden.py`) and a view diff shows 0 changed pixels and 0 new back-face hits; any other cut,
  such as lighter meshes for rivets, needs the maintainer's word, because it can change the look
  ([chariot.md](../../features/chariot.md), "Rhûn cart variants and new horse armours").
- **Source:** `NIGHT_LOG.md` (11:08, 12:15) and `out\rhun2\HANDOVER_carts.md` ("F-HIDDEN") in the chariot work
  folder.

### Substance Painter textures the first UV layer of a mesh (2026-11-24)
The cart meshes sent to Painter had the UV layers `dco` and `UVMap`, in that order, and Painter textured the
first. In the cart A wood set 1,446,901 of 2,744,305 slot texels (52.72 percent) were export padding, 52.65
percent of the texels a player sees; in the wheel gold set 621,594 of 716,285 wheel texels (86.78 percent).
Cart D had taken the padded wood set, and its wood acceptance was withdrawn.
- **Why missed:** the first sets were judged from their compare sheets, and no count of real Painter texels per
  mask class ran until the pilot's first cart B try, where about 40 percent were Painter texture.
- **Prevent:** send Painter a mesh with `UVMap` as its only UV layer and prove that each mask class covers 100
  percent of its texels; the first-pass sets are never installed ([chariot.md](../../features/chariot.md),
  "Rhûn cart variants and new horse armours", the "Textures" list).
- **Source:** `NIGHT_LOG.md` (23:04, 23:14) and `out\painter_pilot\truth\truth.json` in the chariot work folder.

### A stopped agent leaves its Blender jobs running, and a wide fan-out of Blender agents fills the memory (2026-11-25)
At 13:07 two armour builders and a cart review run five wide each had headless Blender jobs, beside another
session's work: 49 Blender processes held 37.8 GB of 61.6 GB, with 4.2 GB free. The maintainer: "We have like
36 blenders open, can we close some?". TaskStop ended the review, and its 18 Blender processes ran on until the
session stopped them by process id; free memory rose to 26.3 GB, and the other session's 22 were not touched.
- **Why missed:** the session counted agents (seven in flight at 11:42, above its usual four), not Blender
  processes or free memory, and TaskStop ends an agent, not the processes it started.
- **Prevent:** one set in work until the maintainer approves it, one Blender job at a time, a review with one
  reviewer at a time; count Blender processes and free memory before Blender work; after a TaskStop, stop by
  process id only the leftover Blender jobs whose command line names the session's own folder
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "One asset at a time, one Blender job at a
  time").
- **Source:** `NIGHT_LOG.md` (11:42, 12:16, 13:10) in the chariot work folder.

### A clock time in a log is read from the clock, never written ahead of it (2026-11-24)
The night log of the Rhûn chariot work says "Times are the desktop clock.", yet several of its entries carried
times ahead of the clock. Each was corrected later from a clock read, and the morning report lists the fault
among the session's own.
- **Why missed:** no step made a clock read come before the time an entry states; the cause of each wrong time
  is not recorded.
- **Prevent:** a clock time is a fact like a count ([AGENTS.md](../../../AGENTS.md), "Evidence, never
  invention"; [evidence-over-claims.md](../../../.claude/rules/evidence-over-claims.md)): read the clock in the
  step that writes the time, and write "about" with the read time when the event itself was not timed, as the
  later entries do ("clock read 23:40 to 23:43").
- **Source:** `NIGHT_LOG.md` ("MORNING REPORT", "The session's own faults this night"; 23:43) in the chariot
  work folder.

### Prepared scripts for a run of hours held four blockers that a read-only review found (2026-11-25)
Cart F's repairs were prepared as script edits with no Blender job, for one runner of ten steps through the
build, the bake, the Painter wood and the renders. A read-only review of the scripts (8 agents, four scopes,
one checker each) confirmed 29 findings: 4 blockers, 9 majors, 16 minors. Three blockers would have stopped the
run with nothing to show: a step took its files from a version folder that has none of them, a density file was
read from a folder that lacks it, and a mask proof demanded a share of exactly 1.0 where the pilot's four
Painter runs miss 2 to 12 texels each. The fourth, yoke weights with no part filter, moved the inner fork prongs
to the pole, so a neck would have come 125 mm toward its prong in the gallop against a clearance of 33 mm.
- **Why missed:** no step of the runner had run, so a wrong folder, a missing file or a bound that real output
  never meets could show only when the run reached that step.
- **Prevent:** before a long run, a read-only review with one checker per scope reads the prepared scripts
  against the folders and outputs they will meet; a second read-only run re-checks the fixes and traces every
  step (on cart F: 23 of 24 rows fixed, new defects found), and the runner stops at the first failed step
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "Review prepared scripts before a long
  run").
- **Source:** `NIGHT_LOG.md` (14:43, 14:52, 16:48), `out\rhun2\_work\f_review_check\CONFIRMED.md` and
  `out\rhun2\_work\yoke_design\RESULT.md` in the chariot work folder.

### A weight transfer gave the yoke's centre to the necks, and a claim about the asset in the game went out unmeasured (2026-11-25)
Cart F's yoke split at its centre in the game's clips. The cause is F's own: the nearest-neighbour weight
transfer gave its bar and seat neck weights (own neck 0.785 at |x| < 0.08), so v14's centre split by 49, 94 and
184 mm in the walk, trot and gallop. The session told the maintainer that cart A in the game had the same split,
since it has the same rig. A measure on cart A's own mesh disproved it: its yoke centre is on the pole bone
(0.98 to 1.00), so it does not split there. The log entry of 14:52 calls the claim unsupported and says the
session corrects it to him.
- **Why missed:** the claim was reasoned from the shared rig, not read from cart A's weights, and no one had
  read the transferred weights by zone.
- **Prevent:** a claim about an asset that runs in the game is measured on that asset's own mesh before it goes
  to the maintainer ([AGENTS.md](../../../AGENTS.md), "Evidence, never invention"); a rig change is measured on
  the game's clips with the shared harness and gated by `rhun2_yoke_gate.py`
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "Measure a rig change on the game's
  clips").
- **Source:** `NIGHT_LOG.md` (14:43, 14:52), `out\rhun2\HANDOVER_carts.md` ("F-REVIEW") and
  `out\rhun2\_work\yoke_design\RESULT.md` (section 2) in the chariot work folder.

### A gate whose bounds the builder chose with no reference stopped every scheme (2026-11-25)
The cart builder's yoke check stopped the run at its own step 0 in every blend window it tried (49 bound fails in
one run). Its bounds (centre split 5 mm, approach 33, socket gap 10, tip gap 33) were its own choice. With the
forks on the necks, the 18 cm the necks move against the pole in the gallop must show somewhere between the
bar's centre and the prongs, so no weights met all four. The bound came from cart A, which runs in the game: its
own bar goes 18 to 25 mm into a horse in the gallop turns, so the gate allows 25 mm there, and scheme S* (21.2
mm) passed.
- **Why missed:** each bound was written as a target, with no measure of what an accepted asset does in the same
  clips.
- **Prevent:** a gate's bound comes from a measure of the asset that already runs in the game, or from the
  maintainer, and the gate's report names it (`rhun2_yoke_gate.py`, `bar_into_body_gallop_turns_mm`); a limit
  past it goes to the maintainer with its numbers
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "Measure a rig change on the game's
  clips").
- **Source:** `NIGHT_LOG.md` (15:25, 16:48, 17:32), `out\rhun2\HANDOVER_carts.md` ("F-REVIEW" and round 3) and
  `out\rhun2\_work\yoke_design\RESULT.md` (yoke-3) in the chariot work folder.

### A timeout that can never fire: the launcher call blocks until Blender ends (2026-11-25)
The cart runner's wrapper `rhun2_run_blender.sh` started Blender through the Store launcher and then polled for
the report under a time limit, and `RHUN2_TIMEOUT_STOP=1` was to end a timed-out job by its pid. The launcher
call blocks until Blender ends: all 1,250 "waited Ns" lines in the cart logs read "waited 0s", and the process
list showed `blender-launcher.exe` as the parent of the running `blender.exe`. So the poll began after the job
had ended. A job that died without a report would have made the wrapper wait its whole limit (14,400 s for
the see gate of v17) before the run stopped, and a hung job would have hung the run with no log line.
- **Why missed:** the code assumed, and one comment said, that "the launcher returns at once"; no test ran a
  job that hangs or dies.
- **Prevent:** with `RHUN2_SLOT_OWNER` set, every job goes through `blender_slot.py`, the time limit counts
  from the slot's take and ends the job by its pids (exit 2), and a job that ended without a report exits 3
  after 10 s. A wait around an external program is tested on a job that hangs and on one that dies
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "Review prepared scripts before a long
  run").
- **Source:** `out\rhun2\_work\yoke_design\RESULT.md` ("RE-CHECK of the fixes", shared-4 and its new defect)
  and `out\rhun2\HANDOVER_carts.md` (round 3) in the chariot work folder.

### A name check that read compressed bytes matched the banned name by chance (2026-11-25)
The cart runner's name check `rhun2_name_check.py` searched the raw bytes of every file, case-folded, and a hit
had just been made to stop the run. A PNG of the cart F v14 review matched at byte 1,560,778, inside its IDAT
image data; the file has no text chunk. The checker's estimate, not a measure: about a 5 % chance of a false
stop over the about 1.9 GB that step 9 scans, and about 1.5 % at step 5.
- **Why missed:** the check was made fatal without a count of the bytes it scans or of what a chance match in
  packed data costs.
- **Prevent:** the name check reads PNG chunks other than IDAT, npz and zip member names, text arrays, and
  compressed blends after it inflates them (19 break cases pass). A search for a text reads the decoded data,
  never the packed bytes, whether it reports a hit or an absence (the converse of
  [the lesson on compressed payloads](#a-check-that-reports-a-text-absent-from-a-package-reads-the-compressed-payloads-too)
  above; [blender-asset-gates.md](../../features/blender-asset-gates.md), "Review prepared scripts before a
  long run").
- **Source:** `out\rhun2\_work\yoke_design\RESULT.md` ("RE-CHECK of the fixes", shared-7 and its new defect),
  `NIGHT_LOG.md` (16:48, 17:32) and `out\rhun2\HANDOVER_carts.md` (round 3) in the chariot work folder.

### One Blender job at a time holds only through one tool that every builder starts its jobs through (2026-11-25)
At 13:10 the maintainer asked for one Blender job at a time to save memory. The session kept it by handing
Blender to one builder at a time by message ("Blender is yours"), so the cart run waited for the armour build.
From the log entry of 16:48 every job of both builders starts through `blender_slot.py`; at 17:32 it gained fair
turns, since one builder's chain of jobs could keep the other out; in the evening his "You can use more blender,
just watch out for the memory." made the slot count a setting with a memory floor.
- **Why missed:** a rule passed to each builder by message holds only while the session hands out every turn,
  a slot with no turn order let one builder's chain of jobs keep the other out, and a fixed count of one does
  not look at free memory.
- **Prevent:** every Blender job of the work folder starts through `blender_slot.py run --owner <name>`, which
  holds 3 slots by default, starts a job only while free physical memory is at least 14 GB plus 3 GB for each
  of the folder's jobs started in the last 90 s (6 GB when none runs), and gives the other owner the next turn
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "One asset at a time, one Blender job at a
  time").
- **Source:** `NIGHT_LOG.md` (13:10, 13:14, 16:48, 17:32), the header of `blender_slot.py` and
  `out\armours\HANDOVER_agent2.md` (v18) in the chariot work folder.

### A builder that runs for hours fills its working memory: one fresh builder per block (2026-11-25)
The armour 5 rework agent took the armour from v08 on at the night entry of 21:25 and built it through the v17
trials to v18t. At 17:11 it reported that its working memory of the job was too long to finish v18 reliably,
wrote the hand-over, and started none of the seven blocks. Before that, a gate re-run it made on v17ay copied
the scripts of that moment over `iterations\v17ay\scripts`. Agent 2, which built armour 5 before it, had been
retired at 21:25 for a very long context.
- **Why missed:** the session resumed the same builder with each new order (the log records resumptions at
  22:25, about 23:43 and about 07:56, among others), and only the builder could tell that its working memory
  was full.
- **Prevent:** a long build is cut into blocks; one fresh builder per block starts from the hand-over, a
  read-only checker that opens every view follows each block, and a block that fails its check gets one retry.
  A builder whose memory runs long says so and writes the hand-over, with its dead ends, before it stops
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "A fresh builder for each block"). Added
  2026-11-26: this held until about 20:30 on 2026-11-25, when the weekly usage limit stopped every agent; armour 5
  `v18am` to `v18ay`, cart F v22 and v24 and the sets v21, v23, v25, v26 and v27 were built by the session alone,
  without block builders or checkers (the work log, 20:34 on 2026-11-25 to 08:40 on 2026-11-26).
- **Source:** `NIGHT_LOG.md` (21:25, 17:08, 17:11) and `out\armours\HANDOVER_agent2.md` ("v18: what the next
  builder does", "Block 1", "Dead ends") in the chariot work folder.

### The usage limit stops every agent at once, and side-by-side lanes leave half work in one file (2026-11-25)
At about 20:30 the weekly usage limit ended six builder lanes of the Rhûn chariot work within minutes. Three of
them edited the same armour scripts side by side. Two had written no hand-over section. One lane's change (a
belt loop over the horse's back) had made the build worse: gold buckle plates stood in the air and the loop met
the cart in the neck turns (62 and 72 face pairs). The session found that only when it read the views of an
integration build, and took the lane's code back to the last checked build.
- **Why missed:** the session went from four lanes to six at 94 percent usage; a lane's hand-over section was
  due at its end, not after each build; no build held all three lanes' changes until the agents were gone.
- **Prevent:** a lane writes its hand-over section after its first build and keeps it current; lanes that edit
  one file get an integration build, read by the session, before another lane starts; near the usage limit no
  lane starts whose half work the others depend on
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), "A fresh builder for each block").
- **Source:** the chariot work folder under `E:\LOTRAOMAssets\_auto_workspace`: `NIGHT_LOG.md` (the entries from
  "THE WEEKLY USAGE LIMIT IS REACHED" on) and `out\armours\HANDOVER_agent2.md` ("The session alone").

### A line along a chart's edge can sit in the height map alone (2026-11-25)
A thin line ran from rivet to rivet across the rounded ends of the neck bands of horse armour 5. One builder
rebuilt the end caps and took an edge shade out of the colour and the occlusion; the line stayed on one side of
the horse, where the light showed it. A pixel probe found front faces on both sides, so no face was flipped. The
cut of one band's chart from the three maps showed the cause: the paint step put a 2 mm edge bevel into the
height on all four edges of the chart, also at the two ends where the band's body goes on into its end caps.
- **Why missed:** the fault was judged from lit renders, and a render shows a normal-map step only under some
  light; nobody had looked at the three maps of the chart side by side.
- **Prevent:** for a line that follows a chart's edge, cut that chart from the `_d`, `_n` and `_s` maps and read
  all three before the geometry changes; a part that goes on across a chart edge gets no edge treatment there
  in any of the three.
- **Source:** `NIGHT_LOG.md` (the entry "Armour 5 alone: v18am to v18ao") in the chariot work folder;
  `rharmb_paint.paint_lacquer` (`e_bev`).

### A before-and-after pixel diff is evidence only when both renders hold the same scene (2026-11-25)
The strict hidden-face cut took 3,536 faces off LOD0 of cart F. Its ray diff (696 views of 10,000 rays at each
level) found 0 new back hits and 0 new misses. Its grey pixel diff read 588,761 changed pixels at LOD0, and
about the same at LOD1 and LOD2, which the cut does not touch. The before and the after render carried
different horse armours: the views with horses in frame held nearly all changed pixels, and the two side views
without horses differed by 10 and 11 pixels.
- **Why missed:** the script took the armour of each version as it was; on its first run both versions had
  carried the same armour.
- **Prevent:** a pixel diff renders both sides with the same armour and scene; a diff that is as large at the
  levels the change did not touch points at the scene, and the ray diff then decides
  ([chariot.md](../../features/chariot.md), "Rhûn cart variants and new horse armours").
- **Source:** `out\rhun2\_work\f_hidden\run_v22.log` and
  `out\rhun2\variants\f\iterations\v22\hidden_cut_scale_walls_f_v22.png` in the chariot work folder.

### A check that looks outward from a part cannot see that the part already stands outside (2026-11-25)

The black horse armour's neck straps start under the last neck band. A build rule kept 2 mm of air between each
strap and the band, and its report read "air 2.0 mm" on every build. The maintainer circled a strap piece that
lay on top of the band: "Both sides the tab should be under...". Rays through the picture showed the strap's
top faces 4 to 12 mm outside the band over 3 cm, and the same build report held 42 and 48 crossing face pairs
between strap and band in another field.
- **Why missed:** the rule cast its rays outward from the strap's own inner face, so a stretch that already
  stood over the band met nothing and passed. It also tested the path points only, and the strap between two
  points is a straight chord under a curved shell. The crossing count was written to the report and read by
  nobody.
- **Prevent:** a clearance test starts its rays behind both parts, so a wrong order gives a negative number, and
  it samples along each segment as well as at the points. A count the build already writes (here the strap and
  shell crossing pairs) is a gate row with a limit, or it is not written
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), the strap row of "Art checks").
- **Source:** `rharmb_design5.py` (`under_parts`), the build reports of armour 5 `v18aq` and `v18av`
  (`neck_strap_laps`), and `probes\pix_tab_v18aq.json` in the chariot work folder.

### A repair that moves plates near a 6 mm clearance fails a gate somewhere else (2026-11-25)

The dark place at the withers of the black horse armour had a measured cause (plate rows built by height where
the body has no side at that height, and plates set straight up from the sloping top edge of a coarse backing).
Three repairs each removed part of it and each failed a gate. The first added one cover plate, which the yoke
fork met in a neck turn. The second kept two plate rows in step by changing the arc table of the whole field:
plates 0.3 m away at the neck base moved, the lowest neck band took its lower edge from them and rose 2.4 mm,
and the yoke met it with the head up. The third left the field alone and added one backing column a side: the
plates of that column changed their stand at every height, and a belt end 0.4 m lower lost its link.
- **Why missed:** the cart's room at this armour is 6 to 13 mm in the five neck poses, and the parts take
  their places from each other (rows from the field's arc length, the neck band from the plates under it, a
  strap end from the plates it is sewn to). A change in one place moved parts that the plan did not name.
- **Prevent:** before a repair on a build with gates this tight, list what takes its place from the part that
  will change, and compare every gate with the last good build after each single change (one table, old beside
  new). Keep the last good scripts byte for byte, and go back to them when a repair costs a gate
  ([chariot.md](../../features/chariot.md), "Rhûn cart variants and new horse armours").
- **Source:** the work log entries of 23:02, 23:25 and 23:44 on 2026-11-25 and `probes\gates_cmp.py`,
  `probes\section_withers_v18aq.png` to `_v18au.png` in the chariot work folder.

### A job that waits for a report must wait where the job writes it (2026-11-25)

A sheet of six views took one hour. The pictures were ready after 10 seconds. The view script renders a far
level into its own folder when one environment variable is set, and still waited for the report in the folder
of the near level, until its limit of 3,600 seconds ended the wait.
- **Why missed:** the far-level option was added to the render script only; the two scripts that call it kept
  the old report path, and the wait's exit code (3, no report) was printed as a line nobody read.
- **Prevent:** the caller builds the report path with the same rule as the job, in one helper; a wait that ends
  without a report fails the run loudly; a job that normally takes seconds gets a limit of minutes.
- **Source:** `rharmb_corrshots.py`, `probes\shots.py` and `out\_blender_slot.log` (`FREE armour exit 3 after
  3601 s`) in the chariot work folder.

### A clearance rule that looks sideways past a part's edge lifts it over what it does not cover (2026-11-26)

The collar of the black horse armour is its lowest neck band. From the front its two ends showed as gold
spikes with a notch beside each, and the maintainer circled both: "this is messed up and not straight". The
band's base field at the lower corner of each end stood 73 mm off the skin (without the flare and the lip),
and at the rounded end beside it the field fell from 40 to 13 mm. The
build's lift rule moves a band point out over every curtain vertex within 35 mm of the point's normal line.
At the throat the neck's normal points down, so one vertex of the curtain's top band counted as a part under
the collar, although it lay 55 mm below the collar's lower edge (28 to 35 mm from the normal line of the
collar's edge points, 64 mm along that normal). That one vertex set a lift of about 71 mm on the last stretch of the collar's
lower edge. An earlier trial (v18ap, `FLARE_END_CUT`) had cut the collar's flare at its ends and changed little:
the flare adds 12 mm on top of that 73 mm base field.
- **Why missed:** the rule tests a distance from a line and has no test of where the covering part ends, and
  no report named the vertex behind a lift. The sharp gold point at the collar's end was seen at 20:37 on
  2026-11-25 and stayed on the open list ("the chest from the front") until his picture 68; the one trial in
  between went to the flare, which is small beside the lift.
- **Prevent:** a lift over other parts counts a vertex only where the covering part reaches over it (here, in
  the collar's end zone only: no more than 10 mm past the collar's lower edge along the tube, and a fade of
  1.8 mm per degree past the last part), and the report names the largest lift that the rule cut (74.4 mm on
  v18ay). Armour 4 passes no end rule, so by the code its build does not change. Before a repair of a shape fault, print
  the field behind the shape along the faulty edge: a dump of the band fields of a diagnostic build (v18ax)
  showed the lift along the lower edge and the vertex behind it. A preview that rebuilds the outline from that
  dump gave the build's corner to the millimetre, so the trial rule (`probes\collar_end_trial.py`) needed no
  build; the one full build that followed took 3 minutes, and its gates equal the build before it but for four
  measures: the G11 gaps (tenths of a millimetre), the faces seen from behind at LOD2 (10, was 9), the class a
  faces at LOD0 to LOD3 (21, 3, 29, 7; was 10, 5, 32, 7) and the neck strap pairs at LOD1 to LOD3 (worse at
  LOD1 and LOD2, mixed at LOD3; LOD0 equal).
- **Source:** `rharmb_crinet.py` (`envelope`, `end_rule`), `rharmb_design5.py` (`lift_fn_over`, the band
  setting `end_lift`), `probes\collar_end_trial.py` and `probes\crinet_dump\trial_m10_k1.8.png` in the chariot
  work folder; the build reports of armour 5 `v18av` and `v18ay`
  ([blender-asset-gates.md](../../features/blender-asset-gates.md), the neck piece row of "Art checks").

### A reference tool's result was matched as a picture and never taken apart (2026-11-26)

The maintainer rejected the neck piece of the black horse armour four times on 2026-11-25, on two builds (`v15`
once, `v16` three times: "Black neck piece needs to be reworked. it is all off"). He offered to run pictures through an image to 3D tool "so that you can
see and learn". Six concept pictures and two models were made. The session read the models' preview pictures
only, gave the builders the picture as the look target and the models "as a ratio reference only", and measured only
the picture: its gold hue for the surface pin (the session) and a bead of 0.2 of the band pitch (the rework agent). The set built to the picture was approved on
2026-11-26. Then he asked: "what did that tool do, that I didnt and why/how is it better". The first measure of
the two models, that day, found seven properties the build before the reference lacked and eight that the
approved build still lacks: among them a bead in real geometry, no air under a band's lower edge (ours has 10 to
19 mm), and an even pitch (a spread of 0.031 on model 01 against our 0.104). The bead is 0.147 and 0.167 of the pitch on the
two models; the 0.2 from the picture could not be measured again (its columns were not logged, and new runs gave
uneven values).
- **Why missed:** the skill's reference procedure treats a reference as a target to match and asks for no
  measured comparison of the tool's result with our build. Nothing asked what became a default, so what was
  learned stayed in one armour's scripts, a work log and a look-target rule in the gates doc; no doc said which
  technique was now the default. Four of the five horse armours
  still build their neck the old way.
- **Prevent:** a reference made by an outside tool, and a part rejected twice, get a teardown before the next
  build round: the model file itself, the same properties measured on it and on our builds with a kept script,
  the mechanism of each difference, and a default with its home for each. A tool run is closed by its row in
  the teardown log (`/blender-asset` section 7b;
  [technique-library.md](../../reference/technique-library.md)).
- **Source:** `out\tripo_in\_teardown\` (the probe, its reports and sections) and `NIGHT_LOG.md` (the entries of
  10:23, 13:48 and 14:43 on 2026-11-25 and of 09:52 on 2026-11-26) in the chariot work folder.

### A gate that is already red hides a new failure inside it (2026-11-26)

The Armory reference gate was red before the black chariot set went in: 49 LOD gaps of older art. The session
copied one new source FBX into the Armory's `AssetSources`, later added an item row, ran the data gates before
and after the item row, saw the same red gate with the same text, and reported "failing before with the same
content". Two review lenses regenerated the LOD audit report and compared it with the committed one: one line
differed (1,323 files to 1,324). The copy of the FBX, made half an hour before the baseline run, had added a
DRIFT failure to the gate, and both runs already held it.
- **Why missed:** the baseline was taken before the last write of the change, not before the first, and a red
  gate was compared by its colour and its last lines, not by its whole content.
- **Prevent:** take the gate baseline before the first write of a change to a live module, the copy of a source
  file included. After each write, compare the full text of every gate that was red before. A new FBX in
  `AssetSources` changes the LOD audit report: run `python tools/audit_fbx_lods.py` and keep its one changed line
  with the asset.
- **Source:** `docs/reference/armory-catalogue/lod-audit.md` (line 5 of the diff on the branch
  `feat/rhun-chariot-variants`), the tooling and XML lens reports of the item review of 2026-11-26, and
  `NIGHT_LOG.md` (09:25 and the review entry of 2026-11-26) in the chariot work folder.

### A row in the shared Armory turns a trunk gate red for every session until its repo entries are merged (2026-11-26)

The new harness item of the black chariot set went into the live Armory with its English name row. The Armory
is one install shared by every session and checkout. The repo side of the item (one more untranslated name in
each of 12 languages in `tools/external-loc-coverage-baseline.json`, one colour family entry, one cover flag
entry) was written in a sibling worktree and stayed uncommitted, as every commit of that branch needs the
maintainer's word. From that minute `python tools/check_external_loc_coverage.py` failed on trunk ("external-module
translations went backwards", +1 in each language), the colour scan listed one more row, and the cover flag check
warned of an id outside its snapshot: red for every other session, with the cause in a worktree they do not see.
- **Why missed:** the gates were run from the worktree that held the fix, where they pass. Nobody ran them from
  trunk until the XML lens did.
- **Prevent:** a row in the live Armory and its repo entries are one change. Ask for the commit word before the
  live write, write the live row last, and run the item's gates from the trunk checkout as well. While the
  entries wait for a commit, the hand-over and the work claim's note name the trunk gate that is red and why.
- **Source:** the XML lens report of the item review of 2026-11-26 (finding 1), `git diff -- tools` on the branch
  `feat/rhun-chariot-variants`, and a run of `check_external_loc_coverage.py` from the trunk checkout on 2026-11-26.
  [RCA](../rca-warg-stride-gate-2026-11-24.md) F1 and F3. The list and its tests were removed with #1591,
  when the standing strafe rows stopped being stride gaits; the rule stands for any list of this kind.

### Taking a verdict out of a gate: list what the deleted tests held, and keep what the reason does not cover (#1591, 2026-11-24)
#1591 found that the stride is the wrong measure for a clip on a mount's standing strafe rows, so the stride gate
stopped judging such a clip. The author deleted the whole branch: the stride verdict, and with it the stance and
slip checks that trunk made on the spider's, the elephant's and the warg's side clips. A side-step master whose
foot never plants passed with exit 0. The same change wrote a direction rule for "the backward action" where the
backward pace has two records, and a ground rule that took each foot's ground from that foot with nothing to
hold the feet to one ground.
- **Why missed:** the reason for the change covered one number, and the code that fell was a branch. The author
  deleted `KnownFailureTests` and the `axis` test without a list of what they held, then ran 31 mutations, all
  of lines that exist. A mutation run cannot show a check that is gone. The lesson of the review before (an
  excused item is judged in every other way as any item is) was written about a list, and the author did not
  apply it to the code that replaced the list.
- **Prevent:** a change that takes a verdict out of a gate names, for each test it deletes, the test that still
  holds what that test held, or the reason the check is dropped (`.claude/rules/data-scripts.md`). Run the old
  tool and the new one on one broken input for each thing the old branch judged. A rule that names one row (an
  action, a foot) says in its docstring what stands for the rest (the pace's other records, the other feet).
- **Source:** issue #1591; [RCA](../rca-side-steps-wolf-stride-2026-11-24.md) F1, F3 and F5; the Tooling lens,
  the Data flow lens and the Codex pre-review; `tools/tests/test_gait_stride_creatures.py` (`SideStepTests`,
  `BackwardDirectionTests`, `GroundRuleTests`).

### A value from a hand-typed JSON plan is held to its JSON type before `float()` sees it (#1566, 2026-11-24)
`tools/repoint_anim_clip.py` took a plan row's numbers with `float(v)`. `float(True)` is 1.0 and `float("820")` is
820.0, so `"source1": true` planned frame 1 and a quoted number passed for a number. A NaN went past the frame 0
rule, because `min(nan, x) < 1` is false. A value over the record's 32-bit range raised out of `struct.pack` as a
traceback, where the tool's contract is a refusal with a reason.
- **Why missed:** the checks were written for wrong numbers (negative, out of order), and `float()` was the type
  check. The first fix of this change covered the NaN and left the other three, and its one test of the command
  line broke both sources in one row, so it passed without the new line.
- **Prevent:** a number from JSON is an `int` or a `float` and not a `bool`, and it fits the field it is written
  to; the tool refuses anything else by the row's name. A test of such a rule breaks one value in a row and keeps
  the rest sound.
- **Source:** issue #1566; Codex pre-review P2 and P3, the Tooling lens;
  `tools/tests/test_repoint_anim_clip.py` (`LowFindingTests`).

### A time limit in a test is a budget for one input: it does not show how the cost grows (#1566, 2026-11-24)
`test_heredoc_regex_is_linear_in_a_long_delimiter` failed once at 5.68 s against a limit of 5 s, on a wall clock,
while the C# suite ran beside it. The measure that followed showed more: the call the limit sat on,
`git_call_dirs` in `.claude/hooks/_shellwords.py`, takes about 0.1 s of CPU for 750 lines with `<<`, 0.4 s for
1,500 and 1.5 s for 3,000. It grows with the square of their number, under a test named "is linear".
- **Why missed:** one input under one threshold passes for any growth rate that fits under the threshold. The
  name said what the author meant to hold, not what the assertion holds.
- **Prevent:** a timing test reads `time.process_time()`, so another job's load is not in it, and its name says
  that it is a budget. A claim about growth needs two sizes and their ratio.
- **Source:** issue #1566 (the comment of 2026-11-24 has the numbers); the Tooling lens and the Codex pre-review;
  `tools/tests/test_shellwords.py`. The hook is not changed: the Bash tool's 7,500 character cap keeps a real
  command near the smallest of those sizes.

### A gate that may only refuse more is proved against the gate it replaces, over generated input (#1556, 2026-11-26)
PR #1609 kept the words after a redirection (`2>&1`, `&>log`) on the push's line by making an `&` or `|` that
follows `<` or `>` a non-separator in `segments()` and the quote-blind split. Its rows all passed, and two
shapes that trunk refused got through: `&>/dev/null` with no refspec, and `echo \>|git push ...`, where the
`>` is escaped and the `|` is real. The change also reached every confirm gate that calls `segments()`. The
first fix kept trunk's split and read the new one beside it, which is safe by construction, but doubled the
reader's work, and a 2 MB force push then overran the judge's 3 s budget and was asked instead of blocked.
- **Why missed:** the tests held the cases the change was written for. Nothing compared the old and the new
  verdicts on input the author did not choose, nobody listed the callers of the shared function, and the fix
  was timed by no one.
- **Prevent:** before changing a function several hooks share, list its callers and change only the reader the
  issue names. Prove "only refuses more" by diffing the old and new verdicts over generated commands, and run
  `tools/test_hooks.sh` 7i for any change to the push reader.
- **Source:** issue #1556, PR #1609; Codex pre-review, Tooling, Efficiency, Completeness and Design lenses;
  `docs/reviews/rca-push-judge-redirection-2026-11-26.md`; `tools/tests/test_pushjudge.py` (`Issue1556Tests`).
### A gate that moves where the work happens moves it away from every trigger tied to the old place (path rules in worktrees, 2026-11-25)
The trunk edit gate of 2026-11-16 sent all edits to sibling worktrees. A path rule loads only for a file in the
checkout the session started in, so from that day the area rules, the trap sheets and the lessons promoted into
them stopped reaching most of the work. In the nine days after, 186 subagents and 14 main sessions touched C#
only in a worktree, and `csharp-architecture.md` loaded in 2 of those 200; in the main checkout it loaded in 32
of 33. One subagent read the rule by hand.
- **Why missed:** the limit was written down three times (`harness-loading.md`, `agent-teams.md`, the trap
  index), each time with an instruction to carry the rules by hand, and nothing counted whether anyone did. The
  gate's review asked whether edits on trunk were refused, which they were. The retro's rule-load table counts
  loads per rule, so it cannot show a rule that should have loaded and did not.
- **Prevent:** when a change moves the work to another place, list the triggers keyed to the old place (path
  rules, a skill's `paths`, a hook that reads `$CLAUDE_PROJECT_DIR`, a stamp at a relative path, a file's time
  on disk, which `git worktree add` sets to the time of the checkout) and test one of each from the new place.
  A check that compares file times gets a row in a real fresh checkout, not only rows that `touch` the times.
  A written "do it by hand" is not a delivery channel until a count shows it happening.
- **Source:** [harness-retro-2026-11-25.md](../harness-retro-2026-11-25.md), proposal P1. The retro miner now
  counts it ("Rule delivery by checkout" in `tools/harness_retro.py`). The same day the
  review of P3 found the fault again, in a drift check that compared a pack's time with the catalogue's time
  on disk ([rca-armory-drift-fresh-checkout-2026-11-25.md](../rca-armory-drift-fresh-checkout-2026-11-25.md)).

### Before a path rule's globs get narrower, find the files that only a neighbour's touch delivers it to (2026-11-25)

Round 2 of the path rule diet proposed that `gui-ui.md` stop loading on ViewModel files, which would save
about 7 KB on each of 75 files. The skeptic accepted it twice and the final checker once: they read
ViewModel classes and found that none of the moved sections applies to one.
- **Why missed:** the contract asked whether a file that loses the rule needs it. The moved section on
  layer input is for the class that creates the `GauntletLayer`. 16 files in `Main` and `Client` do that
  (`git grep -l "new GauntletLayer" -- Main Client`), and `gui-ui.md` loads for none of them: their names
  share no pattern a glob could hold. So the section reaches a session that writes a screen only because
  the session also touches the ViewModel or the prefab beside it. The proposal would have cut one of those
  two routes, and no check looked at a file outside the set that loses the rule.
- **Prevent:** for each section a glob change takes away from a set of files, grep the symbols the section
  is about, and run the rule match on the files that hold them. When those files match no glob, the rule is
  delivered by its neighbours: give it a trigger of its own first (a glob, a trap sheet row), and narrow
  after that.
- **Source:** [adopt-instruction-debloat-2026-11-25.md](../adopt-instruction-debloat-2026-11-25.md), "Path
  rules, skills and caps". The split was not applied. The missing trigger for layer builders is owed there.

### A copied scene can render and disappear on reopen (2026-11-27)

The first Mirkwood amber hall produced both in-memory previews. A later
render loaded the saved blend and could not find the scene. The village
slate and bridge runoff studies reproduced the same failure. The copied
scenes had no persistent users. Giving each one a fake user kept it in
the saved file. A separate reopen compared camera framing and verified
packed dependencies. Preflight the queued views against the exact saved
blend before starting a long render.
[Mirkwood build record](../../kitbash/mirkwood-kit.md#updated-render-proof)

### A judge that reads check lines reads the feature's error lines too (#1649, 2026-11-29)

The command trial runner got a pattern for a failed `taom.troop-roles.*` check line and nothing for the feature's `[ERROR]` lines, while the manifest for the same issue counts three of those error lines as a fail. A run whose mission end threw would have passed the runner and failed the manifest. **Why missed:** the builder's scope in `tools/` was the step tuple and the failed-check pattern; its report said the error scan was left out, and the orchestrator did not pick that up. **Prevent:** when a feature gets a trial step, add its error scan in the same change (its tag, its config provider and its patch category, as `STAMINA_ERROR` does), and read a builder's "I did not" list as work owed, not as a note. **Source:** [RCA](../rca-troop-roles-2026-11-29.md) F6.
### A merge resolved to a tested tree is checked against trunk as it is at the commit, not as it was fetched (PR batch #1614 to #1617, 2026-11-27)

- **Why missed:** after #1614 was squashed, the stacked #1617 conflicted with trunk. The tested combined
  tree was the right result, and a check proved trunk's tree equal to the earlier PR heads merged. Between
  that check and the merge commit, another session fetched the shared repository, so
  `origin/bannerlord-1.5.x` moved past two chariot docs commits. The merge took the combined tree over the
  newer trunk, and the #1617 squash reverted those commits' docs. They were restored in 17ef43795.
- **Prevent:** in the same command as the merge commit, fetch, compare `origin/<base>` with the sha the
  check used, and stop if it moved. After the commit, `git diff <combined branch> <new head>` must be empty
  and `git diff <new head> origin/<base>` must hold only the PR's own files.
- **Source:** this batch; the review-outside-pr skill, batch mode step 7.

### Two PRs that raise the same pinned count merge to the wrong number with no conflict (PR batch #1618 to #1624, 2026-11-27)

- **Why missed:** trunk and the command mouse PR each added one co-op setting, and Incident Voices and the
  box select PR each added one Harmony patch. Each side changed the same line from N to N+1, so Git saw two
  identical edits and merged them as N+1 with no conflict. The setting counts were caught only by the full
  suite (`SettingsFingerprintTests`, `ServerSettingsSchemaTests`); the filtered run passed. No gate reads
  the `Patches: N` line of `patch-targets.md`, so it read 460 for 461 patches in the review tree and would
  have done the same on GitHub's squash.
- **Prevent:** after every merge of two branches that both add a patch, a setting or a row to a counted
  table, recount from the source (`grep -cE '^\| `' docs/reference/taleworlds-api-snapshot/patch-targets.md`,
  the pinned tests) instead of trusting a clean merge, and run the full suite, never only the filtered one.
  When a stacked base PR lands as a squash, the next PR conflicts with its whole diff: merge it with the
  tested review tree as the result, after `git diff origin/<base> <review tree before this PR>` is empty.
- **Source:** this batch; review-outside-pr batch mode steps 5 and 7.

### A gate number in an order to a builder needs the baseline's value beside it (2026-11-29)
On 2026-11-29 the session wrote three numeric gates into orders for asset builders without first measuring the
part that the candidate had to beat. The chest armour of a ram barding had to stay "under 10 mm" inside the
skin in the trot turns: the builder measured that any part more than about 8 mm off the skin sinks there, so no
barding that stands off the skin could pass. The driver's view had to show "0 cm2" of hide: the design leaves
the animal bare in places, so the gate failed on the intended openings. The throat junction had to have "0
crossing triangle pairs" at rest: the accepted earlier candidate itself had 450. Each time a builder spent a
round, or stopped to ask, before the gate was corrected. In two of the three cases the builder's own
measurement gave the right gate.
- **Why missed:** the numbers were round figures that read as strict, written from the fault's description and
  not from a measurement. No order asked for the baseline's value first.
- **Prevent:** before a numeric gate goes into an order, the same measure runs on the baseline (the earlier
  accepted candidate, the pilot, or the bare body), and the gate is written against that value ("not above the
  baseline's", "0 between parts that do not touch in the baseline"). Where no baseline can be measured yet, the
  order's first step is that measurement, with a stop if the gate cannot be met. A gate about what shows is
  written for the parts that must close on each other, never for a whole view.
- **Source:** the chariot work folder's log of 2026-11-29 (not in the repo). No issue: the maintainer waived the
  public issue for the chariot work.

### A tool that reads the install fails on an id it cannot class, not on an empty registry

**Why missed:** `tools/weapon_kit_report.py` promised exit 2 when the install could not be read and guarded that with `if not classes`. Vanilla alone fills the class registry, so with the Armory missing the guard passed, 587 of 748 roster weapons had no class and the tool would have printed about 1,064 troops as unarmed with exit 0. The run on the full install was correct, which is why no test and no real run showed it.

**Prevent:** A tool whose answer depends on a registry built from the install checks coverage of what it is about to judge: every id its input names must resolve, and one that does not stops the run with the count and the first ids. "The registry is not empty" proves only that one module loaded. Give the check a test with a registry that lacks one id.

**Source:** `/deep-review` of #1666, 2026-11-29, Tooling lens finding 1.

### A duel model that counts whole blows hides a 5 to 15 percent bonus, and its first example was the wrong pair (#1670, 2026-12-01)

**Why missed:** The troop duel calculator kills in `ceil(health / mean blow)` blows for each loadout. The #1670 tier factors and the assassin mark moved the overall win share of 69 of 670 troops there, and the first report line read "a tier changes almost nothing". Real battles on the same data changed their winner for three pairs (the kill margin moved 24 to 32 a battle; one battle varies with a standard deviation of 6.2 over 59 repeated pairs). The whole-blow reason then went into the calculator doc with the berserker pair as its example. A checker reproduced that pair from the model and found another cause: the goblin carries throwing weapons, so the model counts the walk in, and one blow kills with and without the mark.

**Prevent:** Judge a small percentage change with a measure that has no step (damage a second with and without the change), beside the duel. Before a mechanism goes into a doc with an example, reproduce that example from the model: print the kill times and the blows needed with and without the change. A real battle result needs its noise beside it: run each pair more than once and state the standard deviation of one battle.

**Source:** the night run of 2026-12-01 and its report check; `_step` in `tools/troop_duel_fight.py`; "What this calculator does not know" in `docs/features/troop-duel-calculator.md`.

### Never remove a verdict from a tool's gate on an unchecked claim about what it covers

**Why missed:** The role tool's loop skipped a character outside `troops/` whose mount row gave a function and no weight, with no message, on the strength of a claim that only tournament and Fords of War characters were affected. Nobody listed them. 41 characters were affected, 14 of them fighting characters (3 spider riders, 3 brood husks and 8 Fords of War riders), and they lost their report. A test named for the skip ("gets no role and no problem") kept it green.

**Prevent:** Before a gate stops reporting a class of input, list the members of the class from the data and read each group. A skip that stays needs a named exemption in one constant and a printed line with its count and ids on every run, so the skip is a decision a reader can see. A test must not be named for the absence of a report.

**Source:** the deep review of #1671, 2026-12-01 ([RCA](../rca-role-list-2026-12-01.md), finding 2).

### A cache keyed on a file's time and size serves the old content after a fast rewrite

**Why missed:** The role tool kept each parsed XML file in memory, keyed on its path, its modified time and its size. On this disk the modified time steps about once a millisecond, so a test that rewrote a file with text of the same length inside one step got the old tree. One test failed in 19 of 300 runs. A single earlier failure of the same test had been read as a fluke and passed on the next run.

**Prevent:** Key a content cache on the content (a digest of the bytes), never on the time and the size. Give it a test that rewrites the file with the same size and sets the old time back with `os.utime`, so the case is exact and not a race. A test that fails once and passes on the next run is a finding: run its file many times before the result is called green.

**Source:** the second deep review of #1671, 2026-12-01, Tooling lens finding T2-1 ([RCA](../rca-role-list-2026-12-01.md), "Second review").

### A player post written from release notes and commit subjects states wrong facts; a gate on its form does not see them (2026-11-30)

**Problem:** The first Discord progress post in the player frame passed `check_discord_post.py` and still held wrong facts. Four fact checks, each against the notes, the commit bodies and the shipped data, confirmed them: work listed as "coming" that the last release already held (two Erebor chariots, then two Rhun chariots), a leaderboard that is not built, an instruction to "switch on" a setting that is on by default, a raid change stated for every orc realm when four cultures get it, and co-op or single-player limits left out of seven bullets. Each round after a fix found more, because each rewrite added new sentences.

**Root cause:** The writer worked from the release notes and from commit subjects and first lines. The limits sit lower: in a commit body's later paragraphs, in a settings hint, in a feature doc's table. A plain-language rewrite also drops conditions ("after a sally-out", "in English") unless the writer looks for them. The gate checks length, words and frame, which are not facts.

**Prevent:** `/discord-post` Step 5 checks part, who and where, and source by hand, and its item 4 sends the post to an independent fact check before the hand-over. For each bullet read the whole commit body and, for a setting, its default in the settings class. Compare every "coming" item with the newest tag's data, not with the last note's wording.

**Source:** review workflows of 2026-11-30 on `docs/releases/2026-11-30-progress-discord.md` (branch `docs/discord-post-skill`).

### The newest tag is not the public build: ask which build players have before a post says "out now" (2026-12-01)

**Problem:** The December supporters' newsletter called v2.0.43 "out now" in English and in Chinese. The public build was v2.0.42, and v2.0.43 and the December build were for supporters only. Afdian's newest download was still the v2.0.41 hotfix. The maintainer found it after the Chinese article was in the Afdian editor: the text and four cards in each language changed, and four pictures were uploaded again.

**Root cause:** `/discord-post` Step 1 told the writer to assume the newest tag when the maintainer had not named the public build, and to carry the assumption to the hand-over. The assumption sat in the Sources section and one hand-over line, while the text and the graphics were built on it.

**Prevent:** The skill and `discord-post-style.md` item 7 now hold his word: v2.0.42 is public, and v2.0.43 and later builds go to supporters only. A post that rests on any other build asks him before Step 3, not at the hand-over.

**Source:** `docs/releases/2026-12-01-patreon-newsletter.md`, Sources section.

### A sources file copied into a public record publishes every note in it (2026-12-01)

**Problem:** The maintainer told us part of a release plan in chat, then chose to leave it out of the newsletter. A sentence about it had already gone into the newsletter's `SOURCES.md`, and the record generator copied that file into `docs/releases/`, so the pushed record on the public repo held it.

**Root cause:** `SOURCES.md` was written as a private working note, and the record step copied it whole into a tracked file without a read for what may be public.

**Prevent:** `tools/newsletter/README.md` Traps: write in `SOURCES.md` only what may be public, because it goes into the record as it is. A plan the maintainer tells you in chat stays out of tracked files unless he says it may go in.

**Source:** the December 2026 newsletter record; the sentence was removed in the commit that adds this entry.

### Prove which DLL file .NET binds with a small program before you design around it (2026-12-02)

**Why missed:** A plan said that TAOM could not load its own `0Harmony.dll` before an old copy in the game's bin folder, and built a message box on that. It rested on the order of the submodule classes. `Module.LoadSubModules` loads each entry's `<Assemblies>` before the entry's own DLL, so one manifest line fixed the crash.

**Prevent:** For a claim about which assembly copy loads, read the loader loop, then run a .NET Framework console program with the rival DLL beside it and the real mod DLLs loaded through `Assembly.LoadFrom`. Compare the bound version with and without the change. Before you build a warning for a bad install, ask whether the mod can start anyway.

**Source:** [rca-old-harmony-2026-12-02.md](../rca-old-harmony-2026-12-02.md), #1692.

### Limit the whole output, not the part that was too long when you looked (2026-12-02)

**Why missed:** The note after a compaction arrived cut, because over 10,000 characters the harness passes only a preview. The fix limited the longest part, the "Dead ends" list, and measured one real note at 8,773 bytes. The second part, the list of live claims, had no limit. It tripled the same evening, and 3 of the next 17 notes arrived cut again.

**Prevent:** When a reader cuts a message at a fixed size, give the size limit to the whole message. Name each part that can grow, read the part that matters most first, and let the others share the rest. Test with each part at a size it has not reached yet, not with today's data.

**Source:** [harness-retro-2026-12-02.md](../harness-retro-2026-12-02.md) "Owed items, worked off the same evening"; `tools/test_hooks.sh`, the rows with 30 and 90 claims.

### A score on who won hides a false model: compare what happens inside first (#1678, 2026-12-02)

**Why missed:** The duel calculator's kill margins were off by 13.9 men on recorded battles, against 16.5 for a model that always says "draw", and that was taken as skill. The margin is a ratio of two kill times, so an error that both sides share cancels. The model struck a blow every 1.1 seconds. The records hold the blows and the seconds of every battle, and they show one every 5.9 seconds. Nobody had divided the two. The error did not cancel where one side has something that runs on seconds: the value of a bleed in a duel was four times too low, and a balance decision rested on it.

**Prevent:** Before a model's score on the outcome is read, compare each thing that it simulates with a direct reading of the record: blows a second, damage a landed blow, the stopped share, the hits a shot, how each fight ended. Correct those first, one by one, and never from who won. Then score the outcome. Give the tool a mode that prints the direct readings beside the values in use, so the next change of the game or of the data shows which of them moved.

**Source:** `tools/troop_duel_sim.py --battles`; `docs/features/troop-duel-calculator.md` "The group fight simulator" and "First run"; `docs/features/role-effects.md` "Balance".

### A mode flag that reaches half of a model, and a measure with another effect inside it (#1678, 2026-12-02)

**Why missed:** Two faults of the group fight simulator passed 100 tests and a good score. (1) `--mode campaign` changed the damage and left the morale at the Custom Battle numbers. In a campaign the engine scales every morale change by the battle power of the man who is gone and divides it by the resistance of the man who hears of it; both are 1 in Custom Battle. Every recorded battle is a Custom Battle, so no score could show it, and the tests compared the mode's damage only. (2) The pause before a crossbow shot was read as 1.7 s from battles in which the archers also fought with blades at the end: the seconds of the melee were counted as seconds between shots. The number was plausible, and the score moved little. From the battles with no blow at blades it is 0.3 s.

**Prevent:** For a flag that selects a mode, list every rule of the model and write for each whether the mode changes it, with the engine line; a test then holds one number of each rule in both modes. For a measure, write down what else takes time or damage in the battles it reads, and read it only from battles without that. When too few battles are left, say so in the pair count and do not widen the filter.

**Source:** the `/deep-review` of step 2 (engine and data flow lenses); `tools/troop_duel_sim_model.py` `force` and `battle_power`; `tools/troop_duel_sim_score.py` `hand_to_hand`.

### An unattended job is proved by the night on which each outside step fails once (2026-12-03)

**Why missed:** The scheduled refresh ran from start to end on a toy repository with real model calls, and 46 tests passed. Five HIGH faults stood in the paths after a failure: a retry that could not commit twice, a stop message that its own publish check refused, a usage limit read as an answer, a closed pull request read as "waits", and a killed run that told nobody. The fakes of `gh`, of the commit check and of the model always succeeded.

**Prevent:** For each call that leaves the machine (push, `gh`, a model, a scheduler), write a test in which it fails once and the next run ends with exactly one result. Run the real check programs in the test, not a fake that accepts. A model answer counts only with a closing line that the prompt demands, because a limit notice exits 0.

**Source:** [rca-review-refresh-2026-12-03.md](../rca-review-refresh-2026-12-03.md) findings 1 to 5.

### Before a text says that a gate covers something, read what the gate reads (2026-12-03)

**Why missed:** Two lens checks were deleted with the sentence "this is a machine gate now". `HarmonyPatchBindingTests` resolves the target of a patch and never read the parameters that the patch binds, and `PrefabSpriteTests` read sprite names in XML only, not in a `GetSprite("X")` call. Three reviewers found the second one from the same note in `data_gates.py`.

**Prevent:** Break the thing once in the way that the deleted check described, and see the gate turn red. Then delete the check, and name what the gate does not read.

**Source:** [rca-review-refresh-2026-12-03.md](../rca-review-refresh-2026-12-03.md) findings 8 and 9.

### A gate reads the tree that its trigger names (2026-12-02)

**Why missed:** `fort-values` triggers on four clan and culture files of the checkout, and its command read the same four files from the installed TAOM module, through loaders written for a study of the installed game. A changed clan passed, and the gate turned red after the next deploy, in another session's commit. Every test passed, because both trees were equal on that machine.

**Prevent:** For a new gate, list the files its command opens (an `open` trace of one run does it) and compare them with the trigger list: a file that the checkout holds is read from the checkout, and the install gives only what the repo has no copy of. Add a test that changes one file of each kind in a copy of the checkout and sees the check fail. When a tool reuses a loader, read the loader's docstring for the limit it was written with.

**Source:** [rca-target-ladder-2026-12-02.md](../rca-target-ladder-2026-12-02.md) F1, #1688.

### A tool that writes two files needs both half-written states as tests (#1705, 2026-12-03)

**Why missed:** `repaint_siege_navmesh.py` changes the ids of a wall in `navmesh.bin` and in `scene.xscene`. Its check after the write read the finished pair. With only one of the two new, the wall named an id that no face had, the tool took the wall for a stand-in, and its own gate passed.

**Prevent:** Write both files beside the old ones, put them in place together, and take the old ones back on an error. Test each order of a half-write against the gate that guards the result. An "absent" that means "nothing to do" needs a second sign that says which of its causes it is.

**Source:** `docs/reviews/rca-siege-navmesh-ids-2026-12-03.md` V2.

### A merge can leave the fourth conflict marker (REVIEW-LOG.md, 2026-12-03)

**Why missed:** The conflict in `docs/reviews/REVIEW-LOG.md` was resolved by a script that looked for `<<<<<<<`, `=======` and `>>>>>>>`. With the diff3 style git also writes `|||||||` and the base text. That line reached trunk in `7411ef6c9`.

**Prevent:** After a conflict, run `git diff --check` and `grep -nE '^(<<<<<<<|\|\|\|\|\|\|\||=======|>>>>>>>)'` on the file.

**Source:** this commit.

### A gate never asks a person, and its tests use the commands people typed (2026-12-03)

**Why missed:** Two git hooks answered `ask`. In seven days that held sessions 135 times, half of them for more than three minutes and one for nine hours, and every prompt was approved unread. The first version of the replacement then had six holes that lost work, because its tests used the bare form of each command: `reset --hard`, never `reset --hard HEAD 2>&1 | tail -3`.

**Prevent:** A gate makes the harm undoable, or denies with the next step. `tools/test_hooks.sh` 5c2 fails on an `ask`. Before a gate on shell text ships, take the real commands out of the transcripts, run the new gate on each, and compare its whole answer, not only whether it found the call.

**Source:** [rca-git-guard-2026-12-03.md](../rca-git-guard-2026-12-03.md), #1706.

### A gate for a file the engine reads starts from the list of its readers (2026-12-03)

**Why missed:** The check of the campaign map took its demands from two good maps and from the script that repaired ours. It passed a scene without the level that started the job, a place in a group where the engine never looks, and five siege places for an array of four. Every value that the gate knew had a test; the gate did not know these values.

**Prevent:** Before the first rule, list each line of the engine that reads the file: what it looks up, where, and what it does when the thing is absent, one too few, one too many or in another place. An array index wants an exact number, never a minimum. Give the reviewer the good file and ask for the smallest edit that breaks the game and passes the gate.

**Source:** [rca-map-places-gate-2026-12-03.md](../rca-map-places-gate-2026-12-03.md), #1704.

### Before a tool uses a game file as its source, prove that the game reads that file (2026-12-03)

**Why missed:** The particle gate took the rate and the life of an effect from `Native/ModuleData/particle_systems*.xml`. The files parse and the ids match, but the game loads `Native/AssetPackages/particles.tpac`, and there the same effect has eight emitters where the XML has one. The one scene whose right number was known sets both values itself, so the wrong source did not show.

**Prevent:** Compare one thing that both sources describe, such as a count of parts, before the first rule. Count only what can be read exactly, and print how much is not counted. Test on a thing that uses the source, not only on the one that started the job.

**Source:** [rca-particle-budget-gate-2026-12-03.md](../rca-particle-budget-gate-2026-12-03.md), #738.

### A probe fixes what it does not measure, and reads a value after its last writer (2026-12-03)

**Why missed:** The level probe showed each distance version of a model by a bias on top of the entity's own level, and computed that level from the distance. It also read the level masks as a package stores them, although the engine fills holes after the load. A model that had lost a version still showed as complete.

**Prevent:** Before a probe judges a value, list every writer between the file and the place where it is read, and write the test data as it is after the last one. Take the other inputs out with a call that holds them, not with arithmetic that predicts them.

**Source:** [rca-mesh-probe-levels-2026-12-03.md](../rca-mesh-probe-levels-2026-12-03.md), #1676.

### A value that is set some frames before it is used has other writers in between (2026-12-03)

**Why missed:** The map tour set the camera's tilt and zoom and then let the camera fly for seconds. The engine lines were read for the moment of the call. During the flight the engine raises both when a hill is in the way and never takes them back, so most places would have been measured from a wrong view. The same day the level probe had the same fault with a distance level.

**Prevent:** For each value that a tool sets and uses later, list who writes it in the frames between. Take the way out of it (a jump, a lock, a limit of 0), and print the value that was there when the measurement ran. The fake of the engine must be able to arrive wrong.

**Source:** [rca-map-tour-2026-12-03.md](../rca-map-tour-2026-12-03.md), #1709; [rca-mesh-probe-levels-2026-12-03.md](../rca-mesh-probe-levels-2026-12-03.md), #1676.

### A build change for Visual Studio is proved with Rebuild All too, not only with Build (2026-12-03)

**Why missed:** The fix for F5 (#1710) made `Main/TAOM.csproj` build `TAOM.Client` from inside its own build. It was proved with `devenv.com /Build` in four cases and never with `/Rebuild`. MSBuild runs a target once per project and set of global properties in one session, and Visual Studio builds a whole solution in one session. In Rebuild All the client's own turn came second: its clean deleted `TAOM.Client.dll`, and its build was skipped as already done. `TAOM.Tests` then failed with CS0006. A Build has no clean, so it passed.

**Prevent:** When a project builds another project that the solution builds too, give the inner `<MSBuild>` call a global property of its own. Do this only when the inner project references the outer one: the property also ends the protection against two builds in one `obj` folder, and that reference makes the second build wait. Run `devenv.com TAOM.sln /Rebuild "Debug|x64"`, `/Build`, and `/Build ... /Project Main\TAOM.csproj` before the commit, with `BANNERLORD_OVERRIDE_DIR` on a copy of the game folder made of links. Link only what the build reads: `bin`, and `Native`, `SandBox`, `SandBoxCore`, `CustomBattle`, `StoryMode` and `Coop` under `Modules`. `Modules` itself and each module that a project deploys (`TAOM`, `TAOM.Dependencies`, `TAOM.CoopCompat`, the four of `Stubs/`) must be real folders, because a deploy writes through a link into the live game. The override is ignored in silence when `bin/Win64_Shipping_Client/Bannerlord.exe` is missing there, and the build then deploys into the live game: look at the deploy path in the output. The project builds of `dotnet` never set `BuildingInsideVisualStudio`, so no agent build reaches such a target.

**Source:** f14e5ceff (#1710), `BuildClientAfterVisualStudioDeploy` in `Main/TAOM.csproj`.

### A Windows program's slash flags need MSYS_NO_PATHCONV in Git Bash (2026-12-03)

**Why missed:** `tools/translation_status.sh` counted translation runs with `tasklist /FO CSV /V 2>/dev/null`. Git Bash turned `/FO` into a path inside its own install folder, `tasklist` stopped with an error, the redirect hid it, and the count was 0 at every run. With the flag repaired it still found nothing, because `tasklist /V` shows a window title (`N/A` for a background run), not a command line.

**Prevent:** In Git Bash, put `MSYS_NO_PATHCONV=1` before a Windows program that takes `/` flags. Never turn a failed query into a count: keep its stderr visible and print "unknown" for an answer that is not a number, as the entry "A fail-open guard whose failure mode is silence reads as all clear" asks. To find a process by its script, read `Win32_Process.CommandLine` through `Get-CimInstance` with `$ErrorActionPreference = "Stop"`, because its errors do not stop the pipeline by themselves.

**Source:** #1729, `tools/translation_status.sh`, `tools/tests/test_translation_status.py`; [external-repo-adoption.md](../../ai-includes/external-repo-adoption.md) records the same rewrite for `git sparse-checkout`.

### A retry is for a step that failed; a verdict waits for a person (#1736, 2026-12-04)

**Why missed:** The review refresh retried every stop on the next scheduled night, three attempts at most. Three of its stops are judgements: a CRITICAL or HIGH in the second critic pass, a `worse` replay and a disputed finding. A retry asked the same models again, so one sample without the HIGH let the change through, and the stop text never reaches the pull request. The fix of the blind reviews made the first critics resumable and left the other verdicts as they were; no test resumed after a judgement.

**Prevent:** Give a judgement its own stop type that spends the attempts and tells a person, and keep a short note of it for what is published later. Keep the answers of a pass that stopped halfway for the same input, so that a retry never re-asks an answer that was given. Test the attempt after each stop, not only the stop.

A hold that another clock can outlast is no hold. The first fix held a verdict through the attempt counter only, and the cool-down between scheduled runs discarded the waiting run after 7 days; its test resumed on the next day. Keep the hold in the state until a person ends it, and test the next scheduled run after every wait the schedule knows. Give the person the way out: a stop that the documented command only repeats is a dead end. Key a kept answer on the whole question (the input, the prompt and the model), not on the part that changed last time.

**Source:** [rca-review-refresh-v2-2026-12-04.md](../rca-review-refresh-v2-2026-12-04.md) findings 1, 4, 5 and 9; second round 15, 17, 18 and 22.

### A parser of model output is tested on every form a model writes, and voids a look-alike (#1736, 2026-12-04)

**Why missed:** `review_quote_check.py` read only a bare `QUOTE` line, while the brief that asks for the quotes shows them in backticks in a list. A made-up quote in that form was skipped, and the answer passed as "no QUOTE lines". The dispute stop needed the exact heading `## Disputed`, and a `Replay:` claim in a list item survived the strip. Each test used the form of the prompt.

**Prevent:** Test a parser of model output on the forms a model writes: a list item, bold, backticks, a table cell, a heading with one more word. Read the forms you expect, and make any other line that looks like the item a failure, never a skip. A short token proves nothing: set a floor on what a quote must hold. Run the look-alike check on the line with its bold and code marks removed: the first fix tested it on plain text, and a bold `QUOTE:` or a path in backticks still passed as no quote.

**Source:** [rca-review-refresh-v2-2026-12-04.md](../rca-review-refresh-v2-2026-12-04.md) findings 2 and 6; second round 16, 19, 25 and 28.

### A size-keeping copy is measured against the server's per-file limit, not only the zip budget (#1757, 2026-12-05)

**Why missed:** The trimmed crash dump keeps the dump's length and blanks most of it, so it zips to almost nothing and passed every zip budget check. The report summary still names its raw length, and the report worker refuses a summary that names a file over 2,000,000,000 bytes, so the whole report would fail. The co-op tools raised their raw limit to 4 GB beside a `LogZipBuilder.MaxDumpBytes` of 2,000,000,000 in the same project, and the launcher had no raw limit. The limit lives in a third repository, and each review run saw only one end of the contract.

**Prevent:** When a client sends to a server of another repository, hold each server limit as a named client constant with a test that pins the number and names the server file and line. Check a transform that keeps the file length against the raw limits, not the compressed ones. When the same tool lives in two places (here the minidump trimmer in the launcher and the co-op tools), check the limits around both copies as well as the code; see "A tool kept in two places drifts" above.

**Source:** [rca-player-crash-files-2026-12-05.md](../rca-player-crash-files-2026-12-05.md) finding 1.

### Clean every channel by which player text leaves the PC (#1757, 2026-12-05)

**Why missed:** The crash report cleaner was written for file contents in UTF-8. Blind reviews then found five more ways for a user name or a password to leave the PC: UTF-16 files, file and zip entry names, the player's own note, a password cut in half by the log truncation, and passwords in quoted, escaped or CDATA form. Each round found one more channel because no list of channels existed.

**Prevent:** Before you write a cleaner, list every channel that leaves the PC: file contents in each encoding, file and archive entry names, summary and metadata fields, free text the player types, and any truncation or excerpt. Clean before you truncate. Write one test per channel with the same private value, and state in the player-facing text what stays uncleaned (here, the dump).

**Source:** [rca-player-crash-files-2026-12-05.md](../rca-player-crash-files-2026-12-05.md) findings B3 to B7.

### A skill body shown from earlier in the session is a copy: read its SKILL.md on disk before you follow a phase (#1759, 2026-12-04)

In a long session the outside-team skill's body came back in context as the copy from its first use, hours earlier. Trunk had since changed its build phase to name `tools/apply_model_report.py`, which keeps each file's line ends. I followed the copy and wrote my own apply wrapper. It turned each file to LF, ran `git apply`, and turned every LF into CRLF; but under this repository's `core.autocrlf=true`, `git apply` had already written CRLF (a scratch repository shows it also writes CRLF into an LF file that no `.gitattributes` rule pins), so four test files came out with `\r\r\n` on every line.

- **Why missed:** the copy in context looked current, and nothing in it says which version of the file it was taken from.
- **Prevent:** before a phase of a skill invoked earlier in the session, read its `SKILL.md` on disk in the checkout you work in, and use the tool it names before you write one. After any apply, run `file` on each changed path: `CR` in the output means doubled line ends.
- **Acts:** advisory: no hook compares a skill body in context with the file on disk. A hook that names the skills trunk changed since the session invoked them would make it act.
- **Source:** #1759 build (2026-12-04); the four files were repaired before any test ran.

### A cleanup tool stops on an ambiguous "not found"; it never reads one as "already gone" (#1761, 2026-12-05)

**Why missed:** `fetch_crash_report.py --done` read every 404 from `DELETE /crash/<code>` as "deleted before or expired" and went on to close the issue and delete the local copy. The worker also answers 404 to a login that may not read the report, to its address limiter and to a failed GitHub check, because the download route folds every refusal into one answer so that it never tells which codes exist. The worker tests' fakes never fail (no limiter, a GitHub that always answers), so no test could show it. The repository that a retry needed lived only in the record the DELETE removed. Both are repeats: "A destructive repair deletes only on positive proof" in `state-lifecycle-save.md`, and "Give state back to the engine before you delete the record that remembers it" in `adapters-taleworlds-api.md`.

**Prevent:** Before a destructive step rests on a "not found", list every server path that gives that answer, and give the fakes each one. A route that deletes answers "could not check" (503) apart from "denied" (404), even when the read route may not. Print the key that a retry needs before the first step that can fail after the server deleted.

**Source:** [rca-crash-cleanup-2026-12-05.md](../rca-crash-cleanup-2026-12-05.md) findings 1 and 2.

### A deploy that a test host blocks leaves the module broken, not unchanged (#1689, 2026-12-05)

**Why missed:** The game-run skill said to check for a `testhost.net472.exe` before `build.ps1`. The check showed two hosts of other sessions, and the deploy ran anyway on the belief that a failed deploy changes nothing. The copy task deletes the old files first, so it stopped on `Bannerlord.ButterLib.dll` with `0Harmony.dll` already gone. PERF met the same break on 2026-12-04, hidden by a pipe that dropped the build's exit code.

**Prevent:** A test host is a stop, not a note: wait until none runs, then deploy. Read the build's own exit code and check that `0Harmony.dll` exists before a game starts. Hold the `game` claim while the deploy is broken, so no other session starts on it.

**Source:** [unattended-game-runs.md](../../reference/unattended-game-runs.md) "A failed deploy breaks the module"; the `/game-run` skill, Phase 3.
