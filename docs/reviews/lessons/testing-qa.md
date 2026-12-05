# Lessons, Testing & QA

> Category file of the master lessons record, index + house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new Testing & QA lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### When behaviour lives across the native boundary, budget for a log line before you budget for tests
The mumakil crew platform shipped with 15 green gates and a clean review, and did not work at all: every archer fell 9 m to the ground. The gates were not wrong and there is no gap to close in them, because every one reasons about the prefab's geometry and the geometry was correct the whole time. The failure was in what the ENGINE did with a correct prefab, which no managed test can reach. What made two days of diagnosis tractable was one log line carrying per-seat `action/max/re/tp/dz`, which turned "they look stuck" into "dz is constant at 1.04 m, so they are standing on something solid and the teleport count is irrelevant". Two throwaway probes each settled a question that was unanswerable from managed code: one proved `Agent.Frame` carries no scale of its own, another proved the platform sits at its skeleton's rest height, and both were deleted once they had answered.
- **Why missed:** test coverage was read as readiness. ADR-008 marks entry points untested-by-design and the platform is one, so the gates clustered where they could run, which is the data.
- **Prevent:** for a feature whose behaviour is decided on the native side, write the diagnostic surface as a deliverable, not as debugging scaffolding: per-unit state, sampled on a clock, behind the existing MCM toggle. Ask of each field what wrong value it would show, and if the answer is "none", it is the wrong field. A probe that answers one native question permanently is worth a rebuild; delete it when it has answered.
- **Source:** docs/reviews/rca-mumakil-navmesh-2026-09-22.md, "Why the tests could not catch any of it" (#627)

### A data gate must enumerate from the authority the FEATURE is gated on, not from the collection the code happens to use
A feature needed "the troops culture X fields". Two expressions of that existed and read as synonyms in English: `VolunteerRecruitmentService.CultureMap[X]` (what X recruits, and already the predicate `OnSettlementConquered` gates conversion on) and `troop.Culture == X` (what is tagged X in troop XML). They agree for 18 of 22 cultures and disagree exactly where TAOM deliberately has one culture field another's line. The code indexed by tag, so Lothlorien resolved to its only culture-tagged non-hero Soldier, `gear_practice_dummy_lothlorien`, and a conversion re-manned an entire captured city with Practice Dummies; Khand resolved to six guards and arena dummies. The coverage gate written in the same sitting seeded its candidate list from the cultures present in `troops_*.xml`, so the four broken cultures never entered the loop: it ran 22 cultures' worth of assertions, passed, and proved nothing about any culture that was wrong.
- **Why missed:** the gate inherited the code's premise. Both were written by the same author in the same sitting from the same mental model ("a culture's troops live in `troops_<culture>.xml`"), so the test exercised the assumption against itself. A green result that carries no information is indistinguishable from one that does, and it was read as coverage. The tell available on day one: the feature's own admission gate already used a *different* predicate two call frames away, in the file the feature was being added to.
- **Prevent:** when a feature is gated on predicate P ("may this happen at all"), the test proving the feature works must enumerate its subjects from P, and from a different source than the code under test derives its own working set. If the gate and the code read the same collection, the gate is a tautology, so say so in the test's doc comment or change the source. Pair it with a floor assertion on the enumerated count (`Assert.IsTrue(targets.Count >= 20)`) so a predicate that starts returning nothing fails loudly instead of passing vacuously. Sibling instance in the same changeset: `lint_docs.py`'s `config_drift: 0` was read as config coverage, while that check only reads fenced json blocks and the doc in question used a markdown table, so it had never looked at the file at all.
- **Source:** docs/reviews/rca-garrison-culture-swap-2026-09-21.md findings 1, 2 and 6 (#632)

### A gate names the thing it protects, never the feature that motivated it, or the next clone is exempt by name
`HowdahCrewLookupBanTests` exists because `MBObjectManager.GetObject<T>` takes an exact-type path for a sealed T, and Custom Battle registers troops as `BasicCharacterObject` while the campaign registers `CharacterObject`, so asking for the sealed type silently spawns no crew in the mode the smoke runs in. That is a fact about the MODE. The test filtered its violations with `v.Contains("Howdah")`. When the feature was cloned for another creature, the clone was exempt from the ban by name: the test kept passing and was structurally incapable of seeing the new code. The same error in user-facing text made an MCM toggle describe one of the two features it gates.
- **Why missed:** the filter was written while looking at the one file that had the bug, and the feature name was the obvious way to scope it. The rationale in the test's own doc comment never mentions elephants, which is the tell that was available on day one.
- **Prevent:** when scoping any gate (an IL scan filter, an allowlist, a path glob, a settings label), read the sentence that explains WHY the gate exists. If that sentence does not name the creature, the feature or the file, the scope must not either. Related: a test's selector must be the RUNTIME's selector, or the difference must itself be asserted. `MumakilPlatformTests` selected crew frames by XML tag while the spawner selects seats by script type; they agreed on the day they were written, and a ninth entity with the script and no tag would have received a live archer while passing every test in the file. One `CollectionAssert.AreEqual` between the two sets closes it.
- **Source:** docs/reviews/rca-mumakil-platform-2026-09-20.md findings 10, 11 and 12 (#627 phase 2)

### The NaN-polarity sweep must include the ENTRY POINT's tick, not only services and pure helpers
A deep-review Data Flow agent ran an explicit NaN-polarity audit over a new feature and enumerated twelve gates in the pure service plus four in the scheduler, all correct. It never opened the `MissionLogic`, where `_timeSinceStart += dt` sat above `if (_timeSinceStart < WarmupSeconds) return;`. A NaN `dt` is absorbing, so one poisoned frame disables the warm-up gate for the whole mission, and `NaN < x` is false so the inverted comparison admits it. Codex found it in a six-file read; the internal pass missed it because its scope was "the pure layer", and `dt` lives one layer up.
- **Why missed:** the reviewer scoped the sweep to where the arithmetic lives, which is where NaN feels like it matters. But `dt` is the single most obviously engine-sourced float in any `MissionBehavior` or `MissionLogic`, and entry points are exactly where reviewers relax because ADR-008 marks them untested-by-design. Untested is not unexamined.
- **Prevent:** the NaN sweep enumerates every float that ENTERS the changeset from the engine, starting at the outermost boundary: `OnMissionTick(float dt)`, `OnTick(float dt)`, tick handlers, and any `CurrentTime`/position/velocity read, before moving inward to the services. Accumulators get the finiteness check at the accumulation site, because NaN is absorbing and one bad frame is permanent. Write the gate that reads the accumulator as a positive requirement as well, so the two guards are independent.
- **Source:** docs/reviews/rca-dread-aura-2026-08-13.md finding C4 (Codex, P2); fourth instance of the class in `.claude/rules/csharp-architecture.md` "Engine-Float Decision Gates".

### "Tested indirectly" is not coverage: name the test FILE per class, or call the class uncovered
A deep-review Completeness agent rated `DreadSourceTracker` "80%+ tested indirectly" because its collaborators (`DreadRegistry`, `DreadAuraService`) were each fully tested, and passed the feature as complete. The class had zero direct tests, and it was where two of the review's three real defects lived. Coverage of what a class CALLS says nothing about the branching, dedup and seeding logic inside it.
- **Why missed:** the agent prompt asks "verify a corresponding test file exists" but does not forbid crediting collaborator coverage, so a plausible-sounding rating satisfied the check. The reviewer also let a boundary/entry-point classification do too much work: `DreadSourceTracker` sits in `Hooks/` but is not thin, and ADR-008's entry-point N/A carve-out does not reach it.
- **Prevent:** for each non-entry-point class in a changeset, the completeness pass must name the specific test file, or report the class as uncovered. "Indirectly", "via", "exercised by" are not answers. Being in a `Hooks/` folder is not the test for entry-point status; having no branching logic is. **Corollary for engine claims in comments:** `evidence-over-claims.md` applies to code comments, not only to user-facing summaries. A comment asserting engine behaviour ("this would NRE") is a claim owed a decompiled body; DreadAura shipped one written from a subagent's summary, and it was wrong (the engine null-checks and no-ops).
- **Source:** docs/reviews/rca-dread-aura-2026-08-13.md findings 4 and 8.

### If you didn't watch the test fail, mutate the code until it does
TDD's RED step is not ceremony; it is the only evidence that a test *can* fail, and therefore that a green run means anything. Writing the tests first but running them for the first time *after* the implementation lands (the natural rhythm when batching file writes) skips it silently: you get "48 passed" and no idea whether any of those 48 would notice the feature being deleted. A test that cannot fail is indistinguishable from a test that passes.
- **Why missed:** PrisonerRecruitment (2026-07-16). Tests were authored before the implementation (satisfying the letter of test-first) but both were written before anything was executed, so RED was never observed. The suite went green on the first run and the gap was invisible; it surfaced only because the author flagged it against their own work.
- **Prevent:** run the suite once before the implementation exists, even if it just fails to compile. If that ordering has already been lost, recover the evidence with **mutation testing**: disable each load-bearing rule in turn (`if (false && …)`) and confirm the expected tests fail, and that the COUNT matches what that rule owns. On PrisonerRecruitment: disabling the same-culture rule failed exactly 3 tests, removing the Neutral guard exactly 2; that, not the green run, is what proved the tests real. Cheap (two edits + two filtered runs) and it also pins which test owns which behavior. Corollary for derived/scanning tests: add a floor assertion on the scan count (`Assert.IsTrue(found >= 8)`) so a regex matching nothing fails instead of vacuously passing every row.
- **Source:** docs/reviews/rca-prisoner-recruitment-2026-07-16.md finding 4
- **Recurrence (2026-10-08):** the skeleton-buffer tests were written first but never run RED; two mutations there,
  and two in the nameplate cull, recovered the evidence (`docs/reviews/rca-yotthani-adoption-2026-10-08.md` finding 9).

### A warm-cache pass is not proof the cold path works, validate render/compile/deployment fixes cold
A shader-precompile / render / battle-load fix that "completes fine in-game" may be riding a WARM cache that short-circuits the very path the fix targets. The ShaderPrecompilation 1.4.7 fix (#336) completed the all-characters battle in 20s on a warm shader cache, so fast it settled *before* the deployment phase could matter, meaning the force-finish path (the item's specific hang fix) never actually fired. A cold run (the prior attempt) had hung on that same item. A fast green run nearly read as full validation; only the per-item log detail (no seed line, no force-finish line, 20s vs the earlier multi-hour hang) exposed that the targeted path was skipped.
- **Why missed:** "it completed, all items green" is a strong success signal and easy to over-trust. The structural fixes (NRE guard) ARE proven regardless of cache (they fire on the first tick); but the *duration-dependent* path (deployment-view hang) only manifests when the item takes long enough to reach it, which a warm cache prevents.
- **Prevent:** for a fix whose trigger is a slow/cold operation (shader compile, cold scene load, deployment wait), confirm the fix's own log signature actually fired (`force-finished deployment`, `seeded …`), not just that the walk completed. If it didn't fire, the path is unexercised, clear the cache (delete the shader `.sack` / cache dir) and re-run to force cold, or state explicitly that the path remains unvalidated.
- **Source:** docs/reviews/rca-shader-precompile-1.4.7-2026-07-11.md (#336; warm-cache masked the force-finish path)

### Write engine-float decision gates as positive requirements, NaN must FAIL the gate
`FiniteFloatValidator` on config floats does NOT protect runtime ENGINE inputs (momentum, velocity, resistance handed to a GameModel per hit). An inverted early-exit guard like `if (momentumRemaining <= 0f) return false;` lets NaN through (every NaN comparison is false) so garbage input takes the ACTIVE branch. Write the gate as the positive requirement (`!(momentumRemaining > 0f)` / `momentumRemaining > 0f` required to proceed), or explicitly `float.IsNaN(...) → fall through to base`. For owned-verdict services (bool? patterns), NaN inputs should return null (defer to vanilla), never an owned true/false computed from garbage. Add a NaN unit test per gate.
- **Why missed:** 4th instance of the NaN-gate class (Career cooldown #31, EditorCacheRebuild #38, CS_Road 2026-05-13, CombatMechanics 2026-07-02). The rule lived in "Config Providers MUST Validate", scoped to config/MCM/editor fields, all of which WERE covered; the engine-runtime-input side had no rule, so `ShouldForceSliceThrough`'s `<= 0f` guard and `ChargeKnockdownService`'s NaN-to-owned-false both shipped to review. Caught only because the spec-conformance agent's prompt carried an explicit "NaN polarity on every gate" audit criterion.
- **Prevent:** when writing any per-hit/per-tick decision on an engine-sourced float, check the comparison's polarity against NaN before moving on; include the NaN-polarity audit line in review prompts for math-heavy features.
- **Source:** docs/reviews/rca-combat-mechanics-2026-07-02.md (findings 3+4).

### Changing a weighted recruitment pool breaks tests that stub `_random.Next(<hardcoded total>)`
`VolunteerRecruitmentService.PickWeighted` rolls `_random.Next(totalWeight)` where `totalWeight` is the SUM of the pool's weights. Tests stub a specific `_random.Next(N).Returns(roll)` for the pool's *current* total N. Add/remove a troop or change a weight and N changes; the stub no longer matches, NSubstitute returns the default `0`, and `PickWeighted` returns the FIRST troop, so every "top bucket / max roll" test silently fails by returning the lowest troop.
- **Why missed:** surfaced TWICE in one session. (1) Adding `harad_mumakil_rider` to `clan_aserai_1` (total 11→12) broke `GetVolunteerTroopId_ClanAserai1_TopBucket_RollsElephantRider` (stubbed `Next(11)`) → it returned `harad_levy`. (2) A *committed* `// TEMP-SPIDER-TEST: weight 1 -> 40` (`VolunteerRecruitmentService.cs:617/656`, comment literally said "REVERT before commit") had already bumped the Dol Guldur pool total, leaving 9 Dol Guldur `*_MaxRoll_*` tests red on the branch (all returning `dg_goblin_slave`, the first troop), a pre-existing red suite that masks whether new work regressed.
- **Prevent:** when you edit any `AddClan(...)` / `CultureMap[...]` pool, grep the test file for `Next(` against that pool and update the total + cumulative breaks (prefer tests that derive the total from the pool, not hardcode it). Never commit a `TEMP-*` debug weight, grep for `TEMP-` before a recruitment commit. A red baseline suite hides regressions: if a test was already failing at HEAD, prove the new change didn't *change which* tests fail (stash the change, diff the failure set) before calling it "pre-existing."
- **Source:** docs/reviews/rca-mumakil-2026-06-29.md (Mûmakil Phase 1).

### Mock the lowest-level inputs, never the derived predicate your code depends on
CaravanTrade's `AllowWartimeTrade` called `IAlignmentService.AreEnemyAlignments(a,b)`; its tests stubbed `_alignment.AreEnemyAlignments("gondor","rohan").Returns(false)`. That validated the *assumed* contract, not the shipped implementation, which inverts Neutral (treats it as everyone's enemy). The suite was green while the feature's default policy silently blocked all Neutral-faction trade.
- **Why missed:** mocking the exact predicate under test turns the test into a tautology ("if the service returns X, my code does Y") that can never catch a wrong X. The real logic (`GetKingdomSide` → Free/Evil/Neutral branch) never ran.
- **Prevent:** mock the *inputs* one level below the decision you're testing (here `GetKingdomSide` returning `FactionSide.Neutral/Free/Evil`), so the real branching logic executes. Reserve mocking a high-level predicate for when that predicate is genuinely an external boundary you don't own. Regression cases to always include for an alignment-gated feature: same-side, opposite-side, Neutral-on-each-side. Sibling: Adapters & TaleWorlds API "Before reusing a shared TAOM decision service…".
- **Source:** docs/reviews/rca-caravan-trade-2026-07-04.md

### Never silently defer a HIGH/P1 review finding
When `/deep-review` or `/codex:review` flags a finding HIGH (or P1), the only allowed responses are: (1) fix it before commit, (2) open a GitHub issue tracking the known defect and add a commit trailer `Deferred: <issue-link> — <one-line reason>`, or (3) record a "Known limitation:" bullet in the CHANGELOG. Silently dismissing a HIGH finding on technical grounds without recording the decision anywhere is forbidden. When extending a system from single-source to multi-source, re-validate every "there can only be one" assumption, what was safe for 1 writer may not be safe for N.
- **Why missed:** In the Career AoE extension session, deep-review Agent 5 (Data Flow) flagged an ally-buff overwrite as HIGH and Codex independently rated the same bug P2; two reviewers, two signals, both reasoned away as "only matters when companions get abilities." The bug was actually present in single-player too (any two archetype activations on the same troop).
- **Prevent:** Default is fix. If tempted to dismiss with "only matters when X", write down X and verify it is TRULY the only path before deferring, and if you defer, document it (issue + trailer or CHANGELOG bullet).
- **Source:** memory/feedback_dont_defer_high_review_findings.md

### Run `/deep-review` + `/review-codex` BEFORE the closing commit, not after
For any C# feature change touching ≥2 files (or any feature module), run `/verify` → `/deep-review` → fix → `/review-codex` → fix → RCA **before** the closing commit + push. The mandatory completion workflow in CLAUDE.md is a hard gate, not a risk-proportionate suggestion. "Additive + fully tested + validator-clean" is NOT a license to commit first and review after. Open the GitHub issue when STARTING the work (so it exists before the commit); the pre-commit hook enforces CHANGELOG, not issue creation.
- **Why missed:** 2026-06-07, cultural-feats Wave 1 (24 additive feats, 3091/0/2 tests, validator-clean) was committed + pushed (bf9226f, ce07ebe) before either review ran (the low perceived risk implicitly justified the skip. The user caught it by asking "did we do a deep review and codex review?". The retroactive reviews found a MED: production feat metadata (EffectBonus sign, IsPositive, AdditionType) for the 24 feats was unpinned by any test) a flipped `+0.15f` vs `-0.15f` on a cost-reduction feat would invert the feat and pass every existing test. Proof that "additive + tested" can still carry a test-invisible correctness bug. Repeat offender (`rca-crash-report-2026-05-25.md`).
- **Prevent:** Treat the thought "this is additive/trivial/well-tested, I'll just commit and review after" as the exact trigger to stop and run the reviews first.
- **Source:** memory/feedback_review_before_commit_not_after.md, docs/reviews/rca-cultural-feats-wave1-2026-06-07.md, docs/reviews/rca-crash-report-2026-05-25.md

### A test must be able to fail, ban vacuous assertions
A test that cannot fail is worse than no test: it reads as coverage while proving nothing. Before a test ships, ask "what change would make this assertion fail?", if the answer is "nothing," it's vacuous. Banned patterns: `assertTrue(x or True)` / `assertTrue(x or 1)` (unconditionally true regardless of `x`); `assert value != <one of many>` when the claim is `value == <specific>`; an assertion that holds in EVERY branch the test can take; and "the path is exercised" comments on code paths that aren't actually reached. Every assertion must name the SPECIFIC expected value (`== "HIGH"`, `== "perm-star-wildcard"`), not a weak inequality, when the spec is specific.
- **Why missed:** All three patterns shipped in the SkillSpector test suite and were caught by `/deep-review` (2026-06-22). `test_audit_allow_suppresses_a_line` shipped `assertTrue(res.suppressed or True)` plus a comment claiming a suppression path the production code didn't implement (a vacuous assertion masking a real impl gap (rated HIGH). `test_external_fires_full_severity` asserted `severity != "INFO"`) would pass if every HIGH rule silently degraded to MED; the claim was "full severity," so it must anchor to `any(severity == "HIGH")`. `test_empty_file_list_does_not_crash` asserted only "no CRITICAL", trivially true whether yara was present (empty findings) or absent (one INFO).
- **Prevent:** Delete `or True` / `or 1` guards on sight. When a test branches on environment (dep present/absent), assert the exact rule + severity in EACH branch. Pair with TDD, a test you can't make fail by breaking the code isn't testing the code.
- **Source:** memory/feedback_no_vacuous_test_assertions.md, docs/reviews/rca-skillspector-2026-06-22.md

### Test every populated `(case, branch-condition)` cell of a dispatcher, not just one axis
When a service method dispatches by switching on a value (enum, culture id, kingdom id, occupation) and each arm contains a cascade of per-condition `HasFeat` / `TryGet` / lookup checks, enumerate every populated `(case, branch-condition)` cell BEFORE writing tests and write exactly one dispatch test per cell. Per-axis coverage ("tests exist for each occupation" AND "tests exist for each culture") is necessary but not sufficient, the dispatcher is a cross-product. Name BOTH axes in the test name: `Method_IsengardArtisan_AddsOne`, not `Method_Artisan_AddsOne` or `Method_Isengard_BranchTaken`.
- **Why missed:** Codex review 2026-05-31, cultural-feats per-occupation refactor. `CulturalFeatsService.ApplyNotableCountFeat` switches on `NotableOccupationKind` (Merchant/Artisan/GangLeader/RuralNotable/Headman/Other) with per-culture `if (culture.HasFeat(X))` checks inside each arm. Tests existed for each occupation axis and each culture axis, but the `(Dol Guldur × Artisan)` cell (a real `if (culture.HasFeat(DolGuldurNotableCountTownArtisanFeat))` branch) had no dedicated test. Codex caught it (HIGH); all 5 deep-review agents missed it because each verified one axis at a time.
- **Prevent:** Before writing dispatcher tests, list every populated `(case, branch-condition)` cell and write one test per cell. The Completeness agent's "tests exist for each enum value" and the Data Flow agent's "is the branch reachable?" are each necessary-not-sufficient; per-cell coverage is the contract. Sibling: `.claude/rules/tests.md` "Skip-Guard Exhaustion".
- **Source:** memory/feedback_per_branch_dispatch_test_enumeration.md, docs/reviews/rca-cultural-feats-per-occupation-2026-05-31.md

### A copied config provider inherits the code but not the tests, add `*ConfigProviderTests` in the same PR
Every `*ConfigProvider` with a `Validate(...)` method must ship a `*ConfigProviderTests` in the same PR, one test per validation rule (each semantically-invalid-but-parseable value reverts to default + warns) plus missing-file / malformed-JSON / empty-object / cache cases. Mirror `RecruitmentAlignmentConfigProviderTests`. The "Config Providers MUST Validate" architecture rule's *Test requirement* applies to the provider, not the service.
- **Why missed:** AlignmentDesertion deep-review (2026-06-27). TDD drove the *service* (RED→GREEN, 18 tests) and the config provider was copied wholesale from `RecruitmentAlignmentConfigProvider` (so it "looked done" and its dedicated test class was skipped. The Completeness agent verified "service tests exist" and passed the feature; only the Data Flow agent caught the missing `AlignmentDesertionConfigProviderTests` (the `Rate` validator) above-1/below-0/NaN/Infinity, had zero coverage). Validation code was correct; a future refactor could have silently broken it with no failing test. Fixed in-session (12 tests added).
- **Prevent:** When you copy a config provider from a sibling, copy its test class too in the same edit. A `Validate` method with no `*ConfigProviderTests` is an automatic Completeness-agent finding, enumerate from the provider, not from "are there tests for this feature."
- **Source:** docs/reviews/rca-alignment-desertion-2026-06-27.md

### Treat audit/review findings as hypotheses, verify before applying
Audit findings (Phase 1-8 produced 134+) are HYPOTHESES, not verified fixes; net audit-quality rate is ~95%, not 100% (~46 of 79 correct-as-written, ~12 needed deferral, ~1 was actively wrong). Before applying any audit-recommended fix involving object lifetime / reference semantics (e.g. hoist-out-of-loop allocation), threading / lock placement, API substitution (`Remove*` vs `Clear*`), or vanilla Harmony Prefix-skip safety gates, verify the underlying assumption by tracing the actual call path or decompiling the relevant TaleWorlds method.
- **Why missed:** Phase 9b #169 (Custom Widgets allocation hoist, 2026-05-14). Audit recommended hoisting a per-iteration `SimpleMaterial` allocation out of `PolygonWidget.OnRender`'s edge-thickness loop (~17k allocs/sec saved). Autonomous investigation found TaleWorlds' `TwoDimensionDrawData` holds `SimpleMaterial` BY REFERENCE, queued draws read CURRENT values at end-of-frame in `DrawTo`, so sharing one material and mutating per-iter makes every queued draw pick up the last iteration's color/alpha → visual corruption. The audit's "obvious" fix would have broken rendering; closed with a `SimpleMaterial`-pool-with-cache-key design instead.
- **Prevent:** For a perf finding that LOOKS obvious ("hoist this allocation, share this object"), trace the consumer downstream first, reference semantics on engine-side `Data` types aren't visible from the producer side. For "should use X API" findings, verify X exists via `ilspycmd` against the installed DLL (several Codex suggestions cite v1.4 APIs absent in v1.3.15). For threading/lock concerns, check the engine actually fires off-thread (Gauntlet widgets are single-threaded for TAOM patches).
- **Second instance, worse retention window (2026-08-03):** a field report asked to cache the `new Equipment{…}` allocated per call in `CharacterTableauService.UpdateMount` (~17 allocations per inventory-screen open; the reporter classified it "Info"/"Trivial"). Decompiling the installed v1.4.7 `TaleWorlds.MountAndBlade.View.AgentVisuals` refuted it: it stores `private AgentVisualsData _data`, `AgentVisualsData.Equipment(e)` assigns the reference (`EquipmentData = equipment`), and `_data.EquipmentData` is dereferenced across ~30 sites in the class (mesh building, skin generation, and the equipment-diff in its refresh path) for the object's **whole lifetime**, not merely until end-of-frame as in the `TwoDimensionDrawData` case above. `UpdateMount` also deliberately keeps `oldMountVisuals` alive for 3 frames (`_mountVisualLoadingCounter = 3`) for the cross-fade, so a shared cached instance would retroactively mutate a LIVE visual. **REJECTED, deliberately, not overlooked:** per `.claude/rules/simplicity-criterion.md` a tiny win plus aliasing mutable state into engine-retained objects is a Reject, and this subsystem has already produced two CTDs (issue #299 save-list tableau; the 2026-07-31 prone-tableau RCA). Recorded here so a future reviewer does not re-propose it; the allocation is still there on purpose.
- **Source:** memory/feedback_audit_findings_not_always_correct.md, docs/audits/phase-9-completion.md; second instance from the Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing), no commit, the code was deliberately left unchanged

### Detection rulesets need a positive firing test per rule + every host config format as a coverage axis
When you author or port a pattern-detection ruleset (regex categories, YARA signatures, AST checks), an untested rule only works by luck. Every rule needs at least one positive firing test (a sample input that MUST match) (non-negotiable for HIGH-severity rules) plus a negative test where false-positives are plausible (the rule must be SILENT on a benign sample). The host surface's config FORMAT VARIATIONS are a mandatory coverage axis you must enumerate, not assume: for Claude-config auditing that means BOTH YAML (skill frontmatter) AND JSON (`settings.json`, `.mcp.json`).
- **Why missed:** The SkillSpector port into `tools/audit_claude_config.py` (2026-06-22 deep-review) shipped a security gap: `agency-wildcard-tools` matched the YAML form (`allowed-tools: ["*"]`) but NOT the JSON `settings.json` form (`"tools": ["*"]`) (the leading quote broke the regex) and `scan_permissions` missed a bare `"*"` allow-grant entirely. A real wildcard grant slipped BOTH scanners because only the YAML form was tested. The same review found 26/36 regex rules + 3/8 AST rules had zero firing test (9 untested were HIGH).
- **Prevent:** One positive firing test per rule, minimum. Enumerate the host config's format variations as test cases (single-quote vs double-quote, attribute order, article insertion in prose patterns). Verify by running the ruleset against a synthetic malicious sample via the tool's loud mode (`--external` for the auditor), asserting per-rule firing, not just "it runs." Prefer a false-positive over a false-negative only when the FP is cheap to triage.
- **Source:** memory/feedback_detection_ruleset_per_rule_test_matrix.md, docs/reviews/rca-skillspector-2026-06-22.md
- **Recurred:** 2026-09-23 (#644, Codex review 130, O2) on a data gate: `CultureRaceConsistencyTests`
  read XSLT races with one regex spelling of `<xsl:attribute name="race">`, so a literal
  `<NPCCharacter race="...">` in a stylesheet, a single-quoted `name` or an `xsl:text` child escaped
  it; Codex proved it by transforming a probe stylesheet in memory. The gate now parses the
  stylesheet (`RacesEmittedByXslt`), fails on a race computed at transform time, and has one probe
  test per construct. Its first cut trimmed the text, the old regex's tolerance carried over, and a
  probe test pinned that as a feature; the engine indexes the name verbatim, so the scan now does
  too. Read a value the way its consumer reads it, not the way it looks tidiest.

### Write an end-to-end XML→calculator→property→guard smoke test for any config-pipeline feature
When a feature gates on a sign / comparison / non-zero check downstream of a config calculator pipeline (XML → mutation → property → guard), the test surface MUST include an end-to-end smoke test that drives the FULL pipeline with a REAL shipped XML choice (not synthetic fixtures) and asserts the side effect (or its absence) at the end. Per-layer unit tests can ALL pass while the composition is broken at the join. Specifically test the gated value: if the guard is `> 0f`, cover a positive, zero, and (if reachable) negative value from the XML.
- **Why missed:** Codex review pass #48 (`docs/reviews/codex-adversarial-career-102-104-postfix-2026-06-02.output.md`), CareerSystem `CooldownReduction`. XML rewrite ✓, calculator (`flat = baseValue + value`) ✓, property default 0 + copy-ctor ✓, `AdjustCooldown` floor math ✓, executor guard `if (template.CooldownReduction > 0f)` ✓; every layer passed its unit tests. But the XML emitted NEGATIVE values, the calculator added them to a 0 base, the resulting `CooldownReduction` was negative, the guard rejected it, and the entire feature was a no-op. Codex #1 (with vanilla decompilation), a 23-agent deep-review fan-out, and a completeness critic ALL validated the layers in isolation and missed the composition bug; Codex pass-2 caught it by grepping `CooldownReduction` in the shipped XML and tracing one value through the chain.
- **Prevent:** For any feature gating downstream of a config pipeline, write at least one end-to-end smoke test consuming a real shipped config entry. When dispatching `/review-codex` or `/deep-review`, the prompt MUST ask the reviewer to trace at least one real XML value through the full pipeline and report the property value at the guard call site, "validate the math on positive inputs" is not enough. TAOM at-risk pipelines: CareerSystem (`Duration`/`Radius`/`CooldownReduction` mutations), CulturalFeats, SpecialResources, RevoltTuning.
- **Source:** memory/feedback_end_to_end_xml_to_guard_smoke_required.md, docs/reviews/codex-adversarial-career-102-104-postfix-2026-06-02.output.md

### A mirror/expected-value table needs a test asserting mirror == production
If a test suite uses a hand-maintained "mirror table" of expected values because the production code that sets those values can't run in the unit-test harness, you MUST also have a test asserting the mirror equals production (e.g. a source-parse). Otherwise the mirror and production drift silently and every behavioral test passes against the (possibly wrong) mirror, not production. Pin the load-bearing fields specifically, for feats that's the SIGN of EffectBonus (a flip inverts the feat), `isPositiveEffect` (encyclopedia color), and `AdditionType` (Add vs AddFactor changes the math).
- **Why missed:** 2026-06-07, cultural-feats Wave 1 (Codex MEDIUM). `CulturalFeatsService` feats are `FeatObject`s whose metadata is set in `TaomCulturalFeats.InitializeAll()` → `FeatObject.Initialize`, which reaches into the TaleWorlds framework and can't run in MSTest. The workaround `CulturalFeatsServiceTests.EnsureFeatsInitialised` reflection-injects FAKE `FeatObject`s from a mirror table of `(field, stringId, effectBonus)` tuples; nothing asserted the mirror matched production `Initialize(...)`. A production sign-flip (`+0.15f` where `-0.15f` was intended) would invert the feat in-game yet pass every dispatch test (they use the correct-valued fake). `RegisterAll_UsesCorrectStringIds` looked like a backstop but despite its name only COUNTS fields, never verifies the ids.
- **Prevent:** When you see fakes/mocks injected from an expected-metadata table instead of the real initializer, ask "what asserts this table matches production?" (if nothing does, that's the gap. The fix used: `TaomCulturalFeatsDefinitionTests.Wave1Feats_ProductionMetadata_MatchesSpec`, a source-parsing test that reads `Main/Features/CulturalFeats/TaomCulturalFeats.cs` and asserts each feat's `Register("id")` binding and `Initialize(...)` `(effectBonus, isPositiveEffect, AdditionType)` against a canonical spec (deliberately brittle to renames). Generalization for the /deep-review Completeness agent: test *presence* is not test *power*) verify a mirror == production test exists (added to AGENTS.md "Bugs Codex typically misses").
- **Source:** memory/feedback_mirror_table_drifts_from_production.md, docs/reviews/rca-cultural-feats-wave1-2026-06-07.md

### Parse the REAL shipped config file in a test, synthetic XML misses schema/consumer mismatches
For any feature driven by bulk-authored config (many entities authored by hand or generator), unit tests that feed the parser synthetic hand-written XML cannot catch the case where the content uses a schema/convention the parser or consumer doesn't support, the synthetic XML always matches the code's assumptions because the same author wrote both. Add an integration test that loads the REAL shipped file and asserts: (1) every authored entity parses into a non-trivial in-memory object (e.g. every `<Choice type="Passive">` yields a non-null `Passive` with a recognized `EffectType`), and (2) every value referenced by the config (enum value, effect type, id) has a live consumer cross-referenced against the GameModels/services that read it.
- **Why missed:** Career party-size RCA 2026-05-29. Two defects shipped and survived the original feature review: (1) 310 career choices were authored in a `<PassiveEffects>` (plural) wrapper with a `value=` attribute, but the parser read only a direct `<PassiveEffect>` child and only `magnitude=` (whole careers across 16 cultures had completely dead passives, yet every unit test passed because they all fed the direct schema; (2) 5 `PassiveEffectType` values (`Ammo`, `HorseChargeDamage`, etc.) were authored in XML with no GameModel/service consumer) the magnitude parsed and cached to a float nothing read. Both are upstream of or invisible to standard deep-review checks: the data-flow enum-coverage trace starts from the *parsed* passive, but the wrapped entries never parsed, so they weren't in the cache to trace.
- **Prevent:** A single real-file integration test would have caught defect #1 immediately (310 null passives) and surfaced #2. Sibling rules: data-flow tracing, enumerate-from-source-of-truth.
- **Source:** memory/feedback_parse_real_config_in_tests.md
### A doc-vs-config consistency check cannot catch a defect present in both
The BannerBearers Completeness agent (2026-07-16) verified all 11 shipped config fields matched the feature doc's Configuration table **field-for-field and value-for-value, and passed** -- while six of the config's culture keys were dead and matched nothing in the game. The doc and the config were consistently wrong together, so cross-checking them proved only that they agreed. The same review's `ShippedBannerBearerConfigTests` validated every banner item **id** against vanilla's `banners.xml` and passed for the same reason: the values were all real; nobody validated the keys.
- **Why missed:** "does the doc match the shipped config?" and "does the shipped config match reality?" feel like the same question and are not. Only the second has teeth. Validating the value side of a map is the reflex; the key side is where the silent failure lives.
- **Prevent:** pin config against the **engine/ModuleData reality**, never against the documentation. For any map keyed on entity ids, ship a test asserting every key resolves against the real entity set at the same time you ship the config. Treat a doc-vs-config test as a drift detector only -- never as correctness evidence.
- **Source:** docs/reviews/rca-banner-bearers-2026-07-16.md (finding 1; "why each agent missed these").
### Never defer a preventive action on "if recurrence happens" for a bug class that fails silently
The 2026-05-23 Rhûn/Gondor RCA correctly diagnosed pool entries referencing nonexistent troop ids, then wrote its own preventive action as *"a script-level check could catch this at PR time (open as follow-up **if recurrence happens**."* It was never built. Two months later the hole was not only still open but wider: the Gondor recruitment JSON added in the interim had no id validation at all. The conditional is the defect) a null `CharacterObject` silently drops a volunteer slot, so nobody ever files the bug report that would trigger the follow-up. The recurrence signal does not exist, so the deferral is permanent.
- **Why missed:** the deferral reads as prudent triage ("don't build tooling for a one-off"), and nothing re-reads closed RCAs looking for unexecuted follow-ups. The trigger condition sounds observable and is not.
- **Prevent:** when a bug's failure mode is *a plausible, working, wrong result* rather than an error, its preventive action must be built in the same session or filed as a real tracked issue with an owner, never gated on recurrence. Apply the test: "what observable event would tell me this happened again?" If the answer is "none, by construction", conditional deferral is equivalent to no prevention. Same shape covered the over-100 percentage group and the C#/JSON drift in the same 2026-07-27 review.
- **Source:** docs/reviews/rca-gondor-recruitment-2026-07-27.md (F2 + "Root cause pattern").
### Verify a new guard RED before accepting it GREEN, a guard never seen failing is not a guard
Three test gates shipped in the 2026-07-27 Gondor review (unfiltered JSON id check, per-group 100% total, C#↔JSON drift). Two of them were authored *after* the defect they guard was already fixed, so they passed on first run and proved nothing. Each was therefore verified by deliberately injecting its failure (a typo'd id into the production JSON, a perturbed weight into the C# pools) confirming the gate named the exact defect, then reverting. The drift guard in particular was self-certifying by construction: it validated a sync written by the same author in the same session.
- **Why missed:** a green new test feels like evidence. It is only evidence that the code is currently in the state the test encodes; it says nothing about whether the test can detect leaving that state. Guards written after the fix never pass through a natural RED phase, which is exactly when TDD would have proven them.
- **Prevent:** for any guard added post-fix (not TDD-first), inject the failure once and read the assertion message before accepting it. Especially when the guard validates work the same author just did.
- **Source:** docs/reviews/rca-gondor-recruitment-2026-07-27.md ("Preventive actions taken").
- **Recurred 2026-10-18 (animation variety, second Codex pass F6 and convergence D1):** the unit test for the
  planted-ankle clamp fix never passed the pelvis x the old bug depended on, so it could not fail with the old
  reference; and the missile early-return fix kept a source-order test green while the compiler allocated a closure at
  method entry (proven from the IL). Both were shown red only after a reviewer built the counterexample. Run a fix's
  test with the fix reverted, on the input the bug needs; a test about allocation reads the compiled body
  (`OnAgentHit_CompiledBody_AllocatesNoClosure`, red before with 2 display classes), and the clamp now has a pure
  `foot_goal_x` helper with no frame-pelvis input plus a source-text test proven to fail with the old reference.
  [rca-animation-variety-2026-10-17.md](../rca-animation-variety-2026-10-17.md) rows 48 and 50.
- **Recurred 2026-10-14 (#792 Codex F2, F3):** the `PartyBase.MainParty` scan (`91f369984`) was never run against the `!= null` guard it followed, and the E25 tests stayed green on a `StartsWith("Waiting")` mutant; both were proved red only after Codex (`dc1c37031`, `d371745c7`).

### When a method returns a report as well as a state change, test the report, not just the mutation
The `taom.add_special_resources` cheat clamped balances correctly in all 8 of its original tests, and still lied about it: the console echo keyed "did a clamp fire?" on the *sign of the request* (`After >= Cap && amount > 0f`) rather than on the unclamped result. A save whose balance predates a lowered cap clamps on a NEGATIVE grant too (550 − 10 → 500, not 540) and reported "(cap 500)" as though nothing happened; the floor-at-0 was never reported at all. Every test asserted the resulting balance and none asserted the message.
- **Why missed:** coverage was measured by *case count* (cap, floor, NaN, unresolved, already-at-cap, all present) rather than by *output surface*. The message was also stranded inside a static console method needing `Campaign.Current`, so "untestable" was accepted instead of being fixed by extracting the pure formatter.
- **Prevent:** enumerate every branch of a user-facing result string and construct the state each one describes, including states the happy path cannot reach (here: a stored balance above a cap lowered after the save was written). If the formatting is stranded in an untestable entry point, extract it to an `internal static` helper (`InternalsVisibleTo("TAOM.Tests")` is already wired in `Main/TAOM.csproj`) rather than accepting the gap. A debug tool that misreports its own effect is worse than one that does nothing.
- **Source:** docs/reviews/rca-specialresources-cheat-2026-07-30.md (F1).

### Pin the engine's reflection contract when the engine's discovery loop is unguarded
`CommandLineFunctionality.CollectCommandLineFunctions` builds every console command with a bare `Delegate.CreateDelegate(typeof(Func<List<string>, string>), method)`, no try/catch. A TAOM method carrying the attribute with the wrong shape throws inside that loop and aborts discovery for *every other command in the same pass*, including vanilla's `campaign.*` cheats. The blast radius of a bad refactor is the whole console, not our one command.
- **Why missed:** nothing in the changeset was wrong, the compatibility agent surfaced it by reading what the engine *does with* the binding rather than stopping at "the attribute exists." Per-file review cannot see this.
- **Prevent:** when binding to an engine mechanism that discovers TAOM members by reflection, add a reflection invariant test asserting the required shape and, where possible, performing the engine's own construction call (`ConsoleCommandBindingTests`). Ask of any reflection-based engine binding: *what happens to everything else if mine is malformed?* Note `Assembly.GetTypes()` throws `ReflectionTypeLoadException` in the test host for UI-dependent types, mirror the engine's `GetTypesSafe()` with a catch that keeps the non-null types.
- **Source:** docs/reviews/rca-specialresources-cheat-2026-07-30.md (F4).

### A guard test must be able to FAIL on the change it claims to guard against

Before committing a test whose comment says "regression guard against X", name the concrete edit that
should turn it red and confirm it would. A test over a hand-maintained literal cannot see a change to
the real thing.
- **Why missed:** `Detect_TaomOwnDefinerBaseIds_AreMutuallyDistinct` asserted `Count == Distinct().Count()`
  over a hardcoded four-element `TaomKnownBaseIds` array, with a comment promising it was a "cheap
  regression against someone adding a fifth definer by copy-paste". Nothing coupled that array to the
  real `SaveableTypeDefiner` subclasses, so exactly that scenario left it green. A genuine
  reflection-based check already existed in another feature's suite
  (`PresetSaveableTypeDefinerTests.BaseId_UniqueAcrossDiscoverableDefinersInTaomAssembly`), making the
  literal list pure drift surface. Both were deleted.
- **Prevent:** for any "these values must stay distinct/in sync" test, reflect over or read the real
 source of truth. If you cannot, the test is documentation, not a guard, say so in its name and
  comment rather than claiming coverage that doesn't exist.
- **Source:** `docs/reviews/rca-coop-interop-2026-07-31.md` finding #13

### An allowlist entry that claims to mirror a dependency must be pinned by a test using that dependency's real value

A protected/exempt list whose comment says "mirrors X" is a claim, and comments do not run.
- **Why missed:** `PatchShield`'s protected-owner list carried `"Bannerlord.UIExtenderEx"` since
  2026-05-27, documented as mirroring the vendored DLLs. UIExtenderEx actually registers
 `bannerlord.uiextender.ex` and `bannerlord.uiextender.ex.viewmodels.<module>`, the real ids put a
  dot between "uiextender" and "ex", so the prefix matched neither, and PatchShield's rescue path
  would have unpatched TAOM's OWN UI mixins after an engine bump. The single allowlist test used a
  ButterLib id, which does match, so it passed while the gap sat next to it.
- **Prevent:** one test per allowlist entry, asserting against the value the dependency actually
  produces (grep the vendored source or decompile it). If the entry exists to protect a specific mod,
  the test must use that mod's real Harmony id / assembly name, not a plausible-looking one.
- **Source:** `docs/reviews/rca-coop-interop-2026-07-31.md` finding #4

### A parser tested only against the format you invented will pass every test and fail every real input

The `#371` build-stamp detector parsed `InformationalVersion` by searching for `"+build."` and trimming a trailing `Z`. Six unit tests passed. It failed against **every** real assembly: `Directory.Build.props` is imported *before* the csproj's `PropertyGroup`, so `$(Version)` is empty there and the string has no version prefix; and `Bannerlord.BuildResources` appends its own `.{commit-sha}`/`+{commit-sha}` suffix, so the timestamp is not at the end. The detector reported "no build stamp, cannot verify pairing" for a stamp that was sitting in the DLL. A version-mismatch detector that always says "cannot verify" is worse than none: it looks like coverage.
- **Why missed:** every test literal was written from the format the code intended to emit, never from the format the toolchain actually produced. The build-time transformation (a NuGet package appending a suffix; MSBuild evaluation order emptying `$(Version)`) was invisible from the source. This is the sibling of the existing "mock the lowest-level inputs, never the derived predicate" lesson, same root, different surface: the test encoded the assumption instead of the observation.
- **Prevent:** for anything that parses a value produced by the **build** (assembly attributes, generated files, SourceLink/GitInfo output, packed resources), get one real value first (`[Reflection.Assembly]::LoadFrom(...)` and print the attribute) and paste it into a test verbatim before writing the parser. Then run the finished parser against the built artifact end-to-end, not only against literals. Slice fixed-width rather than trimming when a suffix may be appended by tooling you do not control.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md` "The detector shipped broken first"; `Main/Core/Diagnostics/BuildStampReport.cs`, commit `e0e4fd57`

### A safety guard needs its own self-test, or it can silently disable the fix it protects

The `ActionIndexCache` repair refused to write any field whose looked-up name the engine did not echo back via `GetName()` (a guard against writing a WRONG animation index into a vanilla static. But nothing verified that native names round-trip exactly. If they did not (different case, a canonical form, or the first of several aliases sharing an index), the guard would reject **every** field, the repair would write nothing, and the pass would then fall through to `_completed = true` and report success. A guard added to make the fix safer could therefore make it a permanent silent no-op) and the log would say "name-mismatched", pointing at the data rather than at the guard.
- **Why missed:** the guard was added in response to a review finding, and review-driven additions get less scrutiny than original code; it reads as pure risk-reduction, so "what if this rejects everything?" never gets asked. The self-review also framed the guard as the conservative option, which made its failure mode invisible.
- **Prevent:** any guard that can reject 100% of its inputs needs (a) a **self-test against a known-good input** before it is trusted, if the guard fails its own probe, disable the guard rather than the feature, and log which happened; and (b) a distinct outcome for "rejected everything" versus "nothing needed doing", because latching success on an all-rejected pass converts a recoverable state into a permanent one. Ask of every new guard: *if this returns false for every input, what does the caller do, and is that distinguishable from success?*
- **Source:** Codex adversarial review S1, `docs/reviews/raw/codex-adversarial-actionindexcache-repair-2026-08-01.md`; `Main/Features/HeroRace/ActionIndexCacheRepair.cs`

### Bounded retries: "return false so a later phase retries" is a per-frame rescan if the caller is a hot path

Fixing a deep-review finding (a completion flag latched before the work, so failures were permanent) introduced the opposite defect: `RepairFields` returned `false` on failure with no attempt cap, while its primary caller was a Harmony **prefix on `CharacterTableau.RefreshCharacterTableau`**. An unrecoverable failure would therefore re-run a 215-field reflection + native scan on every tableau refresh for the rest of the session.
- **Why missed:** the fix was evaluated against the finding it addressed ("failures must be retryable"), not against the call sites. The reviewer who found the latch bug did not own the call-site placement, and the call site had moved to a hot path in the *same* changeset.
- **Prevent:** when converting a one-shot to a retryable operation, bound the attempts and check what invokes it, "retry later" is only safe if "later" is rare. Re-read the call sites after any change to a completion/latch flag, especially when the same changeset also moved where the operation is invoked from.
- **Source:** Codex adversarial review S3, same file

---

---

### A negative assertion is vacuous unless the ARRANGE makes the guard load-bearing
The existing "a test must be able to fail" entry bans vacuous *assertions* syntactically (`or True`, `!= <one-of-many>`). This is the arrange-side form, and it is invisible to that check: `DidNotReceive()` / `IsNull` / `AreEqual(0, ...)` is syntactically normal but pins nothing when the arrange leaves the system unable to produce the effect anyway.
- **Why missed:** two `LordSpawnGuard` guard tests (#374, 2026-08-04) asserted `DidNotReceive().SetFactionInitialHomeSettlement(...)` without stubbing any anchor candidate, so `FindAnchor` returned null and the service wrote nothing whether the guard under test existed or not. Both assertions held in both worlds. A differently-named sibling test (`..._DoesNotScanSettlementsForTheCulture`) was the only real mutation kill, so after a regression the failure list would have named the wrong thing. Third instance of a test-that-cannot-fail (skillspector 2026-06-22, `rca-validator-silent-scope-2026-08-03`, now this).
- **Prevent:** for every guard-named test, name the ONE production line whose deletion turns it red, if you cannot, the arrange is incomplete. Mechanically: put the SUT in a state where removing the guard changes the outcome, then assert the negative. Worth making a required `/deep-review` completeness-agent output ("for each new test, name the line whose deletion reddens it") rather than another prose paragraph.
- **Source:** `docs/reviews/rca-landless-culture-spawn-2026-08-04.md` (deep-review M4/L4, 2026-08-04)

### Before building a diagnostic, prove the state it measures is REACHABLE given the symptom

A diagnostic whose only reachable outcome is "fine" is worse than none: it converts a foregone
conclusion into apparent evidence and burns a build/deploy/repro cycle doing it. Ask, of the
instrument's positive result, "what would the screen look like if this fired?", and if that does not
match the reported symptom, the instrument is aimed wrong.

- **Why missed:** the #389 instrument reported "resource loading counter never cleared ⇒ black
  silhouette". But vanilla `CharacterTableau` hides the freshly-refreshed buffer and only shows a
  visual once **both** loading counters clear, so a character whose resources never load renders
 **blank**, not black. Correct geometry on screen therefore proved the counters had already cleared,
  the instrument could only ever log "fine". The author then reasoned that a double-"fine" result
  would still be informative ("it exonerates residency"), which is the specific trap: a negative from
  a test that cannot produce a positive carries no information. Caught by adversarial review.
- **Prevent:** write the expected log line for BOTH outcomes before writing the code, and check each
 against the observed symptom. Include a **known-good control** in every census/dump, the second
  #389 instrument reported `metaMeshCount=0` for every character *including ones that render
  correctly*, and only the control made that legible as an instrument fault rather than a finding.
- **Source:** #389 / `docs/reviews/rca-isengard-black-tableau-2026-08-06.md`

### On a per-frame hook, audit what runs BEFORE the early-out, not just what runs after it

A hot-path hook is only as cheap as its first statement. Reviewing the code that follows the early
return proves nothing about steady-state cost if work happens before it.

- **Why missed:** Patch67's OnTick postfix was adversarially reviewed for hot-path cost and cleared,
  the reviewer correctly established that every lambda and every reflected field read sat *after* the
  `if (result.Verdict == None) return;` and that the lock was uncontended. Nobody asked what the two
  statements *above* it did: the first built a key string via interpolation, so the "allocation-free
  steady state" allocated once per frame per live tableau. A later deep-review pass caught it as HIGH.
- **Prevent:** for any `OnTick`/per-frame/per-hit postfix, read the method top-down and mark the exact
  statement where the cheap early-out fires; everything above it is the true steady-state cost and must
  be allocation-free. Prefer a weak-table/identity lookup plus an ordinal compare over rebuilding a
 key. **Also verify an agent's proposed fix separately from its diagnosis**, the efficiency agent's
  suggested `Dictionary<CharacterTableau, string>` cache would have traded a bounded per-frame
  allocation for an unbounded leak of pinned engine objects.
- **Source:** #389 deep review (Review 82b), 2026-08-06 / `docs/reviews/rca-isengard-black-tableau-2026-08-06.md`

### A binding test that resolves a NAME does not test the CONVENTION that consumes it

`AccessTools.Field(type, "_race") != null` passes whether the Harmony parameter is spelled `___race`
(broken) or `____race` (correct); it proves the field exists, never that the patch can bind it.

- **Why missed:** Patch67 shipped with three underscores, passed four dedicated binding tests and all
 5588 suite tests, and failed only at runtime, where TAOM's isolated patch batch *logs and swallows*
  the category failure, so the symptom was a patch that silently never ran. Found by reading the live
  game log after an in-game repro.
- **Prevent:** when a framework consumes a string/naming convention, test the **convention**, not the
  target. Gate: `TAOM.Tests/Migration/HarmonyFieldInjectionNamingTests.cs` scans every
  `[HarmonyPatch]` class, strips exactly three underscores from each `___` parameter, and asserts the
 remainder resolves, with a non-zero-coverage assertion so a broken scan cannot go vacuously green.
  Verified red-then-green by reintroducing the defect. Full rule in
  [`lessons/harmony-il.md`](harmony-il.md).
- **Source:** #389 / `docs/reviews/rca-isengard-black-tableau-2026-08-06.md`

---


### Fixes made in response to review findings are themselves unreviewed code

Seven agents plus a Codex pass reviewed the Black Numenorean changeset as it stood when they were
dispatched. Everything changed in response to them went out unexamined, and two of those changes were
defects in their own right. One was a straight regression: reverting a troop tier to a lower armour
row to avoid orphaning meshes produced an upgrade edge that cost resources and granted zero added
survivability, which is worse gameplay than the finding it was fixing. The other left a partial-write
window open in the very writer whose fix was meant to close it.

- **Why missed:** a review is a snapshot of a tree. The fix round happens after the snapshot, and the
  natural feeling that "this is just the fix they asked for" hides that it is new, unexamined code.
  Both defects were caught only because the Codex pass ran long enough to see the fixed tree.
- **Prevent:** after a fix round, re-run at least the agent whose finding you fixed, against the
  fixed tree. `/deep-review`'s fix-loop guidance already says to re-run after fixes land; treat that
  as mandatory rather than optional, and treat a fix that changes data assignments (not just a guard)
  as needing the same balance/data checks the original assignment needed.
- **Source:** `docs/reviews/rca-black-numenorean-2026-08-17.md` findings C2 and C3.

### A new hot-path settings provider, name-based private access or engine-executing binding test joins its repo-wide gate in the same commit (2026-10-08)
- **Why missed:** the four yotthani ports passed every test in their own folders, but the per-frame
  `NameplateCullSettingsProvider` was not in the hot-path provider gate, four `FieldRefAccess` sites and six swap
  targets had no reflection-site rows, and one binding test that runs engine code lacked `RequiresGameIL`. Those
  gates live in other folders and the builder briefs named only the feature's own tests.
- **Prevent:** a builder brief for a new feature names these gates explicitly: `CampaignHotPathSettingsProvidersTests`
  or `HotPathSettingsProvidersTests` for a provider read per frame or per hit, `ReflectionSiteBindingTests` and
  `reflection-sites.md` for private members reached by name, `RequiresGameIL` for a binding test that executes
  engine code.
- **Source:** `docs/reviews/rca-yotthani-adoption-2026-10-08.md` findings 5 to 7.
- **Recurrence (2026-10-08, fix round):** two settings-provider pins sat in `RequiresGame` binding classes, so no
  no-game run, CI included, executed them. A pin that needs no game goes in an untagged class beside its siblings
  (finding 25).
- **Recurrence (2026-10-20, Far Watch):** composer and sight tests that run engine types lacked `RequiresGame`, two
  engine-fact tests that execute game IL lacked `RequiresGameIL`, and a Hidden Hosts wiring test passed only after
  another test had loaded the game assemblies. Tag by what each test executes, not by file, and run a new reflection
  test alone once (`--filter` on its name) before calling it green. Source: `docs/reviews/rca-far-watch-2026-10-20.md`
  findings 6 and 7.
- **Recurrence (2026-10-26, Harvest Road):** a `BindingVerification` test that called `EquipmentElement.Equals` had no
  `RequiresGameIL`, so the reference-assembly gate would run it on a `throw null` stub. The builder brief again did not
  name the category. Every builder brief that asks for binding tests now says: a test that calls, constructs or reads
  the value of an engine member carries `RequiresGameIL`; one that only reflects over signatures does not. Source: [rca-harvest-road-2026-10-26.md](../rca-harvest-road-2026-10-26.md) finding 2.
- **Recurrence (2026-10-26, Many Hammers):** three adapter tests built `Crafting.RefiningFormula` (engine code, a
  `throw null` stub in the reference assemblies) with no `RequiresGame`. A builder brief must name the rule: a test
  that calls, constructs or reads an engine member carries `RequiresGame` (or `RequiresGameIL` when it reads IL or
  vanilla data). Source: [rca-many-hammers-2026-10-26.md](../rca-many-hammers-2026-10-26.md) finding 4.

### An in-game check names the log line it expects and traces the trigger that produces it (2026-10-08)
- **Why missed:** the mission-start guard's "guard off" step promised an endless loading loop, but the QA trigger
  resets itself before it throws, so the second load runs clean; the nameplate cull's A/B pointed at a window line
  that a one-minute A/B could never produce; the map-view release's load-game step ran before its patch existed.
- **Prevent:** write each in-game step with the exact log line it expects, and read the trigger's code and the
  line's writer before writing the expected outcome.
- **Source:** `docs/reviews/rca-yotthani-adoption-2026-10-08.md` findings 10 and 11.
- **Recurrence (2026-10-20, hidden party orders):** "the map tracker tooltip of a far party hides them" could never fail:
  a party's tracker shows only while it is out of sight, and vanilla prints its orders row only for an inspected party.
  The real case is a far army's tracker icon (the tracker passes `false` as the army tooltip's third argument). Trace the
  vanilla condition that prints the row before writing the check. Source: `docs/reviews/rca-hidden-orders-2026-10-20.md`
  finding 5.
- **Recurrence (2026-12-04, effect HUD #1746 and #1748):** step 9 of `battle-hud.md` was wrong twice in one day: first a
  setup whose hits do not bleed, then, after a fix from `troop_roles.json`, a melee hit for a race whose `poison` acts only
  on missiles. The trigger is the hook that posts the effect (`TroopRoleHooks.NoteMissileHit`, `NoteMeleeHit`), not the
  data row that defines it: read both. Source: `docs/reviews/rca-fear-row-2026-12-04.md` finding 2.

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/modding/validation-and-testing.md](../../modding/validation-and-testing.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)

<!-- backlinks-end -->
### A diagnostic that cries wolf is worse than no diagnostic, prove the rule it asserts

Before shipping a check that tells players something is broken, prove its rule holds on a KNOWN-GOOD
install. If the check fires on vanilla, it is wrong by construction, and every other line that
tool emits loses credibility with it.

**Why missed:** `SaveDefinerCollisionGuard` grouped `SaveableTypeDefiner` subclasses by their base
save id and reported any shared id as a collision, with "the game will fail to start… Disable one of
them." But the engine keys on `_saveBaseId + saveId` (`SaveableTypeDefiner.AddClassDefinition`,
v1.4.7), so a shared BASE id is legal whenever per-type offsets differ, and vanilla does exactly
that: `SaveableCoreTypeDefiner` (TaleWorlds.Core) and `SaveableObjectSystemTypeDefiner`
(TaleWorlds.ObjectSystem) both use 10000 in a game that starts fine. Being in different assemblies,
they took the cross-assembly branch, so TAOM told players to disable a vanilla engine DLL. It sat at
the top of every collected user log. Nobody had run the detector's own rule against an unmodded
install; the unit tests only exercised synthetic records that obeyed the assumed model.

**Prevent:** (1) for any heuristic check, add a test using REAL values from a known-good baseline,
here, the actual vanilla pair and base id. (2) Match severity to certainty: a heuristic emits a
WARNING that says "may" and offers a lead, never an ERROR that says "will" and issues an order.
(3) Filter to what the user can act on, a fault confined to game-shipped assemblies is noise
regardless of what it means.

**Source:** reported from user logs 2026-08-01; root cause verified by decompiling v1.4.7 and
enumerating all 67 vanilla definer base ids (exactly one duplicate pair, both vanilla).

### When the failure mode is CORRUPTION rather than loss, assert the value, a count assertion passes against the bug it was written for
`RacePersistenceService.CapturedRaceCount` is `_heroRaceMap.Count`, i.e. the number of HEROES captured. The degenerate one-race capture the guard exists to reject writes exactly the same number of entries as a good capture and zeroes every value, so `Assert.AreEqual(2, CapturedRaceCount)` is true before and after the mass-humanize. A count is the reflex assertion for a capture, and it is blind to this entire class.
- **Why missed:** cardinality is the cheapest observable and reads as a proxy for correctness ("it captured everything, so it worked"). It is a real proxy for LOSS (a dropped hero, a filter that over-matched) and no proxy at all for CORRUPTION, where the shape is preserved and the contents are replaced. The two failure modes look identical at the count and opposite at the value.
- **Prevent:** ask which failure mode the test is guarding, if the bug preserves cardinality, demote the count to a stated precondition and assert the persisted state. `RacePersistenceServiceTests` does exactly that: `Assert.AreEqual(2, _sut.CapturedRaceCount, "precondition: rich capture succeeded")` sets the stage, then `Assert.AreEqual("human;dwarf;elf", store.LastSavedLegend, …)` makes the real claim through a round-trip data store, and `CaptureHeroRaces_OneRaceLegend_ThenRestore_DoesNotMassHumanizeHeroes` drives capture → degenerate capture → restore and asserts `DidNotReceive().SetHeroRace("hero_dwarf", 0)`. Same family as the vacuous-assertion and guard-must-be-able-to-fail entries above, with a sharper trigger: an assertion that is true in both the fixed and broken states is vacuous even when the number in it is correct.
- **Source:** Multiplayer field report 2026-08-03 (TAOM v2.0.16 co-op testing); commit 7cf5be28

### An audit query that reports "zero found" needs a positive control before you believe it

Auditing whether any dwarf equipment roster carried a horse, an XPath of
`.//equipment[@slot='Horse']` returned **0 hits across every culture**. The element is `<Equipment>`;
XPath is case-sensitive. The query was incapable of matching anything, and its output (a clean zero)
is indistinguishable from the answer you were hoping for. It was caught only because a subagent
independently reported two rosters that *did* carry horses, contradicting the scan.

- **Why missed:** a search that finds nothing produces no error, no empty-file warning, no stack trace.
  Every other failure in an audit announces itself; this one renders as success, and it renders as
  success in exactly the direction that ends the investigation early.
- **Prevent:** before trusting any negative result, run the same query against a case you know is
 positive. The dwarf scan was re-run counting non-dwarf rosters with a horse in the same pass (582)
  which proves the matcher works before the zero for dwarves means anything. Cheap enough to be
  unconditional: one extra counter in the same loop. The `MOUNTED_DWARF` unit tests encode the same
  discipline with `test_non_dwarf_cavalry_with_a_horse_is_clean`, which fails if the check ever degrades
  into matching everything, and `test_lowercase_equipment_tag_is_still_caught`, which pins the exact
  case-sensitivity trap that caused this.
- **Generalises to:** grep sweeps for "no remaining references", validator runs reporting PASS, and any
  "I checked, it's clean" claim. `evidence-over-claims.md` §C already forbids inventing a result; this is
  the adjacent failure of *believing a real result produced by a broken instrument*.
- **Source:** dwarf-lord formation audit, 2026-08-04.

### A cross-language decision mirror is pinned by a boundary VALUE, not by mirroring its constants

**Why missed:** The [MemSample] contract (#386) pinned the log-line FORMAT with twin literal tests
(C# formatter ↔ Python fixture) and mirrored the threshold constants (2048/10/512) with a
"numerically identical" comment, but the ARITHMETIC diverged: C# `limit * 10 / 100` floors
(long division), Python `headroom * 100 < limit * percent` compares exactly. They disagree in the
~1 MB band below the true 10% line on any commit limit not divisible by 10, essentially every real
machine. Every pre-existing test used round limits or cases decided by the floor rule, so both
suites were green around a live drift. Two review agents caught it independently with different
counterexamples.

**Prevent:** When a decision function is mirrored across languages (or across a game↔tool boundary),
add a boundary pin at a NON-ROUND input in BOTH implementations, a value where truncation,
rounding, or clamp semantics can differ (e.g. `limit=31646` → threshold 3164 floored from 3164.6;
assert headroom 3164 healthy / 3163 low on both sides). When briefing parallel lanes on a shared
contract, pin boundary VALUES alongside the literal strings.

**Source:** deep-review 2026-08-05, `docs/reviews/rca-memsample-telemetry-2026-08-05.md` finding #1.

### A mocked adapter cannot test the engine precondition behind it

**Symptom:** TAOM's Enlistment feature shipped with a battle-join path that never joined a single
battle in a live game, while `ServiceBattleServiceTests` was fully green. A player reported enlisting
under a lord and trailing his column through an army march, a siege and several field battles without
ever being pulled in.

**What happened:** the service gated the join on `IEncounterAdapter.CanMainPartyJoinBattleOf`, which
delegated to `MapEvent.CanPartyJoinBattle`. That engine method is a *diplomacy* test — it requires
every party on the opposing side to be at war with the joining party's `MapFaction`. An enlisted
player keeps their own clan and is normally at war with nobody, so it returned `false` every time.
The test suite stubbed `CanMainPartyJoinBattleOf(...).Returns(true)`, so every assertion about
ordering, rollback and the loot guard passed correctly — around a precondition that was always false
in the real game. Four further defects on the same path (a dead recovery event, siege seeding through
a null `MobileParty` id, a join that reported success without joining, and a leaked `PlayerEncounter`)
were invisible for the same reason.

**The general shape:** mocking an adapter is exactly right for testing *our* logic, and exactly
useless for testing *the engine's* answer. The adapter boundary is where the mock stops and the
untested seam begins. Any behavior whose correctness depends on what the engine returns — not on what
we do with the return — is structurally unreachable by unit tests, and a green suite says nothing
about it.

**Prevent:**
1. When an adapter method's whole job is to ask the engine a question, read the decompiled engine
   method before writing the caller, and record *what question it actually answers* in the interface
   doc-comment. `CanPartyJoinBattle` sounds mechanical and is diplomatic; the name misled.
2. Treat every mocked adapter call as an explicit in-game verification item, not a covered one. The
   feature doc's unverified list already named "encounter join from parked state" — that entry was
   correct and the feature shipped anyway.
3. Prefer verifying an engine call's *observable outcome* over trusting its return or its silence:
   `PlayerEncounter.JoinBattle` throws nothing when it does nothing, so the adapter now checks
   `MainParty.MapEvent != null` instead of "no exception".
4. Add a DI `Validate()` guard for constructors on a critical path. Wiring that compiles and is never
   exercised (the dead `BattleJoinRequested` event had no subscriber at all) fails only in-game.

**Source:** player report 2026-08-07 against #375; fix in `ServiceBattleService` / `EncounterAdapter`;
sibling lesson in the vendor drop where both donor mods gated mission-behavior registration on
`mission.Mode` at `OnMissionBehaviorInitialize`, when the mode is still `StartUp`.

### A review finding that comes with its own exemption is worse than a miss

**Symptom:** two new Harmony patch files shipped at 175 and 161 lines against ADR-002's hard `<150`
limit, through a full six-agent `/deep-review`. The Standards agent *measured them* (154/153 at the
time) and reported them under "ACCEPTABLE MARGIN CASES", "file size slightly exceeds 150 lines but
patch methods are thin". The independent Codex pass, given the same files, rated the identical fact
**P1 CRITICAL**. Codex was right: `CLAUDE.md` states the limit with no method-thinness carve-out.

**Why missed:** a miss leaves a finding un-reported and a later reader may still catch it. An
exemption launders the finding as considered-and-cleared, so nobody looks again, and the orchestrator
(me) accepted it without checking the exemption against the rule text. The count then drifted further
over while responding to *other* review findings, with nothing re-measuring it.

**Prevent:** treat "technically over, but acceptable because…" as an UNRESOLVED finding unless the
exemption is written into the rule being applied. Re-measure any numeric limit after a review-response
edit, doc comments count toward line limits. And where a hard numeric rule exists, prefer a mechanical
check over an agent's judgement.

**Source:** `docs/reviews/rca-patch69-tournament-guard-2026-08-07.md` findings 6/7 (#407).

### Checking a return value is not verification unless you have read what produces it

**Symptom:** the same defect class shipped FOUR times inside one changeset — the enlistment
battle-join fix, 2026-08-07. Each instance was found by a different independent reviewer, each after
the previous instance had supposedly taught the lesson.

1. The join was gated on `MapEvent.CanPartyJoinBattle`, assumed mechanical from its name; it is a
   diplomacy test that is false for every battle an enlisted player could join.
2. `PlayerEncounter.JoinBattle` was treated as successful because it did not throw; the engine
   silently calls `Finish()` and does nothing when `EncounteredBattle` is null.
3. The fix for (2) added outcome-verification to `JoinBattle`, then discarded the return of
   `SwitchTo` on the very next line — in the same function, in the same sitting.
4. The fix for (3) checked `SwitchTo`'s return — but never asked whether `SwitchTo` could lie. It
   can: `GameMenu.SwitchToMenu` no-ops silently when `Campaign.Current.CurrentMenuContext` is null
   (only a `Debug.FailedAssert`, inert in release), so the adapter returned `true` after doing
   nothing and the bug survived a fix written specifically to kill it.

**Why missed:** each fix corrected the layer that had just been shown to be wrong and trusted the
next one down. "I checked the return value" feels like verification; it is only verification if the
thing computing that return value was itself read. An adapter that wraps a `void` engine call and
returns `true` for "no exception" is a lie generator, and every caller inherits the lie.

**Prevent:**
- **Assert against observable state, not a returned bool.** `EnsureMenuOpen` verifies
  `CurrentMenuId == menuId`; `JoinBattle` verifies `MainParty.MapEvent != null`. Both survive an
  engine method that silently does nothing. A `bool` computed by our own adapter does not.
- **When an adapter wraps a `void` engine method, the adapter's `bool` MUST mean "the observable
  effect happened", never "nothing threw."** Read the engine body before writing the return.
- **Treat a fix to this class as suspect until the layer beneath it is read too.** Three of the four
  instances above were introduced *while fixing the previous one*.
- Engine methods that report failure via `Debug.FailedAssert` are silent in release builds. Grep the
  body for `FailedAssert` before trusting a `void` call's success.

**Source:** deep-review + Codex pass on #406, 2026-08-07. Full incident:
`docs/reviews/rca-enlistment-battle-join-2026-08-07.md`. Sibling lesson above ("A mocked adapter
cannot test the engine precondition behind it") covers why the test suite could not see any of it.

### Instrument the live system when unit tests keep passing and the feature keeps failing

**Symptom:** TAOM's Enlistment feature shipped, was fixed twice against a green 5700-test suite, and
still failed in play — the player joined no battles, was stranded after the ones they did join, and
could not click any lord after leaving service. Three more rounds of code reading produced good
theories and no confirmation.

**What broke the deadlock:** adding loud, greppable runtime diagnostics that printed the exact
engine values the decision depended on, then reading one live session's log. The answer was visible
in a single line — `playerEncounter=True` on 93 of 93 ticks — and it explained three separate
reports at once. No amount of further reading would have produced it, because the defect was a
*state that accumulated at runtime*, not a wrong branch in a method.

**Why missed:** every prior pass reasoned about what the code *does*, and the bug was about what the
engine *holds*. The oath conversation's `PlayerEncounter` was never closed; nothing in our code was
wrong to read, something was merely absent. Absence is close to invisible in code review and glaring
in a state dump.

**Prevent:**
- When a feature fails in play but passes in test, stop reading and **print the engine's state at
  the decision points**. Dump the exact fields the engine gates on — for encounters that is
  `IsActive` / `AttachedTo` / `MapEventSide` / `PlayerEncounter.Current` — not your own derived
  booleans, which are the thing under suspicion.
- **Log the observable outcome of every state mutation**, before and after. `PARK ok | before: … |
  after: …` proved parking worked and moved suspicion elsewhere in one line.
- **Make failure branches say which branch ran.** Silent early-returns are why "I never joined a
  battle" stayed unexplained for three rounds.
- **Then calibrate against a real session and turn the volume down.** First-pass thresholds are
  guesses: `drift > 1f` fired on 291 of 299 warnings because true drift is ~1.8, and a
  per-world-map-event INFO line contributed 3674 lines to a 6001-line log. Diagnostics that fire
  constantly bury the signal they were added to surface, and INFO flushes synchronously (since PR #1170,
  2026-11-13: only INFO lines with a durable tag do).

**Source:** live play-test 2026-08-07 against #406. Sibling lessons above cover why the test suite
could not see any of it (mocked adapters) and why checking return values was not enough.

### A config POCO rebuilt field-by-field needs a test asserting EVERY field survives a full parse

TAOM's config providers validate by constructing a fresh POCO and copying each field across by name
(`sanitized = new XConfig { A = parsed.A, B = parsed.B, ... }`). A field added to the POCO but not to
that copy is silently dropped no matter what the JSON says — the compiler is happy, the field keeps
its compiled default, and the feature behaves as if the file did not mention it. This shipped twice in
one changeset (`maxOffersPerBattle` caught in review, `diagnostics` caught only because the
"parses all fields" test was extended).

**Why missed:** per-field validation tests cover the fields someone remembered to validate. The
omission is in the copy, not the validation, and nothing fails.

**Prevent:** every config provider needs one test that writes a JSON file setting EVERY field to a
non-default value and asserts every field reads back. Extend it in the same edit that adds a field —
and put a comment on the assertion naming the trap, so the next person extends it rather than
copying a per-field test.

**Source:** `docs/reviews/rca-field-commission-2026-08-07.md` finding 8.

### Twelve defects, zero caught by 668 green tests — and four of them were terminal (Enlistment, 2026-08-08)

After the battle-join fix, a five-agent deep review plus an adversarial Codex pass ran over ten
batches of remediation that already carried 668 passing tests. Twelve findings. **The suite was
green throughout and caught none of them.** Four were terminal or invisible:

| Defect | Why no test saw it |
|---|---|
| Discharge stranding the player inside a settlement forever | The strand is an ENGINE state (`CurrentSettlement` + no menu). Mocks return whatever the test says; the engine's refusal to move such a party is not in the mock. |
| A save mid-battle freezing that battle permanently | Requires save→coerce→reload→menu-restore→redirect, across four systems. No unit test spans that. |
| A duty leaving the player invisible for 4–6 days | `FieldDutyRuntimeTests` never stubbed `GetPresenceFlags()`, so `IsInSettlement` was false in every test — the branch could not be reached. |
| A back-off latch that never recovered | The test pinned the back-off and stopped. Absence of a recovery assertion reads as coverage. |

The pattern in all four: **the bug lives in the seam between our code and the engine, and a mock is
exactly a decision to stop testing at that seam.** This is the same lesson as the original
never-joins bug (`CanPartyJoinBattle`), which survived three review rounds for the same reason —
recorded above. It recurred because the fix for it was a code change, not a testing change.

**What actually found them:** reading our code against the DECOMPILED ENGINE, method by method,
asking "what does the engine do if this value is what my code allows". That is not something a test
suite can be made to do; it is a review activity with a specific technique.

**Practical consequences for this codebase:**

1. A test that stubs an adapter method proves the SERVICE logic, never the adapter contract. When a
   comment says "the engine will X", that sentence needs a decompiled quote beside it, and the quote
   is the only verification that exists.
2. When you add a guard, add the test that proves the guard RELEASES — back-off/recovery,
   latch/reset, park/restore. A one-sided test on a two-sided mechanism is how #3 and #4 shipped.
3. If a test never stubs a property, every branch behind that property is unreachable in the suite.
   Grep for `DidNotReceive`/unstubbed reads when a class has state-dependent branching.

### A comment asserting engine behaviour is a claim, hold it to commit-message standards

Code gets checked by a compiler and the suite. The comment above it gets checked by nobody, and is
trusted longest. When the two disagree, the comment wins in the reader's head.

**This killed the game on 2026-08-08.** `OnTargetPartyDestroyed` carried:
*"the party is already gone at the engine level, FinishActive's DestroyParty call is a defensive
no-op (the adapter checks IsActive before acting)."* Both halves false.
`DestroyPartyAction.ApplyInternal` dispatches `OnMobilePartyDestroyed` on line 23 and calls
`RemoveParty()` on line 25, the event fires BEFORE deactivation, so the party still reads
`IsActive` during the callback and the adapter guard passes straight through. Unbounded recursion,
7,482 frames, uncatchable `StackOverflowException`, no crash report. Review had read that comment
and stopped checking, which is precisely what a false safety property buys.

The same day, a 6-agent deep review plus a Codex pass over a 25-file changeset returned **six
confirmed findings and zero behavioural defects**, all six were comments, docs, or test-assertion
messages asserting something untrue. The changeset was written by six parallel agents with builds
forbidden; an agent that cannot compile compensates with careful prose, and that prose reads as
verified while being produced by the same unverified reasoning as the code.

Test-assertion messages are the same surface. Twelve tests asserted `WagePolicy.ComputeDaily`'s
forfeit figure with messages saying it *"must be reported"*, while production reports a
different value re-derived elsewhere. The assertions pass, so nothing fails, and the message
quietly promises coverage that does not exist.

- **Why missed:** no review agent owns comments. All of them, standards, efficiency, data flow,
 API, completeness, Codex, are scoped to code correctness. The one comment-defect that WAS
  caught was caught incidentally, because an API agent happened to be verifying an engine claim
  that was written in a comment.
- **Prevent:** a comment asserting engine behaviour either cites what was read
  (`DestroyPartyAction.ApplyInternal:23-25`) or is phrased as an assumption. Same rule for a test
  message claiming what a test covers. When reviewing, treat an unusually confident comment as a
 claim to verify, not as evidence; it is most load-bearing exactly where it is most wrong.
- **Source:** #375 duty-recursion crash + `rca-enlistment-survivors-2026-08-08.md`, both 2026-08-08.

### Widen "a comment is a claim" to cover claims about our OWN adjacent code

The existing entry above covers a comment asserting ENGINE behaviour. That scope is one category
too narrow, and the gap was demonstrated the same day it was written.

Hours after codifying that lesson from the #375 stack overflow, the same author wrote:

```csharp
/// Rank contribution to the check. Shared with the interactive duties so the two cannot drift.
private const int RankBonusPerLevel = SkillCheckService.RankBonusPerLevel;
```

while `InteractiveDutyPresenter.cs` still held `private const int RankBonusPerLevel = 4;`. Two
independent definitions; editing either silently drifted the other. The comment guaranteed an
invariant that did not exist. `grep -rn RankBonusPerLevel` (one command) falsified it, and both
independent reviewers ran it immediately.

**The mechanism, which matters more than the instance:** the comment was written at the moment the
author formed the INTENTION to relocate the constant. It described that intention accurately. The
code then went a different way, and nothing re-read the comment, comments are not compiled, not
tested, and not diffed for truth. The same shape produced a stale healing-regime comment describing
"12 of the 13 field duties detach" after zero did, and the original #375 comment. Three instances,
one mechanism.

- **Why missed:** an author cannot hold a reviewer's prior. You do not grep to check a fact you
 just wrote; you already believe it. That asymmetry is the entire value of an independent pass,
  and it is why "I'll review it carefully myself" does not substitute.
- **Prevent:** treat these words as trigger words in a comment, **shared, single source, cannot
  drift, always, never, only, unconditional**. Each is one grep from verified or falsified. When
  deleting a concept, grep its name in COMMENTS as well as code; `WaitHours` and `DetachedOnDuty`
  were both greppable and both left behind in prose describing a model that no longer existed.
- **Source:** `docs/reviews/rca-duty-autoresolve-2026-08-09.md` (findings 6 and 7), 2026-08-09.

### The comment-as-claim rule fired twice more in the hours after it was written

The entry above records three instances and names the mechanism. Within the same session, on work
that was *explicitly about* that mechanism, two more shipped — both caught by an independent Codex
pass, neither by the author:

```csharp
/// Childhood is deliberately absent: it is culture-agnostic and its options are
/// authored as literal keys, not composed ones.          // FALSE on the second half
private static readonly string[] NarrativeMenus = { "parents_menu.json", ... };

/// <summary>Mirrors EnlistmentRosterIds.RankToken — every rank needs its own roster.</summary>
private static readonly string[] RankTokens = { "recruit", "soldier", "veteran", "sergeant" };
```

Childhood routes through the same `NarrativeMenuBuilder` as every other menu and its options carry
`string_id`s, so its keys ARE composed — the guard had a hole precisely where its comment promised
it did not. (Those keys happened to be registered, so nothing was broken; the *coverage* claim was
the false one.) And `RankTokens` "mirrors" a production method by being a hand-typed copy of its
current output, free to drift the moment a fifth rank is added — where `RankToken`'s `_ => "recruit"`
default would silently alias it.

- **Why missed:** both comments were written while reasoning about the neighbouring code, which
  feels like having read it. Neither was a guess — they were confident summaries of a mental model,
  and a mental model is what a comment is a claim *about*. The author has no prompt to re-derive it.
- **Prevent — the mechanical form of the rule.** When a test's comment claims it mirrors production,
  **derive it from production instead of asserting the copy is faithful**: `Enum.GetValues(...)
  .Select(EnlistmentRosterIds.RankToken)` cannot drift, so the claim needs no comment and no reader.
  When a comment claims something is EXCLUDED for a stated reason, open the code that would include
  it and check that reason holds — "X is culture-agnostic" and "X's keys are literal" are two
  different facts, and only one of them was true.
- **Derivation alone is not enough.** Deriving `RankTokens` from the enum makes the list complete,
  but a fifth rank falling to `_ => "recruit"` still aliases silently and reads as covered. The
  companion assertion — every enum value maps to a *distinct* token — is what makes the derivation
  mean anything.
- **Source:** Codex pass on the coverage guards, 2026-08-09
  (`docs/reviews/raw/codex-coverage-guards-2026-08-09.md`, 1 P1 / 1 P2 / 3 P3).


### A pure policy's tests do not cover its service's ordering

Extracting a decision into a pure static policy moves the risk; it does not remove it. The policy
tests cover the arithmetic. What they cannot see is what the SERVICE does between the calls, and
"snapshot the world, change the world, record what changed" is a shape where the ordering IS the
behaviour.

- **Why missed:** the 2026-08-11 enlistment diplomacy feature shipped 10 tests over `ServiceWarPolicy`
  covering every set-arithmetic edge case, including the ServeAsSoldier universal-peace regression.
  It felt thorough. But the bug those tests exist to prevent only occurs if `ApplyServiceWars`
  snapshots `EnemiesAtOath` **after** declaring instead of before, at which point every mirrored war
  reads as pre-existing, the discharge unwinds nothing, and the player keeps his commander's wars for
  the rest of the campaign. The policy is agnostic to that and passes either way.
- **Prevent:** for every new `XxxPolicy` + `XxxService` pair, ask *what does the service do BETWEEN
  the policy calls?* and write a service test for it. The mechanical form: stub the adapter to return
  a DIFFERENT value on its second call, then assert the service recorded the FIRST. That is a test
  only correct ordering can pass.
- **Generalises to:** any read-mutate-read sequence: pre/post snapshots, before/after diffs,
  optimistic-concurrency checks.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #1.

### A test named `*_PreservesAllFields` must fail when a field is added

A round-trip test that asserts a hand-listed set of fields does not cover fields added later, but its
NAME claims it does. The next author reads the name, sees green, and ships an unpersisted field.
Save-record fields fail silently and are discovered by players, not by CI.

- **Why missed:** `EnlistmentRecordTests.Serialize_RoundTrip_PreservesAllFields` asserted seven of the
  record's fields. Three new ones (`OnTownLeave`, `MirroredWars`, `EnemiesAtOath`) were added on
  2026-08-11 and it stayed green, because a hand-listed assertion set cannot notice an absence.
- **Prevent:** adding any field to a persisted record owes THREE tests, not one: (1) the round-trip
  assertion, (2) a **legacy-save test** proving a save written before the field existed deserializes
  to a safe default, and (3) that `Reset()` clears it. The default matters: enlistment's discharge
  path enumerates both new lists unguarded, so `null` would be an NRE on the first discharge after
  updating, for every player mid-service. Prefer a reflection-driven test that enumerates the
  record's properties, which makes the name true instead of aspirational.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #2.

### Test the seam, not just the two things it joins

A pure policy and the state it reads can both be fully tested while the wiring between them is not,
and the wiring is what ships broken. Green tests on both sides of a seam are the most reassuring and
least informative coverage there is.

- **Why missed:** 2026-08-11 shore leave had `TownLeavePolicy` tested (10 cases) and
  `EnlistmentRecord.OnTownLeave` persisted, but nothing asserted that `EnlistmentMenuService` actually
  consults the flag. A change to that one `if` would have silently restored the bug being fixed, with
  the whole suite green.
- **Prevent:** for every new flag/policy pair, write the PAIRED test: behaviour with the flag set AND
  behaviour with it unset. A single positive test passes against a method that ignores its input and
  returns the expected value by luck; the negative is what proves the flag is load-bearing. Add a
  third for narrowness when the change is deliberately scoped (shore leave releases `town`/`castle`/
  `village` but must NOT release the approach menus).
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #3.

### 100% coverage of a pure function proves nothing about the values that reach it

A pure policy that takes its inputs as parameters can be tested exhaustively; every edge, every
clamp, every null, while the real caller supplies a constant that makes the whole computation inert.
The tests pass literals; the config supplies zero; nobody notices.

- **Why missed:** `BattleRenownPolicyTests` covers `BattleRenownPolicy.Compute` in six cases,
  including `MeritBandRenownAddsToTheBase` asserting `2 + 5 == 7`. Meanwhile no default band and no
  shipped config key ever set `MeritBand.Renown`, so the live value was always 0, every battle paid
  the same flat base, and the policy's own doc comment asserting that "the band figure does the
  differentiating" was false for the whole life of the feature.
- **Prevent:** for every pure policy, add one test on the SUPPLY side, assert the shipped defaults,
  and where it is a shipped asset the FILE itself, actually produce values that make the policy do
  something. "Does this config key have a non-default value anywhere in the product?" is a different
  question from "does the function handle this value?", and only the first catches dead config. This
  is the sibling of "test the seam, not just the two things it joins": that one is about the seam
  BELOW the policy (ordering, persistence, wiring); this is the seam ABOVE it.
- **Source:** `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md` finding #9.

### A mocked collaborator means its real body has zero coverage, however green the suite

If `AServiceTests` mocks `IB`, then `B`'s implementation is never executed by that file, no matter
how thoroughly `A`'s behaviour is asserted. A refactor of `B` can therefore be shipped against a
fully green suite with nothing having run the changed lines even once.

- **Why missed:** `SkillCheckService.Passes` is the arithmetic every field duty and camp option
  resolves on, and it had no test file at all. Its only apparent coverage came through
  `FieldDutyRuntimeTests`, which does `Substitute.For<ISkillCheckService>()` and stubs `Passes` to a
  fixed bool. When `Passes` was refactored to extract `EffectiveSkill`/`TrustBonus`, all 6,444 tests
  passed, and a `Math.Min` for `Math.Max` slip would have passed too. Green was read as covered.
- **Prevent:** before refactoring any method, ask the mechanical question "does a test construct the
  REAL type and call this method?" Grep for `new <Type>(` in the test tree, not for the type's name,
  because the name appears in every mock setup too. If nothing constructs it, write that test first.
  This is the inverse of "test the seam, not just the two things it joins": there the seam was
  untested; here one SIDE of the seam is untested precisely because the seam's test mocked it away.
- **Source:** `docs/reviews/rca-enlistment-diagnostics-legibility-2026-08-12.md` finding #2.

### Pin the ENGINE behaviour a guard's safety argument rests on, not just the guard's own branches
`Patch71.ResolveStealth` reads `Culture.DefaultStealthEquipmentRoster.AllEquipments.First()` with no try/catch. That is correct only because `MBEquipmentRoster.AllEquipments` substitutes a one-element list holding the static `EmptyEquipment` when the roster is empty, so `First()` cannot throw. Nothing pinned that substitution. If TaleWorlds ever drops it, `AllEquipments` starts returning a genuinely empty list, `.First()` becomes an `InvalidOperationException` path, and the guard silently stops guarding after an engine bump with every test still green.
- **Why missed:** the behaviour was verified once against the decompile during design and then treated as settled fact. Binding drift-guards were written from the patch's primary type (`Hero`), so members reached one hop out through `Hero.Template` (`CharacterObject.First{Battle,Civilian,Stealth}Equipment`) were also left unpinned. Branch coverage of TAOM's own code cannot see either gap.
- **Prevent:** when a guard omits a defence (no try/catch, no null check, no bounds test) BECAUSE of something the engine guarantees, add a binding test for that guarantee whose failure message names what breaks. Enumerate drift-guards from the list of members actually dereferenced, including transitive ones, not from the type the patch targets. Same pass: exhaust small finite input domains rather than sampling them (three booleans is eight rows, not four).
- **Source:** docs/reviews/rca-field-commission-reset-equipments-2026-08-20.md, #486.

### An untestability claim is a technical assertion; prove it or delete it

`EyeHeightAdjustmentHook`'s capture/restore logic shipped with zero tests, justified in two places by
"a TaleWorlds `Monster` cannot be constructed in a test host". Review disproved it against 1.4.8:
`Monster` declares no constructor and `MBObjectBase` has a public parameterless one.

Writing the tests then failed anyway, for an unrelated reason nobody had found: `ReflectionHelper`'s
**type initialiser** resolves `IReflectionService` from the DryIoc container, so the first touch from
a test host throws `TypeInitializationException`. The stated reason was wrong AND a real blocker
existed one layer down.

**Why missed:** an untestability claim produces an absence, and absences are not reviewed. Nobody
re-derives why a test does not exist. Both the original claim and the review's rebuttal were
confidently wrong about the mechanism; only writing the test and reading the exception settled it.

**Prevent:** never record an untestability claim you have not demonstrated by attempting the test.
When the blocker turns out to be a static that reaches into the container, that is not an
untestability, it is a design defect: convert it to constructor injection. Doing so here was the fix
the architecture rules already wanted, and it recovered nine tests.

**Source:** `docs/reviews/rca-herorace-patch72-2026-08-21.md`.

### For every boolean or enum input a decision consumes, confirm the value is producible on the installed engine

Two round-A findings shared one shape: an input that LOOKS meaningful but cannot vary in the real
engine (a raid-typed MapEvent flag no field battle ever sets; AvoidHostileActions believed to stop
AI attacks when it only gates narrative text and a relation penalty). Both had tests, and the tests
fed the impossible values directly: they proved the branch logic and pinned dead code as coverage.
**Prevent:** name the real producer of every consumed input and verify each consumed value can
occur; a branch whose guarding input cannot vary is dead code wearing a test.

**Source:** docs/reviews/rca-yotthani-camps-2026-08-23.md Class 6.

### CampaignTime factories silently return default in tests; Never is the only nonzero value (camps round C, 2026-08-23)

CampaignTime.Hours/Days/Weeks all multiply by internal statics (TimeTicksPerHour et al.) that only
a live campaign initializes, so in a unit test every factory yields 0 ticks == default, and
CampaignTime.ToString divides by the same zero static. A test that builds a "future" time with
Hours(1000) is comparing default against default and can never fail OR never pass, depending on
polarity; the camps future-start repair test chased a phantom production bug for four iterations
before the tick-statics were read in the decompile. CampaignTime.Never (long.MaxValue, inline) is
the only campaign-independent nonzero CampaignTime; time ARITHMETIC belongs behind service seams
(DaysSince/NowTime) that tests override, never in test-visible expressions.

### For every new test, state what it would do against the pre-fix code, or it is not a regression test

A test written alongside a fix routinely asserts that the NEW call happened without asserting the
OLD one did not, and a predicate over "did the new collaborator get called before X" is vacuously
true when the reverted code never calls that collaborator at all. Both shapes pass green either way
and are counted as coverage. Two of the #510 fix's tests were exactly this, caught only because the
Codex pass built a sensitivity table (test, assertion, verdict against pre-fix) instead of reading
the tests for plausibility.

A ban/invariant test has a second failure mode: the allow-list rots. An exemption row that no
caller ever matches is a comment asserting a protection nothing exercises. Assert that every
allow-list entry is actually OBSERVED, not merely that it names a real method. The #510 gate's
rotted-exemption check went red on its first run against a speculative row added minutes earlier.

**Why missed:** nothing in the 5-agent deep-review set asks "would this test fail against the old
code". Coverage tooling cannot ask it either. **Prevent:** write the sensitivity line in the test's
own comment when the assertion is not obviously discriminating, and for ban tests assert the
allow-list is fully exercised. **Source:** `docs/reviews/rca-settlement-encounter-2026-08-24.md`
findings 9 and the ban-test hardening; technique adopted from Codex review 82.

### A file-vs-compiled-defaults parity test must read the FILE, not the provider's output
A test pinning that a shipped config and its compiled defaults agree is worthless if it obtains the
"shipped" side by calling the provider. TAOM config providers revert to compiled defaults on missing
file, unparseable file, a null-or-empty section, and failed semantic validation. On every one of
those paths the test compares the defaults against themselves and reports green, which is exactly the
divergence it was written to catch. One of the four (`meritBands` null or empty) logs nothing at all,
so even a `_logger.DidNotReceive()` guard cannot see it.
- **Why missed:** the test was written from the provider's interface ("GetConfig() returns the shipped config") rather than from its fallback behaviour, and its own sibling twenty lines above already had the correct shape (raw-text assertions plus logger guards). Reading the neighbour would have been enough.
- **Prevent:** parse the raw file with `JObject.Parse` and compare against `BuildDefaults()`, keyed by a stable identifier (`gradeKey`, `id`) rather than by array index so a reordered file names the band that actually diverged. Keep a separate provider round-trip with `_logger.DidNotReceive().LogWarning/LogError` so a file that fails validation still reddens. Ask of any parity test: what does the "actual" side return when the artifact under test is missing entirely?
- **Source:** docs/reviews/rca-enlistment-standing-2026-08-28.md finding H2 (#520).

### A green validator proves only what that validator checks: read its scope before citing it as a gate
A `/deep-review` action item said to run `tools/validate_all_troop_refs.py` against a change that
swapped five WEAPON ids in `troops_rohan.xml`. That tool cannot see weapons. Its own docstring says
"Out of scope: weapons, arrows, mounts, harnesses", and it filters every reference through
`ARMOR_PREFIX_RE` before checking anything, so it would have printed PASS no matter what happened to
those spear ids. The correct gate was `tools/audit_item_refs.py`, which covers all 3,000-odd
referenced items. Two sessions in one exchange treated the green run as coverage.
- **Why missed:** the tool's NAME reads as general ("all troop refs") and the recommendation was relayed from a subagent's action item without opening the file. This is the same error as inferring a script's blast radius from a flag name instead of from its diff, which happened in the same exchange: a plausible name was taken for verified behaviour twice in an hour. `evidence-over-claims.md` A.4 covers relaying a subagent's claim; it applies to a recommended COMMAND just as much as to a finding.
- **Prevent:** before naming a validator as the gate for a change, open it and confirm the class of thing you changed is in what it inspects. If a tool has a scope narrower than its name, make it say so at the point a human reads the result: `validate_all_troop_refs.py` now prints "Scope: ARMOR ids only ... For those run: python tools/audit_item_refs.py" on SUCCESS, because the failure mode is someone reading PASS and concluding "safe to commit". A validator that is honest only in its docstring is honest only to people who did not need telling.
- **Source:** docs/reviews/rca-enlistment-standing-2026-08-28.md finding L14 and the cross-session exchange that followed it (#520).

### A sweep that returns zero has proved nothing until you have seen it report a known instance
A scan for placeholder names across `ModuleData/` printed "0 suspicious" twice, and both times the
pattern was simply unable to match. It looked for `placeholder` as one word while the data said
`Place Holder`, and for an id shape joined by an underscore (`Castle_E9`) while the value used a
space (`Castle E9`). Four real defects sat in those files through the clean runs: a lord and two
castles shipping under their own ids, one of them translated into twelve languages as *Burg E9* and
*Замок G1*. They surfaced only when a human named one of them out loud.
- **Why missed:** a zero produced by a search that found nothing is byte-identical to a zero
  produced by a search that could never have found anything, and the output does not distinguish
  them. Confidence came from having run a sweep at all, and the second sweep inherited the first
  one's assumption about the separator instead of re-deriving it.
- **Prevent:** seed the sweep with an instance you already know exists and confirm it appears in the
  output before believing the count. Where no instance is known, deliberately over-match first, read
  the false positives, and tighten from there; the over-matching run is the one that tells you what
  the data actually looks like. Sibling lessons: "A zero you did not prove is not a zero" and "A
  green validator proves only what that validator checks", both of which are this same error wearing
  a different hat.
- **Source:** the 2026-08-29 lord identity and placeholder rename pass.

### Narrowing a candidate set invalidates every guarantee the wider set silently provided (#525, 2026-09-01)

The enlistment generator started filtering its donor pool by `default_group`. That one change broke
three implicit guarantees the whole-culture pool had been providing, and the session noticed one:

| Guarantee the wider pool provided | Outcome |
|---|---|
| An in-band donor almost always exists | NOTICED, became a hard level cap |
| Some donor carries a one-handed weapon | MISSED, shipped 15 weaponless kits |
| The next rank's donor is not worse-armoured | MISSED, shipped 17 backwards promotions |

Having caught the first, the session treated the risk as discharged and moved on. It was the same
class of consequence three times over.
- **Why missed:** finding one invalidated invariant feels like completing the analysis. It is
  evidence the analysis is necessary, not that it is finished.
- **Prevent:** when a change narrows a candidate set, write down what the wider set was implicitly
  guaranteeing and check each item separately. The prompt that works: "this pool used to be big
  enough that X was always true by luck; what else was true by luck?"
- **Related:** the same changeset mapped 3 of the 4 `default_group` values in the troop data, so 23
  HorseArcher troops belonged to no pool at all. The repo already has an enum-coverage check, but
  it is written for C# enums; nothing applied it to a Python dict keyed on engine data, and a 1:1
  map reads as complete. Derive the key set from the data and fail on an unmapped value.
- **Source:** #525; RCA `docs/reviews/rca-enlistment-weapons-2026-09-01.md`.

### Code written to fix a review is the least-reviewed code in the changeset (#525, 2026-09-01)

An 11-dimension review of the enlistment kit produced a round of fixes. The independent Codex pass
that followed returned six findings, and TWO of them were defects in that fix round: an armour
progression floor that scored kits by a single stat per item (a body piece contributes body AND leg
armour, so a promotion lost protection in all four zones while the proxy rose), and a
`--seed-missing` repair path that could no longer restore the rescue rosters it exists for.
- **Why missed:** the fixes landed after every dimension had reported. They were verified by
  re-running the gates, which is not the same as being reviewed: a gate confirms the symptom is
  gone, not that the mechanism is sound. The armour floor in particular was ~40 new lines of
  scoring logic that no reviewer of any kind ever read.
- **Prevent:** treat the fix round as a new changeset. Either re-run the review over just the fix
  diff, or hold the independent pass until after the fixes so it reads the tree that would ship.
  The cheap version: for each fix, ask what NEW code it introduced and whether anything checked
  that code rather than its effect.
- **Corollary that caught the same bug twice:** the repo already knew the single-stat trap.
  `rebalance_armor.py:146` carries "arm_armor on capes was invisible to every analyzer
  (_get_primary_stat returned only body_armor), which is the blind spot that let the inversion
  ship." Reusing a helper inherits its documented limitations; read the comment on the thing you
  are reusing, not just its signature.
- **Source:** #525; RCA `docs/reviews/rca-enlistment-weapons-2026-09-01.md` second-pass section.

### A test that derives its own input set cannot fail on a deletion (#525, 2026-09-01)

`EveryCultureWithAnyRoster_ResolvesForEveryAssignmentAndRank` parsed its list of cultures out of the
roster file it was auditing. Deleting every `enlist_vlandia_*` row removed Rohan from the test's own
input and the test stayed green; renaming them to `enlist_rohan_*` made it accept a culture StringId
that does not exist, also green. Either mutation drops runtime Rohan to the neutral default kit,
which is the #431 defect the test was written to prevent.
- **Why missed:** the review verified the test passes and that its assertions are meaningful on the
  current data. Nobody asked which mutation it would survive.
- **Prevent:** a coverage test derives its expected set from an INDEPENDENT authority, never from
  the artefact under test. Here the authority is the troop data. The review question to ask of any
  green test: "name a one-line change to production that this test should catch, and confirm it
  does" -- and for coverage tests specifically, "what happens if I delete a row?"
- **Source:** #525; same RCA.


### A test fixture naming an ENGINE type is an unchecked coverage claim, so resolve the type first

`MemoryStationSamplerTests` pinned `screen='GauntletEncyclopediaScreen'` as its fixture. No such type
exists in v1.4.8: the encyclopedia is a `MapEncyclopediaView` overlay on `MapScreen`, never pushed
through `ScreenManager`, so the feature emits no line for it at all. The name then propagated into
the class doc, the feature doc, the CHANGELOG and the Python twin literal as a *capability claim*,
with a fully green suite behind it.
- **Why missed:** the tests exercise string formatting, and a formatting test cannot distinguish a
  real engine type name from a plausible invention. Both produce the same string. Nine review agents
  read the fixture; only the one that grepped the engine for the identifier found it.
- **Prevent:** any fixture value that denotes an ENGINE type, method, scene, action or asset id must
  be resolved against the installed assembly (`pwsh tools/taom-src.ps1 path <Type>`) before it is
  pinned, and a `BindingVerification` test should name the real member. Corollary for reviewers: when
  a doc claims coverage of N things, pick the one most load-bearing to the feature's purpose and
  resolve it, rather than checking that the list is internally consistent.
- **Source:** deep review of the memory-diagnostics changeset, 2026-09-01; RCA `docs/reviews/rca-memory-diagnostics-2026-09-01.md`.

### Reusing a log token pair across two emit sites inherits its INTERPRETATION, which may invert
`WaitingForSceneLoad` reused `FinishMissionLoadingBegin`'s `polls=`/`waitMs=` pair so one regex
would parse both. The tokens transferred correctly; the meaning did not. On the completed-wait line
`polls=1` means the thread blocked INSIDE frame 1 (the #352 native-spin shape); on the heartbeat,
which is emitted FROM inside a frame, `polls=1` means frame 1 had not arrived yet, so the block is
BEFORE the loop. The triage tool printed the first diagnosis for the second case, handing a false
answer to whoever triaged the next bundle.
- **Why missed:** the reuse was justified on parser convenience and the interpretation came along
  unexamined. The tool's tests all passed, because they tested parsing rather than the conclusion.
- **Prevent:** when a new emit site reuses an existing token format, re-derive what each value means
  AT THE NEW SITE and write both readings down side by side. Where a report draws a conclusion from
  those tokens, the conclusion must branch on the source. Pin both readings with a test each; a
  parse test cannot see an inverted diagnosis. Related: a diagnostic driven BY the loop it measures
  cannot observe that loop wedging, so state the coverage boundary or absence will be read as health.
- **Source:** docs/reviews/rca-stale-character-repair-2026-09-06.md findings 2-3.

### An exclusion needs STRONGER evidence than a confirmation, because nothing downstream re-tests it
When an investigation rules a suspect OUT, that claim is load-bearing in a way a confirming claim is not: no later step revisits an eliminated hypothesis, so a wrong exclusion silently cancels work and survives into the docs as settled fact. Hold every "X is ruled out because Y" to the same standard as a fix: decompile Y, quote it, then write it down.
- **Why missed:** the #557 investigation decompiled five engine types to BUILD its case for a null field, and every one of them supported the conclusion it was already reaching. The one claim that ELIMINATED a competing explanation (campaign-event dispatch order) was the only load-bearing claim never checked against source, and it was wrong in the direction that cancelled a fix the user had explicitly asked for. Confirmations were verified; the exclusion was inferred.
- **Prevent:** before closing an investigation, ask **"which claim here, if false, would change what I build?"** and verify exactly those, exclusions first. In `/deep-review`, keep at least one agent tasked with FALSIFYING the narrative rather than verifying the code. The data-flow agent caught this precisely because it was told to try to disprove the claims, and it had to decompile a type outside the changeset's own API surface to do it, which no code-scoped agent would have reached.
- **Source:** docs/reviews/rca-siege-aftermath-menu-guard-2026-09-07.md, #557.

### A metric that lives behind a mocked adapter needs a numeric test of its own, or it is untested
SmartCavalryAI v1 shipped with 44 green tests and two review passes, and its alignment check could never be true. `FormationAdapter.IsAligned` projected riders onto `Direction.RightVec()`, the axis a line is spread ALONG, and asked for 1.5 m of spread; every service test mocked `IsAligned(...)` to return whatever the transition under test needed, so the suite pinned the state machine's reaction to "aligned" and never asked whether "aligned" could occur. The freeze it caused was the player complaint four months later (#586).
- **Why missed:** ADR-008 lets adapters be "covered via service tests", which is right for a thin wrapper and wrong for a wrapper that COMPUTES a verdict from engine geometry. The verdict was the feature's load-bearing gate and had no test with numbers in it. The feature doc also said "Status: Pending in-game verification" from the day it shipped, and nothing treated that line as a blocker.
- **Prevent:** when an adapter property does arithmetic over engine data (a projection, a mean, a threshold), extract the decision into a pure static and test it against numbers (`LineAlignment` + `LineAlignmentTests`); the adapter keeps only the engine reads. Treat "Pending in-game verification" in a shipped feature doc as an open defect with an owner, not a status.
- **Source:** docs/reviews/rca-smart-cavalry-2026-09-13.md, #586.

### A formula that branches on a class gets a verified constant and a test per class
The ranged-troops page computed `WeaponInaccuracy` as `(100 - accuracy) x (1 - 0.0009 x skill)` for bows AND crossbows. The first review had verified `BowAccuracy` (-0.0009) because the question was about bows; the crossbow factor rode along, and `CrossbowAccuracy` is -0.0005 (`DefaultSkillEffects.cs:254`), so every crossbow row was 6 to 9% too tight until the second review asked for the crossbow value by name (#582 follow-up, 2026-09-13).
- **Why missed:** one formula shape was tested, not one value per branch; a verified neighbour felt like a verified number.
- **Prevent:** when a formula takes a class, weapon type or culture as input, the constant for EACH branch is read from the decompile and pinned by its own test (`ACCURACY_FACTOR = {"Bow": 0.0009, "Crossbow": 0.0005}` and a test per key). A review prompt that names the branch it wants checked gets it checked; one that says "verify the formula" gets the branch the author already knew.
- **Source:** `docs/reviews/rca-ranged-troops-report-2026-09-13.md` finding 1
### Assert in the frame the consumer reads, on values a real input produces
`SubtractResultFramePenalty` promised an exact integer-slot cost and its tests checked `ResultNumber` within 0.01 in float. The engine reads `(int)ResultNumber` (`PartyBase.PartySizeLimit`), and `(B - p/s) * s` is not `B*s - p` in float, so Gondor's real 0.025 party-size feat turned an intended 70 into 69.99999 (read 69) and the promised floor of 1 into 0.99999 (read 0). Every tolerance assertion passed; the defect lived on the far side of a truncation the tests never performed. Shipped 2026-07-17, reviewed twice, found by Codex review 105 executing the installed struct with the shipped feat value.
- **Why missed:** the tests were written against the algebra (divide the factor back out) with a tolerance that forgives exactly the error that matters, and with a round 0.25 factor that happens not to cancel badly; nobody ran the feat values the game actually ships.
- **Prevent:** when a method's contract is stated in the consumer's frame (an integer cap, a truncated count, a rounded price), the test performs the consumer's cast and asserts equality there, and the data rows are the shipped constants (`TaomCulturalFeats` factors), not round numbers. A tolerance assertion on a float that a consumer truncates is not a test of the contract.
- **Source:** Codex review 105, 2026-09-13, `docs/reviews/rca-black-numenorean-confinement-2026-09-13.md` finding 10.

### A finite guard lives in one layer; a caller's pre-filter can make the tested branch dead (#591, 2026-09-13)
`PlateAlphaPolicy.TextAlphaFor` answers 1 for a non-finite plate alpha and has a unit test saying so. Its only production caller, the settlement plate widget, returned early on the same condition one line before the call, so the tested branch could never run and a poisoned frame would have left the name text at whatever vanilla wrote instead of restoring full alpha. Polarity was right in both places; reachability was wrong.
- **Why missed:** the guard was added in the entry point "for safety" after the policy already carried one. The policy is unit-tested in isolation and the widget cannot be constructed in tests (it needs a live `UIContext`), so nothing exercised the caller's path. Per-file review sees a correct policy and a correct-looking widget.
- **Prevent:** a NaN / finite decision belongs to exactly one layer, the one with the test. When a tested branch has a single untestable caller, read that caller for a pre-filter on the same condition and delete it there. In review, trace every guarded policy method to its call sites and ask which inputs can actually reach the guard.
- **Source:** #591 deep-review data-flow agent, `docs/reviews/rca-settlement-nameplate-relation-2026-09-13.md` finding 3.

### An engine event that grows a phase index needs one guard test per TAOM subscriber, and the subscriber list comes from grepping the event, not from the port's diff
v1.5.0 turned `CampaignEvents.OnCharacterCreationIsOverEvent` into `MbEvent<int>` fired ten times (index 0..9; vanilla's Advanced Starting Options applies the chosen start at 8). The 1.5.0 port guarded the three subscribers it knew about on phase 9. Trunk had added a fourth, `KingdomJoinOfferBehavior`, after the fork; only the compiler noticed (`Action<int>` refuses a parameterless handler), and nothing pinned the index on any of the four.
- **Why missed:** the port worked from its own file list, and "it compiles" was the only gate. That gate catches a missing parameter and says nothing about a handler guarded on the wrong phase, which would run ten times or never with no error.
- **Prevent:** `grep -rn OnCharacterCreationIsOverEvent Main/` is the checklist for this event, run at every engine bump and whenever a subscriber is added. Every subscriber's handler is `internal` and gets a `_BeforeTheLastPhase_DoesNot...` DataRow test over 0..8; where the handler needs no engine object, add the positive test at 9, the once-across-ten-phases test and the swallowed-exception test (`KingdomJoinOfferBehaviorTests` is the shape).
- **Source:** `docs/reviews/rca-v1.5.2-compile-2026-09-14.md` finding 2 (deep-review completeness agent).

### A weight that competes in an engine MaxBy gets an ordering test against its competitors before the data is tuned
The culture-doctrine slice shipped four TAOM `TacticComponent` weights and a JSON of per-culture multipliers on the nine vanilla tactics, with 19 weight tests asserting monotonicity, clamps and zero cases. Two of the four doctrine tactics could never win: Rohan's `FrontalCavalryCharge*2.0` used the identical formula as `CavalryDominance*1.3`, and the Elven `DefensiveEngagement*1.5` out-weighed the ring whenever the infantry stood near the high ground. The engine picks by `MaxBy(weight * 1.5 if current)` every 5 s (`TeamAIComponent.cs:301`), so a doctrine is only as real as its margin over the rows beside it.
- **Why missed:** the tests pinned each function's own shape; nothing computed the vanilla weights the function competes with, and the multipliers were authored by feel with the formulas open in another window. The in-game A/B would not have caught the Rohan case either: vanilla `FrontalCavalryCharge` shows the same behaviours the criterion looked for.
- **Prevent:** when a new weight enters an engine `MaxBy` (tactic weights, behaviour weights, any priority the engine already scores), write a test-side reference of the competitors' formulas at their nominal scores with line citations (`VanillaTacticWeightReference`), then one test per shipped data row asserting the intended winner beats every competitor by the engine's hysteresis at a canonical input (`ShippedDoctrineOrderingTests`). Tune the data to the test, not the test to the data.
- **Source:** `docs/reviews/rca-culture-doctrine-2026-09-16.md` finding 4 (extensibility agent), #608.

### An A/B instrument is wired and tested in the OFF arm first
The `[Doctrine]` status line, the only per-battle record of which tactic each team ran, was enabled at the end of the doctrine's `Apply()`, which runs only when the feature toggle is on. The A/B protocol written in the same session compared "toggle off, three runs" against "toggle on, three runs" on that line; the off arm would have produced nothing.
- **Why missed:** the flag was set where the code path was convenient rather than where the protocol needed it, and the protocol was written after the code.
- **Prevent:** a diagnostic that an A/B protocol reads is gated on its own debug toggle only, never on the feature toggle; when writing the protocol, name the line each arm produces and check the code path that produces it in the arm where the feature is off.
- **Source:** `docs/reviews/rca-culture-doctrine-2026-09-16.md` finding 2 (data-flow agent), #608.

### A gate that reads what the gated action changes cancels itself at the next decision
`TwoLineWall` and `Envelop` returned 0 under 80 and 60 infantry, read from the LARGEST infantry formation. Both tactics split the infantry on apply (2/1/2/1, 3/1/2/1), so at the next 5 s `MakeDecision` the largest formation held half or a third, the gate read 0, the plain tactic took the team and its 1/1/2/1 recount merged the lines back. On 80 to 179 foot the doctrine could never hold for more than one decision. The ordering test passed because its canonical snapshot carried the pre-split total.
- **Why missed:** the snapshot field was written for "is there infantry" and reused for "how much", and nobody asked what the tactic itself does to the number it gates on. The A/B cells were all above the bands.
- **Prevent:** for every gate on a count or ratio, ask whether the gated action moves that number (a split, a merge, a transfer, a charge that thins the front) and gate on the invariant (the class total, the team's count) instead. Add the post-action snapshot to the tests: build the state the action leaves behind and assert the gate still passes.
- **Source:** `docs/reviews/rca-culture-doctrine-phase-c-2026-09-17.md` finding 1 (analysis agent), #608.

### A TAOM tactic that refines another TAOM tactic needs an edge above the engine's hysteresis, and the ordering test must compare TAOM to TAOM
`TwoLineWall = ShieldWall * 1.05` and `Envelop = InfantryMass * 1.1` were written as tie-breaks. `TeamAIComponent.MakeDecision` keeps the current tactic unless a challenger beats it by 1.5x (`TeamAIComponent.cs:301`), so the moment the plain tactic held the team the variant could never take it back: a one-way ratchet with no error. `ShippedDoctrineOrderingTests` compared every TAOM row against the VANILLA rows only.
- **Why missed:** the sticky factor was in the test for the vanilla competition and treated as a vanilla concern; two TAOM tactics on one culture were a new shape.
- **Prevent:** a variant that should win while its gate passes gets an edge above 1.5x (`GatedEdge`), and the ordering test has a TAOM-versus-TAOM section: for each pair on one culture, the intended winner at each canonical army beats the other by the sticky factor, and a closed gate is exactly 0.
- **Source:** `docs/reviews/rca-culture-doctrine-phase-c-2026-09-17.md` finding 2 (logic agent), #608.

### The rows a plan does not name are still armed: pin the applier's defaults, not only the plan
`TacticComponent.SetDefaultBehaviorWeights` arms `BehaviorCharge`, `PullBack`, `Stop` and `Reserve` at weight 1 on every apply (`TacticComponent.cs:581-587`), before the plan's rows. `DoctrinePlansTests` proved no foot row named a vanilla chaser; the default `BehaviorCharge` (closest formation of any class) sat under every one of them and would have taken over the moment its weight beat the active TAOM behaviour.
- **Why missed:** the plan tests read the plan; the applier's reset-then-default sequence is engine code the plan never mentions.
- **Prevent:** when a TAOM row exists to REPLACE a vanilla behaviour, the applier zeroes the vanilla one in the same case, and an IL test on the applier pins the zero (`BehaviorWeightApplier_FootChargeRow_DisarmsTheEngineDefaultCharge`). A test on the data cannot see a default the engine applies.
- **Source:** `docs/reviews/rca-culture-doctrine-engagement-2026-09-17.md` finding 7 (data-flow and logic agents), #608.

### A rule written from an in-game observation is tested against the engine fact behind it, by an agent asked to break it
The first A/B gave two observations ("they run to the hill", "they chase the horse") and the first cut answered each with a number that fit the picture: a 60 m cap on a point the engine picks in a square scaled to the enemy's distance, a march ended by "any enemy" inside 50 m, a 40 m brace. Each was pinned by a unit test of its own arithmetic and each was wrong in the battle: the engine's point is 150 m out at deployment range, a scout at 45 m ended the march for good, 40 m is three seconds.
- **Why missed:** the tests proved the rule did what it said; nobody asked what the engine would feed it.
- **Prevent:** for each rule that answers an observation, write the engine fact it depends on (which list, which query, which speed) beside it, and run the adversarial battle-logic pass (the agent asked to make the AI do something stupid) before the rule ships; the standards, engine-signature, performance and data-flow passes are not asked that question.
- **Source:** `docs/reviews/rca-culture-doctrine-engagement-2026-09-17.md` findings 1, 6, 8, #608.

### A diagnostic's definition of done includes the second run
The `[CareerPerks]` stat lines dedupe on a singleton service so a spawn logs once per distinct set of values; without a reset at mission end the second battle of a session logged nothing at spawn, which is the re-test loop the feature doc tells the tester to use.
- **Why missed:** the dedupe was designed against one battle's stream of stat updates; the singleton's lifetime is the process.
- **Prevent:** every dedupe, latch or "already logged" flag on a `Reuse.Singleton` gets a reset at the session or mission boundary and a test that the second run logs again (`ResetDiagnostics_ClearsTheDedupe_SoTheNextSpawnLogsAgain`).
- **Source:** `docs/reviews/rca-career-perks-2026-09-17.md` finding 6, #613.

### A gate exists only if its entry point reaches it: test through `main()`, and pin reachability structurally
`validate_moduledata.py` gained `missing_collision_body_issues` (#599) with unit tests, a `--code MISSING_COLLISION_BODY` line in the commit hook, a `CommitGateCoverageTests` entry and docs saying the hook, the MCP tool and `/verify` all saw it. `main()` never called it, so from 2026-09-15 to 2026-09-18 the #352 infinite-load gate blocked nothing while every test stayed green (#622). Same family as the #591 lesson above (a tested branch its production caller never reaches), now a recurrence.
- **Why missed:** the pass's tests called the function directly, and `CommitGateCoverageTests` checked that each code string appears in source; neither asked whether the entry point calls it. Presence in source was read as reachability, and the docs described the intended wiring rather than the shipped one.
- **Prevent:** every gate gets one test that drives the real entry point (`main()` under `--code <CODE>`, asserting the exit code the hook acts on, 1 to block), and a structural test pins the call graph: `CommitGateCoverageTests.test_every_issue_pass_is_reached_from_main` fails for any `def <x>_issues(` that `main()`'s body does not call (it fails on the pre-fix validator). A doc sentence naming who runs a gate is a claim to check against the call site, not the plan.
- **Source:** #622, deep review 2026-09-18, `docs/reviews/rca-deep-review-overhaul-2026-09-18.md`; #591 for the first instance.

### A guard must judge the real data, before synthetic placeholders are merged into it (#617, 2026-09-18)
`rebalance_ranged_ladders.py` checked "every ladder id the rosters will name exists in the launcher index" after merging `retired_ladder_launchers` placeholders into that index. The retired-id regex also matches current `t<N>` ids, so a cell no file defined (the generator never ran, or an Armory reinstall removed the items) became a placeholder and passed: `--apply` pointed more troops at it with exit 0, and a deleted items file read clean while every archer would spawn bowless.
- **Why missed:** the placeholder merge was added above a guard written before it existed, and its tests used retired band ids only; nobody re-read the guard against the new input.
- **Prevent:** when code adds synthetic entries (placeholders, defaults, fallbacks) to a collection a later guard reads, run the guard on the real collection first, or keep the two apart. Write the test with the synthetic shape colliding with a real one: a planned id missing, a deleted source file.
- **Source:** `docs/reviews/rca-ranged-rebalance-second-review-2026-09-18.md` finding 1.

### A byte-compare test on a tracked text file needs a `.gitattributes` eol pin (#627, 2026-09-19)
`HowdahPrefabTests` compares the repo snapshot of an Armory prefab with the live file byte for byte. The snapshot was LF only because a tool wrote it; with `core.autocrlf=true` and no rule for `*.xml`, a clone or branch switch checks it out CRLF and the test fails with a false alarm whose remedy churns line endings (sibling snapshot files already check out `w/crlf`).
- **Why missed:** the test was verified on the file as written, never on the file as git would check it out.
- **Prevent:** any test that compares a tracked text file's bytes with something outside git gets a `text eol=<x>` row in `.gitattributes` in the same change; check it with `git check-attr text eol -- <path>`. Otherwise compare with line endings normalised.
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md`, #627.

### A data pin covers the contract its consumer reads, not only the values the change edited (#627, 2026-09-19)
The first `HowdahPrefabTests` pinned the geometry the rebuild changed (moveable bodies, floor height, frame and rail placement) and nothing the C# depends on: the root entity name `GameEntity.Instantiate` asks for, the machine and seat scripts it casts to, the `visible_only_when_editing` masks that keep marker meshes out of battle. A rename, a dropped script or a lost mask passed all seven tests and failed only at runtime.
- **Why missed:** the tests were written from the diff, not from the consumer.
- **Prevent:** before writing a data pin, list what each consumer reads from the data (names, scripts, flags, tags) and pin those, with the name shared through one constant the code and the test both use (`ElephantConfig.HowdahPrefabName`).
- **Source:** `docs/reviews/rca-howdah-prefab-review-2026-09-19.md`, #627.

### A smoke step that proves an engine decision names the game mode whose model makes it
`elk.md` told the tester that a troop killed by the elk's Blunt charge proves the engine honours `CanKillEvenIfBlunt`. It named no game mode, and the mode a tester reaches first cannot fail the step: Custom Battle registers `DefaultAgentDecideKilledOrUnconsciousModel` (v1.5.3 `CustomGame.cs:102`), which answers killed for every downed agent, while only the campaign's `SandboxAgentDecideKilledOrUnconsciousModel` reads the weapon flags.
- **Why missed:** the step was written from the campaign model's code, and a smoke list reads as mode-neutral unless it says otherwise.
- **Prevent:** when a smoke step is there to prove an engine DECISION (killed or wounded, a morale roll, a capture), find the model that decides it in each game mode (`AddModel` in `CustomGame` and the campaign starter) and name the mode whose model can give the other answer. If no mode can, the step proves nothing; say so instead. When the model ROLLS (killed or wounded is a survival roll even with `CanKillEvenIfBlunt`), one outcome proves nothing either: say how many trials settle it and which result would (Codex, 2026-09-23: the step first demanded "killed, not wounded", which a correct build can fail).
- **Source:** `docs/reviews/rca-elk-delta-2026-09-23.md` F5 (#636).

### Pin an id that crosses into unversioned data as a literal, and build the data test's rows from the constant (#646, 2026-09-23)
`AnimaliaConfig`'s Monster and action-set ids were tested only against a service built from the same constants, and
the wiring tests checked the Armory against their own literals. A typo in a constant would have passed every test and
never attached a tree, and the first-tick log reads "0 elk(s)" in a normal Custom Battle anyway.
- **Why missed:** each test passed for a real reason inside its own file; none linked the constant to the data.
- **Prevent:** pin such a constant against a literal once, and build the rows of the test that reads the live data
  from the constant, so the data check also proves the code names what the data declares.
- **Source:** `docs/reviews/rca-animalia-2026-09-23.md` row 4.
### A Harmony state pair needs one test through the real Prefix, and a trace test must reject the fallback text
Plan 012's Prefix/Postfix pair was pinned by a reflection test of the Prefix's signature and by
Postfix tests fed a hand-made `__state`. A Prefix hard-coded to `true` (the per-frame flood back)
or to `false` (every real lower silenced) passed all eight tests. The lowered-line test accepted
any `callers:` text, so a helper between the Postfix and `TraceWithCallers` (which skips exactly
two frames), `callers: <none>` or `callers: <unavailable>` all passed.
- **Why missed:** the tests were written from the plan's test list, which named the Prefix test
  after what the Prefix should do while asserting only its shape. Nobody ran a mutant.
- **Prevent:** for every `__state` pair, add one test that calls the real Prefix and passes its
  output to the Postfix, in whatever engine state the test host can reach. For a trace or log
  assertion, also assert the fallback strings are absent and that the first caller is not the
  patch class itself. Prove both with a mutant run (`__state = true`; a helper hop), per "If you
  didn't watch the test fail, mutate the code until it does".
- **Source:** `docs/reviews/rca-loading-window-trace-per-frame-2026-09-24.md` findings 3 and 4 (lens 4, lens 5, Codex P3-1 and P3-2).
### Every existence guard in a resolver gets a test that fails it (plan 008, 2026-09-24)
`GameAssemblies.ResolveGameDir` checks three inputs: the override must hold `Bannerlord.exe`, the game dir must exist, and so must the build folder. Six tests covered each input's happy path. Deleting the override's `File.Exists` check, or the game dir's `Directory.Exists` check, left all six green. The change had also turned a set-but-missing `BANNERLORD_GAME_DIR` from a skip into a fallback, and no test pinned that.
- **Why missed:** `tests.md` "Skip-Guard Exhaustion" asks for one test per guard in each direction, but it was read as a rule for skip guards, not for a resolver's guards. The plan's test table said "every cell" and counted inputs, not guards.
- **Prevent:** for each guard in a resolution chain, write the test where that guard alone fails and the chain must fall through. Prove it by deleting the guard and watching exactly that test go red.
- **Source:** `docs/reviews/rca-binding-gate-no-silent-skips-2026-09-24.md` F3.

### A test that reads a repo file uses `RepoPaths.RepoPath`, never a new private repo-root walker (plan 008, 2026-09-25)
`BindingGateRunSettingsTests` added a private `FindRepoRoot` that walks up from the working directory to `TAOM.sln`, making it the 35th file in `TAOM.Tests` to search for `TAOM.sln`, while `TAOM.Tests/Infrastructure/RepoPaths.cs` resolves the root from `[CallerFilePath]` with no filesystem walk. This is the third review to fix the same duplication.
- **Why missed:** a new test is modelled on its folder's neighbours, and most of them still carry the old walker, so copying looks like following convention.
- **Prevent:** before writing a helper in a test, grep `TAOM.Tests/Infrastructure/` for one. A repo-file test imports `using static TAOM.Tests.Infrastructure.RepoPaths;` and calls `RepoPath("dir", "file")`. Because this is a repeat, the locator consolidation (TEST-L5-03) should end with a ratchet test that fails when the count of private `TAOM.sln` walkers grows.
- **Source:** `docs/reviews/rca-binding-gate-no-silent-skips-decisions-2026-09-24.md` R8; earlier `rca-field-commission-races-2026-09-17.md` F3 and `rca-race-fertility-2026-09-19.md` F2.
### A pin or guard test proves the identity its name claims, and is tested against the spellings it must reject (plan 010, 2026-09-24)
`BannerlordRefAsmVersion_PinnedGameVersion_IsTheSameGameBuild` asserted only that the BUTR version starts with `1.5.3.`, while its name, the workflow header and the CHANGELOG said it pinned the Steam build. BUTR publishes several builds of one game version, so a same-label hotfix would have left CI on the old build with nothing red. Its sibling guard read only a `Reference`'s `Include` and `Exclude`, so the usual `<HintPath>$(GameFolder)\...</HintPath>` spelling passed.
- **Why missed:** both tests were written from the current data (a one-part pin file, `%(Identity)` HintPaths) and the plan's prescribed assertions, not from the failure each was named after.
- **Prevent:** before naming a pin test, write down what identity the consumer needs (here the engine changeset, `ApplicationVersion.DefaultChangeSet`) and assert that, not a label that only usually implies it. For a guard over project or data files, add one fixture test per spelling it must reject and prove it by mutation.
- **Source:** `docs/reviews/rca-ci-on-hosted-windows-2026-09-24.md` F1, F2.

### A rule's list of failure signatures comes from the run log, not from the expected failure (plan 010, 2026-09-24)
`tests.md` told authors that an untagged game test fails on CI with a `NullReferenceException` from a TaleWorlds frame. The executor's own first stub run had also failed with `FileNotFoundException` for module assemblies, a `TypeInitializationException` wrapping one, and an NRE from a TaleWorlds attribute constructor. A future test failing the second way would not match the rule.
- **Why missed:** the rule was drafted from the mechanism (stub bodies throw) before the run that measured it, and the log was not re-read afterwards.
- **Prevent:** when a rule or doc lists how something fails, grep the run log for every distinct exception type (`grep -o "System\.[A-Za-z.]*Exception" | sort | uniq -c`) and list each one.
- **Source:** `docs/reviews/rca-ci-on-hosted-windows-2026-09-24.md` F4.

### A rule sentence keeps its decision's modality and is checked against the corpus it governs (plan 010, 2026-09-24)
D45 let one test class carry `RequiresGame` on a single method. The sentence added to `tests.md` said "tag only the method that needs the game" whenever the class's other tests run on the stubs, which is true of every mixed class, so it ordered what the decision only allowed and contradicted the class-level tags already on every class whose other tests pass on the stubs.
- **Why missed:** the sentence was written from its one example; nobody counted how many existing files it would mark as wrong.
- **Prevent:** when a rule gains an exception, keep the decision's verb (allows, may) and run a quick count of the files the new sentence governs; if the count of files it would call wrong is not zero, the sentence is an order and needs a decision of its own.
- **Source:** `docs/reviews/rca-ci-on-hosted-windows-decisions-2026-09-24.md` C2.
### A guard test needs an input that makes it fire
Three checks in plan 018 could not fail: the kernel test pinned both runner calls but not `Modules = modules;`, the one hand-off between them, so deleting it kept the suite green while every hook returned early; the `OwnsSaveData` IL check ran only over a behavior with an empty `SyncData`; and the reader's LF test read a repo file that is already LF on this working copy, so removing the CRLF normalisation changed nothing.
- **Why missed:** each test was written from the code it guards, not from the mutation it must catch; a null guard, an empty input set and an already-normal input all turn a missing behaviour into a pass.
- **Prevent:** for every new guard test, name the one-line mutation it must catch (delete the hand-off, give the set a persisting member, feed CRLF), and run that mutation once before committing. When the real input set has no member that trips the check, add a positive control from elsewhere in the codebase (`FieldCampCampaignBehavior` for the IL check).
- **Source:** `docs/reviews/rca-composition-root-first-steps-2026-09-24.md` findings 3, 15 and 16; lens 4 and Codex P3 (plan 018).
### An engine fact a hardcoded name depends on gets a `BindingVerification` test against the installed DLLs, not a one-time STOP check (plan 007, 2026-09-24)

PatchShield's `"ManagedCallbacks"` exclusion saves about 46 s of loading screen only while the engine's callback shims live in that namespace. The plan checked it once, by hand, as a STOP condition, and its one test asserted the literal string. An engine bump that moved the shims would have brought the cost back with every test green. A `ReflectionSiteBindingTests` row would not have caught it either: its `ResolveType` falls back to a simple-name search that tolerates a namespace move.
- **Why missed:** the plan called the runtime namespace "structurally untestable", which is true only of the Harmony half (`GetAllPatchedMethods` needs a running game). The type half is reflection over DLLs the test bin already holds (`TAOM.Tests.csproj` copies `TaleWorlds.*.dll`).
- **Prevent:** when a change hardcodes a namespace, type or member name that must match the engine, add a `[TestCategory("BindingVerification")]` test that loads the installed assembly, selects the targets the way the production code does, and asserts the hardcoded name still matches them; prove it RED by misspelling the name. `/verify-bindings` then re-runs it at every engine bump.
- **Source:** `docs/reviews/rca-patchshield-skip-callback-shims-2026-09-24.md` finding 7; `PatchShieldPolicyTests.IsExcludedTargetNamespace_InstalledCallbackShimTypes_ReturnsTrue`.
### A test that a finalizer preserves the throw site uses an exception that was actually thrown
Plan 006's `Native2ManagedBridgeTests` checked the native-capture-off path with `new InvalidOperationException(...)` and asserted only `AreSame`. `RethrowStackPreserver.PreserveForRethrow` returns at once for an exception with no stack trace, so the test passed unchanged when the preserve call was mutated to a bare `return exception;`, the exact violation `harmony-patches.md` forbids. The fixed test throws and catches first and asserts `Data` holds `TAOM.ThrowSite`; the same mutation now fails it.
- **Why missed:** the fixture was built to reach the branch, not to exercise the callee's precondition; `RethrowStackPreserverTests` already documents the unthrown no-op, and nobody read it against the new test.
- **Prevent:** when a test's assertion depends on a helper's effect, read the helper's early returns and give the fixture the state that gets past them (a thrown exception, a non-empty list, a live frame). Then mutate the call away once and watch the test go red.
- **Source:** `docs/reviews/rca-crash-capture-boot-cost-2026-09-24.md` F1, plan 006.

### An allowlist pin names its members independently of the production list
`Native2ManagedTargetsTests` resolved `Native2ManagedTargets.All` and compared the count with `All.Count`, and the size test checked only an upper bound, so an empty list passed every test while the patcher attached nothing (Codex, plan 006).
- **Why missed:** the plan prescribed the self-referential check; a resolve-everything test reads as coverage.
- **Prevent:** pair every "each entry resolves" test over a curated list with one that states the expected members literally (`CollectionAssert.AreEquivalent`), so removing or swapping an entry fails a test and the change has to be made in two places on purpose.
- **Source:** `docs/reviews/rca-crash-capture-boot-cost-2026-09-24.md` F9.

### A test that pins an engine name looked up by string carries `[TestCategory("BindingVerification")]`
The two new plan 006 tests that resolve engine members (`Native2ManagedTargetsTests.All_ResolvesEveryShimAgainstTheInstalledEngine`, `Patch37TargetShapeTests`) had no category, so `/verify-bindings`, which an engine bump runs as `--filter TestCategory=BindingVerification`, skipped them; a renamed shim would have cost one warning line at launch and a quietly smaller capture list.
- **Why missed:** the category is a convention (62 of the 73 test files that call `GameAssemblies.EnsureLoaded` carried it at `6fe83bca`), not a gate, and the reflection catalogue row was filed under the "not engine drift" category D.
- **Prevent:** any test that resolves a TaleWorlds member by name gets the category, and its catalogue entry goes where engine reflection lives (`reflection-sites.md` category A or B), never category D.
- **Source:** `docs/reviews/rca-crash-capture-boot-cost-2026-09-24.md` F6.

### A smoke step for an off switch needs an input that still fires while the switch is off
Plan 006's owed check for the live master toggle was "turn Enable Crash Capture off; the next dev-trigger throw is not captured". Both dev triggers return before throwing when that toggle is off, so the check passes whether the finalizer gate works or not. No trigger throws inside a callback shim either, so the native toggle had no in-game check at all, while the feature doc claimed dev-trigger coverage of the Native2Managed attach.
- **Why missed:** the step was written from the toggle's hint, not from the trigger's code; "nothing happened" reads as success.
- **Prevent:** for a step that proves a gate is OFF, read the input's code and confirm it still produces the event with the gate off; if the input reads the same gate, the step proves nothing. Name which catch point each trigger reaches before claiming it covers a component.
- **Source:** `docs/reviews/rca-crash-capture-boot-cost-2026-09-24.md` F4 (Codex and lenses 1, 4, 5 agree).

### A hook that hands its work to a lazily resolved service needs one test with that service reachable
Plan 006's bridge and `CrashReportPatchHelper` tests all ran with `IoC` unconfigured, so `HandleAndSwallow` always took its hand-back fallback. Four mutations survived the whole branch: the bridge returning the raw exception instead of the helper's result (it would never swallow), the off-main verdict computed after the capture or not at all, the helper's `return null` changed to a hand-back, and `Finalizer` passing 0 instead of the hook's recorded id. A hand-written `RecordingCrashService` put into the helper's private cache by reflection kills all four, plus the toggle-off guard.
- **Why missed:** the review record called the swallow path "not reachable from a test", which was true only of the MCM read; the fallback tests were green, and green read as covered.
- **Prevent:** for any static hook that resolves its service lazily (`IoC.Resolve` cached in a static), add a fake the test can install and clear (`[TestCleanup]`), and assert what the service received (arguments, and the state it observed at call time), not only what the hook returned. Run the mutation list from the review against the new tests before calling the gap closed.
- **Source:** `docs/reviews/rca-crash-capture-boot-cost-decisions-2026-09-24.md` F2 (lens 4 M1, lens 1 LOW-4).
### A hook that cannot finish outside a campaign is testable up to its first engine read: throw a sentinel from the argument before it (plan 014, 2026-09-24)

`EnlistmentBehavior.OnGameLoaded` calls `_normalizer.Normalize(_playerParty.GetMainHeroId(),
CampaignTime.Now.ToDays)`, and `CampaignTime.Now` needs a live campaign, so plan 014 declared the
load hook untestable and pinned only the new-campaign hook. The load edge, the one the CHANGELOG led
with, had no test. C# evaluates arguments left to right, so a substitute whose `GetMainHeroId()`
throws a private sentinel exception stops the hook after the reset and before the engine read.
`GameLoad_OnTheHost_ResetsTheSessionCaches_BeforeNormalizing` asserts the sentinel, the reset, and
their order with `Received.InOrder`.

- **Why missed:** "calls the engine" was read as "cannot be unit tested", for the whole method.
- **Prevent:** before calling a hook untestable, find the first statement that touches the engine
  and ask what an adapter call evaluated just before it can do: throw a sentinel there and assert
  everything that ran first. Prefer this to reflection or to moving an engine read.
- **Source:** Codex review of plan 014 (gpt-6-astra, ultra), observation 1;
  `docs/reviews/rca-enlistment-session-scope-2026-09-24.md` finding 4.
### A gate moved into new code is new code: re-check its NaN polarity where it lands (plan 015, 2026-09-24)
Plan 015 moved `BoneCheck`'s range gate from `FindBoneInRange` into `CheckTargets` so it runs before the native `GetSkeleton` fetch. The line came across as it was, `if (LengthSquared > _maxRangeForCheck) continue;`, an inverted early exit that a NaN visuals frame passes, so a corrupt frame paid the very wrapper the move was meant to save. This is the fourth shipping of the NaN-gate category (see "Write engine-float decision gates as positive requirements" above).
- **Why missed:** a relocated line reads as already reviewed, and the NaN sweep is framed around gates a change writes.
- **Prevent:** when a change moves, extracts or reorders a comparison on an engine float, treat it as a new gate: rewrite it as a positive requirement (`if (!(d <= gate)) continue;`) and add the NaN test for it in the same commit.
- **Repeat, same branch, same day:** the decisions commit reordered `BoneCheckDuringAnimation.Tick`'s window-end gate and shipped it with no NaN test. Where the positive form would change behaviour, parity may keep the inverted form, but the NaN test is still owed. Promoted to one line in `.claude/rules/csharp-architecture.md`, because this lesson did not load while the C# was edited.
- **Source:** `docs/reviews/rca-warg-tick-costs-2026-09-24.md` F1; repeat `docs/reviews/rca-warg-tick-costs-decisions-2026-09-24.md` F8.

### An IL rule test fails on a body it cannot read, and ships a control it must reject (plan 015, 2026-09-24)
`WargTickCostTests` scanned per-tick methods for `IoC.Resolve` one level down, but caught `FileNotFoundException` and returned no calls, so a helper whose locals named a `TaleWorlds.MountAndBlade.View` type was never scanned in a filtered run. Its "scans into a reused buffer" tests checked only the overload's arity, which `GetNearAliveAgentsInRange(60, agent, new List<Agent>())` satisfies. Both could not fail for the regression they were named after. Same family as "An audit query that reports zero found needs a positive control".
- **Why missed:** "cannot read" was treated as "nothing to find", and each test pinned the old code's symptom (the two-argument overload) instead of the property (no allocation per call).
- **Prevent:** an IL or reflection rule test loads what it needs (`GameAssemblies.EnsureLoaded()` in `[ClassInitialize]`). An IL rule test also fails on an unreadable body in scope (inconclusive only when no game install resolves) and carries a small fixture class the rule must reject, asserted in its own test; a plain `GetFields` or `GetMethods` check has no body read that can fail open.
- **Source:** `docs/reviews/rca-warg-tick-costs-2026-09-24.md` F2 and F3 (Codex P3s).

### An equivalence test for a periodically rebuilt index queries it stale (plan 015, 2026-09-24)
Plan 015 dropped `SpatialGrid`'s z cells and claimed every scan returns the same set. That holds only for a grid built from the positions being queried; the production grid is rebuilt every 2 s and queried with live positions, so a column now returns an agent that moved up or down into the sphere since the rebuild, which the old z cell was never probed for. The brute-force test rebuilt the grid before every query and could not see it.
- **Why missed:** the proof and the test both modelled a fresh index; build-time cells against query-time positions was never a case.
- **Prevent:** when a change alters how a cached or periodically rebuilt structure is keyed, test it build, then mutate, then query without rebuilding, against the base version's result, and state any difference in the CHANGELOG.
- **Source:** `docs/reviews/rca-warg-tick-costs-2026-09-24.md` F4 (Codex P2).

### Try a substitute-driven test before an IL rule, and name an IL rule for what a call list shows (plan 015 decisions, 2026-09-24)
Plan 015's decision 5 moved `BoneCheckDuringAnimation.Tick`'s skeleton fetch inside the hit window. The builder wrote "no test can call `Tick`" and pinned the change with an IL rule, `Tick_BeforeTheHitWindow_FetchesTheAttackerSkeletonOnlyAfterTheProgressTests`, which compared call positions. `IlCallScanner` yields calls, not comparisons or branches, so a `Tick` that read the progress, fetched the skeleton, then tested the bounds passed it; a mutation run confirmed it. A one-line spike then showed `Tick` runs fine with `default(ActionIndexCache)` and substitutes. The companion no-resolve rule matched `IoC.Resolve` only, so `IoC.ResolveAll` escaped it. Third shipping of this class (harmony-il "An IL call-presence test does not pin control flow"; this branch's first-review F3).
- **Why missed:** the untestable claim was inherited and never tried, which left the IL scan as the only tool; the test was then named for the goal (the branch) instead of what it checks (the order), and its predicate was written from the call the old code made.
- **Prevent:** before settling for an IL rule, write the substitute-driven test and run it; only a real failure (the exception text) justifies the IL route. An IL rule's name and summary say only what a call list can show (present, absent, count, order), never "inside the branch"; if the property is a branch, the test must execute it. Match the whole lookup surface a rule forbids (`Resolve` and `ResolveAll`), with a control for each.
- **Source:** `docs/reviews/rca-warg-tick-costs-decisions-2026-09-24.md` F1 and F4 (Codex P3-1, all six lenses).
### "Structurally untestable" is a claim to try before writing: most engine prefixes run on uninitialized objects
Plan 019 called Patch8's settlement path untestable, so the patch's main purpose (the ring around the gate) and the proceeds side of its new guard had no test, and the camp-2 test asserted array lengths, which a copy that dropped the frames' transforms would also pass (Codex). `FormatterServices.GetUninitializedObject` plus the private setters of `Settlement.GatePosition`, `Settlement.Party`, `BesiegerCamp.SiegeEvent` and the readonly field `SiegeEvent.BesiegedSettlement` reached all five paths in five tests.
- **Why missed:** the claim came from the old feature doc ("not feasible without the game runtime") and was never tried; the oracle checked the shape of the result, not what was handed over.
- **Prevent:** before calling a prefix untestable, list the engine members it reads and check in the decompile that each has a setter or field reflection can reach and that no static constructor needs the engine; if so, write the test. When the code under test hands over a reference, assert `AreSame`, not a length.
- **Source:** `docs/reviews/rca-nullable-ratchet-2026-09-24.md` #7 and #9.

### A "never hands out the shared object" test mutates the result of the path that could return it, and a mutant proves the test (plan 019, 2026-09-24)
`SiegeDefenseService.GetMessages` promises a fresh copy, never the static `DefaultMessages`. Its test mutated only the result for a configured entry, which any plausible implementation copies; `if (configured is null) return DefaultMessages;` passed it and every other `GetMessages` test. The known-faction test asserted two of five fields, so reading `AcceptMessage` from `AcceptButton` passed too (Codex found the first; the data-flow lens both).
- **Why missed:** the test was written from the RED it had to produce (the config-entry mutation), and its "defaults unchanged" asserts looked like coverage of the static without ever mutating a defaults result.
- **Prevent:** for an isolation claim, mutate the result of every path that could hand out the shared object (the fallback, the empty id, the null entry) and read it back; add `AreNotSame` between two results. For a field-by-field mapping, assert every field with a distinct value. Then prove the test with a mutant: write the plausible regression, watch the test fail, restore.
- **Source:** `docs/reviews/rca-nullable-ratchet-decisions-2026-09-24.md` #5 and #6.

### Test the values a validation guard must still accept, not only the ones it rejects (plan 002, 2026-09-24)
`MutationParams.GetFloat` gained a finiteness guard with one test per rejected value (NaN, plus and minus Infinity), a valid value and a missing key. Nothing pinned the unparseable fallback or a negative finite value passing through, so narrowing the guard to `IsFiniteAtLeast(result, 0f)` passed all five tests. That mutant returns the caller's default for any negative value, so a negative `flat` reduction or `multiply` factor would be silently dropped. The plan named the probe (that `GetFloat` "still returns legitimately negative finite values") as a reviewer question, not as a test.
- **Why missed:** the test list was written from the bug (what must be rejected), not from the guard's full contract.
- **Prevent:** for every validation guard, write one test per rejection condition AND one per boundary the guard must keep (a negative, a zero, the edge of the range), and one for each pre-existing fallback branch the edited expression shares. Prove the keep-tests with a mutant that over-constrains the guard. A reviewer probe in a plan becomes a test in the same change.
- **Source:** `docs/reviews/rca-nan-infinity-config-guards-2026-09-24.md` finding 1.

### A caching refactor's test puts a live object behind the cache and edits it afterwards (plan 003, 2026-09-24)
The provider cache's tests pinned the null-path fallbacks and an IL rule that the getters never call
`TaomSettings.Instance`. None ever put a real settings object behind the provider, because MCM is not
initialised under MSTest. A constructor that snapshots the values into fields (the exact regression
the plan forbade), a getter wired to the wrong setting, or a constructor that reads `Instance` and
discards it, all passed every test.
- **Why missed:** an IL rule proves WHERE a call happens and reads as full coverage; it cannot see
  what value reaches the getter.
- **Prevent:** for any cached read-through (an MCM reference, a config object, an adapter), add a
  seam that injects a live object (an internal constructor, visible to `TAOM.Tests`), read every
  getter once, then mutate ONE property per pass on a fresh object and assert every getter after
  each mutation. Mutating all of them together misses a cross-wired pair whose values coincide (two
  bools that both default to `true` and both flip to `false`), and skipping the first read misses a
  getter that caches its first value (convergence pass, plan 003). The test then fails a snapshot,
  a first-read cache, a cross-wired getter and a discarded reference. Keep the IL rule
  for the cost claim only. When the seam is a second constructor on a DryIoc-registered type, also
  resolve the type from a real container in a test.
- **Source:** `docs/reviews/rca-hot-path-resolve-and-grid-caching-2026-09-24.md` row 2 (Codex P3,
  lens 4 F1, lens 6).

### Outside a game Hero.MainHero throws; a test must not describe it as null (plan 001, 2026-09-24)
A test comment said `Hero.MainHero` is null outside a campaign, and a test was named for a "no main
hero yet" state. In v1.5.3 `MainHero => CharacterObject.PlayerCharacter.HeroObject` and
`PlayerCharacter` reads `Game.Current`, which is null in the test host, so the getter throws a
`NullReferenceException`. The test still passed for the right reason (any hero read fails it), but the
explanation was false and the doc repeated it.
- **Why missed:** the plan's excerpt said "null in the test harness" and nobody read `Hero.cs:958`.
- **Prevent:** when a test relies on an engine static being unusable in the harness, read the getter
  and say what it does (throws, or returns null); name the test for what it pins ("reads no hero").
- **Source:** `docs/reviews/rca-cross-campaign-singleton-resets-2026-09-24.md` F5.

### A test fixture's content id comes from the shipped config's `id`, never its display name (plan 001, 2026-09-24)
The plan 001 tests wrote Gondor's resource as `castar`; the id in
`special_resources_config.xml` is `caster` and "Castar" is only the display name. Storage keys are
opaque, so no assertion could fail, but the fixture's message tied the pair to the seed gate, which
keys on `resource.Id`.
- **Why missed:** docs and the CHANGELOG say "Castar"; the executor typed the name it had read most.
- **Prevent:** copy a content id into a fixture from the config file (or the `taom-moduledata` MCP),
  not from prose. Codex's config cross-reference table is the check that caught it.
- **Source:** `docs/reviews/rca-cross-campaign-singleton-resets-2026-09-24.md` F6; Codex P3.

### A deletion's RED step lives in the log, not the suite: no permanent absence test (plan 025, 2026-09-24)
Plan 025 added `RetiredPathReuseScaffold_IsGoneFromTheTaomAssembly`, asserting that seven deleted type names and two
property names were absent from TAOM.dll. It was the RED step for a pure deletion. After the commit it tested no
behaviour, kept nine dead identifiers greppable (the plan's own leftover-reference sweep needed a whitelist for it) and
sat in the config provider's test class. It was removed under the simplicity criterion; the test that a config still
carrying the retired keys loads stays, because that is behaviour a player's file depends on.
- **Why missed:** "test first" was applied to a deletion, where the RED proof is a one-off run, and nothing asked
  what the test would guard once the deletion landed.
- **Prevent:** for a pure deletion, prove RED with a scratch run or the compile failure and keep it in the log. Add a
  permanent test only for behaviour the deletion must preserve (a save field, a config key, a public contract).
- **Source:** `docs/reviews/rca-delete-unreachable-scaffolds-2026-09-24.md` F6.

### A boundary's "untestable" waiver covers only the lines that need the engine; assert rendered text, not dispatch (plan 022, 2026-09-24)
Plan 022 waived tests for `OOBCaptainAutoAssigner` as structurally untestable. That holds from the first vanilla
handler call on, but its two early returns run on an uninitialized `OrderOfBattleVM` (`IsPlayerGeneral` is a plain
field read). The overlay VM test asserted only that the command reached the assigner, and `TextObject.ToString`
catches a localization failure and returns an "Error at id" string, so a broken message would have passed. The
planner's `score > 0` threshold was also unpinned: every test's chosen pair scored 100.
- **Why missed:** each test the plan listed was written; nothing checked what the list left out.
- **Prevent:** narrow a waiver to the first line that needs live engine state and test every guard above it
  (`FormatterServices.GetUninitializedObject` works when the getter reads a field). A test of player-facing text
  captures it (`InformationManager.DisplayMessageInternal +=`) and asserts the string. A threshold gets one case that
  sits just above it.
- **Source:** `docs/reviews/rca-order-of-battle-auto-assign-2026-09-24.md` rows 5, 8 and 9 (Standards, Completeness,
  Codex P3).

### A tool test must run under CI's runner, not only the author's (2026-09-25)
The hill troll binder's 13 tests were module-level pytest functions. CI runs `python -m unittest discover -s
tools/tests -t .` with nothing installed, so the module failed to import there and unittest collected 0 tests
locally, while pytest showed 13 green. Five older modules had the same shape.
- **Why missed:** the author ran pytest and read the green.
- **Prevent:** write tool tests as `unittest.TestCase` (`tempfile` for `tmp_path`, `contextlib.redirect_stdout`
  for `capsys`), and run the unittest command before calling them done. `tools/tests/test_ci_runner_compat.py`
  fails on any new module that imports pytest; its baseline only shrinks.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 19.
### A pure rule's tests go in an untagged class, even when the rule lives in an engine-bound file (plan 026, 2026-09-24)
Plan 026 extracted `FortificationSearch.NearestDistance`, a pure function behind the camp, refuge
and stronghold keep-outs, and put its eight tests in `CampServiceTests` because the rule is declared
in `CampService.cs`. That class is tagged `RequiresGame`, and hosted CI runs
`TestCategory!=RequiresGame`, so the one rule written to be CI-testable never ran there. Every local
run was green.
- **Why missed:** the test location followed the source file, and nobody read the class's category
  tag; a local run cannot show the CI filter.
- **Prevent:** a test that touches no engine member goes in an untagged class (a new
  `<Rule>Tests.cs` if its neighbours are tagged). When a plan adds tests to an existing class, it
  states the class's category and why the new tests belong under it.
- **Source:** `docs/reviews/rca-seam-decision-logic-2026-09-24.md` S3 (Agents 1, 4 and 5).

### Correction: the build stamp's commit suffix is the .NET SDK's, not Bannerlord.BuildResources' (plan 017, 2026-09-24)
The "parser tested only against the format you invented" lesson above credits `Bannerlord.BuildResources` with the
`.{commit-sha}`/`+{commit-sha}` suffix. Its 1.1.0.129 props and targets never mention `SourceRevisionId` or
`InformationalVersion`. The SDK appends `+$(SourceRevisionId)` (`Microsoft.NET.GenerateAssemblyInfo.targets:70-71`),
or `.` when the string already holds a `+`, which is why the 2026-08-02 sample read `Z.46ce6436`. The lesson's rule
stands; its attribution does not. Plan 017 corrected the class summary and left the same claim in the parser comment
and its test beside it.
- **Why missed:** the correction was made where the plan pointed, and the claim was not grepped.
- **Prevent:** when correcting a factual claim, `git grep` its distinctive words and fix or annotate every hit in the
  same change; an archive entry gets an appended correction like this one, not an edit.
- **Source:** `docs/reviews/rca-build-identity-dirty-flag-2026-09-24.md`, finding 10.

### A console-spawn spike does not smoke the battle spawn path (2026-09-28)
Route A's Custom Battle spike spawned nine spiders with `taom.spawn_troops` after the battle had started: every
record logged `frame=initial-position` and `origin=BasicBattleAgentOrigin`. That proved targeting and nothing about
the campaign path: the spawn loop's formation-slot frames, `PartyGroupAgentOrigin` accounting and, above all, the
deployment phase, where the review found the creature tree teleporting spiders onto the paused army.
- **Why missed:** the spike answered the question it was built for, and "passed its spike" read as "works in battle".
- **Prevent:** a spike report names the spawn path it exercised (console, spawn loop, reinforcement) and the phases it
  skipped; the feature doc's status says what has not run in game. Before calling a mission feature smoked, run it
  through the battle's own spawn loop with deployment (a campaign field battle with 20 or more troops opens the
  Order of Battle screen).
- **Source:** `docs/reviews/rca-creature-bandits-2026-09-28.md`, finding 2.

### A completeness claim is tested against the source of truth, never against a copy of itself
The spider brood anchors claimed "every Mirkwood and Dol Guldur settlement" and a test named for that compared the config with a hand-written copy of the same 23 ids; the live map has 47 (the 24 `castle_village_*` ids were missing). The check that built the list grepped `[a-z]*_(M|DG)`, which cannot match a two-word prefix.
- **Why missed:** the test restated the answer instead of deriving it, so it could only ever agree; the id pattern was a guess at the naming scheme, not a read of the data.
- **Prevent:** when a list claims "every X", derive X in the test from its source (here the live `settlements.xml` by authored culture, `CreatureBanditLiveDataTests`, `LiveInstall`), and select by an attribute the data carries (culture, component) rather than an id pattern.
- **Source:** #694, `docs/reviews/rca-troll-bandits-2026-09-28.md` finding 2; lens 7 found it by parsing the live map.

### Parse enum names against Enum.GetNames, never Enum.TryParse alone
`LadderSlotRules.TryParse` refused numerals (the first character had to be a letter) but still took comma lists:
`Enum.TryParse` applies flags semantics to any enum, so `slot="legs,shoulders"` loaded as a Head rung.
- **Why missed:** the numeral form was a known trap and was guarded; the comma form was not.
- **Prevent:** match the name against `Enum.GetNames` (case as the config allows), and test a numeral and a comma
  list. The career-quest objective parse has the same gap (follow-up).
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` row 10 (Completeness).

### A proof column names a test you have read: grep its name and its assertion first
The lord's gear ladder RCA marked a missing-test row fixed and gave "the wiring test builds the counter's decl" as
a design proposal's proof, and the feature doc said the same; no test called the mission decl's factory, which the
runner starts fail-open, so a throw there would silently drop the kill counter.
- **Why missed:** the proof was written from the plan for the test, not from the test file, and two documents
  repeated it.
- **Prevent:** before a test goes into a proof column, a doc's test list or a commit body, grep its name and read
  the assertion that proves the claim; a test that does not exist is a fabricated fact (`evidence-over-claims.md`
  section C).
- **Source:** `docs/reviews/rca-lords-gear-ladder-2026-09-28.md` convergence finding C1.

### A data gate checks what the engine asks for, read from its caller, and parses the file
`CustomBattleSceneLiveDataTests` matched the text `<level name="siege"` because that was the line the new Edoras
scene showed. A commented-out declaration passed it, a single-quoted or reordered one failed it, and the wall level a
Custom Battle siege loads with `siege` (`level_N siege`, N from 1 to 3) went unchecked.
- **Why missed:** the gate was written from the example in hand, not from the decompiled method that consumes the
  file.
- **Prevent:** before writing a gate over engine data, decompile the consumer and list every value it can ask for;
  parse the file by element and attribute rather than matching markup text, and test a commented-out and a reordered
  declaration.
- **Source:** `docs/reviews/rca-keyforce-art-wiring-2026-09-29.md` Codex pass C2.

### A data gate covers everything the file can put on screen (2026-09-30)
The realm palette's colour-distance test looped over the curated realms only, so a reserve colour 9.2 dE from
Rivendell's shipped although the file's own floor is 15. A realm created in play would have drawn it.
- **Why missed:** the gate was written for the table a reader thinks of first, not for every value the file
  hands to the game.
- **Prevent:** list what the consumer can read from the file and gate all of it; here, curated and reserve
  colours together.
- **Source:** `docs/reviews/rca-realm-borders-2026-09-30.md` finding 7.

### A substitute models the side effect its test relies on (2026-10-01)
Two parchment map tests set the fake renderer's "sheet built" flag back to false by hand, standing in for the
`RemoveSheet` the code under test was meant to call. Deleting the call from the code left both green.
- **Why missed:** the substitute's `RemoveSheet` did nothing, so the test filled the gap itself.
- **Prevent:** give the substitute the side effect (`When(r => r.RemoveSheet()).Do(...)`) and assert the call;
  a test that writes state the code should write proves nothing about the code. Restore each fixed defect once and
  watch its test fail.
- **Source:** `docs/reviews/rca-realm-borders-parchment-2026-10-01.md` finding 12.

### A test that calls the method an engine hook should reach proves the bookkeeping, not the hook (2026-10-01)
`FrontEndMovieServiceTests` drove the service's `OnReleased` by hand and passed, while the engine never called the patched method that would have called it (RCA row A1). Separately, thirteen MCM booleans went through a positional constructor, where a swapped pair compiles and crosses two toggles silently.
- **Why missed:** the service tests were complete for the service's own logic; the engine half of the contract had no test, and an in-game look cannot show a release that never happens.
- **Prevent:** when a service method's only caller is an engine hook, test the engine side too (a binding test on the member the hook relies on), or replace the interception with state the engine sets on every path. Give N settings of one type a flip-one-at-a-time mapping test and prove it with a deliberate swap: `FactionUISettingsProviderTests` flips each MCM toggle on a fresh `TaomSettings` and asserts only its own setting moves, and it caught a swapped pair.
- **Source:** `docs/reviews/rca-faction-ui-2026-10-01.md` rows A1 and C4.

### A plan's "needs a live Mission" is a draft: an unattached MissionBehavior runs its lifecycle with Mission null (2026-10-02)
The plan 028 profiler's mission behaviour and its installer shipped untested: the plan said the behaviour needed a live
mission, and the installer's static once-latch made every call after a run's first a silent no-op. `MissionBehavior.Mission`
is an auto-property, null when the behaviour is not attached, `OnCreated` and `OnEndMissionInternal` are public, and every
mission read in the profiler's context reader was already wrapped in a fallback, so a `RequiresGame` test drives the whole
lifecycle with substitutes.
- **Why missed:** the executor took the plan's "untestable" as fact (dispatch rule 12 says it is a draft), and the latch
  duplicated a guard its only caller already holds.
- **Prevent:** before accepting "needs the game", try the type unattached: construct it, call its lifecycle entry points,
  and see which reads actually throw. Do not add a static once-latch to a method whose caller is already once-only; pin
  the caller's placement instead (`MissionTickProfilerWiringTests`), so the method stays testable
  (`MissionTickProfilerBehaviorTests`, `MissionTickProfilerInstallerTests`).
- **Source:** `docs/reviews/rca-mission-tick-profiler-2026-10-02.md` row R4.

### A copy of engine code pins every method it replaces, and test helpers drive the production hook, not the accumulator behind it (2026-10-02)
Plan 039's listener walk replaces `MbEvent<float>.Invoke` (which only calls `InvokeList` on one list) and copies
`InvokeList`; only `InvokeList`'s IL was pinned, so a second list or a guard added to `Invoke` would have passed every
gate while the measuring dispatch skipped listeners. The hooks' test helper closed frames with
`Profiler.AddAppTick(0)` instead of the `EndAppTick` helper the patch calls, so the only feed of the continuity count
had no test, and the installer's production patched check was always replaced by a fake.
- **Why missed:** the pin was written for the method copied line for line, not for the call the swap removes; test
  helpers were written for convenience against the pure class.
- **Prevent:** for a call-site swap plus a copy, pin the IL of the replaced method and of every method the copy
  reproduces (`MbEventInvoke_OnlyCallsInvokeListOnTheNonSerializedList_AndHasNoHandler`), and prove the pin fails by
  pointing it once at a different method. Test helpers call the same helper the patch calls. A decision seam that tests
  replace with a fake gets one test of the production implementation (here: test methods patched with the real Patch101
  prefix and a foreign one). Compile hook bodies against the installed engine (`RuntimeHelpers.PrepareMethod`) so a
  member a body references is pinned even when no test calls it.
- **Source:** `docs/reviews/rca-campaign-map-frame-profiler-2026-10-02.md` rows R3 and R12.
- **Update (2026-10-03, convergence round):** the adapter behind the map speed class
  (`TimeControlAdapter.SimplifiedTimeControlMode`) was faked by every test and listed as not testable offline, so
  pointing it back at the raw `Campaign.TimeControlMode` (the bug FOR-MIKE 16r fixed) compiled and kept the suite
  green. Its getter is now pinned by IL (`TimeControlAdapterBindingTests`), and the rule covers any engine read that a
  fake adapter stands in for.
- **Recurrence (2026-10-20, hidden party orders):** a text seam (`HiddenHostsCalls.OrdersUnknown`) was copied from
  siblings whose text reads `GameTexts.FindText`; the new text was a `{=key}` English default, which renders without
  the string table, and every test replaced the seam, so no test rendered the shipped string. Before adding a seam,
  check that the production value really needs the game; then the pair tests read the production value.
  Source: `docs/reviews/rca-hidden-orders-2026-10-20.md` finding 4.

### A fix pass starts from the review file's own scope line, not from the file with the nearest name (plan 039, 2026-10-03)
Plan 039's follow-up pass answered `claude-review.json`, the review of plan 028's `81811ea2` in wt-028, and left
`claude-review-TRUE-039.json`, the review of this branch's `f86342ca`, unread. The two files sat in one folder with
similar names, and three LOW findings of the unread one stood until the convergence round: a "Gained" line that paired
finalizers with the wrong brackets, `Mission.OnPreTick` called shared and previously shielded, and two
`StayUnderPatchShield` walks that ignored the namespace exclusions.
- **Why missed:** the first lines of each review file name its commit range and its worktree, and they were not read
  before the findings were.
- **Prevent:** before fixing from a review file, read its scope line and check the commit range and the worktree
  against the branch you are on. When two review files could apply, list each with its scope line before choosing.
- **Source:** `docs/reviews/rca-campaign-map-frame-profiler-2026-10-02.md` row G5.

### A fake that asserts inside a delegate production calls from a catch passes on the error path (2026-10-02)
Plan 028's installer tests passed `tryPatchCategory` a fake that asserted the category was Patch97's. Plan 041 made the
installer also apply Patch98 through the same delegate, inside `HitchProbeInstaller.Install`'s try. The assertion threw
`AssertFailedException`, the catch swallowed it as an install fault, and two "is installed" tests stayed green only
because the line that would have cleared the flag never ran.
- **Why missed:** a green run of an older class was read as "still valid"; nobody asked what the fake does with a call
  it was not written for.
- **Prevent:** a fake that stands in for a delegate answers every input the production caller can send (here, both
  categories), and the success-path test asserts no ERROR was logged. When a change adds a call through an existing
  seam, re-read every fake of that seam.
- **Source:** `docs/reviews/rca-profiler-extensions-and-hitch-probe-2026-10-02.md` row R2.

### Logic moved out of an untestable host to meet a line limit is testable: test it in the same change (2026-10-02)
A recurrence of the plan 028 rule above, the same day. Plan 041 moved its per-mission decisions out of
`MissionTickProfilerBehavior` into `MissionTickProfilerHooks.Probe.cs` to stay under ADR-002's 150 lines; the moved
methods take an `IModLogger`, ints and bools, yet shipped with no test, and the commit's Not-tested trailer kept the
behaviour's "needs a live Mission" reason. Reverting the measuring formula would have switched the probe off for every
player with every test green.
- **Why missed:** the plan was written before review 028's lesson existed, and its executor worked from the plan.
- **Prevent:** a Not-tested trailer names each untested member with its own reason, and a reason inherited from the
  member's old host is re-checked after a move. The orchestrator adds the day's new lessons to a queued plan's checklist
  before dispatching it.
- **Source:** `docs/reviews/rca-profiler-extensions-and-hitch-probe-2026-10-02.md` row R4; the plan 028 lesson above.

### A source-text guard against a dangerous API names the direction, not only the method (2026-10-02)
`Behavior_MakesNoNativeWrite` banned `Marshal.Write`, `VirtualProtect` and `WriteProcessMemory` in the probe's files and passed, while `Marshal.Copy`, the call the adapter itself makes, writes native memory when its array argument comes first. Swapping the adapter's two arguments left the guard green.
- **Why missed:** the banned list was built from API names that say "write"; the one overloaded API that writes or reads by argument order was the one in use.
- **Prevent:** when a guard asserts a property ("no native write"), list every API in the guarded files that can have that effect under any overload and pin the safe shape (here: every `Marshal.Copy(` takes `new IntPtr(` first, and `unsafe` is banned), then prove the guard by mutating the real call into the unsafe shape.
- **Source:** `docs/reviews/rca-anim-memory-probe-2026-10-02.md` C6.

### A source-text pin of a callback proves its shape; drive the callback where the game assemblies allow (2026-10-03)
The `[AnimMem]` behavior's teardown test matched the source text of `OnRemoveBehavior` and `OnEndMission`, and a convergence fix tightened the match. Codex showed it still passed with the line that writes the summary deleted, or the line that clears the session deleted: it read the override's text and never ran it. The plan had called the callbacks "not testable offline" and nobody tried; `MountDespawnOffThreadTests` already builds a `MissionBehavior` against the game assemblies and calls `OnEndMissionInternal()`.
- **Why missed:** "not testable offline" was taken as a fact about the engine when it is a fact about hosted CI, which excludes `RequiresGame` tests but does not make them unrunnable.
- **Prevent:** before pinning a lifecycle override by source text, check whether a `RequiresGame` test can construct the behavior and call its public entry (`OnEndMissionInternal`, `OnRemoveBehavior`); drive it with fakes and a recording logger, and keep the source test only as the hosted-CI structural pin, named for what it proves. Run the deletion mutation for each line a test is named for, and give a negative assertion that a stopped clock would also satisfy a control test (here, a live session that does sample once the aged clock passes the second).
- **Source:** `docs/reviews/rca-anim-memory-probe-2026-10-02.md` X2.

### Drive a guard with the state the game hands it on its most common path (2026-10-02)
Harmony runs Patch99's finalizer after every call, including the fast merges whose original the prefix skipped, but
every finalizer test passed an engine-path call; removing the `call.Handled` early return doubled every summary count
with all tests green. The stand-aside filter was tested only with nothing patched, never with TAOM's own prefix on the
target, which is its state on every in-game merge.
- **Why missed:** tests followed the author's model of each method's purpose (the finalizer "logs engine merges"; the
  filter "finds other mods") rather than the inputs it receives at run time.
- **Prevent:** list a hook's callers and the state each leaves (here, the prefix's success path) and test each; test a
  filter with the owner it must ignore present. Prove each new test red by deleting the guard it covers once.
- **Source:** `docs/reviews/rca-xml-merge-load-time-2026-10-02.md` findings 1 and 2.

### An equivalence proven on one data set is stated with that data set, and its known boundary is written down (2026-10-02)
Plan 042 proved the fast merge byte-identical on every type of the live install, then several docs said "identical
output" without the domain. Three review lenses built fixtures on which the dropped round trip differs without an
exception (a namespace prefix rebound by a later file; adjacent text after `_replaceWhileMerging`), and only an
exception would have sent such a merge back to the engine.
- **Why missed:** the harness's scope was correct in the harness and lost when the result was summarised in the
  patch comment, the registry and the engine reference.
- **Prevent:** every sentence that cites an equivalence gate names its data set; when the replaced step is not an
  identity in general, a "Known limits" section lists the inputs that differ and the command that re-proves a
  player's module set (`TAOM_XMLMERGE_MODULES`).
- **Source:** `docs/reviews/rca-xml-merge-load-time-2026-10-02.md` finding 6.

### A rule stated by position is coded by position, and its fixtures carry the shape every real input has (2026-10-02)
Plan 029's contract said the first `[MissionPerf]` window is the spawn window, reported on its own and kept out of the steady statistics. The code kept it out with `t >= 30`, which holds only because every real log opens at `t=+6s`; the heartbeat's clock starts at `OnCreated` and its first window closes one interval after the first tick, so a long render wait (one is on record at 305 s) would put the spawn burst into the steady numbers. Most of the plan's fixtures opened on a `t=31` window with no spawn window at all, a shape no real log has, so the value rule passed them and a position rule would have failed them.
- **Why missed:** the value test and the position rule agree on every real input, and the synthetic fixtures were shaped to the code, not to the logs.
- **Prevent:** when the contract names a position ("the first window", "the last line"), select by position and filter by value after. Build fixtures from the shape every real input has (here, a spawn window first), and add one fixture where the position and the value disagree.
- **Source:** `docs/reviews/rca-perf-runs-parser-2026-10-02.md` F1.

### A parser twin pin covers the producer's edge shapes and status lines, and the report it prints is asserted line by line (2026-10-02)
`perf_runs.py` pinned one sample literal per tick-profiler line, equal to plan 028's. 028's own tests also pin `top=none`, `na` per-behaviour KB, an all-`na` context, a fourth data line (`[TickSummary]`) and eleven `[TickProfiler]` status lines; none had a parser-side test, and the `[TickSummary]` fixtures invented a shape 028 never writes. The compare table (the A/B verdict) and the row's detail lines were never asserted. Fourteen mutants, each misreading a real line or misprinting the report, survived the committed suite.
- **Why missed:** a twin pin felt like a contract, but it pinned one happy-path sample; the producer's edge-shape tests were not mirrored, and printed text was assumed to follow from tested data.
- **Prevent:** for every producer test that pins a line shape (edge cases and status lines included), add the parser-side test that reads it; pin every data literal the producer pins; assert at least one golden line of each report section. Before calling the suite done, mutate each guard line (`== "none"`, `na`, a `\b`, a column) in a scratch copy and check a test fails.
- **Source:** `docs/reviews/rca-perf-runs-parser-2026-10-02.md` F2, F3 and F4.

### A red-first test proves the change mattered, not which guard: every guard line gets a mutant, follow-up commits included (2026-10-02)
`perf_runs.py`'s value rule has two guards: a key must follow a space, and it must sit outside brackets. The commit that added both made its `[Doctrine]` bracket test go red first, but that test went red because of the space guard (`{Charge=` has no space before it). Four mutants of the bracket guard (depth never rises, only `[`, no clamp, no parentheses) and one of the continuation timestamp passed all 75 tests. The lesson above, written the same day, says to mutate each guard line; the commit was an orchestrator follow-up after the review round, and nobody ran the mutation pass on it.
- **Why missed:** one red-then-green test felt like proof for the whole rule, and a follow-up commit outside a review round skipped the checks the round applies.
- **Prevent:** for each guard line a change adds, write the mutant that removes or weakens it (in a scratch copy) and name the test that kills it; a guard no test kills gets a test on a real line where only that guard decides. This applies to every commit that adds a guard, not only to commits under review.
- **Source:** `docs/reviews/rca-perf-runs-parser-2026-10-02.md` R1 and R4 (a repeat of F2 to F4's lesson).

### A fixture labelled as a real line is that line verbatim; a variant is derived from the writer's code and labelled "modelled on" (2026-10-02)
Twice in plan 029: a `[TickSummary]` variant set `allocKB=na` while keeping numeric per-behaviour KB, a pair plan 028 writes from one flag (C3), and a `[Doctrine]` fixture labelled "as a 2026-09-29 log writes it" put `troops=1` after `registered=[...]`, which `TeamDoctrineInstaller.cs:46` writes last (R5). Both passed because the parser was right; both claimed a provenance they did not have, so a later reader would trust a shape no writer produces.
- **Why missed:** the fixture was edited from a real line to reach the case the test wanted, and the label was kept from the line it started as.
- **Prevent:** copy a real line byte for byte when the comment says it is real (name the log and time); when the test needs a shape the logs lack, build it from the writer's format string and say "modelled on <writer>". Never edit a pinned or logged line in place to make a new case.
- **Source:** `docs/reviews/rca-perf-runs-parser-2026-10-02.md` C3 and R5.

### A test that asserts a frame is on the stack must keep code after the call in that frame (2026-10-02)
Plan 034's review added a test that the shield's stack lookup never climbs past an unresolved frame to a patched outer method. The outer method first carried only a foreign prefix, so its Harmony replacement ended `call; ret`; the x64 JIT made that a tail call, the outer frame was never on the stack, and a lookup that did climb still passed. A postfix on the outer method keeps the frame, and the test then failed against the climbing mutation.
- **Why missed:** the executor had defeated the same tail call in its own dynamic method by storing the result, but the rule was not carried to the next frame up.
- **Prevent:** every frame a stack test relies on, dynamic or patched, must do something after its call (store the result, or carry a postfix). Prove the test against the mutation it guards; a stack test that never failed proves nothing.
- **Source:** `docs/reviews/rca-patchshield-per-call-cost-2026-10-02.md` row 5.

### A test's expected value never comes from the code under test, and its name states what its assertions pin (plan 031, 2026-10-02)
Two gate-order tests in `CrushThroughServiceTests` set `expected` by calling the reordered method and then compared the same call with it, which proves only that the call is deterministic. In the same change `CachedEnumParseTests` named a test `TryGet_UnusableValue_LogsOneWarningPerDistinctValue` while its assertion was `Received(2)` for one value: the class remembers one last value, not a set, and the name (like the class summary, the feature doc and the commit body) described the plan's intent instead.
- **Why missed:** the plan supplied the self-comparing assertion as the oracle, and the test name was written from the plan's wording before the code chose its simpler contract.
- **Prevent:** write the expected value as a literal or derive it from the inputs, never from the method under test; for a gate-order test, assert the concrete result next to the `DidNotReceive`. Read each test name against its asserts before commit, and when a cache or log-once helper is involved, name what it remembers (the last value, or every value seen).
- **Source:** `docs/reviews/rca-settings-reads-off-hot-paths-2026-10-02.md` C4 and C7.

### When a change makes a class testable, delete the notes that said it was not (plan 031, 2026-10-02)
Plan 031 added direct tests for seven MCM settings providers. Two notes survived it: the end of `CavalryChargeServiceTests.cs` said `SmartCavalryAISettingsProvider` "has no direct unit tests" because MCMv5 is unavailable in the test host, and the `CombatMechanicsSettingsProviderTests` summary said `Instance` "cannot be set in a test" above the new tests of the merged path.
- **Why missed:** one note sat in another feature's test file, outside the diff; the other was a class summary above the appended tests, which nobody re-read.
- **Prevent:** after adding the first tests for a class, grep `TAOM.Tests` and `docs/` for its name next to "no direct", "untestable", "cannot be" or "unavailable in the test host", and fix each hit in the same change. Re-read a test class's summary whenever tests are appended to it.
- **Source:** `docs/reviews/rca-settings-reads-off-hot-paths-2026-10-02.md` C8 and C11.

### A gate that proves where a value is read does not prove the value is kept; count the lookups (plan 031, 2026-10-03)
Plan 031's `HotPathSettingsProvidersTests` scanned each provider's IL to prove that only the lazy `Settings` accessor calls MCM's `Instance`. The Codex review pointed out that an accessor written `_settings ?? Instance`, with no assignment, passes that scan and every injected-object test, yet walks MCM's containers on every read, which is the cost the plan removes. A counting test now builds each of the nine providers through its public constructor against a stand-in for MCM's provider, and it fails that accessor and also one that pins a null. The stand-in is installed by reflection, because `BaseSettingsProvider.Instance` has an internal setter.
- **Why missed:** the production code offers no resolver seam, so the plan chose an IL rule, and a scan reads as authoritative; it shows what a method calls, not whether a result is stored.
- **Prevent:** when the property under test is "computed once", assert the number of lookups against a counting double (nothing registered first, then the object, then an edit to it) and prove the test with a deliberate mutation of the cache line, as the nine-provider mutation run did (all nine fail, while all nine IL rows still pass). Keep the scan only as the cheap complement, and restore the global the double replaced.
- **Source:** `HotPathSettingsProvidersTests.Provider_AsksMcmUntilItHasTheSettings_ThenNeverAgain_AndReadsThrough`; Codex adversarial review of plan 031, finding 2 (2026-10-03).

### An early return added in front of existing gates can make their tests pass without reaching them (2026-10-02)
Plan 032 put a lock-free "has a layout" check at the top of `ComputeUnitPlanePosition`. `ComputeUnitPlanePosition_FeatureDisabled_ReturnsNull` set no layout, so from then on it returned at the new check and never reached the live `IsEnabled` gate it was written for; deleting that gate left every test green, although the gate alone stops a laid-out formation being placed after the player turns the feature off mid-battle.
- **Why missed:** the suite stayed green and that was read as proof the old gates still worked; nothing asked which line each guard test reaches after the new return.
- **Prevent:** when you add an early return or a fast path ahead of existing guards, list the tests of each guard behind it and make each one set up the state that passes the new check; prove one by deleting its guard from a scratch copy and watching it fail.
- **Source:** `docs/reviews/rca-worker-thread-formation-patch-2026-10-02.md` finding 3.

### Name a test for what it proves: an expectation built from the production helper is a composition check, and an IL scan proves a call is present, not ordered (2026-10-03)
Plan 032's feature doc called `ComputeUnitPlanePosition_EveryLayout_PlacesEachUnitAtItsAssignedSlot` a "position oracle". Its IL test class said the prefix asks `FindLaidOutFormation` "first", and the doc said the IL pins show that the prefix "hands a throw to `NoteFallback`". The position test computes its expected values with `LayoutPositioner.BuildInitialAssignment` and `UnitPitch`, the production code it checks, so it pins how the service composes them on one fake geometry and says nothing about the geometry. The IL scan finds a call anywhere in the method, so it shows neither the order nor that the catch is where `NoteFallback` sits.
- **Why missed:** each test was written to characterise unchanged behaviour on the cheapest harness, and the doc copied the test's intent instead of its assertion.
- **Prevent:** write the doc claim from the assertion. Say "composition check" for an expectation derived from the code under test and "structural" for an IL call-presence pin; keep "oracle" for an expectation computed independently (a literal, or a second implementation). Where an ordering claim matters, assert the order or leave the claim out.
- **Source:** `docs/reviews/rca-worker-thread-formation-patch-2026-10-02.md`, "Codex adversarial review", finding 4.

### Prove each new test against the mutation its own claim covers (plan 033, 2026-10-02)
Four plan 033 tests passed a change their claim covered: the clock rule scanned five namespaces while its commit said "any creature-tree node"; the selector reuse test stayed green with both `Clear()` calls deleted (it asserted identity, not contents); 10 of 14 new early-return gates had no test, so a dropped value would have silently stopped warg rage or creature death cleanup; and the two-map grid swap had no content test. Separately, the D6 log-line pins sat in a `RequiresGame` class that hosted CI never runs, a recurrence of "A pure rule's tests go in an untagged class".
- **Why missed:** each RED step proved the change happened against the base, not that the test would notice the change being undone or narrowed later.
- **Prevent:** for every test that guards an optimisation, delete or narrow the guarded line (a `Clear()`, a gate value, a scanned namespace) in a scratch run and keep the red log; assert what a fresh object would hold, not only that the object was reused; give a gate with N value lists a table test against a hand-read oracle; put pure formatting in an engine-free class with untagged tests.
- **Source:** `docs/reviews/rca-creature-battle-allocations-2026-10-02.md` findings R2, R7, R8, R10, R11.

### Replay the incident a detector cites through the detector before the docs say it covers it (plan 035, 2026-10-02)
The packager's stale-format WARNING flags a scene sack whose format differs from the majority of the shipped sacks,
and the docs said it covers issue #448. #448's three lagging sacks (0x0782 while vanilla's 486 read 0x0783) were
module-level `<Module>/Shaders/D3D11` sacks, and TAOM_Map shipped no scene sack at that date, so the report never
reads #448's data at all. The first fix blamed the majority rule instead (a set that lags as a whole has no odd one
out). That limitation is real, but it is not why #448 is missed; the fix repeated the miss by again not replaying
#448's own layout.
- **Why missed:** the rule came from the plan's amendment, and the docs were written from the amendment's purpose.
  Nobody fed #448's own files to the report, neither the first time nor in the fix.
- **Prevent:** when a check names the incident it exists for, write that incident's data, in its own on-disk layout,
  as a test case before writing the claim. If the check cannot catch it, the test pins the limitation
  (`test_issue_448s_module_level_sacks_are_not_read`) and the docs say what it cannot see.
- **Source:** `docs/reviews/rca-release-shader-cache-check-2026-10-02.md` F2.
- **Recurrence (2026-10-23, #983):** the `project.mbproj` audit was rewritten without replaying the 2026-06 spider
  incident it was built for; its fixtures had no `type` attribute while every real row has one, and the new type rule
  passed the incident rows. The fix's own first regression test then repeated the gap one level down: it ran without a
  Native manifest carrying types, so re-adding the vanilla-type union still passed. Replay the incident with every input
  the code reads, each in its real shape. Source: `docs/reviews/rca-review-followups-2026-10-23.md` finding 1 and C1.

### A binary reader's fixture takes every width branch the shipped files take, proven by mutation (plan 035, 2026-10-02)
The packager's DebuggableAttribute reader had one fixture: PE32+, 2-byte heap and coded indexes, one row per table.
The installed `TAOM.dll` reads HeapSizes 0x05 (#Strings and #Blob indexes 4 bytes, #GUID 2), and its 20,114 MethodDef
rows alone make MemberRefParent and CustomAttributeType 4 bytes (TypeRef 1,349 and MemberRef 8,068 rows, both under
8,192); `TAOM.Dependencies.dll` is PE32 with every index 2 bytes. 16 of 22 mutations of the reader (heap width,
coded-index thresholds, row widths, the PE32 offset, the native guard) left all 85 tests green; by the tooling
lens's reading, three of them would have turned the Debug `TAOM.dll` into a confident "JIT optimization ON". A recurrence of "A parser tested only against the format you invented" earlier in
this file: there the format was invented, here it was real but minimal. The first fix widened the fixture from a
summary of the shape, not the measured shape: one switch set all three heap widths together and only TypeRef or
MemberRef rows widened the coded indexes, so five more mutants (two heap bits swapped, every heap width taken from
one bit, MethodDef dropped from either coded index) still left every test green while misreading the installed DLL.
- **Why missed:** the fixture was validated by System.Reflection.Metadata reading it back, which proves a fixture
  valid, not representative. The reader was right on real DLLs, so nothing failed to prompt a wider fixture. The
  fix was checked against the mutations already listed, not against new ones aimed at the shape it claimed.
- **Prevent:** read the header fields of each shipped file (HeapSizes, the row count of every table) and build one
  fixture with exactly those values (`test_the_installed_taom_dll_shape`), then vary each flag bit on its own and
  widen each coded index through each target table the real file uses. Write widths from the spec rather than the
  reader, read each new shape back with an independent reader, read a Debug and a Release form per shape so a
  constant answer cannot pass, and run mutations aimed at the measured shape: each must fail a test
  (`tools/tests/test_package_release.py`, `_managed_dll`).
- **Source:** `docs/reviews/rca-release-shader-cache-check-2026-10-02.md` F3, and the review record's
  "Convergence round 1".

### A guard's test needs an input its two outcomes disagree on, and a stubbed result never runs the code it stands in for (plan 037, 2026-10-04)
Plan 037's refuge listeners gained `if (AllRefuges.Count == 0) return;` and the marketplace gained a batched `GetItemCounts`. The three refuge tests passed a null `MapEvent`, which walks to no party whichever way the guard points, so inverting the guard in either listener passed all thirteen tests. The 64-case top-up oracle took its counts from a stub of the adapter and the one adapter test passed a null settlement, so a `GetItemCounts` returning zeros for every real settlement passed all ten cache tests (Codex, two P3s). The deep review had left the call-site inversions on the Not-tested list as needing a live `MapEvent` or `MobileParty`; a bare `MapEvent` graph, a bare `Settlement`, a real `ItemRoster` and a real `TroopRoster` reach every one of them except the speed model's, which calls the vanilla model first.
- **Why missed:** each test was written from the optimization's promise ("skip the walk", "one pass") with the cheapest input that runs the method, and the null input made both branches look alike; the oracle's stub supplied the answer the loop under test existed to compute. "Needs a live engine object" was taken from the plan's wording without trying the staging that "Structurally untestable is a claim to try" above describes.
- **Prevent:** for a guard, write one test where the guarded work would have a visible effect and the guard must stop it, and one where the guard must let it through; a null or empty argument is neither. For a stubbed collaborator, add a test of its own method on real engine objects (`TownRosterAdapterGetItemCountsTests`, the battle tests in `RefugeCampaignBehaviorTests`), then plant the plausible mutant (inverted, dropped, all zeros), watch the test fail and restore the file before committing the test.
- **Source:** `docs/reviews/rca-campaign-hot-paths-2026-10-02.md` Codex review rows C1 to C3.

### A pass-through test varies every flag it forwards, and a test is named for what it observes (plan 037 convergence, 2026-10-04)
The two `ApplyDesertion` tests added for Codex's call-order remark stubbed `ShouldEvaluate("gondor", false, false)` and invoked the method with `false, false`, so five one-token mutants of the gate call, three of the calculation call, and `IsHero` replaced by `true` (which makes every troop immune) passed all twenty tests of the two classes. The refuge tests added for Codex's other P3 were named `*_DoesNotWalkTheBattle` but asserted only that nothing is dispatched, and moving the guard below the walk passed all twenty too (convergence review, two LOW). The fix for those two left a smaller instance of each (a further review, two LOW): its two desertion rows `(true, false)` and `(false, true)` always disagree, so a flag replaced by the other flag's negation made the real call on both and passed all twenty-four runs, and the refuge pair `*_NoRefuge_ChecksTheBookFirst` kept a name claiming an order that a null event cannot show.
- **Why missed:** the desertion tests were written to pin the gate's polarity, which a constant `false, false` does; whether the flags were forwarded was never asked, and an NSubstitute stub on those same constants matches the mutant's call. The refuge fix built the positive half of Codex's request and treated its "observable enumeration boundary" as unobservable without saying so, so the report row read as complete. The fix repeated the shape one step later: it chose its desertion rows to differ in both flags and tried the mutants the finding had named, not every value the two flags can take, and its rename covered the two tests the finding named, not the file.
- **Prevent:** a test of a call that forwards flags runs every combination of them (two flags, four rows), stubs the guard so that every other combination answers the opposite, and asserts the flags on the downstream call too. Complementary rows are not enough: `(true, false)` and `(false, true)` catch a constant, a duplicate and a swap, but the second flag is the negation of the first on both, so a flag replaced by the other flag's negation makes the real call on both and passes; `(false, false)` and `(true, true)` are the rows that tell them apart. A test is named for what its assertions observe, and a finding that names two tests sends you to grep the whole file for the same claim. When a claim cannot be observed from a test (a walk that swallows its exceptions over plain members), pin it another way, here the IL call order the desertion gate already uses, and state the residual it leaves (call order, not control flow) in the test and in the report row. Plant the mutant, watch the new test fail, restore the file byte for byte.
- **Source:** `docs/reviews/rca-campaign-hot-paths-2026-10-02.md` Convergence rounds R3-1 and R3-2, and R4-1 and R4-2 for their residuals.

### A mutation check of a table-driven rule generates its mutants from the table (plan 038 convergence, 2026-10-04)
Plan 038's item type rule maps the `WeaponClass` enum (32 members) to item types through a 30-row table. The fix pass ran 36 scratch mutants of its new guards and recorded that none survived, but the tests drove three of the table's rows (OneHandedSword, Bow, Sling). A convergence reviewer sent LargeShield, Arrow, OneHandedPolearm, the Banner class and SmallShield to Invalid, one at a time, and every mutant passed all 123 tests; on the real data one such slip refuses 786 slot assignments across 585 troops. Generated per row (sent to Invalid, key mistyped, sent to another valid type), 82 of 90 mutants survived. The table was right, so the gap sat in the tests.
- **Why missed:** the mutants were chosen per guard from the rules the change added, so a 30-row table counted as one guard and three rows stood for thirty; "none survived" described the sample, not the rule.
- **Prevent:** for a lookup table that decides behaviour, generate the mutants from the table (each row sent to the failing value, its key mistyped, and sent to another valid value) and write one test row per table row against a hand-written copy of the engine's own table, never against the tool's. Report the mutant count per table, not only the total.
- **Source:** `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md` convergence of the Codex pass, Y1.

### A test that resolves a container graph runs every constructor in it: trace them before choosing the CI category (Race Abilities, 2026-10-04)
`RaceAbilitiesWiringTests` built the module's container and resolved `RaceAbilityRuntime` with no `RequiresGame` tag. The runtime's constructor builds four boundary parts, and each holds a `new MBList<Agent>()` field initializer; in the reference assemblies hosted CI builds against, `MBList`'s constructor is `throw null`. Locally the real DLLs are present, so the suite stayed green.
- **Why missed:** the engine construction sat three levels below the test (container, runtime constructor, the parts' field initializers), invisible from the test's own lines. `tests.md` says "even through TAOM code", but only a trace of the resolve finds the constructor that needs the game.
- **Prevent:** before leaving a container test untagged, follow every constructor the resolve reaches, field initializers included, for an engine type; tag `RequiresGame` on the method when one appears, so the class's source-only tests stay on CI (`RealmBordersWiringTests`, `ArmourAcquisitionWiringTests`, `WandererAllegianceWiringTests` are the shape).
- **Source:** `docs/reviews/rca-race-abilities-2026-10-04.md` R13 (lenses 1 and 4).

### A culture-id existence test reads the defining document, not every element of that name (Race Abilities, 2026-10-04)
The live-install test meant to prove every culture key in `race_abilities.json` exists counted any `<Culture id>` element in TAOM's ModuleData as a definition. Seven feature configs use that element for rows of their own, and `charactercreation/cc_body_properties.xml` carries `<Culture id="dale">`, so the exact wrong key the xml-data rule warns about would have passed.
- **Why missed:** the regex was written for the shape of a definition and never checked against the other files that share the element name; the BannerBearers lesson (keys must be real StringIds) was applied, but its test's narrower source was not copied.
- **Prevent:** pin culture keys against `taom_spcultures.xml` (assert its root is `SPCultures`) plus the six vanilla ids TAOM re-skins through `spcultures.xslt`. It needs no install, so it runs on CI (`ShippedBannerBearerConfigTests`, `ShippedRaceAbilitiesConfigTests`).
- **Source:** `docs/reviews/rca-race-abilities-2026-10-04.md` R18 (lens 7).

### A live-install test checks the engine's load set, not the folder (Race Ability glow, 2026-10-04)
The test meant to prove the configured spark effect exists globbed every `particle_systems*.xml` in Native's ModuleData. Two of those files (`particle_systems2.xml`, `particle_systems_old.xml`) are registered by no `project.mbproj`, so a name declared only there would pass while the game shows no sparks: the exact failure the test exists to catch.
- **Why missed:** the folder's files were taken to be what the engine loads; the load set is the module's registration manifest.
- **Prevent:** read the manifest's rows for the file kind (`type="particle_system"` in each module's `ModuleData/project.mbproj`) and scan only those. The same holds for any engine-registered data a test vouches for.
- **Source:** `docs/reviews/rca-race-ability-glow-2026-10-04.md` G2 (lens 4 M1, lenses 5 and 7).

### When a compiled default leaks into one config test, isolate its siblings too (Race Ability glow, 2026-10-04)
`GetConfig_GlowWhenNoOutlineIsAllowed_Warns` passed whatever the dwarf profile said: its JSON had no `cultures` section, so the config object's initializer supplied the compiled culture profiles, six of which glow. A sibling test had failed an hour earlier for the same leak, and only that test was changed.
- **Why missed:** a surprising failure was treated as one test's problem, not as a property of the test helper.
- **Prevent:** a config test names every section the code under test reads, empty when unused; when one test surprises you with a default, fix the shared helper and add the negative case (here, a cap of 0 with no glow set raises no warning).
- **Source:** `docs/reviews/rca-race-ability-glow-2026-10-04.md` G3 (lens 4 L1).

### A "game-only" label excuses the loop it names, not a decision added beside it (Tournament Rewards, 2026-10-04)
`TournamentServiceTests` excuses `BuildPrizePool` from tests because its loop over `Items.All` is game-only and
every decision in it is a tested `TournamentPrizeRules` call. `PrizeChoices` was added beside it with its own
decision, the prize band, inline and reading `Game.Current`, and no test reached it. The troll-gear review named this
shape (logic placed where a label said tests cannot follow) the same day.
- **Why missed:** the label was read as covering the class, not the one method it names.
- **Prevent:** when a method lands in a class with a game-only excuse, move each decision it makes into the pure
  rules class and test it there; the excuse names its methods one by one.
- **Source:** `docs/reviews/rca-tournament-rewards-2026-10-04.md` T1 (lenses 1 and 4); repeat of
  `docs/reviews/rca-troll-gear-tournament-prizes-2026-10-02.md` finding 2.

### A test pinned to one engine build skips at the next bump: give it a table of builds, not one constant (2026-10-05)
Seven native address tests (`ClipBudgetSignatureInstalledBinaryTests`, five Ghidra CLI tests in
`tools/tests/test_native_decompile.py`, `test_known_methods_resolve_to_their_registered_implementations`)
compared against a single v1.5.3 constant and returned Inconclusive or skip on any other build, so the
v1.5.4 bump switched them off with a green run.
- **Why missed:** a skip reads as "not applicable", and the bump checklist did not name the tests.
- **Prevent:** key such pins by build (file length or engine version) in a table, keep the old rows, add a
  row at every bump, and let an unlisted build skip with a message naming the table. `/engine-bump`
  Phase 4 step 7 lists the three tables.
- **Source:** `docs/reviews/rca-engine-bump-v1.5.4-2026-10-05.md` F6.

### A boundary test gives each mapped field its own non-default value, and a call-site pin covers every argument with more than one candidate (#737, 2026-10-05)
- **Why missed:** the #737 facade tests passed zero damage, empty blow flags and a non-charge collision, so a swapped flag mask or a dropped field mapped default to default and passed. The source pin on the model's call sites covered only "the seams that take two agents" and missed the refuge step's agent origin (one of four on `AttackInformation`) and the shield seam's base result, where a wrong argument also compiles.
- **Prevent:** give every field a boundary maps a distinct non-default value (`CollisionDataFixture` writes the get-only `AttackCollisionData` members; a bare `Agent` from `FormatterServices.GetUninitializedObject` reaches code that reads the agent only past a guard). Choose pins by the mistake, not by the type: list each argument's in-scope candidates of the same type and pin every call site that has more than one.
- **Source:** `docs/reviews/rca-combat-mechanics-model-split-2026-10-05.md` F2, F3.

### A wiring pin checks the effect, not just that the call is there (#742, 2026-10-06)
- **Why missed:** the pin for `taom.spawn_troops` checked that `CreatureBanditRules.SpawnsOnPlayerSide` was called before the team lookup. Deleting the line that assigned its answer left every test green while the creature went back to the player's side under a note saying otherwise.
- **Prevent:** pin the statement that carries the answer into the code that uses it (here the call and its assignment are one statement, and the pin targets it), or drive the path end to end. Ask of every source pin: if the result of this call were thrown away, would the pin fail?
- **Source:** `docs/reviews/rca-refuge-crews-creature-allies-2026-10-06.md` F8.

### A bench win on a save-path patch is not a game win: measure it in game before it ships (yotthani, 2026-10-04)
yotthani's `save-fast` patch cut allocation and was byte-identical to vanilla on an offline save bench, 23 % faster under workstation GC and 35 % under server GC. In game the same patch made `SaveContext.Save` about 2.7 times slower (3.2 s and 2.8 s against 1.04 s and 1.08 s, with 1.8 GB more allocated). Re-running the bench with the game's Harmony 2.4.2, ButterLib's save-system patches, the timing probes and server GC still showed a win, and the cause was never found; the remaining differences are the engine's native parallel driver and fully initialised objects. The patch was dropped.
- **Why missed:** byte equality and a bench timing were read as proof of both correctness and speed; the bench ran the save through the CLR thread pool, not the engine's worker threads, with objects loaded without their load callbacks.
- **Prevent:** a performance patch on the save path, or on any path the engine runs through its own parallel driver, counts as verified only after an in-game measurement against the same session without it. State the bench and the game figures separately in the commit body.
- **Source:** yotthani, MithrilForge `docs/engine/perf.md`, `save-fast` sections of 2026-10-04 (in game on v1.5.3; v1.5.4: not re-checked).

### A shipped-config test reads the file without the provider's merge (#749, 2026-10-06)
- **Why missed:** the Lindon survival-bonus test copied `BattleBalanceConfigProvider`'s `JsonConvert.DeserializeObject<T>(json)`. Json.NET's default `ObjectCreationHandling.Auto` reuses a pre-initialised dictionary property and merges the file's keys into it, so with the compiled default also holding `lindon`, the "file has no lindon row" assert could never fire. RED had been checked only when both rows were absent.
- **Prevent:** when a test pins what a JSON file carries and the target class initialises a collection, deserialize with `ObjectCreationHandling.Replace`, then prove RED by removing the row from the file while the compiled default still has it.
- **Source:** `docs/reviews/rca-lindon-balance-tables-2026-10-06.md` finding 1.

### A rule that reads a parsed field needs a shipped-data test that the field is populated
`CareerChoiceDefinition.GroupId` was empty for all 2,100 shipped group choices because the loader read
it from an attribute no nested choice carries. The tier gate, the keystone rule and the foreign-choice
repair all keyed on it and silently did nothing; every test built the definitions by hand with the
field set, and the one click test drove an unbound method instead of the command the prefab binds.
- **Why missed:** the tests encoded the author's belief about the data, not the parser's output. Second
  occurrence of the stubbed-collaborator lesson in `state-lifecycle-save.md`.
- **Prevent:** for every rule that reads a field the loader fills, add one test over the SHIPPED data
  that the field is populated, and drive behaviour tests through the command the UI binds
  (`Command.Click`), never a sibling method.
- **Source:** `docs/reviews/rca-career-e1e3-2026-10-08.md` (#766, W1-01).

### Gate a data-switched destructive path with a shipped-data invariant before any data switches it on (2026-10-14)
Career forks lock a pick for good once `max_picks` is set on its group, and `point_levels` shrinks the point
budget; only a `tree_version` bump refunds old saves. Nothing tied the three attributes together, so a later data
edit could have locked or shrunk every old save without a refund.
- **Why missed:** each attribute was validated alone, and no shipped data used them yet, so no test could fail.
  Second occurrence of the 2026-10-08 career RCA pattern 2 (a dormant destructive path switched on by data).
- **Prevent:** when code ships a destructive behaviour that data will turn on later, write the shipped-data
  invariant test in the same commit, even if it passes vacuously today (here: a career with a fork group or point
  levels has `tree_version >= 2`, and no career mixes fork and unlimited groups).
- **Source:** `docs/reviews/rca-career-e4e7-2026-10-14.md` finding 13.

### Mutation-check a source-text pin: feed it the cheapest regression that keeps its predicate true (#764, 2026-10-08)
A source-text test that pins a wiring invariant ("SubModule builds this behavior with `new` per campaign") is only as strong as the shapes it rejects. The first `WarOfTheRingWiringTests` checked that `new WarOfTheRingBehavior(` appeared and that no `Resolve<...>` of it did; a cached construction, `AddBehavior(_cachedWotr ??= new WarOfTheRingBehavior(...))`, kept every predicate true while it broke the per-campaign reset the test existed to protect.
- **Why missed:** the pin copied the contains-check shape of `FieldCampWiringTests`, which guards against a link being DROPPED, while this one guards against an instance being SHARED. Neither the design lens that proposed it nor the orchestrator tried a regression against it; Codex did, by evaluating the predicates on the mutant in memory.
- **Prevent:** for every source-text pin, write the two or three cheapest edits that would break the invariant while keeping the code compiling (a cached field, a static, a second construction, a container resolve), and add each as a negative row the predicate must reject. Pin the exact expression shape (here: inline as the `AddBehavior` argument, exactly once) rather than the presence of a token.
- **Source:** `docs/reviews/rca-wotr-session-reset-2026-10-08.md`, Codex finding C1.


### A host path that reads `Campaign.Current` is untested until the read is injected (#772, 2026-10-08)
`WarOfTheRingBehavior.OnSessionLaunched` computed the elapsed days from `Campaign.Current.Models.CampaignTimeModel...` before calling the service, which a unit test cannot build. The only test drove the client branch and asserted absence (`DidNotReceive`), so deleting `ReconcileDeclaredWars()` from the host path, or moving it after the phase check, left all six behavior tests green. Codex proved both mutants (6 of 6 passed); the service tests prove what the service does when called, not that a host save load calls it.
- **Why missed:** the review lenses read the call site and judged it covered by the service tests and a source-text hint; nobody deleted the call. An absence assertion on the client path is a different test from a presence-and-order assertion on the host path.
- **Prevent:** give the behavior an optional `Func<float>` clock (tests pass a fixed day, the game reads the campaign's elapsed days), then assert the host path with `Received.InOrder` and the daily tick's own order (since #1163 the daily tick runs the repair after the phase check). Prove each such test by mutation: remove the call, move it after the phase check, and see the test fail (1 failed, 7 passed here), then restore the file byte for byte. For any handler with a client gate, write the positive host test first.
- **Source:** `docs/reviews/rca-wotr-phase2-wars-2026-10-08.md` (#772), Codex R2.

### A coverage check must be per entity: another entity's rows never fill this one's days
The War Chronicle ledger analyzer answered "does every day 1 to 119 carry a capital state?" over the union of all kingdoms. Mordor's complete rows covered every day, so Gondor, held on day 1 and unheld on day 120 with nothing between, produced PASS where the loss could have happened on any of 118 unseen days. The first fix (B01) had added a coverage rule and every fixture used one kingdom, so no test could tell "some kingdom has a row" from "each kingdom has a row". A second flaw sat beside it: a first row already at `cap=0` was ignored because the code wanted an observed 1 to 0 transition.
- **Why missed:** the rule was written as a property of the log's days, and the test data had one entity, which makes the per-day and per-entity readings identical. Edge cases (`cap=na`, a kingdom first seen late, a destroyed kingdom) were not listed, so none had a fixture.
- **Prevent:** when a check says "every X has data", name the entity the claim is about and group by it before testing coverage. Give the fixture at least two entities, one complete and one with a hole, and assert the verdict names the incomplete one. List the entity lifecycle cases (late start, early end, not applicable) and write one test each. Treat any single row that already proves the failure as a failure, not as missing a transition.
- **Source:** `docs/reviews/rca-war-chronicle-batch-a-2026-10-09.md`, Codex F1 and F2 (#765).

### A line-number label that drifted twice gets a gate (formation presets, 2026-10-09)
`ReflectionSiteBindingTests` labels each reflection site `File.cs:N`, and `reflection-sites.md` repeats the labels.
Plan 022 found the `OOBOverlayService` labels three lines off after a constructor change, fixed them, and recorded line
labels as "a known weak pointer". Item 5 grew the same constructor and moved them again; a repo-wide check then
found six labels pointing at the wrong code, three of them wrong since the commit that added them the day before, and
a catalogue row missing.
- **Why missed:** a label shows only in a failure message, so a stale one costs nothing until someone follows it; and
  no convention said which line of a multi-line lookup to label.
- **Prevent:** `ReflectionSiteBindingTests.EveryLineLabel_PointsAtALineThatNamesItsMember` (comments blanked) fails
  when a labelled line does not spell its member, and `EveryDataRow_HasAMatchingRowInTheCatalogue` fails when
  `reflection-sites.md` lacks a row. Write the convention a gate enforces beside it (label the line that spells the
  member). A pointer that drifts a second time gets a gate, not a third hand edit.
- **Source:** `docs/reviews/rca-formation-presets-2026-10-09.md` finding 8;
  `docs/reviews/rca-order-of-battle-auto-assign-2026-09-24.md` row 6.

### A setting with an MCM default and a JSON default gets a test that the two are equal (Dread Aura, 2026-10-15)
With MCM loaded, the MCM property's initializer is the value players get, and the JSON value is only the fallback.
The Dread Aura's radius moved from 12 to 5 m in both, and the only tests pinned the JSON side
(`ShippedConfig_BalanceValuesMatchTheDocumentedTable`) or overwrote the MCM value before asserting. A later edit to
one initializer would have shipped a different aura from the one the docs and the balance tests describe.
- **Why missed:** the change's tests covered the changed values, not the invariant between the two homes of one
  default. `CombatMechanicsSettingsProviderTests` and `FieldCommissionSettingsProviderTests` already carry the
  check; nothing names it as a convention.
- **Prevent:** a settings provider that merges MCM over JSON gets one test comparing `new TaomSettings().<Knob>`
  with the compiled config default for every knob both sides define
  (`DreadAuraSettingsProviderTests.McmDefaults_MatchTheCompiledProfileDefaults`).
- **Source:** `docs/reviews/rca-dread-aura-local-2026-10-15.md` F7.

### The first extension of a new shape gets the gate read for a skip on that shape (Shadowfax Screens, 2026-10-18)
`PrefabExtensionBindingTests` skipped any `[PrefabExtension]` without an XPath before it looked the movie up. No TAOM
extension had a null XPath, so the skip never fired, and the gate's docstring still claimed every extension was
checked. The first whole-document patch (nine movie names) went straight through it; a renamed movie would have
left that screen animating with no error, because UIExtenderEx files such a patch by name and silently matches
nothing.
- **Why missed:** the author wrote a hand-copied name list for the new class and never read the existing gate for
  the new shape. This repeats the class in `rca-binding-gate-no-silent-skips-2026-09-24.md`.
- **Prevent:** when a change adds the first instance of a shape a gate branches on (no XPath, a new patch base type,
  a new attribute form), read the gate's `continue` and `skip` lines for that shape and make the shape pass through
  the checks that still apply. Prove it with a mutant of the new instance (`ClanScreen` to `Clanscreen`).
- **Source:** `docs/reviews/rca-shadowfax-screens-2026-10-18.md` F1.

### A fake must not pass a shared rule through or hold values the engine clamps (2026-10-19)

Hard Questions reused Execution's relation rule, and its test fixture made the rule return every delta unchanged
and resolved every side Neutral. In production that same Neutral setup zeroes every delta, so a Khand or Umbar
lord cost no relation at all, while 114 tests passed. The same suite fed companions Honor 3 to 20, which the
engine clamps to 2 (`Hero.SetTraitLevel`, `DefaultTraits` -2..2), so a penalty cap that could never apply looked
tested.
- **Why missed:** the fakes were written from the author's model of the engine and of the shared rule, so they
  could not disagree with it.
- **Prevent:** when a feature reuses another feature's rule, add at least one test over the REAL rule service
  (construct it with its real dependencies) for each branch the feature depends on, Neutral included. Keep every
  faked engine value inside the range the engine can hold (trait levels -2..2, relations -100..100) and test the
  edges of that range.
- **Source:** `docs/reviews/rca-hard-questions-2026-10-19.md` H3, M2.

### Menu and mission hooks are tested with source pins, not left as "needs the game" (Host Review, 2026-10-19)
Host Review's first build, reviewed before any commit, had tests for the service and the troop supplier only. The menu slot, the
callback that sets `DisableDying` and the launcher's behavior list had none, against the 80% hook target in
`.claude/rules/tests.md`.
- **Why missed:** the build brief listed service tests, and the builder took "needs the game" as the end of it.
- **Prevent:** for each hook that cannot run without the game, pin the decision it encodes from the source text (menu
  id, option id, index, isLeave, the callback a flag is set in, a list entry), as `RefugeWiringTests` does, and build
  the campaign behavior once in a RequiresGame factory test. Name these tests in the build brief.
- **Source:** `docs/reviews/rca-host-review-2026-10-19.md` rows 2 and 17.

### A hook test that passes a null instance proves only the null guard

Every Hidden Hosts hook test called the prefixes with `__instance = null`. Both prefixes test
`__instance == null` first, so the tests named "no service runs vanilla" and "setting off runs
vanilla" stayed green with those guards deleted, and the one line of behaviour in the encyclopedia
prefix could flip polarity unseen. The builder had judged that `PartyNameplateVM` and
`MobilePartyVisual` "cannot be built in a test host"; 21 TAOM test files already build engine objects
with `FormatterServices.GetUninitializedObject`, and both types worked that way.
- **Why missed:** a reasonable-sounding limitation was written into the test file's comment and the
  feature doc instead of being tried.
- **Prevent:** a test for a branch must reach that branch: check that no earlier guard returns first
  for the arguments you pass. Before declaring an engine type unbuildable, try
  `FormatterServices.GetUninitializedObject` and set the members the code reads by reflection. When
  RED-first was lost, prove the tests by mutation (this file, "run the suite once before the
  implementation exists").
- **Source:** `docs/reviews/rca-hidden-hosts-2026-10-19.md` finding 2.

### A fix's regression test fails on the old route at the caller that chooses the route (Quick Actions, 2026-10-19)
The May 2026 Quick Actions review recorded "route Unequip All through `InventoryLogic`" as fixed. The new route went
into `InventoryVMAdapter`, but `QuickActionsService.UnequipAll` kept calling the direct-write adapter, and the test
`UnequipAll_DelegatesToEquipmentAdapter_ReturnsCount` asserted exactly that call. The bug stayed for five months
behind a green suite and an RCA that said it was done.
- **Why missed:** the regression test was written against the class that received the new code, not against the
  caller that decides which class runs.
- **Prevent:** when a fix adds a new route, its test asserts the caller takes it (`Received(1)` on the new adapter
  member) and would fail with the old wiring; an RCA marks a finding fixed only with that test named.
- **Source:** `docs/reviews/rca-quickactions-unequip-2026-10-19.md` row 2.

### `Received(1).X(n)` does not prove X ran once (2026-10-19)
Hard Questions' summary-line tests asserted `Received(1).ShowRelationsHurt(2)`. NSubstitute counts only the calls
whose arguments match, so a loop calling `ShowRelationsHurt(++charged)` (1, then 2) also passes, although the
feature promises one line. The fixtures also had as many hits as relation owners, so counting hits instead of
owners passed too.
- **Why missed:** the assertion read as "called once with 2" and the fixtures were built from the happy path.
- **Prevent:** when a test claims a single call, assert `ReceivedWithAnyArgs(1)` beside the argument check; when a
  method counts or deduplicates, give the fixture inputs where the raw and the deduplicated counts differ.
- **Source:** `docs/reviews/rca-hard-questions-2026-10-19.md` S3.
### Flags an adapter derives from engine state need a test that reaches the derivation (#861, 2026-10-18)
Bonds of Battle's service tests built `BattleSnapshot` records by hand, so every participant was a well-formed mobile
party. The adapter that maps a real `MapEvent` into those flags had no test, and the hideout case (a settlement
`PartyBase` on the defending side) passed a green suite of 161 cases.
- **Why missed:** the service was fully tested and the adapter is "tested through the service" by convention, but
  the service never saw an adapter-produced snapshot.
- **Prevent:** when an adapter turns engine objects into eligibility flags, keep the decision in the service over raw
  facts (`HasMobileParty`, `IsHideoutBattle`) so the service tests can feed the engine's odd shapes, and add one service
  test per engine shape the decompile shows (hideout, siege, raid, army).
- **Source:** `docs/reviews/rca-bonds-of-battle-2026-10-18.md` finding 1.
)

### Every A/B step names the side the tester plays and the scene, and is checked runnable before it ships (horse stand, 2026-10-19)
The horse stand's first A/B did not say which side to play, though the player's team never stands; its player-team
step passed even with the rule deleted; it named no scene, and no Custom Battle field scene has a forest without
chokes; and its looters step cannot run in Custom Battle, which drops bandit cultures. Fourth time on file
(entries near lines 324, 1102 and 1187 of this file).
- **Why missed:** the steps were written from the feature's view, not the tester's.
- **Prevent:** each A/B step states the side the tester plays, the scene (with the fact that makes it fit, read from
  the scene file), the line to read and the input that makes the step fail if the rule is broken. A step Custom Battle
  cannot produce (bandit cultures, ally teams) goes to a campaign cell.
- **Source:** `docs/reviews/rca-horse-stand-2026-10-19.md` rows 5, 6, 21 and 22.
### A test that pins the random source proves only the deterministic core: sum the result over every roll (#861, 2026-10-19)
Bonds of Battle claimed that splitting a troop gift into small Dones never pays more. The property test fixed the
-1 to +1 spread at 0, so it passed, while a floor of 1 at the lowest base made five small Dones average 6.7 points
against 5 for one large Done.
- **Why missed:** the random term was stubbed to its centre, so no test exercised the floor that only the low rolls hit.
- **Prevent:** when a claim must hold for a random result, enumerate every value of the random seam in the test (sum or
  check each roll), not one fixed value. A test that pins the seam is a test of the arithmetic, not of the claim.
- **Source:** `docs/reviews/rca-bonds-of-battle-decisions-2026-10-19.md` finding 3.

### A plan brief restates every approved behaviour as a numbered acceptance list (Fell Foes, 2026-10-19)
Mike approved "a fleeing enemy that loses health near 1 to 3 of your men turns, and nearby routers rally with him".
The plan brief summarised the rule and, in its Decisions list, deferred "Captain's rally", a different hero-led rally.
The builder read the base rally as deferred and built "a router near 1 to 3 men turns", with no hit and no rally.
Only the completeness lens caught it.
- **Why missed:** the approved wording lived in the issue comment; the brief the builder worked from paraphrased it next
  to a similarly named deferred item.
- **Prevent:** the plan brief quotes each approved behaviour verbatim as a numbered acceptance item, and lists deferred
  items under their own names with one line on how they differ. The builder's report ticks each item or names it as
  not built.
- **Source:** `docs/reviews/rca-fell-foes-2026-10-19.md` row 1.

### Prove a guard test RED by deleting the line it guards (Fell Foes, 2026-10-19)
Four Fell Foes tests passed with the line they guard deleted: a source-text count of `Release()` that also matched the
method's own declaration, a rollback test whose router was dropped from the set anyway, a fresh-service test that the
hit trigger made pass either way, and a set test that accepted a copy. Repeat of the entry near line 365 of this file.
- **Why missed:** each test was written against the behaviour as built and run green; none was run against the bug.
- **Prevent:** for every test that guards one line (a release, a rollback, a reset, a gate), delete that line locally,
  run the test, see it fail, restore the line, and quote the RED run in the report. A count over source text counts
  call sites only (`Release();`, not `Release()`).
- **Source:** `docs/reviews/rca-fell-foes-2026-10-19.md` rows 9 and 29.
### A coverage gate reads the value the runtime reads and asserts how much it parsed (#932, #938, 2026-10-19)
Two gates built the same day checked less than they appeared to. The bearer banner gate checked every lord's
culture, but BannerBearers picks a banner by the formation's majority troop culture, and Lindon and Blue Craig lords
field rivendell and goblin troops. The patch number gate matched one phrasing of a feature-map row and read 10 of
53 rows that name a number; after a rebase it would have checked one row fewer and still passed.
- **Why missed:** each gate's input was chosen for convenience (a scan another test already had, one regex), not
  traced from the runtime reader.
- **Prevent:** trace the value from its runtime consumer before choosing what the gate reads, and give every gate
  over parsed text a floor on what it found, so an input that stops matching fails instead of passing.
- **Source:** `docs/reviews/rca-culture-fallback-followups-2026-10-19.md` F2, F3, F7.

### A new marker block goes ahead of a generator region that re-inserts itself at the closing tag (Dale expansion, 2026-10-20)
The Dale block was first appended after the Arthedain generator's block in `clans.xml`, `lords.xml` and `heroes.xml`.
`generate_new_faction_kingdoms.py` upserts its block at the closing tag, so a rerun would have moved it past Dale's.
`test_generator_regions_in_sync.py` caught it, but only in the pytest folder nobody ran before the commit.
- **Why missed:** the gate lives in `tools/tests/`, outside the C# suite that the commit routine runs.
- **Prevent:** run `python -m pytest tools/tests` for any change to generated XML, and keep a new hand-authored marker
  block ahead of any region a generator re-inserts at the closing tag.
- **Source:** `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`.
- **Update 2026-10-23 (#947):** `generate_new_faction_kingdoms.py` now replaces its block where it stands and
  refuses a second marker region, so the "keep it ahead" rule no longer applies to that generator. A copy of
  the rows without the exact markers still passes the generator; `validate_moduledata.py` catches it:
  `SCHEMA_INVALID` for a clan, hero or kingdom (engine `xs:unique`, #974), `DUPLICATE_NPC_ID` for a lord.

### A feature copied from a sibling copies the sibling's test list too (#825, 2026-10-20)
Crown Guard copied Tavern Specialities' module shape but not its apply-and-JIT binding test or its "adds no behavior
and no model" assertion, the same gap the Bard Town Guard review found one feature earlier.
- **Why missed:** the build brief named the sibling's code files as the pattern, not its test files.
- **Prevent:** when a brief names a sibling feature as the pattern, list the sibling's test files and test names in
  the brief and require one counterpart for each, or a stated reason why it does not apply.
- **Source:** `docs/reviews/rca-crown-guard-2026-10-20.md` F6, F7.

### A gate counts what it parsed against what exists (#951, 2026-10-20)
The banner icon gate matched keys made of digits and dots, so it silently skipped the 18 keys holding a negative rotation, and two of those named icons that do not exist. Its floor (more than 100 keys) still passed.
- **Why missed:** the pattern was written from the keys the author looked at, and the floor counted parsed keys, not declared ones.
- **Prevent:** assert that the parsed count equals every declaration of the thing (here every `banner_key`), so a pattern that cannot read an entry fails instead of skipping it.
- **Source:** `docs/reviews/rca-followups-949-952-2026-10-20.md` F1.

### Build a fake's result from the engine's inputs, never from the caller's identity (#952, 2026-10-20)
The face roll fake put the hero id into every rolled key, so every result was unique by construction: a constant seed passed all tests, and the data gate could only ever report the twins it allowlists.
- **Why missed:** the fake was written to make results tell apart, not to behave like the engine, which returns the same face for the same race, sex, face, variation and seed.
- **Prevent:** derive a fake's output only from the inputs the engine uses, then mutate the code under test (a constant seed here) and confirm a test fails before trusting the suite.
- **Source:** `docs/reviews/rca-followups-949-952-2026-10-20.md` F5.
### A console command's shape is the binding test's job, and an untagged attribute read breaks the no-game run (#825, 2026-10-20)
The `taom.play_coronation` build added its own shape test, which read the command's attribute with
`GetCustomAttribute`. That runs the TaleWorlds attribute constructor, which throws in the reference-assembly stub, so
the test would fail the no-game unit run; `ConsoleCommandBindingTests` already checks shape, group, name and gate for
every command.
- **Why missed:** the brief asked for "a format/shape test like the sibling" and did not name the RequiresGame rule in
  `.claude/rules/tests.md`, which lists exactly this constructor case.
- **Prevent:** a new console command gets tests for its pure formatters only; its shape is covered assembly-wide. Any
  test that reads a TaleWorlds attribute through reflection carries `[TestCategory("RequiresGame")]`, or reads
  `CustomAttributeData` instead, which does not run the constructor.
- **Source:** `docs/reviews/rca-crown-guard-2026-10-20.md` G1.
### A fail-open read needs a test that expects true for every shape it must not fail on (#954, 2026-10-20)
Enlistment's raid reader catches every exception and returns false, which joins the soldier. Its only
test was a source-text pin; removing the `IsMobile` guard made the read throw on the village's own
settlement party, the catch returned false, and every raid was joined again with the suite green. A
staging bug in the first reader test hid the same way.
- **Why missed:** "engine types cannot be built in a unit test" was accepted without checking, though
  the repo already stages bare `MapEvent` objects; and a pin read with comments matched the summary.
- **Prevent:** for a reader whose catch returns the safe answer, stage the engine objects in a
  `RequiresGame` test and include shapes that expect the non-fail value on the same member chain, so a
  throw turns them red; prove RED by deleting each guard. Read source pins with
  `RepoPaths.ReadSource(path, stripComments: true)`.
- **Source:** `docs/reviews/rca-enlistment-relief-lord-2026-10-20.md` F1.

### A plan's budgets and cadences are acceptance items too (Lost Footing, 2026-10-20)
The plan said "64 agents per frame" in its shape section. The acceptance list the builder ticked did not carry it, and the
build read 64 agents per one-second pass, so a sweep took 16 s at 1,000 agents and every "2 s" window meant 16 to 24 s.
Second occurrence of the acceptance-list gap after Fell Foes (entry above, "A plan brief restates every approved
behaviour").
- **Why missed:** the acceptance list held behaviours, not constraints.
- **Prevent:** every number the design depends on (per-frame budgets, cadences, windows, caps) is an acceptance item with
  its unit, and a test pins it (here: N agents over N/64 ticks, each read once).
- **Source:** `docs/reviews/rca-lost-footing-2026-10-20.md` row 3.

### When a test helper is extracted, its floors move with it (#956, 2026-10-20)
`CultureRaceConsistencyTests` moved its race scan into a shared helper for a new gate and left behind the two asserts
that the scan found a race in `lords.xml` and in `lords.xslt`. Both gates could then pass on a broken scan, and the new
gate's own floor (at least 10 races) was met by `cultures.json` alone, so `sauron`, reachable only through
`lords.xslt`, would have dropped out unseen.
- **Why missed:** "behaviour unchanged" was checked by the old test staying green, which a missing floor does not show.
- **Prevent:** when a scan moves into a helper, the asserts that prove the scan read something move into the helper
  too, so every caller keeps them; a new gate's floor must not be satisfiable by an input other than the one it guards.
- **Source:** `docs/reviews/rca-coronation-fixes-2026-10-20.md` C1.
### A guard test pinned to today's file layout, and a pair table that misses pairings, pass while the rule is open (#864, 2026-10-20)
Good Deeds' slot-filler guard read `Main` twice and would have failed on a legitimate reader of
`Models.PrisonerDonationModel`. The Pair rows covered 7 of the 9 pairings while the doc said nine, and the tournament
call's arguments were not pinned, so a swapped argument passed.
- **Why missed:** each test was written to pass against the files as built, not against the rule it names.
- **Prevent:** a guard reads each file once and states what it excludes; a table-driven test enumerates the full
  product (assert the row count equals the doc's number); a call that takes the feature's reward or amounts has its
  arguments asserted, not only that it happened.
- **Source:** `docs/reviews/rca-good-deeds-2026-10-20.md` finding 8.

### A text scan cannot see a target-typed `new(`: use the compiler or the IL (#957, 2026-10-20)
The first gate for "no pair is built outside `FactionSides`" scanned source text for `new SideIds(`. The trunk bug had been written `=> new(lord.KingdomId ?? "", lord.CultureId ?? "")`, which names no type, and the extended scan still missed `Use(new(a, b))` and a `with` copy in any position the patterns did not list. Making the constructor private fixed the struct and left the record open.
- **Why missed:** the scan was written from the shapes the author could think of, and a text pattern for a call has no way to know the type of an expression.
- **Prevent:** gate a construction or a call on what the compiler emitted. `SidePairScanTests` walks the IL of `TAOM.dll` through `IlCallScanner`, keys callers by their outermost type (lambdas and iterators live in nested compiler types), requires the allow-list and the observed callers to match both ways, and carries a control test that compiles each banned shape into the test assembly and demands the scan find it. When a text scan is all that is possible, say plainly in its docstring which shapes it cannot see.
- **Source:** `docs/reviews/rca-tokens-of-esteem-sides-2026-10-20.md`, wave 1 finding 1 and wave 2 finding P1.
### A gate test must be able to fail when the gate is removed (Hammerhand, 2026-10-20)
Four facade tests passed null agents and asserted the service was never asked. With any gate clause deleted they still
passed, because the context builder declined the null agents anyway. The service tests built contexts by hand with the
gate's input false, so they also could not show that real input always tripped it.
- **Why missed:** each test proved its clause under input that never reaches the clause.
- **Prevent:** before trusting a gate test, delete the clause and confirm the test goes red; if it cannot (the decline comes
  from a later step), pin the gate on the source and test the decision where it is made. Feed at least one test the input
  the engine actually produces (here a ShrugOff-flagged bash).
- **Source:** `docs/reviews/rca-hammerhand-2026-10-20.md` rows 1 and 7.
### Re-apply a load-time invariant after every later phase that can change the data (Oaths of Service, 2026-10-19)
`Validate` dropped hire terms that asked for nothing, at load. `ResolveIds`, at session launch, then removes an
item id the Armory has renamed. The defect was latent: no shipped config had hire items, but a renamed id would
have left `gold: 0` with no items, which hires for free behind "My price is .".
- **Why missed:** each phase had its own tests, and no test fed the first phase's output through the second.
- **Prevent:** when validation runs in two phases, write the invariant once and run it at the end of both, and
  add one test that crosses the phases (valid at load, invalid after resolution).
- **Source:** [rca-oaths-of-service-2026-10-19.md](../rca-oaths-of-service-2026-10-19.md) finding 4.

### A fixture default must be a value production can return in the case under test (#960, 2026-10-21)
The battle-service fixture stubbed the war top-up to succeed, so the new vassal sit-out tests ran a
combination the real service cannot produce (for a vassal the top-up always refuses where the sit-out
fires), and every real sit-out logged "joining anyway" first.
- **Why missed:** the new tests inherited a convenient fixture default and asserted only the outcome.
- **Prevent:** when a new rule runs beside an existing call, stub that call with what production returns
  in the new case, and assert the calls that must not happen.
- **Source:** `docs/reviews/rca-enlistment-vassal-sit-out-2026-10-21.md` F1.
### A guarantee stated in a test name or a doc sentence names the assertion that fails when it breaks

Hidden party orders (#848) rests on one engine fact: every call of `MobileParty.GetBehaviorText` inside an open party or
army tooltip frame is on the frame's own subject, so the postfix never reads `__instance`. The docs said "the exact
caller list is pinned from the IL"; the pin matched callers by class prefix, found only the first wrapper call per
builder, and its "never by SandBox UI" half passed if that assembly did not load. A constructor pin guarded nothing the
build did not already guard, a checklist line ("the map tracker tooltip of a far party hides them") could never fail
because vanilla prints no orders row there, and a limit was documented in one direction. The code was right; the words
around it claimed more than any check provided.
- **Why missed:** pins were written from the design's intent and docs from the pins' names; nobody compared each
  sentence with the assertion behind it.
- **Prevent:** for every "pinned", "exactly", "only", "never" or "the only caller" in a test name, doc or registry
  entry, name the assertion that would fail if it broke (an exact set, an exact count, an assertion that the scanned
  assembly loaded). A guarantee with no such assertion is reworded or gets one. A checklist line names the vanilla
  condition under which the thing it checks is shown at all, and which screen each caller opens.
- **Source:** `docs/reviews/rca-hidden-orders-2026-10-20.md` findings 1, 3, 5 and 6, and C1.
- **Recurrence (2026-10-23, Under the Eaves):** a pure rule with a full eight-row truth table looked like coverage,
  but the contributor passed it literal `true, false`, so six rows were unreachable and the real decisions were early
  returns no test ran; the builder's own mutation log showed three gate mutations caught only by a text-order test and
  read it as "caught". A table pins production only if production passes the table's inputs; check that, and treat a
  mutation caught only by a source-text test as a weak catch. Source: `docs/reviews/rca-under-the-eaves-2026-10-23.md` C1.

### A gate exemption names the exempt items, never a rule (co-op player attribution, 2026-10-21)
To let Patch113 pass without BannerlordCoop installed, `HarmonyPatchBindingTests` was changed to pass any patch whose
`Prepare()` returns false. Three engine patches (`CultureStageView_*`) express their own target check that way, so an
engine rename would have turned the gate green while Harmony skipped them in game.
- **Why missed:** the fix was written as a rule for every patch to make one patch pass; the comment named only one.
- **Prevent:** an exemption in a gate is a named set (`ThirdPartyTargetPatches`), with its reason, and every other
  case still meets the full check.
- **Source:** [rca-coop-player-attribution-2026-10-21.md](../rca-coop-player-attribution-2026-10-21.md) finding 4.

### A moved method with a new branch applies the policy on every branch (co-op mission gating, 2026-10-21)
C1 moved the single-player daily tick into a service verbatim and added a session branch that calls the earning
policy. The old branch did not call it, so a dedicated server with no session would tick its placeholder hero.
- **Why missed:** the new branch was reviewed; the moved branch was taken as already correct.
- **Prevent:** when a policy has a session input, test the policy's whole input table through each caller, including
  the branch that existed before (`OnDailyTick_DedicatedServerWithoutSession_DoesNotProcess`).
- **Source:** [rca-coop-mission-gating-2026-10-21.md](../rca-coop-mission-gating-2026-10-21.md) finding 9 (Codex S4).

### A doc that states behaviour is checked against the final code, not the plan (co-op mission gating, 2026-10-21)
A code agent and a docs agent worked in parallel from one fix plan. The code agent followed the code where the plan
was wrong (a failed bind falls back to the engine controller); the docs agent copied the plan's "answers owned".
- **Why missed:** both agents were checked against the plan, not against each other.
- **Prevent:** after parallel work, read each behaviour sentence in the docs against the final code and test names
  before the commit; a convergence pass does this.
- **Source:** [rca-coop-mission-gating-2026-10-21.md](../rca-coop-mission-gating-2026-10-21.md) finding 8.

### A gate widened to new shapes that is green at once has no failing test for them (headless server B0-B2, 2026-10-22)
Gate 1 was widened from the base chain to four load-failure shapes and passed the same day with the same 40 types,
because no TAOM type has shapes 2 to 4 outside the allowlist. A green run could not show the new detectors worked.
- **Why missed:** the widening was judged by the gate staying green, and a detector that always returns null is green too.
- **Prevent:** when a gate learns a new shape, add a fixture per shape and prove each fails (short-circuit the detector,
  see the fixture fail, restore). Take the client-only test as a parameter so a loaded assembly can stand in
  (`ServerLoadFixtureTests`).
- **Source:** [taom-headless-server.md](../../research/taom-headless-server.md), the B0-B2 headless review, 2026-10-22.

### A guard needs a test that fails when the guard is removed, not only tests of what it protects
The two `if (server)` guards in `TAOM.Dependencies` had tests that the helpers hold the client references and that
no other method names a client type. Deleting the `if` kept all of them green.
- **Why missed:** the tests covered what the guard protects, not the guard.
- **Prevent:** for each guard site, walk the IL fingerprint (`IlCallScanner.Fingerprint`): the server-check read, a
  conditional branch right after it, then the helper call. Remove the `if` once and see it fail
  (`StaticConstructor_UiHelperCall_IsGuardedByTheServerCheck`).
- **Source:** [taom-headless-server.md](../../research/taom-headless-server.md), the B0-B2 headless review, 2026-10-22.

### Boot evidence names the build it ran
The B2 boot ran before the fix pass, which then replaced the server rule with the engine's build constant, so the
boot evidence described a build that no longer existed.
- **Why missed:** a boot is evidence of one build, and the fix pass changed the build after it.
- **Prevent:** after a fix pass, re-stage and boot again, or write which build booted next to the evidence.
- **Source:** [taom-headless-server.md](../../research/taom-headless-server.md), the B0-B2 headless review, 2026-10-22.

### A new assembly needs every root scan and every typeof(X).Assembly gate, found by grep
Adding `TAOM.Client` left source scans that read only `Main/` and assembly gates that enumerated only `TAOM.dll` types,
so code moved to the client would have escaped them without a failure.
- **Why missed:** each gate named its own root list; nothing pointed at them when a root was added.
- **Prevent:** grep for the root string (`"Main"`) and for `typeof(...).Assembly` across `TAOM.Tests`, route the source
  scans through one shared list (`RepoPaths.CodeRoots` and `RepoPaths.CSharpFiles`), and widen each assembly gate with
  `.Concat` over the new assembly, as `ViewCreatorModuleGateTests` does.
- **Source:** B3 review, 2026-10-22, [ADR-013](../../adrs/013-server-safe-core-client-ui-submodule.md).

### A regex scan sees one spelling: list the ones it cannot see and test the variants (TAOM.Client B3, 2026-10-22)
The `ClientIsolationGateTests` tripwire, which bans patches, UI extensions, save definers and settings in `TAOM.Client`,
required `[` right before the short attribute name. Codex ran it on six spellings and five escaped, among them `[HarmonyLib.HarmonyPatch(`,
`[HarmonyPatchAttribute(`, `[HarmonyPatchCategory("X"), HarmonyPatch(` and a qualified `ViewModelMixin`. The tripwire's tests
used only the spelling the regex was written for.
- **Repeat of:** "Detection rulesets need a positive firing test per rule" (2026-06-22, YAML versus JSON form) and its
  #644 recurrence (2026-09-23, one regex spelling of `<xsl:attribute name="race">`); "A text scan cannot see a target-typed
  `new(`" (#957, 2026-10-20); and the `PartyBase.MainParty` scan that missed `?.` (#792, 2026-10-14, "Recurred" above).
- **Why missed:** the scan was written from the shapes the author could think of, and the added test rows extended the
  same shape (three setting-base names) instead of varying it.
- **Prevent:** write the spellings the scan cannot see in a comment next to the regex (a subclass under another name, a
  hand-applied `Harmony.Patch(...)`), and give every pattern a DataRow for the qualified, the suffixed (`...Attribute`) and
  the grouped (`[A, B]`) forms, plus a negative row for a near-miss name (`HarmonyPatchCategory` alone). Prefer the compiler
  or the IL where a text scan is not enough.
- **Source:** [rca-taom-client-b3-2026-10-22.md](../rca-taom-client-b3-2026-10-22.md) finding 2.

### An IL gate fails closed on an operand it does not decode; a guard test counts every call (B6c, 2026-10-23)
The ADR-013 IL walk (`IlCallScanner.ExtractReferencedMembers`) decodes method, field, type and token operands, so a
client type named only in a `calli` stand-alone signature passed the server gates while the JIT still resolves it. The
`ManualPatchApplicator` source test matched one guarded call and so accepted a second, unguarded one, and it walked
`ApplyAll` but not the lambdas the compiler moves into nested types.
- **Repeat of:** "A regex scan sees one spelling" (B3, 2026-10-22), here for IL operand kinds and for call counts.
- **Why missed:** each gate was proven red by one mutation, which is blind to the forms it does not exercise.
- **Prevent:** an IL walk reports a sentinel for any operand kind it skips (`IlClientReferences.UndecodedCalliSignature`);
  a guard test asserts the guarded call once in source and counts the member's call instructions in IL (a named
  argument escapes a regex); a method gate walks every method of the type and its nested types, because a lambda lands
  in a nested type and a non-capturing local function on the type itself. Write `_ = typeof(X);` off as a mutation: the compiler emits no IL for
  it; use `GC.KeepAlive(typeof(X))`.
- **Source:** [rca-b6c-headless-guards-2026-10-23.md](../rca-b6c-headless-guards-2026-10-23.md) findings 1 and 2.
### A fixture that several detectors hit proves none of them (B7 slice 1, 2026-10-23)
`ServerJitFixtures` had one fixture per reference shape, and the builder's mutations (empty the detector, drop the
exemption) all went RED. The Tooling lens removed each walker branch alone: three branches (generic method arguments,
constructor signature, locals) could go and every test stayed green, because `u == null` also calls `Uri.op_Equality` and
`Enumerable.Empty<Uri>()` also returns `IEnumerable<Uri>`.
- **Repeat of:** "A gate is only as strong as the mutation that would make it fail" (B4a, B5, 2026-10-22).
- **Why missed:** the mutations removed whole detectors or the whole walker, never one branch, and each fixture was written
  for its shape without checking what else in its IL names the same type.
- **Prevent:** for a multi-branch detector, give every branch a fixture only that branch can see, then short-circuit each
  branch once and watch the fixture test fail. Read the fixture's compiled IL when a shape could leak through an operator,
  a return type or a closure.
- **Source:** [rca-b7-slice1-map-visuals-2026-10-23.md](../rca-b7-slice1-map-visuals-2026-10-23.md) finding 2.
### A fake that returns a state the adapter can never produce hides a dead setting (Quick Actions, #925, 2026-10-23)
Two MCM options, "Sell Damaged Equipped" and "Sell Low Value Equipped", never acted in game. The sells read
`GetRightPaneItems`, which wraps `SPInventoryVM.RightItemListVM`, and every row there is on the `PlayerInventory`
side (v1.5.5 `:4519-4522`, `:3885`), so `IInventoryItemAdapter.IsEquipped` was always false. Four unit tests passed
because they faked `isEquipped: true` on such a row. The options and `IsEquipped` were removed.
- **Repeat of:** "keep every faked engine value inside the range the engine can hold" (Hard Questions, 2026-10-19,
  above). The range here is a set of states, not a number.
- **Why missed:** the fake was written from the setting's hint text ("items currently equipped on heroes"), not from
  where the adapter's rows come from.
- **Prevent:** before a test fakes an adapter property, find the engine source of the rows or values the adapter
  wraps and confirm that the faked state occurs there. When it cannot occur, the feature branch it reaches is dead:
  report it, do not test it.
- **Source:** issue #925; first found in `docs/reviews/rca-quickactions-unequip-2026-10-19.md` (follow-ups).

### Before guarding against a repeat, read the code that would repeat (#835, 2026-10-23)
Enlistment's promotion notice was built with a gate so that a battle and a daily check on the same day would
not announce one promotion twice. Each promotion is exactly one rank up (the ladder validator forces it),
so the two calls always report different ranks and the gate could never fire; it still cost a class, an
event subscription and a service dependency on the presentation layer.
- **Why missed:** the plan's risk note was carried into the build without reading the method that changes
  the rank and its callers.
- **Prevent:** a dedupe, latch or "only once" guard ships only with a test that reproduces the repeat it
  prevents through the real producer (or a cited code path that can produce it). If no such path exists,
  delete the guard and say why in the doc.
- **Source:** `docs/reviews/rca-enlistment-promotion-notice-2026-10-23.md` F1.
### A cap is checked where each counted item is added, not where its group starts (Lines of Descent, 2026-10-23)
The 300-card cap was checked before each couple row, and the row then added its spouses; the 5,000-visited cap
was checked at the outer loop, and the inner loop added a whole neighbour list. Both caps could be passed.
- **Why missed:** each cap was written when its group held one item; the group grew later in the design.
- **Prevent:** put a bound check at the line that increments the counted thing, and test it with a group larger
  than the remaining budget (150 married children, a fan-out past the visited cap).
- **Source:** [rca-lines-of-descent-2026-10-23.md](../rca-lines-of-descent-2026-10-23.md) findings 1 and 3.
### A build brief names the no-game unit step when a new test reads engine attributes (Loremaster's Line, 2026-10-23)
A new wiring test called `GetCustomAttributes` on `[DataSourceProperty]` members. The desktop suite loads the
real DLLs and passed; in the reference assemblies of the no-game step that constructor is `throw null`, so the
step would have failed. `.claude/rules/tests.md` already names this case, and the 2026-10-08 entry above says an
engine-executing test joins its gate in the same commit.
- **Why missed:** a repeat. The builder ran only the game-loaded suite, and the brief did not name the no-game
  step from `.ai/verification.md`.
- **Prevent:** a brief for any test that reflects over engine types names the RefAsm build and unit filter as a
  required run; read attribute metadata (`CustomAttributes`, by type name) instead of constructing attributes.
- **Source:** `docs/reviews/rca-loremasters-line-2026-10-23.md` finding 2.
### A fake for an engine quantity must take every shape the engine gives it (Provender-master, 2026-10-23)
A flat-price purchase fake, days of food without a herd, a race list mocked to match the data under test and a castle that
is also a town each let a wrong rule pass. Fake rising prices, include the herd in the food the engine reports, read live
ids from the install (`LiveInstall`), and never assert a state the engine cannot produce (or label it defensive).
- **Why missed:** each fake was written from the rule's intent, not from the engine's behaviour.
- **Prevent:** when a fake stands in for an engine figure, write one test that feeds it the engine's awkward shape.
- **Source:** `docs/reviews/rca-provender-2026-10-23.md` pattern B.

### A gate over engine resources models what the engine loads, not what is on disk (#989, 2026-10-24)
The first brush gate collected every brush file of every installed module, about 200 names more than the engine loads
for TAOM: modules TAOM does not depend on, files in subfolders, and vanilla files a same-named TAOM file replaces. A
brush that draws unstyled in game could have passed.
- **Why missed:** the test was written from the file system; the sibling `PrefabExtensionBindingTests` already states
  the loader's rules (dependency modules in order, last same-named file wins, read the repo copy).
- **Prevent:** before writing a gate over engine resources, read the loader (`UIResourceManager`, `ResourceDepot`,
  `BrushFactory` here) and the nearest sibling gate, model the same set, and pin one name the model must exclude.
- **Source:** [rca-messengers-brushes-2026-10-24.md](../rca-messengers-brushes-2026-10-24.md) finding 2.

### An oracle over two near-identical inputs proves little; add a hard control (#997, 2026-10-24)
`native_build_match.py` scored zero wrong on v1.5.3 to v1.5.4 and v1.5.4 to v1.5.5, whose binaries differ by a handful of
functions. Run on the v1.5.5 client against the wEditor build (a separate compile), it made 15 wrong matches, 14 by unique
hash: a class gained a member, the field offsets shifted, and a neighbour's code became identical to the old function's.
- **Why missed:** both oracle pairs were easy; nothing measured the tool where its matching key collides.
- **Prevent:** test a matcher, classifier or gate on one input built to stress its key (here another compile of the same
  engine), and keep that control in the integration test.
- **Source:** [adopt-rea-2026-10-24.md](../adopt-rea-2026-10-24.md) "The review's HIGH finding".

### A new snapshot field needs a test that fails when the adapter stops filling it (#889, 2026-10-26)
Keep Wardens added `PatrolAlive` to the castle patrol snapshot, and the security bonus keys on it. Every service test built
the snapshot by hand, so deleting the adapter line `PatrolAlive: settlement.PatrolParty != null` would have set every
castle's bonus to 0 with all tests green.
- **Why missed:** the tests exercised the decision, and nothing exercised the adapter line that feeds it.
- **Prevent:** for every field added to an adapter snapshot, add an adapter pin (source or behavioural) and one service test
  where that field alone turns the result off.
- **Source:** `docs/reviews/rca-keep-wardens-security-2026-10-26.md` finding 1.
### A service returns a reason; the hook renders the text, or the service's tests need the game (#860, 2026-10-26)
Three camp services built `TextObject`s, so 13 of their tests ran engine code with no `RequiresGame` tag. The
Far Watch code the feature copied returns `ScoutEndReason` and lets its presenter render it.
- **Why missed:** the builder composed the text where the decision was made; the copied precedent's layering was
  not named in the brief.
- **Prevent:** a service under unit test returns an enum, a number or a struct; only a hook or presenter builds a
  `TextObject`. Grep a new service for `TextObject` before review.
- **Source:** [rca-camp-work-2026-10-26.md](../rca-camp-work-2026-10-26.md) finding 5.

### When the fix lives in a thin adapter, pin the adapter: service tests over a fake roster cannot fail (#1011, 2026-10-26)
The dead-hero race fix changed only `HeroRosterAdapter` (which heroes it reads); the service diff was a rename. The seven
new service tests fed a fake roster to an unchanged service, so they passed on the unfixed code, and the only RED was a
compile error from the rename.
- **Why missed:** TAOM does not unit-test thin adapters, and a green service test looked like coverage of the fix.
- **Prevent:** before calling a fix tested, revert the fix's own lines and run the new tests; if they stay green, add a
  test on the layer that changed (for an adapter, a source pin on the engine member it must read).
- **Source:** [rca-b09-followups-2026-10-26.md](../rca-b09-followups-2026-10-26.md) finding 2.

### A singleton mapped to a second interface is pinned with AreSame (#870, 2026-10-27)
Fire and Tribute's party AI rule reads `IRaidHostOwnSideQuery`, mapped onto the `IFireAndTributeService` singleton with
`RegisterMapping`. Deleting the mapping, or registering the query as its own singleton, passed every test; the second form
gives the model an instance whose snapshot nothing writes, and the bug it fixed returns with no message.
- **Why missed:** the service tests drove the service directly, and the consumer's wiring test registered a substitute
  for the query, so nothing resolved it from the real module.
- **Prevent:** when a module maps one singleton to a second interface, its wiring test resolves both from the real
  registration and asserts `AreSame` (`FireAndTributeWiringTests`, `PlayerSwitcherWiringTests`).
- **Source:** [rca-fire-and-tribute-own-side-2026-10-27.md](../rca-fire-and-tribute-own-side-2026-10-27.md) finding 1.

### A parity test compares a predicate with each consumer's real decision, never with its own body (#1037, 2026-10-27)
`HiddenHostsService.MasksParley` delegated to `IsNameHidden`, and its only parity test asserted that the two agree
for every ratio. They always do, because one calls the other. The tooltip title, the real consumer next to the
parley hint, masks only a party drawn on the map, so a tracked enemy lord out of sight kept its name in the tooltip
while the veto removed its parley hint. A second test shape failed the same way in #1040: five tests asserted that
the turbo latch reads false after a close event without first asserting that it had opened, so all five passed
against a getter that always returns false.
- **Why missed:** the test read the method under test instead of the decision or state the player sees, and the
  predicate's doc comment claimed a parity it did not have.
- **Prevent:** pin a shared predicate against each consumer's own verdict (here `Evaluate(s).HidesName` from a fresh
  service and `EvaluateTooltipParty`), for visible and invisible snapshots. A test of a close or reset asserts the
  open state first, and is shown red once against a constant stub.
- **Source:** [rca-engine-bump-v1-5-6-2026-10-27.md](../rca-engine-bump-v1-5-6-2026-10-27.md) findings 1 and 8;
  Codex pre-review F1; #1037, #1040.

### A skip on the no-game path is not proof that a test runs without the game (#1038, 2026-10-28)
Twenty-two tests constructed engine types (`TextObject`, `Equipment`, `BasicCultureObject`) or built a patch index
that constructs engine attributes, and carried no `RequiresGame` tag. They passed the RefAsm unit step only because
a RefAsm build stamped an empty `TaomGameFolder`, so `GameAssemblies.EnsureLoaded()` returned false and their guard
called `Assert.Inconclusive`. The same empty stamp made the documented no-game binding gate fail 509 of 593. D46
measured 10 of these failures on 2026-09-24 and reverted rather than tag them.
- **Why missed:** a skip reads as coverage that is only absent, and no gate has run the RefAsm path since the hosted
  CI went (`c8d69a0dc`). The guard hid the missing tag.
- **Prevent:** a RefAsm build stamps its stub `refasm-game` folder, so the guard no longer hides a missing tag, and
  `tests.md` says so. Plan 044 hands off the last 7 failures and proposes a `/verify` row for the RefAsm unit step.
- **Source:** [rca-nogame-gate-2026-10-28.md](../rca-nogame-gate-2026-10-28.md); #1038 item 14.

### Quote a no-game count only from a run that cannot load the install (#1038, 2026-10-28)
The RefAsm unit step was first recorded as 29 failures (12 at the v2.0.35 tag). Both runs kept `BANNERLORD_GAME_DIR`
set to the install, which outranked the stamp, so the tests loaded the real module assemblies beside BUTR's stub
TaleWorlds DLLs. A clean run gave 9, and the record also named the wrong class for one of them
(`ManyHammersWiringTests` for `Patch109WiringTests`, which share a method name).
- **Why missed:** the scripts ran in a shell where the variable is set machine-wide; `.ai/verification.md` said to
  unset it, nothing in the output shows which folder loaded, and the failure list printed method names only.
- **Prevent:** a RefAsm test DLL now loads only its stub folder, whatever the variables say
  (`GameAssembliesResolutionTests`), so the run cannot mix. List failures with their class (the trx, or the stack
  frame), never a method name alone.
- **Source:** [rca-nogame-gate-2026-10-28.md](../rca-nogame-gate-2026-10-28.md) finding 4; #1038 item 14.

### Key a content gate on what the player sees, not on the flag a change flips (2026-10-28)
Parking six realms meant removing four of them from `PlayableFaction_HasMinimumContentSections`, because that test
also asserts `playable: true`. Their cards still show on the faction map, so their content lost its only check, and
the restore step did not put it back.
- **Why missed:** one test held two checks, the state and the content, so a change to the state carried the content
  check away with it.
- **Prevent:** keep the content assertions in a helper that every state's test calls (`AssertMinimumContentSections`
  in `FactionMapDataTests`). When a change moves an entity between states, ask which checks still apply to it.
- **Source:** [rca-parked-realms-2026-10-28.md](../rca-parked-realms-2026-10-28.md) finding 1.

### A single value from one session is not a finding: re-measure with your own points before you report it to a third party (yotthani perf.md, 2026-10-18)
Yotthani's `perf.md` closes an audit of TAOM's auto-resolve logging with a lesson: the "up to 15 ms per battle end" from a 3 October session was "not reproduced" on re-measurement (old measuring points, single calls, wall time per call includes every pause that falls inside, such as GC and file system), and the branch prepared to report it stayed empty ("Kein Änderungsvorschlag, keine Meldung zu diesem Punkt"). The source words it: "ein Einzelwert aus einer Sitzung ist kein Befund; vor einer Meldung an Dritte mit eigenen Messpunkten nachmessen" (a single value from one session is not a finding; before a report to third parties, re-measure with your own measuring points). The same file's `war-score-cache` case taught the same thing.
- **Why missed:** a number from one session reads as a result once it is written down, and wall time around a call silently includes pauses that belong to nobody's code.
- **Prevent:** before TAOM states a cost (in a doc, an issue, or a message to another mod's author), measure it again with a probe placed on the exact call, in a second session, and say which run the figure comes from. A restated upstream figure stays tagged with its single-session scope (see "Restate an upstream fact with its hedge").
- **Source:** MithrilForge `docs/engine/perf.md`@d09f44a4 (a pinned `yotthani/MithrilForge` head), the last bullet before the heading "Grafikoptionen auf der Karte", line 1452.

### Check that a test lever took effect before counting the run (yotthani deploy test, 2026-10-17)
Yotthani's `deploy=` test switch teleported a defender's infantry onto a choke point. It fired at 0.5 s, while the mission was still in `MissionMode.Deployment`, where `Mission.IsFormationUnitPositionAvailableMT` refuses unit positions outside the deployment area and the formation order moves nobody. Thirty battles (15 and 16 October) ran with the switch on and were declared "do not count: the soldiers were mostly not moved"; a conclusion drawn from them was retracted. The evaluation had taken the target as the defender's start, so it could not see that nothing moved. The fix: wait until the mission has left deployment, and log a `deployed` event one second later with the body's distance to the target.
- **Why missed:** the harness measured the outcome (who won) and never the intermediate state the lever was meant to create (where the soldiers stood).
- **Prevent:** every experimental lever logs its own effect (here the distance of the formation to the target a second later) and a run counts only if the lever is seen to have taken effect. A switch that can fail silently gets that check before the first batch, not after thirty runs.
- **Source:** MithrilForge `docs/engine/battle-behaviour-measured.md`@d09f44a4 section 6, summarised in [formations-and-team-ai.md](../../reference/engine/formations-and-team-ai.md) ("Retraction").

### Reach for a seam or staged engine objects before an IL pin, and state an IL pin's residual (PR #1064 port, 2026-10-30)
The 1.5.x port of PR #1064 first pinned its three fixes with IL tests: call order for the desertion guards, and token positions in the fingerprint for the supply path query and the route arrows. Codex and the convergence pass planted realistic mutants that still passed: both face checks reading the same local (a copy-paste slip), the exclusions overwritten, and both desertion guards flipped from `!= null` to `== null`. Two pins also failed on rewrites that kept behaviour.
- **Why missed:** both methods need a live campaign or a native scene, so an IL test looked like the only option. The fingerprint drops local loads and branch targets, so it pins which calls happen and in what order, not which value reaches them or which way a branch goes, and the tests did not say so.
- **Prevent:** before an IL pin, try two things. First, move the native call into a small method that takes the engine interface (`IMapScene`) and plain values, and drive it with NSubstitute (`SupplyNativeQueryTests.AddLandPath_*`). Second, stage the engine objects with `FormatterServices.GetUninitializedObject` and set the few fields the code reads (`VillageRaidReaderTests`, `AlignmentDesertionBehaviorTests.DailyTick_PartyInAMapEvent_StopsBeforeTheOwnerCheck`), and observe the first fake the code calls after the guard. Keep an IL pin only for a sealed native type, pin order rather than exact positions, and write its residual in the test comment. Prove every guard test with a copy-paste mutant and a flipped-polarity mutant, not only a deleted guard.
- **Source:** `docs/reviews/rca-pr1064-port-2026-10-30.md` findings 2 and 6.

### A run report's verdict must be earned: PASS needs an evaluated input, FAIL needs proof the code misbehaved (Staged Siege run report, 2026-10-31)
The Staged Siege run report grades its own battle with `CHECK <id> PASS|FAIL|NOT SEEN` lines, so that an in-game test is
judged from the log alone. Its review found five verdicts that the report would have printed without the evidence for
them. `hud` passed when no stage was reached, because "every reached stage was shown" is true of an empty set.
`victory_cue` failed "never ran" when vanilla's `BattleEndLogic` ended the battle first, and `refill` failed a stage that
the reserve budget held on purpose. `faults` passed beside a logged boundary fault, because it read only the service's
own faults. And the HUD marker letters were collected but fed no line and no check.
- **Why missed:** the spec wrote each rule for the run its author pictured, a full staged capture, and did not ask what
  the rule prints for an empty input, on a path where vanilla acts first, or for a hold the design makes.
- **Prevent:** for each check, list its inputs and write the verdict for each degenerate case before the main rule.
  Nothing evaluated is NOT SEEN. FAIL only when the evidence shows the code under test misbehaved, never when the observer
  missed the event or the design chose the outcome (name the designed case in the evidence instead). The check covers
  every source of what its id names. Every collected fact feeds a printed line or a check, or is deleted. Test each
  degenerate case.
- **Source:** [rca-staged-siege-run-report-2026-10-31.md](../rca-staged-siege-run-report-2026-10-31.md) rows 1 and 4 to 7.

### Judge a self-check rule only on evidence its real producers made (Fords of War logging, 2026-10-31)
The Fords of War run report shipped 16 verdict rules whose tests built evidence records by hand. Reviews then
found 13 false verdicts in one wave: a hero lane read at a base point every lane shares, wall-clock time judged
on mission time, a strict native inside test against a clamp that parks on the edge, failed starts with no FAIL
anywhere, a lane comparison that compared the request with itself.
- **Why missed:** all rules were built and tested before any producer existed, on hand-built records written
  after the code, so each record had the shape the rule expected. This is the fourth recurrence of the
  hand-built-input category (#960, #925, #1037 were fakes of adapters; here it was the feature's own record).
- **Prevent:** a self-check part needs one scenario where working producers, driven in the engine's call order
  through the real generator, clamp and clocks, PASS it, and one injected fault that FAILs it; a branch no
  scenario reaches is deleted; a hand-built evidence record proves only the rule's arithmetic. Build such a
  feature in vertical slices (rule, producer seam and scenario together), not all rules first.
- **Source:** `docs/reviews/rca-fords-of-war-2026-10-31.md`, addendum, root-cause pattern.

### A self-check fails on a swallowed exception, and its ladder follows the causal target (Fords of War, 2026-10-31)
An unattended Fords match threw `IndexOutOfRangeException` inside the engine; TAOM's CrashReport swallowed it, the
self-check still read `fail=0` and the launcher printed PASS. In the same runs, check 9 counted "contact" near any
standing tower and gunner hits from either side, so it could not say which link of the melee-on-tower chain broke,
and the lane rule's front was the single furthest unit, which the clustered test positions never exposed.
- **Why missed:** each number was the easiest one to compute (any exception left to another subsystem, any unit
  near any tower, the maximum of a group), and each was tested on hand-built, well-behaved positions.
- **Prevent:** a self-check run FAILs when an exception is swallowed while it is live, and an unattended launcher
  fails on the same evidence; a diagnostic ladder counts each step against the stream's own target (ordered,
  flagged, at the target, struck, applied); a group statistic gets a test with one lone outlier.
- **Source:** `docs/reviews/rca-fords-of-war-2026-10-31.md`, night addendum, rows R1, R4, R5 and U2.

### An invariant enforced by two components needs one owner of the pending state (Fords of War, 2026-11-01)
The Fords wave scheduler and the director's spawn backlog each enforced the 90-unit lane cap on the live units they
could see. Requests that sat in the backlog counted for neither, so with a hero spawn taking budget a lane reached
91 of 90. In the same review, a layout fitter checked walkability per tower and never the chain order, and check 06
read a session-wide gold record for a per-run verdict. Each was reproduced by a failing test before the fix.
- **Why missed:** each component was correct on its own view, and the tests fed each one hand-built, well-ordered
  input (one component at a time, shipped tower fractions, one run per session).
- **Prevent:** give a cap or quota one owner of the pending state, and test the two components together with a
  backlog full of outstanding requests; test an ordering invariant with inputs that sit close together; stamp a
  record with its run before a per-run check reads it.
- **Source:** `docs/reviews/REVIEW-LOG.md` entry "Fords of War night batch and whole feature" (B-F1, A-F2, B-F3);
  tests `FordsMatchLaneReserveTests`, `FordsLayoutFitterTests` and `FordsRunReportTests`.

### A fix that labels one branch of a classifier needs a precedence test through every branch (Fords of War, 2026-11-01)
The C6 fix labelled own-side blows first on the zero-damage branch of the Fords tower classifier. Positive blows on a locked or fallen tower still got Locked or Destroyed, so check 9's lock part could pass on own-side blows alone (in one run, 34 of its 38 Locked blows came from the tower's own side, mostly its archers). The precedence test used attackers with no side for the locked and destroyed rows, so it never reached the own-side case.
- **Why missed:** the test covered the case that triggered the fix and fed the other branches inputs that could not collide with the new label.
- **Prevent:** when a fix adds a label for one branch of a classifier, test the precedence with inputs that reach every branch (here an own-side attacker on a locked and on a fallen tower), not only the case that triggered the fix.
- **Source:** `docs/reviews/rca-fords-of-war-2026-10-31.md`, re-review addendum, row C9.
### A state with entry and stay bands needs entry inside stay on every path into it (Fords of War, 2026-11-01)
The Fords lane siege entered when the lead was within 45 m or past the tower, and stayed while the lead was within 60 m.
A lead past the tower and more than 60 m away entered, failed the stay test on the next tick and re-entered, so the
order alternated every frame; after a first fix, the past-the-tower path still entered at the 60 m stay line itself.
- **Why missed:** every test entered the state at one point (10 m from the tower), so only one of the paths into the
  state was tested, and the hysteresis test moved the counts, never the distance.
- **Prevent:** for each condition that can start the state, test entry and the next tick at the stay boundary, on
  either side of it, and assert the decision does not change; write the entry test as a strict subset of the stay test.
- **Source:** `docs/reviews/rca-fords-of-war-2026-10-31.md`, balance addendum, rows S1 and S3.

### A spike's log line must report what the engine did, and its PASS must need that line

The Long Defeat spike printed `[S4] repaired` for whatever `RepairGate` touched, including a healthy second gate, and `[S7] after` from the object it had just assigned. Its wrapper wrote `reason=final` for a run that hit the time limit, and then exited 0 as PASS with zero waves cleared.

- **Why missed:** the code that makes a change and the code that reports it were written together, so the report restated the request. The wrapper dropped the Fords report checks because a spike has no JSON, and nothing took their place. The same rule had been written the week before for the Staged Siege report.
- **Prevent:** read the reported value back from the engine's own state after the change, and put the failure in the label (`NOT repaired`), so a substring check cannot pass it. When a gate drops a check, name what replaces it. Tie each string a tool looks for to the source that writes it.
- **Source:** [rca-long-defeat-spike-2026-11-03.md](../rca-long-defeat-spike-2026-11-03.md), rows 3, 5, 10 and 18.

### Pin the wiring that must exist, not the name that must not

The first S1 tests pinned the absence of removed names (`Pump`, `NoGround`, a deployment latch), and they would still pass with the same behaviour back under a new name. At the same time, deleting `_session?.OnMissionTick();` from the view left every test green, although that line is the only path that stands the hero fast. Inverting the order flag prefix's gate, which would replace vanilla's order ray for every player, also passed.
- **Why missed:** each pin was written while fixing a finding, so it recorded what the fix removed. Nobody asked which single deletion would break the feature silently.
- **Prevent:** for each entry point, delete each forwarding line in your head and name the test that fails. A view with no unit seam gets a source pin on the presence of its forwards, and a patch gets a behaviour test of its off state.
- **Source:** [rca-seat-of-seeing-s1-2026-11-04.md](../rca-seat-of-seeing-s1-2026-11-04.md), row 36.

### A log verdict needs a number for the broken build and for the working one

`march-spread` checked that companies arrived within an allowance of each other. Two companies on nearly equal walks arrive together with the pace code removed, so the check passed on a dead feature, and a short walk that cannot slow below the pace floor failed it on a working one. `finished` had the same shape: one arrival line met a `min` that was meant to need two steps, because the latch key held no step id. The fixes write a `no-test` Skip when the walks cannot prove anything, and put the step in the key.
- **Why missed:** the tests pinned each rule's arithmetic. Nobody fed the rule what a build without the feature would log. The Tooling lens found five of these by doing that by hand. "A spike's log line must report what the engine did, and its PASS must need that line" names the line; this names the rule's inputs.
- **Prevent:** for each check in a manifest, compute what the build with the feature removed would read, and what the working build reads at the edge of its range. If the two overlap, the rule writes a Skip in the overlap. `IOutcomeLog` writes one line per `(id, result, key)`, so read the key before you write a `min`.
- **Source:** [rca-marshals-word-m1-m2-2026-11-04.md](../rca-marshals-word-m1-m2-2026-11-04.md), rows 8 to 12.

### A fake that takes an argument records it

`FakeMarshalOrders.ReadMarch` returned canned legs and ignored the targets it was given. Deleting the line that hands the targets to the adapter left every test green, while the real adapter would have read an empty list and ended every march at once.
- **Why missed:** the fake was enough for the pure rule's tests, so nobody asked what it hid. The wire was found only by breaking it and running the suite.
- **Prevent:** a fake records each argument it receives, and at least one test asserts on the record. Before a review, delete each hand-off line in your head and name the test that fails.
- **Source:** [rca-marshals-word-m1-m2-2026-11-04.md](../rca-marshals-word-m1-m2-2026-11-04.md), rows 26 to 29.

### A verdict's control and its measure need one definition

`march-spread` stamped an arrival at the 3 m slack and stored exact times to the order point as its control, so a group with no pace could read PASS and a correct pace could read FAIL. Later the spread read the survivors of a march while the control read the companies of its first pass. Each number was right in its own terms.
- **Why missed:** the sweeps gave the shorter walk to the near company, at equal, double or half speed, and no reader compared the units of the two numbers.
- **Prevent:** derive a verdict's measure and its control from one function over one membership. Where they must differ, say so in the row's comment, and feed a dead build through both.
- **Source:** [rca-marshals-word-m1-m2-2026-11-04.md](../rca-marshals-word-m1-m2-2026-11-04.md), rows 33, 34 and 44.

### Measure the input before you sweep a rule over guesses

Three fix rounds set and reset `march-spread`'s margin and floor on a Python restatement of the march, over speed factors from 0.5 to 1.5. Each round found another corner of that grid, and no round had a real reading of what soldiers do against the cached speed. Nothing had run in the game in that time, and one real march prints the numbers the sweeps assumed.
- **Why missed:** a sweep is cheap and reads as evidence. A game run needs a free machine and a landed harness step, so it stayed later in the plan.
- **Prevent:** before a second round on a verdict's constant, get one real reading, or mark the row provisional in its comment and move on. A finding about a value that no run has measured is capped at MEDIUM and proved by the run.
- **Source:** [rca-marshals-word-m1-m2-2026-11-04.md](../rca-marshals-word-m1-m2-2026-11-04.md), rows 37, 43, 44, 49 and 50.
### Read what a counter counts before you cite it as a clean log (Seat field trial, 2026-11-04)

The first trial's write-up cited `[Session] errors=0` as evidence of a clean run. That counter holds `OutcomeLog`'s own faults (`Main/Core/Logging/OutcomeLog.cs:49,66,73,103`), and the same log has a real `[ERROR]` line at line 157.
- **Why missed:** the name reads as "errors in this session", and the line was quoted from a summary with no look at its writer.
- **Prevent:** quote the counter's writer once before you rely on it. For a clean run, cite `checks_pass`, `checks_fail` and `swallowed`, and grep the log for `[ERROR]` separately.
- **Source:** [rca-seat-of-seeing-trial-2026-11-04.md](../rca-seat-of-seeing-trial-2026-11-04.md), row 21.

### A fix's test helper must not default to the state the fix is about (Seat field trial, 2026-11-04)

The first fix for a stale deploy passed in three states, and its own test helper's default was one of them: a `.dirty` stamp with no changed file. Every test that used the helper then pinned the false PASS.
- **Why missed:** the fix and its fixture came from one assumption, and only a later wave ran the real function on each state.
- **Prevent:** write the truth table of the new check first, one test per row. Choose the helper's default from the state a clean run has, and make the real run's shape its own test.
- **Source:** [rca-seat-of-seeing-trial-2026-11-04.md](../rca-seat-of-seeing-trial-2026-11-04.md), row 23.

### Take a fixture from the first real output, the day one exists (Seat field trial, 2026-11-04)

The trial's judge was tested only on step lines built by hand, and the C# script and the judge shared nothing. A drift between them would have shown only as a failed night's run. Real lines existed after the first run, and no fixture came from them.
- **Why missed:** the tests predate the first run, and that run's follow-up looked at the game and not at the tests.
- **Prevent:** when a producer first runs for real, paste its lines as a fixture beside the hand-built ones, and assert both the pass and one changed line's failure.
- **Source:** [rca-seat-of-seeing-trial-2026-11-04.md](../rca-seat-of-seeing-trial-2026-11-04.md), row 31.

### A scan gate reads where the banned write would live (Seat field trial, 2026-11-04)

The gate against agent writes in the trial scanned the script, and the script reaches the engine only through its host, so an agent write in the host passed. A split behind an interface moves the place that a banned call can live, and the gate stays where it was.
- **Why missed:** the gate's scope was set before the host existed, and nothing asks for a gate's scope again.
- **Prevent:** when a seam splits a class, re-read each source-text gate on it. Prove the gate by adding the banned line to each file it should cover.
- **Source:** [rca-seat-of-seeing-trial-2026-11-04.md](../rca-seat-of-seeing-trial-2026-11-04.md), row 33.

### A kill a harness makes follows the engine's own kill

The Seat of Seeing's field trial killed soldiers through `Agent.Die` with `new Blow(-1)`. `CustomBattleMoraleModel.CalculateMaxMoraleChangeDueToAgentIncapacitated` reads the attacker's formation with no null test, so each kill threw through `Mission.OnAgentRemoved`, the crash report's finalizer caught it, the game went on, and a company of 20 never emptied. The step failed for a reason that had nothing to do with the feature, and only a game run showed it.
- **Why missed:** the trial's fake world cannot reach a vanilla model, and the review read `Agent.Die` and `Blow` as signatures, not their listeners.
- **Prevent:** a harness that kills, spawns or removes an agent copies the shape of the engine's own cheat or order, attacker included (`Mission.KillAgentCheat`, `AgentDamageCheats.cs:91-104`), and follows the call into its listeners before the first run. A crash block in a run's log is the first thing to read when a step fails on a count.
- **Source:** [rca-seat-of-seeing-s2-s3-2026-11-04.md](../rca-seat-of-seeing-s2-s3-2026-11-04.md), row 1.

### A judge scans for its feature's own failure lines, not for one tag

The Seat of Seeing's judge failed on `[ERROR] [SeatOfSeeing]` lines, as its contract said. A failed apply of its Harmony category writes `[ERROR] [PatchApply]`, a failed hot key registration wrote a warning, and the thread guard writes `[TAOM]`, so a run passed with the feature's patches dead or with every key dead, because each step presses by method. The fixture for the hot key failure said `[ERROR]` where the code said warning, and a second gate read the same line as a FAIL.
- **Why missed:** the judge met its contract. Nothing ran a real failure line through it, and a fixture pinned the level only against itself.
- **Prevent:** when you write a judge, list every line the feature's failure can write, by grepping its module start, its patch category name and its guard sites, and feed each through the judge as a test. Pin a fixture's level against the emitter's source.
- **Source:** [rca-seat-of-seeing-s2-s3-2026-11-04.md](../rca-seat-of-seeing-s2-s3-2026-11-04.md), rows 7, 8 and 15.

### A press stored for a later tick is tested at the press and at the tick

The Seat of Seeing's keep key stores its press for the mission tick, because a pick reads the agents there. The photo mode gate stood only at the tick, and its test held photo mode on through the tick. A press in photo mode followed by the end of photo mode then picked a target on return. Codex ran that order on the production session and read `pickCalls=1`.
- **Why missed:** the rule was written for the moment of the press and placed at the moment of the work, and the test kept the fact true across both.
- **Prevent:** when a press or a request waits for a later callback, each fact that can refuse it is read at the press and again at the callback. Write one test where the fact is true only at the press and one where it is true only at the callback.
- **Source:** [rca-seat-of-seeing-s2-s3-2026-11-04.md](../rca-seat-of-seeing-s2-s3-2026-11-04.md), row 45.

### A deleted test's parity proof names what now pins its behaviour

A simplification moved the Seat's keep rule into a pure function and deleted the two tests that reached it through the session. The rule's rows passed and the kept tests passed, and nothing pinned the panel fact at the call: passing `true` there failed no unit test. A later reader found it only by writing a table of each deleted test beside what still catches its break.
- **Why missed:** "the old tests stay green" proves nothing about a behaviour whose test was among those deleted.
- **Prevent:** a simplification that deletes a test writes down, per deleted test, the test that now fails on the same break, and breaks the code once to see it. A deletion with no such test is a loss to name, not parity.
- **Source:** [rca-seat-of-seeing-s2-s3-2026-11-04.md](../rca-seat-of-seeing-s2-s3-2026-11-04.md), row 46.
### A fake that returns 0 hides its seam, and a passing run says nothing past its last wave (Long Defeat, 2026-11-04)

Phase 1's keep rule had full domain tests, yet swapping the attacker and defender counts in the director stayed green, because the fake returned 0 for both. A felled soldier raised no removal in the fake, although the engine raises one, so the no-gold rule ran only by assumption. The first judge passed on hand-written log lines. And run `20261104-033424` passed at 2 waves while the keep was out of reach and the wave table was too steep for wave 4, because the verdict never asked.

- **Why missed:** each slice was tested alone, and the domain tests were good enough to look complete. The fake was written by the builder of the code it stands in for.
- **Prevent:** a fake's field that the production code reads must be settable, with one test that moves it. When a fake stands in for an engine event, it raises what the engine raises. Fixtures for a judge come from a real run's log, verbatim. After a passing run, read the numbers the plan said would answer a risk, and run once past the target.
- **Source:** [rca-long-defeat-phase1-2026-11-04.md](../rca-long-defeat-phase1-2026-11-04.md), rows 5, 8, 9, 15 and 16.

### A field trial step makes its own ground (Seat of Seeing and Marshal's Word, 2026-11-04)

Six steps failed or passed for the wrong reason on where they stood. `hero_falls` read a reaction that comes a tick later. `take_soldier` needed the camera to look at soldiers. `back_to_stand` measured a hero whose company still held a Charge. `queue_two_moves` armed against a panel its own direct order had shut. `volley_holds` read at most 6 of 40 holding in one run, with no cause shown, and 35 of 40 at a gap of 80.3 m in a later run. Eight Marshal steps run in one battle ran out of battle.

- **Why missed:** the test world gave each step its ground for free: same-tick reactions, an open panel, no walk left over. The first game run looked like a verdict on the feature.
- **Prevent:** a step sets up what it measures (keeps a company, stops the walk, moves into range), waits for the reaction within a named limit, and reads a control where a share is the claim. The stand-in does what the engine does, and each change to it first makes the old step fail. A failing step is first explained from its log, before anyone doubts or trusts the feature. Each subset runs in its own battle.
- **Source:** [rca-seat-of-seeing-s4-s5-2026-11-04.md](../rca-seat-of-seeing-s4-s5-2026-11-04.md) row 12, [rca-marshals-word-m3-m4-2026-11-04.md](../rca-marshals-word-m3-m4-2026-11-04.md) row 12.

### A judge's failure lines are read from the code, and a fix travels to the sibling feature (Marshal's Word, 2026-11-04)

The Seat's review found that a failed patch and a failed key registration passed its judge. Marshal's Word, built next, had both defects, and its guard test passed on a class name that no class has.

- **Why missed:** the fix lived in the Seat's tests. The Marshal contract was written before it, and its regex copied the old shape.
- **Prevent:** feed the judge the feature's real failure lines, taken from source by a sweep test, never a made-up name. When a review finds a class of bug in one feature, grep the sibling that shares the tool in the same pass.
- **Source:** [rca-marshals-word-m3-m4-2026-11-04.md](../rca-marshals-word-m3-m4-2026-11-04.md) rows 1, 2 and 9, [rca-seat-of-seeing-s4-s5-2026-11-04.md](../rca-seat-of-seeing-s4-s5-2026-11-04.md) row 2.

### A fix for another writer's state needs a step that plays the other writer

A session test against a hand copy of the engine rule stays green when the real write changes, and a trial step on the feature's own route cannot reach the case. For state with several writers, add one host member that writes as the other writer, read the combined state in the game, and pin the engine writes the fix rests on.

- **Why missed:** the Seat's fake restated `FordsMissionSpeed.Set`, and the stand-in's `PressTime` did not run `SeatTimeControl`, so no test could fail on the path the HIGH's fix changed.
- **Prevent:** before you close a fix for a HIGH, name the test or step that fails when the engine write it rests on changes.
- **Source:** [rca-seat-of-seeing-s6-s7-2026-11-04.md](../rca-seat-of-seeing-s6-s7-2026-11-04.md), row 5

### Each trial verdict has a test that makes it fail (Marshal's Word, 2026-11-05)

Five of the review's Marshal findings were verdicts that could not fail or passed on less than their row claims. `hold-strike` returned early on the state its fail needs. `square_side_kept` matched `laidOut=1`. `hold_line_slot` passed on one second of contact. The slot measure read distance, which a crowd also moves. The Seat's `FastRatio` was the same category a day before.

- **Why missed:** each new rule got a test of its pass path only, and its row was read against the contract's sentence, not against the value that would mean failure.
- **Prevent:** for each new check or step rule, write the fixture of its fail line first, and see the rule return fail on it. A regex row ends at the value it judges (`laidOut=0$`). A measure that one more cause can move judges direction against a control, not size.
- **Source:** [rca-marshals-word-m3-massed-m5-m6-2026-11-04.md](../rca-marshals-word-m3-massed-m5-m6-2026-11-04.md) rows 3, 4, 5, 8 and 10, [rca-seat-of-seeing-s6-s7-2026-11-04.md](../rca-seat-of-seeing-s6-s7-2026-11-04.md) row 2.

### A correction to one reader of a rule searches its other readers (Marshal's Word, 2026-11-05)

Three findings of the second fix round each finished half of an earlier correction. Row 38 limited `loose=` to the soldiers in the line, and the trend in the same read still counted everyone. Row 37 re-picked a quiet control, but by mission totals that never fall, so the quiet company could win again. The restore lift that `hold_line_flag` judged had no verdict in the two other steps that call it.

- **Why missed:** each correction was written and tested against the one reader its finding named; nobody listed the other readers of the same rule.
- **Prevent:** when a Deviations row or a fix changes what one count, ranking or cleanup reads, grep the rule's other readers in the same change, and give each the same test. A shared cleanup gets a verdict in every caller.
- **Source:** [rca-marshals-word-m3-massed-m5-m6-2026-11-04.md](../rca-marshals-word-m3-massed-m5-m6-2026-11-04.md) rows 13, 14 and 15.

### A check counts over the window its claim names, from facts the run froze (Marshal's Word, 2026-11-05)

Five checks of throwers on an advance judged a wider window or a cheaper signal than their claim. `throwers-throw` counted from the run's start, so throws on the approach passed it. The trial counted from the Advance to the end of the melee wait and ignored the facts the driver froze at the release. `throwers-stand` counted a position within 4 m with no stop. The control passed whenever the gap closed. `throwers-melee` passed on blows that an enemy walking into a still company also produces. In the first game run 21 of 60 throws came on the approach, so the old window would have read 60 where the stand read 39.

- **Why missed:** each check followed its spec sentence ("shots since the run began", "within 4 m"), and the driver and the trial each kept their own window for one fact. No test fed a check a run whose signal came from outside the window it claims.
- **Prevent:** for each check write down the interval and the cause its claim names, then feed the rule a run where the same signal has another source: throws only on the approach, throws only after the release, a company that walks through its point, an enemy that walks in. The run freezes its facts at the end of the window and every judge reads the frozen value; a second path to the same fact is deleted.
- **Source:** [rca-marshals-word-throwers-2026-11-05.md](../rca-marshals-word-throwers-2026-11-05.md) rows 5 (the driver's count and the trial's window), 6, 10 and 11. Related: "Each trial verdict has a test that makes it fail" and "A log verdict needs a number for the broken build and for the working one".

### A proximity rule excludes the things it judges, and lives where a test can call it (Fords of War check 12, 2026-11-06)

The first fix for check 12 passed a raging warg rider when any unit of its formation was near. Two riders reset together far from the formation were each other's nearest unit, so both passed, and the search sat in the one method that reads engine agents, which every test replaces.

- **Why missed:** the draft asked whether a member was near without asking which members are the riders under judgement, and wrote the search inline in the engine reader.
- **Prevent:** a "near the group" rule leaves out every agent the same check is judging, and the search is a pure helper over plain positions that a test calls with a self, a skipped unit and a NaN position. The log line prints each measure the rule can pass on.
- **Source:** [rca-fords-warg-return-2026-11-06.md](../rca-fords-warg-return-2026-11-06.md) rows 1 to 3. Related: "Each trial verdict has a test that makes it fail".

### A filtered test run while iterating names the feature's classes; before the review, add the source-scanning gates (#1091, 2026-11-06)

Three new catch blocks raised the silent-catch ratchet over its baseline. The 897-test filtered run named only the changed feature classes, so it passed, and Codex found the failure.

- **Why missed:** the filter was built from the changed types. `SilentCatchRatchetTests`, `BannedConstructsGateTests` and the other gates under `TAOM.Tests/Infrastructure` read every source file and belong to no feature.
- **Prevent:** a filtered run that touches a catch, a `#if`, an entry point or a service signature also names `FullyQualifiedName~SilentCatch|FullyQualifiedName~BannedConstructs|FullyQualifiedName~EntryPointLineCount|FullyQualifiedName~ServiceSignature`. A delegated warning or an `ExceptionDispatchInfo` rethrow counts as silent to the scanner: mark the intended fallback with `swallow-ok:` and put `throw;` after `Throw()`.
- **Source:** [rca-1091-followups-2026-11-06.md](../rca-1091-followups-2026-11-06.md) row 1.

### Real game DLLs do not supply `Game.Current`: characterize factories through their consumers (#1097, 2026-11-08)

`DefaultSkills` and `DefaultCharacterAttributes` resolve their values through `Game.Current`. A `RequiresGame` test loads the real assemblies but does not create a live `Game`, so a direct mapping test throws instead of proving parity. Comparing each getter with itself would also be a vacuous oracle.

- **Why missed:** the initial resolver plan assumed the test category initialized the engine catalog, and tests written only against a new helper could not characterize the old consumers.
- **Prevent:** run unknown-name, empty-input and exception characterization through the existing consumers before extraction. Pin the factory declarations with `RepoPaths.ReadSource`, use uninitialized engine objects only as reference-identity tokens, and use counting factories to prove invocation order, one call per occurrence and exception propagation. Drive the option-args callback and the catch-and-continue boundary, not only the extracted helper.
- **Source:** #1097 and its independent plan reviews; v1.5.6 `DefaultSkills.cs:43-79` and `DefaultCharacterAttributes.cs:19-31`; `CharacterCreationBonusResolverTests`, `CharacterCreationBonusResolverWiringTests`, `CareerMenuServiceTests` and `NarrativeMenuBuilderTests`.
### A hand-made view holds only inputs its producer can make (Fords of War regroup, 2026-11-07)

The regroup release fired anywhere once no enemy was near, because the producer then reports an enemy value of 0. The test that should have caught it built the view by hand with no enemy near and an enemy value of 250, so it passed. Three more tests fed a value with a count of 0, and one passed with the guard it named deleted.

- **Why missed:** the tests set the `LaneView` fields one by one with `with { }`, and no one checked each combination against `FordsMatch.PressureOf`, which adds the value and the count together.
- **Prevent:** a test that builds a view or snapshot by hand uses only field combinations the producer can return (no count, then no value), and at least one test per rule goes through the producer itself. For each guard, ask whether the test still fails with the guard deleted. A rule's entry and exit read the same inputs at the same threshold, or the test list names the case where they differ.
- **Source:** [rca-fords-regroup-2026-11-07.md](../rca-fords-regroup-2026-11-07.md) rows 7, 10, 13 and 14.

### A wiring test that registers its own fake cannot prove the feature registers the real one (#1108, 2026-11-09)

`Registration_GivesTheProviderTheSettings` ran the feature's IoC and then registered a fake with `IfAlreadyRegistered.Replace`. With the feature's registration deleted, the fake filled the gap and the test stayed green. The parameter is optional, so a missing registration would otherwise resolve to null with no error.

- **Why missed:** the fake was needed to turn the toggle on, the test passed, and nobody deleted the line the test names.
- **Prevent:** assert `IsRegistered<T>()` before the replacement, or resolve the real type. For a wiring test, delete the registration it names and watch it fail.
- **Source:** [rca-gold-only-elite-troops-2026-11-09.md](../rca-gold-only-elite-troops-2026-11-09.md) row 7.

### A source pin on a branch pins its condition and its exit, not only the order of two calls (#1110, 2026-11-09)

`BroodTick_DisbandsAndSpawnsNothingWithTheModeOn` checked only that the `DisbandAll` text came before `ReturnStraysToPatrol`. Inverting the mode check or deleting the `return;` after the disband left it green, and so did moving the mode call in `SubModule` below the once-per-process guard. This is the third review in a week to find a pin that a breaking edit passes (Seat of Seeing S1, 2026-11-04; Supply Lines, 2026-11-09).
- **Why missed:** the earlier lesson asks for a pin on each forwarding line. These seams are branches, and the pin recorded only the order its author cared about.
- **Prevent:** for a branch, pin the condition text, the call with its arguments, the exit, and any guard it must precede. Before you keep a pin, name one edit that breaks the behaviour and check that the pin fails on it.
- **Source:** [rca-arachnophobia-mode-2026-11-09.md](../rca-arachnophobia-mode-2026-11-09.md), finding 4.

### A skip line in a manifest's fail list turns NOT REACHED into FAIL (#1111, 2026-11-10)

`tools/ingame_checks/1111.toml` listed the check's `result=skip` line under `fail`. `judge_segment` checks fail patterns first, so a session with the switch off read FAIL, not NOT REACHED with its reason.

- **Why missed:** the skip was read as a failed setup; the NOT REACHED meaning in `ingame-verdicts.md` was not reread, and the manifest was not run through `judge_segment`.
- **Prevent:** match only the pass line in `reached`, keep skip lines out of `fail` (the `1011.toml` shape), and run `judge_segment` on a synthetic skip, pass and fault line before the manifest ships.
- **Source:** [rca-kingdom-allegiance-2026-11-10.md](../rca-kingdom-allegiance-2026-11-10.md), row 4.

### Stage a field-backed engine getter on a bare object before falling back to a source pin (#1114, 2026-11-10)

The first `OfOwnClan` test only checked the source text for `return Of(clan);`. It caught a revert, but not a wrong input (`Clan.PlayerClan`), and it broke on a harmless rename. The class summary said a `Hero` cannot be built in the test process, yet `Hero.Clan`, `Clan.Kingdom`, `Clan.Culture` and `Hero.Culture` all read fields, so an uninitialized object with those fields set runs the real code. A second defect: an older test sliced the source from `OfHero(` to `OfCharacter(`, and when `OfOwnClan` was inserted between them, two assertions matched the new method's copy of the same text.

- **Why missed:** the test copied its siblings and the summary's claim instead of reading which getters are field-backed; nobody reread the slice windows when a method was inserted.
- **Prevent:** read the getter chain with `taom-src`; where it ends in fields, stage the object with `FormatterServices.GetUninitializedObject` and set the fields (`FactionSidesTests.LordServing`), and add a contrast case so the staging itself is proven. A source slice ends at the next method's header, never two methods down. Prove either kind with a mutation run.
- **Source:** [rca-sworn-anew-own-clan-2026-11-10.md](../rca-sworn-anew-own-clan-2026-11-10.md), rows 1 and 2.
### A source-scan gate counts the matches it could not read, and fails on any (v1.5.7 bump, 2026-11-10)

`PartyMemberSizeLimitCallShapeTests` scans TAOM's source for a bool literal passed by position to one engine method. Its first form matched one call per line and missed a nested call in an argument (Codex). The rewrite reads balanced brackets, and it still missed a call inside an interpolation hole, where one of the live calls stood (`CareerPerkCheats.cs:88`). Each fix widened what the scanner reads, and nothing said what it still skipped.

- **Why missed:** the shape cases came from the calls that existed and from the last review's finding. A scanner that blanks strings treats a call in `$"{...}"` as text, and a clean result reads the same as an unread call.
- **Prevent:** give a source scan a second count that needs no parsing (the method name with its bracket in the comment-free source) and fail when it differs from the calls the scanner read. Then a shape the scanner cannot read fails the gate. Here: `TaomCallers_AreAllReadByTheScanner`.
- **Source:** [rca-engine-bump-v1-5-7-2026-11-10.md](../rca-engine-bump-v1-5-7-2026-11-10.md), findings 1 and 2.
### A new line kind in a format two languages share goes into the shared fixture (War Pledge, 2026-11-10)
The `ev=pledge` ledger line had a C# golden-line test and a Python helper that wrote the same text by hand. A rename of one of its keys in the C# formatter and its C# test would have passed both suites and left every pledge line malformed in the field. `tools/tests/fixtures/war_ledger_v1.txt` exists to stop that: `WarLedgerFormatterTests.Fixture_IsExactlyWhatTheFormatterWrites` writes it and the analyzer's fixture test parses it. The new line was not in it.
- **Why missed:** the fixture is named in two docstrings and in no rule, and the new line was tested where its code was written, once per language.
- **Prevent:** a new `[WarLedger]` line or event kind adds one line to the fixture, one entry to the C# `written` array and one assertion on the parsed fields, in the change that adds the formatter method. The same holds for any file one language writes and another reads: find the shared fixture before writing a second copy of the line.
- **Source:** [rca-war-pledge-2026-11-10.md](../rca-war-pledge-2026-11-10.md), finding 2.

### A test helper that swaps a process-wide static saves the original once per test (Patch103 list check, #1028, 2026-11-11)

- **Why missed:** `InstallMission` saved the current `Mission._current` on every call. A test that installs twice made the first fake the "previous" value, so cleanup restored a fake, and a later test that assumes "no mission" ran against it and passed.
- **Prevent:** save the original on the first install of a test only (a flag), restore only when the flag is set, and have a test that needs the empty state set it itself. Two-edit test: move the save back into every install and the no-mission test must fail.
- **Source:** [rca-mission-list-check-2026-11-11.md](../rca-mission-list-check-2026-11-11.md), row 2.

### A readback from the layer that made the change is not proof it took (Kysaro's terrain generator, 2026-09)

- **Why missed:** a UI Automation script set a file path in a Windows dialog, read the value back through the same accessibility API and reported success. The dialog never accepted the file, so nothing was imported. The user reported it more than five times before anyone looked for another signal.
- **Prevent:** prove an automation step by a signal the step did not produce: the dialog closed, the file on disk changed, the target application shows the change. When the user says "it doesn't work" again in new words, stop re-testing the same assumption. Rule: `evidence-over-claims.md` B.
- **Source:** Kysaro's notes, `lessons/feedback_verify_dont_assume_success.md` (`Kysaro/bannerlord-knowledge-Kysaro`, reviewed in [adopt-kysaro-knowledge-2026-11-12.md](../adopt-kysaro-knowledge-2026-11-12.md)).

### A second rejection of the same result means review the base, not patch faster (Kysaro's armour sessions, 2026-10-25)

- **Why missed:** six fixes were stacked on one armour set (sleeves, glove tuck, wrists, cuffs, ring, snap) on top of a retopology that had given the helmet and gloves too few polygons. Each round fixed a symptom; the user found new defects in game each time and called the session "terrible". The results were "checked" on grey test renders that did not predict what the game showed.
- **Prevent:** after the second rejection of the same area, stop editing, review the whole result and its inputs, and report the review before the next change. Judge visual work the way the engine shows it (textured, lit, posed, back faces culled). Rule: `evidence-over-claims.md` A.5; the render trap is in `/prep-tripo-prop` "Top traps". The restart on the next set, with the base fixed first, was accepted.
- **Source:** Kysaro's notes, `lessons/feedback_dark_lord_session_bad.md` and `feedback_baf_culled_split_review.md`.

### One dead mechanism is not proof the goal is impossible (Kysaro's faction screen, 2026-09-25)

- **Why missed:** a pixel test proved that one Gauntlet XML property does not move the 3D camera. The claim grew into "the camera cannot be moved from this UI" and was repeated twice, while the module already had a working Harmony prefix on `BodyGeneratorView.InitCamera` that moves it. The user's pushback ("how did you do it for character customization then?") was the signal.
- **Prevent:** scope a negative finding to the mechanism tested. When the user points at a case that already works, grep for the patches and hooks around it before repeating the claim. Rule: `evidence-over-claims.md` C.4.
- **Source:** Kysaro's notes, `lessons/feedback_dont_overgeneralize_native_constraints.md`.

### A verdict manifest needs a test that renders the real line and judges it, or a changed line reads NOT REACHED for ever (2026-11-12)

The #1028 manifest was checked by two tests that each pinned half: C# asserted that the check ids appear in the TOML, and
`test_ingame_verdict.py` asserted that each id appears in some `.cs` file. Neither compared the text the code writes with the
regex that reads it, and the pass pattern ended in `$`. A field appended to the detail, or an edit to the regex, would still
leave the "reached" pattern matching, and `absence = "not-reached"` would then report NOT REACHED for every session for ever,
never FAIL. The manifest header also named one list while its fail patterns judged the whole session.
- **Why missed:** each side was tested against its own copy of the contract, and the contract (the line text) was in neither test.
- **Prevent:** for every new manifest, put the exact rendered lines in one C# test that goes through the real `OutcomeLog`, and the
  same literals in a Python test that judges them on the real manifest (pass, fail, pass beside a fail, nothing). Do not end a
  pass pattern with `$`. State in the manifest header what a fail pattern fails on, because fail patterns are not gated on `reached`.
- **Source:** [rca-mission-start-defer-2026-11-12.md](../rca-mission-start-defer-2026-11-12.md) "Follow-up review", `/deep-review` Agent 5.
- **Recurred 2026-12-04 (#1715, [rca-claims-first-day-2026-12-04.md](../rca-claims-first-day-2026-12-04.md) F1 to F3):** the
  manifest shipped with no rendered-line test, so a later edit that added a `result=skip` line left a fail pattern blind to it
  (a claim day before day 7 read PASS) and nothing failed. When an emitter gains a result kind, run every fail pattern on the new
  line. Let the Python test read its literals from the C# test file, so the two cannot drift apart. The repo-wide gate is #1742.
- **Recurrence (#1721, 2026-12-04):** the Board Is Set's report was tested through a substitute `IOutcomeLog`, and no Python test judged its lines. `BoardRunReportTests.RenderedLines_OfAPassAndAFail_AreTheOnesTheManifestFixturesHold` and `BoardIsSetManifestTests` now share the fixtures. [rca-board-is-set-2026-12-04.md](../rca-board-is-set-2026-12-04.md) W2.

### A Not-tested trailer that says a pin holds a line names only lines the pin asserts (plan 050, 2026-11-13)

The plan 050 refactor said in its trailer that a source pin holds the text of the raw party equality,
the map event and `IsPlayerAvailable()` in `HandleArrivedMessenger`. The pin asserted the party
equality and the reader's cast only. `playerAvailable: true`, or `MapEvent == null` in place of
`!= null` (the battle test then inverts: a messenger waits while its target is out of battle and is
delivered while the target's party is in one), left all 39,278 tests green. A recurrence of the
#1110 lesson above, from the other side: the pin was right for what it named, and the commit text
claimed more.
- **Why missed:** the plan drafted the trailer and the pin specification in two places, naming four
  reads in one and two in the other; the executor copied both drafts.
- **Prevent:** before a commit, read each line a `Not-tested:` trailer says a pin holds, find the
  assertion that holds it, and mutate that line once to watch the pin fail. A line with no assertion
  is either added to the pin or named as unpinned in the trailer.
- **Source:** [rca-messenger-arrival-classification-2026-11-13.md](../rca-messenger-arrival-classification-2026-11-13.md), row 1; `/deep-review` Agent 5.

### A comment a plan supplies beside a new test is a draft: re-derive its "only" and "never" from the engine source (plan 049, 2026-11-13)

Plan 049's new test carried a comment, taken word for word from the plan, saying `CampaignTime.Never` "is the one nonzero
CampaignTime a test can build without a campaign". `operator -` on `Zero` and `Never` builds another. The plan had paraphrased an
older comment in `RefugeServiceTests.cs`, so the overclaim spread from one test file to the next.
- **Why missed:** the executor checked the code the plan supplied and copied its comments as given. A word like "the one", "only" or
  "never" is a claim about every constructor, factory and operator of the type, and it was checked against the factories alone.
- **Prevent:** before committing a plan-supplied comment that states an engine fact, open the type with `pwsh tools/taom-src.ps1 path
  <Type>` and test the claim against every public member that returns the type, over each member's argument range, non-finite
  floats included. Narrow the wording to what was checked. The first narrowing here, "the only public factory that is nonzero",
  was still false: `Hours(float.NaN)` multiplies NaN by a zero tick static and the unchecked cast gives long.MinValue ticks.
- **Source:** [rca-refuge-load-repair-unit-2026-11-13.md](../rca-refuge-load-repair-unit-2026-11-13.md) F1, `/deep-review` Agent 2.

### A probe that claims to isolate one clause of a guard must trip no other clause (plan 046, 2026-11-13)

`RepoPathsTests` wrote its uncached-path probe to `TAOM.Tests/bin/repopaths-text-probe.cs` and said that only
the root check kept it out of the cache. `IsCorpusFile` also rejects any path with a `bin` segment, so the
probe tripped two clauses and guarded neither: with the root clause turned into an `||`, every RepoPaths test
stayed green.
- **Why missed:** the probe went under `bin` so the file it writes stays git-ignored, and the mutation proof
  disabled the whole method (`return true;`), which any one probe catches.
- **Prevent:** for a guard built from several conditions, run one mutant per condition, and give each
  condition a probe that passes every other condition. Prefer a read-only probe on a tracked file (here,
  two reads of a tracked .cs file outside the roots must return two string instances) over a written one.
- **Source:** [rca-test-suite-read-caches-2026-11-13.md](../rca-test-suite-read-caches-2026-11-13.md), `/deep-review` Agent 5.

### A refactor's parity test pins values from the old code, and goes through every caller it changed (plan 051, 2026-11-13)

Plan 051 hoisted the sibling-file parse of `translate_with_claude.py` into `sibling_string_ids` and
let `skip_ids_for(..., siblings=None)` call it. The new test compared the hoisted call with the
per-call one, but both now ran through `sibling_string_ids`, so a collector that dropped every id
kept the test green. No test called `discover_entries`, the one caller the hoist rewired, and a
mutant handing it empty siblings kept all 420 translator tests green.
- **Why missed:** the plan's oracle, "hoisted equals per-call", was a real equivalence before the
  refactor and nobody re-asked which side still held the old code.
- **Prevent:** for a behaviour-preserving refactor, compute the expected values with the base code
  (`git show <base>:<path>` into scratch, then import it) and pin them as literals; then add one test
  through each caller whose call the diff changed, with a mutant of the new wiring that turns it red.
- **Source:** [rca-tools-dead-scripts-and-test-speed-2026-11-13.md](../rca-tools-dead-scripts-and-test-speed-2026-11-13.md) F1 and F2, `/deep-review` Agent 5 and the Tooling lens.

### A verdict that counts exposure from the first sample needs a window after its trigger (Fords check 09, 2026-11-13)

Check 09 failed `melee` once enemies stood near a tower for 30 unit-seconds with no blow. That holds in the first minutes of any match, before the rules order a strike, so every 120 s smoke failed. The first fix exempted runs with no order at all, and still failed a smoke whose first order came near its end: in the passing runs the first order came at live second 108.6 and 112.1.

- **Why missed:** the threshold was set on 600 s and longer runs; the fix read only the failing runs, not when the trigger arrives in the passing ones.
- **Prevent:** for a check that expects an effect after a trigger, start its window at the trigger and give it a minimum age; read the trigger's timing in passing runs before choosing it. Check that the scenario fakes produce the evidence a new rule reads, or the fault scenario can no longer fail.
- **Source:** [rca-fords-check09-short-run-2026-11-13.md](../rca-fords-check09-short-run-2026-11-13.md), finding 1.

### A fail-open seam's test asserts that the decision input was read, because "it deferred" is also what the catch does (#1139, 2026-11-13)
Both Uncapturable Heroes seams catch every exception and defer to vanilla. In the test process `Hero.MainHero` throws (`Game.Current` is null), so the old code also deferred, and four of six new tests passed with the fix reverted.
- **Why missed:** the tests asserted the seam's outcome, which equals its failure mode, and no mutation run was made before the review. Repeat of the #1086 entry "prove the gate with a mutation" in `campaign-mechanics.md`.
- **Prevent:** when a seam fails open (a catch that defers, a null guard that returns the default), a test of the deferring branch asserts that the seam consulted its input (`Received(1).OfHero(hero)`), and the fix is mutation-checked: put the old condition back and watch every new test fail.
- **Source:** [rca-coop-pvp-capture-2026-11-13.md](../rca-coop-pvp-capture-2026-11-13.md), finding F2.

### A "nothing happened" verdict needs its threshold from the measured rate, counted in independent trials (Fords check 11, 2026-11-13)
Check 11 failed `hits` once 20 tower missiles flew with no hit. Tower missiles hit 4 to 18 percent of the time in the runs on file, so 20 to 25 misses in a row came in about a third of 120 s smokes (#1152). The first fix chose 150 missiles on a per-missile rate; the data flow lens showed that the three missiles of a volley share one target, so 150 missiles are only about 50 independent chances (a false FAIL in about 11 percent of short runs), and that the feature doc still stated 20.
- **Why missed:** the threshold was a round number, never compared with the hit rate in the reports; the fix counted missiles, not the volleys that miss together. Same family as the check 09 entry above.
- **Prevent:** before a rule fails on "N tries and no success", read the success rate from the stored reports and count the trials that are independent; choose N so a false FAIL is under 1 percent at the lowest rate on file, and confirm the shortest run that should be judged reaches N. Grep the feature doc for the old number in the same change.
- **Source:** #1152, `/deep-review` Agent 5 (data flow), findings 3 to 5.

### Count a source pin's hits in the pinned file: a substring that occurs twice guards nothing (#1133, 2026-11-13)
A source test asserted that the messenger target reader contains `hero.PartyBelongedTo != null`, to pin the "in the player's party" test. The same text is in the reader's same-army expression, so deleting the pinned line left the assertion green. Two behaviour tests in the same change repeated other tests' inputs under a scenario name.
- **Why missed:** the pin was chosen by reading the line it should guard, not by searching the file for it; the tests were named for the story, not for what they pass in.
- **Prevent:** after writing a `StringAssert.Contains` pin, count the substring's occurrences in the pinned file (`grep -o -F '<pin>' <file> | wc -l`, since `-c` counts lines); more than one means a longer pin or a regex over the whole expression. Before adding a test, search the class for the same call with the same arguments.
- **Source:** [rca-messenger-arrival-1133-2026-11-13.md](../rca-messenger-arrival-1133-2026-11-13.md), finding 4.
### A mutation restored in the same second leaves the mutant's bytecode in force (#1160, 2026-11-13)
A mutation script swapped two lines of `tools/run_long_defeat.py`, ran one test, and wrote the original bytes back. The swap kept the file's size and the restore came in the same second, so the `.pyc` that the mutant run wrote still matched (Python checks the source's size and its mtime in whole seconds). The next full tool suite ran the mutant and failed a test on correct source; the disassembly of `main` showed the swapped call order.
- **Why missed:** the restore was checked byte for byte, and the bytecode cache was not considered.
- **Prevent:** run each mutant with `python -B`, and after the restore move the file's mtime forward (or delete its `__pycache__` entry). When a test fails on source that reads correct, compare `dis` of the function with the source before anything else.
- **Source:** docs/reviews/rca-long-defeat-engines-2026-11-13.md row 20 (#1160)

### A source-text test pins wiring, never the decision (#1184, 2026-11-13)
The fix for the Custom Battle Captain start put its decision (does this start need a general, who is he, when to refuse) in the view model and guarded it with two `StringAssert.Contains` tests. Codex turned the Captain guard into a Commander guard in memory: the general was null again, the original crash was back, and every asserted substring was still in the file. The same held with the refusal removed and with the pass line moved before the start call.
- **Why missed:** the view model is game-tested UI, so a text search was the only test that could reach the logic in it, and the search was written for the exact text of the bug (`playerCmd, null,`), not for what else brings the bug back. This is the fourth lesson on source-text pins (2026-08-23, 2026-10-08, 2026-10-22 in this file and in `build-tooling-workflow.md`), so the rule now also loads with every test file.
- **Prevent:** move the decision into a pure function and test its behaviour; the entry point keeps one call. The source-text test then pins three things only: that the entry point calls that function, which inputs it passes, and the order of the calls around it. For each pin, name the cheapest edit that restores the defect and keeps the pinned text, and add the assertion that edit breaks.
- **Source:** [rca-muster-captain-2026-11-13.md](../rca-muster-captain-2026-11-13.md) findings 1 and 2, Codex pre-review and `/deep-review` Agent 5; rule line in `.claude/rules/tests.md`.

### A fake that always succeeds hides the failure path of a two-step replace (#1161, 2026-11-13)
The Long Defeat upgrade fades a soldier and then spawns his replacement. Every test used a fake field whose replace always succeeded, so four defects lived between the domain and the engine: an inactive new soldier was counted and paid for, an order bought on the last tick of a calm ran inside the next wave, a boon picked after the buy was lost, and the shop sold runners. The read-back compared the spawned agent with itself, so it could not fail. Codex found them by reading the tick order and the engine's removal path; the groundwork's own review had been waived.
- **Why missed:** the fake's default answer made found, replaced and read equal, so no test had a case where the rule could fail.
- **Prevent:** for each count a check compares (found, replaced, read), add one test where only that count falls short, and confirm that deleting its clause turns a test red. Read a result back from a different signal than the call that produced it (here, the position, not the troop id the engine copies).
- **Source:** [rca-ld-shop-upgrades-2026-11-13.md](../rca-ld-shop-upgrades-2026-11-13.md), findings 1, 3 to 5, 8 and 12.

### A test double without the production gate passes a path that skips the gate (Coop #4691, 2026-11-14)
The campaign-free session joined through a new path that skipped two client states. Those states opened the server's per-peer message queue and registered the item ids. The E2E network double has no queue and the unit test mocked the registry manager, so every test passed while a real server dropped every message to a session client and a real client had no Game to register items in. Across three review rounds, two fixes then added guards that existing code (an epoch watermark, an existing drain call) already gave; a revert run showed each test still green without them.
- **Why missed:** the new path was checked against what the tests could see, not against the side effects of the states it skipped; a message-order test sent fewer messages than the real sender does.
- **Prevent:** when a new path skips states, list every side effect of those states (queue phase, registries, events) and check each on the new path with a real component, not a double. A message-order test sends what the real sender sends, in its order. Before a new guard stays, revert it once and see its test go red.
- **Source:** [rca-coop-session-2026-11-14.md](../rca-coop-session-2026-11-14.md), findings 1, 2, R1, S1, S3.

### A validator test that builds its config in C# never meets the deserializer (#1291, 2026-11-15)
The battle balance provider's new tests built `BattleBalanceConfig` objects in C# and called `Validate` directly. All of them stayed green with the `Validate` call deleted from `GetConfig`, and none could show that Newtonsoft merges JSON keys into the compiled dictionaries or sets a section to null on a JSON `null`, the two facts the fallback design rests on. The Data flow lens found it, with three smaller gaps: the null-branch warnings had no asserts, a bad tier key with no compiled row reverted to 1.0 instead of the formula, and a doc column said "0 when absent" where the merge keeps the compiled row.
- **Why missed:** the tests were written per branch of `Validate`, so the loader around it and its input format were outside every test.
- **Prevent:** a config provider's tests include at least one case through the real file and the real deserializer, and that case fails when the validate call is removed. A test of a fallback asserts the warning and the summary, not only the value.
- **Source:** [rca-faction-balance-data-2026-11-14.md](../rca-faction-balance-data-2026-11-14.md), "#1291 review".

### A floor count the partial reader still meets proves nothing about coverage (PR #1306, 2026-11-15)
`CreatureSaddleRosterTests` asserted more than 50 checked mount and harness pairs, to catch a reader that missed the rosters. It read only `<equipment>` children, skipped the 6,134 TAOM sets that use `<Equipment>`, and still found 81 pairs, so the floor passed.
- **Why missed:** the floor was set from what the reader returned, not from an independent count of the data.
- **Prevent:** take a gate's floor from a count the reader under test does not produce (a second parser, or a near-total such as "more than half of the sets with a creature mount"), and read element names the way the engine does (both spellings for ModuleData equipment).
- **Source:** [rca-pr1306-creature-saddles-2026-11-15.md](../rca-pr1306-creature-saddles-2026-11-15.md) finding 1.
### A change to a composition runs the composition tests before a push (#1075, 2026-11-15)

**Why missed:** 02bd1e3d2 registered a new client service. `TaomClientComposition_RegisterServices_RegistersExactlyTheExpectedServices` lists every client registration, and the pre-push filter (`Autorun`, `GateTests`, `ServerJit`, `ClientWiring`) did not include it. The full `/verify` was skipped because the commit was rushed, and trunk went red until 7a0cd9311.

**Prevent:** a push that skips the full suite adds `FullyQualifiedName~Composition` to its filter whenever it touches `TaomClientComposition`, `FeatureModules` or a feature module, and says in the commit body which suite ran.

**Source:** `docs/reviews/rca-scenario-autorun-2026-11-15.md`

### A relay test against a collaborator that refuses everything pins no field (#1329, 2026-11-15)

**Why missed:** the guest trade relay test used a host that answered every request "not a free leader", so only the refusal crossed the wire. Dropping `Status`, `Balance` or the new armoury level from the reply, or swapping `Subject` and `Target` in the request, left every test green.

**Prevent:** a relay or adapter between two formats gets one test per direction that asserts every field, through a collaborator that returns a full result.

**Source:** `docs/reviews/rca-coop-guest-trade-2026-11-15.md` (Class 4)
### A plan that names a call is checked against the gates on that call's type (#1326, 2026-11-15)

**Why missed:** the approved plan for the story side gate told `StoryOfferService` to call `ResolveSide(kingdom id, mission row culture)`. `SidePairScanTests` (#957) allows the two-argument call only to listed types, because a kingdom zipped with another entity's culture sides a Neutral realm wrongly. The design pass checked the entry-point and service-signature gates only, and the filtered run while building named the feature's own tests, so the first full run was the first to see it.

**Prevent:** when a design names a call on a shared service, grep `TAOM.Tests` for that service's type name and read every gate that scans its callers, before the first line is written. While building, add those gates to the filtered run.

**Source:** [rca-story-side-gate-2026-11-15.md](../rca-story-side-gate-2026-11-15.md) finding 1.

### A check's pass pattern lists what correct code writes with shipped data, and a wrong line has a fail pattern (#1326, 2026-11-15)

**Why missed:** the `offer.shown` line gained `choices=` and `side=`, and the manifest's pass pattern was widened to every value the code can ever write. `NoteShown` only calls `Pass`, so the check passed for an evil player who was asked to defend, which is the fault the change fixes.

**Prevent:** write a pass pattern from the lines correct code writes with the data that ships now, and give the known wrong line its own fail pattern. A later phase that ships new data widens the pattern in the same commit.

**Source:** [rca-story-side-gate-2026-11-15.md](../rca-story-side-gate-2026-11-15.md) finding 4.

### When two rules feed one decision, each gets a case the other leaves open (#1326, 2026-11-15)

**Why missed:** the story side gate decides from the player's alignment and from his kingdom's tie to the window. Every tie test used Isengard, Dunland or Rohan, whose alignment alone gives the same answer, so the tie could be removed from the service with every test green.

**Prevent:** for each rule of a combined decision, write one case in which the other rules allow everything (here a neutral realm on each side), and prove it by forcing the rule off once: the new case must be the one that fails.

**Source:** [rca-story-side-gate-2026-11-15.md](../rca-story-side-gate-2026-11-15.md) finding 6.

### A line that proves a fix reads the player's symptom, not the fix's mechanism (#1337, 2026-11-15)

**Why missed:** after the heroes were found merged into another formation, the per-wave `hunters` line was written to prove the group holds: all in formation 7, nobody else in it, off AI control. The next run passed that line in every wave while two of the three heroes made no kill, because the new order had turned to Stop. The line proved the mechanism of the fix and was read as proof of the feature.

**Prevent:** when a run shows a defect, write the check from what the run showed the player (here: heroes far from any fight), and prove it by asking whether the last bad run would fail it. Report the outcome numbers that cannot be judged (kills) on the same line, and read them in every proof run.

**Source:** [rca-ld-shop-heroes-2026-11-15.md](../rca-ld-shop-heroes-2026-11-15.md) finding 3.

### A check's "had the chance" condition is the judged code's own rule, counted independently (#1359, 2026-11-15)

**Why missed:** the `fired` line fails a hero who stood in contact and cast nothing. "Contact" was pinned as one enemy within 10 m on the ground; the abilities need three enemies within 10 m or 8 m in 3D. A hero on the wall walk above a crowd at the wall's foot would have failed the line while every rule worked.

**Prevent:** when a check fails on "it could have acted and did not", take the "could have" from the same numbers the code acts on (here the kit's easiest trigger: its count and range, in the same distance measure), and count it by a second path so a broken sensor still fails. Then ask what correct play looks like at the edge of the rule, and make sure that play does not fail.

**Source:** [rca-hero-abilities-2026-11-15.md](../rca-hero-abilities-2026-11-15.md) finding 1.

### When a check line gains a second writer, every manifest that reads its id names its own writer (#1361, 2026-11-16)

**Why missed:** the `fired` and `instant-kill` lines were written for Aragorn and Gimli, and the manifest of #1359 matched them by id alone. Legolas's kit writes both lines too. The plan noticed and called it intended, without asking what a FAIL on a closed issue would then say. In the same review a copied test had lost its one positive assertion, and a "calls" count ran before the gate of the code it counts.

**Prevent:** before a change writes an existing check id from a new place, grep `tools/ingame_checks/` for the id and narrow each reached, pass and fail pattern to the field that names the writer (`hero=`, `signature=`); add a test that feeds each manifest the other writer's lines. For a copied test, diff it against its source and account for every assertion that is gone. Prove a test of a validator by running the validator on input that must fail.

**Source:** [rca-hero-ranged-kit-2026-11-16.md](../rca-hero-ranged-kit-2026-11-16.md) finding 3, 4 and 5.

### A proof cut from a log has an end as well as a start (#1366, 2026-11-16)

**Why missed:** the manifest of #1366 opened its segment at the story mission's launch line, to keep out what came before. The ability and aura lines keep their ids in the story mission, a game process writes one log, and a segment ran to the end of the file, so a Long Defeat run played afterwards could pass or fail the issue. The header said such lines are never read. The manifests of #1359 and #1361 had no scope at all, and the story mission had just become a second place that writes their lines.

**Prevent:** for every scoped check ask what a tester does next in the same session, and end the segment there (`scope_end` in `tools/ingame_verdict.py`). When a mission starts to write an existing check line, give every manifest that reads the line a scope, and prove the bound with a made-up mixed session run through the real manifest. Where no line marks the end (a campaign battle writes none), say so in the manifest header and in the steps a person follows. Record a spike's run in the repo when it runs, with what it did not prove.

**Source:** [rca-story-free-heroes-2026-11-16.md](../rca-story-free-heroes-2026-11-16.md) finding 1, 2 and 6.

### A run's failure is tested through the path a failed run takes (#1368, 2026-11-16)

**Why missed:** the unattended story run got a done row in its manifest and a "this build did not arm the run" message in its judge. The done row carried the scope of the mission rows, so a run that failed before the mission launched matched no segment and read NOT REACHED. The message sat in the judge, which the runner calls only when a done file exists, and an unarmed build writes none. Each had a unit test, and each test called the piece directly with the input the piece expects.

**Prevent:** for every failure a runner can report, write the test from the outside: the log and files a real failed run leaves (no done file, no launch line, a fail line before the scope), through the runner's own call order, then through `tools/ingame_verdict.py` with the real manifest. Before a row gets a scope, list the lines it must read and check that each one comes after the scope's start. Put a diagnosis where every stop reason passes (the printer), not inside the success path's judge.

**Source:** [rca-story-mission-driver-2026-11-16.md](../rca-story-mission-driver-2026-11-16.md) finding 1 and 2.
### A source test of a flag pins the line that consumes it, not only the call sites (#1340, 2026-11-16)
`MenuNotice_OkClosesTheGame_OnlyForTheWrongVersionPopup` asserted the two `Show(..., flag)` calls in `Tick` and the helper that computed the flag, but nothing read `Show`, so a `Show` that ignored the flag still passed. The repo's `Body()` helper matches braces from the first `{`, so on an expression-bodied member it returns the first `{=KEY}` in a string instead of the body.

**Why missed:** the test was written to the decision (which popup quits) rather than to the effect (the quit action reaches `InquiryData`).

**Prevent:** a source-reading test of a bool or mode flag also asserts the consuming expression (here `quitOnOk ? QuitGame`). For an expression-bodied member, slice the source up to the next member instead of calling `Body()`.

**Source:** [rca-game-version-warning-2026-11-16.md](../rca-game-version-warning-2026-11-16.md) finding F9.

### A proof row reads the value the fix changes, and a test feeds it the failure the fix could cause (#1401, 2026-11-16)

**Why missed:** the upgrade filter of the Long Defeat skipped 21 of 65 archers, and the old log line read `ordered=65 found=44`. The proof row for the fix passed on `found=65` and failed on `found=44`. The fix makes those 21 archers go through the replacement for the first time, so its own failure would read `found=65 replaced=44`, and that line passed. The row was written from the old symptom, and its test fed it one good line and the old bad line.

**Prevent:** before a pass pattern is written, name the line a broken fix would write, and feed that line to the judge in a test: it must read FAIL. A fail pattern compares with the expected value (`found=(?!65 )`), never with the number one bad run happened to show. A row that no proof run can reach is a human claim, not a row: one test must pass every row of the manifest on the lines of a good run.

**Source:** [rca-long-defeat-upgrade-feedback-2026-11-16.md](../rca-long-defeat-upgrade-feedback-2026-11-16.md) findings 1 to 3.

### A feature a bot proves is also walked as a player would meet it (#1388, 2026-11-16)

**Why missed:** the shop upgrade of the Long Defeat replaced soldiers correctly, and its proof was a bot run with 5000 gold. The maintainer played it with 600 gold and saw nothing happen: a buy showed no message, the row did not say that one click takes every soldier the gold pays for, a click in the first seconds took only the first muster batch, and the class he could choose left a third of the archers out of reach. The bot reads no screen, buys every row in one second, and its check compared the replaced count with what it had ordered, not with the size of the line.

**Prevent:** for a feature with a button, the proof has two parts. The bot run proves the mechanism. A written walk proves the feature: the default gold and not the bot's, each choice a player has at the start (class, fortress), a click at the earliest moment the button is live, and what the screen says after a success. Each "says nothing" or "takes part of" in that walk is a finding before the maintainer plays.

**Source:** [rca-long-defeat-upgrade-feedback-2026-11-16.md](../rca-long-defeat-upgrade-feedback-2026-11-16.md) the first table.
### A root cause explains the case that works as well as the case that fails (#1370, 2026-11-16)

**Why missed:** in the story mission the engine's castle tactic moved the garrison's foot into the heroes' formation about once a second before the first wave. One instrumented run in that mission showed the mechanism exactly. The cause of the difference from the Long Defeat was then read from the plan code (the Long Defeat has an opening split, the story plan has none) and a fix was built on it. Seven Long Defeat logs on disk showed the same muster with no split yet and no such move, so the split could not be the difference. The review found it; the investigation had not opened one of those logs.

**Prevent:** before a cause is named for "A fails and B does not", state what B must show if the cause is right, and read it in a log or a run of B. Instrument both modes with the same lines, not only the failing one. A fix whose reason is a difference between two modes is not built until that difference is seen in evidence from both.

**Source:** [rca-hero-weapons-2026-11-16.md](../rca-hero-weapons-2026-11-16.md) finding 1.
### A wrong world can write a pass line: a manifest fails it by its other fields (#1409, 2026-11-16)

**Why missed:** four rows of a new manifest took the line itself as `reached` and only `result=fail` as `fail`. The failure the change could cause (the player on the wrong team) writes a pass line with `side=defender` or `side=Defending`, so the rows read NOT REACHED and the run passed.

**Prevent:** for each row, name the wrong world the row is there to catch and write the line that world prints. If it is a pass line with another field, add that line to `fail`, and test it through `ingame_verdict.judge_check`, not only against the pass pattern.

**Source:** [rca-hero-attack-slices-2026-11-16.md](../rca-hero-attack-slices-2026-11-16.md) finding 1.
- **Recurrence (#1721, 2026-12-04):** a match left by Escape after a wrong look writes only a `[Match]` line with `wrong=3`, and a later clean match writes the pass line. The manifest now fails any `[Match]` line with `refused` or `wrong` above 0. [rca-board-is-set-2026-12-04.md](../rca-board-is-set-2026-12-04.md) W1.

### A test that calls a static member runs the class's static constructor (#1223, 2026-11-16)
The #1223 tests called a pure helper on `CustomAttacksUtils`. Any static call runs its explicit static constructor, which binds the engine and prints through `Debug`, so the tests needed `RequiresGame`. The same change moved lines in that file, and three `file:line` pins in a comment, a test message and a feature doc went stale; only the reflection pin has a gate.
- **Prevent:** before you tag a test of a pure helper as engine-free, check whether its class has a static constructor. After you insert lines in a file, `grep -rn '<File>.cs:'` for its pins.
- **Source:** the #1223 tier 1 review, Data flow T9 and T10.

### A check line counts only what the rules did, never what the console or a switch did (#1497, 2026-11-19)

**Why missed:** the `taom.stamina.lock` check reads three counters: soldiers exhausted, recovered and stuck. The console command that forces a band goes through the same band-change code as the rules, so a forced Exhausted counted as an exhaustion, `auto` counted as a recovery, and a soldier the force left below the recovery edge was "stuck" the moment he went back to the rules, because his clock had started at the force. The feature doc's own spikes force bands in a battle whose check lines are then judged, so the proof run would have failed, or passed, on the tester's commands alone.

**Prevent:** a counter that feeds a `[Check]` line has one writer, and that writer knows who decided the state: the rules, a console command, a setting. Count only the rules' transitions; start a time limit when the rules take over, not when the state was first seen. Put the decision in a pure function with a row per transition (`StaminaLockRules.Tally`), and when a feature has both a cheat and a check, walk the cheat's sequences through the check before the manifest is written.

**Source:** [rca-stamina-phases-1-2-2026-11-19.md](../rca-stamina-phases-1-2-2026-11-19.md) row 2 (lens 5).

### A second writer of a check id means every older manifest row names its own subject (#1105, 2026-11-21)

**Why missed:** the Hornburg rows of `tools/ingame_checks/1105.toml` were written when one window offered one mission. Their `reached` and `fail` patterns matched the check id alone, and one fail pattern read "a shown line for an evil player". Slice 3 gave the same check ids (`taom.story-missions.offer.shown`, `.offer.result`) to the Breaking of the Fellowship, where an evil player is offered a mission by design. The new rows were pinned to their mission; nobody reread the old ones, so a correct Breaking line read as FAIL on the Hornburg check. The slice 2 review of the same file found the same fault on the boot and ended rows, and the fix then stopped at the rows it named.

**Prevent:** when a change adds a second producer of an existing `[Check]` id, list every row of every manifest that matches that id (`grep -n '<id>' tools/ingame_checks/*.toml`) and give each pattern the key that names its own subject (`mission=`, `hero=`, a `scope`). Then feed one line of the new producer to each old row and one line of the old producer to each new row, in a test or in `python -c`, and read the verdicts. A fail pattern that matches by a shared field alone is the first one to check, because `judge_segment` returns FAIL before it reads a pass pattern.

**Source:** the #1105 slice 3 tier 1 review, Data flow G1 and XML lens finding 1 (both found it); `tools/ingame_checks/1105.toml`.

### One bot battle for each setting cannot rank the settings (#1409, 2026-11-22)

**Why missed:** the assault on Helm's Deep was run once at 250, 350 and 450 attackers and once with another troop mix, and the defenders lost 17, 56, 37 and 34 of 153. From those four numbers the doc and an issue comment said that the size was not the lever and that one hero's kills were the cause. A fifth run, on the same 350 row, lost 125 defenders, and that hero made 12 kills where he had made 118. The spread between two runs of one setting was larger than the spread between the settings. A reviewer had already marked both sentences as inferences; they were softened, not withdrawn, until the fifth run forced it.

**Prevent:** before a tuning text compares settings, run one setting at least twice and write its spread down beside the numbers. If the spread within a setting is as large as the difference between settings, report the range and stop: say that the runs cannot rank them, and name the next measurement (more runs for each setting, or a seeded battle). A cause read from one run's log ("this hero made a third of the kills") is a reading of that run only; check it in a second run before it carries a recommendation. A battle the bot has not won says that the bot has not won it, never that a person cannot.

**Source:** the #1105 slice 5 tuning runs under `E:/Temp/scenario-runs` (`20261121-230907`, `-232240`, `-234117`, `20261122-000423`, `-003007`); the two comments of 2026-11-22 on #1409; `docs/features/story-missions.md` "Known limits".

### A pass pattern with two free alternations accepts lines that no correct build writes (#1105, 2026-11-22)

**Why missed:** the ended row read `verdict=(Won|Lost) ... reason=(TargetReached|DefendersDead|KeepLost|HeroFell)`, and the offer judge took any `offer.result result=pass` line. Each pattern was built to match every good line; nobody asked which bad lines it also matches. A won defence whose hero fell, with the event Occurred, passed the judge and both manifest rows, and that contradiction is the regression the judge exists to catch. Two fixture logs in the judge's own tests held such a contradiction and stayed green.

**Prevent:** when a pass pattern has two alternations, write the pairs out from the code that maps one to the other (`Won ... reason=X|Lost ... reason=(Y|Z)`), and add one test row for a bad pair. When two lines of one run report the same fact (the driver's verdict, the mission's verdict, the result), the judge reads the first and narrows the others to it. After a pattern is made stricter, read the real run logs again with it: a stricter pattern that fails a good log is wrong too.

**Source:** Codex adversarial review of 2026-11-22, F4; `tools/run_scenario.py` `story_ended_pass`, `offer_result_pass`; `tools/tests/test_run_scenario.py` `VerdictConsistencyTests`.
### An option is armed in the change that carries it out, and a gate lists what is unserved (#1079, 2026-11-21)

**Why missed:** The Long Defeat's Phase 4 plan puts the `lord_falls` arm key in one slice and the blow that fells the lord two slices later. The first slice shipped the flag, the option, the report field and the judge's echo check, each with tests, and nothing read the effect. A run armed with the flag fell nobody and the judge passed it. The same cause was already in the Phase 2 and Phase 3 RCAs and in the plan's read-first list, which is a reminder, not a check.

**Prevent:** when a pure slice hands out an effect ahead of its consumer, a test lists every unserved effect by name with the slice that will serve it, and fails both when an unlisted effect has no reader and when a listed one gains one. What an unserved effect would deliver stays off sale behind the same list, and a tool that arms a test option refuses it while the option's effect is on the list. A judge that checks an armed option also checks that the option did something, not only that the report echoes it.

**Source:** [rca-long-defeat-phase4-2026-11-06.md](../rca-long-defeat-phase4-2026-11-06.md) row 15 (Tooling lens and Data flow lens); the gate is `LongDefeatEffectsServedTests`.
### A test table whose numbers share a pattern proves the rule only for that pattern (#1529, 2026-11-22)

**Why missed:** the small wager rule of the wave fight kept the first wave's smallest stake only while it was below a quarter of the current wave's limit. Its tests used the shipped table and a three-row table, and in both each limit is double the one before, so that quarter was always the higher number and the tests passed. With the shipped limits, a table minimum of 200 and a tournament bet cap of 600, wave one asked at least 250 and wave two at least 300: a player who entered with 250 denars and won could be refused the next wave. Two reviews rejected two versions of the formula, because each fix answered the example in the finding and not the property behind it.

**Prevent:** when a review rejects a formula a second time, write down the property it must keep (here: the smallest wager on offer is never above the first wave's), then test that property over a grid of inputs that breaks each pattern the fixed examples share: limits that grow by less than double, a minimum above the quarter, an outside cap that binds. Then run mutants of the rule against the tests. A mutant that survives names a missing test or a condition that does nothing; here it was a bound the other conditions already implied, and the bound came out.

**Source:** Codex re-review and Data flow lens of 2026-11-22 (P2); `StakeOptions.For`; `WaveRunTests.StakeChoices_OverAGridOfTables_TheSmallestWagerNeverRisesAboveTheFirstWaves`.

### A count named for what it suggests is read at the line that makes it (gate rule, 2026-11-22)

To stop a false fail at Minas Tirith, the `gate-attacked` check was to excuse attackers behind a gate once attackers were "on the walls", and the state line's `high` count was taken for that. The count is a height test (`z >= highest wall segment less 3 m`). At Helm's Deep the gate stands 13.8 m above that line, so a man in the doorway is high, and the rule would have turned every real doorway fail there into a skip. Two lenses found it before the commit; no unit test could, because the fake field has no geometry. Rule: before a rule leans on a value, open the line that computes it, and check the rule against every shipped fortress with that scene's numbers; when a fake cannot hold the fact (a height against a scene), put the fact in a boot log line and name the game run that reads it. Evidence: [rca-ld-gate-walls-2026-11-22.md](../rca-ld-gate-walls-2026-11-22.md).
### Two features that each move a body between books must be tested together (wave check after a take-over, 2026-11-22)

The story attack (#1409) made the player's team the wave, with the rule that the player's own body is never a wave kill. Phase 4 of The Long Defeat (#1079) gave the unattended bot a take-over of a soldier. Each was tested on its own side: the attack with no take-over, the take-over in a defence, where the taken soldier is a defender. Together a taken soldier is a wave soldier that leaves the kill and fell books, and the first lost attack with a fall read `kills=345 felled=4 ... count=350` and failed (run 20261122-093421). The #1409 manifest already named the false line for a person's take-over, as a note and not as a defect. Rule: when a change moves an agent from one role to another (a take-over, a hand-back, a rise), list every book that counts by role and test the move in each mode that hosts it, attack and defence; a "known false line" in a manifest is a defect with a date, so file it. Evidence: the tests `InAnAttack_*` in `LongDefeatDirectorLordTests.cs`, and docs/features/long-defeat.md, changelog of 2026-11-22.

### Run the tests that read the data file you edit, in every language, before the review (#1690, 2026-12-02)

**Why missed:** a change gave the Uruk races a row in `troop_roles.json`. Before the review the author ran the C# tests of that table and `tools/data_gates.py`, and both were green. `tools/tests/test_troop_roles.py` reads the same table and was red: it asserted that the Uruk breeds have no race row, which stood for "no Uruk fears the sun" while the rows had one use. The gate for the table ran the generator's check, which has no rule about the content of a race row. The first version of the new gate then ran one of the three Python modules that read the table.

**Prevent:** after an edit of a data file, list every test that names it (`git grep -l <file name or its loader> -- TAOM.Tests tools/tests`) and run them, the Python ones too. When a gate covers a file by a check alone, add the module of tests that holds the rules between files as its own row in `tools/data_gates.py`. When a test asserts that something is absent, ask which rule the absence stands for, and assert that rule.

**Source:** [rca-role-effects-morale-2026-12-02.md](../rca-role-effects-morale-2026-12-02.md) F1; the gate row `troop-roles-tests`.

### Prove a control off by the line it writes (#1690, 2026-12-02)

**Why missed:** the A/B of a battle effect had two wrong controls on one day. The documents named the player's option, set to off, and a trial run reads that option as on. The first series took the effect rows out of the data and left a second block that held the gate open. Both times the author checked that the switch was set, and nobody read what the game made of it. The logs had the answer: the "off" side wrote `reason=no-hits`, where a closed gate writes `reason=effects-off`. The wrong series also showed 18 slow frames against 3, which a clean series did not show again.

**Prevent:** before an A/B, write down the one log line that each side must produce, and let the runner stop when a run's log does not have it. Put the state of the side into the line of the result (`effects=on` or `effects=off`), so that a later reader needs no knowledge of the switch. Start the series with one run of the "off" side and read its line first.

**Source:** [rca-role-effects-control-2026-12-02.md](../rca-role-effects-control-2026-12-02.md) F1 and F2; a repeat of "An A/B instrument is wired and tested in the OFF arm first", now held by `ThousandTrialRulesTests.TheLine_SaysWhetherTheEffectsWereOn_SoAControlThatWasNoneIsSeen`.

### Before you change the pace of a battle, list every clock that its systems read (#1678, 2026-12-03)

**Why missed:** fast duels ran at about five times the clock, and the proof against battles in real time was good on four pairs. The waits and cooldowns of the creature behaviour trees read `DateTime.UtcNow`, so an elephant, a warg, a troll or a foot dwarf had about a fifth of its attacks for each second of a fast battle. One proof pair did have such troops: the riders pair was 30 dwarfs on 30 war rams, with both wall-clock trees attached, and the numbers that the proof compared (margin of kills, shares of blows, damage of a blow, length) could not show the fault. The wall clock was also documented as intended, which made it look like a decision and not like a limit.

**Prevent:** a change of pace (a fixed step, fast-forward, slow motion, a pause) starts with a search for every reader of another clock in the systems that act in the battle (`DateTime`, `Stopwatch`, `Environment.TickCount`, `Time.ApplicationTime`). Each hit is moved to mission time, or it is written down as a limit with the troops that it touches. The proof then compares, for each system with timers, a number of that system itself (its attacks for each mission second), because a pair that holds the system proves nothing when the compared numbers are other ones. For creature trees nothing holds this yet: #1708 adds `CreatureTreeClockTests.CreatureTreeCode_NeverReadsAWallClock`, and until it lands the test that exists, `CreatureTreeCode_NeverReadsDateTimeNow`, asks for the wall clock.

**Source:** [rca-duel-list-2026-12-03.md](../rca-duel-list-2026-12-03.md) F1; a repeat of [rca-fords-of-war-2026-10-31.md](../rca-fords-of-war-2026-10-31.md) L2.

### When one process serves many items, carry the once-for-a-process faults to every later item (#1678, 2026-12-03)

**Why missed:** a runner that judged one battle for each game start was extended to 20 battles for each start. It cut the log at each battle and judged each part alone. A crash block, a patch that failed to apply and the thread guard's line are written once for a process, so a fault in battle 1 left battles 2 to 20 recorded as good. The tests cut logs in which every line repeats.

**Prevent:** when a tool changes from one item for each process to many, list the evidence that the process writes once (throttled reports, start-up stamps, patch results, caches, a data file that a `Lazy` loader reads once) and give it to the judgement of every later item. Tie each text to the C# line that writes it, so a reworded line fails a test. Test it with the fault in the first, a middle and the last item: the first refuses all of them, the last leaves the earlier ones good.

**Source:** [rca-duel-list-2026-12-03.md](../rca-duel-list-2026-12-03.md) F2; `battle_text` in `tools/run_troop_duels.py`.

### A test battle without beasts among many soldiers does not prove that TAOM's tick is small (#1717, 2026-12-03)

**Why missed:** two sides of a performance debate took over the sentence "TAOM's own battle code is 0.4 ms a frame". It was measured in battles of 1,000 to 1,850 soldiers on a desktop, and no beast stood in them: the steps `roles_thousand` and `roles_full` field none, and the one run of that day with wargs (99 wargs against 99 spiders) held about 200 fighters. A player's log of 20 battles (v1.5.7, TAOM v2.0.42, 1,000 to 2,032 soldiers and mounts) gave another number: the managed mission tick took 7.3 ms of a 19.7 ms frame with 184 wargs and about 1 ms with none, and followed wargs times soldiers with a correlation of 0.89. The cause was plain in the code: each ridden warg runs its tree in every frame, and one decorator listed every agent of 49 cells to answer yes or no. A review of 2026-09-24 had named the scan and left it with "measure first", and the battle that could have measured it had no wargs in it.

**Prevent:** before a test battle stands as proof that a mechanic is cheap, write down what its cost is a product of (creatures times soldiers, hits times targets) and check that the battle holds each factor at the size players reach. Read a player's log when one exists. Quote a number from a battle that lacks a factor with that limit beside it. The battle for creature trees is `python tools/run_command_trial.py --steps warg_full`: 180 wargs among 1,761 soldiers, the tick profiler in its full mode, and one window line every 5 s with the live wargs and the bites.

**Source:** issue #1717; [warg-combat.md](../../features/warg-combat.md) "The warg battle of the command trial" and "The three scans of a ridden warg".

### A new lever gets its own question in the gate, and the old question is asked with that lever off (#1688, 2026-12-03)

`siege_clock.py --check` scored the day on which a siege ends. The wall lever made the storm end sieges that the food would let last, so a food value that was far too low still passed. After the food got its own question, the next levers had the same hole: a camp of 5 times the defenders and the wall hits were not judged, and a caution that never falls passed.

**Why missed:** the first fix answered the one case that the review named. A test of the shipped values stays green while a bad value of a new lever still meets the old questions.

**Prevent:** for each lever, write down the result that it has to move, and fail the gate when that result is too early and when it is too late (`STRONG_CAMPS`, `check_walls`). Ask each older question again with the new lever off (`food_end_day`). Choose the statistic for the question: a median for "how does the map feel", the slowest case for "does anything outlast this limit" (`slowest_day`).

**Source:** [rca-siege-storm-2026-12-03.md](../rca-siege-storm-2026-12-03.md) F1, F4 and F5.

### A shared budget is tested per consumer, not as a total (range arcs, 2026-11-30)
`MarshalRangeArcs` handed the full 640 dashes to every selected company and cut the sum, so with two 882 m bows the second arc lost its end and a third got none. `Refresh_ManyCompanies_ShareTheDashBudget` passed throughout, because it asserted only that the total equalled 640. Each company now gets `640 / ranged` and `MissileRangeRules.FitScale` widens its dash and gap until the whole arc fits that share.
- **Why missed:** the test used one range (400 m) at which the total filled the budget, and it counted dashes, never whose dashes they were.
- **Prevent:** a test of a shared cap checks every consumer's result (here: each arc reaches both ends) at a size that overflows the cap, with one consumer, a few and the most the game allows, and a consumer that joins or leaves. `MarshalRangeArcsTests.Refresh_EveryRangedCompany_GetsItsWholeArc_WithinItsShareOfTheBudget` does this for 1, 2, 4 and 8 companies at 500 m and 882 m.
- **Source:** Marshal's Word review, item 4-8, 2026-11-30.

### A hysteresis rule needs the switch, not only the stay (stances, 2026-11-30)
Ride to Ruin and Keep Watch kept a target that had gone out of reach as long as any other enemy was near (Ride to Ruin) or sent the company back to its point (Keep Watch), so the charge still named the far company. The stay was pinned by `March_TargetFarButAnotherInReach_StaysEngagedWithNoTimer`, which checked the state and the timer but not the target.
- **Why missed:** the test asserted that nothing changed, so it passed with the wrong target in place.
- **Prevent:** a test of "keeps X" names X in its assertion, and a rule that picks between two candidates is tested for the switch, for the case that must not switch (the old target still inside the margin) and for a run of passes with two candidates near the edge that shows no flipping. `MarshalStanceRulesTests` has all three for both stances.
- **Source:** Marshal's Word review, item 4-12, 2026-11-30.

### A new random draw in a generated fixture moves every later case: give each rule a fixed case and an assertion that only it can pass (#1688, 2026-12-03)
`ladder_parity.py` draws its cases from one seeded stream. Two new draws for attack cases reshuffled every defence case after them. The only cases of a castle relief that the limit refuses fell out (a test said so), and so did every case under `relief_min_odds` (no test said so): the assertion "a hopeless relief asks nothing" looked for any case with a score of 0 and no engine question, and the new rule makes eight of those.
- **Why missed:** the assertion described the result that the old rule gave, and not the state in which it applies. A second rule with the same result then satisfies it.
- **Prevent:** a rule that the shared cases must hold gets a fixed case next to the random ones (`weak_relief` in `build_case`), and its assertion names the inputs of the rule (the move, the strength against the limit) as well as the result. After a change of the draws, set each weight to another value once: the fixture must change for each of them.
- **Source:** tooling lens of the review "who may join a castle siege", [review log](../REVIEW-LOG.md), 2026-12-03.

### A re-run of the worst cases takes its "before" numbers from every earlier row of those cases, never from the list that picked them (#1678, 2026-12-04)
Four Uruk-hai pairs of the duel simulator were picked from a list of the worst residuals, and the comparison took its "before" column from that same list. It gave 20.6 men RMS before #1727 and 15.0 after, and the first #1678 comment of 2026-12-04 read that as a fall. With every role set of the four pairs the "before" figure is 15.8 men: no change.
- **Why missed:** the list that chose the pairs was also the source of their old numbers, so the old numbers were the extreme ones (regression to the mean), and its top-N cut dropped the milder rows of the same pairs.
- **Prevent:** when a re-run checks cases chosen for being extreme, take the "before" numbers from an uncut query of those cases (all rows, no top-N), and say in the result that the cases were chosen as the worst.
- **Source:** the #1678 comment of 2026-12-04, corrected within the hour; `band_worst.py` in the band scripts that `docs/features/troop-duel-calculator.md` names.

### A check that reads its soldiers at the gate's first tick never sees a battle's soldiers: count a check's results across sessions before calling it owed (#1680, 2026-12-04)
The #1680 range check read a longbowman's range only in `RefreshMarksmen`, which runs once, when the Troop Roles gate opens at a mission's first tick. A Custom Battle has no agent then (`BattlePlayable agents=0`, the spawns follow), so all 105 range lines of 30 sessions skipped with `reason=none`, and the issue sat closed with the check owed for three days of duel runs that had longbowmen in them.
- **Why missed:** the design read the soldiers "already on the field" at the gate, and the feature doc listed "whether soldiers stand with a bow in hand at the first mission tick" as UNVERIFIED without a run to settle it. Each run's verdict was NOT REACHED, which reads like "no longbowman in this battle", not "this check cannot pass".
- **Prevent:** before a check goes in a manifest, name the spawn or event that puts its subject in reach and the tick that reads it, and order them in a log of one real run. When a check has stayed NOT REACHED through runs that held its subject, count its results across every session (`grep -h "id=<check>" taom_debug_*.log | sort | uniq -c`) before the next run: one skip reason on every line is a defect of the check.
- **Source:** the #1680 fix of 2026-12-04 (`RangeProbeQueue`, `RangeProbeRunner`), [troop-roles.md](../../features/troop-roles.md) "The check line".

### A scenario of one choice passes a flip: score the next choice after the move too (#1688, 2026-12-04)
The weak town camp held by `WeakCampFactor` 0.65 stayed at 0.33 to 0.50 of the score that started the same siege. It left for any option between the two, and the town then won the next choice again: in a 200-day campaign 74 of 131 town sieges were lifted within hours and started again. Scenario y ("a standing weak camp leaves for a besieged own fort") passed, because it judged only the leave.
- **Why missed:** the lesson "A hysteresis rule needs the switch, not only the stay" (2026-11-30) was not applied to the simulator: each of its 26 scenarios was one choice, and none moved the army and asked again.
- **Prevent:** a rule that makes a party leave a target gets a case of the next choice: the same party at the same place, the old target free again, must not pick it back (simulator scenario `aa`). A score built from two places (a start and a stay) gets a test that the stay is never below the start for every input that scales either side, a player setting included (`WeakCampHoldTerm_DefaultConfig_StandingWeakCampHoldsTheScoreThatStartedIt`).
- **Source:** [RCA](../rca-weak-camp-flip-2026-12-04.md); campaign B3 on the [review page](../garrison-siege-ai-2026-12-02.md).

### A test of one early return passes on an earlier return with the same result: assert what the earlier return needs (#1740, 2026-12-04)
`HoldBlock_NothingToHold_ReturnsTheVerdictBeforeItReadsTheAgents` gave a detached man of a shield-wall culture a crushing verdict and asserted that `HoldBlock` returned it. The test runtime had no mission conditions, so `TroopRoleResolver.AddConditionals` returned early, the man had no dynamic `holdBlock` rule, and the `!traits.CanHoldBlock` return fired before the detached branch. The new `HoldDetached` count showed it: 0 where the test expected 1.
- **Why missed:** the assert read only the verdict, and both returns give the same verdict.
- **Prevent:** when a test aims at one of several returns with the same result, assert the state that makes the earlier returns pass by (here `CanHoldBlock` true), or count which return fired. A runtime that must see dynamic rules needs `SetConditions`.
- **Source:** the #1740 reason line of 2026-12-04, `HoldBlockAndFrenzyTests`.

### A scripted run proves the actions it makes, so list the player's actions first (#1721, 2026-12-03)

**Why missed:** four watched matches of The Board Is Set passed with "no difference between the rules and the soldiers", and one of them was played by the player's own clicks. In the muster a player moves a squad to another hex, and its soldiers then stayed on the old one: `BoardStageAdapter.Place` asked each soldier whether he stands on his place before it gave him the new place. No run had ever moved a squad there, and the comparison of the rules with the field starts after the muster. A blind review of the code found it; a person would have found it in his first minute.

**Prevent:** before a run stands in for a player, write down every action the player has (each button, each key, each kind of click, in each phase) and give each one a step in the script with its own check in the log. An action with no step is owed, and the report names it. When a check compares two states, ask in which phases it never runs.

**Source:** Codex review of 2026-12-03, finding 2, in [the debate page](../the-board-is-set-debate-2026-12-03.md); `BoardHandPlayer`, whose log line `[BoardIsSet][Hand]` now states where the moved soldiers stand.

### A picture for the public takes its facts from the data, not from memory (#1721, 2026-12-03)

**Why missed:** eleven frames for a video were made in half an hour from what the author remembered of the mode. Seven had a wrong fact: the sources of the battle effects (wrong for four, incomplete for three), the prices of five of six squads, a match length that nobody had measured, odds that were invented, and an effect on the screen that no plan had. They had been recorded once before another session asked what on them was still true. Every one of those facts had a source that one command could read: the role table, a game log, `BoardPaceTests`, `BoardForecast`.

**Prevent:** write the source beside each number and each name while the picture is made, and take a figure that no source gives off the picture. A number that shows how the game works is computed with the game's own code. State on the page what is built and what is planned, and check that list against the code on the day of the recording.

**Source:** the frames of 14:10 and 15:20 in the folder of the video; the corrections are in the feature's work log of 2026-12-03.

### A paired comparison needs a paired noise term: the spread of the raw baseline counts drift as noise (#1745, 2026-12-04)
The far_cost step compared each arm window with the mean of the baseline windows on both sides, which cancels a slow rise over the battle. Its verdict then judged that delta against the standard deviation of all baseline windows, which keeps the rise. In the first real run the baseline rose from 12 to 31 ms while the soldiers settled, the whole-run spread came out at 7.85 ms against a window-to-window noise of 1.45 ms, and every frame-time verdict read "no difference". The first fix took residuals over the baseline windows in list order, so a missing window put the rise back; the blind review found it.
- **Why missed:** the design assumed a still field (AI paused, camera fixed), and every test used a flat or alternating baseline, so both noise terms gave the same answer. No test had a baseline that moved.
- **Prevent:** when a delta is paired to cancel drift, compute its noise with the same pairing and the same lookup by position, so a gap drops the pair instead of widening it, and test it with a baseline that rises.
- **Source:** #1745; far_cost run 20261204-134350 (#1718); the Codex blind review of the Gemini diff, finding 1.

### A game run for an owed check counts only on a committed build (#1738, 2026-12-04)

**Why missed:** five duel battles ran to settle #1738, #1739 and #1740 on a tree with an uncommitted driver change (the Shield Wall order of `roles_duel`). The log held all three pass lines, but `ingame_verdict.py` read the `[BuildStamp]` `296ceab65.dirty` and reported each check NOT REACHED, because no manifest sets `allow_dirty`. The run took the whole PC and a place in a game queue that three sessions shared, and it must run again on the committed tree.

**Prevent:** when a run must settle a manifest, commit the change under test first (after its review gate), build from that commit, and only then claim the game. Run a dirty tree only for evidence a person reads, and say so in the report.

**Source:** command-trial run `20261204-140230`; `tools/ingame_verdict.py`, the `allow_dirty` key.

### A test run in one checkout blocks the deploy of another (#1743, 2026-12-04)

**Why missed:** a full C# suite ran from one worktree while the next session in the game queue started its `build.ps1`. The deploy failed: the suite's test host (`testhost.net472.exe`) held `Bannerlord.ButterLib.dll` in `Modules/TAOM.Dependencies`, a folder that every checkout's build writes. One loader is `MapWarmupListGateTests`, which calls `Assembly.LoadFrom` on the DLLs there, and a loaded file stays locked until the test host ends. The known note named only a running Bannerlord as the holder of that lock.

**Prevent:** a session that hands the game to the next one in a queue says whether a test run of its own is still in work and when it ends. A session about to deploy checks for a test host first, and waits for it.

**Source:** the deploy failure that the #1743 session reported on 2026-12-04 at about 20:09 UTC (the test host of the duel-wall verify).

### The game claim does not keep the CPU free for a timed run (#1103, 2026-12-05)

**Why missed:** PERF slot 14 held the game claim and waited for a quiet CPU before each battle, yet 2 of 12 timed battles were spoiled after they started: another session's simulation pool (32 workers, 05:04 local) and a full C# and tools suite run (05:12 to 05:14) doubled the main-thread frame time from that second on. The claim covers the game, not the CPU, and a check before the battle cannot see a job that starts during it. A first guard with an absolute limit (other load over 20 %) failed too: the steady load of the other sessions on this PC is 20 to 30 %, so it voided a clean run.

**Prevent:** a timed A/B game run samples the CPU load of all other processes during each battle, judges it against the load just before the battle (void when it stays 12 points over that for 15 s), and runs a void battle again. It also checks each run's frame windows for a step. Before a long timed slot, tell the sessions that run builds, suites or pools.

**Source:** PERF slot 14 runs `20261205-050301` and `20261205-051305` (void) and `20261205-052432` (re-judged clean); #1103 comment 7437410093.

- **Acts:** advisory: the guard is in PERF's own slot scripts, not in a repo tool, so no other timed run gets it. `tools/run_command_trial.py` recording the load of other processes beside its `[MissionPerf]` windows, and failing a run past the limit, would make it act.
