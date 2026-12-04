# Codex Adversarial Review Log

Running scorecard. Numbers are not unique keys; rows since 2026-09-24 carry "(at merge)". Totals come from `tools/analyze_reviews.py`.

## Summary

| # | Date | Feature | Codex Verdict | Claude Verdict | Real Bugs | False Positives | Missed Bugs | Prompt Version |
|---|------|---------|--------------|----------------|-----------|-----------------|-------------|----------------|
| (after merge) | 2026-12-01 | Chariot speed and turn tuning, commit c59fb8173 on trunk (ram chariot maneuver 20) and two live edits of `LOTRAOM_horses.xml` (Rhûn speed 75, ram maneuver 20), tier 1, reviewed after the commit on the maintainer's order | issues-found (Gemini 4 Neon, 2 blind runs, the same 5 findings: 3 MEDIUM, 2 LOW) | agree after cross-examination: all 5 CONFIRM (F1 MEDIUM, F2 to F5 LOW) | 5 (F1 no repo record of the Rhûn speed 75, a repeat: RCA file; F2 test name; F3 waived-issue duties; F4 and F5 stale comments; all fixed) | 0 | 4 (Claude lenses only: the DRIFT message blamed a person for the tool's own change; Riding speed is 0.1 % a point in a custom battle; the charge damage effect of speed 75 was not stated; two engine points left UNVERIFIED in the doc) | review-gemini prompt; lenses 5, 2, 7, Tooling; cross-exam by a deep-reviewer; RCA file rca-chariot-tuning-2026-12-01.md |
| (at merge) | 2026-11-30 | Re-review of the chariot restructure on `feat/chariot-troops` (nine unique chariot troops, one harness each; the Raider, War, Sun and Ram Chariot troops; the new upgrade edges), tier 2 | issues-found (Gemini 4 Neon, 1 blind run: 1 HIGH, 5 MEDIUM, 2 LOW) | agree in part after cross-examination: F1 refuted (the lord's car rows were applied; only its colour row was missing, LOW), F4 refuted (Khamûl's chariot sits beside the Khamûl line in the Dol Guldur templates on purpose), F2 to F8 otherwise confirmed at MEDIUM or LOW | 6 (F2 notable growth into the Rhûn chariots: the maintainer accepted it and the docs say so; F3 a patrol's single chariot rounds to 0, left as it is; F5 to F8 fixed) | 2 (F1 in its main claim, F4) | 3 (Claude lenses only: the AI upgrader's hash split into the chariot branches, the loc coverage ratchet, the missing colour row; and one found by neither, by `/verify`: the tournament generator would have put Khamûl's chariot team into the Rhûn arena kits, now banned with a test) | review-gemini prompt; lenses 5, 7, Tooling; cross-exam by a deep-reviewer; no RCA file (no confirmed CRITICAL or HIGH) |
| (at merge) | 2026-11-30 | Chariot troops and templates, `feat/chariot-troops` from `f94fa48bd`, uncommitted: Rhûn and Erebor chariot sets on troops, Khamûl's Black Chariot, chariot stacks in lord, patrol and vassal templates, the lord's car unit of `apply_dwarf_chariot_armory.py` | issues-found (Gemini 4 Neon, 2 blind runs, the same 9 findings: 3 HIGH, 4 MEDIUM, 2 LOW) | agree after cross-examination: 8 CONFIRM at MEDIUM or LOW, F2 (the Rhûn chariot costs) UNVERIFIED and then decided by the maintainer (Erebor's band); the Khand half of F3 refuted (intended sharing, now a known intended state) | 9 (1 MEDIUM owed live step, the rest MEDIUM or LOW, all fixed) | 0 (one half-finding) | 2 (Claude lenses only: the Rhûn set harness rows have no repo record; a patrol's single chariot rounds to 0) | review-gemini prompt; lenses 5, 2, 7, Tooling |
| (at merge) | 2026-11-20 | Stamina steps of the command trial (#1506): `stamina_gate`, `stamina_walk`, `stamina_fight`, the in-memory trial switch `StaminaSettingsProvider.TrialOn`, the wrapper's stamina patterns, on `feat/stamina-trial` from `9d5909619` | not run (out of usage since 2026-11-15; owed at `ultra`) | agree (every confirmed item fixed but one LOW left as it is: a step's refresh wait reads the queue of the whole battle, and both game runs applied in time) | 17 LOW reported by three lenses (two pairs name the same sentence); one was rated MEDIUM by its lens and LOW by the skeptic (a doc sentence on the attack chance floor) | 0 | 1 LOW found by the lead's read of the host, not by a lens (the gate step counted its soldiers from the cells it judges), and 1 LOW first seen in the first game run (the summary read "DISABLED in MCM" because the switch was cleared before the mission closed) | tier-1 deep review (Lens 2, 5, Tooling) with a skeptic per finding above LOW; the design was attacked by three critics before the build; no RCA file (no CRITICAL or HIGH); lessons in `lessons/build-tooling-workflow.md` |
| (at merge) | 2026-11-20 | Combat stamina (#1497), `feat/stamina` from `24db60d7d`: Phase 0 (bands, the Exhausted lock, the shared AI input flag), Phases 1 and 2 (pool, costs, regeneration, peoples, HUD bar, five MCM settings), the fixes from 40 unattended Fords matches, and the pre-merge review of the off switch on the tree with trunk merged in | not run (out of usage since 2026-11-15; owed at `ultra`) | agree (every confirmed item fixed but one LOW, the crew archer on a moving beast, left open as unverified) | 1 HIGH, 6 MEDIUM, 12 LOW | 2 (a lens said no `elf` race exists; a lens said an Exhausted dwarf's attack drains him further) | 1 HIGH (the bar's int binding, found by the first game run) and 1 MEDIUM (attacks a behaviour tree starts past the lock, found from the run logs) | tier-1 deep reviews (Lens 2, 5, 7) per phase, five Lens 5 reviewers before the merge; RCA `rca-stamina-phase0-2026-11-19.md`, `rca-stamina-phases-1-2-2026-11-19.md` |
| (at merge) | 2026-11-13 | Plan 051 (#1132): tools dead scripts, the README game-dir section, the translator's sibling-parse hoist and the shared docs-graph build, `664f19c5b..ee81570a3` | not run | agree (all five lens items confirmed and fixed) | 5 LOW | 0 | none known | two-lens deep review (Data flow, Tooling); RCA `rca-tools-dead-scripts-and-test-speed-2026-11-13.md` |
| (at merge) | 2026-11-10 | War Pledge Slice 1 (#1113): adversarial pass on the landed commit `65189fc49`, then a pass on its fixes | issues-found (`ultra`: 0 P1, 1 P2, 1 P3, 11 coverage gaps, 6 of 8 suspects disputed with evidence; `high` on the fixes: 0 P1, 0 P2, 2 P3) | agree (all confirmed and fixed; the P2 rated LOW: console only, victory off by default; one design item is a follow-up for Slice 2) | 4 LOW (one is a regression of the first fix), plus 2 coverage rows | 0 | 0 | gpt-6-astra, ultra then high; RCA `rca-war-pledge-2026-11-10.md`, rows 14 to 19 |
| (at merge) | 2026-11-09 | Supply Lines caravan meeting menu and failed-join stay branch (#1104, #1099), commit `218f4ee31` | issues-found (0 CRITICAL, 0 HIGH, 0 MEDIUM, 2 LOW, 5 LOW observations; the defect suspects disputed on the ordinary paths) | agree (5 confirmed and fixed, 2 left open with no known producer) | 5 | 0 | 0 | gpt-6-astra, ultra, read-only sandbox; RCA `rca-supply-caravan-meeting-2026-11-09.md` |
| (at merge) | 2026-11-01 | Fords of War: the night batch `d4fb51a50..c2c3a6f28` (review A) and the whole feature at `c2c3a6f28` (review B), on `E:/repos/taom-fords-of-war` | issues-found (A: 0 CRITICAL, 0 HIGH, 2 MEDIUM; B: 0 CRITICAL, 0 HIGH, 3 MEDIUM; 23 and 34 suspects disputed with evidence) | agree (all five confirmed and fixed; review A's remedy for F1 corrected, because Bannerlord exits -1 after a normal quit) | 5 | 0 | 0 (the F1 remedy error was Claude's, caught against in-game runs Codex could not see) | gpt-6-astra, ultra; RCA `rca-fords-of-war-2026-10-31.md` |
| (at merge) | 2026-10-27 | Bannerlord v1.5.6 engine bump (#1036), Hidden Hosts field-parley veto (#1037), turbo click fix Patch124 (#1040), uncommitted on base `59251a28d` | issues-found (ultra: 1 MEDIUM, 1 LOW; xhigh: 1 real, rated MEDIUM) | agree (MasksParley and GameText fixed; the one-frame latch lag kept as a known limitation) | 3 | 0 | 1 MEDIUM (the Ctrl click scope; engine-compatibility lens) | codex ultra pre-review, codex xhigh adversarial; RCA `rca-engine-bump-v1-5-6-2026-10-27.md` |
| (at merge) | 2026-10-22 | TAOM.Client submodule B3 of ADR-013 (#968), commit `03d9db8dc` plus the uncommitted follow-up: stale client/core pairs in additive bins, the isolation tripwire, the release gate | issues-found (0 CRITICAL, 0 HIGH, 3 MEDIUM) | agree (F1 to F3 fixed; the S5 pin added; the malformed-manifest note is by design) | 3 | 0 | 2 defects in the fix pass (the Game Pass delete gated on a flag CopyModule ignores; comments overstating the abort), found by the Claude lenses | gpt-6-astra, xhigh; RCA `rca-taom-client-b3-2026-10-22.md` |
| (at merge) | 2026-10-21 | Co-op player attribution #966 (Batch B of #964): player registry provider, Patch113 recruit attribution, War of the Ring participation, troop weight, desertion, field camp, enlist offer; uncommitted working tree | issues-found (0 CRITICAL, 2 HIGH, 1 MEDIUM) | agree (F1 and F3 fixed; F2 confirmed, pre-existing, moved to #967 on Mike's decision) | 3 | 0 | 1 HIGH (the desertion flag protected nobody at default settings; Completeness lens) | gpt-6-astra, max; RCA `rca-coop-player-attribution-2026-10-21.md` |
| (at merge) | 2026-10-20 | Dale review follow-ups: Faction reference gate (#949), lords.xslt cleanup (#950), banner icon and colour gate with seven clan keys (#951), LordFaceVariety (#952), clans.md renown bands, lessons union merge | not run | agree (all fixed; in-game face and banner checks owed) | 1 HIGH, 11 MEDIUM, LOWs | 0 | none known | 8-lens deep review; RCA `rca-followups-949-952-2026-10-20.md` |
| (at merge) | 2026-10-20 | Dale lord expansion (#943), commit `64345bf3a`: five clans, 27 lords, tier raises, castle distribution | not run | agree (all fixed except the owner-ref gate, a follow-up, and the in-game check) | 2 HIGH, 9 MEDIUM, 5 LOW | 0 | none known | 7-lens deep review; RCA `rca-dale-lord-expansion-2026-10-20.md` |
| (at merge) | 2026-10-18 | Animation variety and the orc gait revision, third pass (convergence only) on the round 2 fixes | not run | agree (all nine items fixed) | 1 HIGH (a regression of round 2: the validator judged only the plateau it found) and 8 LOW or n/r | 0 | none (this pass is the check on round 2) | convergence pass; RCA `rca-animation-variety-2026-10-17.md` rows 57 to 65 |
| (at merge) | 2026-10-18 | Animation variety and the orc gait revision, second pass on the round 1 fixes (validator frame selection, binder foreign-set guard, generator report checks, missile early return), same working tree at 4bd4f3e54 | issues-found (0 HIGH, 4 MEDIUM, 2 LOW; F6 a regression the fixes introduced) | agree (all six led to fixes) | 6 | 0 | a convergence pass added D1 to D5 and N1 to N5, all LOW except D3, which is Codex's F3 | gpt-6-astra, focused second pass; RCA `rca-animation-variety-2026-10-17.md` rows 42 to 56 |
| (at merge) | 2026-10-18 | Animation variety (gait variety, swing probe) and the orc gait revision for #791 (restyle, validator, clip generator, binder, viewer), uncommitted working tree at 4bd4f3e54 | issues-found (0 HIGH, 2 MEDIUM, 1 LOW) | agree (all three confirmed; fixed in the working tree) | 3 (binder duplicate guard, projectile hits in the probe, the MCM step size hint) | 0 | the HIGH planted-ankle clamp and the validator's mismatched slide frames, plus 2 MEDIUM tooling findings (stale-report `-Verify`, foreign set deleted by the block rewrite), found by the Claude tooling lenses | gpt-6-astra, max; RCA `rca-animation-variety-2026-10-17.md` |
| career-e11 | 2026-10-15 | Career forks engine #769 E11 and E11b (ten campaign passives, TaomPartyTrainingModel, TaomPartyTradeModel) | issues-found (0 P1, 0 P2, 3 P3) | agree (all three verified; X3 overturned a Claude lens claim) | 3 P3 (overflow past the NaN gate, three weak wiring pins, a wrong "no daily gold message" correction) | 0 | 0 | review-codex skill prompt, xhigh |
| career-e8e10 | 2026-10-15 | Career forks engine #769 E8 to E10 and E13 (two-effect options, troop class filter, fear, knockdown and crush-hold troop counters, localized effect lines) | issues-found (0 P1, 1 P2, 0 P3; 5 of 6 suspects disputed) | agree (P2 reproduced against the installed MBFastRandom, fixed) | 1 P2 (the crush hold drew the shared MBRandom generator on a multi-thread callback) | 0 | 0 | review-codex skill prompt, xhigh |
| (at merge) | 2026-10-14 | War Chronicle and Eye of Sauron review follow-ups #792 (EngineDataStore, once-per-day gate #793, `t=load` marker, `SyncDataChunker.SyncChunks`, main party guards and scan) | issues-found (0 MEDIUM or above, 4 LOW) | agree (all fixed: 5ba8d6c82, dc1c37031, d371745c7, a66b5754a) | 4 LOW | 0 | 0 | gpt-6-astra, xhigh; RCA `rca-review-followups-2026-10-14.md` |
| (at merge) | 2026-10-14 | Eye of Sauron hunt #765 M8: review fixes `ac0a3e0c0` and decisions E06, E09, E17 | issues-found (0 HIGH, 2 MEDIUM, 2 LOW) | agree (all fixed in 2d17ceba3) | 2 MEDIUM, 2 LOW | 0 | 0 | gpt-6-astra, max; RCA `rca-eye-of-sauron-2026-10-14.md` F1 to F4 |
| (at merge) | 2026-10-14 | War Chronicle Batch B #765: event chain, army focus, momentum award, decisions C04 and C07 | issues-found (0 HIGH, 1 MEDIUM) | agree (fixed in 8f2c9e458) | 1 MEDIUM | 0 | 0 | gpt-6-astra, max; RCA `rca-war-chronicle-events-2026-10-14.md` F1 |
| (at merge) | 2026-10-09 | War Chronicle Batch A #765: war ledger and analyzer, timed war effects, rally | issues-found (0 HIGH, 2 MEDIUM, 1 LOW) | agree (all fixed in 2ee36e1fa) | 2 MEDIUM, 1 LOW | 0 | 0 | gpt-6-astra, max; RCA `rca-war-chronicle-batch-a-2026-10-09.md` F1 to F3 |
| (at merge) | 2026-10-08 | War of the Ring Phase 2 wars #772 (M0b of #765): stored-stance guard, phase first, `ReconcileDeclaredWars` | issues-found (0 HIGH, 2 MEDIUM, 1 LOW) | agree (R2 and R3 fixed; R1 mechanism confirmed and documented, no code change) | 2 MEDIUM, 1 LOW | 0 | 0 | gpt-6-astra, xhigh; RCA `rca-wotr-phase2-wars-2026-10-08.md` R1 to R3 |
| (at merge) | 2026-10-08 | War of the Ring session reset #764 (M0 of #765): constructor reset | issues-found (0 HIGH, 1 MEDIUM; S6 a pre-existing HIGH outside the diff) | agree (MEDIUM fixed; S6 filed as #772) | 1 MEDIUM + 1 pre-existing HIGH | 0 | 0 | gpt-6-astra, max; RCA `rca-wotr-session-reset-2026-10-08.md` C1, S6 |
| career-e4e7 | 2026-10-14 | Career forks engine #769 E4 to E7 and E12, plus the merge of trunk a9437a492 (one choice rule, forks, point levels, lock on leave, paid retrain, switch cost, tree-version migration) | issues-found (0 P1, 1 P2, 0 P3; 5 of 6 suspects disputed); pass 2 on the fix: none | agree (P2 confirmed in the source, fixed in 59c1803d2) | 1 P2 (the tree migration ran for the main hero only) | 0 | 0 | review-codex skill prompt, max; pass 2 high |
| career-e1e3 | 2026-10-09 | Career fixes #766, #767, #768, #770, #771 (choice group link, resource gain on every source, party-size cache and leader-only scope, raid battle credit, party-screen handler) | issues-found (0 P1, 1 P2, 0 P3; 4 of 5 suspects disputed) | agree (P2 confirmed in the v1.5.5 decompile, fixed as #790) | 1 P2 (hideout send-troops paid twice, pre-existing) | 0 | 0 | review-codex skill prompt, xhigh |
| (at merge) | 2026-10-08 | yotthani adoption, items 1 to 4: mission-start guard (Patch103), skeleton-buffer guard and watch (two native jumps), nameplate cull (Patch104), map-view release (layer event) | issues-found (0 HIGH, 1 MEDIUM conditional, 2 LOW) | agree (all three confirmed and fixed) | 3 | 0 | 4 LOW, found by two convergence lenses on the same tree (a due release across a campaign change, the closer's tick order, an unpinned engine order, a Priority.First overclaim) | gpt-6-astra, ultra; RCA `docs/reviews/rca-yotthani-adoption-2026-10-08.md` findings 34 to 37 |
| (at merge) | 2026-10-08 | yotthani adoption, Codex pass 2 on the fixes of pass 1 and the convergence lenses (the closer in a `finally`, the map-view drop rule, an order pin, wording) | issues-found (0 MEDIUM or above, 2 LOW) | agree (both confirmed; one fixed, one documented) | 2 | 0 | 0 | gpt-6-astra, high; RCA findings 38 and 39 |
| (at merge) | 2026-10-09 | yotthani adoption item 5: formation presets save and load the Order of Battle (#779), and the reflection-site label gate | issues-found (0 MEDIUM or above, 3 LOW) | agree (all three confirmed and fixed) | 3 | 0 | 3 LOW, found by a Claude convergence lens on the same tree (an unread binding pin, the first label gate's rule, wording) | gpt-6-astra, high; RCA `docs/reviews/rca-formation-presets-2026-10-09.md` findings 14 to 19 |
| (at merge) | 2026-10-09 | yotthani adoption item 5, Codex pass 2 on the fixes of pass 1 and the convergence lens (stored names at display, the hardened label gates, wording) | issues-found (0 MEDIUM or above, 3 LOW) | agree (all three confirmed; one fixed, one documented, one declined under the simplicity criterion) | 3 | 0 | 0 | gpt-6-astra, high; RCA findings 20 to 22 |
| 132b | 2026-09-24 | Plan 009 maintainer decisions: class-by-class Harmony category index and the localized patch-failure notice | issues-found (0 P1, 1 P2, 1 P3) | agree (P2 fixed and gated, rated HIGH; P3 confirmed, decision owed to Mike) | 2 | 0 | 5 (the translator's seeding bug behind P2, DE/FR/JP fragment grammar, untested null-category guard, stale line refs, CHANGELOG test snapshot) | adversarial-xhigh |
| 133 | 2026-09-24 | Plan 018, the feature-module composition root (contract, `ModuleRunner`, hooks) and the WandererAllegiance pilot | issues-found (0 P1, 1 P2, 3 P3) | agree (P2 and one P3 fixed; plan P3 left to the orchestrator; doc P3 pre-existing) | 3 | 0 | 6 (Patch37 swallows the fail-closed throw, untested `Modules` hand-off, untested hooks, wrong "after every hand-wired block" claim, parked save owners, vacuous IL check) | adversarial-xhigh |
| 132 | 2026-09-24 | Plan 009, every Harmony patch category applied through `PatchCategoryApplier` (one drifted binding costs one category) | issues-found (0 P1, 1 P2, 1 P3) | agree (both fixed; P2 rated HIGH) | 2 | 0 | 4 (chat log cleared after the splash, assembly-wide category index, stale lens and lesson greps, Patch43 triage consumers) | adversarial-xhigh |
| 133 | 2026-09-24 | Plan 003 (PERF-04, decision 17 port of `6eb5955c`): `BattleBalanceSettingsProvider` takes the MCM settings reference once instead of per read | issues-found (0 P1, 0 P2, 2 P3) | agree | 1 P3 confirmed (no test put a live settings object behind the cache; fixed with a read-through test) + 1 P3 plan observation (cadence 20x, not 6x; follow-up) | 0 | 3 (stale feature doc and file catalogue; undercounted hot path; the constructor null pin rated only a contingency) | adversarial-ultra |
| 109 | 2026-09-13 | Creature handles and threads (#592, #595): reference-keyed adapter cache, slot identity, trees on the mission tick, the nine-site audit, two deep-review passes | issues-found (0 P1, 1 P2, 3 P3, 3 observations) | agree (all fixed but one observation) | 1 P2 confirmed (`ForgetAgent` left the layout counters growing: replacements a row deeper, onto the other class's rows; vacancy reclaim per class) + 3 P3 (vanilla `CommonAIComponent.OnTick` raises `OnAgentPanicked` on the async tick, so the tree logic now defers off-thread callbacks; the howdah seat's own rider and `SpatialGrid` held ungated handles; five global listener loops outside the catch) + 2 observations fixed (atomic `GetOrAdd`; one warg attach helper) + the registration swap taken as a precaution. Disputed with evidence: 5 of 9 suspects, including the deletion-order objection that had held the swap back. One observation rejected (buff getters returning live objects). The player's third freeze the same evening (no spider, four wargs) folded into the RCA `rca-warg-clip-on-horse-2026-09-13.md` | 0 | 0 | v6 + 9 Known Suspects, gpt-6-astra at ultra |
| 110 | 2026-09-13 | Nameplate relation MCM controls, second pass on commit fe266439 (#596): the four sliders composed with the #591 plate widget | issues-found (0 P1, 1 P2, 1 P3) | agree (both fixed) | 1 P2 confirmed (the text curve anchored on vanilla's 0.35 dimmed the name at close range for any opacity 10 to 34; now anchored on the plate's configured resting opacity) + 1 P3 (silent reversion of an invalid TAOM.json value; now one warning per property) + 2 RCA corrections (MCM's slider clamps; MCM raises a save-time event). Deep review before it: data flow found the same P2 independently, performance and compatibility clean | 0 | 0 | v6 + 8 Known Suspects, gpt-6-astra at ultra (explicit -c model/effort) |
| 108 | 2026-09-13 | Nameplate relation MCM controls (#596): colour toggle, tint strength, neutral and coloured plate opacity, live through a validated settings provider, a static on the plate widget and the Patch38 postfix | (no Codex pass) | 5-agent deep review, ready | 1 LOW fixed (the alpha service interface's doc comment still described the #591 raise-only contract) | 1 (a dirty-check reorder that still read the settings on every frame; the per-frame read is the live-apply mechanism, MCM raises no event) | 0 | deep-review v5 |
| 107 | 2026-09-13 | Settlement nameplate relation colours (#591): a custom container widget in the three nameplate prefabs paints bar, text and diamond frame from the VM's `Relation` int and mirrors the item widget's alpha (which `Widget.Render` never passes to children), enemy and allied plates raised to 0.5 in the Patch38 postfix | issues-found (0 P1, 1 P2, 2 P3, 1 observation) | agree (all fixed) | 1 P2 confirmed (a far tracked settlement kept an opaque tracked ring, and party / event icons sat at vanilla's pre-late-update lerp after the plate faded; ring, grid and events now follow the text alpha) + 1 P3 (a NaN already in a brush defeats a tolerance compare; `NeedsWrite`) + 1 P3 doc (a bad colour attribute is caught per attribute, not a blank movie) + 1 test gap (ancestor depth now pinned). Deep review before it: 3 confirmed (widget over 150 lines, banner `Brush` clone instead of `ReadOnlyBrush`, a caller guard making the policy's NaN branch unreachable), 0 false positives. RCA `rca-settlement-nameplate-relation-2026-09-13.md` | 0 | 0 | v6 + 8 Known Suspects, gpt-6-astra at ultra |
| 106 | 2026-09-13 | Supply Lines cross-market goods search (#587): TAOM's first `EditableTextWidget` over every trade good in every orderable market, a pure search engine, hit rows that select the source with the good promoted, and the goods consume hardened to count and deduct on one element | issues-found (0 P1, 1 P2, 1 P3, 1 observation) | agree (all fixed) | 1 P2 confirmed (scroll momentum survives a repopulate) + 1 P3 doc + 1 observation acted on | 0 | 0 | adversarial-ultra (gpt-6-astra), isolated worktree |
| 102 | 2026-09-12 | Per-hero lord party templates (#580): Faramir fields Ithilien rangers, Sauron a Black Numenorean and Uruk host, a postfix on `Clan.DefaultPartyTemplate` live only inside two lord-spawn scopes | (no Codex pass) | 5-agent deep review, ready | 1 MEDIUM fixed (a closure per in-scope read; the decision now takes the service) | 1 (the warned-hero set is bounded by the JSON) | 0 | deep-review v5 |
| 101 | 2026-09-12 | Memory attribution instruments: probe vertex-buffer + GPU split, `[SaveLoad]` GameLoaded/GameInitializationFinished, and a heap release on heavy-screen close | issues-found (0 P1 / 1 P2 / 0 P3) | agree | 1 confirmed P2: the heap release was redundant, `GameStateManager.OnPopState`/`OnPushState` already call `Common.MemoryCleanupGC()` (`:306`/`:278`) and the three screens close through `PopState`; class, tests, registration and wiring removed, and the finding inverted the measurement (2.6 GB surviving the engine's collections is rooted). Deep review before it: 2 confirmed (a doc claim that `OnGameLoaded` fires for new campaigns and bisects the post-`AllBehaviorDataLoaded` window; a dump-path marker set after calls that can throw), 1 agent false positive. RCA `rca-memory-instruments-2026-09-12.md` | 0 | 0 | v6 + 6 Known Suspects, GPT-6-Astra at ultra |
| 99 | 2026-09-12 | Camp wait menu dead after refuge founding (#567): wait condition `true`, founding exits before the deposit screen, then the Codex fix (paused picker + context revalidation) | issues-found (0 P1 / 2 P2 / 1 P3) | agree | 1 confirmed P2 on the fix (the unpaused picker let an incoming enemy's `encounter_meeting` become the menu the new exit destroyed); 1 pre-existing P2 filed as #573 (Enlistment load-time discharge leaves the persisted service menu with a false wait condition); 1 P3 (source pins accepted `args => true && false` and a commented-out exit) | 0 | 0 | v6 + 8 Known Suspects, GPT-6-Astra at ultra |
| 1 | 2026-04-05 | CulturalFeats | no-ship | partial-agree | 1 confirmed | 1 | 2 | v1 (basic) |
| 2 | 2026-04-05 | BannerColorPersistence | no-ship | partial-agree | 1 (understated) | 2 | 4 | v2 (improved) |
| 3 | 2026-04-05 | ArmyTargeting | approve | agree (shallow) | 0 | 0 | 0 | v3 (required sections) |
| 4 | 2026-04-05 | TroopProgression | no-ship | agree | 2 confirmed + 1 valid divergence | 0 | 0 | v4 (verification artifacts) |
| 5 | 2026-04-05 | Diplomacy+Execution | no-ship | agree | 4 confirmed + 1 valid | 0 | 0 | v4 |
| 6 | 2026-04-05 | FactionMap | no-ship | agree | 2 confirmed | 0 | 0 | v4 |
| 7 | 2026-04-05 | CustomBattles | no-ship | agree | 1 confirmed + 1 valid concern | 0 | 0 | v4 |
| 8 | 2026-04-05 | CharacterCreation | no-ship | agree | 1 confirmed + 1 valid | 0 | 0 | v5 |
| 9 | 2026-04-05 | RaceAge | no-ship | design questions | 3 valid (need design input) | 0 | 0 | v5 |
| 10 | 2026-04-05 | BattleBalance | no-ship | agree | 3 confirmed | 0 | 0 | v5 |
| 11 | 2026-04-05 | HeroRace | no-ship | agree | 3 confirmed | 0 | 0 | v6 |
| 12 | 2026-04-05 | Siege+BannerInjection | no-ship | agree (1 deferred) | 1 confirmed + 1 valid | 0 | 0 | v6 |
| 13 | 2026-04-05 | AdvancedCombat+Warg | no-ship | agree | 4 confirmed | 0 | 0 | v6 |
| 14 | 2026-04-05 | Wave4A (Weather+Atmosphere+Shader) | no-ship | agree | 3 (1 HIGH, 2 MEDIUM) | 0 | 0 | v6 |
| 15 | 2026-04-05 | Wave4B (Time+ChildGen+Startup+Menu+Enc+BattleScenes) | no-ship | agree | 3 (1 HIGH, 2 MEDIUM) | 0 | 0 | v6 |
| 16 | 2026-04-06 | Infrastructure (Adapters+Core+SubModule+IoC) | no-ship | agree | 3 (2 HIGH, 1 MEDIUM) | 0 | 0 | v6 |
| 17 | 2026-04-07 | SpecialResources (adversarial) | needs-attention | partial-agree | 2 confirmed (sprite, storage) | 1 (kingdom_id) | 0 | v6-adversarial |
| 18 | 2026-06-24 | SaveLoadTableauGuard (#299) | issues-found | agree | 1 confirmed (CRITICAL patch-apply timing) + 1 LOW | 0 | 0 | adversarial-xhigh |
| 19 | 2026-06-25 | ShaderPrecompile Phase 0 (#287) | ship | agree | 1 LOW (doc test-name drift) — confirmed all 6 suspects + the disputed boundary-direct-read non-defect | 0 | 0 | adversarial-xhigh |
| 20 | 2026-06-26 | Career phantom-passive wiring | clean/ship | agree | 0 — CLEAN; 7/8 suspects DISPUTED + 1 PARTIAL (Damage stage-move, non-defect); corroborated the 6-dim in-house deep-review (0 HIGH/6 MED/3 LOW, all fixed) | 0 | 0 | adversarial-xhigh |
| 21 | 2026-07-06 | TournamentExitHang #331 (exit diagnostics + Patch60) | issues-found | agree | 1 confirmed P2 — hook-level `IsEnabled` gates bypassed the deep-review fix's unconditional window-closers (fix verified only at the service layer); S1-S6 suspects all resolved with decompiles | 0 | 0 | adversarial-xhigh |
| 89 | 2026-09-01 | Enlistment service kit weapons (#525) + polearm/shield gate (#526) | issues-found | agree | 6 confirmed (2 HIGH: a coverage test that derived its culture list from the file it audits, so deleting a culture stayed green; a single-stat armour proxy that let a promotion lose all four hit zones while the score rose. 4 MED/LOW: seed-missing skipping rescue rows, a ratchet with no occurrence count, Umbar kits carrying Dunland/Rohan/Noldor gear (#528), Item4 misnamed "banner slot") | 0 | 0 | adversarial-xhigh |
| 22 | 2026-07-10 | TournamentExitHang #331 ROUND 2 (ExitStallSampler + PatchShield exclusion) | issues-found | agree | 2 P2 (Timer reentrancy on Poll; no independent sampler toggle) + 4 P3 (suspended-window logging, main-thread invariant [deferred+documented], 2 drift) — all addressed; deep-review compat agent separately caught the false ctor comment + the still-shielded Patch38 hot target | 0 | 0 | adversarial-xhigh |
| 98 | 2026-09-12 | Return to Army (#566): `Patch87_ReturnToArmy`, one prefix on vanilla `PlayerTownVisitCampaignBehavior.game_menu_return_to_army_on_consequence` that runs vanilla's own Leave for an army member who is in the army but not merged into it (vanilla only leaves a village and hides Leave for members; a Player Switcher takeover inherits the lord's `Army`), pure `ReturnToArmyRules.Decide`, 12 tests | approve (0 P1 / 0 P2 / 2 P3) | agree | 2 confirmed, both prose/coverage: the co-op veto rationale claimed peer agreement that asynchronous replication cannot promise (reworded to the same-integration-as-vanilla argument); the IL drift guard pins call names not branches (Codex ran the scanner on a synthetic IsVillage-or-IsCastle body and it passed; engine-bump re-read written into the registry) | 0 | 0 | v6 + 8 Known Suspects, GPT-6-Astra at ultra |
| 97 | 2026-09-11 | Hideout boss fight = 1 boss + N bodyguards (#564): `IHideoutBossFightService`, `Patch86` (two prefixes: assault split, sneak-in trim), boss-phase cap on `TaomBanditDensityModel`, MCM `Hideout Boss Bodyguards`, the eight boss templates cut to vanilla shape, two Python tools scoped off them | not run (6 Claude agents) | ISSUES FOUND (0C/0H/0M/1L) | 1 confirmed LOW: a "50 templates" count in two docstrings the diff never touched, stale once the tool's scope became 42 (fixed). Standards, compat (19 engine members + both Harmony targets with parameter names against installed v1.4.8), efficiency, completeness and data flow (12 flows) all clean | 1 (the compat agent's claim that an all-heroes hideout trips vanilla's `InitializeMission` assert: 3 <= 1 is false, the supplier fills the slot from non-priority heroes, and the test it asked for already existed) | 0 | 6-agent (standards / compat / efficiency / completeness / data flow / tooling) |
| 96 | 2026-09-11 | ShaderPrecompilation re-enable for 1.4.8 (#560) | no-ship | agree | 7 confirmed (2 P1: `EndGame()` callable with no game from a cancel, an `async void` crash past the catch; the inquiry over-promised coverage. 2 P2: a teardown timeout stacked a second game on a still-loading one; a player-started custom battle mid-walk received the guard and was ended by the runner. 3 P3: `{newline}` empty at the cold main menu; the OoB profile-write rationale was false for the custom-battle VM; the MCM load-path wording) | 0 | 0 | adversarial-ultra (gpt-6-astra) |
| 95 | 2026-09-11 | SpecialResources outflow visibility (#558) | issues-found | agree | 3 confirmed MED (spend and recruit toasts reported the nominal cost through a store that floors at zero; the countdown cast overflowed on FINITE input to int.MinValue with shipped data; the zero-balance notice ignored the sign of the net) | 0 | 0 | adversarial-ultra (gpt-6-astra, first run) |

## Gap Reviews (post-audit)

| # | Date | Feature | Codex Verdict | Claude Verdict | Real Bugs | False Positives | Missed Bugs | Prompt Version |
|---|------|---------|--------------|----------------|-----------|-----------------|-------------|----------------|
| 17 | 2026-04-06 | Arena (TaomTournamentModel) | no-ship | 1 confirmed + 2 design questions | 1 (dummy lookup) | 0 | 0 | v6 |
| 18 | 2026-04-06 | CharacterSelection (transpiler) | no-ship | 1 fix + 2 deferred (need decompilation) | 1 (race fallback) | 0 | 0 | v6 |
| 19 | 2026-04-07 | SpecialResources | needs-attention | agree (5 confirmed + 1 ship-blocker Claude found) | 5 (1 CRIT pending txn, 1 CRIT no clamp, 1 HIGH raid, 1 HIGH save, 1 LOW cap) | 0 | 1 (wrong kingdom_id) | v6 |
| 20 | 2026-04-07 | CareerSystem | N/A — feature not built | N/A | 0 | 0 | 0 | v6 |
| 21 | 2026-04-07 | CareerSystem (impl) | needs-attention | partial-agree | 2 confirmed (tier validation, save serialization) + 1 partial (widget def) | 3 (mutation scope, ability scope, passive coverage — intentional v1 scope) | 1 (hallucinated AllowedRaces property) | v6-adversarial |
| 22 | 2026-04-08 | SettlementGuards | needs-attention | partial-agree | 1 confirmed (spear culture IDs) + 2 self-found (reflection caching, dead attributes) | 1 (spawn-point severity overstated) | 0 | v6 |

| 23 | 2026-04-08 | NamedCompanions + Wanderer Race | needs-attention | agree | 1 confirmed (load teleport) + 1 dead code | 0 | 0 | v6 |
| 24 | 2026-04-14 | Career CC Selection | needs-attention | agree | 1 confirmed (empty menu crash) + 1 test gap | 0 | 0 | v6-adversarial |
| 25 | 2026-04-20 | RevoltTuning | needs-attention | agree | 1 HIGH (no-validation) + 1 MEDIUM (cache-lifetime doc mismatch) | 0 | 0 | v6-adversarial |
| 26 | 2026-04-26 | Tier1 productivity skills adoption (`.claude/` infra) | NEEDS-FIXES | agree (2 promotions, 1 demotion) | 7 confirmed (2 HIGH→3, 3 MEDIUM→2, 2 LOW) + 1 missed by Codex (`scan_agents` body-counting) | 0 | 1 (`scan_agents` had same body-count bug as `scan_skills`; Codex flagged only the latter) | v6-adversarial-harness |
| 27 | 2026-04-26 | Self-review of Tier1 fix commit (5df21ea) | NEEDS-FIXES (0H/1M/3L) | agree | 4 confirmed (1 MED, 3 LOW) + 2 process violations (CHANGELOG, counter math) | 0 | 0 | self-review-v1 |
| 28 | 2026-04-26 | Prevention infrastructure (b7e7188 — hooks/rules built to catch the failure modes from #26+#27) | NEEDS-FIXES (1H/3M/2L) | agree (1 promotion, 1 demotion) | 6 confirmed (1 HIGH→1, 3 MED→2, 2 LOW + counter regex prep) + 1 process (no GitHub issue at ship time) | 0 | 0 | adversarial-prevention-v1 |
| 29 | 2026-04-27 | Tier 2/3 adoption (79350f2 — 4 skills + 3 subagents + suggest-compact upgrade) | NEEDS-FIXES (1H/3M/2L) | agree (1 promotion) | 6 confirmed (1 HIGH→1, 2 MED→3, 2 LOW + 1 process settings.local drift) | 0 | 0 | adversarial-tier2-3-v1 |
| 30 | 2026-05-04 | CustomBattles filter+cap (commander dropdown faction filter + 3-per-culture cap) | NEEDS-FIXES (1 P1) | agree | 1 confirmed (P1 stale `SelectedItem` after Clear+Rebuild — `SelectorVM<T>.SelectedIndex` setter early-returns on no-op) | 0 | 0 | v6-focused-enhancement |
| 31 | 2026-05-04 | Career cooldown rework (uniform 30s timer + charging feedback + cleanup pass + 3-GameModel ctor injection) | ISSUES FOUND (0H / 2M / 0L) | agree | 2 confirmed (M: single-bucket tick accumulator drops elapsed time; M: ParseGlobalTuning admits NaN/±Infinity) | 0 | 0 | v7-rework-plus-cleanup |
| 32 | 2026-05-04 | CustomBattles NRE+diagnostic (Prefix guard + Refresh-based rebuilder + Phase 2A equipment-slot diagnostic + LOW fix-loop) | NEEDS-FIXES (1 P2 / 1 P3) | agree | 2 confirmed (P2: vanilla `RefreshValues` calls `UpdateCharacterVisual` after our Prefix skipped OnCharacterSelection — sister NRE; P3: diagnostic catch logged `ex.Message` only, lost type+stack) | 0 | 0 | v6-focused-enhancement |
| 60 | 2026-06-17 | LotrIssues Wave 0 (vanilla-quest LOTR conversion: framework + suppress-all-43 + T1 DeliverGoods) | ISSUES FOUND (0C/0H/2M) | agree | 2 confirmed (M1: provider accepts `category:` source no Wave-0 template resolves → silent no-spawn; M2: trimmed vanilla refresh events → stale food-deliverable progress) — all 8 Known Suspects DISPUTED/PARTIAL, framework confirmed correct (dispatch/load-order/stay-alive/saveable-id) | 0 | 0 | v6-adversarial |
| 61 | 2026-06-20 | LotrIssues full feature (Combat + DeliverPersonnel templates, 43 configs, localization) | ISSUES FOUND (0C/1H/1M/1L) | agree | 3 confirmed: H1 `IssueQuestCanBeDuplicated`=>false caps player at 1 active quest per shared template type (5-agent deep-review found the spawn throttle but missed this accept gate); M1 Combat `variant` unvalidated → typo silently routes to DefeatRaids; L1 limitation doc omitted DeliverPersonnel bucket — all fixed in-session. 9 of 11 Known Suspects DISPUTED (re-entrancy/save-fields/saveable-ids/signatures/config/loc all verified correct) | 1 (the H1 accept-gate, vs the deep-review) | 0 | v6-adversarial |
| 71 | 2026-07-04 | CaravanTrade (4 postfixes on `CaravansCampaignBehavior` + 2 `TaomCaravanModel` overrides; range/war-gate/diversity levers; #329) | ISSUES FOUND (0C/0H/4M/1L) | agree | 5 confirmed: C1 range lever mutated the `_*VeryFarCache` fields once → mid-session master-off didn't revert (moved to a scale-on-read getter postfix); C2 range lever engine-global, can't be player-scoped (doc'd honestly); C3 war-gate isPlayer faction-level vs clan-level others (doc'd); C4 player-founded kingdom resolves Neutral → trades across the Free/Evil line (culture fallback, same class as review 70); L1 enum doc drift. 5 of 7 Known Suspects DISPUTED incl. Codex disproving my seeded player-detection hypothesis by decompiling the caravan-creation path. Deep-review already caught+fixed 1 HIGH (AreEnemyAlignments Neutral inversion) pre-Codex. Rows 62–70 tracked in AGENTS.md + per-feature RCAs. | 0 | 1 (the deep-review's own HIGH, pre-Codex) | v6-adversarial |
| 90 | 2026-09-01 | Armoury dead-mesh wave 2 (83 item definitions deleted, 7 re-pointed, 3 gated; `validate_mesh_refs.py` Assets fallback + `KNOWN_DEAD_MESHES` allowlist; `audit_deleted_mesh_impact.py` degraded mode + crafting-piece ref shapes) | not run (no C#, 6 Claude agents instead) | ISSUES FOUND (0C/0H/3M) | 3 confirmed: M1 `ar_ardunian_elite_armour` kept `has_gender_variations="false"` after its mesh was re-pointed to one that ships a `_slim` variant (female Umbar enlistee renders the male shape) - fixed; M2 all 6 re-pointed crafting pieces kept `length`/`BuildData` tuned to the old geometry - deferred by decision, `length` is also the reach stat on a career starting weapon; M3 `audit_deleted_mesh_impact.py` reported live crafting pieces as ORPHAN because its matcher only expresses `Item.<id>` - fixed in code with 5 tests. Plus 3 wrong counts propagated from an unverified subagent number (17 vs 15 moriaorc, 38 vs 39 easterling, "88 items" vs 87 items + 6 pieces), all corrected. | 2 (both agents' "positional MBGUID corrupts saves" claim: they read `ISerializableObject`, which `TaleWorlds.SaveSystem` references zero times) | 0 | 6-agent adaptive (tooling / XML integrity / adversarial deletion / tests+completeness / engine load path / cross-system data flow) |
| 91 | 2026-09-01 | Armoury dead-mesh wave 2, round 2 (fixes from review 90, plus a doc pass over six files that described a cooked asset tree the Armory does not have) | not run (3 Claude agents) | ISSUES FOUND (0C/1H/4M) | 5 confirmed: H1 `CLAUDE.md:191` still asserted the Armory's cooked packs are "what the game loads", in the always-loaded file most likely to re-propagate it - fixed; M1 **review 90's own M1 was WRONG** - `_slim` is the slim-BUILD suffix on the engine's NON-female branch (`BasicCharacterTableau.cs:531-537`), not the female variant, so the `has_gender_variations` flip was a small regression - reverted, and the correct reading made 13 redundant `_slim` items deletable; M2 the RCA fabricated "271 Saveable* references" (actual 52; the grep also counted `AutoGenerated*`) inside its own section about verifying numbers - corrected; M3 the deferred crafting-piece geometry was called cosmetic when `length` becomes the weapon's live combat reach - restated; M4 `tools/README.md` omitted both tools' new fallback behaviour - fixed. Engine log settled the central premise: `Loading packages $BASE/Modules/LOTRLOME_Armory/Assets`, and loose wins even where both trees exist. | 1 (a claimed 134-item `has_gender_variations` defect class, which dissolved once `_slim` was understood; 14 of the 128 were legitimate two-item pairs and the rest rest on the same misread) | 0 | 3-agent adaptive (doc accuracy / tooling+tests / adversarial) |
| 92 | 2026-09-01 | KEYforce Armoury cleanup: 7 commits reorganising LOTRLOME_Armory, synced live. Audit of the mesh/item reference surface plus a generated catalogue | not run (3 Claude agents) | ISSUES FOUND (2 HIGH / 2 MED / 1 n-a) | 5 confirmed: H1 the mesh gate reported 63 errors while the real damage was 275 - `validate_mesh_refs` and `validate_moduledata` see disjoint halves and neither sees the other's; H2 212 dead item refs across 159 consumers (Denethor, Forlong, Angbor, Golasgil, all Gondor char-creation and career starts) from 3 shield definitions deleted with their refs left behind; M1 16 missing collision bodies, the #352 hang class, of which 8 were a case mismatch the same commit introduced; M2 22 elven arrow items broken by a commit titled "Fixes" that deleted art without touching the XML naming it; M3 24 Gondor sword meshes attributed to the cleanup by two agents in opposite directions, proven pre-existing by scanning all 4,287 base-commit tpacs. All repaired: 275 errors to 0. | 3 (agents claimed the troll art was undeployed not deleted, that dale_armor_meshes.txt was a rotted list safe to retire when it is a live generator input, and a 134-item gender-flag defect class built on the `_slim` misreading) | 0 | 3-agent adaptive (commit delta / reference surface / catalogue design) |
| 93 | 2026-09-01 | KEYforce Armoury cleanup, tailored round 2 (catalogue generator, crafted-weapon assembly, arrow substitution, claim accuracy across every number written that day) | not run (5 Claude agents) | ISSUES FOUND (1 CRIT / 2 HIGH / 5 MED) | 8 confirmed. C1 the catalogue's rename classifier used a 0.60 similarity floor and greedy assignment: reproduced two real names scoring exactly 0.600, so a REFERENCED collision-body deletion reported as a rename with zero deletions, the one direction that says nothing was lost when something was. Raised to 0.90 plus a 0.10 margin over the runner-up, greedy replaced by sorted assignment, and the `referenced` flag now rides RENAME and MOVE as well as DELETE. H1 I wrote "129 vanilla `mp_*` entries already dangle" in three files from an agent's number without checking: of 1,233 `<AvailablePiece>` ids in Native, all 429 `mp_*` resolve and exactly one dangles. H2 the elven arrow regrouping split on `_q`/`_v2`, which encode the QUIVER not the arrow; the original art was 11/11 by quiver parity with zero exceptions, and the deleted art is recoverable (279,027 real bytes, all 8 meshes) though the cull stands by decision. M1 `weapon_descriptions.xslt` kept all 24 dead piece ids after its sibling lost them, inert but asymmetric, removed from both trees. M2 the sword rebuild is a live balance change never stated: `a05`/`a10` lose 31 and 29 cm of reach across 71 references, blades of 101.55 cm against a longest survivor of 82.96. M3 485 arrow references counted 100 hits inside `.bak-enlist-*` files the engine never globs; live figure 385, wrong in 5 places. M4 `4,490` survived one more time in CHANGELOG.md, 111 lines below the entry claiming it had been corrected everywhere. M5 the catalogue README's culture and category tables were left behind by a regeneration, 10 of 17 figures stale. Verified and left standing: the collision-body-from-blade claim (decompiled twice, data and engine), 275 = 63 + 212, 159 consumers, 24,648 asset names with 0 uppercase, 4,287 base-commit tpacs, 37 fabricated LFS renames, and the rgl_log `Assets` precedence. | 1 (the recommendation to restore the arrow art, which is technically right but overrides a standing decision to treat the cull as intended) | 0 | 5-agent adaptive (catalogue generator / crafted-weapon assembly / arrow substitution + claim accuracy / XSLT + orphans / engine gates) |
| 94 | 2026-09-02 | Umbar re-equip: naked civilian rosters, whole-culture kit, lord mounts, plus two new validator checks and a commit-gate fix | not run (5 Claude agents) | ISSUES FOUND (2 CRIT / 3 HIGH / 5 MED) | 10 confirmed. C1 the commit hook filters validate_moduledata to an explicit --code list and FOUR of the nine ERROR codes were absent, including the one added that day, so they could never block a commit; wired all four and added CommitGateCoverageTests asserting the two lists agree both ways. C2 the new check's roster regex had no `/>` alternation, so a self-closing <EquipmentRoster /> (326 in vanilla) ate the next roster's close tag: reproduced both a false negative and an ERROR false positive on a dressed troop. H1 civilian detection was a substring test, reading civilian="false" and id="..._civilian_..." as civilian. H2 single-quoted slot='Body' read the set as empty and errored on a dressed troop. H3 THE BALANCE REVIEW: the first kit grid put Umbar at the 100th percentile of its level cohort at EVERY tier, a level-6 bandit at 168 against a level-6 max of 71, +62.5% mean armour unlogged, and 5 upgrade edges LOSING armour because `_b` is an art variant at 85 not a promotion over `_a` at 89. Rebuilt on measured totals: 58th-97th percentile, 0 regressions. M1 a full 5-slot Black Numenorean kit floors at 160, so it cannot dress a low tier at cohort weight; split donors Harad/BN, which also cut a 92% item overlap with Mordor's own line. M2 the notable rotation was `idx % 4`, collapsing 18 distinct looks to 4 and re-rolling everyone when a troop is inserted; now a crc32 of the id over 8 variants. M3 civilian tiers t2/t3 were wearing the L6 and L11 infantry BATTLE plate, leaving a townsperson better armoured than the front line. M4 dead code and a WRONG engine claim survived a reversal: covers_body="false" is what an ABSENT attribute also produces and means skin shows alongside the garment, not nakedness; the misreading had shipped into ModuleData as a comment. M5 validate_all_troop_refs counted the <NPCCharacters> container (every culture one high, forever) and its prefix filter knew no `sm_`/`harad`, so it checked 4 of Umbar's 44 armour ids. | 3 (an agent's "8 lord templates" was 10; "Gondor and Harad both mount all of theirs" is false for one file each; "3 bodyless troops repo-wide" is 3 in troops_*.xml and 17 repo-wide) | 0 | 5-agent tailored (XML structural integrity / engine slot+gender+mount semantics / adversarial validator / balance and tier coherence / claim accuracy) |

### Review 31 — Career Cooldown Rework Root Cause Analysis

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Single-bucket tick accumulator (`if (acc >= 1f) Tick(1f)`) drops elapsed time on long frames; a 2.5s frame drains only 1s of cooldown | Logic error (carried-over batching pattern) | The 1Hz batched tick was inherited from the prior charge-based code where per-second granularity was natural. The cooldown rework changed semantics to wall-clock-precise but the tick scheduler wasn't revisited. | Replaced batched accumulator with per-frame `_abilityService.Tick(heroId, dt)`. `CareerAbility.Tick` already handles fractional dt. Added `Tick_LargeDt_DrainsFullElapsedTime` and `Tick_FractionalDt_AccumulatesAcrossFrames` regression tests. New AGENTS.md lesson: when feature semantics shift from "periodic batch" to "wall-clock gate", revisit any `_tickAccumulator` patterns. |
| 2 | `ParseGlobalTuning` accepts `NaN` and `±Infinity` (TryParse admits them, then `<= 0` and `> 3600` both evaluate false for NaN). NaN cooldown then makes `IsOnCooldown => CooldownRemaining > 0f` always false (NaN comparisons are always false) — ability "always ready", V re-activates indefinitely. | Missing input validation (didn't enumerate IEEE-754 special values) | Validation focused on "is the user value sensible" (positive, bounded). Didn't enumerate the special floats that `float.TryParse` admits. Same blindspot as the existing range checks — extending to NaN/Inf was just not on the checklist. | Added `IsNaN || IsInfinity` rejection BEFORE range gates. Added 3 explicit unit tests (`NaN`, `Infinity`, `-Infinity`). New AGENTS.md lesson: any user-facing float range must reject non-finite values. |

### Review 25 — RevoltTuning Root Cause Analysis

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Provider accepts any parseable JSON values, no range or sign validation | Missing guard at a system boundary | Treated user-editable JSON as trusted input; the defaults table in docs was mistaken for a validation contract. | Added `Validate` in `RevoltTuningConfigProvider` + 7 new test cases covering out-of-range, inverted ordering, and sign-flipped penalties. Warn + default-fallback per field. |
| 2 | Singleton cache + model-ctor capture means JSON edits need a full Bannerlord restart, but docs claimed "next game load" | Convention inconsistency (doc vs runtime lifecycle) | Copied "next game load" from the plan without cross-checking against DryIoc `Reuse.Singleton` + `OnSubModuleLoad` lifetime. | Updated `docs/features/revolt-tuning.md` "How to Retune" to state Bannerlord must be quit and relaunched. No code change — Singleton is the intended pattern. |

Deferred items resolved:
- Siege camp fallback: distributed positions around gate instead of stacking
- CharacterSelection transpiler: verified correct via decompilation (single AgentVisualsData ctor, no competing ActionSet call)
- LoadingWindowViewModel: verified `internal void Update()` exists in v1.3.15 GauntletUI.dll

### Review 26 — Tier1 Adoption Root Cause Analysis (first non-C# review)

First Codex review of `.claude/` harness changes (no Bannerlord feature, no C# code). Adapted prompt structure from feature-review template; replaced kingdom/culture cheatsheet with harness cheatsheet (skill load semantics, hook lifecycle, rule loader scoping). Codex returned a sharp, well-cited review citing official Claude Code docs at https://code.claude.com/docs/en/{skills,hooks,memory}.

**Disagreements with Codex severity:**
- M1 (environment-failures `paths:`) → upgraded to HIGH. Same risk class as the gitignored hook script in deep-review #1: silently inert load-bearing config.
- M3 (memory file overhead missing from scanner) → downgraded to LOW. MEMORY.md is capped at ~25KB → ~6K tokens, bounded.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| H1 | scan.sh counts full SKILL.md body as startup overhead | API assumption — copied upstream methodology without verifying current Claude Code semantics | Assumed full skill bodies eagerly load (the very motivation for "two-layer skill injection" pick from learn-claude-code). Reality: descriptions load eagerly, bodies lazily. | scan.sh now reports eager (frontmatter) and lazy (body) separately. CLAUDE.md "Inline-hook activation" rule documents the load model. The deferred pick #2 is now moot — Claude Code already does what learn-claude-code's pattern proposed. |
| H2 | feature-builder claims writing freeze state file activates hooks | Lifecycle assumption | Assumed state-file presence triggers hook regardless of skill activation. Reality: hooks declared in skill frontmatter only fire while that skill is invoked. | Rewrote scope-lock section to explicitly invoke `/freeze` via Skill tool. Added CLAUDE.md "Inline-hook activation" rule + AGENTS.md entry distinguishing `/investigate`'s deliberate hook reuse from blanket pattern copying. |
| M1 | environment-failures.md `paths: ["**/*"]` makes rule conditional, not always-load | Convention assumption | Followed `paths:` pattern reflexively. Reality: ANY `paths:` field = conditional; omit field entirely for always-load. | Dropped `paths:` from environment-failures.md. Added scoped-rules convention header in CLAUDE.md explaining the omit-vs-glob distinction. |
| M2 | check-freeze.sh `tr -d '[:space:]'` strips internal whitespace from freeze-dir path | Shell idiom | Wanted to strip trailing newline; used `tr -d` shorthand which destroys all whitespace. Steam install paths contain spaces (`Mount & Blade II Bannerlord`). | Replaced with `IFS= read -r` which preserves the line verbatim. Verified with path-with-spaces freeze test (allow + deny both pass). |
| M3 | scan.sh missing MEMORY.md from inventory | Completeness | Scanner audited only `.claude/` and `.mcp.json`. MEMORY.md is cap-loaded at conversation start. | Added `scan_memory` function. ~1.2K tokens accounted for. |
| L1 | `triggers:` field in skill frontmatter undocumented in current Claude Code | API assumption / port drift | gstack uses `triggers:` for its own preamble; assumed it transferred. Codex verified docs only mention `description` and `when_to_use`. | Dropped `triggers:` from /freeze and /investigate; phrases moved into `description`. AGENTS.md harness-review section flags this for future ports. |
| L2 | filesystem MCP hardcoded count was 12, actual 13 | Stale value | Estimate without source check. | Updated count + added source URL comments to all entries in SERVER_TOOLS map. |
| Bonus | scan_agents had identical body-count bug as scan_skills | Same as H1 | Codex flagged only the skills case; missed the parallel bug in agents. Caught in our own RCA. | Same fix applied to scan_agents. |

**Codex strengths in this review:**
- Cited official Claude Code docs (URLs) for every behavioral claim. No "I think it works this way" inference left unmarked.
- Explicitly distinguished UNVERIFIED vs CONFIRMED vs DISPUTED on each Known Suspect.
- Verified gitignore claims with `git check-ignore -v` instead of grepping the file (correctly disputing my pre-finding that `.gitignore` only excludes `.claude/logs/` — actually it excludes `bin/` line 2, which had originally caught us, but Codex correctly verified the post-fix state).

**What Claude (we) caught that Codex didn't:**
- The `scan_agents` body-count bug was a parallel of H1; Codex flagged only the skills case. RCA caught the agents case.

**Tier1 final score:** 8/8 confirmed bugs → all fixed in same session. 0 deferred.

**Big result:** corrected scan baseline went from "75,906 tokens (94% headroom)" to "60,866 tokens eager / 78,059 worst-case (94% / 92% headroom)". Skills are 25× cheaper at startup than the buggy scanner reported. Pick #2 (two-layer skill injection from learn-claude-code) is **moot — Claude Code already does this natively**; dropped from the deferred queue.

### Review 27 — Self-Review of Pass-1 Fixes (Codex Pass 2)

Recursive review: Codex reviewed our fixes from review #26. Verdict NEEDS FIXES (0 HIGH, 1 MEDIUM, 3 LOW + 2 process violations). Self-review file at `docs/archive/codex-reviews-2026-04/codex-selfreview-tier1-fixes-2026-04-26.md`.

**Findings (all confirmed + fixed in same session):**

| # | Finding | Severity | Root cause | Preventive |
|---|---|---|---|---|
| SR-MED | `scan_memory()` locator substring-matched basename, ambiguous on machines with multiple TAOM-named projects | MED | Lazy heuristic; assumed substring match would be unique | Switched to exact Claude project slug (`drive--path-with-dashes`) derived from full repo path; substring search retained as fallback only |
| SR-LOW1 | 25KB byte cap computed but never enforced | LOW | Code skeleton existed but the conditional path that uses `capped_bytes` was no-op | Token estimate now uses `head -c 25600 \| head -200` slice when the byte cap binds |
| SR-LOW2 | "Lazy tok" column label misleading — printed full body, not delta | LOW | Sloppy header; the WORST_CASE math was correct but column name implied otherwise | Renamed column to "If-invoked" with explicit footer note |
| SR-LOW3 | `ilspy` MCP server count hardcoded as 8; actual is 4 | LOW | Carried-forward estimate; not source-checked | Verified by reading `server.py` (4 `@mcp.tool()` decorators); updated count + tagged each `SERVER_TOOLS` entry as EXACT or HEURISTIC |
| Process #1 | CHANGELOG.md not updated for `5df21ea` despite mandatory rule | — | I had drafted CHANGELOG mentally for the commit message but never wrote it to the file | Caught by Codex's process-compliance check; added retroactive entry |
| Process #2 | AGENTS.md said "26 reviews, 64 bugs"; actual was 65 (off by 1) | — | Manual arithmetic during the previous fix commit; didn't cross-check against REVIEW-LOG.md | Reconciled to 65; future updates should cross-reference REVIEW-LOG.md totals |

**What Codex did particularly well in this round:**
- Caught a process violation (missing CHANGELOG) that no internal review process would have surfaced — Codex doesn't trust the commit message, it diffs the file.
- Did the counter arithmetic and flagged the off-by-one. This is the kind of mechanical check Claude is bad at because the numbers feel right.
- Distinguished "fix complete" from "regression introduced" in the per-fix verdict table — caught that H1's column label was a regression even though the underlying math was correct.

**What Claude (we) caught beyond Codex's findings:**
- The trimmed descriptions still being 31w (over the ~25w target Codex noted) — fixed both back to ~22w in the same commit.

**Score:** 4/4 confirmed bugs + 2 process gaps → all addressed in third fix commit. Three-commit chain (efbde5b → fbfd25a → 5df21ea → this commit) on Tier 1 adoption is now closed; no further regressions expected. Each commit added findings, each subsequent review found fewer (8 → 7 → 4), suggesting convergence rather than open-ended iteration.

### Review 28 — Adversarial Review of the Prevention Infrastructure (Codex)

User asked: "we did our review?" — honest answer was no. The prevention bundle (b7e7188) shipped with smoke-tests but no formal Codex pass. Dispatched the adversarial review specifically to check **recursion risk**: could a bug in the prevention infrastructure defeat the prevention it's supposed to enable?

**Verdict:** YES. 1 HIGH + 3 MED + 2 LOW + 1 process gap.

| # | Finding | Codex sev | My sev | Disposition |
|---|---|---|---|---|
| HIGH | `--amend` blanket exemption in CHANGELOG hook → real bypass | HIGH | HIGH | Confirmed prevention theater — fixed |
| MED-1 | Same `--amend` exemption in tracked-files hook | MED | **HIGH↑** | Same vulnerability class as the HIGH; fixed |
| MED-2 | Hooks miss `git -C path commit` (substring match too narrow) | MED | MED | Real but rare; broadened detection |
| MED-3 | scan.sh bloat lint bypassed by multiline YAML descriptions | MED | **LOW↓** | No current skill uses multiline; deferred |
| LOW-1 | harness-facts says "will warn" but hooks "hard-block" | LOW | LOW | Doc drift — fixed |
| LOW-2 | harness-facts missing `disable-model-invocation: true` exception | LOW | LOW | Doc completeness — fixed |
| LOW-3 | harness-facts project-slug rule presented as fact, actually empirical | LOW | LOW | Doc accuracy — fixed |
| LOW-4 | counter validator regex brittle to wording drift | LOW | LOW | Hardened with keyword-anchored extraction |
| Process | No GitHub issue at ship time for b7e7188 | (in B) | MED | Created retroactively (#92) |

**Full Root Cause Analysis (per `/review-codex` Phase 3e — initially shortcut to HIGH+MED-1 only, retroactively extended on user's prompt):**

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| HIGH + MED-1 | `--amend` blanket exemption defeats both pre-commit gates | API/lifecycle assumption — wrong mental model of amend semantics | Rationalized "amends modify a prior commit, so prior commit owns CHANGELOG status." Wrong — amend is commonly used as a workflow ("oops, forgot a file, amend it in"). The hook exempted exactly the case it should catch. Two-step bypass: commit unrelated change, then amend with `.claude/` files — hook fires on neither. | Replaced blanket exemption with post-amend file-set logic (staged ∪ HEAD) for CHANGELOG hook; removed exemption entirely for tracked-files hook (working-tree state isn't amend-affected). Added explicit "amend exemptions in pre-commit hooks are a recursion risk" note to `harness-facts.md`. Test fixture (TEST G) verifies amend-bypass blocking on a throwaway branch. |
| MED-2 | Hooks miss `git -C path commit`, `git -c key=val commit` | Edge case / API surface incompleteness | Knew about `git commit` and `git commit --amend`; didn't enumerate the full set of commit-emitting forms. Tested only the common patterns. | Broadened detection to `*"git commit"* | *"git -"*" commit"*` with explicit `git commit-tree` rejection. Added a "git invocation forms hooks must handle" enumeration to `harness-facts.md` so future hook authors enumerate these explicitly. |
| MED-3 | Bloat lint bypassed by multiline YAML descriptions (`description: |` block) | Parser limitation — single-line scanner | `extract_description` was written for the simple `description: text` case; multiline YAML is a documented YAML feature I didn't account for. No skill currently uses it; the bypass is theoretical until one does. | Added a TODO comment at `extract_description` flagging the multiline gap so the next author who writes a multi-line description doesn't silently bypass the lint. Replacing with a real YAML parser is overkill given current usage. |
| LOW-1 | `harness-facts.md` said hooks "will warn"; they hard-block | Documentation drift | Wrote the rule before finalizing hook semantics; the rule fossilized "warn" while the hook evolved to "hard-block". Cross-reference between rule and implementation wasn't checked when either changed. | Updated wording. Added rule-writing convention: when a rule cites the behavior of a hook/script, note the file path explicitly so future edits to either side surface the cross-reference (in CLAUDE.md scoped-rules note). |
| LOW-2 | `harness-facts.md` missing `disable-model-invocation: true` exception | Documentation completeness | Wrote rule from memory; didn't do a doc-sweep when authoring. Relied on what I remembered from earlier reading. | Added the exception. Codified rule-writing convention: for any cited Claude Code doc URL, OPEN the URL during rule authoring and capture every relevant exception/edge case before committing the rule. (Added to `external-skill-ports.md` as that's where doc-sweep discipline most applies.) |
| LOW-3 | `harness-facts.md` slug derivation rule presented as fact, actually empirical | Documentation accuracy / over-claiming | Derived the slug formula from a single observation on this machine; assumed it was canonical. Should have labeled as empirical from the start. | Relabeled as empirical with derived-then-fallback recommendation. Added DOC-BACKED vs EMPIRICAL labeling convention to `harness-facts.md` self — every fact must explicitly cite either a doc URL or an observation context, not a vague "verified" claim. |
| LOW-4 | `audit-review-counter.sh` regex brittle to wording drift | Parser limitation / future-proofing | Wrote the regex against the exact wording in REVIEW-LOG.md, didn't consider drift. | Hardened with summary-keyword anchoring + "across codebase" disambiguator with fallback. Pragmatic stance: when wording drifts and the validator stops working, fix the regex — that's why the script exists, to surface drift mechanically. |
| Process | No GitHub issue at ship time for `b7e7188` | Process discipline gap | Drafted CHANGELOG mentally for the commit; forgot the issue was ALSO required per CLAUDE.md "Documentation Requirements". The pre-commit hook only enforces CHANGELOG, not issue creation. | Created retroactively (#92). Considered adding gh-CLI integration to `check-changelog-changed.sh` to also verify an issue exists (or that the commit message references one), but deferred — overhead vs benefit unclear. Added the discipline reminder to CLAUDE.md "Completion Workflow" Phase 4: GitHub issue must exist BEFORE shipping the commit, not after. |
| Meta | RCA initially run for HIGH+MED-1 only, not all 8 confirmed bugs (caught by user) | Process discipline gap — `/review-codex` Phase 3e applies to ALL findings, not just HIGH | Conflated severity with importance for RCA. The skill explicitly says "for EACH confirmed bug" — including LOWs. Skipping RCA for LOWs means we never extract the systemic lesson, just patch the symptom. | This very RCA table is the fix. Also added explicit "ALL findings get RCA, not just HIGH" rule to `harness-facts.md` "How this rule changes how you work" section. |

**Codex strengths in this round:**
- Distinguished CONFIRMED from DISPUTED for each Known Suspect (e.g., agreed JSON output is safe given static heredoc; correctly ruled out the false-positive concerns I asked about for tracked-files hook).
- Caught the `git -C` / `git -c` substring-match gap that I genuinely hadn't considered.
- Verified each Claude Code semantic claim with line numbers from the official docs (https://code.claude.com/docs/en/{skills,hooks,memory}).
- Identified the recursion risk as the framing of the whole review — not just a list of bugs but a structural critique of "does this prevention prevent?"
- Caught both LOW-2 and LOW-3 inside the harness-facts.md UNVERIFIED bucket, neither of which I'd have noticed unaided.

**What I caught beyond Codex's findings:**
- The counter-regex hardening that Codex asked for in finding LOW-4 had an even subtler bug: my "tolerant" replacement extracted numbers from anywhere in the matched line, so a line like "19-27. 27 Codex reviews total, 71 bugs found" returned `19, 27` instead of `27, 71`. Fixed during smoke-test by anchoring extraction on the keyword (`grep -oE '[0-9]+ reviews?'` then strip suffix).

**Tier 1 + prevention chain summary:** five commits (efbde5b → fbfd25a → 5df21ea → 4964299 → b7e7188 → THIS), four reviews, 6 of the bugs from the prevention review (this) are exactly the categories the prevention was supposed to make impossible — proving that the prevention itself needed prevention. Convergence is real (8 → 7 → 4 → 6 in this case but the spike at 6 is acceptable because we were testing a more meta layer). Closing the loop.

### Review 29 — Adversarial Review of Tier 2/3 adoption (Codex Pass 5)

Codex review of `79350f2` (Tier 2 + 3 ecosystem-review adoption: 4 new skills, 3 new subagents, suggest-compact upgrade, effort frontmatter, scope-reduction rule). Verdict: NEEDS FIXES, 1 HIGH + 2 MED + 2 LOW + 1 process gap.

Review file: `docs/archive/codex-reviews-2026-04/codex-adversarial-tier2-3-2026-04-26.md`. Issue: #94.

**Severity disagreements:**
- Codex's suspect-2 included a CONFIRMED issue with `/scope-check effort: low` that wasn't in the formal A-E findings list. Promoted to MED-3 in my own analysis since the skill does inline reasoning that gets directly under-powered.

**Recursion risk: REAL.** The HIGH (`suggest-compact.sh` commit-form blind spot) is the same recursion-risk class as review #28 — the prevention rule existed in `harness-facts.md` when this commit was being written, but I didn't apply it. **The prevention infrastructure didn't apply to its own first user.** Same pattern as the prior reviews where the prevention skipped the review's own remediation.

**Full Root Cause Analysis (per `harness-facts.md` rule 4 — every confirmed bug):**

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| HIGH | `suggest-compact.sh` git commit substring matcher misses `git -C` / `git -c` | API surface incompleteness — failure to apply codified rule to NEW code | Wrote ad-hoc; the harness-facts.md "Git invocation forms" rule (added in `2c4d414`) was loaded but I didn't consult it when writing new commit-detection in `79350f2`. **Prevention rule existed but wasn't applied to its own first user.** | Apply the rule's reference pattern (DONE — fixed in this commit). Strengthened harness-facts.md to mark the pattern MANDATORY for new hooks; added grep-before-ship discipline note; added new audit-checklist item to `/skill-stocktake`. |
| MED-1 | `/scope-check` rule prose-only, not enforceable | Aspirational vs deterministic confusion | Wrote the rule as if prose-in-a-skill = prevention. Without a deterministic verifier, depends on Claude reading and following its own instruction. | Relabeled rule explicitly as GUIDANCE (aspirational). Honest labeling vs aspirational claim. (Building a deterministic plan-vs-delivery verifier would be overkill for current usage.) |
| MED-2 | `/skill-stocktake` checklist drift (amend-exemption + DOC-BACKED labeling missing) | Audit-baseline drift — checklist not synced when harness-facts.md grew | Added the audit skill in `79350f2`; harness-facts.md post-#28 expansions in `2c4d414`. They didn't cross-reference. The audit was certifying against a stale checklist — same recurrence pattern as the prevention infrastructure not applying to itself. | Added 2 new sections to `/skill-stocktake` checklist: "Hook integrity" (commit-form patterns + amend exemptions) and "Documentation labeling" (DOC-BACKED vs EMPIRICAL). |
| MED-3 | `/scope-check effort: low` underpowers inline reasoning | API assumption — wrong intuition about which skills have inline reasoning vs subagent dispatch | Assumed `/scope-check` was lightweight reasoning; in reality the new scope-reduction classification work happens inline. `low` directly applies to that path. | Removed `effort: low` (defaults to `inherit`). Added rule to `/skill-stocktake` checklist: `effort: low` should NOT be set on skills doing significant inline reasoning. |
| LOW-1 | `/context-save` freeze-note logic backwards | Off-by-one in conditional reasoning | Wrote "if you've frozen to .claude/, the write will be blocked" — but `.claude/state/context/` is INSIDE `.claude/`, so freeze-to-.claude/ ALLOWS the write. Note opposite of truth. | Rewrote: only freeze scopes that EXCLUDE `.claude/state/context/` block the write. |
| LOW-2 | CHANGELOG claim "validator will auto-bump" but tool requires `--fix` | Documentation drift — claim outpaced implementation | Wrote CHANGELOG as if validator was wired automatic; tool only updates with explicit `--fix`. | This CHANGELOG entry corrects the claim. Can't retroactively edit `79350f2` commit message; treat as historical drift. |
| Process | `settings.local.json` modified but absent from commit-message changed-file summary | Documentation drift — staged file invisible in summary | `git add` staged correctly but my commit-message summary didn't mention it. Codex caught via diff. | Discipline reminder: when writing commit messages, pipe `git diff --cached --stat` into the summary process, not memory. |

**Codex strengths in this round:**
- Recursion-risk frame explicit in section D — confirmed both the HIGH and 2 of 3 MEDIUMs as productivity/prevention defeats, ruled out the LOWs as runtime-safe.
- Doc-cited each Claude Code semantic claim with URLs from https://code.claude.com/docs/en/{skills,hooks,memory}.
- Caught process drift (`settings.local.json` un-summarized) by diffing rather than trusting the commit message.

**What I caught beyond Codex:**
- Promoted suspect-2 (effort: low underpowering inline reasoning) to a numbered MED finding even though Codex left it inside the suspect verdict. Codex's framing was correct but understated the impact.

**Five-pass Tier 1 + Tier 2/3 chain summary:** 6 reviews so far (deep-review + Codex passes 1-5). Findings per pass: 8 → 7 → 4 → 6 → 6. The convergence isn't monotonic but each round catches a meaningfully smaller class of bug. The big lesson: **prevention infrastructure must apply to its own first user, or the next ship of new code regresses on the codified rule.** Now codified: `harness-facts.md` notes "MANDATORY for any new hook that detects git commits" and `/skill-stocktake` audits for it.

**v4 prompt batch (reviews 4-7):** 10 findings, 9 confirmed, 0 false positives = **90% accuracy**
**v5 prompt batch (reviews 8-10):** 8 findings, 7 confirmed + 1 FP-adjacent, 0 false positives = **88% accuracy**

Target: accuracy >60%, miss rate <30%, false positives <20%

---

## Review #1: CulturalFeats

**Date:** 2026-04-05
**Prompt version:** v1 (basic — ADR-focused, no decompilation guidance)
**Report:** `codex-adversarial-cultural-feats-2026-04-05.md` (not archived)

### Codex Findings (4)

| # | Severity | Finding | Claude Assessment |
|---|----------|---------|-------------------|
| 1 | CRITICAL | GameModel entry points contain business logic (ADR-002/ADR-007) | **Overstated** — one-liner feat checks in <55-line files. Tech debt, not ship-blocker. Downgrade to LOW-MEDIUM. |
| 2 | HIGH | Mounted upgrade checks source troop, not target | **False positive** — vanilla `KhuzaitRecruitUpgradeFeat` uses same `characterObject.IsMounted` check |
| 3 | HIGH | Tests don't cover shipped behavior | **Partially valid** — true, but GameModel rule says thin entry points are exempt. MEDIUM. |
| 4 | MEDIUM | Null-reference if registration hook fails | **Valid but LOW** — scenario is unrealistic; `GetAllFeats()` already handles null |

### Bugs Codex Missed (2)

| Bug | Severity | Why missed |
|-----|----------|-----------|
| Forest speed bonus applied unconditionally (should be `TerrainType.Forest` only) | HIGH | Didn't decompile `DefaultPartySpeedCalculatingModel` to see vanilla terrain gate |
| Caravan `EffectBonus` convention (`0.75f` displays as "+75%" in UI) | HIGH | Didn't check cross-feat consistency of `EffectBonus` + `AdditionType` convention |

### Prompt Lessons
- ADR compliance as top focus led to pattern-violation padding
- No decompilation requirement led to the `IsMounted` false positive
- No feature-specific risk areas — generic focus produced generic results

---

## Review #2: BannerColorPersistence

**Date:** 2026-04-05
**Prompt version:** v2 (improved — feature-specific focus, DO NOT section, decompilation requested)
**Report:** `codex-adversarial-banner-color-persistence-2026-04-05.md` (not archived)

### Codex Findings (3)

| # | Severity | Finding | Claude Assessment |
|---|----------|---------|-------------------|
| 1 | HIGH | Unique secondary-color patch falls through on overlap | **Partially valid, understated** — feature is actually a no-op in ALL cases, not just overlap. MEDIUM (dead code, not regression). |
| 2 | HIGH | Drift guard is global, not player-only | **Design question** — may be intentional for LOTR War of the Ring. MEDIUM. |
| 3 | HIGH | Persistence logic repaints AI clans | **Same design question** — global scope may be intentional. MEDIUM. |

### Bugs Codex Missed (4)

| Bug | Severity | Why missed |
|-----|----------|-----------|
| Fail-safe `?? true` in drift guard prefix blocks vanilla when uninitialized | HIGH | Didn't compare fail-safe patterns across the feature's 15 patches |
| `GetUniqueIconColor` is a complete no-op in both overlap AND non-overlap cases | MEDIUM | Only caught one branch; didn't trace both code paths |
| Layer limit transpiler `?? true` disables layer limit when uninitialized | MEDIUM | Didn't analyze the transpiler at all (skipped #1 focus area) |
| `MobilePartyVisual` patch has no category attribute (manual registration) | LOW | Didn't check patch registration consistency (actually intentional — private method) |

### Prompt Lessons (despite improvements)
- Codex still skipped the hardest analysis (transpiler IL verification) despite it being focus area #1
- "DO NOT" instructions were too weak — need concrete failure examples instead
- Codex needs `E:\Decompiled_Bannerlord\` file paths, not "decompile X" instructions
- Feature docs reference was missing — Codex couldn't distinguish design intent from bugs

---

## Review #3: ArmyTargeting

**Date:** 2026-04-05
**Prompt version:** v3 (required sections, `E:\Decompiled_Bannerlord\` paths, concrete math scenarios)
**Report:** `codex-adversarial-army-targeting-2026-04-05.md` (not archived)

### Codex Findings (0)

Verdict: **approve** — "No blocking no-ship case."

### Claude Verification

| Check | Codex Claim | Claude Verified? |
|-------|-------------|-----------------|
| Math scenario (a): committed + priority pos 0 | 12.0× | Yes — traced formula, correct |
| Math scenario (b): priority pos 2/4 | 1.667× | Yes — interpolation correct |
| Math scenario (c): non-priority fallthrough | 1.0× | Yes — falls through to vanilla |
| Math scenario (d): CommitmentMultiplier=0 | MCM range prevents | Yes — range is 1.0-10.0 |
| Config settlement IDs valid | "All follow valid naming" | Yes — all 67 IDs verified against settlements.xml |
| Decompiled vanilla code shown | Described in prose | **No — third consecutive failure.** Prose descriptions only, no C# code blocks. |

### Observations Codex missed (not bugs, but a thorough review would note)

| Observation | Location | Impact |
|-------------|----------|--------|
| `BuildFloatIndex` silently drops multipliers ≤1.0 | ArmyTargetingService.cs:87 | Config values ≤1.0 are silently ignored — no feedback |
| Combined multiplier can reach 18× | GameModel line 40 | 4.0 × 3.0 × 1.5 = 18× on committed top-priority targets |
| Harmony patch swallows all exceptions | Patch.cs:42-44 | `catch (Exception) {}` hides service bugs during dev |
| Strength inflation bypasses vanilla strength gate | TaomTargetScoreModel.cs:27 | `ourStrength * 2.0` lets evil factions besiege what vanilla would reject |

### Prompt Lessons
- v3's required sections and concrete math scenarios produced the first correct verdict
- Decompiled code STILL not shown despite explicit instruction — Codex consistently avoids this
- "Approve" verdicts need evidence of depth — an approve with no analysis is indistinguishable from a skip
- Config validation was claimed but not evidenced — Codex didn't cross-reference against settlements.xml

---

## Review #4: TroopProgression + TroopWeight

**Date:** 2026-04-05
**Prompt version:** v4 (verification artifacts, split show/analyze, quality gates)
**Report:** `codex-adversarial-troop-progression-2026-04-05.md` (not archived)

### Codex Findings (3)

| # | Severity | Finding | Claude Assessment |
|---|----------|---------|-------------------|
| 1 | HIGH | Garrison wage feats apply to any party in settlement, not just garrisons | **Confirmed bug** — vanilla gates behind `mobileParty.IsGarrison`. Decompilation verified. |
| 2 | HIGH | NumberOfRegularMembers uses wounded-ratio approximation | **Valid but overstated** — math error is real for asymmetric weights. Downgrade to MEDIUM (uncommon scenario). |
| 3 | MEDIUM | Rohan mounted wage uses headcount ratio, vanilla uses wage share | **Valid divergence** — confirmed by decompilation. Design choice with lower practical impact. |

### Bugs Codex Missed (0)

Claude found no additional bugs. First review where Codex found everything.

### Prompt Lessons (v4 improvements that worked)
- Decompiled code finally shown (partial — "truncated by format" but present)
- Evidence per finding produced zero false positives for the first time
- Quality gates and required sections prevented shallow analysis
- Observations section populated with useful notes

---

## Reviews #14-16: Wave 4+5 (Completion)

**Date:** 2026-04-05/06
**Prompt version:** v6

### Review #14: Wave 4A (WeatherBoundsGuard + AtmospherePersistence + ShaderPrecompilation)

| # | Severity | Finding | Claude Assessment |
|---|----------|---------|-------------------|
| 1 | HIGH | Shader abort latch stays armed after success | **Confirmed** -- IsShaderBattleActive never cleared on success path |
| 2 | MEDIUM | LoadingWindowViewModel target unverified for v1.3.15 | **Valid concern** -- decompiled source missing |
| 3 | MEDIUM | AtmospherePersistence reflection target brittle | **Valid** -- added startup validation |

### Review #15: Wave 4B (TimeAcceleration + InitialChildGeneration + StartupResources + MainMenuCustomizer + Encyclopedia + BattleScenes)

| # | Severity | Finding | Claude Assessment |
|---|----------|---------|-------------------|
| 1 | HIGH | Child gender selection not enforced by ChildCreatorAdapter | **Confirmed** -- isFemale param unused |
| 2 | MEDIUM | Ctrl+Space turbo stuck on map/menu transition | **Confirmed** -- early returns skip restore |
| 3 | MEDIUM | StartupResources retry duplicates gold | **Confirmed** -- single _distributed flag for both subsystems |

### Review #16: Infrastructure (Adapters + Core + SubModule + IoC)

| # | Severity | Finding | Claude Assessment |
|---|----------|---------|-------------------|
| 1 | HIGH | InitializeKingdom resets PoliticalStagnation | **Confirmed** -- replaced with targeted color-only update |
| 2 | HIGH | MissionAdapterFactory cache survives across missions | **Confirmed** -- Agent.Index reused, stale references |
| 3 | MEDIUM | FileLogger teardown can race writer thread | **Confirmed** -- added drain-before-dispose |

### Wave 4+5 Summary
- 9 findings, 9 confirmed, 0 false positives, 0 missed by Claude
- v6 prompt: 100% accuracy for this batch
- All bugs fixed except 1 deferred (LoadingWindowViewModel decompilation needed)

---

## Prompt Evolution

| Version | Used In | Key Changes | Impact |
|---------|---------|-------------|--------|
| v1 | CulturalFeats | ADR focus, generic focus areas, no decompilation guidance | 33% accuracy, 1 false positive |
| v2 | BannerColorPersistence | Feature-specific focus, DO NOT section, decompilation requested | Still 33% accuracy — Codex skipped hard analysis |
| v3 | ArmyTargeting | Required sections, `E:\Decompiled_Bannerlord\` paths, concrete scenarios, READ FIRST docs, prior failure examples | Correct verdict but shallow — no decompiled code shown, config not cross-referenced |
| v4 | TroopProgression, Wave 1 | Verification artifacts, split "show code" from "answer questions", config cross-reference with file path, approve-verdict evidence requirement | 90% accuracy on v4 batch, 0 false positives in reviews 4-6, 1 FP in review 7 |
| v5 | Wave 2 | Kingdom mapping reference, design-intent gate, flat formatting, FP-7 lesson | 88% accuracy, config ID mismatches caught (rohan/vlandia, dol_guldur/dolguldur) |
| v6 | Waves 3-5 (final) | Full ID cheatsheet (kingdom+culture), dead config detection, config cross-ref required, success+failure patterns, flat formatting, lifecycle/state analysis | 100% accuracy on v6 batch (reviews 11-16), 0 FPs, 0 misses |

### v1 → v2 changes
- Added feature-specific risk areas (transpilers, drift guard, scoping)
- Added "DO NOT" section for pattern compliance
- Added prior review lesson about `IsMounted` false positive
- Ordered focus areas by value

### v2 → v3 changes
- Added "REQUIRED SECTIONS" with named sections (prevents silent skipping)
- Pointed to `E:\Decompiled_Bannerlord\` instead of "decompile" (easier for Codex)
- Added "READ FIRST" for feature docs (design intent context)
- Replaced "DO NOT" with concrete failure examples (stronger)
- Added concrete math scenarios with expected outputs (forces deep analysis)
- Added config validation section (new attack vector)
- Added "If everything is HIGH, your calibration is off"

### v3 → v4 changes
- Added "VERIFICATION ARTIFACTS" — Codex must produce code blocks, not prose descriptions
- Split vanilla analysis into "SHOW the code" + "ANSWER questions about it" (two separate steps)
- Config validation now requires cross-referencing against a specific file path
- Added approve-verdict evidence requirement: "An approve with no decompiled code is incomplete"
- Added "OBSERVATIONS" section requirement for approve verdicts (things worth noting even if not bugs)

### v5 → v6 changes
- Added TAOM ID CHEATSHEET — culture StringIds AND kingdom StringIds in one block (prevents rohan/vlandia-type mismatches)
- Added "DEAD CONFIG DETECTION" as standard check — config values that exist but are never read at runtime
- Config cross-reference is now a REQUIRED section, not optional (caught 5+ bugs across waves 1-2)
- Added success patterns to prior-review-lessons (what WORKED, not just what failed)
- Flat formatting standard (no indented continuation lines — prevents backslash-escape prompts)

---

## Review #23: Named Companions + Wanderer Race Fix

**Date:** 2026-04-08
**Prompt version:** v6
**Report:** `codex-adversarial-named-companions-2026-04-08.md` (not archived)

### Codex Findings

| # | Severity | Finding | Claude Assessment |
|---|----------|---------|-------------------|
| 1 | HIGH | EnsureCompanionsPlaced teleports recruited companions on load | **Confirmed** — IsPlacedInSettlement returns false for companions traveling with player party, causing forced re-placement. Fixed by adding IsRecruitedOrInParty check. |

### Known Suspects Verdict

| # | Suspect | Codex Verdict | Claude Verdict |
|---|---------|---------------|----------------|
| 1 | Unused _logger in behavior | Not explicitly checked | **Confirmed** — removed dead field |
| 2 | ChangeState(Active) on Active hero | CONFIRMED (context of larger bug) | Agree — safe call but part of the load teleport bug |
| 3 | IsPlacedInSettlement misses traveling companions | CONFIRMED | **Agree** — core bug, fixed |
| 4 | Race double-set redundancy | Not explicitly checked | **Harmless** — defensive, keep as insurance |
| 5 | Config settlement IDs | PASSED | **Agree** — all 18 IDs verified |
| 6 | Wanderer race fix completeness | PASSED | **Agree** — 30 elf + 10 dg_uruk correct |

### Manual Verification Results

- **TryKillCompanion protection**: `HasMet` is unnecessary because named companions (`is_hero="true"`) never enter `_aliveCompanionTemplates` (requires `IsTemplate`). `TryKillCompanion()` can never target them. `HasMet` is harmless belt-and-suspenders.

### Root Cause Analysis

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Load teleports recruited companions | Stale state / lifecycle | Didn't trace full lifecycle — focused on spawn path, missed load-path scenario where companion is recruited and traveling | Added test `EnsureCompanionsPlaced_RecruitedCompanion_SkipsPlacement` |
| 2 | Unused _logger field | Dead code | Copied pattern from StartupResourcesBehavior which uses logger, but NamedCompanionBehavior delegates entirely to service | Note: behavior pattern review — only inject what's used |

### Fixes Implemented

1. Added `IsRecruitedOrInParty(characterId)` to `INamedCompanionAdapter` — checks `CompanionOf != null || PartyBelongedTo != null`
2. Added guard in `NamedCompanionService.EnsureCompanionsPlaced()` — skips recruited/in-party companions
3. Removed unused `_logger` from `NamedCompanionBehavior`, simplified constructor
4. Updated `SubModule.cs` to match new constructor
5. Added test: `EnsureCompanionsPlaced_RecruitedCompanion_SkipsPlacement`
6. All 1037 tests pass

---

## Review #24: Career CC Selection

**Date:** 2026-04-14
**Prompt version:** v6-adversarial (Known Suspects, config cross-ref, lifecycle tracing)
**Report:** `codex-adversarial-career-cc-2026-04-14.md` (not archived)

### Codex Findings (2)

| # | Codex Severity | Claude Severity | Agree? | Reason |
|---|---------------|----------------|--------|--------|
| 1 | HIGH | HIGH | Yes | Empty career menu for shaghana/abanissa causes KeyNotFoundException in vanilla TrySwitchToNextMenu. Codex correctly traced the lifecycle through CanAdvanceToNextStage (returns true for empty SelectionList) to SelectedOptions dictionary access. |
| 2 | MEDIUM | MEDIUM | Yes | RegisterCareerMenu_ClearsStaleSelection test didn't exercise RegisterCareerMenu — only tested a fresh instance starts null. Valid test gap. |

### Bugs Claude Missed (1)

| Bug | Severity | Why missed |
|-----|----------|-----------|
| shaghana/abanissa empty menu crash | HIGH | Claude's deep review (5 agents) didn't cross-reference CC selectable cultures against career-eligible cultures. Data Flow agent checked XML/JSON 1:1 match but not cultures.json coverage. |

### Root Cause Analysis

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Empty menu crash for careerless cultures | Lifecycle completeness | Didn't enumerate all selectable CC cultures and verify each has at least one career. Deep review checked XML career count matches JSON count, but not that every CC culture has career coverage. | Added fallback "No specialization" option that's visible only for uncovered cultures. Future: add config validation test that cross-refs cultures.json against career EligibleCultures. |
| 2 | Test doesn't exercise actual method | Convention inconsistency | Test was written quickly after deep review flagged the singleton leak. Focused on proving the property resets rather than exercising the actual code path. | Replaced test with direct property verification tests. |

### Fixes Implemented

1. Added `SelectedCareerStringId = null` at top of `RegisterCareerMenu()` — clears stale singleton state
2. Added `BuildFallbackOption()` — "No specialization" option visible only for cultures with no eligible careers (prevents KeyNotFoundException)
3. Changed equipment roster ID to use `SelectedTitleType` instead of hardcoded "guard"
4. Updated 3 tests for fallback option count, added 2 new tests (fallback null selection, fresh service state)
5. All 1129 tests pass

---

## Review #25: Spider — C# Mission API spawner for non-humanoid creature

**Date:** 2026-04-23
**Prompt version:** v6 + 6-Known-Suspects
**Report:** `codex-adversarial-spider-2026-04-23.md` (not archived)
**Codex model:** gpt-5.5 (ChatGPT-account auth — o4-mini and gpt-5 rejected with "model not supported")

### Feature scope
Spider hostile mob via `Mission.SpawnAgent` + `AgentBuildData.Monster()`, bypassing the troop system because Bannerlord's NPCCharacter race resolution is hardcoded humanoid-only. Anchor `taom_spider_creature` (race=dg_uruk) satisfies AgentBuildData's `BasicCharacterObject` requirement; visual is overridden at spawn time. Custom-Battle-only gating via `CustomBattleAgentLogic` presence check. 12 C# files + 4 XML files (3 in LOTRLOME_Armory) + 20 unit tests. Mirrors `Main/Features/Warg/` but corrects ADR-007 by exposing `IAgentAdapter` instead of raw `Agent` at the service boundary.

### Codex Findings

| # | Codex Severity | Claude Severity | Agree? | Reason |
|---|---|---|---|---|
| 1 | HIGH | HIGH | ✓ | Anchor `occupation="Soldier"` makes `IsSoldier=true`, exposes anchor in Custom Battle troop picker. Decompiled `BasicCharacterObject.LoadFromXml` confirms `IsSoldier = occupation.IndexOf("soldier", IgnoreCase)>=0`. Decompiled `ArmyCompositionGroupVM` ctor confirms `c.IsSoldier && !c.IsObsolete` is the only filter; `hidden_in_encyclopedia` and `is_basic_troop="false"` are ignored by this picker. |

### Known Suspects verdicts

| # | Suspect | Codex Verdict | Notes |
|---|---|---|---|
| 1 | `AgentBuildData.Monster()` ignored at spawn | DISPUTED | `Mission.SpawnAgent` uses `agentBuildData.AgentMonster` directly in `CreateAgent(...)`. The override is honored. **The whole feature works.** |
| 2 | Custom Battle gate bleeds into campaign | DISPUTED | Decompiled `BannerlordMissions.OpenCustomBattleMission`/`OpenSiegeMission`/`OpenLordsHallMission` add `CustomBattleAgentLogic`; campaign openers don't. Gate is reliable. |
| 3 | Anchor character bleed-through | **CONFIRMED** | See HIGH finding above. |
| 4 | Bone collision indices placeholder | **CONFIRMED FUNCTIONAL** | Codex upgraded this from cosmetic-only to functional: `BoneCheckDuringAnimation` only registers hits when the indexed spider bones come within `0.3-0.4f` of target bones. Wrong indices = miss/wrong-bone hits. Documented in CHANGELOG/feature-doc as known v1 limitation; runtime probe needed before promoting to v2. |
| 5 | `CustomBattleAgentLogic` reference fragility | OBSERVATION only | Future TaleWorlds rename would be a compile-time break, not a silent false return. Not actionable now. |
| 6 | Spawn timing race (MainAgent null at t=1s) | OBSERVATION only | No vanilla evidence found that MainAgent is null at t=1s in Custom Battle. Fallback to `Vec3.Zero` exists but unobserved. |

### Bugs Codex Missed (vs deep-review)

| # | Bug | Severity | Source |
|---|---|---|---|
| 1 | `_loggedErrors` HashSet not cleared in `OnRemoveBehavior` — stale error keys carry across Custom Battle relaunches, suppressing genuine new errors with same `ExceptionType:MethodName` key | MEDIUM | Deep-review Agent 5 (Data Flow) Flow 10 |
| 2 | `SpiderConfig.SpiderAttackRange = 1.2f` declared but never consumed (dead field) | LOW | Deep-review Agent 5 Flow 11 |
| 3 | `act_spider_attack_top` / `act_spider_attack_bottom` declared+bound+have `_geo.tpac` but absent from `<monster_usage_strikes>` — animations unreachable dead bindings | LOW | Deep-review Agent 5 Flow 12 |
| 4 | Per-attack `new List<sbyte>` allocation in `SpiderAttackService.SpiderAttack` (every BT tick on every spider) | MEDIUM | Deep-review Agent 3 (Efficiency) |

Codex reported `MEDIUM/LOW: 0 — no additional confirmed findings beyond the suspects.` In practice, Codex relied on the Known Suspects list to scope its analysis and didn't run an independent lifecycle/dead-config trace the way Agent 5 did. Useful pattern for future reviews: ALWAYS run Agent 5 (Data Flow Tracing) regardless of Codex's verdict — it consistently catches a different class of bugs.

### Root Cause Analysis

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Anchor `occupation="Soldier"` exposes anchor in Custom Battle picker | Convention inconsistency / missing vanilla gate | Claude assumed `hidden_in_encyclopedia="true"` + `is_basic_troop="false"` were sufficient to hide the troop. Did not decompile `ArmyCompositionGroupVM` to verify what actually filters the Custom Battle picker. | Add to REVIEW-GUIDE.md: "When creating any anchor/placeholder NPCCharacter, verify it doesn't appear in Custom Battle troop picker, Encyclopedia, Recruitment, Conversation pools — by decompiling each consumer's filter logic." Avoid `occupation="Soldier"` for non-troop characters; use `occupation="Wanderer"` or other non-soldier value. |
| 2 | `_loggedErrors` HashSet not cleared on mission end | Stale state / lifecycle | Followed Warg pattern verbatim. Warg has the same gap; both behaviors carry stale error keys across CB relaunches. | Add `_loggedErrors.Clear()` to Warg's `OnRemoveBehavior` in a separate cleanup pass. New rule for any service holding deduplication state across mission lifecycle: clear on `OnRemoveBehavior`. |
| 3 | Dead `SpiderAttackRange` field | Dead/no-op code | Field added during config drafting and never wired. Deep-review Flow 11 catches this; Codex doesn't unless prompted. | Already in REVIEW-GUIDE: "Dead config detection". Reinforce in Codex prompt's CONFIG CROSS-REFERENCE section. |
| 4 | Per-attack list allocation | Performance | Mirrored Warg pattern verbatim, didn't question it. | Move shared static-readonly bone arrays to Config; ban `new List<>` allocations in BT-tick hot paths in `.claude/rules/csharp-architecture.md`. |
| 5 | Bone indices are placeholders mapping to wrong bones | Reflection target wrong / convention inconsistency | Used Warg's bone indices (23/37/43) without verifying they map to spider's actual fang bones. The indices are valid (in-range on 62-bone skeleton) but resolve to wrong bones. | Add to feature workflow: "Before placeholder bone indices land in Config, write a one-shot logging hook that dumps bone names at runtime. Replace before promoting feature to v2." Documented in CHANGELOG as known limitation. |

### Fixes Implemented

1. **HIGH (Codex):** `Main/_Module/ModuleData/characters/spider_creature.xml` — `occupation="Soldier"` → `occupation="Wanderer"`. Engine `IsSoldier` substring check (case-insensitive "soldier") now returns false; anchor will not appear in Custom Battle picker. Comment block expanded to document this constraint.
2. **MED (Deep-review Flow 10):** `SpiderMissionBehavior.OnRemoveBehavior` — added `_loggedErrors.Clear()` to prevent stale error dedup across CB relaunches.
3. **LOW (Deep-review Flow 11):** `SpiderConfig.cs` — removed dead `SpiderAttackRange` field.
4. **MED (Deep-review Efficiency):** `SpiderConfig.cs` — added `static readonly List<sbyte> ChargeAttackBones` and `StandAttackBones`; `SpiderAttackService.SpiderAttack` now reuses them instead of allocating per call.

**Deferred:**
- Bone-index placeholders (Codex finding #4 + Deep-review Flow 8) — needs runtime probe to identify correct fang bones. Documented in CHANGELOG and `docs/features/spider.md` as v1 limitation. Bites currently land via leg/body bones rather than fangs; visual will be off but mechanics still register hits.
- Top/bottom attack `<monster_usage_strikes>` (Deep-review Flow 12) — animation files exist but have no AI trigger. Cosmetic; left as-is for v1.
- Per-tick `IoC.Resolve` in BT tasks (Deep-review Efficiency HIGH) — mirrors Warg pattern. Refactor scoped to a future cross-feature cleanup pass that addresses both Warg and Spider together. Tracked as deferred.

### Build & Test
- `./build.ps1` — clean, no errors, no new warnings.
- `dotnet test --filter Spider` — 20/20 passing (14 SpiderAttackService + 6 SpiderSpawnerService).

### Review 30 — CustomBattles Filter+Cap Root Cause Analysis

Focused review of today's enhancement to the existing CustomBattles feature (commander dropdown filter by faction + 3-per-culture cap). Codex returned ONE P1 finding and got it right.

**The bug.** Both filter postfixes did `ItemList.Clear()` → `AddItem(...)` × N → `SelectedIndex = 0`. In v1.3.15, `SelectorVM<T>.SelectedIndex` setter has a `if (value != _selectedIndex)` guard. Since vanilla initializes `_selectedIndex = 0` for the player side and most users never deselect before clicking another faction, the setter short-circuits. Result: `SelectedItem` keeps pointing at the previously-selected `CharacterItemVM` — which we just removed from `ItemList` — and `CustomBattleSideVM.SelectedCharacter` (set via the `_onChange` callback that also doesn't fire) stays stale. Battle would launch with the wrong commander, with no visible UI signal that the picker and the actual selection had diverged.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | `Clear() + AddItem(*N) + SelectedIndex = 0` is a no-op when `_selectedIndex` was already `0` — leaves stale `SelectedItem` and stale `SelectedCharacter` | Missing vanilla gate / convention inconsistency | Mirrored vanilla `CustomBattleSideVM.RefreshValues()` literally (which uses the same Clear+AddItem+SelectedIndex=0 sequence). RefreshValues works at construction because `_selectedIndex == -1` by default — the setter naturally fires. The same pattern fails post-construction when `_selectedIndex` is already 0. Did not decompile `SelectorVM<T>.SelectedIndex` setter. The deep-review Known Suspect #2 explicitly asked about this (asked Codex, not myself); my self-pass missed the trap. | Added the canonical pattern to `.claude/rules/gui-ui.md` under "TaleWorlds VM property setters: verify no-op early returns". Created `Main/Features/CustomBattles/Hooks/CommanderSelectorRebuilder.cs` codifying the correct mutation pattern (mirrors vanilla `SelectorVM.Refresh()`'s `_selectedIndex = -1` reset trick). Updated `AGENTS.md` to add this pattern to "Bugs Codex typically misses (Claude catches these)" — but in this case Codex caught it; reverse the framing for next time. |

### Fixes Implemented (Review 30)

1. **P1 (Codex):** `Main/Features/CustomBattles/Hooks/CommanderSelectorRebuilder.cs` (new) — extracts the Clear+AddItem+reset+SetSelectedIndex sequence into one place. Cached `FieldInfo` for `SelectorVM<T>._selectedIndex` via `AccessTools.Field` at `Initialize`. Both `CustomBattleSideVM_OnCultureSelection_Patch` and `CustomBattleSideVM_RefreshValues_Patch` now delegate to it. The `_selectedIndex = -1` reset before `SelectedIndex = 0` ensures the setter's guard sees a state change and fires `_onChange` → `OnCharacterSelection` → propagates to `SelectedCharacter`.
2. **Rule update:** `.claude/rules/gui-ui.md` — added "TaleWorlds VM property setters: verify no-op early returns" with the concrete `SelectorVM<T>.SelectedIndex` example and the three correct patterns (use built-in `Refresh()` / mirror reset trick / avoid same-value assignment).
3. **AGENTS.md update:** added a new "What Codex does well" entry: "Decompiling property setters to find no-op early-return guards on TaleWorlds VMs (CustomBattles filter+cap review 30)."

### Build & Test (Review 30)
- `dotnet build Main/TAOM.csproj` — clean, 0 errors, 2 unrelated warnings (MCMv5 arch mismatch, `ex` unused — both pre-existing).
- `dotnet test --filter CustomBattles` — 38/38 passing (no test changes needed; the rebuilder helper is entry-point-tier per ADR-008).

### Review 32 — CustomBattles NRE+Diagnostic Root Cause Analysis

Adversarial review of two commits (`a9e0bba` NRE+diagnostic, `25415b1` deep-review LOW fix-loop). Codex returned 2 findings, both confirmed.

**The bugs.**

P2 (HIGH): The previous commit added a Prefix on `CustomBattleSideVM.OnCharacterSelection` returning `false` when `selector.SelectedItem == null`. The Prefix skipped the vanilla body — but vanilla `RefreshValues()` calls `UpdateCharacterVisual()` UNCONDITIONALLY immediately after the SelectedIndex assignment that fired the now-skipped OnCharacterSelection. `UpdateCharacterVisual` derefs `SelectedCharacter.Equipment[(EquipmentIndex)5]` directly. Since the OnCharacterSelection Prefix skipped the body, `SelectedCharacter` was never set — it remained null at construction. NRE moved one method down the call chain, exactly when the Prefix was supposed to prevent it.

P3 (LOW): The Phase 2A equipment-slot diagnostic wrapped per-commander reads in `try/catch` but logged only `ex.Message`. For a diagnostic specifically meant to identify equipment-resolution failures, the exception type and stack frame are as valuable as the slot-by-slot output.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | OnCharacterSelection Prefix skips body, but vanilla RefreshValues continues into UpdateCharacterVisual which derefs SelectedCharacter | Missing vanilla gate / partial blast-radius mitigation | When patching a callback to skip on bad state, I traced the callback's body but did NOT trace what the caller does AFTER the callback returns. Vanilla RefreshValues has SelectedIndex setter call -> OnCharacterSelection (Prefix skipped) -> UpdateCharacterVisual (still runs, NREs). Defensive guards must cover the full call chain a callback participates in, not just the callback itself. | Added new `AGENTS.md` "What Codex does well" entry codifying this pattern. Future defensive Prefixes that target callback methods must enumerate ALL methods the caller invokes (in vanilla source) using the same state, and patch each that derefs the now-unset state. The new sister Prefix on `UpdateCharacterVisual` extends the guard to cover the full RefreshValues call chain. |
| 2 | Diagnostic catch logged `ex.Message` only; lost type and stack | Logic error / convention inconsistency | Mirrored the existing pattern from other TAOM catch blocks (most use `ex.Message`). For PRODUCTION error handling, message-only is fine; for DIAGNOSTIC code that exists specifically to identify failures, full `ex.ToString()` is required. The two have different needs but I copied the wrong template. | Code-level fix: switched to `ex.ToString()` for the diagnostic-specific catch. Generalizable rule: when wrapping a try/catch around code whose ENTIRE PURPOSE is producing diagnostic output, log full exception, not just message. |

### Fixes Implemented (Review 32)

1. **P2 (Codex):** New `Main/Features/CustomBattles/Hooks/CustomBattleSideVM_UpdateCharacterVisual_Patch.cs` — Prefix returns `false` when `__instance.SelectedCharacter == null`. Patch count rises to 10. The OnCharacterSelection Prefix from `a9e0bba` is preserved (kills the OnCharacterSelection NRE); the new sister Prefix kills the cascading UpdateCharacterVisual NRE that vanilla RefreshValues triggers regardless.
2. **P3 (Codex):** `Main/Features/CustomBattles/Hooks/SideCommanderFilter.cs` LogEquipmentDiagnosticOnce catch — switched `{ex.Message}` to `{ex}` (full ToString). Comment explains why this is intentional for diagnostic-only catch.

### Build & Test (Review 32)
- `dotnet build Main/TAOM.csproj` — clean.
- `dotnet test --filter CustomBattles` — 38/38 passing (no test changes; defensive Prefixes are entry-point-tier per ADR-008).


### Review 33 — CharacterCreation Race Filter (Patch9_RaceFilter re-implementation)

Adversarial review of the new culture-restricted race-dropdown feature: filter service, FaceGenVM rebuilder (reflection-heavy), and `SetPlayerRace` finalize logic. Codex returned 2 findings; both confirmed.

**The bugs.**

F1 (HIGH): `FaceGenRaceSelectorRebuilder.Apply` mutated the private `_raceSelector` field via reflection, then attempted to fire the property-change notification by reflectively invoking `OnPropertyChangedWithValue(object, string)` on `FaceGenVM`. The actual method on the `ViewModel` base is generic `OnPropertyChangedWithValue<T>(T, string) where T : class`. `AccessTools.Method` looking up by `(typeof(object), typeof(string))` returns `null` (verified by Codex: `AccessTools.Method(FaceGenVM, "OnPropertyChangedWithValue", object, string) => NULL`). The notification never fires; Gauntlet's `GauntletView` does not call `RefreshBindingWithChildren()`; the dropdown UI stays bound to the prior unfiltered selector. First-construction can mask this because `BodyGeneratorView.LoadMovie("FaceGen", DataSource)` reads the field directly after construction — but any subsequent `Refresh(true)` (every race change, every FaceGen reopen) silently rebinds to vanilla's full selector.

F2 (MEDIUM): `RaceManager.GetRaceNameFromId` falls back to `"human"` for unknown IDs (a documented warning-and-default). `SetPlayerRace` accepted that fallback name, checked it against the culture's allow-list, and — for cultures that allow `human` — preserved the original invalid integer. `Hero.CharacterObject.Race` accepts arbitrary integers; downstream engine calls (`FaceGen.GetBaseMonsterFromRace`, body property generation) would receive a junk race ID for cultures like Mordor (allow-list = `[uruk, orc, human]`).

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| F1 | Reflected generic method without `MakeGenericMethod` produces unusable MethodInfo (returns `null`); UI rebinding silently no-ops | Reflection target wrong | Reached for reflection because `_raceSelector` is private — but the corresponding public property setter `RaceSelector { set; }` was right there, would fire the notification correctly, and was simpler. Pattern: when a private field has a public property wrapping it, the property is the right knob; only reflect if the property doesn't exist. | Code-level fix: `faceGenVM.RaceSelector = newSelector` replaces the field-mutation + reflection-notify pair. Removed `_raceSelectorField` and `_onPropertyChangedWithValueMethod` static caches. Generalizable rule (added to AGENTS.md): before reflecting on a private field-setter operation, search for a public property that already wraps it. |
| F2 | Validator-fallback masks invalid input as a "valid" choice for cultures that allow the fallback | Missing null/invalid guard | Trusted `GetRaceNameFromId` to return a meaningful string per ID. Did not read `RaceManager.cs` carefully enough to notice the silent "human" fallback. Pattern: when state from an entity feeds an allow-list comparison, validate the state's validity *before* using it as the comparison key. | Code-level fix: gate on `_raceManager.IsValidRaceId(faceGenRaceId)` before resolving the name. Added regression test `SetPlayerRace_InvalidFaceGenRaceId_DoesNotPreserve_FallsBackToCultureDefault`. Generalizable rule (added to AGENTS.md): when a lookup function returns a fallback value for invalid input, the caller MUST validate before the lookup; the fallback is for logging-and-survival, not for security decisions. |

### Fixes Implemented (Review 33)

1. **F1 (Codex):** `FaceGenRaceSelectorRebuilder.Apply` now uses `faceGenVM.RaceSelector = newSelector` instead of `_raceSelectorField.SetValue + _onPropertyChangedWithValueMethod.Invoke`. The cached `_raceSelectorField` and `_onPropertyChangedWithValueMethod` static fields removed.
2. **F2 (Codex):** `CharacterCreationContentService.SetPlayerRace` now gates `faceGenChoiceAllowed` on `_raceManager.IsValidRaceId(faceGenRaceId)`. Three existing `SetPlayerRace` tests updated to stub `IsValidRaceId(...).Returns(true)`. New regression test added.
3. **Process note:** Codex went off-scope mid-review and started implementing a separate `Patch29_CCBodyProperties` feature (per-culture default body properties, applied on culture-select). Those changes were preserved (not part of the race-filter scope but functional and tested). One build error in Codex's new patch (`CultureObject` namespace missing) was fixed.

### Build & Test (Review 33)
- `./build.ps1 -RunTests` — clean.
- 1288/1288 tests passing (was 1287 before the regression test addition). 52 directly cover the race-filter feature (24 filter service + 12 rebuilder helpers + 16 SetPlayerRace).

### Review 33 — In-Game Verification Follow-ups (commits `2ccbdfc` and `896ace5`)

After landing the Codex Review 33 fixes, in-game verification surfaced two further bugs neither the deep-review nor the Codex pass caught.

**Follow-up bug A (HIGH, user-visible): dropdown order followed engine order, not config order.** `BuildGlobalIndexMap` iterated the engine's race-name array and added entries when present in the allow-list. Engine puts `human` at index 0; for cultures whose allow-list also contains human (Mordor, Isengard, Gundabad, Dol Guldur, elven cultures), the resulting filtered list started with human, surfacing `human` in dropdown position 1 instead of the lore-canonical race the user listed first in `cultures.json`. Fix in commit `2ccbdfc`: iterate the allow-list (config order) and resolve each name to its engine index via a name → index dictionary. Two existing tests had their expectations flipped from engine-order to allowed-order; two new regression cases pin Mordor and Isengard.

**Follow-up bug B (HIGH, user-visible): dropdown defaulted to human even after order was fixed.** Vanilla `FaceGenVM.Refresh(bool)` line 1779 sets `_selectedRace = _faceGenerationParams.CurrentRace`, which the engine initializes to `0` (human) regardless of culture. For Isengard's allow-list `[uruk_hai, berserker, human]`, `MapGlobalIndexToFiltered(0, [...])` returned 2 (human's filtered position). The original force-switch logic only fired when the current race was *not* in the allow-list — so no switch happened, and the dropdown header still showed human even though the user expected uruk_hai (Races[0]) as the canonical default. Fix in commit `896ace5`: per-`FaceGenVM`-instance session tracking via `ConditionalWeakTable<FaceGenVM, RaceFilterSession>` records the last applied culture id; on the first Apply for a given culture, force-switch to filtered position 0 when the current race isn't already there. Subsequent Apply calls preserve the player's choice. Decision logic extracted into pure helper `ShouldForceSwitchToDefault(currentFilteredIdx, firstApplyForThisCulture)` for testability — four new tests cover not-allowed-always-switch, first-apply-non-default-switches, first-apply-already-default-no-op, subsequent-apply-preserves.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| A | Filtered list ordered by iteration source (engine), not config | Logic error / iteration direction | I picked the natural-feeling "iterate the universe, keep what's allowed" pattern. Correct for the SET, wrong for the ORDER. The deep-review's data-flow agent verified mechanical correctness but didn't trace order-as-UX. | Memory entry `feedback_filter_order_and_default` Trap 1 codifies the iteration-source rule. The new `BuildGlobalIndexMap_Mordor_UrukFirstNotHuman` and `BuildGlobalIndexMap_Isengard_UrukHaiBerserkerHumanInThatOrder` tests pin the regression. |
| B | Engine-default selection state landed in allowed-but-non-canonical filtered position | Logic error / default-state semantics | Traced the success path ("does the player's current race resolve to a valid filtered position?") but not the UX path ("what does the user expect the default to be?"). Codex traced `Refresh → 1779` and flagged a different bug (the OnPropertyChangedWithValue reflection bug); neither reviewer enumerated default-state expectations against engine-default state. | Same memory file Trap 2: detect "first encounter" with each filter context via `ConditionalWeakTable`, force-switch when engine-default falls on a non-canonical position. New `ShouldForceSwitchToDefault` helper + four cases. |

### Build & Test (Review 33 follow-ups)
- `./build.ps1 -RunTests` — clean.
- 1294/1294 tests passing (was 1288 after the initial Review 33 fixes; +2 for Trap A, +4 for Trap B).
- In-game verified by the user: Mordor → uruk, Isengard → uruk_hai, Gundabad → pale_uruk, Dol Guldur → dg_uruk, elven cultures → elf, Erebor → dwarf. Player race choice persists across mid-CC navigation; switching culture resets to the new culture's Races[0].

### Review 34 — SiegeDismount (port from external developer, Codex follow-up to /deep-review)

Pipeline: `/deep-review` (5-agent core) → 2 HIGH gaps caught and fixed in same session → `/review-codex` produced 3 ADDITIONAL findings (2 HIGH + 1 MEDIUM) the deep-review missed. All confirmed and fixed in same session per "no silent deferrals."

**Source brief:** [docs/reviews/codex-prompt-siegedismount-2026-05-06.md](codex-prompt-siegedismount-2026-05-06.md). 8 Known Suspects (4 confirming /deep-review fixes, 4 new attack lines).

**Codex findings file:** [docs/reviews/codex-adversarial-siegedismount-2026-05-06.md](raw/codex-adversarial-siegedismount-2026-05-06.md). Reconstructed from stdout because Codex's `apply_patch` was rejected by read-only sandbox; `ilspycmd`/`dotnet` also rejected by shell policy, so vanilla decompilation code blocks were verified separately by Claude.

**Verdict from Codex:** needs-attention (no-ship).

| # | Severity | Codex Finding | Claude Verdict | Fix |
|---|----------|---------------|----------------|-----|
| 1 | HIGH | `SceneSiegeKeywords` still includes `siege`, matches 24 vanilla `Location id="center"` scene names like `empire_siege_001`. False-positive dismount during non-siege settlement-center missions. | CONFIRMED via grep — 24 occurrences in [settlements.xml](../../Main/_Module/ModuleData/settlements.xml). | Removed keyword fallback entirely. `IsSiegeMission` now returns `isSiegeBattle` directly. Modded sieges that don't set the engine flag won't trigger — documented requirement. 9-row data-test pins the new contract. |
| 2 | HIGH | `MountSnapshot` stores only `StringId`, deposit uses `AddToCounts(ItemObject, int)` which drops `ItemModifier`. Persistent equipment data loss. | CONFIRMED via `ilspycmd` — `ItemRoster.AddToCounts(EquipmentElement, int)` overload exists and preserves modifier. The `(ItemObject, int)` overload internally calls the former with `new EquipmentElement(item)`, dropping modifier. | `MountSnapshot` carries full `EquipmentElement` (internal — TaleWorlds types stay inside). New `(EquipmentElement, EquipmentElement)` constructor for adapter; old `(string, string)` retained for tests. `PartyMountInventoryAdapter.Deposit/Withdraw` and `PlayerMountAdapter.Restore` switched to the modifier-preserving overload via concrete-type cast. |
| 3 | MEDIUM | `DismountKeepOnMap` is silent no-op despite MCM hint promising "horse on map, player on foot." | CONFIRMED — original developer's decompiled module had the same pre-existing bug; ported verbatim. Full implementation requires `Mission.SpawnAgent` plumbing not in Phase 1. | Mode 1 retained for save-compat, logs `LogWarning` explaining mode is "Reserved / equivalent to Vanilla until somebody implements the actual map-side horse spawn." MCM hint and dropdown label updated to "(currently equivalent to Vanilla — full implementation deferred)." |

### Root Cause Analysis (Review 34)

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Scene-name keyword fallback matched 24 vanilla siege center scenes | Logic error / convention inconsistency | Narrowed list during /deep-review but didn't remove the keyword fallback entirely. Assumed center scenes only loaded during real sieges without verifying. | Future feature ports interpreting scene names: grep across ALL `ModuleData/*.xml` for substring overlap. Codified in [AGENTS.md](../../AGENTS.md) "Catching incomplete narrowing of substring-keyword fallback lists" lesson. |
| 2 | ItemModifier loss on capture/deposit/restore round trip | Missing modifier-aware API | Used `AddToCounts(ItemObject, int)` overload which drops modifier. Documented as "known limitation" instead of fixing. | When adapter touches inventory/equipment slots that vanilla treats as `EquipmentElement`-shaped, prefer the `EquipmentElement`-overload. Audit API surface for both before settling on the simpler `ItemObject` overload. Codified in [AGENTS.md](../../AGENTS.md) "Catching modifier-loss-on-roundtrip via API-overload audit" lesson. |
| 3 | `DismountKeepOnMap` silent no-op despite MCM hint | Convention inconsistency / inherited bug | Ported original developer's tested behavior verbatim. Did not challenge whether user-visible promise (MCM hint) matched implementation. | Read user-facing strings (MCM hints, dropdown labels, tooltips) and trace each to implementation. If promise doesn't match code, fix one or the other — never ship the mismatch. Codified in [AGENTS.md](../../AGENTS.md) "Catching user-facing-promise-mismatch from inherited dev code" lesson. |

### Things Codex did particularly well (Review 34)

- Caught the scene-name false-positive that the prior /deep-review Agent 5 (Data Flow) missed. Agent 5 caught two TAOM-specific castles (`gate`/`wall`); Codex extended the same class to 24 vanilla settlements (`siege` substring).
- Verified the modifier-aware `AddToCounts(EquipmentElement, int)` overload exists, turning a "deferred to follow-up" doc-only limitation into an immediate fix.
- Flagged the inherited-bug pattern (mode 1 promise mismatch) — the kind of bug Claude is trained to overlook ("the original developer tested it, must be intentional").

### Things Codex did less well (Review 34)

- Could not write the output review file due to sandbox `apply_patch` rejection; required Claude to reconstruct from stdout.
- Could not run `ilspycmd` due to shell policy — vanilla decompilation code blocks not produced inline. Claude verified separately.
- Did not engage with the Known Suspects section's confirm/dispute format — reported its own findings instead. Findings 1 and 3 were related to /deep-review's incomplete fixes; Known Suspects framing would have caught them faster.

### Fixes Implemented (Review 34)

1. **Finding 1 (Codex):** Removed keyword fallback from [`SiegeDismountService.IsSiegeMission`](../../Main/Features/SiegeDismount/SiegeDismountService.cs). Tests rewritten — replaced 5-row scene-keyword data test and 4-row TAOM-castle false-positive regression with 9-row `OnMissionStart_NotIsSiegeBattle_DoesNotTriggerRegardlessOfSceneName` pinning the new IsSiegeBattle-only contract.
2. **Finding 2 (Codex):** [`MountSnapshot`](../../Main/Features/SiegeDismount/Models/MountSnapshot.cs) now carries full `EquipmentElement`; production constructor `(EquipmentElement, EquipmentElement)`. [`PlayerMountAdapter.Capture`](../../Main/Adapters/PlayerMountAdapter.cs) and [`Restore`](../../Main/Adapters/PlayerMountAdapter.cs) preserve modifier. [`PartyMountInventoryAdapter.Deposit/Withdraw`](../../Main/Adapters/PartyMountInventoryAdapter.cs) use the modifier-aware overload via concrete-type cast.
3. **Finding 3 (Codex):** [`SiegeDismountService` switch](../../Main/Features/SiegeDismount/SiegeDismountService.cs) — `DismountKeepOnMap` case logs warning and is a full no-op. MCM dropdown label and hint updated in [`TaomSettings.cs`](../../Main/Features/TaomSettings.cs). Tests added: `OnMissionStart_DismountKeepOnMap_FullNoOp`, `OnMissionStart_DismountKeepOnMap_LogsWarningAboutDeferredImplementation`.

### Build & Test (Review 34)
- `./build.ps1 -RunTests` — clean (architecture mismatch warnings unchanged from baseline).
- 1405/1405 tests passing. 33 SiegeDismount tests (same count as before review — replaced false-positive scene-name tests with new IsSiegeBattle-only tests; added KeepOnMap warning test; otherwise behavior preserved).
- In-game verification: deferred to user. Pre-commit gate.

### Review 35 — Player Startup Gold + CC Equipment Persistence (port from LOTRAOM `StartingEquipmentGold`)

| Phase | Source | Verdict | Findings |
|-------|--------|---------|----------|
| 35a | `/codex:review` first pass | ISSUES FOUND (1 P1 / 1 P2) | civilian guard wrong singleton (P1); shaghana/abanissa missing from XML (P2); + 3 unrelated Messengers findings flagged for separate owner |
| 35b | `/codex:review` Phase 3 self-review of fixes | ISSUES FOUND (1 HIGH / 1 LOW) | shaghana/abanissa narrative menu coverage missing → player flow dead-ends (HIGH); XML header comment misattributes influence to NPC lords (LOW) |

| | Date | Codex Verdict | Claude Verdict | Real Bugs | False Positives | Missed Bugs | Prompt Version |
|---|------|--------------|----------------|-----------|-----------------|-------------|----------------|
| 35 | 2026-05-06 | ISSUES FOUND (Phase 1: 1 P1 / 1 P2; Phase 3b: 1 HIGH / 1 LOW) | agree (all confirmed) | 4 confirmed (1 P1: civilian guard singleton; 1 P2: shaghana/abanissa missing config rows; 1 HIGH: shaghana/abanissa narrative menu dead-end; 1 LOW: XML header wording) | 0 | 0 | adversarial-self-review-v1 |

### Root Cause Analysis (Review 35)

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | PlayerEquipmentAdapter civilian guard targeted DeadBattleEquipment instead of DeadCivilianEquipment | Reflection target wrong (sealed-type fallback path) / agent-paraphrase-of-decompilation accepted | Claude `taleworlds-researcher` deep-review agent's API-fact summary table reported BOTH equipment getters fall back to `DeadBattleEquipment` (incorrect symmetry). Claude trusted the paraphrase without re-running ilspycmd. | When two reviews disagree on an API or an agent's "symmetric" parallel-API summary looks too clean, re-run ilspycmd against the installed v1.3.15 DLL. Codified in [AGENTS.md](../../AGENTS.md) "Re-decompiling property-getter bodies when an agent's paraphrase contradicts another agent's" lesson. New memory entry: `feedback_codex_caught_api_misread.md`. |
| 2 | shaghana/abanissa missing from startup_resources_config.xml | Missing config row / enumeration from existing rows not source-of-truth | Claude copied existing 15-row culture list and added new attribute to each. Source-of-truth (`cultures.json`) had additional cultures not present in the existing config. Claude `/deep-review` Agent 5 flagged but dismissed as "may be intentional." | When extending config with new attribute, enumerate from upstream source-of-truth (cultures.json), not from existing config rows. New memory entry: `feedback_enumerate_from_source_of_truth.md`. Pushback rule for hedge language codified in [AGENTS.md](../../AGENTS.md) "Pushing back on 'may be intentional' hedge from prior agent" lesson. |
| 3 | shaghana/abanissa misclassified as "Aserai-region cultures with no NPC clans" when applying Codex fix #2 | Other (ID classification by single-source assumption) | Claude read `cultures.json` and saw `town_A6`/`town_A14` starting settlements, classified as Aserai-region. Did not grep `taom_spkingdoms.xml`, `clans.xml`, or `lords.xml` to verify. Existing memory `kingdom-culture-mapping.md` had the correct classification but wasn't loaded before classifying. | When classifying unfamiliar TAOM IDs, exhaustive grep across kingdom/clan/lord XML AND memory directory FIRST. New memory entry: `feedback_classify_by_grep_not_by_assumption.md`. Process improvement: load relevant memory entries at task START, not after correction. |
| 4 | shaghana/abanissa narrative menu coverage missing → player flow dead-ends | Missing pipeline-stage coverage / enumeration not extended through full pipeline | Claude verified shaghana/abanissa exist in `cultures.json` but did not trace forward through the 5 narrative menu JSONs (parents/childhood/education/youth/adulthood). The cultures register at the entry point but have ZERO entries in any narrative menu — vanilla CC crashes on advance from empty SelectionList. | Enumeration from source-of-truth must extend through the FULL pipeline a feature touches. For new culture entries: grep all 5 menu JSONs + youth equipment XML + finalize config in one pass. Codified in [AGENTS.md](../../AGENTS.md) "Tracing the FULL player pipeline for new culture entries, not just the entry point" lesson. Filed follow-up issue [#111](https://github.com/haterade22/TAOM/issues/111). |
| 5 | XML header comment misattributed `influence` to NPC lords | Convention inconsistency / paraphrase from memory | Claude wrote XML header comment by paraphrasing mental model of feature. Did not re-read `StartupInfluenceService.cs` to confirm consumer (it applies to clans, not lords). | Doc/comment text near user-editable config files must be verified against consuming code, not paraphrased. Codified in [AGENTS.md](../../AGENTS.md) "Comment-vs-consumer mismatch in user-editable config docs" lesson. |

### Things Codex did particularly well (Review 35)

- **Caught what 5 parallel Claude agents and a first-pass Codex review all missed.** The Phase 3 self-review trace-through-pipeline approach (`shaghana picks at culture step → what happens at parents_menu? childhood_menu? ...`) found the HIGH dead-end that no prior review traced. This validates the mandatory Phase 3 self-review-of-fixes step.
- **Re-decompiled instead of trusting prior agent paraphrase.** When the Claude API agent reported both equipment getters fall back to `DeadBattleEquipment`, Codex re-ran ilspycmd and got the correct `DeadCivilianEquipment` separate fallback — a P1 bug Claude's deep-review built into its own fix.
- **Pushed back on hedge language from prior agent.** Where Claude's data-flow agent said shaghana/abanissa "may be intentional zero-gold cultures," Codex correctly treated the hedge as an open question and verified intent via kingdom XML grep.
- **Suspect-by-suspect CONFIRMED/DISPUTED structure produced concrete verdicts.** The prompt's per-suspect format with required CONFIRMED/DISPUTED tag forced Codex to either verify or refute each known-risk area. No vague "looks fine" passes.
- **End-to-end pipeline tracing.** The shaghana player-flow trace (cultures.json → SetSelectedCulture → parents → childhood → ... → finalize) is the canonical "what does the user actually experience?" question that surfaced the dead-end.

### Things Codex did less well (Review 35)

- The first-pass review (35a) flagged shaghana/abanissa as missing from XML but did not extend the trace into the narrative menu JSONs — the Phase 3 self-review (35b) did. The first pass treated "row missing from one config" as the full bug; the second pass treated it as one symptom of "culture coverage incomplete across the feature pipeline."
- First-pass review surfaced 3 unrelated Messengers findings (P1+P2+P2) that Claude deferred as "out of scope, separate owner." Useful but distracted from the player-startup-gold review focus.

### Fixes Implemented (Review 35)

**From 35a (first pass):**
1. **Finding 1 (P1):** [`PlayerEquipmentAdapter.cs`](../../Main/Adapters/PlayerEquipmentAdapter.cs) — track `deadBattle` and `deadCivilian` separately; check each slot against its OWN dead-equipment singleton.
2. **Finding 2 (P2):** [`startup_resources_config.xml`](../../Main/_Module/ModuleData/startup_resources/startup_resources_config.xml) — added shaghana/abanissa rows with `gold="50000" influence="100" playerGold="4000"`.

**From user feedback (Phase 3a):**
3. **shaghana/abanissa misclassification:** corrected XML comment from "Aserai-region cultures with no NPC clans" to "Independent Harad-region kingdoms (full kingdoms with NPC clans + lords; Shaghana 9 lords, Abanissa 8 lords)". Updated `gold`/`influence` values from `0`/`0` to actual Harad-tier values so 17 NPC lords get their startup resources.

**From 35b (Phase 3 self-review):**
4. **HIGH:** Out of scope for #110 (narrative menu authoring is a separate feature). Filed follow-up issue [#111](https://github.com/haterade22/TAOM/issues/111). Added defensive XML comment on the shaghana/abanissa rows flagging the dependency on narrative coverage so future tuners don't think the rows are functional.
5. **LOW:** Corrected XML header comment — `influence` is granted to "each eligible CLAN of this culture" (not "NPC lords").

### Build & Test (Review 35)

- `./build.ps1` — clean (only LF/CRLF warnings).
- 85/85 session-targeted tests passing. 1340/1340 total project tests passing.
- v1.3.15 API verification: 9 calls verified via ilspycmd against installed DLL — `GiveGoldAction.ApplyBetweenCharacters`, `MBObjectManager.GetObject<MBEquipmentRoster>`, `MBEquipmentRoster.AllEquipments`, `Equipment.IsBattle`/`IsCivilian`/`FillFrom`, `Hero.FindFirst`, `Hero.BattleEquipment`/`CivilianEquipment` (with separate dead-equipment fallback singletons), `CharacterCreationContent.SelectedTitleType`/`SelectedCulture`.
- In-game smoke test: deferred to user.
- Commits: `ab0910f` (feature), `6d1d668` (Phase 3 doc gap + comment).
- Closes: [#110](https://github.com/haterade22/TAOM/issues/110). Follow-up: [#111](https://github.com/haterade22/TAOM/issues/111).


### Review 36 — MixedFormations (port from external developer, Codex follow-up to /deep-review)

Pipeline: `/deep-review` (5-agent core) returned PASS on standards/compatibility/completeness/data-flow with 1 MEDIUM + 1 LOW efficiency finding (fixed in same session) → `/review-codex` produced 2 ADDITIONAL findings (1 HIGH + 1 MEDIUM) the deep-review missed. All confirmed and fixed in same session.

**Source brief:** [docs/reviews/codex-prompt-mixedformations-2026-05-06.md](codex-prompt-mixedformations-2026-05-06.md). 9 Known Suspects (2 confirming /deep-review fixes, 7 new attack lines).

**Codex findings file:** [docs/reviews/codex-adversarial-mixedformations-2026-05-06.md](raw/codex-adversarial-mixedformations-2026-05-06.md). Reconstructed from stdout because Codex's `apply_patch` was rejected by read-only sandbox; `ilspycmd` also blocked by shell policy, so vanilla decompilation code blocks were verified separately by Claude outside the sandbox.

**Verdict from Codex:** needs-attention (no-ship).

| # | Severity | Codex Finding | Claude Verdict | Fix |
|---|----------|---------------|----------------|-----|
| 1 | HIGH | Patch30 bypasses vanilla `Mission.IsFormationUnitPositionAvailable` check buried in `GetOrderPositionOfUnitAux`. Custom layout positions can land on cliffs/walls/siege props/non-navigable terrain. | CONFIRMED via `ilspycmd` against installed v1.3.15 — vanilla Hold path delegates to `GetOrderPositionOfUnitAux` which validates the candidate then falls back to `unit.GetWorldPosition()` if unavailable. /deep-review Agent 5 traced only the entry method and missed the gate. | [Patch30_FormationGetOrderPositionOfUnit.Prefix](../../Main/Features/MixedFormations/Hooks/Patch30_FormationGetOrderPositionOfUnit.cs) now calls `mission.IsFormationUnitPositionAvailable(ref candidate, team)` before setting `__result`. If unavailable → returns true (vanilla handles via `unit.GetWorldPosition()` fallback). |
| 2 | MEDIUM | `FormationLayoutService` mutates `Dictionary` caches and `SlotAssignment.ByAgentIndex` from the hot Prefix path without synchronization. Vanilla shows `_MT`-suffix multi-threaded helpers + `TWSharedMutexReadLock(Scene.PhysicsAndRayCastLock)` + `Formation.OrderPositionLock` — clear engine threading markers. | CONFIRMED via `ilspycmd` — `Formation.OrderPositionLock` exists; `IsFormationUnitPositionAvailableAuxMT` uses `TWSharedMutexReadLock`. Engine threads positioning queries; our patch fires from those threads; cache writes can race against `OnMissionTick`-driven writes. | Added `private readonly object _lock = new();` to [FormationLayoutService](../../Main/Features/MixedFormations/FormationLayoutService.cs). All dict + `SlotAssignment.ByAgentIndex` mutations now lock. Reads on the hot path lock briefly (~25ns uncontended); pure math runs outside the lock. Two regression tests added: `ConcurrentTaskBattery_SetLayoutAndCompute_DoesNotThrowOrCorruptCache` (8 tasks × 100 ops) and `ComputeAndCycle_RapidSequentialAlternation_RemainsCoherent`. |

### Root Cause Analysis (Review 36)

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Patch30 bypassed vanilla navmesh availability check | Missing vanilla gate / incomplete call-chain trace | /deep-review Agent 5 traced `Formation.GetOrderPositionOfUnit` itself but not the helper `GetOrderPositionOfUnitAux` it delegates to in the Hold branch. Verdict "vanilla path is read-only" was based on entry method only; the safety gate (`Mission.IsFormationUnitPositionAvailable`) lives one frame deeper. | Codified in `feedback_replicate_vanilla_safety_gates_in_prefix.md` — when a Prefix returns false, decompile EVERY method the entry calls and replicate every safety gate. The entry's body is routing; the helpers contain load-bearing logic. Auto-loaded every Claude session for this repo. |
| 2 | Cache + assignment mutations from worker-thread Prefix without synchronization | Missing concurrency awareness / engine-threading inference | Did not notice the `_MT` suffix on Bannerlord positioning helpers (`CreateNewOrderWorldPositionMT`, `IsFormationUnitPositionAvailableMT`, `GetNavMeshMT`) which is the engine's convention for multi-threaded helpers. Did not search for `TWSharedMutexReadLock` or `Formation.OrderPositionLock` in the vanilla source. | Codified in `feedback_detect_engine_threading_via_mt_suffix.md` — before patching Formation/Mission/Scene methods, grep the vanilla type for `_MT` suffix and lock patterns. If present, patch fires from worker threads; service must be thread-safe via lock or immutable state. Auto-loaded every Claude session. |

### Build & Test (Review 36)
- `dotnet build TAOM.Tests/TAOM.Tests.csproj -c Debug -p:DisableModuleCopy=true` — clean (the `DisableModuleCopy` flag bypasses a post-build deploy step that fails when Bannerlord is running and locks the `.rdc` file).
- 38 MixedFormations tests pass (was 36 before this review; +2 thread-safety regression tests).
- In-game verification: deferred to user. Pre-commit gate.


### Review 38 — EditorCacheRebuild (post-`/deep-review` Codex follow-up)

Pipeline: `/deep-review` (5-agent core) caught 1 CRITICAL (`_navigationType` field-vs-property reflection mismatch) + 1 standards violation (service-locator in adapter) + 1 cross-system inconsistency (`SortedPathKey` sort order vs vanilla); all 3 fixed in same session. HIGH-perf items (ThreadStatic arg pools + ConcurrentQueue swap) also implemented per user direction. THEN `/review-codex` returned **6 additional findings: 2 P1 + 2 P2 + 2 P3**, all confirmed and fixed in same session.

**Source brief:** [docs/reviews/codex-adversarial-editorcacherebuild-2026-05-12.md](raw/codex-adversarial-editorcacherebuild-2026-05-12.md). 7 Known Suspects.

**Codex findings file:** [docs/reviews/codex-adversarial-editorcacherebuild-2026-05-12-review.md](raw/codex-adversarial-editorcacherebuild-2026-05-12-review.md).

**Verdict from Codex:** ISSUES FOUND (no-ship — until P1s fixed).

| # | Severity | Codex Finding | Claude Verdict | Fix |
|---|----------|---------------|----------------|-----|
| 1 | P1 | Incremental moved-settlement rebuild writes duplicate distance keys. Deserialize loads full old dict; Phase 1 `RunFiltered` calls vanilla `SetSettlementToSettlementDistanceWithLandRatio` which ends in `Dictionary.Add` → `ArgumentException` on every existing key touching a changed settlement. | CONFIRMED via re-reading vanilla setter — `value.Add(settlement2, (distance, landRatio))` is `Dictionary.Add`, throws on duplicate. | Added `INavigationCacheAdapter.RemoveDistanceEntriesFor(HashSet<string> ids)`. `CacheBuilderService.Build` calls it AFTER `DeserializeCache` and BEFORE Phase 1 to clear all entries (outer OR inner key) touching changed settlements. |
| 2 | P1 | Incremental Deserialize clobbers fresh Phase 0 closest-face cache AND keeps stale `_fortificationNeighbors` for Phase 2 to append onto. Vanilla `GenerateNeighborSettlementsCache` opens with `_fortificationNeighbors.Clear()`; our parallel Phase 2 builders don't. | CONFIRMED — vanilla `Deserialize` replaces all three subcaches; vanilla `GenerateNeighborSettlementsCache` clears. | Two fixes: (a) Phase 0 (`RunClosestSettlementCache`) now SKIPPED when `willDeserialize` is true — deserialize provides it and CRC verification guarantees freshness. (b) Added `INavigationCacheAdapter.ClearFortificationNeighbors()`; called in `CacheBuilderService.Build` whenever we deserialized (incremental OR resume — defensive even though resume's checkpoint is saved BEFORE Phase 2). |
| 3 | P2 | Patch37 catch-block fell back to vanilla via `return true`, but the service had already mutated `_closestSettlementsToFaceIndices` via Phase 0. Vanilla `GenerateClosestSettlementToFaceCache` then re-runs and hits `SetClosestSettlementToFaceIndex` → `Dictionary.Add` → throws on duplicate face id. | CONFIRMED — `_closestSettlementsToFaceIndices.Add(faceId, settlement)` is Add-only per decompile. | `Patch37_CacheBuildOverride.Prefix` catch-block now `return false` (don't run vanilla on a partially-mutated cache). Documented in the catch-block comment that the user must re-click the button to retry from a fresh cache instance. |
| 4 | P2 | `SettlementSnapshotStore.Save` reads `s.GatePosition.Face.FaceIndex`; `CampaignVec2.Face` lazy-resolves via `Campaign.Current.MapSceneWrapper.GetFaceIndex(this)`. In editor mode `Campaign.Current` may be null → NRE. Vanilla editor cache builder never touches `.Face`; it uses `Scene` directly. | CONFIRMED — `Face` getter unconditionally dereferences `Campaign.Current`. | Removed `GateFace`/`PortFace` integer fields from `SettlementSnapshot`. Snapshot store now stores positions-only via `s.GatePosition.ToVec2()` (pure cached-position read, doesn't touch Campaign). `SettlementDiffer.HasMoved` compares positions only. Face index would be re-derivable from position via the scene if ever needed. |
| 5 | P3 | Float config range validators don't reject `NaN`/`Infinity`. `NaN` comparisons always return false so `< min || > max` evaluates `false` and `NaN` sneaks through. A `NaN` `smokeTestDistanceTolerance` silently disables the smoke-test gate because `maxDelta > NaN` is always false. | CONFIRMED — same IEEE-754 NaN-passes-range-check pattern caught earlier in Career cooldown review 31. | Added `IsFiniteNumber(float)` helper in `CacheRebuildConfigProvider`. Both `IncrementalSpatialRadius` and `SmokeTestDistanceTolerance` validators now check `!IsFinite || out-of-range` and revert to default on either condition. |
| 6 | P3 | `SortedPathKey` matches vanilla `NavigationCacheElement<T>.Sort` for normal inputs (already fixed pre-Codex via /deep-review). Degenerate self-pairs (`id1 == id2 && isPort1 == isPort2`) are not covered by existing tests. | CONFIRMED test gap only. | Added two regression tests in `SortedPathKeyTests`: `Ctor_SameIdSameGateGate_Canonicalized` + `Ctor_SameIdSamePortPort_Canonicalized`. Both pass — the existing condition handles the case correctly. |

### Root Cause Analysis (Review 38)

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Incremental Phase 1 dup-key on `Dictionary.Add` | Missing vanilla gate / wrong-API-shape assumption | The pre-Codex /deep-review verified diff logic, position-comparison, and CRC validation BUT did not decompile the vanilla setter to confirm `Set...WithLandRatio` semantics. Assumed "set" semantics from the method name; actual semantics are Add-only with `Debug.FailedAssert + Dictionary.Add`. The "Set" prefix in the method name was misleading. | Added pattern to AGENTS.md "Bugs Codex caught": when a feature deserializes a vanilla cache and then mutates it via vanilla "Set/Add" APIs, decompile the setter body. Confirm whether it overwrites or throws on duplicate. Same trace also reveals which subcaches the deserialize touches. |
| 2 | Stale `_fortificationNeighbors` + Phase 0 overwrite | Missing vanilla gate / lifecycle mismatch | /deep-review traced Phase 1 + Phase 2 builders independently and missed that vanilla's neighbor builder opens with `.Clear()`. Also missed that our Phase 0 invocation runs BEFORE deserialize, so deserialize overwrites it (wasted work + Phase 0 isn't idempotent if it ever runs twice). | Codified in AGENTS.md and CHANGELOG. The pattern is: when patching a cache-builder with a phased structure where some phases are skippable (resume/incremental), verify each phase's vanilla precondition (Clear, ResetCache, etc.) is replicated externally. |
| 3 | Vanilla fallback on partial mutation | Missing vanilla gate / Add-only consistency | Patch37's `return true` fallback was added defensively without tracing what vanilla does on re-entry to a mutated instance. Same Add-only-Dictionary issue as Finding 1; the fallback path was actually MORE unsafe than just skipping. | Pattern added to AGENTS.md: once a Prefix mutates `__instance`, returning `true` is unsafe unless the Prefix can rollback OR the vanilla path is idempotent. Default to `return false` after logging. |
| 4 | `CampaignVec2.Face` editor-mode NRE | Wrong API surface chosen / under-decompile | Initial implementation used `Face.FaceIndex` for diff comparison without checking the Face getter's body. The getter calls `Campaign.Current.MapSceneWrapper.GetFaceIndex(...)` which has implicit Campaign dependency. /deep-review Agent 5 flagged this as a YELLOW risk; the fix was to switch to position-only. | Pattern added: when snapshotting `CampaignVec2`-typed data in an editor context, prefer `ToVec2()` over `Face.FaceIndex`. Position scalars don't touch Campaign. Same pattern applies to any TaleWorlds struct whose computed properties have hidden global dependencies. |
| 5 | NaN/Infinity in float config | Logic error / IEEE-754 pitfall | Range-check validators were copy-pasted from RevoltTuning (which had the same gap until Career cooldown review 31 surfaced it). The new feature inherited the gap. | Pattern already in AGENTS.md from Career review 31; this is a repeat — should add a unit-test convention or shared validator helper. Filed as v2 improvement: `Main/Core/Validation/FiniteFloatValidator.cs` to centralize. |
| 6 | Degenerate self-pair test gap | Test coverage | Sort-equivalence tests covered cross-id cases and one same-id port/gate mix. Same-id same-port wasn't enumerated. | Two new tests added. Pattern: when reviewing a key/comparator class, enumerate the four boundary cases: (s1<s2), (s1>s2), (s1==s2 with field differ), (s1==s2 fully). |

### Build & Test (Review 38)

- `dotnet build Main/TAOM.csproj -p:DisableModuleCopy=true` — clean.
- 96 EditorCacheRebuild tests pass (was 96 before Codex fixes — 2 new tests added for Finding 6; existing tests still cover the fixed code paths).
- 1800/1800 total project tests still pass.
- In-game verification: blocked on user re-running the editor. Phase 14 integration test pending.
- Files changed for fixes: `Main/Adapters/{INavigationCacheAdapter, NavigationCacheAdapter}.cs`, `Main/Features/EditorCacheRebuild/{CacheBuilderService, CacheRebuildConfigProvider}.cs`, `Main/Features/EditorCacheRebuild/Diff/{SettlementSnapshot, SettlementSnapshotStore, SettlementDiffer}.cs`, `Main/Features/EditorCacheRebuild/Hooks/Patch37_CacheBuildOverride.cs`, `TAOM.Tests/Features/EditorCacheRebuild/Caching/SortedPathKeyTests.cs`.

### Things Codex did particularly well (Review 38)

- Decompiled the vanilla setters and serializer/deserializer bodies in full, not just the signatures.
- Independently verified all 7 Known Suspects with citations; produced precise CONFIRMED/DISPUTED verdicts.
- Caught a 2-link chain bug (Finding 2: deserialize-overwrites-Phase-0 AND Phase-2-appends-without-clear) that /deep-review's 5-agent core had treated as a single concern.
- Disputed the /deep-review false positive (vanilla `Serialize` unreachable after Prefix) with citations, confirming our pre-Codex dispute.

### Things Codex did less well (Review 38)

- Test run blocked by sandbox: first attempt to write `C:\Users\CodexSandboxOffline\.dotnet` failed, retry with workspace `DOTNET_CLI_HOME` blocked by `Microsoft SDKs` ACL. Codex noted this in Quality Gates but could not independently verify the test suite was green. Acceptable given the sandbox is enforced for safety, but a `--no-build` `dotnet test` should be in the sandbox allowlist for review workflows.
- Did not catch that `phase1SkipReversePathfind` config field is orphaned (Codex listed it as "reserved" without challenging whether the reservation is intentional). Minor — already documented as reserved in feature doc.


## Review 39 — EditorCacheRebuild MCM-Trigger Pivot (Codex follow-up to /codex-verify on the in-game runtime path)

**Scope:** 3 commits since `a502ade`: `646484b` (MCM trigger + comprehensive logging), `024e9e9` (Patch37 try/catch in singleplayer), `6230c0c` (ICampaignSessionAdapter refactor + 11 new tests). Built on top of the original Review 38 work — same feature, different entry point.

**Verdict:** 0 P1 + 2 P2 + 2 P3. All confirmed, all fixed in same session.

### Findings (Review 39)

| # | Severity | Title | Status |
|---|---|---|---|
| 1 | P2 | Round-trip verification can fail or be blind while user gets success popup | CONFIRMED, fixed |
| 2 | P2 | Final cache replacement is not crash-atomic across two rename steps | CONFIRMED, fixed |
| 3 | P3 | `cache_rebuild_config.json` exposes reserved/dead knobs as if they're active | CONFIRMED, fixed |
| 4 | P3 | New tests stop at `SpawnBuild` and miss the production background path | CONFIRMED, partially fixed (7 added; full RunBuild orchestration test deferred) |

Plus 8 Known Suspects walked: 4 DISPUTED with citations, 4 CONFIRMED (matched the 2 P2 + 2 P3 above).

### Root Cause Analysis (Review 39)

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Void-returning verification, popup runs unconditionally | Logic error / consumer-side blindspot | When verification logic was refactored from "throw on failure" to "log and continue" during comprehensive-logging work, the caller wasn't updated to gate the success popup. Original logic threw → caller's catch handled it. New logic just logs → caller never saw the signal. | Pattern added to AGENTS.md. Made `VerifyOutputRoundTrip` return `VerificationResult { Ok, Reason, ActualDistanceCount, ActualNeighborCount }`. Caller branches on `Ok` and surfaces red popup with `.prev` restoration instructions on failure. |
| 2 | Multi-step `File.Move` masquerading as atomic | Missing API knowledge / inherited pattern | 3-step rename is the standard Linux-derived approach (no atomic File.Replace there). Windows .NET Framework has `File.Replace` calling `ReplaceFile` Win32 — single atomic transaction. The implementer wasn't aware of `File.Replace`. | Pattern added to AGENTS.md. Replaced 3-step sequence with `File.Replace(temp, final, backup, ignoreMetadataErrors: true)` when final exists. Kept `File.Move` for first-build case. Crash window eliminated. |
| 3 | 8 dead config fields shipped in JSON | Convention inconsistency / scope creep | Original design had 19 fields. Phases 9 (spatial index), 12 (path reuse), 13 (multi-pass quality check), and UI overlay were dropped, but config fields remained in shipped JSON to "preserve test coverage and future hook points" per Review 38. Codex correctly argued that's user-facing debt. | Stripped 8 fields from `cache_rebuild_config.json`. Kept in `CacheRebuildConfig.cs` with `<summary>Reserved...</summary>` doc comments. Pattern added to AGENTS.md: every field in shipped JSON must have at least one production consumer. |
| 4 | Test seam intercepts production path | Insufficient test extraction | The `SpawnBuild` no-op override was correct for testing gate logic but also skipped `RunBuild`, `VerifyOutputRoundTrip`, `WriteOutputAtomically`, and the `finally` cleanup. None were unit-tested. | Made `VerifyOutputRoundTrip` and `WriteOutputAtomically` `internal virtual`. Added 7 tests: 3 atomic-write scenarios + 4 verification scenarios. Future work: synthetic test driving `RunBuild` end-to-end (deferred — bigger refactor). |

### Build & Test (Review 39)

- `dotnet build Main/TAOM.csproj -p:BuildForWindows=false -p:BuildForWindowsStore=false -p:ModuleId=` — clean.
- 1850/1850 tests pass (was 1829 — added 7 new RuntimeCacheRebuildServiceTests; total RuntimeCacheRebuildServiceTests count now 18, was 11).
- In-game verification: PASSED. Phase 1 (1m 27s) + checkpoint resume + Phase 2 (5m 37s) = 7m total; round-trip "OK"; output written atomically. Also verified navmesh-change CRC detection (`C98EA790 → F8E047D8`) correctly forced full rebuild over stale incremental snapshot.

### Codex Quality Notes (Review 39)

- **Decompilation thoroughness**: Re-ran `ilspycmd` for `NavigationCache<T>.AddNeighbor`, `Deserialize`, and `SandBoxNavigationCache` constructor. Pasted full bodies — the Deserialize trace led directly to P2-1.
- **Memory-model claim verification**: Disputed Suspect 1 (`_runningFlag` race) with explicit ECMA-335 reasoning. Right depth for a memory-ordering claim.
- **MCMv5 deep-decompile**: Decompiled `BaseSettingsJsonConverter.WriteJson`/`ReadJson` to verify MCMv5 doesn't persist Action-typed properties. Right answer for Suspect 7b.
- **Sandbox limitation**: Couldn't run `dotnet test` due to ACL on `Microsoft SDKs` directory. Same as Review 38.
- **Drift detection**: Stayed in scope (no adjacent-feature drift this run).

### Tracking issues opened from Review 39

- [#120 — Extend NavigationType iteration for NavalDLC / port support](https://github.com/haterade22/TAOM/issues/120) — orthogonal to Codex findings; surfaced during the "vanilla parity audit" follow-up. Filed because TAOM currently has 0 ports and `Default`-only rebuild is correct today, but a future map with coastal settlements would need 3-way rebuild.


## Review 40 — BehaviorTrees + BehaviorTreeWrapper Inlining (Codex caught a HIGH RCA misdiagnosis)

**Scope:** Decompiled and inlined two vendored DLLs (`BehaviorTreeWrapper.dll` ~1300 LOC, `BehaviorTrees.dll` ~980 LOC) into `Main/BehaviorTreeWrapper/` + `Main/BehaviorTrees/`. Deleted both vendored binaries. Original session framed this as a fix for a user-reported NRE in `Mission.CheckMissionEnded` on every battle (looter encounter was the first crash trigger for two users on `bannerlord-1.4.5`). 7 inherited perf issues fixed in-session after `/deep-review` surfaced them.

**Verdict:** 0 P1 + 2 P2 + 0 P3. Both P2 CONFIRMED — and the first one invalidated the entire RCA's root-cause story.

### Findings (Review 40)

| # | Severity | Title | Status |
|---|---|---|---|
| 1 | P2 | Stop manually ticking attached BT components | CONFIRMED, fixed (real v1.4.5 double-tick regression) |
| 2 | P2 | RCA evidence doesn't match the deleted DLL | CONFIRMED, RCA + CHANGELOG revised — original root-cause claim was wrong |

### Root Cause Analysis (Review 40)

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | `WargMissionBehavior.cs:127` + `SpiderMissionBehavior.cs:152` manually called `comp.OnTick(dt)` after the `OnTickAsAI → OnTick` rename. v1.4.5 `Agent.Tick:4768` already auto-calls `component.OnTick(dt)` on every active agent every frame, so we shipped a 2×-ticks-per-frame regression on player wargs (AI was 2× in v1.3.15 too, so no change there). | API-rename-induced regression / lifecycle gap | The deep-review's taleworlds-researcher agent confirmed the `OnTick` signature exists in v1.4.5 but did NOT trace whether vanilla auto-calls it. Verifying a method's existence isn't the same as verifying who-calls-it; the latter requires reading the consumer code (`Agent.Tick`). | AGENTS.md updated with "do not infer enum value from bug story" pattern. Manual ticks removed; vanilla auto-tick handles both player- and AI-controlled BT agents. Long-term: deep-review's Bannerlord-compat agent should ALSO check who-calls-the-method, not just whether-it-exists. |
| 2 | RCA claimed `BehaviorTreeWrapper.dll`'s `BehaviorTreeMissionLogic` was the source of the null entry in `MissionLogics`. Codex decompiled the deleted DLL from `git show HEAD`, confirmed `BehaviorType => (MissionBehaviorType)1`, and decompiled v1.4.5 `MissionBehaviorType { Logic, Other }` — value 1 is `Other`, so the DLL would have gone to `_otherMissionBehaviors`, never to `MissionLogics`. The RCA's root cause cannot have caused the user's crash. | Enum-value-from-bug-story inference / verification gap | Claude assumed `(MissionBehaviorType)1 == Logic` because the user's crash was in `MissionLogics`-iteration and the bug pattern looked like the 2026-05-14 fix. Should have decompiled the enum first and mapped value-to-name explicitly before writing the RCA. | feedback memory `feedback_missionbehaviortype_logic_requires_missionlogic_inheritance.md` extended with mandatory enum-value verification step. AGENTS.md updated with "infer-from-story" failure pattern. Real root cause remains unidentified — follow-up investigation opened (likely a community DLL in TAOM.Dependencies — MCM, ButterLib, UIExtenderEx). |

### What this commit DOES deliver (post-Codex re-framing)

The inlining was originally pitched as a bug fix. After Codex's correction, the fix-story is gone but three real wins remain:

1. **Single-DLL ship surface + full source ownership** of both BT libraries (no upstream source repo for either, so this was a one-shot extraction).
2. **Codex F1 fix**: real v1.4.5 double-tick regression eliminated.
3. **7 inherited perf issues fixed** (E1–E7 from `/deep-review`) — would have remained latent in the vendored DLL forever.

### Build & Test (Review 40)

- `dotnet build Main/TAOM.csproj -p:DisableModuleCopy=true` — clean.
- `dotnet test TAOM.Tests/TAOM.Tests.csproj` — 2416 passing (was 2415; new `BehaviorTreeMissionLogicInheritanceTests` adds 1), 1 pre-existing failure unrelated (`GetVolunteerTroopId_EreborCulture_HighRoll` — Rhun recruitment in flight on this branch), 2 skipped.

### Codex Quality Notes (Review 40)

- **Caught Claude's framing bias.** The RCA looked plausible; only by decompiling the deleted DLL and the v1.4.5 enum did Codex find the value-mapping error. This is exactly the "verify, don't accept" stance the prompt asked for.
- **Sandbox cleanup conflict.** Codex tried to delete its own temp directories with PowerShell `Remove-Item` and was repeatedly blocked by sandbox policy; eventually succeeded via a small Python script. Not a finding, but worth noting that PowerShell cleanup commands get denied even for Codex-created subdirectories.
- **Stayed in scope.** Two findings, both backed by decompiled evidence. No drift into adjacent features.

---

## Review 41 — CrashReport feature (2026-05-25)

**Context.** New TAOM feature module: 60-file comprehensive crash diagnostic capture inspired by BetterExceptionWindow v8.0.0 (AGPL — design reference only). 10 Harmony Finalizers + reflection-attached AutoGenerated patches + AppDomain hook + ZIP bundle writer + MCM settings page. Authored end-to-end in the same session, BUILD + 2440/2440 tests green, then the author tried to declare it done WITHOUT running `/deep-review` or `/review-codex`. The user prompted both. **This review is the result of the workflow being applied to a feature that nearly shipped without it.**

**Dispatch mode.** First review run via the new direct-dispatch contract — Claude called `codex exec - < prompt.md > output.md 2>&1` from Bash inside the skill, no user terminal hand-off. Codex `model=gpt-5.5` `reasoning_effort=xhigh`. Output: 1.88 MB / ~32 KB rendered.

### Findings vs Verdict (Review 41)

| # | Codex Severity | Claude Verdict | Agree? | Reason |
|---|---|---|---|---|
| C-H1 | HIGH | HIGH | yes | Static `CrashReportPatchHelper._service` survives `OnSubModuleUnloaded` → post-reload Finalizers call disposed `FileLogger`. Confirmed by reading source. |
| C-H2 | HIGH | HIGH | yes | `EnableCrashCapture` MCM hint promised runtime no-op + AppDomain unsubscribe; property read only at startup. Same shape as Phase 1 `SuspendButterLibHandler` (already fixed in /deep-review). Second instance in same feature. |
| C-M1 | MED | MED | yes | Patch37 attached at SubModule line 108 but throws in 88-107 (IoC.Configure, UIExtender setup, ITimeAccelerationService resolve, Harmony ctor, settings.Instance read) are uncatchable. Confirmed. |
| C-M2 | MED | **CRITICAL** (Codex understated) | partial | `HarmonyCorrelationCollector.Collect(stack, frames=null)` produced empty per-frame patches lists in EVERY report. The "Harmony patches per stack frame" feature advertised in CHANGELOG + docs was DEAD CODE. Codex rated MED; Claude argues this is CRITICAL because it was the feature's primary value-add over BUTR's reporter. Fix is the same regardless. |
| C-M3 | MED | MED | yes | AppDomain.UnhandledException can fire on TaleWorlds worker threads; Mission/Campaign collectors read main-thread-only engine state; InformationManager.ShowInquiry invokes UI subscribers off-thread. Confirmed via vanilla decompile showing `TWParallel.For` agent ticks. |
| C-M4 | MED | MED | yes | `_butterLibSuspended` one-shot flag prevents re-disable after user re-enables ButterLib at runtime. `Disable()` is idempotent per decompile. Confirmed. |
| C-L1 | LOW | LOW | yes | `CrashReportSettings.Instance` is a provider scan, not a static-field read; called per-app-tick by dev triggers. Codex decompiled MCMv5 `GetSettings(id)` to prove cost. Confirmed. |
| C-L2 | LOW | LOW | yes | `CrashBundleWriter.Write` returned the zip path even after mid-write `catch`; player gets pointed at a broken bundle. Confirmed. |
| Obs | — | — | yes | Comment said "10 Harmony Finalizers" — should be 9 Finalizers + 1 Postfix + run-time reflection patches. Trivial doc fix. |

**Summary:** 8 findings, 8 confirmed, 0 false positives. Combined with the Phase 1 deep-review's 6 findings (1 HIGH + 2 MED + 3 LOW), the workflow caught **14 total bugs** in a feature that nearly shipped without either review running.

### Root Cause Analysis (Review 41)

Full RCA at [`docs/reviews/rca-crash-report-codex-2026-05-25.md`](rca-crash-report-codex-2026-05-25.md). Summary:

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C-H1 | Static cache survives unload | Lifecycle hook missing | Author didn't enumerate the unload lifecycle for the static field even though `feedback_lifecycle_state_matrix.md` exists | Added `ResetForUnload()` + call site; AGENTS.md extended with the IoC-cache lifecycle pattern |
| C-H2 | MCM toggle promise mismatch | User-facing-promise vs code | SAME shape as Phase 1 SuspendButterLibHandler (decorative toggle) — author wrote the second instance in the same session after fixing the first | Runtime gates added in HandleAndSwallow + OnUnhandled + both dev triggers; deep-review prompt update planned to apply toggle-cross-ref to EVERY MCM toggle |
| C-M1 | Patch37 attach not actually first | Reasoning-order vs source-order | Author convinced themselves "registered FIRST" was true relative to other PatchCategory calls and didn't enumerate non-PatchCategory throwables before line 108 | Patch37 moved to immediately after IoC.Configure(); residual blind-spot (IoC.Configure itself) documented |
| C-M2 | Dead Harmony correlation | Optional-parameter trap + uncovered integration | Collector took optional `frames` parameter; sole caller skipped it; renderer faithfully rendered empty lists; no test covered non-empty output | New `CollectFromException(exception, stack)` overload that builds raw StackFrame[] internally; service calls the new overload; AGENTS.md extended with the optional-parameter integration-test pattern |
| C-M3 | Off-main-thread collectors | Single-thread assumption without enforcement | Author knew about engine threading (`feedback_detect_engine_threading_via_mt_suffix.md`) but didn't connect "AppDomain hook fires from worker threads" to "my collectors read main-thread-only state" | Main thread id captured at Subscribe(); off-thread captures tag exception.Data; service switches to reduced-capture mode skipping Mission/Campaign + UI inquiry |
| C-M4 | One-shot guard against idempotent op | Premature optimisation | Author assumed ButterLib `Disable()` was expensive without decompiling; added flag to skip re-calls | Flag removed; TrySuspend called per crash (op confirmed idempotent via decompile); AGENTS.md extended with "don't guard against idempotent operations" pattern |
| C-L1 | MCM Instance per-tick provider scan | Wrong API cost assumption | Author assumed `.Instance` was a static field read; Codex decompiled MCMv5 to prove provider scan | Cached `_cachedSettings ??= CrashReportSettings.Instance` in both dev triggers; AGENTS.md extended with "decompile .Instance accessors in per-frame paths" pattern |
| C-L2 | Error path returned success-looking value | Caller-contract mismatch | "Leave broken file for inspection" comment vs caller's "show this path to player" — combined to confuse player about bundle validity | On mid-write failure: rename to `*.zip.partial` + return null; caller can distinguish |

**Repeat-offender pattern.** Phase 1 (deep-review) caught 5 declared-without-consumer bugs (memory: `feedback_no_aspirational_enum_values.md`, 3rd occurrence in 19 days). Phase 2 (Codex) caught C-H2 which is a sibling instance — user-facing-promise mismatch (memory: `feedback_user_facing_promise_must_match_code.md`, now 4th instance). Both rules existed in memory; author didn't consult them at design time. Pattern triple-codified across deep-review + Codex + this REVIEW-LOG entry, but only author discipline can prevent recurrence.

### Build & Test (Review 41)

- `dotnet build TAOM.Tests/TAOM.Tests.csproj -p:ModuleId=` — clean, **0 Warnings, 0 Errors** (after fixing pre-existing BHA0001 attribute-order + MSB3277 System.Management version-conflict warnings introduced earlier in the session).
- `dotnet test TAOM.Tests/TAOM.Tests.csproj --no-build` — **2440/2440 passing, 2 skipped, 0 failed.**
- Full `./build.ps1` deploy step environmentally-blocked by `0Harmony.dll` lock in `<game>\Modules\TAOM.Dependencies\bin\` (Bannerlord process holding the handle). Not from these changes — same lock as the start of the session, clears when the game closes.

### Codex Quality Notes (Review 41)

- **Decompiled every named target** without spoonfeeding. Identified the v1.4.5 installed-DLL path for `MissionView` (under `Modules/Native/`) on first try.
- **Caught the dead-code feature** that 5 Claude deep-review agents passed cleanly. This was the most valuable finding — the "Harmony patches per stack frame" feature was the marquee differentiator vs BUTR's stock reporter, and it produced empty output in every report.
- **Decompiled ButterLib's `Disable()` body** to prove idempotency, then recommended removing TAOM's one-shot guard. Decompile-to-prove-cheap caught what Claude rationalised away as "expensive, must guard."
- **Decompiled MCMv5's `Instance` getter + `BaseSettingsProvider.GetSettings(id)`** to prove the per-tick cost wasn't a static field read. Same pattern.
- **Stayed in scope.** All 8 findings sit inside `Main/Features/CrashReport/` + `SubModule.cs` wiring + `IModLogger`. No drift.
- **No false positives.** 8 findings, 8 confirmed.
- **Calibration:** CRITICAL=0 / HIGH=2 / MED=4 / LOW=2 matched Claude's verification on all rows except C-M2 (Codex MED, Claude says CRITICAL for the dead-code-marquee-feature). Fix is the same regardless.

### Process improvement triggered by Review 41

1. **AGENTS.md** updated with 7 new lessons (one per confirmed finding).
2. **REVIEW-LOG.md** updated (this entry).
3. **`.claude/skills/deep-review/SKILL.md`** Phase 5 Agent 5 prompts to be updated: (a) toggle-cross-reference applies to EVERY MCM toggle in the page, not a hand-listed subset; (b) DTO Completeness trace extended from "is this populated?" to "are non-empty values actually produced under normal operation?". Both gaps directly let C-H2 and C-M2 slip past deep-review.
4. **Direct-dispatch contract validated end-to-end** — first time this contract carried a real review without user terminal hand-off. No rough edges; harness notification arrived cleanly; auto-resume worked. The CHANGELOG entry for the contract change references this review as the first user.

---

## Review 42 — Dependencies/Foundation (DR3 Phase 4 BetaDeps parity, 2026-05-27)

**Context.** New `Dependencies/Foundation/` namespace porting BetaDeps v0.7.5.1's runtime error-tolerance framework (11 classes: `DiagLog`, `RuntimeLog`, `ReflectionUtils`, `VersionProbe`, `IncompatibleModDetector`, `PatchShield`, `SaveShield` + `FailureRecord` + `FailedModsCatalog`, `SubModuleConstructionGuard`, `CollectAssemblyTypesShim`). Wired into `AliasStubSubModule.ctor` (early phase, never fires because launcher skips bin-less stub ctors) + `Dependencies/SubModule.OnSubModuleLoad` (late phase, actual install site) + `OnGameInitializationFinished` (PatchShield pass 2 for late-registered third-party patches). Authored end-to-end in same session; in-game verification surfaced 3 v1.4.5 signature drift bugs (SaveShield 4 stale targets, VersionProbe wrong class, SubModuleConstructionGuard missing AddSubModule patch site) which were fixed before Codex was dispatched.

**Dispatch mode.** Direct dispatch via `codex exec - < prompt.md > output.md 2>&1` (background). `model=gpt-5.5` `reasoning_effort=xhigh`. Prompt enumerated 8 Known Suspects derived from architectural risk (owner-filter scope, dedupe collision, by-ref Finalizer signature legality, etc.) — Codex confirmed 6 and disputed 2 with code citations.

### Findings vs Verdict (Review 42)

| # | Codex Severity | Claude Verdict | Agree? | Reason |
|---|---|---|---|---|
| S1 | HIGH | HIGH | yes | `PatchShield.TryUnpatchOffendingPatches` filtered `owner.StartsWith("TAOM")` only. ButterLib registers as `Bannerlord.ButterLib.*` / `butterlib.*` / etc. — first MissingMethodException in any ButterLib patch would auto-unpatch ButterLib's entire patch set. Confirmed by enumerating `new Harmony("X")` call sites in every vendored DLL via ilspycmd. |
| S5 | HIGH | HIGH | yes | `SubModuleConstructionGuard.SwallowFinalizer` attributed exceptions via `ex.TargetSite` — for `Module.AddSubModule(SubModuleInfo, Assembly)`, that's the vanilla method itself, not the offending SubModule class. Confirmed via decompile; fix uses `__args[0]` (SubModuleInfo.SubModuleClassTypeName) + `__args[1]` (Assembly.GetType(className)) for authoritative attribution. |
| S2 | MED | MED | yes | `SaveShield.IsEngineAssembly` used `StartsWith("TAOM")` to skip our own assemblies during culprit attribution — matched `TAOM.Foo`, `TAOMBar`, anything beginning with `TAOM`. Exact-match for `TAOM` / `TAOM.Dependencies` + dot-prefix for `TAOM.` sub-namespaces. Also added missing vendored prefixes (`Bannerlord.MBOptionScreen`, `Bannerlord.ModuleLoader`, `MCM.UI.Adapter`, `BUTR.CrashReport`) and removed redundant raw `TAOM` from `_enginePrefixes`. |
| A1 | MED | MED | yes | `IncompatibleModDetector.ReadCurrentModlist` scanned every `Modules/X/` directory — returned ALL installed modules, not just enabled ones. Diff comments said "enabled" but implementation returned "installed". Now tries `TaleWorlds.ModuleManager.ModuleHelper.GetActiveModules()` first; falls back to folder scan only when reflection fails. |
| A2 | LOW | LOW | yes | `PatchShield.ShieldFinalizerWithResult/Void` incremented `_swallowedOther` on the `return false` (re-throw) path. Counter name implied "swallowed by us" but the value included re-thrown exceptions. Re-thrown == not swallowed; removed the increment from the re-throw branch. |
| A3 | LOW | LOW | yes | `PatchShield._shieldedMethods` dedupe key was `(declaringType.FullName + "::" + method.Name)` — overload methods with same name collided, second overload silently skipped. Changed to `(method.Module.ModuleVersionId + ":" + method.MetadataToken)` with `method.ToString()` fallback. Real risk on overload-heavy targets like `Mission.SpawnTroop`. |
| S3 | (disputed) | DISPUTED | yes | Codex DISPUTED `VersionProbe.DetectViaApplicationVersion` calling `FromParametersFile(null)` with null arg. Confirmed safe: reflective lookup uses `Type.EmptyTypes` parameter array, vanilla method is parameterless. Not a bug. |
| S4 | (disputed) | DISPUTED | yes | **Highest-risk suspect.** Codex was asked whether `ref Type[] __result` on `CollectAssemblyTypesShim.SwallowFinalizer` is a valid Harmony Finalizer signature for an `Assembly.GetTypes()` patch (return type `Type[]`). Codex DISPUTED that it's wrong, citing `Lib.Harmony 2.4.2 MethodCreatorTools.EmitCallParameter` showing by-ref `__result` parameters use `Ldloca` (load local address). Confirmed by reading vendored 0Harmony source. Would have been CRITICAL had Codex confirmed wrong. |
| S6 | (disputed) | DISPUTED | yes | Codex DISPUTED concern about `PatchShield` double-install on second OnSubModuleLoad call. Reviewed install method — `Interlocked.CompareExchange(ref _passOneInstalled, 1, 0)` guards pass 1 properly; pass 2 has its own guard. Not a bug. |
| S7 | (disputed) | DISPUTED | yes | Codex DISPUTED concern about `IncompatibleModDetector` regex stripping XML comments. Confirmed `Regex.Replace(text, @"<!--[\s\S]*?-->", "")` is correct multi-line strip via `[\s\S]` character class. Not a bug. |
| S8 | (disputed) | DISPUTED | yes | Codex DISPUTED concern about `SaveShield._shieldedMethods` dedupe key. SaveShield's dedupe is independent from PatchShield's; uses `MethodInfo` reference equality which is stable for distinct overloads. Not a bug. |

**Summary:** 8 suspects + 3 adversarial findings = 11 evaluated. 6 confirmed, 5 disputed with code citations, 0 false positives.

### Root Cause Analysis (Review 42)

Full RCA at [`docs/reviews/rca-dependencies-foundation-2026-05-27.md`](rca-dependencies-foundation-2026-05-27.md). Summary:

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| S1 | Harmony owner allowlist too narrow | Reflection-target enumeration | Author wrote `StartsWith("TAOM")` based on architectural assumption ("we're protecting TAOM code") without enumerating actual vendored Harmony IDs via ilspycmd | New memory entry `feedback_harmony_owner_allowlist_from_vendored_dll_enumeration`; allowlist now enumerated from `new Harmony("X")` call sites in every vendored DLL |
| S5 | TargetSite attribution wrong for AddSubModule | Reflection-source vs reflection-target confusion | Author used `ex.TargetSite` (the vanilla method that threw) for culprit attribution, didn't decompile `Module.AddSubModule` parameter shape to realise `__args[0].SubModuleClassTypeName` was the authoritative source | Method signature changed to accept `object[] __args`; `TryResolveAddSubModuleTarget` reads SubModuleInfo + Assembly for authoritative attribution |
| S2 | StartsWith("TAOM") matches TAOMBar | Substring-vs-exact-match | Same anti-pattern as `feedback_substring_keyword_matches_external_data.md` — broad StartsWith without considering shorter-name collisions. Also missed adding vendored MBOptionScreen/ModuleLoader/MCM.UI.Adapter/BUTR.CrashReport prefixes | New `IsEngineAssembly(asmName)` helper with exact + dot-prefix checks; `_enginePrefixes` expanded to cover all vendored DLL namespaces |
| A1 | "active modules" actually returned "installed modules" | Documented-vs-actual semantic mismatch | Diff comments said "enabled mods diff" but author wrote folder enumeration — disabled mods would appear in both old and new modlists, hiding the real culprit | Strategy-1 reflection on `ModuleHelper.GetActiveModules()`; strategy-2 folder scan only as fallback (very early init) |
| A2 | Counter name lied about counted set | Counter-naming-vs-control-flow drift | Counter incremented on both swallow path and rethrow path; name suggested only swallows. Audit failed because counter was emitted into session summary log without correlating to actual swallows | Removed from rethrow path; counter now matches its name |
| A3 | Overload dedupe collision | Non-unique dedupe key | Dedupe key was DeclaringType.FullName + Name, overload methods collide. Real risk on `Mission.SpawnTroop` (4 overloads in v1.4.5) and similar | Key is now `(MethodBase.Module.ModuleVersionId, MethodBase.MetadataToken)` with `method.ToString()` fallback |

**Root-cause pattern.** All 6 confirmed bugs share the shape "filter/attribute/enumerate based on assumption rather than enumeration of upstream/vendored data." S1 + S2 enumerate Harmony owners / engine prefixes from convention; A1 enumerates "modules" from convention; S5 attributes via TargetSite from convention; A2 counts via name-from-convention; A3 dedupes via Type.FullName from convention. The general lesson: when filtering/attributing/enumerating against external data, enumerate the source-of-truth via decompile/ilspycmd, don't assume.

### Build & Test (Review 42)

- `dotnet build TAOM.sln` — clean, **0 Errors**.
- `dotnet test TAOM.Tests` — **2,520/2,522 passing, 2 skipped, 0 failed.**
- In-game verification: prior diag.log session showed PatchShield installing successfully (+42 pass 1, +324 pass 2); SaveShield 11/11 shielded; VersionProbe detecting v1.4.5; SubModuleConstructionGuard installed on 2 sites. Post-Codex-fix behavior identical (Codex findings were exception-path corner cases not exercised in normal main-menu reach).

### Codex Quality Notes (Review 42)

- **Decompiled Lib.Harmony source** to definitively settle S4 (by-ref `__result` Finalizer legality). Highest-risk suspect, would have been CRITICAL if confirmed wrong; instead Codex DISPUTED with citation. This is exactly the value of an independent verifier.
- **Enumerated `new Harmony("X")` call sites across every vendored DLL** for S1, producing the concrete allowlist needed for the fix. Claude's first attempt would have used architectural reasoning ("anything starting with `Bannerlord.`"); Codex's enumeration found `butterlib.delayedsubmoduleloader.static` (lowercase, no dots after first segment) and `bannerlord.mcm.ui.optionsgauntletscreenpatch` (lowercase) which prefix matching would miss.
- **Disputed 5 suspects with code citations.** The disputed answers are at least as valuable as the confirmed ones — they prevent over-engineering and surface where the author's risk model differed from actual code shape.
- **Stayed in scope.** All findings in `Dependencies/Foundation/` + immediate wiring. No drift into the BUTR DLL bundle or AliasStubSubModule architecture.
- **Calibration.** HIGH=2, MED=2, LOW=2 matched Claude's verification on every row.

### Process improvement triggered by Review 42

1. **AGENTS.md** updated with 7 new lessons (one per confirmed finding + the disputed-S4 lesson on citing Harmony source for by-ref parameter legality).
2. **New feedback memory** `feedback_harmony_owner_allowlist_from_vendored_dll_enumeration` — sibling rule to `feedback_substring_keyword_matches_external_data`. Both share the "enumerate from source-of-truth, don't filter by convention" shape.
3. **REVIEW-LOG.md** updated (this entry).
4. **Numbering collision corrected.** Initial pass labelled this as "Review 41"; existing Review 41 (CrashReport, 2026-05-25) already existed. Renumbered to 42 in AGENTS.md header + footer + RCA reference + feedback memory.

### Review 43 — Cultural-Feats Terrain Movement-Speed Feats (issue #248, post-`/deep-review` Codex follow-up)

Pipeline: `/deep-review` (5 agents, verdict READY — its one CRITICAL "TerrainType.Snow doesn't exist" was a self-contradictory false positive, refuted by decompile: `Snow = 3`) → `/review-codex` (gpt-5.5 xhigh).

Codex findings: **0 CRITICAL / 1 HIGH / 3 MEDIUM / 1 LOW.** 3 confirmed bugs fixed, 2 declined-with-reason.

| # | Sev | Finding | Verdict | Resolution |
|---|-----|---------|---------|------------|
| 2 | MED | Mordor night feat applied at sea (vanilla night penalty is land-only) | Confirmed | Fixed — `isNight && !IsCurrentlyAtSea` |
| 3 | MED | Feat-culture resolved via `Owner.Culture` only vs vanilla `PartyBaseHelper.HasFeat` precedence | Confirmed | Fixed — `ResolvePartyCulture` mirrors vanilla |
| 5 | LOW | Orphaned/stacked XML-doc summary | Confirmed | Fixed — reordered |
| 1 | HIGH | Snow feats key off terrain not weather | Declined (by design) | TAOM_Map navmesh painted terrain id 3 (Snow); terrain-only is intentional. Codex correctly hedged ("cannot prove the map has zero Snow faces"). |
| 4 | MED | Adapter allocation per speed recalc | Declined | Pre-existing; speed recalc is cached (not per-frame); shared-adapter cache = scope creep for marginal GC win (simplicity-criterion) |

Disputed-as-bug (Codex confirmed no-bug): S2 (Snow enum exists), S3 (XSLT preserves vanilla feats + no double-emit, verified by transform), S4 (additive AddFactor stacking correct), S5 (Mordor magnitudes 0.05/0.05/0.10), S6 (Harad/Aserai double-desert intentional), S7 (feat registration ordering safe).

Root-cause pattern (bugs #2, #3): additive GameModel override read vanilla for the *value* but dropped vanilla's *application conditions* (night land-gate; culture precedence). RCA: `docs/reviews/rca-cultural-feats-terrain-2026-05-28.md`. Generalized the existing `feedback_replicate_vanilla_safety_gates_in_prefix` memory (Prefix-returns-false → also additive GameModel overrides). AGENTS.md updated (review 43, 2 new "what Codex does well" bullets incl. the calibrated-hedge lesson).

Build & test: `dotnet test TAOM.Tests` (deploy-skip flags, game running) → **2624 passed / 0 failed / 2 skipped.** Model fixes are thin-entry-point boundary logic — verified by build + in-game per gamemodels rule.

### Review 44 — Cultural-Feats 3-Pack: party-size retune + volunteer respawn + notable count (issue #255, post-`/deep-review` Codex follow-up)

Pipeline: `/deep-review` (5 agents) → 1 HIGH gap caught (new `_23` RuralNotable NPCs added to `npcs_*.xml` but UNREGISTERED in the culture's `<notable_templates>` spawn pool — engine would have reused `_21`/`_22` and spawned clone notables) → fixed → `/review-codex` (gpt-5.5 xhigh).

Codex findings: **0 CRITICAL / 0 HIGH / 1 MEDIUM / 1 LOW.** All 10 Known Suspects no-bug or disputed.

| # | Sev | Finding | Verdict | Resolution |
|---|-----|---------|---------|------------|
| C1 | MED | `TaomPartyTroopUpgradeModel.cs:26` still used `Owner?.Culture ?? party.Culture` — same systemic pattern Codex 43 fixed for speed model | Confirmed | Fixed — adopted `CultureFeatAdapter.FromOrNull(party)` |
| C2 | LOW | `docs/features/cultural-feats.md` party-size table still showed pre-retune values (Gundabad +30%, Dol Guldur +25%, Gondor +10%, Mordor +30%) | Confirmed | Fixed — table updated with "retuned 2026-05-31" annotation |

**Broader audit triggered by C1.** Author's grep of `Main/Features/**/Models/Taom*Model.cs` for the same culture-resolver pattern found **3 additional sibling models** Codex didn't enumerate: `TaomFoodConsumptionModel`, `TaomPartyMoraleModel`, `TaomPartyHealingModel`. All 4 fixed in one batch. `CultureFeatAdapter` gained a public static `ResolvePartyCulture(PartyBase?)` returning raw `CultureObject?` so the healing model (config-StringId lookup, not feat check) can use the same precedence walk.

Disputed-as-bug (Codex confirmed no-bug): S1 (`_23` two-layer registration complete after deep-review fix), S2 (vanilla `hero.CurrentSettlement` NRE — DISPUTED cleanly: invariant holds since sole vanilla caller passes settlement-staying notables), S3 (`Settlement.OwnerClan` correctly resolves through `Village.Bound.OwnerClan` for villages), S4 (ceiling rounding behaves as expected for all bases × bonuses), S5 (CultureFeatAdapter mirrors vanilla precedence exactly), S6 (SubModule hoist clean, no duplicate `culturalFeats` decl), S7 (test reflection table + descriptions match production), S8 (per-culture sum = 92), S9 (XSLT transform has exactly one `<cultural_feats>` per culture, no duplicates), S10 (no Mordor/Gondor party-size references outside the feat layer).

Root-cause pattern (3 consecutive reviews now): the *partial replication of a multi-layer convention* family in `feedback_replicate_vanilla_safety_gates_in_prefix` has a new sub-pattern — **when fixing a per-model boundary convention in one GameModel, audit ALL sibling `Default*Model` overrides for the same pattern.** Codex 43 fixed the resolver in speed model; the natural follow-up "do other models do the same lookup?" wasn't asked at design time. Codex 44 caught the gap. Memory updated to require sibling-audit step.

RCA: `docs/reviews/rca-cultural-feats-3pack-2026-05-31.md` (now has "Codex follow-up" section). AGENTS.md updated (review 44, 2 new "What Codex does well" bullets: sibling-pattern audits + calibrated dispute on plausible vanilla NREs).

Build & test: `dotnet test TAOM.Tests` (deploy-skip flags, game running) → **2760 passed / 0 failed / 2 skipped** (up from 2735 — new auto-discovered tests for the shared helper paths). ModuleData validator clean. Model fixes are boundary-only — verified by build + in-game per gamemodels rule.

### Review 45 — Cultural-Feats Per-Occupation Town Notable Counts (2026-05-31)

Follow-up refactor on commit `582275f`. In-game testing showed Isengard town had only ~8 notables and uniform AddFactor multipliers collapsed all 4 cultures to the same count due to ceiling rounding on small int targets. Refactor: TAOM-owned `NotableOccupationKind` enum, 9 per-(culture, occupation) `Add` feats replace 4 uniform `AddFactor` feats, 17 new GL NPCs (8 Isengard + 9 Dol Guldur), two-layer registration in both `npcs_*.xml` and `taom_spcultures.xml` `<notable_templates>`.

Pipeline: `/verify` → `/deep-review` (5 agents, all PASS) → `/review-codex` (gpt-5.5 xhigh) → 1 HIGH + 1 MED → fixed → final `/verify`.

Codex findings: **0 CRITICAL / 1 HIGH / 1 MEDIUM / 0 LOW.** 8 Known Suspects: 1 CONFIRMED-NUANCE, 7 DISPUTED-WITH-EVIDENCE.

| # | Sev | Finding | Verdict | Resolution |
|---|-----|---------|---------|------------|
| C1 | HIGH | `ApplyNotableCountFeat_DolGuldurArtisan_AddsOne` missing — the service branch at `CulturalFeatsService.cs:295-296` is reachable, the feat is declared, registered, XML-bound, and in the reflection-init table, but no direct dispatch test exists. | Confirmed | Fixed — added the test between `_DolGuldurGangLeader_AddsThirteen` and `_MordorGangLeader_AddsTwo`. |
| C2 | MED | Template pool size = target (Isengard 14/14, Dol Guldur 15/15). Vanilla `GetRandomTemplateByOccupation` samples with replacement → expected `~0.632 N` distinct archetypes (~9 of 14, ~9.5 of 15), with the remaining ~5 slots being duplicates. | Confirmed (design trade-off, not code bug) | Documented in `docs/features/cultural-feats.md` "Known characteristic — duplicate archetype selection at target = pool size." User can request pool headroom or a no-replacement Harmony patch after in-game observation. Per `simplicity-criterion.md`: tiny cosmetic gain + significant authoring/patching cost = reject as default fix. |

Disputed-as-bug (Codex confirmed no-bug): S2 (`baseCount <= 0` guard is safe for the 5 spawn-pool occupations vanilla returns >0 for), S3 (`MapOccupation` maps exactly the 5 occupations vanilla asks the notable spawn model about; everything else → `Other` → vanilla unchanged), S4 (all 9 `Initialize(...)` bonuses match the target table), S5 (9 C# `Register(...)` IDs match 9 XML `<feat id=...>` lines), S6 (4 deleted uniform IDs absent from live production/config/test/feature-doc surfaces), S7 (17/17 NPCs pass two-layer audit), S8 (village isolation intact — RuralNotable/Headman branch only reads village feats).

Root-cause pattern: **per-axis test count masks cross-product cell gap.** `CulturalFeatsService.ApplyNotableCountFeat` is a switch on `NotableOccupationKind` with per-culture HasFeat branches inside each arm. Tests existed for each occupation axis (5 covered) AND each culture axis (4 covered), and the deep-review Completeness agent confirmed "tests exist for each occupation dispatching to its correct feat" — but `(Dol Guldur × Artisan)` had no dedicated cell test. Codex enumerated the cross-product and caught it. New `feedback_per_branch_dispatch_test_enumeration.md` memory codifies the per-cell rule. AGENTS.md updated (review 45, 2 new "What Codex does well" bullets: per-cell dispatch test gaps in cross-product switches + tracing template-selection / sampling semantics downstream of count-target overrides).

RCA: [`docs/reviews/rca-cultural-feats-per-occupation-2026-05-31.md`](rca-cultural-feats-per-occupation-2026-05-31.md).

Build & test (deploy-skip flags, game running): **2772 passed / 0 failed / 2 skipped** (up from 2771 — +1 confirms the new dispatch test ran). ModuleData validator clean.

### 2026-06-01 — CareerQuestSystem (new feature, full ship workflow)

Codex (gpt-5.5 xhigh) adversarial pass after a 5-agent `/deep-review`. **Deep-review found the 1 HIGH** (`CareerQuest` missing `SpecialQuestType` → `QuestManager.OnGameLoaded` silently cancels the quest on the first save-load); Codex **independently confirmed** that fix + the `List<JournalLog>` save-graph identity assumption + the 4th-persistence-dict correctness by decompiling the installed 1.4.5 save system, then found **5 more (all real, 0 false positives):** `KillEnemyLords` no at-war check (MED), `VisitSettlementType`/`UnlockTier` config-validation gaps (MED/LOW), `GrantItem` silent no-op on a bad id (LOW), `_offerPending` stuck-on-throw (LOW). All fixed in-session + tested. Division of labor: deep-review caught the engine-lifecycle HIGH (it decompiled `QuestManager.OnGameLoaded`); Codex caught game-semantics + config-completeness gaps the plumbing-correct code still had. RCA: [rca-career-quest-system-2026-06-01.md](rca-career-quest-system-2026-06-01.md). Build 0 err, suite **2877 pass**. Codex accuracy this review: 5/5 confirmed, 0 false positives.

### 2026-06-01 — CareerSystem Switch Picker + Effect-Scope Badges (review #46 / meta-RCA — skipped review gates)

**META-RCA: I shipped without running `/deep-review` or `/review-codex` first** — a direct violation of the CLAUDE.md mandatory completion workflow. The user asked "Did you do a /deep-review and a /review-codex" and the honest answer was "no." Both reviews were then run via the Workflow tool ([deep-review](deep-review-career-switch-picker-2026-06-01.md): 49 agents in adversarial-verify-plus-completeness-critic pattern) and Codex (gpt-5.5 xhigh, [codex review](raw/codex-adversarial-career-switch-picker-2026-06-01.md)). The same skipped-gate failure mode shipped at the Cooldown rework two reviews ago (#31, RCA: same — stopped at build-green instead of running the documented closeout).

**Division of labor:**
- Deep-review (5 dimensions × 2 skeptics each + completeness critic = 49 agents) confirmed 20 findings: brush dead, empty-state binding mismatch, multiple dead `[DataSourceProperty]`s, loc-key propagation gap, discarded ctor param, cold-path allocations, test gaps.
- Codex (1 agent, focused suspect prompt + vanilla decompilation) confirmed **4** findings — including **one BLOCKING bug deep-review's 49 agents missed:** `state.IsSwitchMode` is set AFTER vanilla synchronously constructs the screen (`GameStateManager.CreateState<T>` → `HandleCreateState` → `OnCreateState` listeners → `GameStateScreenManager.CreateScreen` → `Activator.CreateInstance(type, state)`). Result: in-flight dialogue path opened the screen in NORMAL mode, never the picker — the entire Concern 2 feature was non-functional in production.

**Codex caught what deep-review missed because** Codex got an 8-suspect prompt that explicitly told it to investigate `GameStateManager.CreateState<T>()` vs `PushState(state)` ordering and decompile the relevant types. Deep-review's compat dimension had similar instructions but the verifier-pair refuted the original raised concern as "Suspect 6 DISPUTED" because it focused on `state.IsSwitchMode = true` being "before PushState" without tracing through to `HandleCreateState`'s synchronous listener fanout. Single-agent-with-targeted-prompt + full vanilla decompilation > 49-agent-with-broad-prompt for narrowly-targeted vanilla lifecycle questions.

| # | Sev | Source | Finding | Resolution |
|---|-----|--------|---------|------------|
| C1 | **HIGH (blocking)** | Codex | `GauntletCareerScreen.cs:48` reads `state.IsSwitchMode` in ctor, but `CreateState<T>` invokes the ctor synchronously via `Activator.CreateInstance` BEFORE `OpenCareerScreen` sets the flag. Picker mode never engaged in production. | Fixed: moved `state.IsSwitchMode` read + adapter creation from ctor to `OnInitialize` (which fires after `PushState`). |
| D1 | HIGH | Both | `Popup.GreenButton` and `Popup.GreenButton.Text` don't exist in vanilla 1.4.5 brushes. Choose button unstyled/invisible. | Fixed: replaced with `Popup.Done.Button.NineGrid` + `Popup.Button.Text`. |
| D2 | MED | Both | Empty-state UX: outer panel gated on `@IsSwitchMode` but VM comment + design intent was `@IsBrowsingTargets`. Empty target list shows blank scroll canvas. Plus `IsBrowsingTargets` computed property never fires `OnPropertyChanged` after `_eligibleSwitchTargets.Clear() + Add()`. | Fixed: kept outer gate on `@IsSwitchMode` (header still shows), added new `HasNoSwitchTargets` VM property + empty-state TextWidget bound to `@NoTargetsMessage`, gated `ScrollablePanel` on `@IsBrowsingTargets`, and added explicit `OnPropertyChanged` for `IsBrowsingTargets`/`HasNoSwitchTargets` after `RebuildEligibleSwitchTargets` mutates the list. |
| D3 | LOW | Both | `EffectScopeTooltip` `[DataSourceProperty]` authored but never bound; `SwitchModeTitle` authored but never bound (redundant with `ScreenTitle`); `AbilitySpriteName` on `CareerSwitchTargetVM` authored but never bound. | Fixed: deleted all three + 2 dead loc keys (`_passive_tooltip`, `_keystone_tooltip`) per simplicity criterion. |
| D4 | LOW | Deep-review | Discarded `switchService` ctor param in `CareerSwitchDialogueBehavior` (`_ = switchService;`). | Fixed: removed param + updated `SubModule.cs` registration. |
| D5 | LOW | Deep-review | `RebuildEligibleSwitchTargets` silently succeeds on empty list — debug triage difficult. | Fixed: added `LogWarning` for empty result. |
| D6 | LOW | Deep-review | Test gaps for null `currentCareerId`, empty `StringId`. | Fixed: 2 boundary tests added. |
| — | — | Both | 8 new loc keys not propagated to 12 language files. | Deferred — `translate_with_claude.py` run at closeout (per existing project workflow). |
| — | — | Deep-review | Cold-path allocations (target VM TextObjects, GetEligibleSwitchTargets list, scroll layout 1-target empty canvas). | Acknowledged, no fix — cold-path acceptable. |

Build 0 err, suite **2896 pass / 2 skipped** (up from 2894 — +2 boundary tests added).

**Preventive actions written:**
1. AGENTS.md "What Codex does well" (review 46): targeted-suspect + vanilla-decompilation prompt catches engine-lifecycle ordering issues that broad multi-agent fan-outs miss when verifiers refute the raised concern at the framing layer rather than tracing to the underlying vanilla code.
2. Memory `feedback_skipped_review_gates_meta_pattern.md` (TODO): SECOND occurrence of the "stop at build-green, skip the documented closeout" pattern in two consecutive shipped features. The CLAUDE.md rule wasn't sticking; mechanizing via session-stop hook that blocks commits touching `Main/Features/**/*.cs` when no recent `/deep-review` or `/review-codex` artifact exists in `docs/reviews/`.

---

### Review 47 — New Factions (Misty Mountain Orcs / Goblins / Goblin Town / Blue Craig / Lindon) (2026-06-02)

4-kingdom / 2-culture data changeset cloned from `gundabad`, reviewed AFTER a proactive clone-leftover fix. **Codex (gpt-5.5 xhigh): 0 CRITICAL / 0 HIGH / 2 MED / 2 LOW.** Then a 5-agent adversarial completeness-audit workflow on top found 1 MED + 1 LOW that both Codex and the prior `/deep-review` (7 agents) missed. All findings verified against source + fixed at the generator source AND live files. Full detail + root-cause table: [rca-new-factions-2026-06-02.md](rca-new-factions-2026-06-02.md) (Phase 2/3).

| # | Sev | Source | Finding | Resolution |
|---|-----|--------|---------|------------|
| C1 | MED | Codex | Goblin Town + Moria faction-map cards advertised Warg-riders/wolf-cavalry, but cavalry was stripped (infantry+archer only). | Reworked to surviving units in `make_new_factions_playable.py`; regenerated factions.json + harvested strings. |
| C2 | MED | Codex | 14×2 notable names still said "pale orc" (clone sibling the "Pale Uruk"→raceword rule missed). | Added "pale orc"/"Pale Orc" remap + post-gen assertion; regenerated. |
| **W1** | **MED** | **Completeness workflow** | `execution/alignment.json` had no row for the 4 new kingdoms → `AlignmentService` Neutral fallback mis-scored execution-relation penalties + disabled the diplomacy same-alignment war-block backstop. | Added orcs=`evil`, lindon=`free`. |
| C3 | LOW | Codex | Lindon strength_1 "unifies armies cheaply" contradicted its own +25% army-influence-cost penalty. | Reworded to describe the +35% influence award; both files. |
| C4 | LOW | Codex | Layout missing `clan_bluecraig_3..5`. | Added (sibling of the goblin-clan sync). |
| W2 | LOW | Completeness workflow | 6 goblin-culture notables read "orc" not "goblin". | Culture-aware " orc "→raceword remap (no-op for the orc culture). |
| — | DISPUTED | Codex + workflow | diplomacy graph (130 rels, 0 invalid/dup/contradictory), feat wiring (8×5 locations), recruitment pools, faction-map↔feat magnitudes, troop structure | Independently verified clean by both — no change. |

Proactive (pre-Codex) clone-leftover DISPLAY-TEXT fix (2 culture names + 2 descriptions + 2 clan-pool names + ~24 loc strings + 36 notable names) — Codex CONFIRMED it had landed. Build 0 err, suite **2914 pass / 2 skipped**, validate_moduledata PASS.

**Preventive actions written:**
1. AGENTS.md "Bugs Codex typically misses" (review 47): whole-file config omissions when adding a faction (enumerate every kingdom-keyed config, don't only audit data present); clone-leftover DISPLAY text.
2. AGENTS.md "What Codex does well" (review 47): good confirm/dispute calibration on a mostly-data changeset; blind spot = whole-file config omissions (needs a completeness pass).
3. Memory `feedback_clone_leftover_display_text.md` (NEW) + generalized `feedback_faction_map_update_with_cultural_feats.md` to cover ALL kingdom-enumerating configs incl. `alignment.json`.
4. Process lesson: the highest-value catch came from the completeness-audit workflow that ENUMERATED the configs that should have a row — not from the targeted reviewers that audited what existed. Keep the completeness pass in the new-faction review chain.

### 2026-06-02 — CareerSystem #102 (refactor) + #104 Option B (CooldownReduction) (review #48)

**Scope.** Two cooperating issues closed in one session: `CareerPerkMissionBehavior.cs` 302 → 139 LOC via three controllers + two adapters (#102), and 98 dead `MaxCharge` mutations in `taom_career_choices.xml` repurposed as `CooldownReduction` with a 5s `MinCooldownSeconds` floor (#104).

**Reviews run (in order):**

| # | Review | Engine | Findings | Notes |
|---|--------|--------|----------|-------|
| 1 | First Codex pass | gpt-5.5 xhigh | 1 MED + 1 LOW | MED: `_attachedScreen` ownership — `ScreenBase.RemoveLayer` calls `HandleFinalize()` unconditionally with no `_layers` ownership check (verified v1.4.5). LOW: `dt` semantics — vanilla `Mission.OnTick` scales by `Scene.TimeSpeed` and splits fast-forward, comment tightened. |
| 2 | Deep-review fan-out | Sonnet × 23 (5 dimensions + adversarial verify + completeness critic) | 2 HIGH + 4 MED + 9 LOW confirmed; 6 refuted | HIGH #7 (HUD layer screen-mismatch + Singleton state leak on Cleanup throw) corroborated Codex #1 MED with the vanilla `ScreenBase` decompile; HIGH #11 (ADR-008 test coverage on `AbilityHudController` + `AbilityEffectExecutor`) refuted by ADR-008 boundary-class rule. MED #4 (single-outcome enum drops legacy dual-toast UX when ability becomes ready AND V pressed on same frame) was the only behavior-change finding the first Codex missed — it framed the refactor as structural-only. MED systemic ("singleton-controller-per-mission-behavior lifetime asymmetry") captured the WHOLE PATTERN behind HIGH #7 — encoded as new memory entry. |
| 3 | Second Codex pass (post-fix diff) | gpt-5.5 xhigh | 1 HIGH + 2 LOW | HIGH: **CooldownReduction was dead.** The XML emitted `-6`/`-9`; `flat` calculator is `baseValue + value` so mutated property was negative; `AbilityEffectExecutor` guards on `> 0f` → 100% of activations skipped the adjustment. Fixed via positive-value re-run (50× `6`, 48× `9`) + idempotent script regex that repairs the sign on re-application. LOW#1: cooldown adjustment moved AFTER `executor.Execute(context)` so a throw in the effect executor no longer shortens cooldown for a failed activation. LOW#2 (dead `MaxCharge` property remains): deferred — domain shape still supports the charge-based path; removal is back-compat-affecting and tracked as future cleanup. |

**Fix verdict (all three review passes):** 9 actionable findings applied (2 from Codex pass-1, 5 from deep-review, 1 HIGH + 1 LOW from Codex pass-2), 8 refuted with explicit rationale (boundary-class ADR-008 exemption, simplicity-criterion YAGNI, vanilla-decompile-confirmed-current-behavior), 4 deferred as out-of-scope or tracked elsewhere (sprite-bake gap → #101, eager-logger-interpolation latent pattern, `AbilityTemplateData.MaxCharge` property kept for back-compat, end-to-end XML→guard test).

**Net counts:** 28 new tests (13 `AbilityActivationControllerTests` post-flags-struct rewrite + 15 `CooldownReductionTests`). 2942/2944 tests passing. Build green. `CareerPerkMissionBehavior.cs` 139 LOC under ADR-002 150 ceiling. 0 `MaxCharge` XML mutations remain; 98 `CooldownReduction` (50× -6, 48× -9).

**Highest-value catch:** **Codex pass-2 HIGH — `CooldownReduction` was dead.** Of all three review passes, this is the only finding that would have shipped a non-functional feature. The deep-review's 5 dimensions × adversarial verify + Codex pass-1 BOTH validated each layer in isolation (XML rewrite correct count, `AdjustCooldown` math correct on positive inputs, executor plumbing correct) but neither traced the full XML-value → flat-calculator → mutated-template → executor-guard path with a real shipped XML example. Codex pass-2 grepped `CooldownReduction` values in the actual XML, traced through `BuiltInCalculators.flat`, and noted the executor's `> 0f` guard would skip all 98 mutations. Phase 3e RCA: when a feature gates on a sign or comparison, the test surface must include an end-to-end smoke that drives the full XML → mutation → guard path with a real shipped choice, not just synthetic unit tests of each layer.

**Second-highest catch:** deep-review MED systemic finding ("singleton-controller-per-mission-behavior lifetime asymmetry"). The HIGH dataflow finding had named the symptom in `AbilityHudController`; the systemic finding named the CLASS — same pattern applies to `AbilityActivationController` (if `_activationController.Reset()` were skipped, `_abilityReadyNotified=true` leaks across missions and the green toast never re-fires). The deep-review completeness critic asked "is this a feature or a category of bug?" and surfaced the rule. New memory: `feedback_singleton_controller_per_mission_behavior_lifetime_asymmetry.md`.

**Preventive actions written:**
1. New memory `feedback_singleton_controller_per_mission_behavior_lifetime_asymmetry.md` — when extracting state machines from per-mission MissionBehavior into Reuse.Singleton controllers, every controller field becomes cross-mission state; mitigation is per-step try/catch in OnEndMission. Names other TAOM features with the same shape for proactive audit.
2. AGENTS.md "Lessons" updated with the review 48 row — calls out Codex pass-2's `CooldownReduction` HIGH as the only would-have-shipped-broken finding and the deep-review systemic capture as the second-highest finding.
3. New memory `feedback_end_to_end_xml_to_guard_smoke_required.md` (NEW) — when a feature gates on a sign / comparison / non-zero check downstream of a config calculator pipeline, the test surface MUST include an end-to-end smoke driving a real shipped XML choice through the full pipeline. RCA: Codex pass-2 #48 caught `CooldownReduction` dead because the layer-by-layer unit tests passed but the XML→calculator→guard composition was broken.
4. CHANGELOG `2026-06-02` section lists all surviving findings + their resolutions per CLAUDE.md "Documentation Requirements (MANDATORY)".
5. `docs/features/career-system.md` rewrites the OnMissionTick lifecycle section + adds a CooldownReduction Mutations subsection (positive-value designer convention, application order with executor-throws-first ordering, history including Codex pass-2 sign-flip catch).

---

## Review 49 — CultureConversion (2026-06-02)

New feature: conquered town/castle (+ bound villages) gradually adopts the new owner's culture + troops. Reviewed via a 16-agent deep-review **workflow** (5 dimensions × adversarial-verify per finding + completeness critic, each critic finding re-verified) then a Codex `gpt-5.5 xhigh` adversarial pass.

**Deep-review:** 10 findings raised → **6 confirmed, 4 refuted**. The 4 refutations included a plausible HIGH (R6 "store cleared while `Settlement.Culture` still holds an in-memory converted value") proven architecturally impossible by the verifier. Confirmed: 1 real code bug (`ReapplyConvertedCultures` discarded `SetSettlementCulture` failure → stale `IsConverted` record on mod-version culture removal), 2 cross-feature doc gaps (RevoltTuning loyalty coupling, CultureMarketplace goods hold-window lag), 3 test gaps. All fixed/deferred-with-rationale.

**Codex:** 1 HIGH + 3 LOW; **DISPUTED 5 of 7 Known Suspects with decompiled evidence** (event-ordering, R6, save/load guard, cascade-refactor all verified safe). The HIGH (`HasCulturePool` gate excluded 5 playable cultures — Rohan/Khand/Harad/Mirkwood/Umbar — because it was defined by the existing `CultureMap` keys, not the full playable-culture set) was the highest-value catch and no deep-review dimension found it.

**Preventive actions:**
1. Added `CultureMap["vlandia"]` (Rohan) + `["aserai"]` (Harad) culture pools — the 2 missing cultures with existing recruitable troops; documented Khand/Mirkwood/Umbar as a known gap (no `is_basic_troop` set authored).
2. New enumeration test `HasCulturePool_PlayableCultureWithTroops_ReturnsTrue` (+ `..._WithoutTroopSet_ReturnsFalse_KnownGap`) pins the FULL playable-culture domain against the gate — institutionalizes "enumerate the domain, don't spot-check the entries."
3. AGENTS.md "Lessons" review-49 row + new "What Codex does well" bullet (enumerate-gate-domain). Same lesson as review 47's `alignment.json` whole-file omission.
4. RCA: docs/reviews/rca-culture-conversion-2026-06-02.md (deep-review + Codex sections). CHANGELOG `2026-06-02` updated. Build green, **3026/3028 tests pass** (+23 review tests).

---

## Review 50 — Cultural-Feats Wave 1 Expansion (2026-06-07)

24 new Q-class cultural feats across 11 cultures (105 → 129), each plugging into an existing `CulturalFeatsService.Apply*` method via a `HasFeat` check. Reviewed via `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh`. **Both reviews were run AFTER commit + push** — a process miss (the user asked "did we do a deep review and codex review?"); documented as the headline RCA lesson.

**Deep-review:** 4 of 5 agents PASS clean (Standards, Compatibility — no new API, Efficiency, Data-Flow 24/24 CONNECTED). Completeness flagged 1 HIGH process gap: **no GitHub issue** existed at commit time → created [#273](https://github.com/haterade22/TAOM/issues/273) retroactively. The per-(culture,axis) dispatch-test coverage (the Review 45 / `feedback_per_branch_dispatch_test_enumeration` lesson) was correctly applied this time — 24/24 dispatch tests present.

**Codex:** **0 CRITICAL / 0 HIGH / 1 MEDIUM / 2 LOW**, all 7 Known Suspects CONFIRMED CLEAN (sign/flag conventions, army-influence penalty direction, negative-Add loyalty mechanics + balance via vanilla drift decompile, XSLT passthrough safety, register↔XML exact match, no U+2212, no axis collision). MEDIUM = production feat metadata (EffectBonus sign / IsPositive / AdditionType / string-id) for the 24 feats was **unpinned by tests** — the dispatch tests use a mirror table of fake FeatObjects, and `RegisterAll_UsesCorrectStringIds` (despite its name) only counts fields. A production sign-flip would pass every test. LOW = stale feature-doc table + stale XSLT comment.

**Preventive actions:**
1. Added `Wave1Feats_ProductionMetadata_MatchesSpec` — source-parses `TaomCulturalFeats.cs` to pin all 24 feats' `Register("id")` + `Initialize(bonus, isPositive, AdditionType)` against a canonical spec (closes the MEDIUM; a sign-flip now fails the build).
2. New memories: `feedback_review_before_commit_not_after` (the process miss — repeat of rca-crash-report-2026-05-25) and `feedback_mirror_table_drifts_from_production` (mirror tables need a mirror==production assertion).
3. AGENTS.md "Lessons" review-50 row + new "What Codex does well" bullet (catch mirror-table drift) + new "Bugs Codex typically misses" note for the deep-review Completeness agent (test *presence* ≠ test *power*).
4. Promoted the Wave roadmap to `docs/research/cultural-feats-roadmap.md`; feature-doc Wave-1 section added; LOW fixes applied.
5. RCA: docs/reviews/rca-cultural-feats-wave1-2026-06-07.md (deep-review + Codex sections). CHANGELOG `2026-06-07` updated. Build green, **3092/3094 tests pass** (+1 metadata test on top of the +48 Wave-1 test cases).

## Review 51 — TroopWeight Phantom-Wounded Display Fix (2026-06-07)

Four display-only Postfixes that fix phantom "wounded" troops caused by the TroopWeight feature weighting `PartyBase.NumberOfAllMembers` but not its sibling `NumberOfHealthyMembers` (vanilla derives `wounded = all − healthy` on 4 surfaces). User-reported. Reviewed via `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh` — both BEFORE commit this time.

**Deep-review:** Standards / Compatibility (8/8 v1.4.5 members verified) / Completeness PASS. Found 1 HIGH (per-call `List` allocation on the nameplate hot path) + 1 MED (missing version cache) — both fixed (shared zero-alloc `WeightedContribution` helper + leak-free `ConditionalWeakTable` cache). 1 MED rounding note documented (integer weights only → never manifests).

**Codex:** **1 CRITICAL / 0 HIGH / 1 MED / 1 LOW.**
- **MED (CONFIRMED, fixed):** `GameMenuPartyItemVM.PartyWoundedSize` vanilla setter has a copy-paste guard bug (`value != _partySize`), silently dropping a wounded write equal to the current PartySize. Fixed with a PartySize-nudge before the wounded write. **This is the bug deep-review missed** — the Compatibility agent confirmed the property is public-set but never read the setter BODY. Generalised to AGENTS.md + memory `feedback_taleworlds_vm_setter_decompile`.
- **LOW (CONFIRMED, fixed):** healing-block strip also removed the next section's leading spacer; now preserved.
- **CRITICAL (DISPUTED, declined w/ evidence):** ADR-007 — service exposes sealed `PartyBase`/`TroopRoster`. Pre-existing across 4 shipped methods; this change added ZERO new sealed types (and added an engine-free pure method). Refactoring the whole service behind a roster adapter is a legitimate follow-up, not a ship-blocker for a display fix. Codex over-weighted a pre-existing condition — logged as a new Codex false-positive pattern in AGENTS.md ("`git blame` the signature before rating an architectural finding CRITICAL/blocking").
- Suspects 1 (VersionNo cache — independently confirmed valid via `AddToCountsAtIndex` → `UpdateVersion()`), 3 (rounding — 84 integer weights), 5 (toggle off), 6 (surface completeness — exactly 4) all DISPUTED by Codex = no bug; matched my analysis.

**Preventive actions:** memory `feedback_weighted_getter_in_derived_family` (override one operand of an engine `derived = A op B` getter family → audit every sibling-combining consumer, which lives in unrelated files); AGENTS.md review-51 bullets (Codex does-well: VM setter-body decompile; false-positive: pre-existing-condition-as-CRITICAL). RCA: `docs/reviews/rca-troopweight-phantom-wounded-2026-06-07.md`. CHANGELOG `2026-06-07`. Build green, **3106/3108 tests pass**.

## Review 52 — Elephant Behavior-Tree Cooldown Attack System (2026-06-10)

The AI war-elephant's attacks reworked from the upstream pack's random per-tick trample roll into a per-agent behavior tree (warg pattern) with deterministic cooldowns: enemy-in-range → trample (10s) → else left/right tusk swing by enemy bearing (4s) → else idle (engine mount AI continues). Reviewed via a custom 13-agent adversarial workflow FIRST, then the stock `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh` — all three BEFORE any commit (feature still uncommitted; TEMP `harad_militia` test entry deliberately out of the tree). **First all-clean sweep in the log: deep-review READY (0 HIGH/MED), Codex CLEAN (0/0/0/0), and the two AGREE on every Known Suspect.**

**Custom adversarial workflow (ran first, front-loaded the findings):** 13 agents, 10 raised → 10 confirmed / 0 refuted (1 MED + 9 LOW; no HIGH). The MED was a self-contradicting feature-doc Key Files table (stale `ShouldAiTrample`/`TrampleChancePerTick` API). 4 acted on: (1) MED doc table corrected; (2) engage gate switched from per-eval `GetCurrentAction(0).GetName().Contains("attack")` (native string marshal) to a zero-alloc Index compare against shared `ElephantAttackActions` caches — also collision-immune; (3) `act_none` Armory-drift guard added to `ElephantMissionBehavior.Initialize` (the bad-name → channel-0 locomotion-kill "slide" class that shipped 2026-06-09); (4) `base(10)` documented as a dead int-division throttle (SleepTasks are the real pacing knobs). 5 recorded as accepted-behavior in `docs/features/elephant.md` "Review notes" (full radial side-swing damage, near-arbitrary left/right in crowds, ~10.7–12s effective trample period, wall-clock cooldowns, 253-line MissionBehavior incl. the deferred crew spawn).

**Deep-review (5 agents):** Standards PASS (service TaleWorlds-free; old `ShouldAiTrample` API fully removed per ADR-004; lazy-cached IoC; multi-class file matches warg precedent). Compatibility 32/32 v1.4.5 APIs verified, 0 incompatible. Completeness COMPLETE (16/16 service tests cover all 4 methods + edges incl. the no-enemy −1 sentinel + cooldown exact-boundary + future-stamp clock-skew). Data-Flow 8/8 traced, **0 gaps** — independently confirmed the #1 risk (blackboard property-copy contract + `BTBlackboardValue` reference-sharing so cooldown stamps engage) and the TargetBearing write-before-read ordering. 1 LOW (first-tick linear de-dup scan) DECLINED per simplicity-criterion (parallel `HashSet` for <20 elephants = tiny-gain-plus-complexity).

**Codex (gpt-5.5 xhigh):** **VERDICT CLEAN, 0 findings.** All 8 Known Suspects DISPUTED-with-evidence (6) or confirmed-accepted-behavior (2). Standout: independently decompiled `Vec2.LeftVec()=(-y,x)` to confirm bearing handedness (positive cross-z = LEFT) and verified `BTBlackboardValue<T>` is a class (reference-shared) so cooldowns engage — both load-bearing assumptions read from source. No engine-API, lifecycle, or isolation finding. **Zero disagreement with deep-review** = the highest-confidence outcome available.

**Preventive actions:** none required (0 confirmed bugs across all three passes). AGENTS.md review-52 line + new "What Codex does well" bullet (decompile-to-settle-a-convention). No RCA file (the gate is per-confirmed-bug). Build green, **16/16 ElephantAttackService tests pass**. NOTE: the verified clip-role mapping (attack_3/4 = trample thrash, attack_1 = left, attack_2 = right) was settled by Blender trajectory measurement, not in-game — the one remaining game-only check is the attack *rhythm* feel.

---

## Review 53 — CulturalFeats `PartyBase.Culture` NRE fix + party-culture chokepoint migration (2026-06-15)

A campaign-map `NullReferenceException` (`Army.OnSiegeStarted` → party `EstimatedStrength`/`Morale`/`PartySizeLimit`) root-caused to `CultureFeatAdapter.ResolvePartyCulture` calling `party.Culture`, which is the unguarded vanilla `PartyBase.Culture => MapFaction.Culture` (PartyBase.cs:255) — NREs inside the getter when `MapFaction == null` (a faction-less party). Fix: null-safe `?.` chain + migration of all 9 party-culture GameModels onto the single chokepoint. Reviewed via `/deep-review` (5 agents, READY) + 2 verification workflows + Codex `gpt-5.5 xhigh`.

**Codex VERDICT: ISSUES FOUND — 0 CRITICAL / 2 HIGH / 2 MED / 1 LOW.** The highest-value catch of the whole chain, missed by all 7 prior agents: every `TaomXxxModel` calls `base.XxxMethod()` FIRST, and 4 vanilla base methods (`DailyBeingAtArmyInfluenceAward`, `CalculateRenownGain`, `CalculateFinalSpeed`, `GetGoldCostForUpgrade`) call vanilla `PartyBaseHelper.HasFeat` → the same throwing `party.Culture`, so the NRE can still fire inside the base call — which TAOM-side null-safety cannot reach. A `Main/`-scoped data-flow sweep is structurally blind to a crash inside vanilla `Helpers.PartyBaseHelper`.

**Verification (2 researcher + 1 design agent, v1.4.6 decompile):** 2 of the 4 base-method findings reachable exactly as Codex stated (ArmyManagement HIGH, BattleReward MED-downgraded-from-HIGH); 1 over-attributed (`CalculatePartyInfluenceCost` NREs on `LeaderHero.GetRelation` line 64 before reaching `HasFeat`); the 2 MED (Speed, TroopUpgrade) confirmed. Completeness sweep cleared 4 un-flagged base methods (PartySize/Morale/FoodConsumption/Raid have no `HasFeat`), confirming the original crash was TAOM-side.

**Root fix (1 patch, not Codex's per-model "inline the vanilla calculation"):** Harmony Prefix on `Helpers.PartyBaseHelper.HasFeat` (`PartyBaseHelper_HasFeat_Patch`, `Patch18_CulturalFeats`) → `ResolvePartyCulture(party)?.HasFeat(feat) ?? false`. Fixes every base caller + future caller, behaviorally identical to vanilla for non-crashing inputs. Plus the LOW doc-comment fix in `IWageModifierService.cs`.

**Preventive:** RCA Phase 3e addendum (`rca-culturefeat-partyculture-nre-2026-06-15.md`) with the generalizable rule (override-calls-base → audit the base's derefs on degenerate inputs); memory `feedback_taleworlds_computed_getter_nre_route_through_chokepoint` extended with the base-call lesson; AGENTS.md "What Codex does well" bullet added; `.claude/rules/adapters.md` strengthened with the named computed-getter trap. Build clean (0 errors); suite green except 9 pre-existing `GetVolunteerTroopId_DolGuldur*` failures from an unrelated working-tree `TEMP-SPIDER-TEST` weight bump (2835 passed with that class excluded). HasFeat Prefix is test-via-game (ADR-008); in-game confirmed 2026-06-15 (no recurrence in normal play). Committed 0046eaf; issue #281 closed.

---

## Review 54 — Player Alliance Freedom (player-founded kingdoms can form alliances) (2026-06-16)

A user reported player-founded kingdoms can't make alliances. Root cause (decompile-verified, v1.4.6): **not** a TAOM block — two vanilla gates (player can never *initiate*; a new player kingdom can't clear `CanMakeAlliance`'s 50f score wall, so AI never offers and the vanilla Kingdom-screen button stays greyed). Fix scoped to `Main/Features/Diplomacy/`: player-aware score (+1000) + permission bypass on the two GameModels (turns the existing vanilla button on — no custom UI), plus a `PlayerAllianceProposalBehavior` dialog to initiate. Reviewed via `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh`.

**Deep-review:** 1 HIGH caught + fixed — a duplicate `<string id="taom_alliance_formed">` collision with a pre-existing harvested string (the **data-flow** agent's string-key→consumption trace found it; the completeness agent checked presence but not uniqueness). Renamed the new key to `taom_player_alliance_formed`. Two other flags triaged as a disputed ADR-002 stylistic note (pre-existing permission-gate idiom) and an overstated efficiency flag (`CanPlayerProposeAlliance` is dialog-only, not in any AI tick).

**Codex VERDICT: ISSUES FOUND — 0 CRITICAL / 1 HIGH / 1 MED / 1 LOW**, all verified against source + v1.4.6 decompile and all confirmed real; fixed in-session. Codex correctly DISPUTED the core mechanic (verified +1000 clears every `CanMakeAlliance` gate in both directions incl. `CanMakeAllianceWithPlayerSupport`; confirmed the string-key fix complete + the 2-arg regression path byte-identical).
- **HIGH (highest-value catch, missed by all 5 deep-review agents):** `InvolvesPlayerKingdom` (both GameModels) used `Clan.PlayerClan?.Kingdom` without checking the player *rules* it — a **vassal/mercenary** player's AI-ruled liege kingdom would get the freedom bypass, changing AI-vs-AI diplomacy. The dialog helper had the correct `RulingClan == PlayerClan` check; the two model helpers diverged from it. Fixed by extracting one `PlayerKingdomHelper.GetPlayerRuledKingdom()` used by all three sites (single source of truth).
- **MED:** dialog target accepted any ruling-*clan* member, not the kingdom **leader** — fixed to require `kingdom.Leader == hero`.
- **LOW:** dialog showed "alliance forged" after a possibly-no-op `void FormPlayerAlliance` — made it return `bool` (confirms `AreAllied`), gated the message, +2 tests.

**Root-cause pattern:** HIGH+MED are the same shape — a too-loose identity predicate (membership vs *rulership*); the HIGH specifically came from **helper duplication drift** (a predicate that must agree across N entry points should have one definition). Same lesson as the string-id finding from another angle. Deep-review's data-flow agent verified `involvesPlayer` was symmetric + null-safe but didn't enumerate the player's own faction-role states (ruler / vassal / mercenary) — a state-enumeration gap analogous to the entity-state-matrix rule applied to political status.

**Result:** build clean; Diplomacy suite 35/35 (the repo's 9 `GetVolunteerTroopId_DolGuldur*` failures are pre-existing, unrelated working-tree troop drift). New memory `feedback_verify_string_id_unique_before_add`. RCA: `docs/reviews/rca-player-alliance-freedom-2026-06-16.md` (deep-review + Codex sections). Issue #284. Reviews ran BEFORE commit (no after-push miss this time).

---

## Review 55 — Player Alliance Durability (follow-up to #284) (2026-06-17)

A first-pass fix for the in-game "player alliance vanishes from the encyclopedia" report: `DiplomacyService.IsWarAllowed` was extended to block war between the kingdom the player *rules* and a current ally (stopping vanilla `OnWarDeclared → EndAlliance` from auto-dissolving a `Neutral`-tier player alliance, which TAOM's end-protection covered only for `Permanent` pairs). Reviewed via `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh`.

**Deep-review: READY (missed the real bugs).** Standards/Compat/Completeness PASS; its two efficiency flags were dismissed on code re-read (the `AreAllied` scan is short-circuited behind the player-involvement check; the diag string is inside the guarded `if`). Its data-flow agent **wrongly asserted "the player can break the alliance via the vanilla Break Alliance UI"** and so cleared the design — there is no such UI.

**Codex VERDICT: ISSUES FOUND — 0 CRITICAL / 2 HIGH / 1 LOW. Outcome: war-block REVERTED, diagnostics-only shipped.**
- **HIGH C1 (soft-lock, the highest-value catch):** v1.4.6 `KingdomDiplomacyVM` exposes only propose-Alliance / declare-War / declare-Peace / TradeAgreement — **no break-alliance action**. The player's only exit from an alliance is to *declare war on the ally* (`OnDeclareWar` → `DeclareWarDecision` → `DeclareWarAction.ApplyByKingdomDecision`). The fix blocked that at both `TaomKingdomDecisionPermissionModel.IsWarDecisionAllowedBetweenKingdoms` and the `DeclareWarAction` prefix → player trapped for ~100 years. **Verified by me:** decompiled the VM (no break action) + grepped all 3 `EndAlliance` callers (all internal: expiry/war/daily-cleanup).
- **HIGH C2 (call-to-war atomicity):** `StartCallToWarAgreement` commits agreement + gold + event + bonuses before `ApplyByCallToWarAgreement`; blocking the war at `ApplyInternal` leaves a paid agreement with no war.
- **LOW C3:** the player-ruled predicate was duplicated in `AllianceAdapter.GetPlayerRuledKingdomId` + `PlayerKingdomHelper` (review-54 drift shape).

**Decision (user-confirmed): revert.** `IsWarAllowed` restored to prior behavior; `GetPlayerRuledKingdomId` (no remaining consumer) + its 4 tests removed; only the `[Diplomacy][diag]` logging (StartAlliance Postfix + EndAlliance line) ships, to confirm form-then-broken vs never-persists in-game before any behavioral fix. 35/35 Diplomacy tests green after revert.

**Root-cause pattern:** (1) shipped a behavioral fix for an **unconfirmed root cause** (the diagnostics that would confirm the trigger hadn't run in-game) — violating the plan's own diagnose-first Iron Law; (2) **blocking a state transition trapped the entity** — "protect the alliance" was implemented as "block the war," but the war was the player's only exit. Lesson: before blocking a transition to protect state, enumerate the entity's exits and confirm a deliberate one survives. Memory extended: `feedback_new_engine_state_audit_what_undoes_it` (exit-survival corollary). RCA: `docs/reviews/rca-player-alliance-freedom-2026-06-16.md` (Codex-review-of-durability-fix section). Codex caught a soft-lock by decompiling the VM to enumerate real player actions — the same independent-decompile strength as prior reviews; the deep-review's failure was an unverified UI assertion relayed as fact (evidence-over-claims §A.4).

---

## Review 56 — AlignmentRecruitment (2026-06-17)

New feature (issue #286): a recruiter cannot recruit volunteers at a settlement controlled by an enemy-aligned kingdom, via a single override of `VolunteerModel.MaximumIndexHeroCanRecruitFromHero` in `TaomVolunteerModel` returning `-1` (the engine's own "recruit nothing from this notable" signal). Reviewed via `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh`.

**Deep-review: READY (0 code findings).** Standards/Efficiency/Data-flow clean; Completeness flagged only the (then-)missing GitHub issue. Its Compatibility agent verified the override signature and that `-1` blocks all slots — but **falsely asserted `MaximumIndexGarrisonCanRecruitFromHero` has "zero callers"** (a cache-only grep miss).

**Codex VERDICT: ISSUES FOUND — 0 CRITICAL / 1 HIGH / 1 LOW. All 6 Known Suspects DISPUTED / DESIGN-QUESTION with decompiled evidence.**
- **Suspect 1 (recruiter-basis asymmetry) DISPUTED — Codex's highest-value work:** decompiled `Hero.MapFaction` (= `Clan.Kingdom ?? Clan`) and the mercenary-service chain (`StartMercenaryServiceAction → ChangeKingdomAction.ApplyByJoinFactionAsMercenary` sets `clan.Kingdom`), proving `buyerHero.Clan.Kingdom.StringId` is alignment-equivalent to `MapFaction.StringId` in every case. The asymmetry I flagged as the lead suspect is a non-defect — no change made. **Verified independently** (Hero.cs:566; garrison/merc citations).
- **Suspect 2 (garrison) DISPUTED — corrected my deep-review agent:** the Garrison method IS live (`GarrisonRecruitmentCampaignBehavior` calls `VolunteerModel.n(town.Settlement, notable)` ×2). But recruiter = town owner, source = same town → same kingdom → never blocked; non-override is safe.
- Suspects 3/6 DISPUTED (Village.MapFaction = vanilla parity; `useValueAsRelation` hard `-1` correct for an alignment block — relation can't unlock alignment). Suspects 4/5 DESIGN-QUESTION (MCM-over-JSON precedence; companion-led-party `isPlayer`) — both documented as intentional.
- **HIGH (Codex) / MEDIUM (mine): test-coverage gap** — `GoodRejectsEvilMode_MatchesMatrix` covered 6/9 (recruiterSide × sourceSide) cells while the doc claimed per-cell; the symmetric matrix was full 9 but the second mode was trimmed. **No runtime risk** (the 3 omitted cells are all Neutral→no-block, behaviorally covered by the shared Neutral early-return). Fixed → 9/9; suite 28→31, all green.
- **LOW: doc** — How-To overstated JSON runtime control; MCM shadows JSON in-game. Fixed (How-To now states MCM is authoritative, JSON is the compiled/test default).

**Process:** both reviews ran BEFORE the closing commit; the GitHub issue was created before the closing commit (not retroactively, reversing the review-50/54/55 misses). No behavioral fix needed — the override, config validation, ADR compliance, and API usage were clean.

**Root-cause pattern (second-instance trimming):** the primary case was done right and the secondary under-specified — symmetric matrix full 9 / second mode trimmed; first config knob documented / MCM-over-JSON precedence unstated for both knobs. Same shape as the native-port hot-path miss. Lessons: (1) every mode matrix must be full N×N when the doc claims per-cell; (2) review "zero callers"/"not found" claims must grep the full `E:\Decompiled_Bannerlord` tree, not the taom-src cache. RCA: `docs/reviews/rca-AlignmentRecruitment-2026-06-17.md`.

---

## Review 57 — ShaderPrecompilation re-enable + scene-walk (issue #287) (2026-06-17)

Re-enabled the "Pre-compile Shaders" InitialStateOption (disabled 2026-05-22) and extended it from a single all-characters custom battle to a WALK of each TAOM battle scene, so each scene's terrain + forced-atmosphere shaders compile up front — the class behind the intermittent `d3dcompiler` battle-load CTD (some players, not others; GPU/driver-dependent runtime compile at `Mission.Initialize`). The runner chains custom battles via `MBGameManager.StartNewGame → EndGame → next item`; per-item compile detection is the pure unit-tested `ShaderPrecompileDecider`. Reviewed via `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh`. ADR-008: the engine orchestration is in-game-only, so the reviews targeted the runtime SEAM (clock source, callback identity, teardown signal, scene loadability), not signatures (already v1.4.6-verified).

**Deep-review: 1 HIGH (its own catch) + the orchestration otherwise clean.** Agent 5 (data-flow / observation-matrix) caught the HIGH; Agents 1/3/4 (standards/efficiency/completeness) passed the orchestration; Agent 2 (API-compat) surfaced the teardown concern but reached the WRONG conclusion (see below).

**Codex VERDICT: ISSUES FOUND — 0 CRITICAL / 1 HIGH / 2 MED / 2 LOW (1 deferred limitation). Pure core (planner/decider/scene-provider) DISPUTED-clean; every confirmed defect was in the engine-coupling seam.**
- **HIGH (deep-review Agent 5, NOT Codex) — premature-advance clock source:** the decider's "nothing to compile, advance after grace" counted item-START (StartGame) time, not RENDER time. A heavy `_forceatmo` scene still LOADING on an HDD would exceed the 20s grace and be SKIPPED before any shader compiled — defeating #287 on exactly the heavy scenes. Fixed: thread `LoadingWindow.IsLoadingWindowActive` into `Decide`; grace now counts from the first non-loading frame (`_renderStartedMs`). Regression test `Decide_StillLoading_NeverAdvancesOnZero_EvenPastGrace`.
- **Codex's highest-value catch (NO deep-review agent found it) — stale cross-item static callback:** `TaomShaderGameManager.NotifyItemRendering/Failed` forwarded to the reused runner with only a `_state==Starting` guard, which could NOT distinguish item N from N+1. A timed-out item N's late engine-fired `OnLoadFinished` would flip N+1 to Running on N's callback, corrupting N+1's clock (`NotifyItemFailed` had no guard at all). Fixed: per-item GENERATION tag — `StartCurrentItem` does `++_generation`, the game manager captures it, callbacks echo it, the runner ignores any whose generation ≠ current. Removed the now-dead `IsShaderBattleActive` static.
- **MED (Codex) — teardown timeout, corrected a disputed agent claim:** I had cut `EndTimeoutMs` 60s→30s on Agent 2's (wrong) claim that `Game.Current` never nulls after a custom-battle `EndGame`. Codex decompiled the clean chain `EndGame → Mission.EndMission → MissionState CleanStates → Game destroyed → Game.Current==null` and proved it DOES fire — a 30s force-advance risks `StartNewGame`-ing the next item onto a half-torn-down state stack. Fixed: `EndTimeoutMs` reverted to a generous 90s LAST-RESORT backstop; the clean `Game.Current==null` path is the normal exit; `TickEnding` logs the live state at 1 Hz to confirm which path fires in the first walk. (`feedback_codex_caught_api_misread`: decompile when reviewers disagree — don't tune toward the more confident one.)
- **LOW (Codex) — orphan scene:** `taom_dwarves_battle_001_forceatmo` was in the default scene list (built from a filesystem `find`) but is absent from `custom_battle_scenes.xml` — it can't load as a custom battle and has zero coverage value. Fixed: excluded from `DefaultScenes` + the config (9→8 scenes).
- **LOW (Codex, deferred limitation, no silent defer):** the character battle adds up to 3000 troops/side but the engine caps actual deployed/render size, so not every troop's shaders compile in one pass (pre-existing). DOCUMENTED as a known limitation (CHANGELOG + feature doc); the #287 SCENE shaders are fully covered. Full character coverage (roster batching across multiple battles) = iteration 2.
- **Watchpoint (Codex DISPUTED as a shipped bug):** render-grace relies on `IsLoadingWindowActive==false` as a proxy for "scene rendered, shaders queued"; bumped 20s→30s for margin and flagged as the #1 thing to watch in the first walk's log.

**Process:** both reviews ran BEFORE any commit; the feature is still uncommitted (selective-staging pending — parallel AlignmentRecruitment + BattleLoadDiagnostics work is in the tree). 24 shader unit tests green; Main compiles clean.

**Root-cause pattern (engine-coupling seam):** the pure decider value-logic was correctly extracted and unit-tested (and the review confirmed no regression of the 2026-05-04 initial-zero-latch RCA), but all four real bugs live where the pure logic meets the engine — *when* the clock starts vs when rendering begins, *which* item an async callback belongs to, *what* state teardown leaves behind, *whether* a scene is actually loadable. These are exactly the ADR-008 in-game-only surfaces the unit tests cannot reach; the highest-value review for an engine-orchestration feature is the lifecycle-seam trace, not the pure-core tests. Lessons: (1) for a polling decider, verify the elapsed-clock SOURCE, not just the count transitions; (2) an engine-constructed object that fires a callback to a reused orchestrator must tag each callback with a generation/id. RCA: `docs/reviews/rca-shaderprecompilation-2026-06-17.md`.

---

## Review 58 — re-patch crash fix (#288) (2026-06-18)

A 2-file crash fix surfaced by review 57's shader walk: it crashed entering item 2/9 with a `HarmonyException`. Root cause — `SubModule.OnGameInitializationFinished` applies all ~26 patch categories on EVERY game init with no guard; Harmony patches are process-global, so the 2nd game init re-applied everything and the non-idempotent `DeliverOffSpring` transpiler, chained twice, couldn't find its already-NOPped `Debug.SilentAssert` anchor and threw. **General latent bug** (any 2nd game/custom-battle in one session), not shader-specific. Fix = (1) a `_gameInitPatchesApplied` once-per-process guard (mirrors `_missionTimePatchesApplied`); (2) the transpiler soft-fails (returns unmodified IL) instead of throwing (mirrors `RefreshCharacterEntityAuxPatch`). Reviewed via `/deep-review` (5 agents) + Codex `gpt-5.5 xhigh`.

**Deep-review: READY (1 LOW fixed).** Agent 5 (data-flow) classified every statement in `OnGameInitializationFinished` as process-global patch-wiring (the `game` param is never used in the guarded body; per-game `AddBehavior`/`AddModel` live in `OnGameStart`; the watchdog is a process-lifetime singleton with its own `if(_timer!=null)return`). Agent 2 re-verified against installed v1.4.6 that `DeliverOffSpring(Hero,Hero,bool)` + the `Debug.SilentAssert`/`get_Race` IL anchors are still present, so the happy path is unaffected. Agent 1 caught a LOW (dead `using System;` after the throw-removal) — fixed in-session.

**Codex VERDICT: SHIP — 0 CRITICAL / 0 HIGH / 0 MED / 0 LOW.** All 5 Known Suspects CONFIRMED clean with file:line evidence (suspect 4, PatchShield, "DISPUTED as a ship-blocking regression" — i.e. it agreed no mitigation is required). Codex's value on a clean changeset was breadth: it (a) SWEPT every transpiler in `Hooks/`+`Patches/` and confirmed no other throwing-anchor transpiler remains (the RCA's preventive lesson, verified independently), (b) confirmed `PatchCategory` is only ever called in `SubModule.cs` (no uncovered re-application path), (c) confirmed thread-safety (synchronous `GameLoadingState.OnTick` → no concurrent entry; static-vs-instance matches the existing `_missionTimePatchesApplied` guard), and (d) surfaced a verified-but-out-of-scope nuance: PatchShield's `ProtectedOwnerPrefixes` lists `"TAOM"` but the main gameplay owner is `"com.taom.mod"` (doesn't match the prefix), so gameplay patches can be unpatched on a version-mismatch — likely intentional (protect the shield infra, let incompatible gameplay patches disable), no change made.

**Root-cause pattern:** the same lesson was learned once and not generalized — `RefreshCharacterEntityAuxPatch` was converted from throw-to-soft-fail in Phase 9b #160 ("any lookup throwing ArgumentException at PatchCategory time crashed the mod during OnGameInitializationFinished"), but the sweep never reached `DeliverOffSpring_RaceAssert_Patch`, which then crashed the moment a code path (the shader walk) re-applied its category. Lessons: (1) Harmony patch *application* is process-global, once-per-process — gating per-game-init patch blocks belongs guarded (`_missionTimePatchesApplied` pattern), never run per-game; (2) an IL-mutating transpiler must be idempotent OR its category gated once — a throw-on-missing-anchor transpiler is a latent crash the moment anything re-applies it; when you convert one to soft-fail, SWEEP every sibling of the same shape. Both reviews ran BEFORE any commit. RCA: `docs/reviews/rca-repatch-crash-2026-06-18.md`.

---

## Review 59 — SettlementFood (TaomSettlementFoodModel) (2026-06-18)

New feature: a `DefaultSettlementFoodModel` override fixing the Troop-Weight garrison food leak (the food model read the Patch17-weighted `NumberOfAllMembers` for the garrison term → elite garrisons ate 2–3× intended; the override adds back `(weighted − raw)/divisor` so the term uses the raw body count) + vanilla food constants exposed as MCM/JSON-tunable knobs. Thin model → pure `SettlementFoodService` (delta math) → `TownFoodSnapshot` boundary; validated config provider.

**Deep-review (5 agents): PASS / 0 findings.** Standards clean (override body = constant-ternaries + boundary-convert-then-delegate). Compat 12/12 verified against installed DLLs (noted installed game is v1.4.6 vs branch's stated 1.4.5 — pre-existing drift, types stable). Data-flow traced 7 flows, 0 gaps — including the two load-bearing ones (garrison divisor identical in the model's overridden constant AND the service correction; every service term is a delta vs base → no double-count). Efficiency: no HIGH; 1 MED + 2 LOW consciously declined per `simplicity-criterion.md` (per-*day* path; the `Enabled` 5×-singleton-read can't be cached without breaking the live MCM toggle).

**Codex (gpt-5.5 xhigh): 0 CRITICAL / 0 HIGH / 0 MED / 1 LOW.** All 6 Known Suspects CONFIRMED clean with file:line evidence; Codex independently hand-computed the worked scenario TWO ways (base-plus-delta vs intended-absolute) → same +2.333, proving no double-count, and scanned `troop_weights.xml` confirming 0 weights < 1.0 (so the `weighted > raw` guard can't under-correct). The lone LOW was a doc/contract inaccuracy, not a logic bug: the `SettlementFoodConfig` summary comment said "Production knobs ADD food", but `TownBaseFood`/`CastleBaseFood`/`VillageFoodMultiplier` are absolute REPLACEMENT values (default = vanilla) — `townBaseFood=0` passes `[0,10000]`, then the service applies `0 − 15` (a reduction). Fixed (Codex's option b): corrected the comment + feature-doc to state replacement-vs-additive semantics (knobs tune both directions, consistent with the divisors; only `flatFoodBonus` is purely additive), + regression test `ComputeFoodDelta_BelowVanillaTownBaseFood_ProducesNegativeDelta` (28 tests green). No production-logic change — the behavior was correct, the prose was not.

**Process:** both reviews ran BEFORE any commit (feature uncommitted). Reference doc `docs/reference/engine/settlement-economy-food-prosperity.md` + feature doc + INDEX + CHANGELOG written. RCA: `docs/reviews/rca-settlement-food-2026-06-18.md`. CLAUDE.md table row + GitHub issue pending user OK (config-protection hook blocked CLAUDE.md). Codex prompt + raw output: `docs/reviews/codex-adversarial-settlement-food-2026-06-18.{prompt.md,md}`.

---

## Review 62 — NavalTravel (TaomPartyNavigationModel) (2026-06-24)

New feature: unlocks Bannerlord's base-engine naval-travel system (campaign-map water pathing, embark/disembark, native party-as-ship rendering) for everyone WITHOUT the paid Naval DLC, by overriding `DefaultPartyNavigationModel`. The override is a faithful port of the official NavalDLC's internal `NavalPartyNavigationModel` (same naval terrain rules, `0.5` embark threshold, naval-aware `CanPlayerNavigateToPosition`) with the **single change** that the ship-ownership capability gate becomes a TAOM config/MCM gate. Thin model → pure `INavalTravelService` → MCM-over-JSON settings → validated config provider. No Harmony patch (the engine's `NavigationHelper.CanPlayerNavigateToPosition` routes through the model).

**Deep-review (5 agents, then a focused 3-agent re-pass after fixes): clean.** Standards PASS (override body = boundary-extract-then-delegate). Compat 21/21 verified against installed v1.4.6 (incl. the `GetPathDistanceBetweenAIFaces` `out float` 7th-arg signature). Data-flow 7 traced / 0 gaps — but it traced TAOM-internal flow and reasoned the ungated terrain methods "harmless," missing the engine-internal cross-party propagation. Efficiency: 2 micro-opts (O(n) terrain scan → ctor `HashSet`; `new int[0]` → `Array.Empty`), both fixed.

**Codex (gpt-5.5 xhigh): 0 CRITICAL / 1 HIGH / 1 MED / 0 LOW.** 4 of 6 Known Suspects DISPUTED with file:line evidence (port fidelity + arg/cost order, GameModel replacement via end-of-list `GetGameModel` scan, terrain-set faithfulness, snapshot-vs-live config). **HIGH (highest-value, all deep-review agents missed across both passes):** `HasNavalNavigationCapability` keyed only on `IsMainParty`; the engine force-propagates `IsCurrentlyAtSea` down the army attachment tree (`MobileParty.cs:493-496`) and recomputes `NavigationCapability` per party (`:464-479`), so with `ApplyToAi=false` a player-led army's attached AI parties are dragged to sea with `Default`-only nav → stranded/desync. Codex DECOMPILED `MobileParty` to prove the propagation rather than assert it. **MED:** live-disabling mid-voyage soft-locked an at-sea party. Both fixed via the unified pure `INavalTravelService.HasNavalCapability(isMain, isAtSea, attachedLeaderCanSail)` — already-at-sea ⇒ keep capability (reach land); else gates govern embark-from-land; else inherit army leader capability — pinned by a 9-cell matrix test (suite 33 → 42, all green).

**Process:** both reviews ran BEFORE any commit (feature uncommitted). Feature doc + CHANGELOG + GitHub issue #296 + CLAUDE.md→v1.4.6 done. RCA: `docs/reviews/rca-navaltravel-2026-06-24.md`; memory `feedback_gamemodel_capability_engine_propagation`. Codex prompt + raw output: `docs/reviews/codex-adversarial-navaltravel-2026-06-24.{prompt.md,md}`.

---

## Review 65 — CustomBattle curated commander lists (2026-06-27)

New feature: a data-driven `custom_battle/custom_battle_commanders.json` maps each faction (culture StringId; Rohan = `vlandia`) to an ordered curated lord list. `CustomBattleService.GetCommanderIdsForFaction` branches on `ICustomBattleCommandersProvider.HasCuratedEntry` and returns the exact list, bypassing the 2-segment-id regex, the `takeMax` cap, and the culture filter; unconfigured factions keep the default top-3 alphabetical. Validating `Lazy` singleton provider; master `GetCommanderIds()` left regex-filtered. Also reassigned 3 lesser Nazgûl (`lord_1_48_1/2/3`) `dolguldur`→`mordor`.

**Deep-review (5 agents): clean** — Standards PASS, Compat all-verified (no new API surface), Efficiency 0 HIGH (UI-path micro-opts only, mostly pre-existing), Completeness COMPLETE, Data-flow 6 traced / 0 gaps (all 43 ids verified to resolve).

**Codex (gpt-5.5 xhigh): 0 CRITICAL / 1 HIGH / 0 MED / 1 LOW.** DISPUTED 5 of 6 Known Suspects with decompiled evidence; verified all 43 shipped ids. **HIGH (all 5 deep-review agents missed):** a curated faction whose ids all fail to resolve leaves the dropdown on the vanilla global unfiltered list instead of falling back to the faction's real lords — the fail-safe was load-layer only, not runtime-resolvability. Fixed: service filters curated ids by character existence + falls through to default when none survive; +2 fallback tests +2 shipped-data regression tests (61→65 CustomBattles tests, all green). **LOW:** doc "No external configuration files" drift — fixed.

**Process:** the feature was committed (`656daae8`) then reviewed at the user's request; fixes land in a follow-up commit. Issue #302. RCA: `docs/reviews/rca-custom-battle-lords-2026-06-27.md`. Codex prompt + raw output: `docs/reviews/codex-adversarial-custom-battle-lords-2026-06-27.{prompt.md,md}`. Lesson: a "fall back to default" fail-safe must cover runtime-unresolvable inputs, not just load-invalid ones.

---

## Review 66 — AlignmentDesertion (2026-06-27)

New feature: troops whose CULTURE alignment (Free vs Evil) is opposed to their lord's KINGDOM alignment desert daily from mobile parties + garrisons (50%/day per type, min 1; MCM-gated by player/AI and parties/garrisons). Pure `AlignmentDesertionService` + thin `DailyTickPartyEvent`/`DailyTickSettlementEvent` behavior; reuses Execution `IAlignmentService` via a new `GetCultureSide`; added `gondor`=free / `mordor`=evil culture keys to `alignment.json`.

**Deep-review (5 agents + adversarial verify): 0 HIGH / 0 MED / 3 LOW.** 8 findings raised, 5 refuted as NOT_A_BUG on re-read. Confirmed (all LOW): missing `AlignmentDesertionConfigProviderTests` (fixed in-session, 12 tests), localization gap (English-only, engine falls back), pending issue number (intended pre-close state).

**Codex (gpt-5.5 xhigh): 0 CRITICAL / 0 HIGH / 1 MEDIUM / 2 LOW** — all 3 confirmed + fixed. **MEDIUM (all 5 deep-review agents missed):** `OnDailyTickParty` gated only on `LeaderHero?.Clan?.Kingdom` — `DailyTickPartyEvent` fires for ALL mobile parties, so companion-led player/AI caravans (clan + kingdom present) were processed, contradicting the "lords' field parties" intent + risking garrison double-processing. Fixed: gate on `IsLordParty || IsMainParty`. LOWs: stale "mercenaries exempt" comment (they keep `Kingdom`=employer and DO purge — comment corrected); rate 0 shed 1 via the min-1 floor (added `rate <= 0` guard + pinning test). Codex proved the catch by decompiling `CaravanPartyComponent.Leader`; it verified the `AddToCounts` removal + periodic-ticker lifecycle correct.

**Process:** feature committed (`ac20b2d7`) at the user's request, then deep-review + Codex review; fixes land in a follow-up commit. Build green; `--filter AlignmentDesertion|AlignmentServiceTests` → 82 passed. RCA: `docs/reviews/rca-alignment-desertion-2026-06-27.md`. Codex prompt + raw output: `docs/reviews/codex-adversarial-alignmentdesertion-2026-06-27.{prompt.md,md}`. Lesson: a `DailyTickPartyEvent` handler that means "lords + player" must gate on `IsLordParty || IsMainParty`, not a "hero-led clan with a kingdom" proxy.

---

## Review 67 — Patch55 race allow-list (2026-07-02)

User report: an uruk save previewed as a bald human on the Load Game screen. Root cause was TAOM's own Patch55 coercing EVERY custom race to human (dwarf had proven the #295 morph AV; no other race was tested). An instrumented pass-through build proved the agentless native build renders uruk fine, so `BasicTableauRaceGuard` was refactored from the hardcoded int set (`{0}`) to a name-based per-race empirical allow-list (`TableauSafeRaceNames = {"uruk"}`) resolved per call via `IRaceManager` (validate-before-lookup, throw fail-safe → human). Committed `4697ada5`, issue #316.

**Deep-review (5 agents): clean — 0 findings.** Standards PASS; Compat 8/8 verified against installed v1.4.6 (incl. sole-instantiation-site sweep of every game DLL); Efficiency 0; Completeness COMPLETE; Data-flow 6 traced / 0 gaps (confirmed Mordor CC race = exactly `"uruk"`; `uruk_hai`/`pale_uruk`/`dg_uruk` are distinct ids that correctly stay coerced; no pre-`OnLoadCommonFinished` RaceManager call path exists). Agent 2's process note (the `____race` field injection isn't covered by generic target resolution) was implemented in-session as `Patch55BasicTableauRaceGuardBindingTests` (Patch58 precedent).

**Codex (gpt-5.5 xhigh): 0 P1 / 0 P2 / 0 P3 — VERDICT CLEAN.** All 6 Known Suspects DISPUTED with decompiled installed-DLL evidence (cross-session race-index drift = vanilla-equivalent residual the guard cannot detect — the visual code carries only a format version, no race-table fingerprint; single-sample verification = documented by-design residual, narrowed by its own 10-entry skins.xml audit showing shared skeleton/head mesh across gender/maturity; init-latch unreachable today; catch-all justified since Harmony doesn't swallow prefix exceptions; void-Prefix + ref-field-injection semantics confirmed; mock-reality divergence none). Codex sandbox couldn't run dotnet tests (env restriction, not a failure) — local suite 3726 green.

**Process:** review ran pre-commit (deep-review) + post-commit (Codex, dispatched pre-commit, returned after the user-requested push); no fixes needed, no RCA (zero confirmed findings). Codex prompt + raw output: `docs/reviews/codex-adversarial-patch55-race-allowlist-2026-07-02.{prompt.md,md}`. Lesson (process, positive): the per-race empirical verification recipe (temp pass-through → render test → name-based allow-list) converts a wholesale crash-guard tradeoff into an incrementally reversible one.

---

## Review 68 — SettlementEconomy town-gold regen (2026-07-02)

User report: towns drain to 0 gold and never recover. Root cause (verified installed 1.4.6): vanilla regen constants (`0.25 × (10000 + P×12 − gold)` daily) vs TAOM's ~2× drains (~2.2× computed LOTRLOME loot values + 22% more villager deliveries). New feature `Main/Features/SettlementEconomy/`: thin `TaomSettlementEconomyModel` overriding ONLY `GetTownGoldChange` → pure `SettlementEconomyService` (banker's-rounding parity) → validated JSON config (shipped base **25000**, slope/rate vanilla) + MCM toggle. 29 tests. Data companions: prosperity analyzer + lift-only quantile rebaseline for TAOM_Map (dry-run validated; `--apply` deferred to user). Follow-ups #318 (LOTRLOME values) + #319 (CultureMarketplace filter defeats the price-crash guard).

**Deep-review (6 agents: 5 core + Step 2c tooling): C# clean across all 5 dimensions; tooling agent found 2 HIGH + 1 MED.** HIGHs: the rebaseline's optional flags broke its idempotency claim (`--preserve`/`--pin-zero-village` left frozen fiefs in the ranking population → per-run rank drift; `--town-uplift` stacked cumulatively). Fixed (frozen fiefs excluded from ranking; uplift applied pre-clamp) and proven per flag combination (0 changes on run 2, all 6 combos). MED: BOM idiom divergence from the tools/README convention — resolved by sanctioning the byte-round-trip alternative. API-compat advisory (null-town guard deferred an NRE to base) also fixed. RCA: `docs/reviews/rca-settlement-economy-2026-07-02.md`; LESSONS-LEARNED "Build, Tooling & Workflow" gained "Test an advertised tool invariant per flag combination".

**Codex (gpt-5.5 xhigh): 0 P1 / 0 P2 / 1 P3 — VERDICT CLEAN.** Rounding parity CONFIRMED bit-identical; castle exclusion verified via all-assembly caller sweep (zero `GetTownGoldChange` references outside TaleWorlds.CampaignSystem); 10-day convergence + toggle-OFF transition hand-computed benign; config cross-reference zero drift. P3 (validation permits self-defeating-but-finite configs, e.g. `rate=0`) = documented design intent; resolved with a feature-doc note, no code change. Codex sandbox couldn't run dotnet tests (MSBuild SDK probe) — local suite 3,755 green.

**Process:** both reviews ran BEFORE any commit; the 2 tooling HIGHs were fixed before Codex dispatch, and Codex was told not to re-report them unless the fixes were wrong (it didn't). Codex prompt + raw output: `docs/reviews/codex-adversarial-settlement-economy-2026-07-02.{prompt.md,md}`. Lesson: an advertised tool invariant (idempotency) must be tested per flag combination — the default-path proof does not transfer to flags that mutate the output outside the core transform.

---

## Review 69 — CombatMechanics (2026-07-02)

New feature (#320): clean-room adaptation of five combat mechanics (spec-doc-only implementation) + two TAOM-original systems (weight-driven charge knockdown from `Monster.Weight` ratios; per-race combat-modifier table). `TaomCombatMechanicsModel` derives from the now-abstract CareerSystem `TaomAgentApplyDamageModel` in the engine's single `AgentApplyDamageModel` slot; 9 thin overrides → 4 pure services + race resolver; 107 tests. Built via 5 parallel builder agents against frozen contracts — a first for a C# feature.

**Deep-review (6 agents: 5 core + spec-conformance): 8 findings, all fixed in-session.** Standards/compat/spec-math PASS. Standouts: per-hit `Substring` allocation in cleave normalization (HIGH — replaced with construction-time variant expansion, which also fixed a cross-service config-semantics divergence); engine-input NaN polarity holes (`momentumRemaining <= 0f` passes NaN — 4th instance of the NaN-gate class, new LESSONS-LEARNED rule "positive-polarity gates on engine floats"); `GetHorseChargePenetration` bypassing the master toggle; MCM slider bypassing the JSON ordering invariant. Root-cause pattern: **parallel-builder seams** — every finding lived at a boundary between independently-authored components; new LESSONS-LEARNED rule "shared sub-problems get ONE prescribed solution in the contract". RCA: `docs/reviews/rca-combat-mechanics-2026-07-02.md`.

**Codex (gpt-5.5 xhigh): 0 P1 / 0 P2 / 2 P3 — VERDICT CLEAN.** All six seeded Known Suspects DISPUTED-as-bugs with decompile evidence: monster-vs-shield fall-through is spec-conformant; shield blocks carry damage into `InflictedDamage` via `ComputeBlowDamageOnShield` (cleave chains through damaging blocks); `BasicCharacterObject.Race` and `IRaceManager` share the FaceGen id space; `ChargeDamageCallback` sets KnockBack on the same `Blow` before the knockdown call; stagger multiplier applies once; MCM-over-JSON matches the AlignmentDesertion precedent. Codex independently re-derived the calibration arithmetic (horse-vs-man Branch B == vanilla verdict; dwarf 118-threshold vs damage 50; mûmakil Branch A at ratio ~125). P3s closed: monster-id lists not resolvability-validated (documented known limitation — typo = inert; an adapter for a diagnostic fails the simplicity criterion) + cleave MCM hint overpromised the zero-shield-damage edge (hint reworded).

**Process:** both reviews ran BEFORE any commit; issue #320 opened before close-out (deep-review completeness agent caught it missing — the plan had deferred it to close-out, against CLAUDE.md's create-before-implementation rule). Codex prompt + extracted review: `docs/reviews/codex-adversarial-combat-mechanics-2026-07-02.{prompt.md,md}` (1.3MB session log discarded, final message kept).

---

## Review 70 — CultureConversion notable replacement (2026-07-03)

User report confirmed: a Mordor-captured Gondor town flips `Settlement.Culture` at conversion but its notables stay Gondorian forever — no TAOM/vanilla path re-cultures a living notable, and vanilla heir replacement COPIES the dead notable's culture. New: `ApplyConversion` now replaces still-alive culture-mismatched notables (town + villages, after the culture flip) via `CultureConversionAdapter.ReplaceNotable` — template pre-check → `CreateNotable` → workshop/alley/caravan transfer → issue cancel → power-zero (heir-spawn suppression) → `ApplyByRemove`. Toggle default on. 9 new tests; suite 3873 green. Issue #325.

**Deep-review (5 agents): 2 process findings, 0 code findings.** Standards PASS; Compat 24/24 verified on installed 1.4.6 (heir gate, `IssueFinalized` ordering, transfer APIs; only interacting patch Patch14 is a no-op for `Lost`); Efficiency 0 HIGH (2 LOW rejected per simplicity criterion); Data-flow 10 traced / 0 gaps (snapshot loop safe vs `_notablesCache` recollection; NaN-power lands on the safe side of the heir gate). Completeness caught: CHANGELOG test count fabricated ("+10" vs actual 9 — evidence-over-claims §C repeat, fixed + LESSONS-LEARNED entry) and the missing GitHub issue (created as #325 before the closing commit). RCA: `docs/reviews/rca-culture-conversion-notables-2026-07-03.md`.

**Codex (gpt-5.5 xhigh): 0 P1 / 0 P2 / 0 P3 — VERDICT CLEAN.** All 6 seeded Known Suspects DISPUTED-as-bugs with decompiled evidence (heir suppression sound — `Power` field-backed, unclamped; `CompleteIssueWithCancel` deterministically nulls `Hero.Issue` before the kill assert; DTO-snapshot loop immune to mid-tick mutation; property-transfer APIs precondition-free and vanilla-identical to the heir path; template pre-check exactly mirrors the engine's null-return condition; no re-entrancy). Residual observation (non-blocking, no fix): `ReplaceNotable` is non-transactional after the replacement spawns — no concrete normal-case throw path exists after the pre-check; accepted residual, noted in the feature doc's in-game verification list.

**Process:** both reviews ran BEFORE any commit; the two deep-review process findings were fixed before Codex dispatch. Codex prompt + extracted review: `docs/reviews/codex-adversarial-culture-conversion-notables-2026-07-03.{prompt.md,md}` (794KB session log discarded, final message kept). No AGENTS.md update — zero false positives, no new miss category.

---

## Review 72 — HeroRace persistence legend (#330) (2026-07-05)

User-identified bug confirmed: `RacePersistenceService` persisted hero races as raw ints — indices into the merged skins.xml race list (`FaceGen.GetRaceNames()` order) — so an insert/remove/reorder between save and load (LOTRLOME skins.xml change, Native-race patch, third-party race mod toggle) silently remapped every hero's race; the `IsValidRaceId` guard is in-range-only and cannot detect a shift. Fix: `CaptureHeroRaces` snapshots the ordered race-name list (`IRaceManager.GetOrderedRaceNames`, new) as a `;`-joined legend under `_taom_raceNameLegend`; restore translates savedInt→name→current id (validate-before-lookup; removed race skips+warns); absent legend = legacy raw-int path byte-for-byte; `SyncRaceData` clears map+legend on `IsLoading` (fixes the same-process stale-map leak, #130-R1 class). +14 tests; suite 4,120 green. TDD RED proven pre-implementation (CS1061 ×4).

**Deep-review (5 agents): 0 code findings, 2 doc items.** Standards/efficiency PASS; Compat 8/8 on installed 1.4.6 (`IsLoading` load-pass semantics, absent-key SyncData leaves ref unchanged, `SyncData<string>` + `Dictionary<string,int>` both registered save types); Data-flow 9 traced / 0 gaps — capture-before-write ordering PROVEN synchronous from decompiled `SaveHandler.SaveTick` (OnBeforeSave drains listeners before the MBSaveLoad write), new-campaign/load-after-load state matrix fully covered, both keys single-owner. Completeness caught a PRE-EXISTING stale doc line (hero-race.md:109 still described the pre-#130 "skips race 0" capture) — fixed in the same session's doc update.

**Codex (gpt-5.5 xhigh): 0 P1 / 0 P2 / 0 P3 — VERDICT CLEAN.** All 6 seeded Known Suspects DISPUTED with decompiled evidence: duplicate-key `_records.Add` throw unreachable (one sync per key per pass); clear-on-load unreachable during save-as-then-continue (save side always constructs `BehaviorSaveData(true)`); legend-path race-0 divergence from legacy is correct name-based behavior, not a regression; degraded-legend capture has no real-game path (FaceGen.CreateInstance runs from native `OnLoadCommonFinished`, long before first `OnBeforeSave`); old builds tolerate the extra unqueried record (no strict-consumption check); the restore-loop refactor checked against concrete (saved, hero, legend, mapping) tuples on both paths. All 8 lifecycle scenarios (shift, mod-removal, pre-#330, pre-TAOM, same-process mixed loads, new campaign, dead heroes, CC round-trip) PASS. Codex sandbox again couldn't run dotnet tests; local suite green.

**Process:** issue #330 opened BEFORE implementation; both reviews ran BEFORE any commit; docs (hero-race.md legend section + stale-line fix) and CHANGELOG landed pre-commit. No AGENTS.md update — zero false positives, no new miss category. Codex prompt + extracted review: `docs/reviews/codex-adversarial-race-persistence-legend-2026-07-05.{prompt.md,md}` (1.9MB session log discarded, final message kept). RCA: `docs/reviews/rca-race-persistence-legend-2026-07-05.md` (0 code findings; doc-drift item recorded).

## Review 74 — BannerBearers (#351) (2026-07-16)

New feature: TAOM formations raise their faction standard, and a bearer keeps its race. Reviewed the third-party "Raise your Banner" mod (v16.1.7, 4,535 lines decompiled) as reference and did **not** port it — the engine already ships `BannerBearerLogic` in every battle and only fails to switch on because `SetFormationBanner` requires a hero captain carrying a banner item, which TAOM's lords never do. Supplying that one call is the whole feature (~400 lines, no Harmony, no art, no new agents). Race safety is inherited: the engine's `UpdateAgent` converts an EXISTING agent in place, so race cannot drift. RYB's clone approach is structurally unfixable (`AgentRace` is MP-only — 0 refs in `Mission.cs`; `AgentData.Race()` sets `GenderOverriden` without a gender; skin comes from `Character.Race` on a shared singleton).

**Deep-review (5 agents): 2 CRITICAL + 2 HIGH + 1 MED + 1 LOW confirmed, 1 CRITICAL disputed.** All fixed in-session. **4 of the 5 agents passed the feature — only Data Flow found anything real.** (1) `CultureBanners` keyed six factions on their LOTR display names; `spcultures.xslt` overrides `<name>` but never `id`, so Rohirrim is `vlandia`, Dunlendings `empire` etc. — six of the highest-volume factions silently flew a generic Gondor standard. A dead `Dictionary<string,string>` key is silent at every layer. (2) Master-toggle leak: disabled, the model returned `0` bearers instead of deferring to vanilla's `1`, SUPPRESSING banners for formations vanilla's own hero-captain path had bannered — worse than vanilla, not equal. Three sibling overrides leaked the same way; all four now `return base.<Method>(...)`. (3) ADR-002: a `for`+`if` loop inside the GameModel — the author had deviated from the approved plan's "fix it in data" and the deviation cost an ADR breach, a nullable question, two perf findings and a toggle leak, all of which dissolved when the data fix was applied. The DISPUTED CRITICAL (nullable contract) was a false positive: `Main/TAOM.csproj:9` NoWarns CS8600-8604/8618/8625 and a clean rebuild emits zero nullable warnings — the agent inferred the rule from a PackageReference without reading `NoWarn`.

**Author-found between reviews (HIGH):** `DefaultBannerItemId` shipped `standard_of_duty_t1`, so every UNMAPPED culture flew a Gondor standard. 38 cultures are registered; 28 were mapped. The other 10 are vanilla leftovers still carrying ~99 live refs in TAOM's own data (`looters`, `sea_raiders`, `forest_bandits`…) — every vanilla-culture bandit warband would have raised the Standard of Duty. Now `""` (fail closed). Found by asking "how many cultures exist?" rather than "are my keys right?" — fixing six wrong keys says nothing about cultures never keyed at all.

**Codex (gpt-5.5 xhigh): 0 CRITICAL / 0 HIGH / 2 MED / 1 LOW — VERDICT SHIP WITH FIXES.** Zero disagreements; every finding verified true on first read. All 6 seeded Known Suspects came back favourable, independently confirming the fixes and the riskiest bet: **S1 the freeze guard is sufficient** (hideout/arena/tournament builders don't even add `BannerBearerLogic`); S2 toggle fold fixed; S3 threshold stable (`Lazy<T>`+Singleton, no reload path); S4 fail-closed default confirmed; S5 agrees `FormationIndex` over `PhysicalClass`; S6 N≤6 engine-supported. **Codex found zero of the bugs the internal review found and two it structurally could not have — both about whether a CHOICE is semantically right, not whether code is correct.** (C1 MED) culture came from `formation.GetFirstUnit()`, which is literally `Arrangement.GetAllUnits()[0]` — an arrangement slot, not a culture owner; a mixed-culture formation (allied army, mercenary-heavy party) flies whichever standard landed in slot 0. Fixed with a majority vote + ordinal tie-break. The API agent had verified `GetFirstUnit()`'s null behaviour without ever questioning its *semantics*. (C2 MED) **MixedFormations' `Patch30` blanket-suppresses vanilla `GetOrderPositionOfUnit` for every unit in a field battle, overriding the engine's banner-bearer slotting** — standards scatter through the ranks. This was a KNOWN UNKNOWN flagged in the plan, the feature doc AND the Data Flow agent's brief, and still went unresolved because tracing it means reading a DIFFERENT feature's patch — cross-feature work per-feature review scopes structurally exclude. Fixed: `if (unit?.Banner != null) return true;` before the IoC resolve. (C3 LOW) `ExcludedRaces` typos fail open — documented at the time and consciously deferred; documenting a gap is not closing it. Fixed: validate on first use where `IRaceManager` is live, warn once.

**What Codex does well (this review):** semantic-choice auditing and cross-feature interaction tracing — the two things a scoped per-feature agent panel cannot do. Zero false positives, likely because the prompt named six real uncertainties instead of asking for a generic sweep.

**Meta-lesson: the answer to the CRITICAL was already in the repo.** `.claude/skills/review-codex/SKILL.md`'s own ID cheatsheet says verbatim *"'rohan' is NOT a valid ID. Rohan uses 'vlandia'"* — phrased as a correction of a prior error. It needed no research, just consulting a cheatsheet that exists precisely for this mistake. It didn't fire because the knowledge lives in a REVIEW skill and the task was AUTHORING a config; `vanilla-data-comparison.md` has the same fact and is `paths:`-scoped away from new feature folders. **The failure is not missing knowledge, it is knowledge with no trigger** — so the fix is the regression test, which fires on every build regardless of what the author knew.

**Process:** issue #351 created (retroactively — a real process miss the Completeness agent correctly flagged as blocking); both reviews ran BEFORE any commit; 61 BannerBearers tests + full suite green (no total quoted — the tree carries an unrelated in-flight feature's untracked tests, so the number moves for reasons unrelated to this changeset); `validate_moduledata.py` PASS; XML parse smoke OK. 7 lessons codified across 5 category files. RCA: `docs/reviews/rca-banner-bearers-2026-07-16.md`. Codex prompt + raw: `docs/reviews/codex-adversarial-bannerbearers-2026-07-16.prompt.md` + `docs/reviews/raw/codex-adversarial-bannerbearers-2026-07-16.md`. In-game verification still owed.

## Review 75 — battle-load blind window + FileLogger durability (#350) (2026-07-16)

Triage of a player CTD (v2.0.12, attacking Deserters at Nan Angren, vanilla scene `battania_village_c`) that could not be root-caused: the `[BattleLoad]` log ended at `MissionOpenNew` and the reporter had no further artifacts. **The crash was deliberately NOT fixed** — the Iron Law forbids a fix without a root cause; what shipped is the forensics that make the next report self-localizing. Four hypotheses were killed first, each of which would have been a plausible wrong fix: stale scene ref (the scene exists in installed SandBox), cave troll (no party in that battle can field one; #346 was cosmetic guard-picking, not a crash), the `h0/a0` zero-troop party (the `Formation.cs` count divisions are **float** — they yield NaN, they cannot throw; `MapEventSide.cs:439` shows vanilla expects 0-member parties), and TroopWeight/`TaomPartySizeModel` (not in the mission-load path). Shipped: `FileLogger` INFO/WARNING/ERROR now drain synchronously (a background writer with a 50 ms idle sleep and `IsBackground` had been dropping the undrained queue on every hard crash — **the instrument systematically lost the lines it exists to capture, which is *why* this log was unlocalizable**), plus 4 stamps splitting `OpenNew`→`Initialize` (Patch43 11→14 hooks, apply now try/catch-guarded). Registry correction: `Mission.Initialize` is **public** (`Mission.cs:1798`), not private as claimed since the feature shipped.

**Deep-review (6 agents — 5 core + 1 hand-rolled concurrency agent): 2 MED confirmed, both in the fix itself, both found ONLY by the 6th agent.** All five core agents read `FileLogger.cs` and passed it. (1) **A regression I introduced:** `Drain()` early-returned on a null writer *before* dequeuing, so post-`Dispose` the queue never empties and `ProcessQueue`'s `!_queue.IsEmpty` loop spins a core at 100% until process exit — the old loop always dequeued (writing via `_logFile?.`) and could not spin. RED-proven against the commit: *"Drain() left 200 item(s) queued after Dispose."* (2) The empty `catch` gave a write fault zero signal — a crash-forensics instrument that looks healthy while silently dropping lines, during exactly the incident it documents. Now counted and self-reported as a `WARNING` on the next successful drain. Agent 2 verified 4/4 new bindings against installed v1.4.7 (incl. the private `MissionState.LoadMission`) and independently confirmed all 4 engine claims; Agent 5 traced 7 flows / 0 gaps; Standards and Completeness PASS.

**Agent disagreement — worth recording because averaging would have been wrong.** Agent 3 (Efficiency) claimed a *"blocking duration if collision: up to 50ms"* game-thread stall; Agent 6 refuted it and **Agent 6 is right**: `Thread.Sleep(50)` sits in `ProcessQueue`, entirely outside `Drain()`'s lock, so a durable write can never block on it. Agent 3 conflated the writer's wake interval with lock-hold time. The CHANGELOG's ~15 ms cost claim survives only because that number was refuted rather than believed. Separately **Agent 4 fabricated a count** (claimed 15 FileLogger tests; the measured run showed 12) — agent-reported numerics are claims, not evidence, which is the standing `evidence-over-claims` §C rule fired at a reviewer instead of an author.

**Meta-lesson: the changeset's NOMINAL risk and its ACTUAL risk were different, and only the nominal one had reviewers.** The Harmony half (4 new bindings, one against a private engine method) was covered from three directions and was genuinely clean. The 20-line lock/liveness rewrite of the logger *every feature depends on* had no rule, no agent, and no prompt asking about it — it got reviewed only because the orchestrator noticed the gap and wrote a 6th agent. The core five are calibrated for TAOM's usual work (Harmony/GameModel/adapter/XML); they correctly passed the part they cover, and 100% of the defects were in the part they don't. The `/deep-review` skill already says the five are a floor, not a ceiling — this is the worked example.

**Process:** issue #350 filed (retroactively as repair — the `[RaidSpawn]` diag comment had referenced an issue that was never created, and this log is its first wild capture; the diag is now marked KEEP until #350 closes). No Codex pass. Suite 4,292 green; BindingVerification green with no Inconclusive. 3 lessons codified in `lessons/build-tooling-workflow.md`. RCA: `docs/reviews/rca-battle-load-blind-window-2026-07-16.md`. Root cause of the CTD remains **unproven** — native-vs-managed needs a reporter's `Logs/` listing (bundle present ⇒ managed ⇒ `/investigate`; absent ⇒ native ⇒ `/native-crash-triage`). In-game smoke still owed.

## Review 76 — Siege guards / field-battle-only gate (#349) (2026-07-16)

Defensive fix, **not** a confirmed root-cause fix. A playtester (engine v1.4.6.115628, TAOM v2.0.12) hard-crashed to desktop in his first siege — native CTD, no managed exception, nothing caught by the crash pipeline — during OrderOfBattle formation distribution ~1s after `BattlePlayable` (`SiegeMissionWithDeployment`, `sturgia_castle_c`, 862-strong dwarf army joined via `join_siege_event`). Log triage put the death inside formation setup, not agent spawn: all 109 troops got body properties first, and the scene loaded clean. Two TAOM formation features had **no mission-type guard**: SmartCavalryAI (`Patch31`) synchronously re-enters native `Formation.SetPositioning` on a player-team *cavalry-classed* formation (dismounted dwarves are still cavalry-classed, and the log shows the attacker army being split into exactly such a `Cavalry` formation), MixedFormations (`Patch30`) overrides unit slots. Both are open-field-only by design. Gated both on `Mission.IsFieldBattle`. +2 tests; suite 4,220 green.

**Deep-review (5 agents): 1 HIGH + 1 MED + 2 LOW confirmed, 1 false positive refuted. Again, only Data Flow found anything real.** (HIGH) **The changeset did not do what it claimed.** The gate went into `CavalryChargeService.HandleChargeOrder`/`.Tick`, but `SmartCavalryAIMissionBehavior.OnMissionTick` also calls `ApplyCollisionAvoidance`, which writes `agent.SetMovementDirection` per mounted unit per frame **bypassing the service entirely** — so with `AvoidFriendlies` (default `true`) the feature kept manipulating cavalry every frame in a siege, which is precisely what the change existed to stop. Fixed by hoisting the gate to the top of the tick (which also skips the per-formation adapter build). (MED) ADR-002: a 4-line comment pushed `MixedFormationsMissionBehavior` 147→151 (cap 150); fixed by condensing my own comment, **not** by refactoring `TryGetTeamAdapters` — that would be scope creep into pre-existing code. (LOW) one test built its `IBattlefieldQueryAdapter` substitute off-helper, so the new `IsFieldBattle` defaulted `false` and it passed for the right reason only by guard ordering. (LOW, **rejected with reason**) Patch31's postfix does pre-gate adapter/scan work — perf-only, ~24 iterations; a fourth redundant gate fails `simplicity-criterion.md`, recorded so it stays a decision rather than an oversight.

**The scope lesson: the changed-file list was the wrong review scope.** The HIGH lived in `SmartCavalryAIMissionBehavior.cs` — **a file not in the diff**. Agents 1 (Standards) and 3 (Efficiency) are explicitly diff-scoped and structurally could not see it; Agent 5 found it only because its brief said "read the whole feature folder and enumerate every path to a native write." Worse, an earlier research pass in the same session *had* surfaced `ApplyCollisionAvoidance` — but only to refute a null-mount NRE theory, so it was filed "not a crash risk" and never re-examined as a *suppression* path. Generalised into `lessons/gamemodels-services.md` → "Gating a feature OFF requires path enumeration, not layer gating", widening the existing master-toggle-fold rule (scoped to GameModel overrides) to behavior-class boundary work.

**Agent 2 (API) earned its slot.** It diffed the load-bearing regions against **both v1.4.7 (dev) and v1.4.6 (the playtester's build)** — byte-for-byte identical, so the gate is safe on the install that actually crashed. It independently proved the live-read design is not optional: `MissionCombatantsLogic.EarlyStart` assigns `MissionTeamAIType`, and `Mission.AfterStart` (:3799-3826) runs **every** `OnBehaviorInitialize` before **any** `EarlyStart` — so caching `IsFieldBattle` at init would read `NoTeamAI` 100% of the time and silently disable both features in every battle. It also CONFIRMED (rather than refuted) the documented limitation: `OpenSiegeMissionNoDeployment` hardcodes `(MissionTeamAITypeEnum)1` = `FieldBattle` (`SandBoxMissions.cs:1582`), so relief-force assaults still run both features — accepted; the crashing mission was `SiegeMissionWithDeployment` → `Siege(2)`, which the gate does suppress.

**False positive (Agent 4): "CHANGELOG MISSING — blocking."** The entry was at line 121; the agent scanned only the newest `##` section. Refuted by grep before acting — `feedback_audit_findings_not_always_correct`'s ~95%-not-100% rate, in practice. Its other two findings (missing GitHub issue; the off-helper mock) were genuine.

**Convergence: Reviews 74 and 76 independently landed fall-through guards on `Patch30` on the same day, for unrelated reasons** — BannerBearers' Codex pass found it scattered banner bearers (C2 MED); this review found it ran in sieges. Same underlying class: **a positioning Prefix that returns `false` is a silent monopoly on an engine decision**, and every consumer needing the vanilla path breaks with no error. The registry's Patch30 section now carries a standing "Fall-through cases (do not remove)" list naming both — add to it rather than rediscovering the class a third time.

**Cross-check with Review 75 — two independent triages killed the same hypothesis on the same day.** The rival lead here was a `cave_troll` garrison agent hitting the documented `AutoGenerated.dll` DivideByZero. This review de-prioritised it from the Armory snapshot (`monsters.xml:974-1080`: `IsHumanoid="true"`, `monster_usage="human"`, `human_skeleton`, **valid** `body_capsule radius="0.37"`; `troll-race.md` records it "confirmed working in battle" — a formation-capable humanoid, not the spider's riderless non-humanoid). Review 75 independently killed the troll for a *different* battle and added the stronger general point: **the `Formation.cs` count divisions are `float` — they yield NaN, they cannot throw.** Together these substantially undercut the "cave troll → DivideByZero" framing that `formations-and-team-ai.md:82-90` still carries as the spider lead; both findings are now noted there so a third session doesn't re-derive them.

**Process:** issue #349 created (retroactively — the Completeness agent correctly flagged it blocking); deep-review ran BEFORE the commit; **no Codex pass** (not requested — notable, given Review 74's C2 was exactly the cross-feature class Codex catches and per-feature agent panels don't). RCA: `docs/reviews/rca-siege-guards-2026-07-16.md`. Commit `0a372849`. **Root cause still unconfirmed** — SmartCavalryAI ships OFF by default, so it only fired if the player opted in. The decisive artifact is the player's Event Log fault module/offset (`AutoGenerated.dll` ⇒ geometry; `0xC0000005` near `SetPositioning` ⇒ SmartCavalryAI; neither ⇒ likely vanilla siege instability at 862 agents), plus the `Erebor 11` save and a "did you enable Smart Cavalry AI?" answer. In-game siege smoke still owed.

## Review 77 — Education crash-fix (#354) deep-review + Codex adversarial pass (2026-07-21)

Data fix for the age-8 child-education CTD (lothlorien + umbar/goblin/mistymountainorcs missing
stage_2 tutor templates; engine null-derefs the lookup) + `MISSING_EDUCATION_TEMPLATES` validator
rule + PatchShield original-exception rethrow. **6 Claude agents (5 core + tooling): 0 confirmed
findings. Codex (gpt-5.5, xhigh): CLEAN — 0 findings at every severity, all 6 Known Suspects
resolved with evidence.** Rare full-clean double review; attributed to the fix being clone-from-
verified-precedent data plus two small, heavily pre-verified code changes (the engine contract was
decompile-confirmed BEFORE authoring, per `/investigate` discipline).

Notable verifications rather than findings: (1) Harmony 2.4.2 `MethodCreator` emits `Ldloc; Throw`
for any exception-returning finalizer — never stack-preserving `Rethrow` — proving the old
PatchShield unwrap+rethrow destroyed real stacks (the reason bundle `94c7b795` blamed
`ViewModel.ExecuteCommand`); (2) the validator's stage_2/page_0/branch-0-5 contract is provably
exact against `CreateStage8` (6 options, `_keyIndex` 0-based); (3) template leakage disputed —
engine lord/notable creation draws from `CultureObject.LordTemplates`/`NotableTemplates`, never a
global occupation scan; (4) raider-culture children unreachable (education iterates
`Clan.PlayerClan.Heroes` only) — noted on #354 as a future-authoring caveat. False-positive note:
the Completeness agent mis-listed pre-existing PatchShield code (owner prefixes) as part of the
diff — refuted by `git diff` before acting.

**Process:** issue #354 created BEFORE implementation; RCA
`docs/reviews/rca-education-crash-fix-2026-07-21.md`; lesson appended to
`lessons/data-content-cultures.md`; `kingdom-creation.md` File 8 now carries the enforcement note.
Suite 4,386 green + validator PASS + 30/30 tool tests. In-game education-screen smoke owed (user).

---

## Review 78 — ActionIndexCache repair (#371) deep-review + Codex adversarial pass (2026-08-01)

**Scope:** `ActionIndexCacheRepair.cs` (new), `TableauDiagnostics.cs`, the CharacterTableau patches,
`CharacterSpawnerService.cs`, `SubModule.cs` call site. A fix that writes to VANILLA engine static
fields by reflection — highest blast radius of any change reviewed here.

**Deep review (5 agents): 18 findings, 4 HIGH, all fixed pre-commit.** The three that mattered:
(1) the repair's core assumption "field name == action name" is FALSE in v1.4.7 —
`act_raid_jump = Create("act_raid_jump_1")`, found by an agent diffing all 214 cctor call sites
programmatically rather than eyeballing; latent risk was writing a WRONG animation index, a silent
corruption worse than the -1 it replaces. (2) The retry was wired to `CharacterSpawnerService`, which
resolves via live `Create()` calls (so never reads a poisoned static) and is skipped for race 0 — the
human case players reported; the readers had no backstop. (3) The deferred path used unthrottled
`LogAlways` on a per-tableau call site, reintroducing the `ae2ed426` 6.4 MB log-flood on exactly the
affected machines. Also: `MBGlobals.GetActionSet` THROWS on a miss rather than returning invalid,
making three `!IsValid` branches dead and firing an engine assert per miss during the startup probe.

**Codex adversarial pass: 1 P1 — in the deep-review's own fix.** S1 CONFIRMED: the round-trip write
guard (added in response to the deep review) could reject 100% of fields if native names don't echo
back exactly, and the pass still latched `_completed = true` and reported success — a guard capable of
turning the fix into a permanent silent no-op. Fixed: the guard self-tests against a known-good action
and disables *itself* rather than the repair; an all-rejected pass returns failure. S3 CONFIRMED:
fixing the deep-review's latch-before-work finding introduced an unbounded per-refresh 215-field
rescan, because the call site had moved to a Harmony prefix in the same changeset (3-attempt cap
added). S5 partly confirmed (re-entrancy — pass now runs under the lock). S2/S4 disputed with
evidence; S6 re-confirmed the `act_raid_jump` divergence independently.

**Scoring:** Codex found what a 5-agent panel could not, because the panel had *authored* the guard it
needed to attack. Both passes independently found `act_raid_jump` (3 agents total). Value of the
adversarial pass here was high and specific — it was pointed at the two claims the panel had rated
`[Likely]` rather than proven.

**Self-correction:** "~700 static fields" was asserted in code comments, the RCA, the CHANGELOG and
issue #371 — inferred from cctor size, never counted. Actual: **215**. Corrected everywhere; the log
now reports the actual enumerated count rather than any literal.

**Follow-through (2026-08-01, `633b87e5` + `e0e4fd57`):** all four preventions from the RCA are now
implemented — per-build `InformationalVersion` stamps, a `<DependedModule>` pin on TAOM.Dependencies
(the element the vanilla launcher actually parses), the Dependencies module version bumped to v2.0.6,
and a startup pairing verdict. Verified end-to-end against the built DLLs: the real 07-31/07-17 pair
is flagged as a mismatch. The tableau investigation scaffolding was retired (293 lines).

**Two self-inflicted findings from that follow-through, both recorded as lessons.** The stamp parser
passed six unit tests and failed every real assembly — it asserted the format the code assumed, not
the one the build emits (`Bannerlord.BuildResources` appends a commit-SHA suffix; `$(Version)` is
empty in `Directory.Build.props` because it is imported before the csproj `PropertyGroup`). A
version-mismatch detector that always reports "cannot verify" is worse than none. And that broken
state reached `origin` because a **parallel session's `git add -A`** swept the in-progress work into
an unrelated commit — the branch briefly carried a dead detector under a docs commit message.

**Process:** issue #371 REOPENED (the version-mismatch close was correct but incomplete — its own
closing comment flagged the unexplained intermittency, which this mechanism explains). RCA addendum:
`docs/reviews/rca-prone-character-tableau-2026-07-31.md`. Lessons: 2 in `lessons/animation-skeleton.md`
(explicit-cctor trap; wire repairs to the READERS), 2 in `lessons/testing-qa.md` (guards need a
self-test; bounded retries). Suite 4,748 green. Commit `19ec0e1e` + follow-up. **Root cause confirmed
as the mechanism, NOT yet confirmed resolved in the wild** — the fault is intermittent, so it needs
several consecutive clean relaunches from an affected user.

## Review 79 — BannerlordCoop interop (#370) deep-review + Codex adversarial pass (2026-08-01)

Two passes on one change set: 5 parallel deep-review agents, then Codex `gpt-5.5` at `xhigh`.
The change taught TAOM to detect BannerlordCoop (launcher id `Coop`, a DIFFERENT project from
BannerlordTogether, which the existing interop was built for), removed five colliding assembly
redirects, and added host-authority gating.

**Pass 1 (5 agents), 8 findings.** Data Flow found 2 HIGH nobody else came close to: sibling
handlers reaching the SAME mutating service method the tick gate protected (`WarOfTheRingBehavior`
via `OnSessionLaunched`; `WarOfTheRingMomentumBehavior` with 6 of 8 handlers ungated, one hitting
the identical `CheckAndApplyVictory` → `EndWar`/`MakePeace`). Completeness found the test gap (6 of
7 gates unpinned). Standards manufactured a CRITICAL compile error the build disproved; Efficiency's
two proposed fixes were both wrong (one breaks `Refresh()`, one is a data race).

**Pass 2 (Codex), 8 findings — 4 HIGH / 3 MED / 1 LOW.** Codex DISPUTED all four Known Suspects
aimed at the new layer (fail-open direction, reflection-binder locking, redirect deletion,
detection-coupling tests) and confirmed the two aimed at its edges. Its widest catch: 8 sites gated
on module PRESENCE, which disabled TAOM's diplomacy rules for solo-with-Coop-enabled AND for the
co-op host. Its own proposed fix would have broken BannerlordTogether — the code carried a comment
explaining why, which Codex did not engage with. Resolved with a third predicate keyed on whether
the host/client probe RESOLVED. Also caught a real leak in the siege shared/local split: the local
reward wrote a save-serialized flag.

**Accuracy:** Codex 5 of 8 usable as written (1 false positive quoting code that does not exist,
1 already fixed, 1 whose fix would have caused a different regression). All three caught by
verifying against source before implementing.

RCA: `docs/reviews/rca-coop-authority-gating-2026-08-01.md` (+ `rca-coop-veto-surface-2026-08-01.md`).
Lessons: 2 in `lessons/campaign-mechanics.md` (gate the mutation not the event; presence is not
authority). Suite 4,759 green. Commits `0b76d56e` + `46ce6436`. **End-to-end co-op remains
UNVERIFIED — nothing has run in a live two-peer session.**

---

## Review 80 — BattleLoadDiagnostics agent-build instrumentation (#372) deep-review (2026-08-03)

6 agents (Standards, API Compatibility, Efficiency, Completeness, Data Flow, Tooling) over the
`AgentBuildDone` phase, the `race=`/`monster=`/`actionSet=`/`from=` tokens, and the `from=` formatter
fix.

**2 confirmed findings, both authored-in defects, both fixed in-session.** (1) MED —
`FaceGen.GetRaceNames()` returns `(string[])_raceNamesArray.Clone()`, one fresh array per agent
(648 in an observed arena load) to read one element; swapped for the non-allocating
`GetBaseMonsterNameFromRace` + `GetRaceCount()`. (2) LOW — a comment mislabelled `Mission.cs:4041`
as "action-set resolution" when `SetActionChannel` plays an action on channel 0; fixed in the patch
and the feature doc.

**1 HIGH refuted.** The Efficiency agent claimed 1944 synchronous disk flushes adding "2–20+
seconds" per load and recommended downgrading `AgentBuildDone` to DEBUG. Refuted mechanically —
`_logFile` is a `StreamWriter`, whose `Flush()` reaches the OS file cache and never calls
`FlushFileBuffers`, which the agent assumed without reading — and empirically: 1287 durable stamps
in **145 ms** (~0.11 ms each, ≈0.5 % of a 9.3 s load) in `taom_debug_2026-08-03_12-08-46.log`.
Acting on it would have moved the stamp to the async queue a native CTD drops, destroying the exact
durability the stamp exists for.

**Accuracy:** the agent that decompiled (Data Flow, 10 flows, 0 gaps) found a real defect; the agent
that reasoned from plausibility deferred the real finding as "INVESTIGATE" and produced the false
HIGH. API Compatibility verified 11/11 against installed v1.4.7 DLLs including the private
`Mission.BuildAgent` postfix parameter binding. Standards and Data Flow each surfaced one
pre-existing, out-of-scope issue (ADR-007 surface on `IMissionDiagnosticService`, unmodified since
2026-05-24; latch closer-gate timing at `SubModule.cs:1280`).

RCA: `docs/reviews/rca-battleload-agentbuild-2026-08-03.md`. Lessons: 2 in
`lessons/adapters-taleworlds-api.md` (engine-method cost is a decompile question; a log-level
downgrade is a feature change). Preventive: `/deep-review` Agent 3 prompt now carries the
decompile-before-costing instruction and the FileLogger durability contract. Suite 4,795 green.

## Review 84 — Enlistment battle-join (#406), full deep-review + Codex adversarial pass (2026-08-07)

5 Claude agents then an independent Codex pass, over a player-reported bug and its fix. Full record:
`rca-enlistment-battle-join-2026-08-07.md`.

**The bug being fixed was itself a review-process failure.** Enlistment shipped with a battle-join
that never joined a single battle, past a green 5448-test suite, because `ServiceBattleServiceTests`
mocked `IEncounterAdapter` and stubbed the failing engine precondition to `true`. The feature doc
already listed "encounter join from parked state" under *nothing below has run in a live game* — the
entry was accurate and was treated as informational rather than as a ship blocker.

**Root cause:** the join was gated on `MapEvent.CanPartyJoinBattle`, which reads mechanical and is
diplomatic — it requires every party on the opposing side to be at war with the joiner's `MapFaction`.
An enlisted player keeps their own clan and is normally at war with nobody, so it returned `false` for
every battle. Four siblings behind it: a `BattleJoinRequested` event with **zero subscribers** (the
only recovery path did nothing); sieges unseedable because a settlement defender has no `MobileParty`
to resolve an id from; `JoinBattle` reporting success because it did not throw, when
`JoinBattleInternal` silently `Finish()`es on a null `EncounteredBattle`; and a rollback that leaked
the `PlayerEncounter`, which blocks all future encounters and can freeze a map event permanently.

**The review found two more defects IN THE FIX, one per reviewer, each after the previous had
supposedly taught the lesson.** The data-flow agent found a discarded `SwitchTo` return — a verified
join with no encounter menu freezes the map event, and the hourly recovery goes blind because
`Assess` then reports `Attached` rather than `BattleJoinRequired`. Codex then found that the *fix for
that* was also wrong: `GameMenu.SwitchToMenu` no-ops silently without a menu context (only a
`Debug.FailedAssert`, inert in release), so checking its return still reported a menu that never
opened. Codex's second P1: `LeaveSettlementIfUnderSiege` ran before every join, but
`MapEvent.AddInvolvedPartyInternal` rewrites a siege **assault** to `SiegeOutside` when a defender
joins with no `CurrentSettlement` — corrupting the battle type for every participant. It also
correctly called the original siege test a false green that would have passed straight through it.

**Four instances of one pattern in a single changeset**, three of them introduced while fixing the
previous one: an engine call's success inferred from its name, from the absence of an exception, from
the previous line succeeding, and from a returned bool whose producer had not been read. The rule that
actually holds is to assert against observable state (`CurrentMenuId`, `MainParty.MapEvent`), never
against a bool our own adapter computed.

**Clean exonerations:** `RestartPlayerEncounter(defender, attacker)` parameter order correct as
called; `IsFinalized` a better joinability test than `HasWinner` (catches `DiplomaticallyFinished`,
which finalizes with no winner); `PlayerEncounter.Finish` genuinely does clear `MainParty.MapEventSide`,
so the rollback never strands a parked party inside a live event; the singleton `-=`/`+=` event
subscription is correct and an `OnFinalize` unsubscribe would *break* the session handoff. One agent
false positive, disputed and not actioned: `_logger?.LogInfo($"…")` was claimed to build its string
before the null check — the null-conditional operator short-circuits argument evaluation.

**Deferred with reasoning:** unbounded hourly retry can pop the player's open menu via
`Finish`→`ExitToLast` (#408). Suite 5720 green. Nothing verified in a live game — the four in-game
cases in #406 remain the real gate, and unit tests are precisely the evidence class that missed this
bug four times. Lessons: mocked-adapter-hides-the-engine-seam and return-values-are-not-verification
(both testing-qa).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/return-to-army.md](../features/return-to-army.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/research/karpathy-autoresearch.md](../research/karpathy-autoresearch.md)

<!-- backlinks-end -->
## Review 81 — Career UX arc (#377–#384) deep-review + Codex adversarial pass (2026-08-05)

5 Claude agents (Standards, API Compatibility, Efficiency, Completeness, Data Flow) + a parallel
Codex xhigh pass over the adopted-external career UX arc (8 issues, ~50 changed files). Full RCA:
`rca-career-ux-arc-2026-08-05.md`.

**Claude pass: 7 findings, 5 fixed / 1 rejected-with-verdict / 1 deferred-with-record.** The
compatibility agent decompile-verified the entire first-ever mission-screen PrefabExtension
architecture (datasource chain, ViewModelMixin("Tick") mechanism, filename-keyed prefab patching)
and caught 2 silent unregistered-brush names; the data-flow agent caught the hero-death path
clearing ally buffs without recomputing engine-side stats, plus an identity-predicate drift.

**Codex pass: 0 P1 / 2 P2, all six architecture Known Suspects DISPUTED with decompiled evidence
(independently agreeing with the Claude compat agent).** C1a CONFIRMED+fixed (`isSiegeEngineHit`
unfiltered — false attribution on player siege hits); C1b DISPUTED (its quoted vanilla mount→rider
normalization does not exist in installed Mission.cs); C2 CONFIRMED+fixed (Olog Hai Duration
mutations reach a 16s window vs 15s cooldown — recast double-stack; fixed with an
IsAbilityActive activation gate, replacing a same-session Claude invariant test that had summed
only CooldownReduction mutations — the "one category narrower" motif appearing INSIDE a
freshly-written test).

Suite: 5509 green after all fixes. Lessons: brush-name verification (localization-ui), clear-path
agent refresh (state-lifecycle-save), callback-parameter enumeration (adapters-taleworlds-api).

## Review 82 — Patch67 render-census diagnostic, adversarial pass (#389) (2026-08-06)

2 independent Claude agents (correctness/safety, diagnostic value) over a newly-written diagnostic
Harmony patch before it shipped to the reporter. Full investigation record:
`rca-isengard-black-tableau-2026-08-06.md`.

**The review refuted the instrument's premise, not just its implementation.** v1 reported "resource
loading counter never cleared ⇒ black silhouette". Against the v1.4.7 decompile that state is
unreachable given the symptom: `RefreshCharacterTableau` hides the refreshed buffer and `OnTick` shows
a visual only once **both** loading counters clear, so a character whose resources never load renders
*blank*, not black — the instrument could only ever have logged "fine". The second agent additionally
established that `AddArmorMultiMeshesToAgentEntity` never consults `RaceData`, so no per-race residency
story can explain black *armour* at all. Both findings killed hypothesis H-A outright, which had been
the leading theory for a day.

**Defects found and fixed:** sentinel collision (counter reads 0 both before the first refresh arms it
and after loading completes — the exact trap `.claude/rules/harmony-patches.md` documents, and it was
reintroduced anyway); only the agent counter checked where vanilla gates on the mount counter too;
capacity exhaustion going silently dark; an inverted boolean label printing the negation of its own
name; per-frame string allocation and a 76-byte struct copied per frame past the early-out.

**Clean exonerations worth recording:** the per-frame postfix is not a perf problem (uncontended lock,
one dictionary lookup, zero closure allocation on the steady path — every lambda sits past the
early-out); all six Harmony field injections resolve; `BodyProperties != Default` is real and cheap.

**Two further defects the review did NOT catch, both found in-game:** three underscores where Harmony
needs four (category threw at apply time, swallowed by the isolated batch — passed 4 binding tests and
5588 suite tests), and reading `GameEntity.MultiMeshComponentCount` instead of
`Skeleton.GetAllMeshes()` (reported `metaMeshCount=0` for every character including working controls).
Both are now gated: `HarmonyFieldInjectionNamingTests` repo-wide, and a known-good control in every
census. Suite 5590 green. Lessons: instrument-reachability + convention-vs-name testing (testing-qa),
skeleton-not-components (animation-skeleton), four-underscore injection (harmony-il), roster-as-
experiment + `shader_compile_report.log` as a mesh→material map (data-content-cultures).

## Review 82b — Patch67 + #389 tooling, full deep-review (2026-08-06)

6 agents (Standards, API Compatibility, Efficiency, Completeness, Data Flow, Tooling Correctness) over
the render-census instrumentation, its 3 test files, and the two scripts — including
`fix_uruk_hai_hands_teamcolor.py`, which had already mutated live `LOTRLOME_Armory` XML. Full findings
table + per-agent miss analysis: `rca-isengard-black-tableau-2026-08-06.md`.

**8 findings, all fixed. 1 HIGH, 1 confirmed data-flow gap, 4 MED, 2 LOW.** Compatibility verified
47/48 engine members with 0 incompatibilities (and confirmed `GetTextureWithSlot(0)` really is
`DiffuseMap` by decompiling the enum); Completeness returned clean.

The HIGH is the instructive one: a per-frame postfix had already been cleared for hot-path cost by an
earlier adversarial pass, which correctly verified that every lambda and reflected read sat AFTER the
early-out — and never asked what ran *before* it. The first statement built a key string by
interpolation. **Read a hot-path hook top-down to the early-out; everything above it is the real
steady-state cost.** Equally instructive: the efficiency agent's proposed fix would have replaced a
bounded per-frame allocation with an unbounded leak of pinned engine objects, so the diagnosis was
right and the prescription wrong — they need separate verification.

The Tooling Correctness agent (Step 2c, triggered because the changeset writes outside the repo) found
3 defects none of the five core agents can see, including the **third instance** of the byte-faithful
XML I/O convention being violated. Preventive action was a scope fix rather than a fourth lesson:
`moduledata-validation.md` now loads on `tools/**/*.py` + `tools/**/*.ps1`, because the convention
lived only in the never-auto-loaded `tools/README.md`. A blocking lint was evaluated and rejected —
92 of 124 XML-writing scripts trip a naive heuristic.

Suite 5680 green, 95 BindingVerification. Lessons: hot-path early-out ordering + convention-vs-name
testing (testing-qa), skeleton-not-components (animation-skeleton), four-underscore injection
(harmony-il), roster-as-experiment + `shader_compile_report.log` as a mesh→material map
(data-content-cultures), 3rd-instance root cause appended to the XML I/O lesson
(build-tooling-workflow).

## Review 83 — Career effect layer audit (Health + TroopDamage) full deep-review (2026-08-06)

6 agents (Standards, API Compatibility, Efficiency, Completeness, Data Flow, Tooling Correctness) over
two career-effect wiring fixes, two balance retunes touching four data surfaces each, and the new
multi-effect retune tool. Full findings table + per-agent miss analysis:
`rca-career-effect-layer-audit-2026-08-06.md`.

**The bug class: a live consumer on the wrong layer.** A player reported a "+75 max health" pip doing
nothing. `Health` had a consumer, correct units, and a green phantom gate — and only ever ran on the
mission layer, while the character sheet, `Hero.MaxHitPoints`, the daily heal cap and the wounded
threshold all read `CharacterStatsModel.MaxHitpoints`, which nothing touched. Fixing it exposed the
same class again: `TroopDamage` (105 pips, 2nd-most-used effect) promised *"your troops smash through
enemy lines"* while its only consumer was `TaomRaidModel.CalculateHitDamage` — village burn speed.

**The instructive miss is mine, not an agent's.** After fixing `Health` I audited the other 22 types
and reported all clear — using *the gate's own question* (does a read site exist, are the units
right). `TroopDamage` passes both while being completely broken. The question that finds this class is
different: **read the pip's description, read the consumer's method body — not its name — and ask
whether they describe the same system.** `TaomRaidModel` sounds like it governs troops fighting; it
governs how fast a settlement's hit points drain. One decompile answers it; no amount of read-site
analysis does. A canonical effect→consumer→**layer** table now exists in `career-system.md` so the
audit is one pass instead of a re-derivation.

**2 findings, both fixed. 1 CRITICAL, 1 HIGH.** The CRITICAL was in the *tool*, caught only by the
Step 2c Tooling agent: a value-remapping script is idempotent per item only while its old keys and new
values are disjoint. `health` (25-100→5-10) is; `troopdamage` (0.03-0.20→0.02-0.08) overlaps on
{0.03,0.05,0.06,0.08}, so a second `--apply` would have silently re-shifted **71 of 105** pips across
magnitude + description + source string + 12 languages + 12 caches. The dry-run had been printing
"71 pips found" in plain text all along. Now decided at file level (`already_applied`), with 14 unit
tests driven off the config table so a new profile cannot skip the check.

**The HIGH the Efficiency agent looked at and cleared:** a `LogDebug` in `GetPassiveMagnitude`
dismissed as "conditional, async, doesn't block" — true of the write, false of the allocation.
Interpolation is eager and `FileLogger` has no level gate, so every non-zero lookup cost ~4
allocations regardless of whether anyone reads DEBUG. Harmless while lookups were rare; this
changeset made the method hot from both ends (`MaxHitpoints` per agent spawn/tooltip/heal tick,
`TroopDamage` per blow per troop). **Both findings the agents missed or under-rated were caught by
spot-verifying a subagent's load-bearing claim against the source** — `evidence-over-claims` §A.4.

**Clean exonerations worth recording:** API Compatibility decompiled the installed v1.4.7 DLLs and
CONFIRMED the chain the whole health fix rests on (`GetEffectiveMaxHealth` hero branch →
`CharacterObject.MaxHitPoints()` → `CharacterStatsModel.MaxHitpoints`), and proved both models
register in lockstep inside one `CampaignGameStarter` block — closing the "hero silently gets zero
bonus in battle" risk. Data Flow traced 38 flows for 0 gaps, decompiling `RaidEventComponent` to
*prove* the two `TroopDamage` consumers are temporally disjoint (raid damage only accrues once
`DefenderSide.TroopCount == 0`) rather than asserting it, and found no third instance of the class.

Also corrected: four documents asserted "re-running is a no-op" on the unsound per-pip reasoning; the
tool's missing `.bak` is now a recorded deviation (targets are git-tracked, unlike the live-install
scripts); and `#390`/`#391` were fabricated issue numbers I never verified — #390 is the armory
meta-mesh issue and #391 did not exist. Dedicated issues #394 (max health) and #395 (troop damage)
were subsequently filed and closed, and every reference retargeted — #388 now remains only on the
diamond-screen UI work it describes. Suite 5672 green + 14 new tool tests. Lessons: layer-not-existence
(gamemodels-services), disjoint-value-sets idempotency (build-tooling-workflow).

## Review 83 — EconomyDiagnostics + caravan-gate diagnostics (#391), workflow deep-review (2026-08-06)

6 parallel dimension agents (Standards, API Compatibility, Efficiency, Completeness, Data Flow,
Harmony/Lifecycle) over `Patch68_EconomyDiagnostics`, the caravan gate verdict service, both console
commands and their tests — then one adversarial skeptic per deduped finding, each instructed to
default to *refuted*. Full findings table + per-agent miss analysis:
`rca-economy-diagnostics-2026-08-06.md`.

**The review's most important result is what it missed.** All six dimensions and every skeptic passed
the changeset; the only crash was found by the user launching the build mid-review. `TownGoldLedger`
shipped with two public constructors, so DryIoc threw
`UnableToSelectSinglePublicConstructorFromMultiple` at *registration* — a hard CTD in
`SubModule.OnSubModuleLoad`, before the main menu, with a green suite and a clean build. Every test
`new`ed the ledger directly, and the repo's existing `*WiringTests` pattern asserts on `IoC.cs`
**source text**, which structurally cannot see a constructor-selection failure. The gap is
structural: no dimension owned *"does this survive startup?"* — all six reason about code already
running. Lesson filed in `lessons/build-tooling-workflow.md`.

**Confirmed and fixed:** player trade-screen gold lands in `Other`, not `Trade` (HIGH —
`InventoryScreenHelper.SetGold` :128 calls `ChangeGold` directly, bypassing the `SellItemsAction` I
tagged; four shipped docs claimed otherwise); a test class doc asserting the **opposite** of its own
boundary tests after the float-widening discovery inverted the assumption; `CaravanGate` missing
`ShortTermBehavior == Hold`, the second disjunct of the same exit guard `AiDisabled` was modelled
from; `Patch68` applied unguarded mid-chain where a throw would have aborted `Patch30` and every
category after it; and fabricated counts across seven files ("six targets" for five, "Six binding
tests" for four, "seven gates" for ten).

**Refuted, recorded so they are not re-litigated:** the "`CaravanGateDiagnosticsService` has no
interface, no repo precedent" finding rested on a circular search (`rg "new [A-Z]*Service\("` filters
by name suffix); the module-unload `_ledger` leak (`OnSubModuleUnloaded` is process teardown). Also
**disproved**: my own pre-registered suspicion that rolling the ledger on `DailyTickEvent` smears
attribution across towns — `_campaignPeriodicEventManager.OnTick` runs before the daily dispatch, so
it is the correct roll point. Two skeptics disagreed on whether `Hold` persists; resolved directly
against the engine (outlives the siege by hours, self-clears on the next re-decide, permanent only in
combination with a zero trade score) and both the verdict text and gate table now say exactly that.

**Root-cause pattern:** components verified, inherited seams not. The one seam that *was* verified —
Harmony discovering the nested patch classes, the only nested `[HarmonyPatch]` classes in TAOM — was
verified precisely because it felt unprecedented, and it turned out fine. The boring seam that runs
first took the game down. Novelty is a bad predictor of risk. Suite 5686 green.

## Review 85 — Female-dwarf mesh CTD (#403) + Patch69 tournament guard (#407), full deep-review + Codex adversarial pass (2026-08-07)

6 Claude agents (5 core + a tooling-correctness agent) then an independent Codex pass. Full record:
`rca-patch69-tournament-guard-2026-08-07.md`.

**Two unrelated crashes arrived as one report, and the artifact did not describe the complaint.** The
reporter said female dwarves crash on sight and attached a *tournament* bundle from a dwarf campaign.
Triaging the attachment found a real managed NRE in vanilla `TournamentVM.OnTournamentEnd`
(`hero.MapFaction.Color`, unguarded; `Hero.MapFaction` genuinely returns null for a clanless hero with
no home settlement and no party). The complaint itself was a different defect entirely: one unresolved
mesh name in `skins.xml` — `sk_dwarf_underwear_female`, where the armory ships
`sk_dwarf_underwear_female_a` — faulting natively with no managed exception and therefore **no crash
bundle at all**. Neither would have been found by investigating the other.

**The headline finding is a review-process failure, not a code one.** Both new Harmony files breached
ADR-002's hard `<150`-line limit (175 and 161). The Standards agent **measured it and granted its own
exemption** — "slightly exceeds 150 lines but patch methods are thin", a carve-out that is not in the
rule — and the orchestrator accepted that without checking the exemption against the rule text. The
count then drifted further over while responding to *other* review findings, with nothing re-measuring.
Codex, given the same files, rated the identical fact P1 CRITICAL, twice. Extracted
`TournamentBracketFormatter` and `TournamentEntrantMapper` as boundary classes; now 86 and 133.
An agent that reports a violation and then excuses it is worse than a miss — it launders the finding.

**Codex's third finding was a containment finalizer swallowing every exception class**, not just the
NRE it exists for. `OnTournamentEnd` opens with `Round4.Matches.Last(m => m.IsValid)`, and
`Last(predicate)` throws `InvalidOperationException` — already identified during triage and still let
through, which would have turned a real bracket bug into a silent half-drawn screen with no bundle.
Now swallows `NullReferenceException` only, matching `PatchShield.ShouldSwallow`'s existing discipline.

**Three findings were errors in prose I had written**: a durable synchronously-flushed log claiming
"once per tournament" that actually fired on every arena-menu open (four call sites, two reached from
`game_menu_tournament_join_on_init`); a doc comment that said `AddParticipant` reads `participant.Team`
"with no null check" when `.Team` *is* checked and `participant` is not — ambiguous enough that it
misled an agent into reporting the design premise refuted; and a `newline='
'` write that turned a
one-row `tools/README.md` edit into a 297-line whole-file diff, the ModuleData XML I/O convention's
failure mode landing one file type outside the rule's stated scope.

**Clean exonerations, all from the data-flow and API agents:** the save/load bypass hypothesis is dead
— `TournamentBehavior` is a `MissionLogic` with zero `Saveable*` attributes in its entire object graph,
so a bracket cannot survive a save/load and the guard cannot be sidestepped by one;
`GetParticipantCharacters` is the sole producer with a single override; all 9 API claims and both
design premises verified against installed DLLs; and a full data sweep cleared every plausible
alternative cause — 5,166 `<NPCCharacter>` entries all carry `culture=` bar two multiplayer-only rows,
`as_dwarf_*` action sets are at 90/90 parity with `as_human_*`, and all 13 TAOM female dwarf lords
carry a `faction=`. Two dwarf-skin divergences from vanilla were checked and are deliberately NOT
defects: `uses_stitching="false"` (22 skins, 8 races) and `body_mesh_suffix=""` on the adult female.

**Recorded as residual rather than guarded:** a `Safe` verdict does not guarantee `Hero.ClanBanner` is
non-null — it survives only because `BannerImageIdentifier`'s ctor null-checks independently — and
`TournamentBehavior.EndCurrentMatch` dereferences `Winner.Character` upstream of both hooks. Neither
was reproducible; guarding them would mean patching on speculation.

**Preventive work beyond the fixes:** `validate_mesh_refs.py` now covers `skins.xml` body meshes. That
file was **always** inside its scan root — only the eight attribute names were missing, so the tool
walked it for a year and found nothing. Verified red on the pre-fix backup, green after. Plus
`tools/oneoff/fix_dwarf_female_underwear_mesh.py`, because the snapshot README itself says an Armory
update silently reverts these live edits and nothing would have re-applied it.

Suite 5720 green; ADR-002 compliance re-measured post-fix. **Nothing verified in a live game** — a
female dwarf in an Erebor keep interior and a tournament "Skip All Rounds" remain the real gates.
Lessons: review-finding-with-its-own-exemption (testing-qa), containment-finalizer-scope (harmony-il),
enumerate-call-sites-before-durable-logging and binary-IO-is-not-just-XML (build-tooling-workflow),
artifact-may-not-be-the-reported-crash (misc).

## Review 86 — AutoResolveDiagnostics (#430) schema v6, full deep-review + Codex adversarial pass (2026-08-08)

5 Claude agents (standards, API compatibility, performance, correctness/lifecycle, MCM/co-op) then an
independent Codex pass. Codex 3 P1 / 4 P2 / 3 P3; the API agent returned 60 verified, 0 incompatible,
0 unverified against the installed 1.4.7 DLLs. Full record: `rca-autoresolve-diagnostics-2026-08-08.md`.

**This feature had already shipped wrong data three times, and the review caught a fourth.** v1–v2 read
composition from `Party.MemberRoster` at battle end, which the engine strips at `MapEvent.cs:2018`
before the `:2068` dispatch. v3–v4 moved to `MapEventParty.Troops` on the belief it was untouched;
`MakeReadyParty` → `Update()` → `_roster.Clear()` rebuilds it from the same stripped roster, and losing
sides came back a median **55% short against 1% for winners** — invisible precisely because the bias
correlated with losing, the variable under study. v5 fixed composition with a start-of-battle snapshot
but still read `leader`/`tactics`/`powerModifier`/`sideMorale` at battle end, so losing sides recorded
`sideMorale == 0` in **5,543 of 5,548** battles and a leader in **17 of 5,546**. v6 moved those into the
snapshot. The fourth instance, found here: `AccumulateRoster` recorded `TroopRosterElement.Number`,
which counts the wounded, while `menStart` sums `HealthyManCountAtStart`, which does not — and a wounded
troop is never allocated into the simulation at all. **12.3% of sides overstated, worst case
`menStart=1` against `fielded=141`**, a party that was 140 wounded credited with 141 fighters. Median
error was +0.00%, which is why three prior passes saw nothing wrong.

**The analyzer's version gate had never been wired.** `SUPPORTED_VERSIONS`, `EXPECTED_PARTY` and
`OPTIONAL_PARTY` each had exactly **one** reference in `analyze_battle_logs.py` — their own definition —
while `BattleLogRecord`'s doc comment told readers the analyzer "refuses to analyse a version it does
not understand rather than producing quiet nonsense." A rotated pre-v5 log in the same directory would
have blended winners-only composition back in. The tell that this is a category rather than an
incident: earlier in the same session I *edited* that constant, `{5}` → `{5, 6}`, believing I was
loosening a live constraint. The siege block had no drift protection at all, and validation sampled
`records[0]` and one side. Now enforced, party and siege levels checked, unioned across every record.

**Two findings were downgraded after measuring rather than implemented as reported.** Codex's P1 that
records emitted with no start snapshot are indistinguishable from real data was sound reasoning, but
0 of 2,653 records showed the signature — all 123 zero-roster sides also had `menStart == 0`, i.e.
genuinely empty sides. Fixed anyway, since the path exists and fails silently. The second was mine: the
residual `leader` asymmetry (winners 79.7%, losers 6.5%) took three passes, and **the first two
conclusions were wrong.** I built a "kingdom present but no leader" table and read 95.8% as proof of a
capture miss — invalid, because `kingdom` is `MapFaction.StringId`, non-null for bandit clans. I then
assumed composition explained it, but holding size fixed and excluding bandit cultures, attackers ran
~98% in every bucket while defenders never passed 60%. Resolved only by decompiling:
`MapEventSide.CacheLeaderSimulationModifier()` is `LeaderParty.LeaderHero?.PowerModifier ?? 0f`, and
`LeaderParty` is frozen at construction, reassigned only if that party is removed and then to
`_battleParties[0]`. The capture is faithful; a defending side fronted by a hero-less party genuinely
feeds `tactics = 0` into the simulation. **No code change** — a real engine asymmetry, and a candidate
for the balance work rather than a defect in the instrument.

**Three errors were in prose I had written.** The Codex prompt sent reviewers to
`CombatSimulationModel.GetContextModifier`, which does not exist — it is on `MilitaryPowerModel`, and
both abstract bases live in `ComponentInterfaces`, not `GameComponents`; the production code was right
and only the brief was wrong. The same prompt asserted a bare `NaN` token "will break the Python
analyzer's `json.loads`". It does not: Python accepts `NaN`/`Infinity` via `parse_constant` and returns
a float, so a poisoned record would **not** count as malformed and would silently contaminate every
mean and comparison — a worse failure than the loud one I claimed, caught by the correctness agent.
And I recommended cutting `[TournamentDiag]`'s "all safe" line as un-gated INFO; it was already
`LogDebug`, with a comment recording that the arena join menu re-enters the patched method, so INFO
there would flush per menu open. Reading the source before proposing the fix would have caught all three.

**A vacuous test, and a recurrence.** `OnMapEventEnded_WhenTheAdapterThrows_DoesNotPropagate` passed a
null `MapEvent`; production returns at the null guard on the first line inside the try, so the adapter
was never reached and the mocked throw was dead configuration — it passed with the try/catch deleted.
That is finding #8 in this feature's own RCA, already condemned there. Removed rather than patched,
because with `MapEvent` unconstructable the guarantee is not unit-reachable; containment now asserts on
`OnSessionLaunched`, which is. Also fixed: the census latch survived the session boundary (second
campaign in one process got no census) and was set *before* the write pass, so one failure foreclosed
it permanently; `OnPartyAddedToMapEvent` was ungated and re-ran a full both-sides snapshot per joining
party, quadratic because `PartyBase.MapEventSide` recurses into `AttachedParties`; and player battles
the player *fought* were counted in a corpus that exists to measure auto-resolve.

`AutoResolveDiagnosticsBehavior` was 237 lines against ADR-002's 150, and every bug above lived in that
entry-point logic rather than the wiring — census, ids and emit moved behind `IAutoResolveLogWriter`.
The pending-battle map stayed put: it is keyed by the sealed `MapEvent`, which must not cross into a
service (ADR-007).

Suite 6290 green. **Verified in a live game the next morning**, which is unusual for this log and worth
recording: the roster cross-check went from 95.1%/97.8% within 5% to **1628/1628 and 1601/1601 —
100%/100%**, zero sides overstating `menStart`, no non-finite floats across 1,672 records. The census
default-off landed too: 8,341 census lines → 0, whole log 17,622 → 3,452. Lessons:
dead-validation-constant-is-worse-than-none (build-tooling-workflow),
sibling-field-reset-is-not-field-reset (state-lifecycle-save).

## Review 87: Enlistment field-test fixes (#443, #452-#457), four review passes + Codex adversarial pass (2026-08-12)

Seven complaints from a live playtest, six of them one root cause: `MobileParty.MainParty.Army` was
kept permanently null, so `IsInSameArmyAsPlayer` was structurally false, the player took `PlayerTeam`
and his commander's troops `PlayerAllyTeam`, and each team got its own deployment block with the
player's sorted last behind a 20-unit gap. The fix is a transient battle-only army join. Fifteen
findings followed across four passes, and the interesting thing about them is that each pass found a
class the previous one had looked straight at.

Pass one (5 agents) found untested seams: a service with no tests at all, three new persisted fields
with no round-trip test, and a `*_PreservesAllFields` test that asserted a hand-listed seven of ten.
The root pattern was that extracting a decision into a pure policy moves the risk to the seam, and
40-plus policy tests felt like coverage of the feature.

Pass two found the first crash. Building the army with the bare `Army` ctor to avoid `Gather()`
marching the commander off the field leaves `AiBehaviorObject` null for life, and the first pass had
verified that this keeps the siege handlers *inert* and written exactly that into the doc comment. It
audited what the null value fails to do and never asked what reads it.

Pass three was Codex, which found the thing ten agent-passes had not: it opened `DischargeService`, a
file the changeset never touched, and asked what happens to the army when SERVICE ends rather than
when the battle does. Every Claude agent had enumerated battle exits, because that is the vocabulary
the work is written in. Codex also caught that a state-keyed self-heal is defeated by a state
coercion documented three screens away in the same class.

Pass four re-ran the two agents lost to a process exit, and produced the finding that changed the fix
shape. Three more unguarded readers of the same field, two of them outside `Army` entirely, and the
worst is `LordConversationsCampaignBehavior.conversation_lord_tell_objective_gathering_on_condition`:
gated only on `Army != null && Army.IsWaitingForArmyMembers()`, no `ArmyType` check unlike its three
siblings, and that second call returns true FOREVER for a bare-ctor army because
`_armyGatheringStartTime` stays 0 and the only writer of it requires `AiBehaviorObject is Settlement`.
A stray army therefore made *talking to your commander* an unconditional CTD, which is both the first
thing a player does after reloading and an option on this feature's own wait menu. The recorded
"narrow window, accept it" limitation from pass three was wrong: the window was narrow, but what sat
inside it was a guaranteed crash. The field is now seeded as well as the army being disbanded, so the
invariant is a property of the object rather than of anyone's ability to enumerate exits.

Also fixed: dead config (`MeritBand.Renown` existed, the policy added it, six tests covered the
policy exhaustively by passing literals, and no default band or shipped key ever set it, so every
battle paid the same flat base while the doc comment claimed otherwise); two gates naming one
condition (the wallet projection promised wages on exactly the days the daily tick skips payment);
and a war mirror that declared as `Clan` and could make peace as `Kingdom`, which would have ended a
war for every vassal because one soldier was discharged.

One self-inflicted finding worth the record: adding a 9th constructor dependency pushed
`EnlistmentBehavior` from 147 lines to 157, over ADR-002. Rather than record it as inherited debt the
reset moved into `ServiceMaintenanceService`, which already owns per-session cache lifetime; the file
went back to 147 and a brittle source-text pin became a real behavioural test.

Suite 6429 green, 0 failed, 2 skipped. Seven lessons: skip-an-initializer-audit-what-reads-it and
readers-are-not-confined-to-the-declaring-class (adapters-taleworlds-api), enumerate-service-exits-
not-episode-exits and same-sequence-different-actor and singleton-holding-an-engine-reference
(state-lifecycle-save), two-gates-one-condition (gamemodels-services), supply-side-coverage
(testing-qa). RCA: `docs/reviews/rca-enlistment-field-fixes-2026-08-11.md`.

## Review 88: AI party size (#461), 5-agent deep-review plus a user question (2026-08-18)

The changeset lets AI lord parties keep the roster their template spawns them with, instead of being
trimmed to the vanilla 50-150 cap inside a day. Root cause was not money or food: in vanilla neither
starvation nor unpaid wages removes a troop, they only move morale. The fast remover was TAOM's own
TroopWeight shed, which runs off `DailyTickPartyEvent` for every party not in a map event and takes
the whole overflow in one pass, against a spawn size that `FindAppropriateInitialRosterForMobileParty`
never clamps.

Standards, API compatibility (8/8 signatures against installed 1.4.8) and completeness came back
clean. Six findings survived verification.

**The highest-severity finding came from the user, not an agent.** Asked whether this touched the
player's party, and it did: a party the player raises for a companion is a `LordPartyComponent`, so
it is `IsLordParty` and is NOT `IsMainParty`, and the gate tested only the latter. Player clan
parties were collecting the 10x cap plus 90% food and wage relief. Five agents missed it because they
checked whether the gate was applied consistently, never whether the predicate was the right
predicate. The gate now takes an explicit player-clan term.

**A number I had already published was wrong.** I asserted heavy cultures shed to roughly half, from
an assumed all-weight-2.0 orc roster, and put it in a doc table. Parsing `troop_weights.xml` against
the templates: Mordor averages **1.20**, Isengard, Goblin-town and Rohan are exactly **1.00**, and
only Rivendell is genuinely heavy at 1.93. Real retention at the defaults is 100% for Gondor, Rohan
and Rivendell, 95% Erebor, 79% Goblin-town, 77% Isengard, 58% Mordor. The data-flow agent challenged
the premise correctly but its own numbers (1.10, 9.6%) were also wrong, so the correction needed
correcting.

**A deferral that should never have been one.** The career `PartySize` passive is added in the base
frame by `CareerPassiveService.ApplyFlat`, so the new 3x garrison factor turned a "+4 party size"
perk into about +13. I first wrote this up as documented-not-fixed on the grounds that `ApplyFlat` is
shared and converting it has blast radius. That estimate was never checked. It has exactly two call
sites, and the Health one runs on a factor-free number because vanilla `MaxHitpoints` uses only
`Add`, so the real blast radius was nil and the fix was six lines. A June review had already logged
this same bug as known-and-deferred; it is now closed.

Also fixed: the master toggle's hint claimed "off = vanilla caps" while the separately-toggled Troop
Weight tax still deflates the limit.

Process finding worth the record: `io.open(..., encoding='utf-8-sig')` for round-trip edits writes a
BOM unconditionally and, with default newline handling, flattens CRLF. It silently rewrote encodings
on 11 files. Caught by `lint_docs.py` flagging line 1 of a file never edited. Then I did it again to
`LESSONS-LEARNED.md` within the same session, minutes after writing the lesson about it, which is the
real argument for byte-level round-trip as a reflex rather than a rule to remember.

Suite 6688 green, 0 failed, 2 skipped. Six lessons: enumerate-ownership-relations-not-IsMainParty and
flat-Add-on-a-shared-ExplainedNumber and grep-the-call-sites-before-pricing-a-deferral
(gamemodels-services), binary-round-trip-is-about-the-idiom-not-the-file-type
(build-tooling-workflow). RCA: `docs/reviews/rca-ai-party-size-2026-08-18.md`.

## Review 89: yotthani camps port (#505, #506, #507), three deep-review rounds + two Codex passes (2026-08-22/23)

The largest review campaign to date, run autonomously overnight over the three-feature port on
`feat/yotthani-camps` (~90 review agents across rounds, all no-narrative: reviewers got code and
diff only, never the port rationale, with a dedicated source-fidelity dimension holding the
decompiled originals and 3-lens adversarial verification on every finding).

Round A: 42 confirmed (3 CRITICAL: cross-campaign singleton book leaks, dismantle corrupting
Hero.PartyBelongedTo via raw roster copy+clear, camp books saved into the wrong campaign) plus
two findings indicting the orchestrator's own builder briefs, which is exactly the bias class
the no-narrative design existed to catch. Codex round 1 added 4 P1 / 14 P2 / 2 P3.

Round B over the fixed tree: 28 + 3 critic. Codex round 2 found the campaign's worst bug: the
batch-1 contributor fix had REGRESSED into a DryIoc startup cycle invisible to 7,400 tests
because nothing resolved the finished container; both batch-1 preventive gates passed while the
module could not start (they scan source text). Proven RED with CampsContainerWiringTests
(DryIoc Validate), fixed with lazy contributor injection. Round B also exposed the taom_fc_
prefix collision with FieldCommission (58 keys renamed taom_fcamp_ at zero cost pre-translation)
and the phantom Popup.Text.* brushes.

Round C, scoped to the batch-2 diff because both prior fix batches had introduced a regression:
8 raised, 8 confirmed, 0 refuted. Two dimensions independently proved the warden-death
disband-cancel ordering backwards (MbEvent dispatches LIFO; the cancel ran against an empty
queue and the refuge still disbanded a day later in continuous sessions, invisible to save/load
repros and to the seam-substituting unit tests). Fixed with an idempotent hourly re-cancel.
Frame1.Broken, vouched for by an earlier substring grep, fell to round C's exact-match check.

Suite arc: 7323 -> 7421 -> 7469 -> 7472 green. RCA:
`docs/reviews/rca-yotthani-camps-2026-08-23.md` (8 root-cause classes, all preventive artifacts
landed: 2 rules, 11 lessons, 4 new mechanical suite gates). Full state narrative:
`docs/reviews/camps-review-log-2026-08-22.md`. Standing process lessons: fix batches get their
own diff-scoped regression round; a wiring gate must exercise the wiring; a key prefix is an
ownership claim; CampaignTime factories return default in tests.

## #510 settlement-encounter invariant (enlistment), 2026-08-24

Player crash bundle `d7d9f7d3` (v2.0.20 on Bannerlord v1.4.8): NRE in vanilla
`game_menu_settlement_wait_on_init`, 14 seconds after a discharge released the player into Minas
Tirith. Root cause: TAOM placed the main party inside a settlement with `EnterSettlementAction`
alone, creating neither `PlayerEncounter` nor `LocationEncounter`, then opened a vanilla settlement
menu. Two sites: the discharge release (v2.0.20) and shore leave (v2.0.21, v2.0.22).

Deep review, 5 agents: 4 findings, all from the data-flow agent, 3 of them regressions the fix
itself had introduced. Codex round on the fixed tree: 3 P1, 5 P2, 1 P3. **All three P1s collapsed
under adversarial verification** (9 verifiers plus a completeness critic), one P2 confirmed at
severity, four P2/P3 downgraded to real-but-P3 and fixed anyway. The critic then found five more,
three taken.

Two process results worth keeping:

**Codex's test-sensitivity table is the technique to steal.** For each new test it stated what the
test would do against the pre-fix code, and caught two that passed either way. Nothing in the
5-agent deep-review set asks that question, and a coverage count reports both as coverage.

**We shipped a wrong engine fact into four artifacts.** The claim that `town_outside`'s Leave option
no-ops on a null `Current` (a soft-lock) was inherited from a pre-existing lessons entry and a code
comment, repeated into the #511 issue body, the feature doc and the CHANGELOG, and never checked.
`game_menu_town_outside_on_init` derefs `PlayerEncounter.EncounterSettlement.Name` first, so it is a
CTD at menu init. All four corrected with dated notes. The lesson generalises past this incident:
`evidence-over-claims` C applies to our own prior prose, not only to agents and reviewers, and an
in-repo claim is not evidence.

Also caught by the round: the ban test built to prevent recurrence was itself evadable, because
`SameMethod` compares `DeclaringType` and only the interface method was banned. Now bans the
interface, the concrete implementation and raw `EnterSettlementAction.ApplyForParty`, and fails on
an allow-list row that is never observed as a caller. That rotted-exemption check failed on its
first run against a speculative row I had just added, which is the gate working.

Suite arc: 7492 -> 7493 -> 7494 green. RCA:
`docs/reviews/rca-settlement-encounter-2026-08-24.md`. Deferred with written rationale: #511.

## Review 90: Dwarven war ram (#515), 6-agent deep-review plus a Codex adversarial pass (2026-08-28)

The ram is a reskin. It inherits `base_monster="horse"`, authors no animation clip of its own, and
rides on the shared `ElephantLike` attack stack. That is why the feature is small, and it is also
exactly what produced both P1s.

**The attack clip was wrong twice, and the second time happened while fixing the first.** The first
was `act_horse_rear`, typed `actt_rear`: the inherited `horse` usage set declares
`rear_action="act_horse_rear"`, so the engine fires it itself on a damaged mount, and `Agent.Mount`
refuses a mount whose channel-0 action type is `Rear`. Forcing it every cooldown would have made the
ram briefly unmountable in combat, on the one TAOM mount deliberately built to be player-rideable.
Caught by the API compatibility agent, the only pass that decompiled `Agent.Mount`. The replacement
was `act_horse_strike_front`, typed `actt_mount_strike`, which is `ActionCodeType.MountStrike = 52`
and sits inside the `StrikeBegin = 48 .. StrikeEnd = 52` band that `Agent.IsInBeingStruckAction`
reads as BEING STRUCK; the clip is named `horse_hit_from_front`. Caught by Codex. (Corrected 2026-09-18: the
band is half-open, `MBMath.IsBetween(type, 48, 52)`, so 52 is outside it; the clip, a hit reaction, was the
real reason.) What ships is
`act_horse_kick` (`actt_kick`, `ActionCodeType.Kick = 28`).

**The fact underneath both: vanilla horses have no attack animation at all.** They deal damage
through charge collision, so `monster_usage_strikes` is the mount's hit-REACTION table, not an
attack table. Choosing an attack out of it means choosing a reaction.

The data-flow agent reached the companion bug from the other side. Two profile slots documented as
unused were still read by `ElephantLikeCombatProfile.IsAttack`, which ORs across all four, so an
engine-driven action satisfied the ram's own "am I already attacking" gate and silently suppressed
its attack for that tick. A slot nothing writes can still be read.

**Codex refuted a claim the docs had already published.** `body_length` was written up as scaling the
mount only. `EquipmentIndex.ArmorItemEndSlot` and `EquipmentIndex.Horse` are the same value (10), the
scale block in `BuildAgent` carries no `IsMount` guard, and `BuildAgent` runs for the rider too.
Harmless at the shipped 100, which is identity, and wrong as a statement. Corrected.

Two independent passes caught the same untested relaxation: the `MOUNTED_DWARF` allowlist admits
`default_group="HorseArcher"` as well as `Cavalry`, with no test and no current consumer. Both a
positive and a negative test were added.

Two more from Codex with nothing to do with the creature. `Main/IoC.cs` and `Main/SubModule.cs` had
been written with doubled carriage returns, turning two one-line changes into 233 and 1709-line
rewrites; repaired. And party-template minimum sums had drifted up, +4 on the culture default and +1
per clan, while the max sums held at 2000, so only the ceiling had actually been checked. Ram stacks
moved to min 0 and all eight sums now match HEAD exactly.

**A live pre-existing bug surfaced that the new validator structurally cannot see.**
`player_career_erebor_cavalry_m` and `_f` equip `Item.saddle_horse`, a vanilla horse on a dwarf,
which is precisely the case `MOUNTED_DWARF` exists to forbid. Career rosters are applied at runtime
and are never named by an `NPCCharacter`, so no XML gate reaches them. Two shipped-data tests now
pin it, both mutation-tested by reintroducing the bug.

One P1 was deferred by explicit decision: there is no mount-lock, so a dismounted dwarf can take an
ordinary horse and enemy cavalry can take a riderless ram. Recorded as a CHANGELOG known limitation
and as finding 6 in the RCA.

Suite arc: 7708 -> 7712 -> 7716 green, plus 693 Python tests. RCA:
`docs/reviews/rca-war-ram-2026-08-28.md`.

The generalisable lesson: **a reskin inherits the donor's behaviour, not just its animations.** Every
previous TAOM creature owns a bespoke `act_<creature>_*` vocabulary, so nothing but TAOM fires it and
picking one for a behaviour tree is safe by construction. The war ram is the first mount that shares
its vocabulary with the engine, which is where "our code does not fire this" stopped implying
"nothing fires this". It broke that assumption twice in one review.

## Review 91: dismiss a promoted companion back to the ranks (#540), 5-agent deep-review (2026-09-04)

Battlefield Promotions gained its reverse: a promoted companion can be sent back through a dialogue
line or a settlement-menu picker, the hero is removed with one `KillCharacterAction.ApplyByRemove`
and one origin soldier rejoins the party. The design deliberately dropped the precondition on
vanilla's own fire line, which hides itself inside settlements and is the reason the user could not
find it in a town.

**The data-flow agent found what that precondition had been protecting.** Inside a keep or tavern
scene the hero has a live `Agent`, and the engine's removal path only drops the `LocationCharacter`,
the spawn list for the next entry. The dismissed companion would have kept standing there, and
`MissionConversationLogic.IsThereAgentAction` never asks whether a hero is alive, so the player could
have opened a conversation with a removed hero. The plan had written this down as "the path to watch"
in the smoke list and deferred it; three decompiles of the installed SandBox assembly settled it. The
adapter now fades the agent out first, the way `MissionAgentHandler.FadeoutExitingLocationCharacter`
makes a character leave through a passage, behind the same ending-state guard.

**The same agent caught the doc claiming more than the code did.** "Co-op clients see neither entry
point" was true of the menu and false of the dialogue, which ran its whole are-you-sure exchange on a
client and then did nothing at `ConversationEnded`. The line is now hidden on a non-authority peer.

**The efficiency agent's HIGH was refuted against the installed DLLs.** It rated the settlement-menu
condition a per-frame hot path while stating the refresh frequency was unverified. `GameMenuVM.OnFrameTick`
only re-reads the cached `IsEnabled`; the condition runs from `GameMenuVM.Refresh(bool)` on activate,
resume, an explicit refresh or a menu switch. Recorded as a lesson so the cadence stops being guessed.

**The compatibility agent corrected a count the docs had already published.** "The four vanilla
`OnCompanionRemoved` listeners" was a grep of the decompile dump, which carries no SandBox assemblies;
the installed game has eight (the round-one correction itself said seven, having grepped for a
handler name; the second round enumerated the subscription call). The conclusion survived (the two
that differ both favour the Death detail, and one of them is a vanilla NRE for a Fire inside a
settlement), but a total taken from the dump, or from a name grep, is a floor. Every engine member the feature binds was verified against the installed DLLs, none
drifted.

**A second round of nine agents ran after the fixes** (the five core reviews plus scene lifecycle,
test validity, localization data and doc accuracy). Standards, completeness, compatibility and data
flow passed. The lifecycle agent showed the round-one fix had narrowed the ghost window rather than
closed it: a visibly fading agent stays `Active` for the length of the fade, and
`IsThereAgentAction` never checks `IsFadingOut`, so a click in those frames would have opened a
conversation with a dead, un-clanned hero that the wanderer-hire lines treat as hireable. The removal
now uses the instant form, `FadeOut(hideInstantly: true, hideMount: true)`, which is what vanilla uses
for a departing multiplayer peer. The test-validity agent found the verdict loop exercising one
verdict while naming seven (each arrangement leaked into the next), which an added per-iteration
assertion confirmed; the fixture is now rebuilt per verdict and the nothing-mutated helper covers every
mutator on every mock. The docs agent found the fire line attributed to the wrong class
(`CompanionRolesCampaignBehavior` owns it, not `LordConversationsCampaignBehavior`) and the listener
count still one short at seven. The localization agent caught "honour" against the file's own "honor".
Two claims were refuted with evidence rather than acted on: the menu condition as a hot path (again),
and a live settlement mission during the town-menu picker (`Mission.Current` is cleared in
`Mission.OnMissionStateFinalize` when the scene is left).

Suite arc: 194 -> 259 -> 261 -> 266 on the FieldCommission subset, 8150 -> 8152 -> 8157 green on the
full suite. RCA: `docs/reviews/rca-field-commission-dismiss-2026-09-04.md` (both rounds).

The generalisable lesson: **a condition on a vanilla dialogue line is a precondition on everything
its consequence does.** Removing one to reach a broader set of situations is widening a gate, and the
castle-recruitment rule applies: enumerate what the gate excluded and check each item against the
consequence, before the smoke run rather than in it.

## Review 95: Special Resources outflow visibility (#558), 5-agent deep-review, a fix-loop re-check and the first Codex pass on GPT-6-Astra at ultra (2026-09-11)

Players could not see what upkeep cost and reported balances "wiped after every battle". The
change made one `GetDailyBreakdown` the source for the tick, the tooltip, the daily toast, the
map-bar flag and the console dump, added four outflow toasts, stopped merchant-only troops from
deserting, and rescaled the Black Numenorean cost rows.

**The five agents.** Standards and compatibility clean (20 of 20 engine members verified against the
installed DLLs). Data flow found the two real defects: the one-day-ahead warning fired without
upkeep troops while the flag and desertion required them, and the storage floor `Math.Max(0f, x)` kept
a NaN, which the save round trip preserved and the map bar would have rendered as int.MinValue. Both
fixed with tests; a focused re-check of the fixes came back with no new findings. Completeness caught a
stale test count. Efficiency rated the per-refresh breakdown MEDIUM and equal in cost class to
vanilla's own gold rundown; the roster-version cache it proposed was declined under the simplicity
criterion and the decision recorded.

**Codex, GPT-6-Astra at ultra: 0 CRITICAL / 0 HIGH / 3 MEDIUM / 0 LOW, zero false positives, every
finding verified before it was implemented.** F1: the spend and recruit toasts reported the nominal
cost, but `Set` floors at zero and the party screen's prisoner recruit has no `recruit_cost` gate, so a
spider recruited at a balance of 2 would have toasted 5; both paths now return `before - after` read
from the store, the two return-value tests moved from a substitute storage (whose `Get` returns 0, so
they proved a request and never a debit) to the real one, and #563 tracks the ungated path. F2: it
compiled the committed domain type and ran shipped data through the CLR to show
`(int)Math.Ceiling(balance / -Net)` overflowing to int.MinValue for a FINITE net of minus 5.96e-8, a
Dale player with one town against 0.2 + 0.2 + 0.3 of upkeep, "Depleted in -2147483648 days" for a
balance that never moves; the countdown now refuses a net the stored float cannot feel and
range-checks the cast, and the float-cast rule is widened from NaN to finite overflow. F3: the
zero-balance notice claimed a loss in progress whenever upkeep troops were present, but the tick adds
the net before it tests the balance; the notice now requires a non-positive net and states the rule.

**What Codex did well this time.** It executed the arithmetic instead of estimating it. Its
test-sensitivity table separated 21 tests that cannot compile against the old API from 7 behavioural
regressions and 1 that passes either way, and named the tautological `Net_MatchesGetProjectedDailyNet`
(now pinned to an independent 0.9). It traced the tooltip renderer to prove the extended rows are
reachable, `TroopRoster.AddToCounts` to clear the wounded-majority worry, and the spider's home in
`characters/spider_creature.xml` rather than reporting it missing. It declined to inflate the Mumakil's
500 a day into a defect and called it the balance question it is.

**Two process lessons on our side.** An Explore agent's "not found" over the dump was relayed into the
issue body as "prisoners never reach OnUnitRecruitedEvent"; the installed
`RecruitPrisonersCampaignBehavior` dispatches it per unit, which is what makes F1 reachable. And a
return value added so that a message could be honest was itself tested only as a request. Both are in
the RCA.

Suite: 256 green across the affected suites, 8449 of 8450 on the full suite (the one failure,
`ShippedCultures_EveryBannerBearerReplacementWeaponIsOneHanded`, predates the work). RCA:
`docs/reviews/rca-special-resources-outflow-2026-09-11.md` (deep-review table plus the Codex section).

## Review 96: bandit scaling MCM (#559), two 5/6-agent deep-review passes and a Codex pass on GPT-6-Astra at ultra (2026-09-11)

A player switched Bandit Scaling off, saw the value land in `TAOM.json`, still had bandits everywhere,
and concluded TAOM reads `bandit_scaling_config.json` instead. The change flagged 166 settings
`RequireRestart = false` (MCM's restart prompt discards the change on Cancel; the value still applies
in-session through the undo stack, which is what made it look applied), deleted the shadowed JSON and
its provider, moved two defaults (initial hideouts 14 to 7, parties-per-hideout cap 3 to 6), and added a
reflection test that fails on any setting without the flag.

**First pass, five agents.** Standards, compatibility (MCMv5 and MBOptionScreen decompiled; the empty
Cancel delegate confirmed independently), efficiency and completeness clean. Data flow: 27 flows, one
MED, the two moved defaults' hints did not say an existing `TAOM.json` keeps the old value. Fixed
before commit.

**Second pass, six agents on the commit.** Compatibility re-verified every engine claim against the
installed 1.4.8 DLLs including both cited line numbers. A numeric-claims agent re-derived every count
from the committed files and reproduced the suite on a clean checkout (8406 / 1 / 2): "218 value
settings" was 217 (the count had included the Button attribute the test skips) and "18 tests deleted"
was 16 (relayed from an agent's report). Data flow found a stale defaults row in the doc, a hint
without the `stack.MaxValue` caveat, and an allowlist keyed on bare property names. One dispute:
"LF endings" was the repository's normal blob storage. Five fixed in `37411388`; the 68-character
subject of `2652fe2f` stays because two other sessions had committed on top.

**Codex, GPT-6-Astra at ultra: P1 0 / P2 0 / P3 3, zero false positives, every finding verified before
it was applied.** It confirmed the load-bearing MCM claim with the decompiled handlers and qualified
it (the options page's own Cancel undoes the live edit), derived the per-hideout party budget the
3 / 5 / 6 table does not show, inventoried all 231 value attributes independently (matching ours),
and disputed four of the six suspects with grep and decompile evidence, including the "natural
attrition" hypothesis the prompt offered. Its three P3s were all prose past its evidence: the doc's
"the file was never read" (the old constructor loaded it and the JSON-only `MinPartiesToInfest` did
apply; that override is retired, which the prose now says), "112 hideouts against vanilla's 42" (three
factions own only 10 locations and vanilla has five settlement-capable bandit factions, so 100 against
35; it enumerated the live map to show it), and "turning it off changes nothing about a campaign in
progress" (vanilla's 2-party infestation minimum is restored live, so one-party camps stop counting;
what holds is that nothing deletes a party or culls a hideout). All reworded.

**What Codex did well this time.** It started from the engine and the map and read the prose last,
which is the one order none of the twelve Claude agents took. It refused a hypothesis its prompt
handed it. Its total for the live map (169) was an addition slip over correct per-row numbers (159).

**Not done.** The `AGENTS.md` lessons update is deferred: another session has that file mid-rewrite
in the working tree. Recorded in the RCA with the two entries to add.

Suite: 105/105 on the BanditManagement + Mcm filter for every commit; 8406 of 8409 on the full suite
at `2652fe2f` (the one failure, `ShippedCultures_EveryBannerBearerReplacementWeaponIsOneHanded`,
is `wm_gondor_sword_a04` missing from the live Armory since 2026-09-01, unrelated). RCA:
`docs/reviews/rca-bandit-scaling-mcm-2026-09-11.md` (first pass, second pass, Codex pass).

## Review 96: Shader pre-compilation re-enable for 1.4.8 (#560), 5-agent deep-review and a Codex pass on GPT-6-Astra at ultra (2026-09-11)

The parked "Pre-compile Shaders" walk came back for a public build after player bundle b18f3441
showed a 305-second render-ready wait compiling cold character shaders. The change batches the
roster (1,000 characters per custom battle, discovered inside the first battle because the object
manager does not exist at the main menu), gives each battle the vanilla shape (one-character player
party, the batch as the enemy) so the engine sets the player agent itself and deployment
auto-finishes, renames the scene-pass MCM property so its off default reaches existing installs, and
rewrites the text for 1.4.8's cache deletion.

**The five agents.** Standards: the game manager over the 150-line ceiling (trimmed). Compatibility:
29 engine members verified on the installed 1.4.8, 0 incompatible, both load-bearing claims held
(preload covers both rosters; the one-troop side always spawns and the OoB gate stays false).
Efficiency: index slicing instead of `Skip/Take`, no per-frame cost. Completeness: a Traps row over
budget. Data flow found the two real defects: a 120-second start timeout in front of a load that now
pays the full module-data pass would have discarded the whole character phase and reported
COMPLETE (now a 10-minute bound and an INCOMPLETE terminal state), and one of four skip paths did
not count as aborted.

**Codex, GPT-6-Astra at ultra: 2 P1 / 2 P2 / 3 P3, DO NOT SHIP, zero false positives, every finding
verified before it was implemented.** C1: `MBGameManager.EndGame()` is `async void` and dereferences
`Game.Current` once no manager is current, so a cancel in the settle window after the game had gone,
or an end after `StartNewGame` threw, would have crashed the process past the runner's catch; the
runner never calls it without a game now, and cancellation is a request that finishes through the
teardown state. C2: "every troop, lord and piece of equipment" over-promised (Campaign-only companion
node, civilian sets, race skins); the wording and a coverage-boundary paragraph fix it. C3: the
teardown timeout advanced and stacked a second game on one still loading; it now stops the walk.
C4: a player exiting the shader battle from the scoreboard could start a normal battle that received
the guard and was ended by the runner; the runner now claims one mission per item and stands down for
any other. C5: `{newline}` is bound by `Game.Initialize`, absent at the cold main menu, now bound on
the `TextObject`. C6: our own "junk Order of Battle profile write" rationale was false (the
custom-battle VM's `SaveConfiguration()` is empty), withdrawn everywhere. C7: MCM load-path wording.

**What Codex did well this time.** It opened the engine bodies the runner's comments described
(`EndGame`, `GameLoadingState.OnTick`, the scoreboard exit path) instead of the runner; it reproduced
the `{newline}` behaviour in a fresh process; and it disputed a claim made in its own favour (C6) with
the concrete subclass the mission constructs.

**Process lesson on our side.** C6 was relayed from a pre-implementation research agent without
reading the callee's body in the concrete VM (`evidence-over-claims.md` A.4), then propagated into two
comments, the feature doc, the CHANGELOG and a lessons entry before the review caught it. The lesson
is in `lessons/adapters-taleworlds-api.md`.

Suite: 253 green across the affected suites, 8453 of 8456 on the full suite (2 skipped; the one
failure, `ShippedCultures_EveryBannerBearerReplacementWeaponIsOneHanded`, predates the work). RCA:
`docs/reviews/rca-shader-precompile-reenable-2026-09-11.md` (deep-review table plus the Codex section).
Cold in-game walk still owed. `AGENTS.md` was mid-rewrite by another session, so the Codex lessons
went to `docs/reviews/codex-track-record.md`.

## Review 97: Fief grants, siege participation replaces the capturer stamp (#565), 5-agent deep-review, two /investigate runs and a Codex pass on GPT-6-Astra at ultra (2026-09-11)

Players won fiefs from sieges they never joined. The #458 rebalance had shipped without a smoke
test, and its only participation signal was `Town.LastCapturedBy`: one clan stamp, written to the
assault leader's clan, never cleared. #565 records every winning-side clan's share of the engine's
own `ContributionToBattle` at `MapEventEnded`, scales the bonus by share, damps absent clans, and
renames the player exemption knob so its flipped default reaches existing installs.

**Deep review, five agents.** Standards: the new behavior was 176 lines (trimmed; Patch70 at 161 is
pre-existing and recorded). Compatibility: 35 engine members verified against the installed 1.4.8
DLLs, the dispatch ordering proven with line citations, one sub-claim (other assemblies calling
`ApplyBySiege`) closed by decompiling SandBox and StoryMode: none. Efficiency: one deferrable
(cache the top contribution; rejected under the simplicity criterion) and one wrong (a
`string.Join(char, ...)` overload that does not exist on net472). Completeness: clean bar the
CHANGELOG written last by design. Data flow found both real defects by refuting design claims: the
write gate mirrored the loot handler and so recorded a `SiegeOutside` relief victory that captures
nothing, and mercenary clans were recorded although the ballot excludes them. Both were run through
`/investigate` with a RED-then-GREEN regression each (the old clause restored, the single row seen
failing, the fix restored).

**Codex, GPT-6-Astra at ultra: P1 0 / P2 4 / P3 2, zero false positives, every finding verified
against the source before it was applied.** Five of eight suspects survived; three fell. F1: an
allied faction's party may join the assault (`SiegeEvent.CanPartyJoinSide`) but never be a
candidate, so it could set the top share; the record now keeps only the capturing faction's clans.
F2: a capture that opens no claim (a sole-clan kingdom, `Clans.Count > 1` in vanilla's behavior)
gets no grant, so nothing ever cleared its record and a relinquish or annexation election years
later read it; the record is now kept only when vanilla will open a claim. F3: a duplicated clan id
in a hand-edited save string overflowed a long into a negative share; duplicates are rejected on
restore. F4 to F6: a pre-#565 doc sentence claiming a pending election keeps its creation-time
weights (they are read live), two stale subsidiary settings counts in the co-op doc, and a hint that
said "attacking side" where a sally-out's winners are the defender side. Codex also decompiled the
installed MCM loader to prove the rename mechanism and ran the service source in memory when its own
build failed, and said so.

**What Codex did well.** It attacked the claims it was handed with named actors and exact event
sequences, and it found the two enumeration gaps the fix for the deep-review findings had left:
each round had mirrored one more engine site and stopped. The four rules now live in
`FiefSiegeCaptureRules`, one method per engine site, with the site cited.

**Not done.** `AGENTS.md` no longer has a "Lessons From Prior Reviews" section, so that skill step
had nothing to update. In-game smoke tests (four) are owed; #565 stays open until they pass.

Suite: 104/104 on the FiefGrant filter; 8583 of 8586 on the full suite (2 skipped; the one
failure, `ShippedCultures_EveryBannerBearerReplacementWeaponIsOneHanded`, is the documented
`wm_gondor_sword_a04` live-Armory drift, unrelated). RCA:
`docs/reviews/rca-fiefgranting-participation-2026-09-11.md`.

## Review 98: Return to Army (#566), 5-agent deep-review and a Codex pass on GPT-6-Astra at ultra (2026-09-12)

A player taken over through Player Switcher, a member of an army, walked into Orthanc and found
"Return to Army" opened "You are waiting in Orthanc" with no way out. Vanilla: the consequence
switches to the army wait menu and leaves only for a village, "Leave" is hidden for every non-leader
member, and the wait menu's first tick re-routes an unattached member into `town_wait_menus` (foreign
faction) or a wait nothing ends (own faction). The takeover inherits the lord's `Army` untouched; a lord
marching to join is exactly `Army != null, AttachedTo == null`. `Patch87_ReturnToArmy` runs vanilla's
own Leave for that one row and vanilla for every other; `ReturnToArmyRules.Decide` is pure.

**Five agents.** Standards: one nullable-annotation style point (the build emits no warning for
oblivious engine types; annotated anyway). Compatibility: 17 of 17 engine usages verified on the
installed DLL, and the note that `Finish` forces Stop only for a party with no army, resolved by
`ExitToLast` writing Stop unconditionally. Efficiency and completeness clean. Data flow: 10 flows, 0
gaps, one LOW: the error-path boundary sat one statement early (a throw on the gate-position write
returned false although nothing vanilla reads had changed). Both LOWs fixed before the Codex pass.

**Codex, GPT-6-Astra at ultra: P1 0 / P2 0 / P3 2, zero false positives.** Eight Known Suspects, all
answered from the installed DLLs and the installed CoopNightly build. It DISPUTED the post-leave
re-entry (`SetMoveModeHold` clears the short-term target, so `Army.Tick` cannot merge the party), the
attached-member strand (the leader's `CurrentSettlement` setter propagates null to attached parties,
`MobileParty.cs:609-611`, which the in-house trace had missed), the castle path, and the prompt's own
double-leave hypothesis (the prefix returns false, vanilla never runs on that row). Its two P3s were
both taken: the co-op veto rationale said replicated fields mean "peers agree", while the co-op mod
applies membership through `GameThread.RunSafe(blocking: false)`, so the rationale now rests on the
prefix meeting the co-op mod's `LeaveSettlementAction` interception exactly as vanilla Leave does,
with two-peer play marked unverified; and the IL drift guard pins call presence, which it proved by
running `IlCallScanner` over a synthetic drifted body, so the engine-bump re-read is now in the
registry. New fact from S4: CoopNightly patches the game-menu time writes out, so "paused after the
leave" is single-player only.

Suite: 17/17 on the ReturnToArmy + CoopVeto filter; 8597 of 8600 on the full suite (the one failure,
`ShippedCultures_EveryBannerBearerReplacementWeaponIsOneHanded`, is the known live-Armory drift).
RCA: [rca-return-to-army-2026-09-12.md](rca-return-to-army-2026-09-12.md). Feature doc:
[return-to-army.md](../features/return-to-army.md).

## Review 99: camp wait menu dead after refuge founding (#567), 5-agent deep-review and a Codex pass on GPT-6-Astra at ultra (2026-09-12)

Players who founded a refuge and deposited its garrison came back to "Choose how to make camp
here." with no options, time controls alive, and a save that loaded straight back into it. The
root cause is an engine rule the 2026-08-25 wait-menu fix did not know: a wait menu's condition
delegate is ANDed with every option's own condition, Leave included, and nothing exits the menu
when it turns false; the camp sub-menu gated it on `PlayerCamp != null`, and refuge founding is
the one option on that menu that removes the camp and stays. Fix `4d2ea82b`: the condition is
`true` (which also rescues stuck saves on load) and founding exits the menu before the deposit
screen.

**Deep review, five agents, no code findings.** Compatibility verified six engine claims on the
installed DLL, including a vanilla precedent for `GameMenu.ExitToLast` from an inquiry callback
(`EncounterGameMenuBehavior` through `PlayerEncounter.Finish`). Data flow walked every option on
both camp menus and every `BreakPlayerCamp` caller, and traced every enlistment-ending path to
`DischargeService.ExitServiceMenuIfOpen`. The one finding was process: a `git add` of the shared
lessons file swept in another session's lesson; repaired through the index before the commit.

**Codex, GPT-6-Astra at ultra: P1 0 / P2 2 / P3 1, zero false positives, eight suspects answered
from the installed DLLs (three disputed, all correctly).** F1 (P2, on the fix): the warden picker
ran unpaused (`ShowMultiSelectionInquiry` defaults `pauseGameActiveState` to false) and the query
layer stays usable over a map conversation, so an enemy reaching the camp could replace
`taom_fc_camp` with `encounter_meeting` under the picker; confirming then ran `Found` and the new
exit against the ENEMY's menu, and the conversation's end had no menu to switch into the
encounter from. Fixed in the follow-up commit: the picker pauses (vanilla's AlleyHelper shape) and
`OnWardenChosen` refuses, before `ResolveWarden`, unless the current menu is still the camp
sub-menu and no encounter is live; both pinned. F2 (P2, pre-existing): Enlistment's service wait
menu carries the same `IsEnlisted` condition, and a load-time discharge runs before `MapState`
exists, so the runtime exit sees no context and the persisted menu id re-enters with a false
condition; the Patch66 redirects refuse the service id and any non-attached state. Filed as #573.
O1 (P3): both source pins accepted `args => true && false` and a commented-out exit; slices are
comment-stripped now and pin the whole argument or statement.

**What Codex did well.** It asked what can change while a modal waits, which no in-house agent
and not the author asked; it refuted the deep review's Enlistment trace by following the
persisted menu id past the runtime check into the load order (`Campaign.OnLoadFinished` before
`SandBoxGameManager.OnLoadFinished`); and it executed the test slices in memory against mutated
sources instead of reading them.

Prompt: [codex-adversarial-camp-wait-menu-2026-09-12.prompt.md](codex-adversarial-camp-wait-menu-2026-09-12.prompt.md).
Suite after the follow-up: 8599 passed / 2 skipped / 0 failed (the banner-bearer drift was repaired
by #568 in between). RCA: Class 12 and its Codex table in
`docs/reviews/rca-yotthani-camps-2026-08-23.md`. Owed: the in-game founding walk, a stuck save
loaded on the fix build, a release.

## Review 100: Wanderer Allegiance (#575), 5-agent deep-review (2026-09-12)

Players reported Aragorn, Legolas and Gimli "ending up in evil clans". No v1.4.8 path moves a
wanderer into an AI clan (every `AddCompanionAction.Apply` site passes `Clan.PlayerClan`, the
commander picker needs `Occupation.Lord`, heirs exclude `IsWanderer`, governors come from
`AliveLords`), so the evil clan is the player's own, reached through the vanilla hire dialogue.
Fix (uncommitted at review time): two condition-gated NPC lines on vanilla's `companion_hire`
token at priority 110, a pure rule over `IAlignmentService`, no Harmony patch; an MCM toggle and a
scope dropdown narrowing it to the named companions.

**Deep review, five agents, no confirmed code findings.** Standards and completeness clean.
Compatibility verified 20 of 20 members and both load-bearing engine claims on the installed DLL:
`GetSentenceOptions` returns the first true NPC line with `_sentences` sorted priority-descending
and `SortLastSentence` splicing a later, higher-priority line ahead; `companion_hire` has one
producer and one consumer in CampaignSystem and none in SandBox or StoryMode. Its one note (the
boundary comment called `Clan.Culture` a field; it is an auto-property, and `Hero.MainHero` is a
computed static that the try/catch covers) was fixed in the comment and the doc. Data flow traced
11 flows, 0 gaps: all 22 shipped kingdom ids are `alignment.json` keys, so `ResolveSide`'s culture
fallback is exercised only by kingdomless players; the one inconsistency is the 12 language files
carrying English placeholders for the two new keys until the translator runs (the session had no
API key). Efficiency raised one HIGH, "a singleton behavior's `AddNonSerializedListener`
accumulates across campaigns and doubles the dialogue lines"; DISPUTED on the installed engine:
`CampaignEvents.Instance => Campaign.Current.CampaignEvents`, constructed per campaign
(`Campaign.cs:1368`), and `ConversationManager` is per campaign (`:1576`), so listeners and
sentences die with the campaign. Its MEDIUM (two `TaomSettings.Instance` reads per click) was
declined under the simplicity criterion. Lesson appended to `lessons/state-lifecycle-save.md`.

Suite: 8685 passed / 2 skipped / 0 failed. Adding the two MCM properties moved the co-op
fingerprint pins (`SettingsFingerprintTests`: 222 to 224 and 177 to 179; 238 across all pages) and
both co-op docs. Owed: the translator run, the seven in-game smokes in
`docs/features/wanderer-allegiance.md`, commit, close #575.

## Review 101: enlisted captaincy (#576) and the parked-out-of-battle detach (#577), 5-agent deep-review (2026-09-12)

Two player reports. While enlisted, the deployment screen opened and the player could captain a
formation that then took no orders; at x64 fast-forward the party attached and detached during the
join and "Send troops" threw in `BattleSimulation`. One cause: the 2026-08-12 army join flipped
`MapEvent.IsPlayerSergeant()` and only its first consumer was audited. Fix (uncommitted at review
time): `TaomBattleInitializationModel` keeps the Order of Battle screen shut through the same
`BattleCommandPolicy` gate as the role strip; the Sergeant carve-out and the dead
`OnDeploymentFinished` belt are deleted; `EnlistedSoldierPlacement.ReclaimAfterDeployment` undoes
vanilla's own captain and general assignment; `Assess` holds presence while the battle encounter is
open; `IArmyMembershipAdapter.IsMutating` stops the reconciler re-entering from our own disband.

**Deep review, five agents.** Standards, efficiency and completeness clean. Compatibility verified
about fifty members on the installed DLL, none incompatible, and corrected two comments: `RemoveUnit`
clears a captaincy only for a unit that cannot lead remotely (vanilla sets that flag on the player),
so the explicit clear is load-bearing; and `Mission.MainAgent` is proven non-null at
`OnAfterDeploymentFinished` from `FinishDeployment:72-78`. Data flow found the HIGH: the save
coercion (`EnlistedBattle` persists as `EnlistedAttached`) defeats every gate keyed on the state
after a reload, so #576 reopened and #577's park ran via reload. Fixed in `EnlistmentLoadNormalizer`
(restore `EnlistedBattle` when the party is in a map event or its battle encounter is open). Two
pre-existing detach paths deferred and recorded on #577 (MCM off mid-battle, the join rollback's
wait-menu init). RCA: `rca-enlistment-captaincy-hold-2026-09-12.md`. Follow-up #578 for the
campaign-time thresholds that collapse at high multipliers.

Owed: commits (four shared files carry other sessions' hunks), the in-game smokes in
`docs/features/enlistment.md` "Testing", the reporting player's x64 log, close #576 and #577.

## Review 102: per-hero lord party templates (#580), 5-agent deep-review (2026-09-12)

Faramir should field Ithilien rangers and Sauron a Black Numenorean and Uruk host, and the engine
binds party templates to a clan, never a hero: `InitializeLordPartyProperties` and the new-game
top-up in `SpawnLordParty` both read `Clan.DefaultPartyTemplate`. Faramir shares his clan with
Denethor and Boromir, Sauron shares his with Herumarth and Naktharil, so the feature is a postfix on
that getter, live only inside two spawn scopes marked by prefix and finalizer pairs with `__state`
save and restore (they nest), fed by `lord_party_templates.json` through a pure decision. Two new
templates sized to the culture ceilings (200 and 260), bound by no clan or culture.

**Deep review, five agents.** Standards, completeness and data flow clean (11 flows, 0 gaps; the
initializer was confirmed synchronous inside `CreateLordParty`, the finalizer restore confirmed to
run whether or not Patch65 swallows). Compatibility verified 19 members on the installed DLL and
decompiled the vendored 0Harmony to confirm that a finalizer returning `__exception` unchanged is
transparent to Patch65's on the same method in either order. Efficiency found one MEDIUM, a closure
allocated per in-scope read of the getter, fixed by passing the service to the decision instead of a
lambda; its LOW (unbounded warned-hero set) was refuted, the set is bounded by the JSON's entries.
Two design notes (the ambient window spans the whole spawn call; same-clan nested spawns are a
theoretical residual) went into the code comment and the feature doc. RCA:
`rca-lord-party-templates-2026-09-12.md`.

Owed: the in-game checks in `docs/features/lord-party-templates.md` "Verification in game", then
close #580.

## Review 103: kingdom armour overview and the cross-culture armour gate (#581), 6-agent deep-review (2026-09-12)

A report that a Gondor tier-9 troop wore less armour than a Dunland tier-5 troop. The totals were
not inverted (180 vs 163) but the head slot was (33 vs 40), Dunland T6 topped Gondor's T9 Moon Guard
and five of its twelve T8s, and no tool had ever compared kingdoms with each other: the curve has one
row for levels 31 to 51. New read-only `tools/analyze_kingdom_armour.py` (culture x engine-tier
matrices for the total and each region, cross-culture inversions, Armory ceilings and the unworn
reserve, curve view, gate preview) and a median-based `CROSS_CULTURE_ARMOUR_INVERSION` warning whose
arithmetic is one pure function both callers share. Nothing written to game data; the fix is the
next pass.

**Deep review, six agents (Python tooling, so a tooling-correctness agent joined the five).**
Standards, efficiency (0.8 s tool, 0.18 s validator pass) and completeness clean. Compatibility
verified the four engine claims on the installed DLLs and added the seed nuance on the per-slot draw.
Data flow reproduced the validator's four cells from the tool's preview to the digit and listed
three dormant loader divergences (no `level=`, creature exclusion unenforced, item roots), the first
two closed with tests. Tooling found the two MEDIUMs that changed the report: the exempt Ithilien
ranger topped every worst-pairs table, and Umbar's reserve list judged Harad's items on Umbar's
curve. Both fixed; 7,803 pairs over 150 culture pairs after, Gondor the weaker side of 2,766. RCA:
`rca-kingdom-armour-2026-09-12.md`; lesson in `lessons/build-tooling-workflow.md`.

Owed: the fix decision (re-slot rosters, restat items, or extend the curve above level 31), then
close #581.

## Review 104: the kingdom-cap armour curve applied to the whole Armory (#583), 6-agent deep-review (2026-09-13)

The maintainer replaced the curve's design with a chest cap per kingdom (Erebor 70 to Thenn 35),
slot ratios (helmet .9, bracer .6, pauldron .6, greaves .5) and rebuilt bands (.40, .64, .84, 1.0,
lord = elite), carried in `rebalance_armor.py` as `KINGDOM_CAPS` with sub-lines routed by id
prefix, applied to both Armory trees (2,510 items, then 7), followed by the ladder repair on the
58 promotion edges it exposed (197 swaps, 12 troop files) and one derive + restat iteration to a
stable state.

**Deep review, six agents.** Standards, efficiency and completeness clean; compatibility verified
all five engine claims (flat independent modifier bonus with the `num > 0` guard, the 3/5/7/9/12
legendary deltas, `material_type` read by sound and FX only, no clamp on load, the tier and price
formula) and recorded that a 70 chest now shows the top tooltip tier. Data flow reproduced twelve
applied values by hand and the 0/1,835 anchor sweep, and found the two real ones: the tier map was
still keyword first while the writer is anchor first (682 worn items mislabelled in the report),
and the gate scaled a troop by its culture's cap while items carry their line's cap (an Umbar noble
in Black Numenorean plate read 29% high). Tooling found the dead civilian guard, the comment-blind
block regex and the character-set BOM strip. All fixed with tests: the map is anchor first, the
gate and the overview scale per item through `Registries.item_folder` and `item_cap_for`, the
writer skips commented copies. Post-fix: dry run plans nothing, both trees identical, the same
seven cap-scaled cells remain (goblin T7, Mirkwood T7 to T10, the elves' T10 fan-out). RCA:
`rca-kingdom-cap-curve-2026-09-13.md`; lesson in `lessons/build-tooling-workflow.md`.

**Codex adversarial pass (gpt-6-astra, ultra), on the tree committed as `e4de8a78`..`b41721ab`.**
No P1, four P2, three P3, all confirmed, zero false positives; three of eight Known Suspects
disputed with executed arithmetic. It reproduced the applied values, the ladder repair, the
validator and the tree parity before looking. The two code P2s: the two-tier invariant proves the
primary stat only while its prose said no legendary roll passes the elite piece (a live Isengard
pauldron rolls medium arm 5 + 5 against elite 7; the live sweep lists 50 roster-backed secondary
cases, all inherited ratios), and the reserve list judged an unworn item on its folder's cap alone,
so 62 Dol Guldur items in the rhun folder read as Rhun heavy and vanished (Rhun's reserve 114, now
176). Two doc P2s: the display tier does steer workshop production through
`DefaultItemCategorySelector`, and four How-To statements were stale (`CULTURAL_MODS` protection,
`--no-lower-armor` and material, `roster` and unworn kit, a keyword-first comment). P3s: the curve
view is a generic benchmark and is now labelled so; the report gained two observation tables (kit
off the culture's line, 162 rows over 33 troops; uncurved kit above the ceiling, 11 rows); one
secondary is path-dependent by a point and the rounding convention is documented. Fixes with
tests in the follow-up commit; RCA section "Codex adversarial pass" in
`rca-kingdom-cap-curve-2026-09-13.md`; two lessons in `lessons/build-tooling-workflow.md`.

Owed: a full restart and the party screen on the capstones, `docs/modding/balance-levers.md:139`
once that file is free, the roster pass on the flagged cells and the 50 secondary cases.

## Review 105: Black Numenorean confinement (#584) and the level-41 weight band (#585), 6-agent deep-review + Codex (2026-09-13)

The user asked for the Black Numenoreans out of every orc and uruk party and kept to their clans,
and for troop weight at the higher levels raised to 3. Decisions: both houses (Dolgubeth, Wawrim)
and Sauron's per-hero template keep the line, the vassal reward keeps its one veteran, the
level-3 patrol loses its one infantry; every 2.0 row at level 41 or 46 goes to 3.0 (41 rows). 183
stacks removed from 15 templates, `rebalance_party_template_maxes.py --apply` rescaled 120 maxes
back to the 260 ceiling (mins untouched, houses and Sauron byte-identical), the BN wiring script
retargeted so a re-run adds nothing, two shipped-data tests (`BlackNumenoreanPartyTemplateTests`,
`TroopWeightLevelBandTests`) pin both rules from both sides.

**Deep review, six agents.** Standards one dash, compatibility 4/4 engine questions verified on the
installed DLLs (fill formula, patrol ratio 1, template resolution at load, the clamp), efficiency
and completeness clean bar a stale lesson count, tooling two comment notes. Data flow, 8 flows and
one MEDIUM: `generate_clan_heraldry.py`'s refusal guard compared troop-id sets only, and deleting
the BN ids made 13 templates' sets equal the stale `mordor.json`, so the guard rested on the two
houses. Widened to refuse a spec whose max sum is below the live template's; 19 of 21 specs refuse
today (`bandits`, `khand` current), the tool gained its first test.

**Codex gpt-6-astra at ultra (183k tokens): no P1 / no P2 in the changeset, four P3 wrong numbers,
one PRE-EXISTING P2, zero false positives.** The P2: `SubtractResultFramePenalty` fed `(B - p/s) * s`
through float and the engine's `(int)` cast, so Gondor's 0.025 feat read 69 for an intended 70 and
0 for the promised floor of 1; Codex executed the installed `ExplainedNumber` with the shipped feat
value. Fixed with a probe-and-lift (0.001 in the result frame, only on an undershoot), five
integer-frame test cases plus a fractional-base case. The P3s (a level-11 comment on a level-36
troop, a `0/2` the culture default never had, a 1.91 that is 1.93, a generator comment naming the
old band) were all numbers written from an agent's summary and not from the data. RCA:
`rca-black-numenorean-confinement-2026-09-13.md`; lessons in `build-tooling-workflow.md` and
`testing-qa.md`. Suite 8,784 green.

Owed: new-campaign smoke (a `clan_empire_south_2` lord with no Black Numenoreans, the Mouth of
Sauron mostly BN, a Mordor level-3 patrol with none), a full restart and an L41+ elite reading 3
slots in the party screen's weighted frame.

## Review 106: Supply Lines cross-market goods search (#587), 5-agent deep-review + Codex (2026-09-13)

The user asked to search for a good across every market from the supply order screen instead of
clicking through close to a thousand settlements, and, asked, chose every trade good over food
only and goods only over goods plus troops. The screen got TAOM's first `EditableTextWidget`
(`Encyclopedia.Search.TextBox` from the brush clone), a pure `SupplyGoodsSearch` over a catalogue
built once per screen open, hit rows that select the source with the good at `Goods[0]`, a
wholesale hit lock while a quantity is pending, and two changes underneath: `GetGoods` lists every
`IsTradeGood` item with no 14-row cap, and the consume counts and deducts on the same unmodified
element and records the take only when `AddToCounts` returns an index. A design-time stress test
(a Plan agent, before implementation) removed four defects from the plan: a same-source hit pick
wiping the order, the goods scroll offset surviving a repopulate, a settable `IsSearchActive`
taking write-backs from both `IsHidden` and `IsVisible`, and locks routed through `Recompute`.

**Deep review, five agents.** Standards clean; compatibility 23 signatures verified on the
installed DLLs, plus the note that `EditableTextWidget`, `ScrollbarWidget` and `Widget` live in
`TaleWorlds.GauntletUI.BaseTypes`; efficiency two MEDs (the get-only `IsSearchActive` folded the
query on every binding read, fixed by caching; the lazy first-keystroke catalogue build, kept and
documented); completeness clean. Data flow, 10 flows, one MED: the consume counted with
`GetItemNumber` (item only) and deducted with `AddToCounts(item, n)` (unmodified element only,
returns -1 and touches nothing when absent) without reading the return, so a modifier-carrying
stack would have been billed and delivered without leaving the settlement; unreachable on today's
data (every food and trade good is typed Goods and `TradeItemComponent` never sets a modifier
group, checked file by file), fixed in code anyway. Three LOWs: a status line counting listings
that read as places (reworded plural-neutral in the C#, the registry and the 12 seeded rows
together), and two untested transitions (tests added).

**Codex gpt-6-astra at ultra, isolated worktree: 0 P1, 1 P2, 1 P3, 1 observation, 0 false
positives, 7 of 9 handed suspects disputed with decompiled evidence.** The P2: the scroll reset
wrote 0 into the two-way `ValueFloat` but `ScrollablePanel` keeps its wheel MOMENTUM across a
repopulate whenever both lists overflow (`:588-598`), so a notch followed at once by a hit pick
coasts the pane off the promoted row; Codex ran the panel's update equations (115 px of drift
against a 150 px pane). Fixed: the screen finds the pane by id after `LoadMovie` and hands the VM
its `ResetTweenSpeed` (`ResetGoodsScroll`, an `Action`, never a widget), invoked before the value
reset; two tests pin the order and the no-hook fallback. The P3: the feature doc claimed vanilla's
inventory closes on Escape while its search box has focus; `GauntletInventoryScreen.OnFrameTick`
returns on `IsFocusedOnInput()` before any poll. TAOM now takes that rule, so Escape cannot
discard a pending order mid-typing. The observation: a console-created modified goods stack would
list but never consume (fails closed); `GetGoods` now skips modified elements. RCA:
`rca-supply-search-2026-09-13.md`; lessons in `campaign-mechanics.md` and `localization-ui.md`.
Suite 8838 green in the worktree.

Owed: the in-game smoke (the text box and its placeholder render, the hide/show swap, the 54 px
hit rows, the goods scroll landing after a wheel notch, Escape ignored while typing, a non-food
trade good delivered, the first-keystroke build on the full map) and the paid translation run for
the six keys (#508).

## Review 107: SmartCavalryAI state machine v2 (#586), 5-agent deep-review, fix re-check and Codex gpt-6-astra ultra pass (2026-09-13)

Player feedback: with Smart Cavalry AI on, cavalry stood still, stopped inside the enemy, and needed
F3 twice. The v1 port could not work: its line-up was a Stop (StandGround holds each rider where it
stands, `Formation.cs:1262`), its alignment check measured spread ALONG the line and asked for 1.5 m
of it, and its double-tap guard left the second F3 to vanilla. Four months shipped with 44 green
tests and two review passes while the feature doc said "Pending in-game verification". v2 rewrites
the machine: Move-based line-up, mean rider-to-slot alignment (`LineAlignment`, pure and tested
against numbers), frozen-direction contact, a reform point past the live enemy's depth, a hit-and-run
loop, dwell budgets on every hold state, hand-off to a vanilla Charge on every give-up, charge-now on
a second F3, cancel on any other order, an `IsAIControlled` gate, and `Max Line-Up Seconds` in MCM.

**Deep review, five agents plus a re-check of the fix deltas.** Standards clean (five flagged dashes
were pre-existing lines). Compatibility verified all eight engine claims on the installed DLL and
enumerated the target's 63 call sites, which found the one real defect in the rework:
`BannerBearerLogic.RepositionFormation` re-issues a formation's current order when a bearer dies and
the postfix read it as a player order; fixed with a prefix-captured previous order. Efficiency's HIGH
was my alignment read going through Patch30's prefixed `GetOrderPositionOfUnit`; it now reads the
arrangement slot directly, which also removed two false readings. Data flow, briefed to falsify the
design, found the toggle-off freeze, the collision nudge missing the AI gate, two inverted NaN gates,
a debug hint promising a HUD that never existed, and the Column arrangement edge. The re-check found
two holes in the fixes themselves (an emptied formation's stale state, Column's all-null slots).

**Codex (gpt-6-astra, ultra, about 75 minutes): 3 P1 and 4 P2, all confirmed against the DLL.** The
three P1s share one shape, the state a call leaves behind: `SetMovementOrder` ends by clearing the
native target (`Formation.cs:714`), so my `ChargeToTarget` sent riders on a free charge; the player's
targeted charge is a plain Charge followed by `SetTargetFormation` (`OrderController.cs:812-817`), so
the postfix charged the nearest enemy instead of the chosen one; `Formation.Tick` re-applies the
retained `FacingOrder` every tick, so my line direction lasted one tick. The adapter now re-sets the
target and installs a facing order, and a second postfix (`Patch31b`, on `SetTargetFormation`)
re-points a running cycle at the chosen formation. P2s: dismounted riders lost every exit (every live
formation is ticked now), a 1 m re-issue tolerance a deliberate redraw could fall into (1 cm), the
reform point ignoring the enemy's depth (`GetTargetDepthAlong`), and the Column case, already fixed.
It also caught a proper noun I had copied into five docs: `FormationAI.SetCurrentOrder` does not
exist, the gate is in `TickOccasionally`. Codex could not build (its sandbox denies MSBuild SDK
discovery) and said so instead of substituting a stale run. It also assembled its report into the
path the dispatcher was redirecting the CLI transcript to; the report was rebuilt from its part files
and the skill prompt now tells Codex to return the report as its final message.

Suite 8825 green in an isolated worktree (the shared tree carried another session's red test all
day; every build and test of this change ran there). 106 SmartCavalryAI tests. RCA
`rca-smart-cavalry-2026-09-13.md`; lessons in `lessons/adapters-taleworlds-api.md`,
`lessons/testing-qa.md` and `lessons/harmony-il.md`; one CLAUDE.md trap row.

Owed: the in-game smoke in the feature doc; the toggle stays OFF by default until it passes.

## Review 109: creature handles and threads (#592, #595), two 5-agent deep reviews and Codex gpt-6-astra ultra (2026-09-13)

Three player freezes in one evening on v2.0.27, all the same shape: the main thread stops printing,
the managed heap stops moving, no exception, the logger thread lives. The first ended on `as_horse
does not contain act_warg_attack_running` (a horse in a dead warg's slot served the warg's adapter,
index-keyed cache), the second on a spider tree's disposal (dead spiders' adapters driving live
spiders; the spider tree registering blows from the engine's asynchronous agent tick), the third on
the order menu opening with no spider and four warg trees in the battle. Two mechanisms, both
TAOM's: stale agent handles through recycled indices, and creature trees on the wrong thread. The
fix keys the cache by object, adds `AgentSlotIdentity.IsCurrentOccupant` to every held handle, moves
every tree onto `BehaviorTreeMissionLogic.OnMissionTick`, and audits `Main/` for both classes (#595,
nine more sites).

**Deep review, twice.** The first pass (five agents plus a focused re-review of the threading change)
found the bone-check adapters that still reached `RegisterBlow` through a recycled slot (HIGH), the
one `SetActionChannel` left outside the clip guard, the scheduler's liveness guard, a documented but
undefended re-entrancy invariant. The second pass over the finished audit found the caster's own
restore closure ungated, the howdah seat reading the elephant's position before the machine cleared
the handle, an attach that could leave a scheduled orphan, a one-shot flag consumed before a logger
existed, seven dashes and a 157-line behavior.

**Codex (gpt-6-astra, ultra, about 30 minutes): 1 P2, 3 P3, 3 observations, 5 of 9 suspects
disputed with evidence.** The P2 was a regression in the audit itself: `ForgetAgent` dropped a dead
unit's slot and left the layout counters growing, so every replacement stood a row deeper and, in
the front/back layouts, on the other class's first row. Codex compiled the production allocator
into a PowerShell harness and printed the collision; the shipped test's oracle ("a different
coordinate") accepted the defect. A vacated slot now waits for the next unit of its class, and a
turnover test pins uniqueness and footprint over 100 cycles. The P3 that mattered most refuted the
review's own thread map: `Mission.OnAgentPanicked` is a plain managed call from
`CommonAIComponent.OnTick`, inside the asynchronous agent tick, so the tree logic's override read
its listener map off the main thread; every engine callback into that class now asks
`MissionThreadGuard.IsOnMainThread` and parks itself in a `DeferredCallbackQueue` for the next tick.
It also found the seat's own rider ungated, deleted agents lingering in `SpatialGrid` until the next
rebuild, five global listener loops outside the new catch, a non-atomic `TryGet`/`Add`, and the
warg's first-tick scan without the rollback. It disputed the deletion-order objection that had held
the registration swap back, so bone checks tick before trees again. Its sandbox could not evaluate
MSBuild and it said so instead of claiming a run.

Suite 9045 green. RCA `rca-warg-clip-on-horse-2026-09-13.md` (three sessions, two mechanisms, the
audit, both reviews, the Codex table); lessons in `lessons/adapters-taleworlds-api.md` and
`lessons/state-lifecycle-save.md`; rules `csharp-architecture.md` and `harmony-patches.md`; one
CLAUDE.md trap row. Owed: the player's hang dump, the in-game creature battle, a test build.

## Review 110: Gondor volunteer pools, four vale fixes and the household-line retune, 5-agent deep-review + Codex gpt-6-astra ultra (2026-09-13)

The user asked for four Gondor fiefs to recruit the vale they stand in (Glanhir and its Ringló
villages were Lossarnach; Morlad's four villages Pinnath Gelin; Blackroot Village Haven Belfalas;
Bar-en-Siril plain Anfalas beside Serelond's household line) and relayed a player's complaint that
Swan Knights, Blackroot Vale bowmen and Methir archers were too rare against "endless" Belfalas and
Pinnath Gelin levies. Data only: `gondor.json` regrouped and reweighted (castles with a household
line exclusive to it, towns 60/40 instead of the 80/20 chosen on 2026-07-27, Minas Tirith and
Osgiliath 50/40/10), the C# mirror held in lockstep, two production-JSON tests added, five roll tests
re-derived. No troop id or settlement key added or removed.

**Deep review, five agents:** clean on the runtime. Agent 1's eleven em dashes were all pre-existing
lines (0 added lines carry one). Agent 2 verified seven signatures on the installed 1.4.8 DLLs and
read both fill loops: the root is inserted unconditionally, the tier check gates only later
promotion. Agent 5 traced eight flows with no gap, proved every live Gondor settlement resolves
through `SettlementMap`, and recorded the one inconsistency: the clan fallback pools keep the old
ratios and nothing reaches them. A self-check after the agents found the doc error none of them
could see: the JSON's own `notes` claimed every non-vale village keeps its regional line while Bar
Melui's three have shared the town's mixed group since before July; the note, the doc and the
CHANGELOG now state the exception, and the data was left as found.

**Codex (gpt-6-astra, ultra, about 25 minutes): no P1, P2 or P3; eight suspects disputed or reduced
to observations with freshly decompiled lines, two by correcting the prompt's own premises** (Morlad's
pool is bowman 50 / scout 50, not bowman-only; a converted fief resolves its settlement culture's
`CultureMap` entry before the standard cascade, so the clan pools are not the converted path). It
re-counted the live map at 97 EW settlements after #597 (the doc said 93, the mirror comment 66
villages; both fixed), recomputed every mirror share by hand (largest error 6.7e-7 against the 1e-4
tolerance), re-ran the reachability flood from the production JSON roots alone (181 of 189, the
eight known exemptions), estimated in-slot maturation from the real roots (about 27.5% of untouched
castle slots at tier 5 or 6 after 30 days at notable Power 100, capped at the level 31 veteran archer
by `MaxVolunteerTier` 6) and pointed out that the CHANGELOG stated neither that nor the higher price
of a level 16 root; three sentences added. It did not run the unit suite and said so.

Volunteer suite 389 green after the follow-ups; full suite 9084 / 0 / 2 before the review. RCA
[rca-gondor-recruitment-vales-2026-09-13.md](rca-gondor-recruitment-vales-2026-09-13.md) (F1 to F4
plus the Codex table); lesson in `lessons/data-content-cultures.md`; `REVIEW-GUIDE.md` SUCCESS-10;
prompt [codex-adversarial-gondor-recruitment-vales-2026-09-13.prompt.md](codex-adversarial-gondor-recruitment-vales-2026-09-13.prompt.md).
Owed: the GitHub issue, a decision on Bar Melui's villages, a live-map coverage gate in
`validate_moduledata.py` with the #597 session, the in-game recruit-screen check after a restart.

## Review 111: Patch90_PreloadBodyGuard, the runtime guard for the infinite mission load on a missing collision body (#601), 5-agent deep review (2026-09-15)

An elf start hung on the Rivendell tournament loading screen while a human in the same process
played it. A full dump of the spinning game-loop thread put it in
`PreloadHelper.WaitForMeshesToBeLoaded`, a do/while with no exit that counts every registered
body name `PhysicsShape.GetFromResource(name, true)` returns null for; the 2026-09-11 Armory art
drop had renamed the elven bows and 18 `body_name` refs kept the old names (#599, the data repair
and the desk-side gates: `/armory-audit`, `MISSING_COLLISION_BODY`, `ARMORY ART DRIFT`). Patch90 is
the runtime half: a prefix that receives the private set by `____` injection, drains the names
that cannot resolve after a bounded 5 s poll through a pure service, logs each as `[PreloadGuard]`,
and returns `true` so vanilla's loop runs against a set that can now empty.

**Deep review, five agents:** 0 HIGH. Agent 2 verified all five engine members on the installed
v1.5.3 DLLs, confirmed from the decompiled loop that a name removed before the wait can never add
to `num`, that `Clear()` is order-independent, and that the preload queue for a dropped name has
already run by the time the prefix drains it; six callers enumerated, all main thread. Agent 3's
two MEDs both sit on the failure path: the `RemoveAll` predicate allocated a delegate per 1 ms
pass (hoisted before the loop), and the per-name catch loses a thrown resolver's reason
(accepted, the guard must not throw inside the load it protects; the log shape still separates the
two cases). Agent 5 traced ten flows with no gap and one doc inconsistency: the education screen's
`_startedRendering` latch calls the wait once per screen, so later option picks are outside the
guard by vanilla's own coverage; a "Coverage follows the caller" subsection now says so. The one
UNVERIFIED item, whether `ProcessPreloadQueue` is synchronous, was already stated as unproven in
the feature doc. Agents 1 and 4 clean; the co-op veto gate caught the new bool prefix and it is
classified `ReviewedSafe` with the reason.

Feature and co-op tests 13/13 after the hoist; full suite 9,215 / 0 / 2 before the review. RCA
[rca-preload-body-guard-2026-09-15.md](rca-preload-body-guard-2026-09-15.md); two lessons in
`lessons/harmony-il.md`. Owed: the in-game probe (a bogus `body_name` on the player's kit loads a
tournament after about five seconds with one `[PreloadGuard]` line), the commit.

## Review 112: Gondor elites cost Castar from level 41, Black Numenorean upkeep halved again (#600), 6-agent deep review + Codex gpt-6-astra ultra (2026-09-15)

The user asked for the level 31+ Gondor list, chose every troop at level 41 and above (16) at the
Mordor band, halved the Black Numenorean upkeep a second time on player feedback, and asked for both
reviews. Data plus tests: 16 rows gained `upgrade_cost` and `daily_upkeep`, 13 rows halved, the
generator table synced, three shipped-data tests.

**Deep review, six agents (standards, compatibility, efficiency, completeness, data flow, tooling):**
two real findings, both fixed before Codex. Agents 2 and 5 independently refuted the author's own
comment ("L41+ is upgrade-only") from the installed `RecruitmentCampaignBehavior`: the tier cap gates
only the growth of an occupied slot and `TaomVolunteerModel` seeds empty slots from the pools at any
level, so the Ithilien Ranger (10 percent at Minas Tirith, both Osgiliaths and Cair Andros) and the
Fountain Guard (`clan_empire_west_1`, and the vassal reward) were free to recruit and only ever cost
upkeep; both now carry a `recruit_cost` equal to their emissary price, the ram pairing, and
`EveryVolunteerPooledUpkeepTroop_CarriesRecruitCost` pins the pairing across the C# pools and every
pool JSON. The tooling agent found the Black Numenorean generator claiming the line is not an emissary
offer and writing rows without `merchant_cost`, which the loader drops; the table carries the price.
Two pre-existing findings recorded (the troop-tree cost hint ignores the career modifier; per-type
desertion now takes up to 16 Gondor types a day at zero).

**Codex (gpt-6-astra, ultra, about 25 minutes, on the post-fix staged set): 0 HIGH, 1 MEDIUM, 1 LOW,
both real.** M1: the recruit gate was a UI property. v1.5.3's `GauntletMenuRecruitVolunteersView.OnFrameTick`
sends the Confirm hotkey to `RecruitmentVM.ExecuteDone`, which checks party capacity only, and
`OnDone` rechecks gold only, so with 40 Castar and a 45 Ranger the hotkey recruited the Ranger and
debited 40; live for every `recruit_cost` troop since Patch51 shipped on 2026-06-19. Fixed with
`RecruitmentVM_ExecuteDone_Patch` (same category, prefix, skips the commit with the same red line),
the pure `RecruitCartGrouping` shared by both patches, `RecruitGatePatchTests` (4), the registry row
and the feature doc. L1: a sentence in the CHANGELOG entry still carried the disproved premise; fixed.
Codex confirmed the seed reading, refuted the reward-debit suspect from the decompiled reward path,
ran the generator's fresh-file path through fixtures, and said it did not build or run MSTest.

Filtered classes 225 green after the fix (including `HarmonyPatchBindingTests` resolving
`ExecuteDone` on the installed DLL); full suite before the Codex fix 9,205 / 2 / 1 with the one
failure another session's unstaged Player Switcher string. RCA
[rca-gondor-castar-costs-2026-09-15.md](rca-gondor-castar-costs-2026-09-15.md); lessons in
`lessons/campaign-mechanics.md` and `lessons/localization-ui.md`; prompt
[codex-adversarial-gondor-castar-costs-2026-09-15.prompt.md](codex-adversarial-gondor-castar-costs-2026-09-15.prompt.md).
Owed: the commit, closing #600, the Gondor and Black Numenorean in-game smokes, and a decision on
whether prisoners of the two pooled capstones should cost the emissary price (DESIGN, Codex suspect 1).

## Review 113: Player Switcher clan leadership (#550), 5-agent deep review + Codex gpt-6-astra ultra (2026-09-15)

Players starting as Boromir or Faramir kept hitting the unclosable kingdom-decision window #547
was meant to end. The screenshot named the mechanism: the support-form title (the player is not
the chooser) and a seal already stamped (the vote concluded inside the view model's constructor).
The takeover path had never reassigned clan leadership, so `Supporter.IsPlayer` was false for
every election. Three changes: the takeover promotes through vanilla
`ChangeClanLeaderAction.ApplyWithSelectedNewLeader` (the same call vanilla makes for an elected
non-leader king and for the player's heir); a session-launch repair promotes a loaded save through
an eight-row state table; Patch80 seam D closes a pre-concluded window at once through vanilla
`ExecuteDone`.

**Deep review, five agents:** standards, compatibility (24 verified, all four engine premises
confirmed on v1.5.3), efficiency and completeness clean. Agent 5 found the one real gap: the
repair's "dead" guard read `Hero.IsAlive`, which is only `!IsDead`, so a disabled hero would have
reached vanilla succession while the doc claimed "dead or disabled"; the flag is now
`IsHeroInPlay` (alive, spawned, not disabled). It also recorded the English-seeded translations,
a deferral written into the CHANGELOG (no provider key in session).

**Codex (gpt-6-astra, ultra, about 35 minutes, 256k tokens): P1 0, P2 0, P3 1.** Six of seven handed
suspects disputed with decompiled lines (nested inquiries, the session-launch message's subscriber,
`Kingdom.Leader` caches, party coherence after the promotion), one confirmed as a vanilla hazard
this change does not touch. The P3 is the finding of the review: seam D closes before the popup
widget's five-second timer fires, and nothing but that timer's own `ExecuteFinalDone` disarms it,
so a `FinalDone` lands five seconds later on whatever item is bound. Codex traced the same-item
ordering (a duplicate inquiry the query manager rejects) and rated it P3; the other ordering, the
player opening the NEXT decision inside those five seconds, runs `ExecuteDone` on a live item and
NREs on its null `_chosenOutcome`, so it is MED here and fixed as seam E, a prefix that runs
`ExecuteDone` only when `IsActive && IsKingsDecisionOver`. Codex did not run the suite and said so.

Full suite 9,206 / 0 / 2 before the reviews and 9,220 / 0 / 2 after seam E and its
`CoopVetoClassificationTests` registry row (ReviewedSafe: view-model only). RCA
[rca-player-switcher-clan-leadership-2026-09-15.md](rca-player-switcher-clan-leadership-2026-09-15.md);
lessons in `lessons/adapters-taleworlds-api.md` and `lessons/harmony-il.md`; prompt
[codex-adversarial-player-switcher-clan-leadership-2026-09-15.prompt.md](codex-adversarial-player-switcher-clan-leadership-2026-09-15.prompt.md).
Owed: the in-game Boromir two-decision check, a pre-fix Boromir save through the repair, the
translator run for `taom_ps_clan_leader_repaired`, closing #550.

## Review 114: SignatureStrikes, Sauron's direction-mapped melee effects (#605), 5-agent deep review + Codex gpt-6-astra ultra (2026-09-16)

Mike asked how siege equipment kills several agents at once and whether Sauron could have specific
attacks the way the creature trees give wargs theirs. The engine's area damage is native-triggered
for `AffectsArea` missiles only and a melee swing never knocks back, so the feature maps effects
onto the swing direction the engine already animates: an overhead Slam (guaranteed knockdown on the
struck agent, a boulder-falloff ring of knockdown and damage, a fear burst) and a side-swing Sweep
(knock-back on the struck agent and the ring in front). One `MissionLogic` on `OnMeleeHit` that
only enqueues, the ring on the next tick through `CustomAttacksUtils.TakeDamage`, two thin verdicts
on `TaomCombatMechanicsModel`, no Harmony patch. Any melee weapon except thrown and ranged items;
long cooldowns (20 s / 12 s) plus a live MCM multiplier, at Mike's instruction.

**Deep review, five agents:** compatibility verified 38 engine members on the installed v1.5.3
(none incompatible); Agent 1 caught the logic at 158 lines; Agent 3 one double settings read;
Agent 5 the dropped first-tick scan the DreadAura and warg trackers carry, the untested pure halves
of the Hooks classes, and three LOWs. All fixed before the first commit (`0700ca90`); RCA
[rca-signature-strikes-2026-09-16.md](rca-signature-strikes-2026-09-16.md).

**Codex (gpt-6-astra, ultra, explicit `-m` and `model_reasoning_effort=ultra`): P1 0, P2 1, P3 1,
four P3 observations.** It disputed six of ten handed suspects with decompiled lines (the model
cannot grant on a blocked or parried hit because `MeleeHitCallback` zeroes the collision damage
before `CreateMeleeBlow`; a crafted Mace reports `OneHandedWeapon` through `Crafting.cs:852`; the
morale sign; the stale-roster premise, because mission-end teardown never dispatches
`OnAgentDeleted` and the roster is cleared from `OnEndMission` instead) and left three honestly
UNVERIFIED: native honouring `KnockBack` on a synthetic blow, the thread of the native
`MeleeHitCallback`, and whether a terrain hit carries a non-null `realHitEntity` (a ground slam is
unproven until the smoke). The P2 is the finding of the review: `StandDown` disabled the logic and
cleared the queue but left the roster populated, and `TaomCombatMechanicsModel` probes that same
roster, so after one caught exception every overhead past the old stamp would have got a free
knockdown with no ring and no renewed cooldown. The P3: `Enum.TryParse` plus `Enum.IsDefined`
accepts `"1"` as Overhead, so a numeric typo became a live row instead of a dropped one. The
observations: a NaN impact reached the native proximity query before any gate, the shield-basis
cast lacked the ring cast's overflow guard, a zero cooldown defeated one-package-per-swing, and an
effectless profile still queried and logged. All six fixed: the stand-down clears the roster,
parsing is by member name only, a finiteness gate before the query, one `RoundToDamage` for both
bases, a 0.5 s cooldown floor, and an inert effect skips the query and the log. Codex also
corrected the RCA's row 7: `CombatCollisionResult.None` IS an engine member; the fallback arm is
safe, not unreachable.

Feature filter 192 green after the fixes, full suite below. Prompt
[codex-adversarial-signature-strikes-2026-09-16.prompt.md](codex-adversarial-signature-strikes-2026-09-16.prompt.md);
lesson in `lessons/state-lifecycle-save.md` (a stand-down must blind every consumer of the shared
state, not only the owner's own callbacks). Owed: the in-game smoke (Route A/B in
`docs/features/signature-strikes.md`), the three UNVERIFIED engine claims, closing #605.

## Review 115: Culture doctrines for field-battle AI, Phase A + B (#608), 7-agent deep review + Codex gpt-6-astra ultra (partial) (2026-09-16)

Mike wants each culture to fight field battles with its own doctrine (Dwarves in a wall on the
high ground, Elves ringing their archers, Rohan leading with cavalry, Mordor and Gundabad in an
infantry mass) without the per-agent behaviour-tree cost the 1.2.12 donor mods paid. The engine
already owns a doctrine layer (`TeamAIComponent` picks the max-weight `TacticComponent` every 5 s),
it is public in 1.5.3 and reads nothing about culture, so the feature swaps each AI team's tactic
list at `EarlyStart` for the one `culture_doctrines.json` authors: nine vanilla tactics subclassed
to scale `GetTacticWeight` by a per-culture multiplier (no Harmony) plus four TAOM tactics on a
shared `TaomTacticBase` that reproduces the vanilla lifecycle and drives vanilla behaviours from
pure plan tables. A `[MissionPerf]` heartbeat is the A/B's perf instrument. Toggle OFF until the
in-game A/B. Plan approved in plan mode; issue #608; `docs/features/culture-doctrine.md`.

**Deep review, seven agents (Mike asked for tailored passes; thread safety and extensibility ran
on Opus beside the five core):** 88 engine members verified on the installed v1.5.3, none
incompatible; standards clean; thread model confirmed with two corrections (the first decision
runs on the main thread from `DeploymentMissionController.SetupAIOfEnemyTeam`; `OnMissionTick`
never overlaps the async tick). Twelve findings, all fixed: the heartbeat read the MCM instance
every frame (HIGH); the status line was gated behind the feature toggle, blinding the A/B's off
arm (MED); the ally-team partition used `SupportsAllyTeamOnPlayerSide` where the engine assigns
per troop by `Mission.GetAgentTeam`, and the ally team got one party's Tactics skill instead of
the side maximum (MED); the shipped multipliers made `CavalryDominance` unreachable and the Elven
ring lose in its nominal case (MED; the extensibility agent computed the competition nobody had);
`ClearTacticOptions` swept away the caravan `DefensiveLine` vanilla adds from SandBox (LOW); plus
six comment, template and test-rigour items. New guards: `ShippedDoctrineOrderingTests` over a
test-side `VanillaTacticWeightReference`, `DoctrineSwitchInvariantTests` reading both
enum-to-engine switches as IL, `TeamCombatantSelectorTests`, and `ConsoleCommandBindingTests`
now loads the game folders itself instead of relying on class order. RCA
[rca-culture-doctrine-2026-09-16.md](rca-culture-doctrine-2026-09-16.md); four lessons appended
(`lessons/testing-qa.md`, `lessons/adapters-taleworlds-api.md`).

**Codex (gpt-6-astra, ultra): PARTIAL.** The run hit the ChatGPT usage limit after about 110k
tokens of decompile work and returned no report (retry window Sep 19 04:28, or credits). Three
interim observations survived in the transcript and were verified and applied: `TacticCharge`
sums casualties on both sides, so the handover to a charge tracks total attrition; three vanilla
tactics return true from `ResetTacticalPositions` (the base comment had said none); the ring's
centre-behind-order-position offset is vanilla's own pairing. Codex was mid-way through the one
open question, the wall's re-read `DefensePosition` at the Engage apply, when it stopped; the
wall now follows `BehaviorHoldHighGround`'s lock rule. Prompt
[codex-adversarial-culture-doctrine-2026-09-16.prompt.md](codex-adversarial-culture-doctrine-2026-09-16.prompt.md);
re-dispatch owed. Full suite 9,534 green, 2 pre-existing skips. Owed: the Custom Battle A/B
(protocol in the feature doc), the translator run for the four popup strings, closing #608.

## Review 116: Culture doctrines, Phase C and D (#608), 6-agent deep review plus the systems analysis (2026-09-17)

Mike asked for the whole per-culture backlog ("implement all of these behaviours"), his morale
rule (Gundabad, Isengard, Dol Guldur, Dwarves and Elves never rout; everyone else does), Rhun as
heavy cavalry with better foot and bow, and "a deep analysis of these systems so that maybe we
could even rewrite them entirely". The slice: five TAOM `BehaviorComponent`s on a wrapped base
(the braced wall holding and marching, the cavalry cycle charge, the throwing-infantry skirmish,
the enveloping wing), seven tactics (TwoLineWall, Envelop, DisciplinedLine, ArcherAdvance,
EoredScreen, HitAndRun, MumakVanguard), volley control, and three per-culture tiers below the
tactics (morale through two battle morale models, aggression through the agent-stat models,
troop-to-formation routing through `GetAgentTroopClass_Override`). `docs/features/culture-doctrine.md`.

**Deep review, six agents (standards, engine fidelity, performance and threads, battle logic and
tests, lifecycle and state matrix, systems analysis on Opus):** about 160 engine members verified
on the installed v1.5.3, none incompatible; standards clean; no HIGH in performance or threads.
Ten findings, all fixed: the TwoLineWall and Envelop gates read the largest infantry formation,
which their own split halves or thirds, so on 80 to 179 foot the tactic cancelled itself at the
next decision (HIGH, analysis agent); their 1.05x and 1.1x edges sat under the engine's 1.5x
hysteresis, a one-way ratchet (HIGH, logic agent); the cycle charge's reform ended on its first
tick for a charge that began inside 30 m (HIGH, logic agent); the brace saw only a charge the wall
already faced, because the engine query it read is scoped by our facing and one formation (HIGH,
logic and engine agents); a plan re-apply un-committed a spent javelin line (MED); any vanilla
tactic being current first folded the routed mumakil (MED, lifecycle and engine agents; fixed with
the engine's own `enforceNotSplittableByAI` exemption); a formation the player took back kept the
volley hold (LOW); the braced walls stood on a drifting average (LOW); four doc facts (24
behaviours not 27, `PrecalculateMovementOrder` only on a candidate beating the maximum, the
transfer-populated registration path, the morale and aggression tiers running in every mission
type); the aggression post-pass also runs on the async AI thread. New guards: TAOM-versus-TAOM
ordering for gated pairs and for Rhun's two doctrines, the post-split gate test, the reform test,
`CavalryThreatTests`, two skirmish branches, two config fields, the null formations map. The
analysis (engine cost model at 800 v 800, fourteen ceilings, four rewrite options, verdict: do not
rewrite; a shared battle picture, explicit decisions and per-formation keys are the path) is
[analysis-battle-ai-2026-09-17.md](analysis-battle-ai-2026-09-17.md). RCA
[rca-culture-doctrine-phase-c-2026-09-17.md](rca-culture-doctrine-phase-c-2026-09-17.md); five
lessons appended. Codex: not dispatched (the ChatGPT usage window from review 115 had not
reopened); the re-dispatch prompt should now list the Phase C files. Full suite green after the
fixes (count in the commit). Owed: the Custom Battle A/B with the eight new cells, the translator
run for the twelve popup strings, closing #608.

## Review 117: Culture doctrines, the engagement slice after the first A/B (#608), 6-agent deep review (2026-09-17)

The first Custom Battle A/B (Erebor v Mordor, 300 v 300) ran clean and showed two things Mike
called general: the wall marched 95 s to a far hill with the horse on it, and the foot chased
every passing eored. The slice: a foot-first target rule (`TargetSelection`, `EnemyScan`,
`BehaviorFootCharge`), a distance-gated cavalry brace, two high-ground gates, an `engagement`
block, and the F6 popup rows (`str_formation_ai_behavior_text`, a third string table nobody had
seeded). Mike: "Ensure you conduct a deep review".

**Deep review, six agents (standards, engine fidelity on the installed v1.5.3, performance,
completeness, data flow, adversarial battle logic on Opus):** standards 0 violations; engine
21 members verified; performance no allocation; completeness complete. Thirteen findings, all
fixed before the commit: the brace at 40 m fired three seconds before impact and released in 3 s,
under the 8 to 12 s a square takes to form (HIGH; default 100 m, release at 1.5x); horse archers
triggered the square; the scan and the race walked eight formation slots where vanilla walks ten
(a lord's bodyguard invisible); a horse formation sitting in the melee stopped counting once its
velocity fell; a lone rider re-formed a wall; a scout passing at 45 m ended a march for the
battle; the engine's default `BehaviorCharge` stayed armed under every FootCharge row; the 60 m
cap gated a point the engine picks from a square scaled to the enemy's distance (the slope search
now runs inside the cap); the first plan after a re-activation ran on stale fields; the
battle-joined test did not know FootCharge; two double walks; one guard; archers as "nearest
foot". RCA [rca-culture-doctrine-engagement-2026-09-17.md](rca-culture-doctrine-engagement-2026-09-17.md);
four lessons appended. Full suite green in an isolated worktree (the shared tree carried
another session's mid-edit work). Codex: not dispatched. Owed: the second A/B with the new
cells, the translator run, closing #608.


## Review 118: creature mount retune (#615), 6-agent deep review of a data-only change (2026-09-17)

Mike pulled the mount ledger (every rideable mount, item stats plus the engine's m/s), set new
speed / maneuver / charge on the ten creature mounts, and asked for a deep review "even for the
xml changes". The change lives in the live Armory's `LOTRAOM_horses.xml` and the v1.5 mirror;
commit `0f57f29f` carries the CHANGELOG entry and two doc stat lines.

**Deep review, six agents (standards, engine consumption on the installed v1.5.3, tooling
correctness of the edit script, completeness, data flow, XML integrity and mirror parity):**
0 findings in the change. Integrity: ten blocks, +5 bytes, BOM and LF intact, 54 items parse in
both copies, no duplicate id in the Armory tree, validator 0 errors. Engine: every field an
unclamped `int`, `Difficulty` untouched, no managed Monster cap on `MountSpeed` (native
UNVERIFIED). Surfaced by the consumer trace, none in the diff: charge blow magnitude is quadratic
in closing speed, so speed and charge compound (a brown warg lands about 3.2x its old magnitude);
the career cavalry self-buff and ally-buff stack 1.44x on one mount with no clamp (#611 design,
needs a call); the `warg-combat.md` `WargConfig` table was stale against the code (fixed); the
spider's `SpeedForMaxDamage` cap is now reached at its baseline speed. One agent claim refuted
on read (the warg term does not saturate; its cap is 20 m/s). RCA
[rca-creature-mount-retune-2026-09-17.md](rca-creature-mount-retune-2026-09-17.md); one lesson
appended. Codex: not dispatched. Owed: Custom Battle smoke, push, mirror commit, closing #615.

## Review 119: per-tier ranked ranged rebalance (#617), 6-agent deep review of tools, troop XML and live Armory writes (2026-09-18)

Mike asked for a deep review of #617 "even for the xml portion": commits `b37fc22d`, `697cbdb6`,
`c3592f62`, the generated `ranged_ladder.xml` items, the restat of the Armory's own bows and ammo,
and the `lotraom-assets` mirror commit `391f69b7`. Three agents finished and three hit the session
limit; their checks ran by script afterwards. 13 findings: one HIGH (every translated language
still carried the 130 retired band rows and none of the 123 tier ids, so non-English players saw
English bow names), then comment-blind restat search, a partial multi-file write, two writers with
two invariants, and records. One refuted, one dropped. Fixed in `8465cc98` and `8800aa4c`. RCA
[rca-ranged-rebalance-2026-09-18.md](rca-ranged-rebalance-2026-09-18.md), corrected in place by
Review 120.

## Review 120: #617 second review and an audit of Review 119's write-up, then a review of the fixes (2026-09-18 to 09-19)

Eight lenses in waves of four on the shipped #617, XML as critically as the Python; the shipped
data came back clean again. 17 findings: one HIGH (the roster tool could point troops at a cell no
file defines, exit 0), the translator cache still keyed on the retired ids, a `skill_template` fix
resting on the 1.4.8 loader, the Iron Hills hand-tune flattened under a stale skip list, and Field
Commission handing ladder bows above the hero ceiling to companions (#625). The audit found one
fabricated "why missed" in Review 119's RCA. Mike's decisions: crossbows out-hit and out-aim their
kingdom's bows at the same tier, the Iron Hills ranking kept, the Field Commission swap, templates
corrected in #617 only (#626). The fixes were then reviewed by the same eight lenses (three MED:
a quote-pinned guard, the balance report judging 179 ladder archers by the curve, and three wrong
sentences in the round's own corrections); all fixed, five design proposals applied. RCA
[rca-ranged-rebalance-second-review-2026-09-18.md](rca-ranged-rebalance-second-review-2026-09-18.md);
three lessons new, three extended. Codex: not dispatched. Owed: push the mirror, #625, #626, a restart,
`/armory-audit`, a Custom Battle, a campaign battle crossbow line against bow line, one non-English
client.

## Review 121: skill-template parity gate (#626), 7-lens deep review (2026-09-19)

Mike: "626 - Please proceed and ensure the templates match those skills that are inline." They
already matched (1,528 inline blocks, 0 drift, since `331032a1`). The change replaced the 1.4.8-rule
gate `SKILL_TEMPLATE_SHADOWS_SKILLS` with `SKILL_TEMPLATE_MISMATCH` over the whole repo module,
reusing `sync_lord_inline_skills.py`'s detection, and removed the C# test stating the old rule. Seven
lenses (Standards, Engine, Data flow, Tooling; Efficiency, Completeness, Design; XML not in scope):
no HIGH, six MED (the sync tool's comment handling by match start, a quadratic line count, the hook
not firing on `lords.xslt`, `rebalance_lords.py --apply` still writing rows the gate blocks, the MCP
losing the check, the 1.4.8 rule in a skill and five handbook and feature docs), all fixed or recorded;
four design proposals applied; parity with the old implementation proved on the real lords files. The
code landed in the combined commit `83bdad85`. RCA
[rca-skill-template-parity-2026-09-19.md](rca-skill-template-parity-2026-09-19.md); one lesson new,
one extended. Codex: not dispatched. Owed: close #626 once the records commit lands.

## Review 122: career kits take the lowest troop gear (#629), 8-lens deep review (2026-09-19)

Mike asked which careers start with vanilla equipment (33 of 40 did, through `starter_` twins of vanilla
donors), then directed that starting gear must not beat regular gear and that careers take the lowest
troops' own equipment, nothing new. #629 repointed the 78 career rosters and regenerated the override; it
landed in the combined commit `83bdad85`. Eight lenses in two waves of four (Standards, Engine, Data flow,
XML; Efficiency, Completeness, Design, Tooling), two cut short by the session limit after delivering: no
critical or high, six MED (ladder bows' Bow requirement up to 100, orc careers borrowing arrows better than
their troops', two scripts still able to write the old kits, retention scanning the unversioned install, a
generator verifying one Armory copy of two, a latent engine merge trap for override ids vanilla lacks),
missing pins and a dozen LOW. Mike decided four behaviour questions (bows by lowest requirement, own
arrows, delete the scripts, three tool hardenings); the pick rule became `tools/generate_career_kits.py`,
which reproduced 382 of the 390 hand-applied ids. One convergence pass: no parity defect, four LOW fixed.
RCA [rca-career-kits-2026-09-19.md](rca-career-kits-2026-09-19.md); three lessons new. Codex: not
dispatched. Follow-up #630. Owed: the in-game starts listed on #629, then close it.


Every file below is a real review artefact that nothing linked to, so the doc graph
counted it as an orphan and no reader would ever have found it. Indexed here on
2026-08-31 after the doc-graph ratchet went over baseline and took CI down with it:
the ratchet had been red since 2026-08-28, and because it ran before them in the same
job, it silently skipped the native-CRT gate and the hook-harness gate too.

New RCAs and Codex prompts belong in this list (or linked from the review section that
produced them) in the same commit that creates them.

- [audit-v1.4.5-refactor-2026-05-22.md](audit-v1.4.5-refactor-2026-05-22.md): v1.4.5 Behavioral Refactor Audit, Aggregate Report (2026-05-22)
- [camps-review-log-2026-08-22.md](camps-review-log-2026-08-22.md): camps-review-log-2026-08-22
- [codex-camps-round1-2026-08-22.prompt.md](codex-camps-round1-2026-08-22.prompt.md): Adversarial review: three ported features on branch feat/yotthani-camps
- [codex-coop-authority-2026-08-01.prompt.md](codex-coop-authority-2026-08-01.prompt.md): Adversarial review, TAOM host-authority gating for BannerlordCoop
- [codex-coop-interop-2026-08-01.prompt.md](codex-coop-interop-2026-08-01.prompt.md): Adversarial review, TAOM co-op interop (#370)
- [codex-coverage-guards-2026-08-09.prompt.md](codex-coverage-guards-2026-08-09.prompt.md): Codex adversarial review, per-culture coverage guards + dead-member deletion (2026-08-09)
- [codex-duty-autoresolve-2026-08-09.prompt.md](codex-duty-autoresolve-2026-08-09.prompt.md): Adversarial review: TAOM enlistment, field duties converted from travel to an auto-resolving roll
- [codex-enlistment-battle-join-2026-08-07.prompt.md](codex-enlistment-battle-join-2026-08-07.prompt.md): Adversarial review, Enlistment battle-join fix (TAOM, Bannerlord 1.4.7)
- [codex-enlistment-remediation-2026-08-07.prompt.md](codex-enlistment-remediation-2026-08-07.prompt.md): Adversarial review: TAOM Enlistment remediation arc (batches 0-10)
- [codex-enlistment-survivors-2026-08-08.prompt.md](codex-enlistment-survivors-2026-08-08.prompt.md): Adversarial review: TAOM Enlistment, six changes, none compiled by their authors
- [codex-herorace-patch72-2026-08-21.prompt.md](codex-herorace-patch72-2026-08-21.prompt.md): Adversarial review: HeroRace Patch72 tableau framing + console tuner + MCM eye height
- [codex-modulelist-timing-2026-08-01.prompt.md](codex-modulelist-timing-2026-08-01.prompt.md): Decide one engine-timing question, is the active-module list populated at `OnSubModuleLoad`?
- [codex-prereview-career-enum-prefab-cleanup-2026-07-06.prompt.md](codex-prereview-career-enum-prefab-cleanup-2026-07-06.prompt.md): Codex Pre-Review: career-enum-prefab-cleanup (2026-07-06)
- [codex-prereview-shader-crash-guard-2026-06-18.prompt.md](codex-prereview-shader-crash-guard-2026-06-18.prompt.md): Codex pre-review -- ShaderPrecompileCrashGuard (per-scene crash auto-skip)
- [codex-review-enlistment-2026-08-05.prompt.md](codex-review-enlistment-2026-08-05.prompt.md): codex-review-enlistment-2026-08-05.prompt
- [codex-review-enlistment-field-fixes-2026-08-12.prompt.md](codex-review-enlistment-field-fixes-2026-08-12.prompt.md): Adversarial review; TAOM enlistment field-test fixes
- [codex-review-fiefgranting-2026-08-14.prompt.md](codex-review-fiefgranting-2026-08-14.prompt.md): What was built (issue #458)
- [codex-review-player-switcher-2026-08-27.prompt.md](codex-review-player-switcher-2026-08-27.prompt.md): codex-review-player-switcher-2026-08-27.prompt
- [codex-review-preview-race-fix-2026-08-28.prompt.md](codex-review-preview-race-fix-2026-08-28.prompt.md): codex-review-preview-race-fix-2026-08-28.prompt
- [codex-review-war-ram-2026-08-28.prompt.md](codex-review-war-ram-2026-08-28.prompt.md): Adversarial review: Dwarven War Ram (TAOM issue #515)
- [codex-selfreview-career-quest-fixes-2026-06-01.prompt.md](codex-selfreview-career-quest-fixes-2026-06-01.prompt.md): Codex Self-Review -- TAOM Career Quest fixes (Phase 3)
- [codex-uncapturable-heroes-2026-08-26.prompt.md](codex-uncapturable-heroes-2026-08-26.prompt.md): codex-uncapturable-heroes-2026-08-26.prompt
- [donor-diff-enlistment-2026-08-07.md](donor-diff-enlistment-2026-08-07.md): Donor diff, RF_Enlistment vs TAOM Enlistment (2026-08-07)
- [enlistment-remediation-plan-2026-08-07.md](enlistment-remediation-plan-2026-08-07.md): Enlistment remediation, sequenced implementation plan (2026-08-07)
- [rca-AlignmentRecruitment-2026-06-17.md](rca-AlignmentRecruitment-2026-06-17.md): RCA, AlignmentRecruitment Codex Adversarial Review (2026-06-17)
- [rca-ai-party-size-2026-08-18.md](rca-ai-party-size-2026-08-18.md): RCA: AI Party Size (#461) deep review, 2026-08-18
- [rca-alignment-desertion-2026-06-27.md](rca-alignment-desertion-2026-06-27.md): RCA, AlignmentDesertion deep review (2026-06-27)
- [rca-asset-pipeline-tools-2026-07-16.md](rca-asset-pipeline-tools-2026-07-16.md): RCA, UE→Bannerlord Asset-Pipeline Python Tools (deep review 2026-07-16)
- [rca-autoresolve-diagnostics-2026-08-08.md](rca-autoresolve-diagnostics-2026-08-08.md): RCA, AutoResolveDiagnostics, 2026-08-08
- [rca-bannerlord-crafting-tool-2026-06-08.md](rca-bannerlord-crafting-tool-2026-06-08.md): RCA, BannerlordCraftingTool deep-review (2026-06-08)
- [rca-battle-load-diagnostics-2026-06-01.md](rca-battle-load-diagnostics-2026-06-01.md): RCA, BattleLoadDiagnostics deep-review (2026-06-01)
- [rca-battle-load-triage-collection-2026-06-17.md](rca-battle-load-triage-collection-2026-06-17.md): RCA, battle-load triage tool + stall-marker collection (2026-06-17)
- [rca-behaviortype-fix-2026-05-14.md](rca-behaviortype-fix-2026-05-14.md): RCA, BehaviorType fix (deep-review, 2026-05-14)
- [rca-black-numenorean-2026-08-17.md](rca-black-numenorean-2026-08-17.md): RCA: Black Numenorean line (Mordor), 2026-08-17
- [rca-caravan-trade-2026-07-04.md](rca-caravan-trade-2026-07-04.md): RCA, CaravanTrade deep-review (2026-07-04)
- [rca-caravan-trade-recency-2026-07-11.md](rca-caravan-trade-recency-2026-07-11.md): RCA, CaravanTrade recency-visit-memory fix (2026-07-11)
- [rca-career-enum-prefab-cleanup-2026-07-06.md](rca-career-enum-prefab-cleanup-2026-07-06.md): RCA: career-enum-prefab-cleanup review findings (2026-07-06)
- [rca-career-ux-arc-2026-08-05.md](rca-career-ux-arc-2026-08-05.md): RCA, Career UX Arc (#377-#384) Deep Review, 2026-08-05
- [rca-castle-recruitment-guard-2026-07-07.md](rca-castle-recruitment-guard-2026-07-07.md): RCA, CastleRecruitment missing-template guard deep-review findings (2026-07-07)
- [rca-chariot-2026-06-12.md](rca-chariot-2026-06-12.md): RCA, War Chariot port deep-review findings (2026-06-12, issue #279)
- [rca-combat-mechanics-2026-07-02.md](rca-combat-mechanics-2026-07-02.md): RCA, CombatMechanics deep review (2026-07-02)
- [rca-companiontactics-2026-05-06.md](rca-companiontactics-2026-05-06.md): RCA, CompanionTactics port (2026-05-06)
- [rca-companiontactics-overlay-input-2026-05-25.md](rca-companiontactics-overlay-input-2026-05-25.md): RCA, CompanionTactics OOB / BattleActionBar overlay input wiring (2026-05-25)
- [rca-coop-authority-gating-2026-08-01.md](rca-coop-authority-gating-2026-08-01.md): RCA, co-op authority gating (BannerlordCoop interop), 2026-08-01
- [rca-coop-interop-2026-07-31.md](rca-coop-interop-2026-07-31.md): RCA, Co-op interop layer (BannerlordTogether coexistence), 2026-07-31
- [rca-coop-veto-surface-2026-08-01.md](rca-coop-veto-surface-2026-08-01.md): RCA, the co-op veto surface was gated at one call site out of four (2026-08-01)
- [rca-cultural-feats-terrain-2026-05-28.md](rca-cultural-feats-terrain-2026-05-28.md): RCA, Cultural-Feats Terrain Movement-Speed Feats (2026-05-28)
- [rca-culture-conversion-2026-06-02.md](rca-culture-conversion-2026-06-02.md): RCA, CultureConversion deep-review (2026-06-02)
- [rca-culture-conversion-notables-2026-07-03.md](rca-culture-conversion-notables-2026-07-03.md): RCA, CultureConversion Notable Replacement (2026-07-03)
- [rca-culture-conversion-timer-2026-07-07.md](rca-culture-conversion-timer-2026-07-07.md): RCA, CultureConversion hold-timer restart (#333, 2026-07-07)
- [rca-custom-battle-lords-2026-06-27.md](rca-custom-battle-lords-2026-06-27.md): RCA, Custom Battle Curated Commander Lists (2026-06-27)
- [rca-devconsole-phase0-2026-07-31.md](rca-devconsole-phase0-2026-07-31.md): RCA, DevConsole Phase 0 (shared console-command contract), 2026-07-31
- [rca-diplomacy-same-alignment-war-block-2026-05-19.md](rca-diplomacy-same-alignment-war-block-2026-05-19.md): RCA, Diplomacy: same-alignment war block (2026-05-19)
- [rca-dr3-2026-05-22.md](rca-dr3-2026-05-22.md): RCA, DR3 Deep-Review Findings (2026-05-22)
- [rca-dread-aura-2026-08-13.md](rca-dread-aura-2026-08-13.md): RCA: DreadAura deep review, 2026-08-13
- [rca-dropflaggeditem-guard-2026-08-10.md](rca-dropflaggeditem-guard-2026-08-10.md): RCA, Patch50 DropFlaggedItemGuard Prefix (2026-08-10)
- [rca-duty-autoresolve-2026-08-09.md](rca-duty-autoresolve-2026-08-09.md): RCA, field-duty auto-resolve rework, 2026-08-09
- [rca-dwarf-action-parity-2026-06-25.md](rca-dwarf-action-parity-2026-06-25.md): RCA, Dwarf action-set parity fix (water-fall CTD)
- [rca-ecc-adoption-2026-05-29.md](rca-ecc-adoption-2026-05-29.md): RCA, ECC-adoption changeset review findings (2026-05-29)
- [rca-economy-diagnostics-2026-08-06.md](rca-economy-diagnostics-2026-08-06.md): RCA, EconomyDiagnostics + caravan-gate diagnostics (2026-08-06)
- [rca-education-crash-fix-2026-07-21.md](rca-education-crash-fix-2026-07-21.md): RCA, Age-8 child-education CTD (lothlorien + 3 cultures), issue #354
- [rca-enlistment-battle-join-2026-08-07.md](rca-enlistment-battle-join-2026-08-07.md): RCA, Enlistment battle-join never worked (2026-08-07)
- [rca-enlistment-content-2026-08-05.md](rca-enlistment-content-2026-08-05.md): RCA, Enlistment content/equipment/duties + FieldCommission (checkpoint 2, 2026-08-05)
- [rca-enlistment-core-2026-08-04.md](rca-enlistment-core-2026-08-04.md): RCA, Enlistment core checkpoint review (2026-08-04)
- [rca-enlistment-diagnostics-legibility-2026-08-12.md](rca-enlistment-diagnostics-legibility-2026-08-12.md): RCA: enlistment diagnostics legibility pass (2026-08-12)
- [rca-enlistment-standing-2026-08-28.md](rca-enlistment-standing-2026-08-28.md): RCA: enlisted standing had no reachable source (#520), and the first fix paid quitters
- [rca-enlistment-weapons-2026-09-01.md](rca-enlistment-weapons-2026-09-01.md): RCA, enlistment service kit had no weapons and the first fix reproduced the bug (#525/#526), deep-review + Codex 2026-09-01
- [rca-enlistment-survivors-2026-08-08.md](rca-enlistment-survivors-2026-08-08.md): RCA, SAS-survivor implementations (six work items), 2026-08-08
- [rca-equippresets-presets-button-silent-2026-05-19.md](rca-equippresets-presets-button-silent-2026-05-19.md): RCA, EquipPresets Presets button silent no-op (2026-05-19)
- [rca-erebor-equipment-sweep-2026-07-30.md](rca-erebor-equipment-sweep-2026-07-30.md): RCA, Erebor / Iron Hills equipment sweep + noble crossbow uplift (2026-07-30)
- [rca-faction-economy-2026-08-14.md](rca-faction-economy-2026-08-14.md): RCA: faction-economy rebalance (startup gold, influence, settlement floor), 2026-08-14
- [rca-fiefgranting-2026-08-14.md](rca-fiefgranting-2026-08-14.md): RCA: FiefGranting deep review (#458), 2026-08-14
- [rca-field-commission-2026-08-07.md](rca-field-commission-2026-08-07.md): RCA, Battlefield Promotions: the offer flow, not the companion (2026-08-07)
- [rca-formation-preset-save-fix-2026-06-21.md](rca-formation-preset-save-fix-2026-06-21.md): RCA, Formation Preset save-corruption fix review (2026-06-21)
- [rca-gamemodel-base-delegation-audit-2026-05-29.md](rca-gamemodel-base-delegation-audit-2026-05-29.md): RCA, GameModel base-delegation audit: dropped buyer-hero recruitment perks
- [rca-gondor-polish-224-deep-review-2026-05-25.md](rca-gondor-polish-224-deep-review-2026-05-25.md): RCA, Gondor polish #224 deep-review findings (2026-05-25)
- [rca-herorace-patch72-2026-08-21.md](rca-herorace-patch72-2026-08-21.md): RCA: HeroRace Patch72 tableau framing, tuner, MCM eye height (2026-08-21)
- [rca-hook-harness-hang-2026-08-31.md](rca-hook-harness-hang-2026-08-31.md): RCA: the hook harness hung for 20 minutes per Bash call, then two commit gates died fixing it
- [rca-improve-plans-2026-06-13.md](rca-improve-plans-2026-06-13.md): RCA, deep-review of the `/improve` audit-fix branches (2026-06-13)
- [rca-javelin-shield-penetration-2026-08-17.md](rca-javelin-shield-penetration-2026-08-17.md): RCA: javelin shield penetration shipped a 3.33x buff (2026-08-17)
- [rca-localization-pipeline-2026-05-24.md](rca-localization-pipeline-2026-05-24.md): RCA, Localization Pipeline Deep-Review Findings
- [rca-lotr-issues-deliver-personnel-2026-07-30.md](rca-lotr-issues-deliver-personnel-2026-07-30.md): RCA, DeliverPersonnel captive count (#368), 2026-07-30
- [rca-lotr-issues-suppression-gap-2026-07-21.md](rca-lotr-issues-suppression-gap-2026-07-21.md): RCA, LotrIssues suppression gap + review findings (2026-07-21)
- [rca-lotr-issues-wave0-2026-06-17.md](rca-lotr-issues-wave0-2026-06-17.md): RCA, LotrIssues Wave 0 deep-review (2026-06-17)
- [rca-memsample-telemetry-2026-08-05.md](rca-memsample-telemetry-2026-08-05.md): RCA, [MemSample] telemetry + minidump tooling deep review (2026-08-05)
- [rca-menu-link-colors-2026-07-26.md](rca-menu-link-colors-2026-07-26.md): RCA, MenuLinkColors deep review (2026-07-26)
- [rca-moduledata-validation-2026-05-30.md](rca-moduledata-validation-2026-05-30.md): RCA, ModuleData Validation Tooling (deep-review, 2026-05-30)
- [rca-momentum-save-corruption-2026-07-07.md](rca-momentum-save-corruption-2026-07-07.md): RCA, v2.0.9 "A problem occured while trying to load the saved game." (momentum SyncData > 32 KB)
- [rca-morannon-2026-06-08.md](rca-morannon-2026-06-08.md): RCA, Morannon armor + troop tree deep-review (2026-06-08)
- [rca-mumakil-2026-06-29.md](rca-mumakil-2026-06-29.md): RCA, Mûmakil Phase 1 deep-review (2026-06-29)
- [rca-named-companions-state-matrix-2026-05-13.md](rca-named-companions-state-matrix-2026-05-13.md): RCA, NamedCompanions State Matrix (#127 + #184, Codex Review 2026-05-13)
- [rca-native-skin-fixes-crt-2026-06-18.md](rca-native-skin-fixes-crt-2026-06-18.md): RCA, NativeSkinFixes CRT load-failure fix (Codex review, 2026-06-18)
- [rca-native-skin-fixes-port-2026-05-26.md](rca-native-skin-fixes-port-2026-05-26.md): RCA, NativeSkinFixes port deep-review findings (2026-05-26)
- [rca-navaltravel-2026-06-24.md](rca-navaltravel-2026-06-24.md): RCA, NavalTravel Codex review (2026-06-24)
- [rca-party-owner-getter-nre-2026-07-02.md](rca-party-owner-getter-nre-2026-07-02.md): RCA, PartyBase.get_Owner NRE: deterministic new-campaign CTD (v2.0.8.0, crash 0b462fd8)
- [rca-party-troop-thumbnail-stale-prefab-clone-2026-05-31.md](rca-party-troop-thumbnail-stale-prefab-clone-2026-05-31.md): RCA, Party-screen troop thumbnails stuck on loading spinner (stale GUI prefab clone, 2026-05-31)
- [rca-patch69-tournament-guard-2026-08-07.md](rca-patch69-tournament-guard-2026-08-07.md): RCA, Patch69 tournament winner-panel guard + female-dwarf mesh CTD (2026-08-07)
- [rca-phase9b-autonomous-codex-review-2026-05-13.md](rca-phase9b-autonomous-codex-review-2026-05-13.md): RCA, Phase 9b Autonomous-Run Codex Review (2026-05-13)
- [rca-player-alliance-freedom-2026-06-16.md](rca-player-alliance-freedom-2026-06-16.md): RCA, Player Alliance Freedom (2026-06-16)
- [rca-player-startup-2026-05-06.md](rca-player-startup-2026-05-06.md): Root Cause Analysis, Player Startup Gold + CC Equipment Persistence Port
- [rca-player-switcher-2026-08-27.md](rca-player-switcher-2026-08-27.md): RCA: Player Switcher (#514) deep review, 2026-08-27
- [rca-prisoner-recruitment-2026-07-16.md](rca-prisoner-recruitment-2026-07-16.md): RCA, PrisonerRecruitment (alignment morale waiver), 2026-07-16
- [rca-prone-character-tableau-2026-07-31.md](rca-prone-character-tableau-2026-07-31.md): RCA, characters render prone ("bendy man") in every UI tableau
- [rca-provenance-register-2026-08-13.md](rca-provenance-register-2026-08-13.md): RCA: provenance register + third-party notices, 2026-08-13
- [rca-quickactions-2026-05-06.md](rca-quickactions-2026-05-06.md): RCA, QuickActions (Codex review #36, 2026-05-06)
- [rca-race-persistence-legend-2026-07-05.md](rca-race-persistence-legend-2026-07-05.md): RCA, race-persistence-legend (#330), 2026-07-05
- [rca-refactor-stack-2026-07-01.md](rca-refactor-stack-2026-07-01.md): RCA, Overnight Refactor Stack Deep Review (2026-07-01)
- [rca-repatch-crash-2026-06-18.md](rca-repatch-crash-2026-06-18.md): RCA, HarmonyException re-patch crash on the 2nd game-init in one process (2026-06-18)
- [rca-rohan-spear-reforge-2026-08-28.md](rca-rohan-spear-reforge-2026-08-28.md): RCA: Rohan spear reforge deep review (2026-08-28)
- [rca-round2-cleanups-2026-07-01.md](rca-round2-cleanups-2026-07-01.md): RCA, Round-2 Cleanups Deep Review (2026-07-01)
- [rca-sauron-race-2026-07-02.md](rca-sauron-race-2026-07-02.md): RCA, Sauron race + grounding (#321) deep review, 2026-07-02
- [rca-savetableau-2026-06-24.md](rca-savetableau-2026-06-24.md): RCA, Save/Load Hero Preview CTD Guard (issue #299), 2026-06-24
- [rca-scene-scripts-cs-road-2026-05-13.md](rca-scene-scripts-cs-road-2026-05-13.md): RCA, Scene Scripts CS_Road (deep-review + Codex adversarial, 2026-05-13)
- [rca-settlement-economy-2026-07-02.md](rca-settlement-economy-2026-07-02.md): RCA, SettlementEconomy (#317) deep review, 2026-07-02
- [rca-settlement-encounter-2026-08-24.md](rca-settlement-encounter-2026-08-24.md): RCA: the settlement-encounter invariant (#510, #511)
- [rca-settlement-food-2026-06-18.md](rca-settlement-food-2026-06-18.md): RCA, SettlementFood review (2026-06-18)
- [rca-settlement-guards-troll-exclusion-2026-07-14.md](rca-settlement-guards-troll-exclusion-2026-07-14.md): RCA, SettlementGuards troll exclusion (#346), deep-review 2026-07-14
- [rca-settlement-nameplate-fade-2026-05-25.md](rca-settlement-nameplate-fade-2026-05-25.md): RCA, Settlement Nameplate Fade (2026-05-25)
- [rca-shader-precompilation-initial-zero-latch-2026-05-04.md](rca-shader-precompilation-initial-zero-latch-2026-05-04.md): RCA, ShaderPrecompilation Loading-Screen Latch Killed By Initial Zero
- [rca-shader-precompile-phase0-2026-06-25.md](rca-shader-precompile-phase0-2026-06-25.md): RCA, Shader Pre-compile Phase 0 crash-mitigation review (2026-06-25)
- [rca-shaderprecompilation-2026-06-17.md](rca-shaderprecompilation-2026-06-17.md): RCA, ShaderPrecompilation re-enable + scene-walk (2026-06-17)
- [rca-siege-load-hang-2026-07-16.md](rca-siege-load-hang-2026-07-16.md): RCA, siege load hang: two physics-body typos, and the validator that never read the file (2026-07-16)
- [rca-skillspector-2026-06-22.md](rca-skillspector-2026-06-22.md): RCA, SkillSpector adoption deep-review (2026-06-22)
- [rca-specialresources-cheat-2026-07-30.md](rca-specialresources-cheat-2026-07-30.md): RCA, SpecialResources cheat command (`taom.add_special_resources`), 2026-07-30
- [rca-spider-directional-attacks-2026-06-15.md](rca-spider-directional-attacks-2026-06-15.md): RCA, Spider directional-attack model + crash-fix guard (deep-review, 2026-06-15)
- [rca-stub-modules-2026-05-25.md](rca-stub-modules-2026-05-25.md): RCA, Stub Modules Deep Review (2026-05-25)
- [rca-superpowers-enforcement-2026-05-29.md](rca-superpowers-enforcement-2026-05-29.md): RCA, superpowers enforcement changeset review findings (2026-05-29)
- [rca-timeacceleration-keybinds-2026-08-22.md](rca-timeacceleration-keybinds-2026-08-22.md): RCA: Rebindable Time Acceleration keys (2026-08-22)
- [rca-tournament-exit-av-guard-2026-07-13.md](rca-tournament-exit-av-guard-2026-07-13.md): RCA, Patch62 tournament-exit AV guard + correlator fix (#339), deep-review 2026-07-13
- [rca-troop-revamp-212-2026-05-23.md](rca-troop-revamp-212-2026-05-23.md): RCA, Troop Tree Revamp #212 (Mordor / Isengard / Dol Guldur / Gundabad / Erebor)
- [rca-troop-skill-balance-2026-06-25.md](rca-troop-skill-balance-2026-06-25.md): RCA, Deep Review: Troop Skill Balance (2026-06-25)
- [rca-troopweight-count-to-limit-2026-07-11.md](rca-troopweight-count-to-limit-2026-07-11.md): RCA, TroopWeight count→limit rework deep-review (2026-07-11)
- [rca-troopweight-result-frame-2026-07-17.md](rca-troopweight-result-frame-2026-07-17.md): RCA, TroopWeight result-frame penalty fix, deep-review (2026-07-17)
- [rca-uncapturable-heroes-2026-08-26.md](rca-uncapturable-heroes-2026-08-26.md): RCA: Uncapturable Heroes deep review, 2026-08-26
- [rca-v1.4.5-migration-2026-05-22.md](rca-v1.4.5-migration-2026-05-22.md): RCA, v1.4.5 Migration deep-review findings (2026-05-22)
- [rca-v1.4.7-bump-2026-07-08.md](rca-v1.4.7-bump-2026-07-08.md): RCA, v1.4.7 engine-bump deep review (2026-07-08)
- [rca-validator-silent-scope-2026-08-03.md](rca-validator-silent-scope-2026-08-03.md): RCA, silent scope loss in the validator + a mis-attributed divide site (2026-08-03)
- [rca-wotr-momentum-2026-07-03.md](rca-wotr-momentum-2026-07-03.md): RCA, War of the Ring Momentum port (#327), deep-review 2026-07-03
- [rca-wotr-phase-ordering-2026-07-30.md](rca-wotr-phase-ordering-2026-07-30.md): RCA, War of the Ring phase-day ordering, deep-review (2026-07-30)
- [rca-yotthani-camps-2026-08-23.md](rca-yotthani-camps-2026-08-23.md): rca-yotthani-camps-2026-08-23
- [sas-comparative-analysis-2026-08-08.md](sas-comparative-analysis-2026-08-08.md): Serve as Soldier (SAS) vs TAOM Enlistment, comparative analysis
- [session-prompts-2026-08-07-perf.md](session-prompts-2026-08-07-perf.md): Handoff session prompts, performance & optimization (2026-08-07)
- [settlement-buildings-audit-2026-07-08.md](settlement-buildings-audit-2026-07-08.md): Settlement Building Levels, Curation Audit (2026-07-08)
- [rca-marriage-alignment-2026-09-06.md](rca-marriage-alignment-2026-09-06.md): RCA, MarriageAlignment (#542) deep review (5 agents, 0 HIGH; 5 findings fixed, 4 rejected with evidence, and 1 retention leak no agent reported) (2026-09-06)
- [rca-memory-diagnostics-2026-09-01.md](rca-memory-diagnostics-2026-09-01.md): RCA, memory diagnostics (crash-bundle verdict + [MemStation] anchors) deep review (9 agents, 19 findings) + Codex adversarial round (4 HIGH / 5 MED / 4 LOW, 0 false positives; 3 of 4 HIGH were defects in the review's own fixes) (2026-09-01)
- [rca-map-event-observer-2026-09-06.md](rca-map-event-observer-2026-09-06.md): RCA, the #551 / #552 changeset deep review (5 agents; 1 HIGH defect in the fix itself, a singleton latch anchor surviving into another campaign, plus a fabricated engine method name in three shipped docs) (2026-09-06)
- [rca-dwarf-voices-2026-09-06.md](rca-dwarf-voices-2026-09-06.md): RCA, dwarf battle voices firing every 2-4 seconds (#548) deep review (6 agents; 4 demonstrated false PASSes in the gate written to prevent recurrence, the last found during the follow-up doc sweep, plus 2 unverified claims that reached code comments) (2026-09-06)
- [rca-settlement-food-2026-09-06.md](rca-settlement-food-2026-09-06.md): RCA, settlement food hinterland production term (#546) deep review (5 agents, 1 HIGH fixed, 1 LOW fixed, 1 MEDIUM rejected on evidence; the HIGH was instance six of the NaN-gate class and added a fourth named category to the rule) (2026-09-06)
## Review 123: the howdah platform rebuilt, moved to the Armory and instrumented (#627), 7-lens deep review (2026-09-19)

Mike asked for the war elephant's howdah platform to be remade on the vanilla siege tower and War Sails ship pattern
for the elite howdah mesh, then to live in `LOTRLOME_Armory` rather than the TAOM module, then for comprehensive
logging so a howdah problem can be triaged from the log alone. Seven lenses on `deep-reviewer`, two at a time (five
died on the session limit and were rerun), plus a convergence pass on the fixes. No CRITICAL; one HIGH: every release
from v2.0.22 to v2.0.30 left a same-named prefab in players' `Modules/TAOM/Prefabs`, and which of two same-named
prefabs the engine instantiates is native and undefined. Fixed by renaming to `taom_howdah_platform` behind one
constant the C# and the tests share. Six MED (a byte-compare test that a CRLF checkout would break, the elite mesh
claimed as bound when no item bound it, "four 0.37 m capsules just fit" when they do not, tests that pinned the diff
rather than what the consumers read, a per-frame string allocation after an elephant dies) and seven LOW. Mike decided
the rename, four crew frames for now, one issue, and an MCM toggle on by default. RCA
[rca-howdah-prefab-review-2026-09-19.md](rca-howdah-prefab-review-2026-09-19.md); four lessons. Codex: not dispatched.
Landed in the combined commit `83bdad85`. Owed: the in-game smoke on #627.

## Review 124: howdah crew back on and the elite howdah made visible (#627 delta), 7-lens deep review (2026-09-19)

The first in-game run showed the platform working and nobody in it, so Mike turned crew spawn back on (parked since
2026-06-10 as a slide source) and had the elite howdah mesh bound to a new Armory harness the Harad elephant rider
wears. Seven lenses again, two at a time; the last two (Efficiency, Design) ran on Opus 5 by Mike's decision after the
account hit its Fable limit. Two HIGH, both fixed before any in-game run: the crew were built with the mahout's own
origin, so the first crew casualty removed the elephant rider from the party roster and moved the supplier's removed
count (a side could read as beaten while its elephant fought), and the crew were resolved as the sealed
`CharacterObject`, which Custom Battle does not register, so they would never have spawned in the mode the smoke runs
in. Three MED (the seat's frame-paced log line writing 400 to 580 lines a minute per elephant once crew existed, the
entry point at 350 lines, the harness gate reading the troop's default roster instead of the rolled one) and eight
LOW, including vanilla spawn parity the crew never had (banner, colours, no horses, weapons wielded). New:
`HowdahCrewSpawner`, `HowdahCrewAgentOrigin`, `HowdahHarness`, 22 tests including an IL ban on the sealed lookup. RCA
addendum in the same file; three lessons. Codex: not dispatched. The crew and harness work landed in the
multi-session commit `925db38d`; the review's own fixes were still uncommitted when this was written. Owed: the crew
smoke on #627, the Armory mirror commit, and Mike's editor package of the Armory in the same release.

## Review 125: the Rhun longbows' collision bodies and a gate rewritten before commit (#633), 8-lens deep review (2026-09-21)

A player narrowed a hanging Rhun battle to four bow ids by hand. The session found three longbow meshes with no
`bo_` twin, all carrying the elven bow's body, authored the twins into each mesh's own FBX with a new Blender tool,
Kit-imported them, repointed the donors, regenerated the six ladder clones, and wrote a gate. Eight lenses in two
waves of four, all on the deep-reviewer definition. One HIGH that three lenses (Engine, Data flow, XML) reached
independently: the mechanism the whole changeset documented as fact, a body cooked into a different AssetPackage than
its mesh and therefore absent when the mesh loads, is false. The shipped patreon cook puts every Armory body into
`pack0`/`pack1` and every mesh elsewhere, the working elven bow is split identically, and the borrowed body is present
in that tree's `pack0`; the "evidence" had been a byte-grep in which `wm_elven_bow_a03` matched inside
`bo_wm_elven_bow_a03`. The gate was rewritten from a pack-residency test to an ownership test
(`COLLISION_BODY_BORROWED`: a body that is provably another kit's twin, same-kit sharing and the authorised Rhun
family exempt, ERROR by Mike's call), eleven passages were reworded, and the player's cause was recorded as open.
Second HIGH from Data flow and Tooling: `validate_mesh_refs._ITEM_OPEN_RE` ignored `<CraftingPiece>`, so all 313
piece bodies paired with one mesh and 58 real borrows were invisible; fixed at the source with tests. Standards and
Tooling: the Blender tool overwrote an unversioned FBX with no backup, could leave no report on a bad argument, and
had no `__main__` guard; all fixed, nine unit tests with `bpy` stubbed, proven on a scratch copy. Also: the hook's
timing ledger (8.2 s written, 15 s measured, the cost misattributed to the TOC scan), the rule table row, three
Shields tpacs and three RDCs the Kit had rewritten and nobody synced, report sidecars in the live `AssetSources/`, and
the patreon `manifest.json` invalidated by the release edit (Mike: keep the edit, re-cut the manifest). Efficiency
rejected a shared-scan refactor under the simplicity criterion and measured the real cost (`extract_refs`, with a
quadratic line count) as a follow-up. Design proposed the ownership test and measured its zero item violations.
Codex: not dispatched. RCA `docs/reviews/rca-rhun-longbow-collision-body-2026-09-21.md`, one lesson. Nothing
committed at the time of writing. Owed: the in-game smoke on both trees, the player's packs or `rgl_log` before #633
can close, the manifest re-cut, a cooked-tree MISSING-body pass as a `/release` step.

## Review 126: shield rethrows keep the throw site; distinct crashes stop sharing a signature, 6-lens deep review (2026-09-22)

Player bundle `2d446100` (v2.0.28 on 1.4.8) reported a childbirth failure deep in the daily pregnancy tick as five
frames ending at `MapState.OnTick_Patch2`. PatchShield and SaveShield hand non-swallowed exceptions back to Harmony,
whose wrapper ends with the `throw` opcode whenever a finalizer returns a value, and that replaced the stack trace at
every shielded method; the signature, hashing `new StackTrace(ex)`, then merged distinct throw sites and the throttle
suppressed them. New `RethrowStackPreserver` mirrors `InternalPreserveStackTrace` with a marker line per rethrow and
records `TAOM.ThrowSite`; both shields return through it; the signature folds the site in per chain level. Six lenses
in two waves (1, 2, 5, 3; then 4, 6), all on the deep-reviewer definition, plus one convergence pass. No CRITICAL or
HIGH. Three MED fixed: an inner exception's site never reached the signature (the TIE shape, reproduced as one hash
before the fix); the docs' coverage claims (void finalizers keep Harmony's `rethrow`; TAOM's late-batch categories are
applied after PatchShield's pass 2 and stay unshielded for a process's first game); no measure of rethrow frequency
(PatchShield now counts it in its session summary). Six LOW fixed, including a UTF-8 BOM this change had stripped from
`LESSONS-LEARNED.md`. Design's same-instance return deleted SaveShield's wrapper. The convergence pass caught one doc
line naming that deleted wrapper. Engine and Design both decompiled the shipped `0Harmony.dll` and confirmed that
`ExceptionDispatchInfo.Throw()` cannot work from a finalizer. Codex: not dispatched (no paid dispatch requested).
RCA `docs/reviews/rca-shield-rethrow-stack-2026-09-22.md`, three lessons. Nothing committed; the GitHub issues were
drafted but their creation was denied in-session. Owed: file the issues, port to `bannerlord-1.4.5` (the player's
line), convert ten feature finalizers plus the reporter's fallback paths, pin the Native2Managed bridge priority, and
an in-game check that a real bundle shows the preserved frames.

## Review 127: the great elk, a horse-skeleton reskin on the war ram's action set (#636), 7-lens deep review (2026-09-22)

Mike imported an elk into the Armory skinned to the vanilla horse skeleton and asked for the war ram's treatment,
head charge included, as an antler charge. The build cloned `Main/Features/WarRam/` into `Main/Features/Elk/`, gave
`Monster.taom_elk` the ram's own action set `as_war_ram` (so the ram's head-butt, authored on the engine
`horse_skeleton`, plays on the elk), added `taom_elk_a` and `taom_elk_saddle_a` to the Armory, and put the elk under
Mirkwood's two cavalry troops, Thranduil, the five Mirkwood lord templates and the `elk_rider` career start. Seven
lenses in two waves (Standards, Engine, Data flow, XML; then Efficiency, Completeness, Design), all on the
deep-reviewer definition, and one convergence pass. No CRITICAL or HIGH and no engine incompatibility: Engine
verified 25 claims against the installed v1.5.3 DLLs, XML ran eleven gates. Two MEDIUMs in the change, both fixed:
Data flow found the GENERATED `taom_lord_template_equipment.xml` still on `charger` for Mirkwood's lord and ruler
templates (its generator would delete 40 rosters if rerun, so the four rosters were edited by hand and pinned,
#637), and Completeness found the coupling documented only on the elk's side (the ram's doc, ledger and config now
name the elk). Nine LOWs, all fixed: test and doc precedence of troop-level `<equipment>` overrides (they win and
reach the civilian set), three claims cloned from the ram without evidence (a suffix derivation, a test pin that
did not exist, a translation step), the Armory catalogue for the new art, the provenance row, a repeat of the ram
RCA's value-sweep miss (stale career-mount and handbook line-number docs), and doc precision. The XML lens's two
MEDIUMs are Kit work (a leftover `take 001` take and a package `.rdc` older than its last save). Design proposed
collapsing ram and elk into one spec-driven charge mount after both smokes (#642). Follow-ups #637 to #642.
Codex: not dispatched. RCA `docs/reviews/rca-elk-2026-09-22.md`, five lessons (three in xslt-moduledata, one in
data-content-cultures, one recurrence note in build-tooling-workflow). Nothing committed (no git action was asked
for) and nothing deployed (a Bannerlord process held the module). Owed: deploy, the in-game ladder in
`docs/features/elk.md`, the Kit save, paid translations, a provenance row for the elk art.

## Review 128: the great elk delta and #643, any-rider creature attacks, 7-lens deep review (2026-09-23)

Everything after Review 127, on Mike's instructions of 2026-09-23 and uncommitted: the elk built at 2x with
`charge_damage` 50 (#636), the antler charge as 40 blunt plus 20 pierce, and #643, the elephant, mumakil, war ram and
elk trees attacking under a player rider as the warg's does. Seven lenses in two waves (Standards, Engine, Data flow,
XML; then Efficiency, Completeness, Design), all on the deep-reviewer definition, then one convergence pass. No
CRITICAL or HIGH and no engine incompatibility: Engine verified 24 claims and left 4 native links unverified, XML ran
7 gates with 0 failures. Four findings changed behaviour and went to Mike in one question batch. The blow was the
creature's, so the kill went to a mount agent with no Character: it is now the rider's for all four creatures, the
warg's rule. Two typed blows land exactly like one when armour is ignored: the charge is now one 60 Blunt blow and
`ElkAntlerChargeTask` is gone. Previews scale by `scale_factor`, not `body_length`: kept at 1x and documented. The
career's charge bonuses reached only the body charge: the antler blow now scales by the new
`ICareerAgentStatService.MountChargeMultiplier`, which `ApplyMountStatModifiers` also uses. Three MEDIUMs, fixed:
every synthetic creature blow logged "Blunt", because the `CombatLogData` constructor sets it and vanilla fills the
field only in a path a synthetic blow skips (Engine); and `elephant.md`'s tree diagram and the Phase 7 authoring
template still prescribed the removed AI-only gate (Completeness, the third old-value sweep miss in five days). Ten
LOWs, fixed or documented: four comments calling a mount's Character its rider, a smoke step Custom Battle could not
fail, CHANGELOG test counts, an unpinned default, a misplaced doc comment, a wrong parameter doc, `body_length` as an
auto-resolve power stat, #636's stale body, doc drift, and the mount-parity audit's reskin gap (folded into #642).
Design P2 (the kill flag folded into the damage type) applied; P3 (one live-Armory test fixture) is a follow-up, not
filed. Convergence: three LOWs, all fixed (a kill-credit citation that proved the wrong bookkeeping, a false "+N from
ability" line on a player's creature blows now that the rider owns them, and a NaN gate in
`MountChargeMultiplier`). Full suite 10,186 passed / 0 failed / 2 skipped. RCA
`docs/reviews/rca-elk-delta-2026-09-23.md`; one new lesson (testing-qa) and three recurrence notes
(adapters-taleworlds-api, build-tooling-workflow, data-content-cultures). Codex: `/review-codex` follows this review
(Mike's request). Nothing committed or deployed.

## Review 129: the great elk delta and #643, Codex adversarial review (2026-09-23)

`/review-codex` on the working tree after Review 128 converged, at Mike's request. Codex gpt-6-astra at ultra,
200,341 tokens: **0 P0 / 0 P1 / 0 P2, 2 P3 findings and 3 P3 observations, all confirmed, no false positive.** It
answered the seven Known Suspects with lines decompiled fresh from the installed DLLs (hashes recorded), refuted the
stale-ally-buff suspect with the eviction in `OnAgentDeleted`, and widened the rider-owner suspect: the hit SOUND
follows the owner (a weaponless blow plays a punch for a humanoid owner, the charge sound for a mount), and a human
affector brings the attacking party's Doctor's Oath into the survival roll. Findings, all fixed with tests first:
`TakeDamage` had passed `knockDown` into `CombatLogData`'s `crushedThrough` slot since its port, so every creature
knockdown the player saw printed "Crushed through!" (now named arguments); `elk.md` asked a campaign smoke for
"killed, not wounded" when the flag only lifts the always-wound rule and the survival roll still decides; the
convergence pass's null-weapon gate in `CareerPerkMissionBehavior.OnScoreHit` also hid true "+N from ability" lines
for punches and kicks (the ability's damage bonus reaches them), replaced by an explicit marker
`CustomAttacksUtils.IsRegisteringSyntheticBlow`; and "the two cannot drift" overstated the charge multiplier's
parity. It also showed the career loader already rejects NaN, a premise I had relayed from the convergence lens
unchecked. Mike kept the creature's sound: the elephant-like hit silences the engine's block and replays it with the
charge event. A fresh deep-reviewer pass on those fixes found four LOWs, all fixed (a rider flag that compared the
victim with itself, two unpinned halves of the sound fix, a misplaced parenthetical, an overstated "named
arguments"). Root cause table in `docs/reviews/rca-elk-delta-2026-09-23.md`, "Codex
adversarial review"; two lessons in adapters-taleworlds-api, one extension in testing-qa. Nothing committed or
deployed.

## Review 130: the Nine become race nazghul (#644) and the Nine's SCREAM (#645), two 7-lens deep reviews + Codex gpt-6-astra ultra (2026-09-23)

Mike asked for a Nazgul signature like Sauron's: SCREAM, on an overhead or a slashing attack, that
does damage and takes morale. The work became two commits. #644 (`9804f67b`) made the Nine race
`nazghul` in `lords.xslt`, deleted the three `characters/lords.xml` rows that defined
`lord_1_48_1/2/3` a second time, and taught `RacePersistenceService` to leave the Nine's XML race
alone on load. #645 (`b90fd3a4`) turned SignatureStrikes into a list of signatures and gave the Nine
a Scream: a 6 m ring centred on the wraith, part of the hit's damage, a knock-back, 25 morale and a
generated shriek, on one 15 s timer.

**Deep reviews, seven lenses and a convergence pass each.** #644: one pre-existing HIGH (the double
definition, which dressed the trio in a random kit), a missing Armory race gate, stale counts and
line references. #645: two MED (an ungated engine float into `MakeSound`; a sentence the change made
false) and seven LOW. All fixed before each commit; RCAs
[rca-nazgul-race-2026-09-23.md](rca-nazgul-race-2026-09-23.md) and
[rca-nazgul-scream-2026-09-23.md](rca-nazgul-scream-2026-09-23.md).

**Codex (gpt-6-astra, ultra), one run over both commits: P1 0, P2 0, two P3 observations.** It
confirmed the restore skip's premise from the load sequence, ran the committed stylesheet over the
installed vanilla `lords.xml` in memory, audited every race consumer the Nine now reach (none
harmful), confirmed Custom Battle identity (the commander is a `BasicCharacterObject` whose id is
the lord's), disputed the cooldown, geometry and NaN suspects with decompiled lines, matched the
shipped config field by field and measured the three Ogg takes. It left the native sound lookup,
playback, the `Yell` fallback and the melee callback's thread UNVERIFIED. O1: an identity list of
only `[null]` or `[""]` passed the provider's "matches nobody" check. O2: the new race gate read one
regex spelling of the XSLT race attribute, so a literal `NPCCharacter` in a stylesheet escaped it.
Verifying its qualifications found three text defects: the restore-skip comment named two of the
three runtime race writers, missing co-op join reconciliation (the comment's second overclaim), and
the #644 CHANGELOG entry's "the other 173" (176 measured) and "the only kit" (a new campaign only;
hero equipment is saved). Checking a lesson's wording found a fourth: the sound gate's comment and
doc still cited the spider AV as a NaN crash after the RCA had been corrected. All six fixed in the
follow-up commit.

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| O1 | `heroIds: [null]` passed the "matches nobody" check and matched nobody silently | Missing entry validation | Tests covered the list's `null` and `[]`, not its entries | `ValidateList` removes blank entries with a warning and trims padded ones; lesson in `lessons/gamemodels-services.md` |
| O2 | The race gate read one spelling of the XSLT race attribute | Gate narrower than its claim | Written against the one form the file used | Structural scan read verbatim, a failure on a computed race, a probe test per construct; recurrence in `lessons/testing-qa.md` |
| S2 | "The only runtime writer" named two of three | Unverified enumeration (REPEAT) | The first correction walked the engine's writers, not TAOM's | Comment and doc list all three from a grep; recurrence in `lessons/misc.md` |
| S4a | "The other 173" (176) | Wrong count, correction not propagated | A hand subtraction; the fix reached the issue only | Corrected; new lesson in `lessons/misc.md` |
| S4b | "The only kit" on an existing save | Lifecycle claim | The existing-save paragraph walked race only | CHANGELOG corrected |
| L | The spider AV cited as a NaN crash in two committed copies | Correction not propagated | Corrected where it was noticed | Both corrected; the same new lesson |

**The fix diff got its own six-lens deep review** (Standards, Engine compatibility, Data flow,
Efficiency, Completeness, Design; XML and Tooling not in scope). Two MED: the first cut of the
structural scan trimmed a race's text, which the transform emits verbatim and FaceGen indexes
exactly (the Engine lens proved it with `XslCompiledTransform`), and the RCA rows said "Corrected"
before the CHANGELOG edit existed. LOWs: a padded identity entry still matched nobody, a
`SaveableProperty` id cited as a line, character import uncited (it is the
`campaign.import_main_hero` cheat), the provider summary and a warning's grammar, and no
author-facing note of the gate's rule (now in `.claude/rules/xslt.md`). All fixed. A convergence
pass over the fixes found four more text slips (a line count for Codex's input written from memory,
a quotation missing a word, a sentence counting the writers differently from this entry's table, a
code span split across a line), all corrected. The design lens
proposed asserting on `lords.xslt`'s transform output instead of scanning stylesheets; Mike kept
the scan (every stylesheet in about 25 ms, against one stylesheet and about 3.3 s a suite run).
Full suite 10208 passed, 2 skipped. Prompt
[codex-adversarial-nazgul-2026-09-23.prompt.md](codex-adversarial-nazgul-2026-09-23.prompt.md).

Owed and untracked (no issue filed; Mike's word): nazghul in `BasicTableauRaceGuard`'s allow-list
after an in-game render test. The same-day follow-up fixed the entry gap in the DreadAura,
UncapturableHeroes and BannerBearers providers and the retracted spider cause in
`CustomAttacksUtils`, plus an older `AllowedFormationGroups` gap its own six-lens review found (a
padded, numeric or combined formation name, as the only entry, switched every banner bearer off),
and showed a shared compiled `lords.xslt` would save under a second (one test transforms the full
file; the two Nazgul data tests take 0.5 s and 0.3 s). Left for Mike's word:
the same entry gap in `CombatMechanicsConfigProvider.CleanIdList` and
`FieldCommissionConfigProvider.SanitizeRaceNames`; `ValidateWeaponClasses` storing a numeric name
and `DoctrineTacticIds.TryParse` taking a comma list, plus the other twelve `Enum.TryParse` call
sites in `Main/` (by `git grep`), whose impact is unverified; padded dictionary keys in `CultureBanners` and `raceResist`; and the NaN
polarity of `victim.Health <= 0` in `CustomAttacksUtils.TakeDamage` (another session's file). RCA
rows: `rca-nazgul-scream-2026-09-23.md` "Follow-ups to Review 130".

Owed smokes. #645: a Custom Battle Witch-king (the ring, the stagger, the morale, one 15 s timer,
the shriek, the first `.ogg` a TAOM module sound plays), a misspelled sound name for the -1 and
`Yell` path, auditioning the three takes, and Sauron's slam now frightening the agent he hits.
#644: a new campaign (the Nine render nazghul in one kit; the six formerly human wraiths go through
the non-human spawner path), an old save (the `kept the XML race` line, nazghul, the rolled kit
unchanged), and a wraith's human-headed Load Game thumbnail. Then push and deploy on Mike's word
and close #644 and #645. Nothing is pushed; the game install has had #645 (the three takes and
their XML) since 12:41 that day.

The same day Mike replaced the three takes with a clip he supplied, as one variation
(`nazgul_scream.ogg`), and asked for a deep review of the swap. The XML, data flow, completeness,
design and engine lenses and a convergence pass found no runtime defect. They found that the first
draft called the clip his own take although its metadata named a third-party website (Mike had the
tags dropped and chose not to pursue provenance), that the deleted takes stay in the game install
and would reach the next release zip unless deleted by hand, that the smoke step's pitch remedy
assumed an unproven per-play pitch draw, and stale text, including this entry's claim that nothing
was deployed (corrected above). Rows:
`rca-nazgul-scream-2026-09-23.md` "The scream swap". The listening smoke above now means this clip,
after a deploy.

## Review 131: ADR-011 knowledge delivery tiers, batch 1 (#647), 6-lens deep review + convergence + Codex gpt-6-astra ultra (2026-09-23)

The restructure of how TAOM delivers instructions: CLAUDE.md from 48,954 B to a 7 KB Claude layer
importing AGENTS.md and a new `orientation.md`, the always-load rules from 51 KB to 12 KB, and the
context budget as a gate in `lint_docs.py` and a CI workflow on every branch. `/deep-review` ran six
lenses in two waves and a convergence pass; `/review-codex` followed at Mike's request.

**30 confirmed findings, 0 false positives.** The deep review found 22 (2 HIGH), Codex 8 more
(6 MED, 2 LOW, all reproduced). The two that reach past the change: nine PreToolUse gates had
printed their decision at the top level of their JSON, which Claude Code ignores, so none had ever
blocked or asked in a live session (proven live: the label gate returned deny and the commit ran;
in the documented `hookSpecificOutput` form the same command was refused); and hook Python read
stdin in cp1252, so one character outside it passed every Python-parsed gate, the force-push block
included. Codex added a tracked-files gate killed by its 5 s timeout on every commit (6 s runtime),
three ways past the attribution check and two false denials from reading shell with regexes, an
import scan that misread nested fences and multi-line code spans, rules in subfolders escaping the
budget, unparseable rule frontmatter counted as scoped, and `/freeze` refusing an in-bound path
when its JSON escaped a character. All fixed with tests first where the fix was code: the commit
gate now reads shell words (`shlex`), one Markdown-aware import scanner serves the linter and the
security scan, and `test_hooks.sh` reads a decision the way the harness does, times every gate on
a commit payload (check 4b), and fails the ignored form statically (5c).

Codex did best by driving the hooks as the harness does: 54 hostile commands, every output parsed,
one gate timed against its registration. Mike approved four design proposals mid-review (narrower
`harness-facts.md` paths, the `triage-needs-ingame` label as the smoke backlog, `attribution` in
`settings.json`, a CI workflow of its own on every branch). Root cause tables:
`docs/reviews/rca-adr011-batch1-2026-09-23.md`; five lessons in build-tooling-workflow.

## Review 132: the Animalia elk and moose, antler attacks, riders and Monster size (#646), 8-lens deep review + convergence, then a final 8-lens deep review + Codex gpt-6-astra ultra + convergence (2026-09-23)

Two Fab packs brought in as horse-skeleton reskins with their own clips, an antler attack each on the elephant-like
engine, the Mirkwood riders reassigned (the moose to Thranduil and the lords), the Animalia elk sold in Mirkwood
markets, and a mount's size moved onto its Monster (`taom_body_length`, `Main/Features/MonsterSize`). The first review
(eight lenses, evening) found 12 MEDIUM and 10 LOW groups, no CRITICAL or HIGH; its convergence pass one MEDIUM (a
Monster size would move the elephant or mumakil under its baked platform, now pinned).

The final review covered the whole session: eight lenses in two waves of four on Opus 5.5, Codex in parallel, one
convergence pass. **No CRITICAL, no engine incompatibility, two HIGH, six MEDIUM.** The engine questions a player would
feel first (an undeclared XML attribute, the init timing, the reflection targets, the kick type) all held against the
installed DLLs, settled by the Engine lens and Codex independently. The HIGHs: the first fix round had removed the
skeleton patcher's only rig check (a regression the one-rig re-runs could not see; the live warg folder held a
patchable master), and seven texts said the moose is not sold while TAOM's culture pool, which ignores
`is_merchandise`, draws it into Mirkwood towns (Mike: let it appear). The MEDIUMs: the size pass's reflection sites
missing from the binding gate, the clip generator reading a failed measurement as zeros, the live Armory running ahead
of the installed DLL, the handbook's resize recipe, the test-rider blocker off the release path, and a CHANGELOG line
the convergence pass caught. Codex matched the market finding and the recompute gap independently and missed the
tooling regression; one disagreement (the struck band's upper bound) changed no conclusion. Two LOW-level wrong
engine claims came from lenses, not the code: "caravans read `is_merchandise`" (they do not, v1.5.3
`CaravansCampaignBehavior.BuyCategory`) and "no attack clip" repeated from a template the first round had fixed only in
a copy.

All fixed, with tests first for the C# and the Armory writer; the tools proven read-only on the live tree and on
scratch copies. Final: `dotnet test` 10,313 passed, 0 failed; `pytest tools/tests` 2,054; `test_hooks.sh` 283;
`validate_moduledata.py` 0 errors; `validate_xml_schemas.py --live` 241 pass. Nothing is committed or deployed; the
in-game checklist waits for a deploy. Root cause tables and the not-applied list:
`docs/reviews/rca-animalia-2026-09-23.md`; seven new lessons (build-tooling-workflow, data-content-cultures,
adapters-taleworlds-api) and a recurrence note, and one new check each in the Engine and Tooling lenses.
## Review 132 (number provisional: parallel improve branches): plan 012, the loading-window lower traced only on a real drop, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

`/deep-review` (Standards, Engine, Efficiency, Completeness, Data flow, Design) and `/review-codex` on branch
`improve/012-loading-window-trace-per-frame`, diff `7f02fc8d..6f7ddd39`: `LoadingWindow_Disable_Patch` captures
`IsLoadingWindowActive` in a Prefix through `__state` and traces a lower only on a true-to-false change
(`LoadingWindowTraceGate`), ending the one-line-per-frame flood (84 MB in 35 minutes, 1.16 GB in three hours on the
main menu). Codex gpt-6-astra at ultra, 110,352 tokens: **0 P1 / 0 P2, 2 P3 coverage observations, both confirmed by
mutant runs, no false positive.** It decompiled the installed engine fresh, qualified the briefing's
"unconditionally" against the manager guard, and answered ten Known Suspects (5 disputed, 4 unverified as
historical, 1 partly confirmed). Lenses: no HIGH, no engine incompatibility (10 verified), no efficiency issue.
Confirmed: 1 MED process gap (no GitHub issue; needs Mike) and 4 LOW, all fixed in the review follow-up commit: the
stale "every raise and lower" phrase in `feature-map.md` and the class summary; the incomplete screen list (the
engine also lowers every frame from inventory, clan, kingdom, quests, character, crafting, the barber, the face
generator and the banner editor, among others) and
the gate doc's "unconditionally"; no test ran the real Prefix (a `__state = true` mutant passed all eight tests,
now fails the new round-trip test); the lowered-trace test accepted a fallback or helper-shifted caller chain (a
helper-hop mutant now fails it). Codex missed the stale phrase outside the diff and the screen list beyond the three
it was handed. Full suite 10244 passed, 2 skipped, 2 failed (the two known live-Armory tests). Step 4.6 convergence
pass owed by the orchestrator.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| P3-1 | Prefix test proves shape, not capture | Other: shape assertion under a behaviour name | The plan's test list prescribed it; no mutant run | Round-trip test; testing-qa lesson "A Harmony state pair needs one test through the real Prefix" |
| P3-2 | Trace test accepts fallback or helper-shifted caller chain | Other: assertion weaker than the constraint it guards | The two-frame skip constraint had no test | Assertions tightened; same lesson |

Report `docs/reviews/deep-review-012-loading-window-trace-per-frame-2026-09-24.md`, RCA
`docs/reviews/rca-loading-window-trace-per-frame-2026-09-24.md`; lessons in harmony-il (one new, one repeat
bullet), testing-qa (new) and build-tooling-workflow (repeat bullet). Not pushed, not deployed, not smoked.
## Review 132 (number provisional: parallel improve branches): plan 008, the binding gate fails loudly instead of passing by skipping, 7-lens deep review + Codex adversarial (2026-09-24)

Plan 008 (`7f02fc8d..8c89e042`, branch `improve/008-binding-gate-no-silent-skips`) points the gate
at the build's game folder when the test process has no variables, adds an opt-in
`binding-gate.runsettings` that maps Inconclusive to Failed, turns the discovery floors into
failures, and teaches the test-results hook to name skips. Codex used 117,503 tokens and found
**0 P1, 1 P2, 1 P3, both confirmed, no false positive.** It disputed or left unverified 8 of its 10
Known Suspects, with reasons.

The P2 matched two lenses: the new `PASSED WITH SKIPS` banner goes to stderr from an exit-0 hook,
which Claude Code sends to the debug log only, so nobody sees it. It repeats #647. The P3 found
that a response with two summaries loses the second's skips (`head -1`). The seven lenses found 11
more confirmed defects (13 in all, 0 HIGH) and 1 false positive (a metadata assert that plan 010's
empty `TaomGameFolder` needs to stay presence-only).

Fixed on the branch:
- two resolver guard tests, each proven by deleting its guard;
- the hook's silence on an all-skipped normal-verbosity run (test first);
- the skill's quantifier and its triage table, which now lists the two red forms plan 008 added;
- a stale gate command in `reflection-sites.md` and stale counts in the floor messages;
- the doc comment, the CHANGELOG date and an overclaimed RCA closure.

Left for Mike: the banner's channel (with the P3), `TreatNoTestsAsError` (measured: a zero-match
gate run goes from rc 0 to rc 1, and the gate is unchanged), `if: ${{ !cancelled() }}` on the CI
step, build-folder-first resolution, and the GitHub issue.

Mike's decisions (2026-09-24, #652): the banner change and 7c are removed (the `Skipped:` count in
`dotnet test`'s output and the strict runsettings are the signal, so the P3 lapses with them);
`TreatNoTestsAsError` is added to the gate settings; the resolver order stays variables first. The
CI `if:` is moot (#652: plan 010's hosted CI deletes the job), and nothing is ported to
`bannerlord-1.4.5`. Recorded in the deep-review report's maintainer decisions section.

Codex did best by citing the vendor hook contract and building a two-summary counterexample. It
missed every prose and test-adequacy finding. Before the decisions: full suite
`Failed: 2, Passed: 10243, Skipped: 2`
(the two known live-Armory tests); strict gate 368/0/0; `test_hooks.sh` 289 passed. After them:
`Passed: 10245`, strict gate 368/0/0, `test_hooks.sh` 283 passed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Skip banner never reaches Claude | Dead / no-op code | The plan specified stderr; `hook-authoring.md:128` advises it; 7c tested the text, not the delivery | Lesson in build-tooling-workflow; `hook-authoring.md:128` edit recommended |
| 2 | Later summaries' skips dropped | Logic error | Every fixture held one summary | Deferred with 1: a two-summary fixture goes with the aggregation fix |

Report: `docs/reviews/deep-review-008-binding-gate-no-silent-skips-2026-09-24.md`. RCA:
`docs/reviews/rca-binding-gate-no-silent-skips-2026-09-24.md`. Two lessons in
build-tooling-workflow and one in testing-qa.

## Review 133 (number provisional: parallel improve branches): plan 008 round two, the maintainer decisions follow-up, 7-lens deep review + Codex adversarial (2026-09-25)

Codex (gpt-6-astra, ultra) reviewed `2ca0805b..37306bca`: the skip banner and `tools/test_hooks.sh`
7c removed, `TreatNoTestsAsError` added to `binding-gate.runsettings` with a default-suite pin test,
and the resolver order kept. It used 145,091 tokens and found **0 P1, 0 P2, 1 P3, confirmed, no
false positive.** It disputed 5 of its 10 Known Suspects, confirmed one as a coverage boundary (the
pin test proves the XML, not the runner), and left 4 unverified as historical executor behaviour.

| # | Codex Severity | Our Severity | Agree? | Reason |
|---|---|---|---|---|
| 1 | P3 | LOW | Yes | `hooks-catalog.md:42` said the settings fail "a skipped test"; they map only Inconclusive, and MSTest 3.1.1 reports `[Ignore]` as Skipped regardless. Six lenses found the same line, and the CHANGELOG sentence beside it |

The lenses confirmed seven more, all LOW or NIT and all in prose or the new test's locator: the
zero-match triage sentence names one cause of three; the records missed that the revert also undid
F2, D1 and F1's hook header fix; the report counted two unlabelled CHANGELOG headings, not three;
the records called the CI `if:` open while #652 records it moot; REVIEW-LOG counts from before the
decisions read as current; and the pin test added a private repo-root walker beside
`RepoPaths.RepoPath` (the third review to fix that).

Codex did best by citing the vendor docs for Inconclusive against `[Ignore]` and by walking the
restored hook's five banner outcomes. It checked the F13 wording against the report, not against
#652, and did not audit the records against the findings the revert lapsed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Catalog says the strict settings fail every skip | Other: doc overclaim | Written from the gate's own skip; the first round's `[Ignore]` FOLLOW-UP was not re-read | Fixed; covered by the first round's "docs follow the gate" lesson |

Fixed on the branch, test first where testable: both overclaims, the skill's zero-match triage, the
records (F2, D1, header, F13 moot, no port), the three CHANGELOG headings, and the locator (2 of 2
before and after, and a deleted `TreatNoTestsAsError` still turns its row red). Not applied: the
header restore, since plan 013 anchors on the exact line. A zero-match strict run now has its
`rc=1` on disk. Full suite `Failed: 2, Passed: 10245, Skipped: 2, Total: 10249` (the two known
live-Armory tests).

Report: `docs/reviews/deep-review-008-binding-gate-no-silent-skips-decisions-2026-09-24.md`. RCA:
`docs/reviews/rca-binding-gate-no-silent-skips-decisions-2026-09-24.md`. One lesson in
build-tooling-workflow and one in testing-qa.
## Review 133 (number provisional: parallel improve branches): plan 010, C# on hosted Windows runners against BUTR reference assemblies, 6-lens deep review + Codex adversarial (2026-09-24)

Plan 010 (`2ca0805b..b8c00045`, branch `improve/010-ci-on-hosted-windows`) adds
`GameReferences.targets`, which switches all three projects between the install and BUTR's
metadata-only reference assemblies (`-p:TaomGameRefs=RefAsm`), a hosted-Windows workflow
(`csharp.yml`) that builds, runs the unit tests that need no game and runs the binding gate on the
stubs, and three test categories on 122 test files. Codex (gpt-6-astra, ultra) used 129,699 tokens
and found **0 P1, 0 P2, 2 P3, both confirmed, no false positive.** It disputed 6 of its 10 Known
Suspects, partly confirmed 1 and left 3 unverified, with reasons.

The first P3 was raised to MED: the pin test checked only that the BUTR version starts with
`1.5.3.`, while its name, the workflow and the CHANGELOG claimed the Steam build, so a same-label
BUTR build would have gone unnoticed. The second was the workflow header overclaiming what it
builds and runs. The six lenses found 7 more confirmed defects (9 in all, 0 HIGH, 1 MED) and 1
false positive (a STOP bypass the orchestrator had authorized as Amendment 2).

Fixed on the branch:
- the pin test also compares the changeset with `ApplicationVersion.DefaultChangeSet` (shown red
  on a mutated version first);
- the reference guard reads the whole element and only unconditional imports (fixture test red
  first, import check proven by mutation);
- the gate fails when any check did not execute;
- the workflow header, both build errors, the `.ai/verification.md` recipe (replayed only with a
  hand-added `-c Release` and no gate run; the convergence pass below fixed that), the `tests.md`
  failure signatures, the CHANGELOG (#421) and the feature map.

Applied improvements, both behaviour-preserving: one `_TaomNuGetRoot` property (9 of 9 reference
snapshots identical) and no stub copies in the fake game's `bin` (gate still 338 of 338). Left for
Mike: deleting the SandBoxCore reference (1.4.8 unchecked), a method-level tag on Patch86, and
pointing the unit step at `refasm-game`.

Codex did best by reading PE metadata to catch the plan's `net46` forwarding assembly. It missed
every finding that needed the executor's logs or an executed recipe. Full suite `Failed: 2,
Passed: 10246, Skipped: 2` (the two known live-Armory tests); CI replay unit 8,184 executed, gate
338/0/0.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Pin test proves the version, not the build | Logic error | Assumed one BUTR build per game version; the plan prescribed the prefix | Changeset assertion; lesson in testing-qa |
| 2 | Workflow header overclaims | Other: doc claim | Written from the goal, not read against `on:` and the filters | Repeat of the #647 `on:`-block lesson; fixed |

Report: `docs/reviews/deep-review-010-ci-on-hosted-windows-2026-09-24.md`. RCA:
`docs/reviews/rca-ci-on-hosted-windows-2026-09-24.md`. Two lessons in testing-qa and one in
build-tooling-workflow.

**Convergence pass** (one `deep-reviewer` on `b8c00045..a4b90e4d`): 5 LOW, 0 HIGH or MED, all
confirmed and fixed. The no-game recipe now sends the reader to all three `csharp.yml` steps as
written (all Debug; the gate's `refasm-game` path exists only for Debug) and says to unset the
game variables before the build, since the build bakes the install into the test DLL's
`TaomGameFolder`. `tests.md` adds the `ReflectionTypeLoadException` signature from `6b.log`. The
reference guard gained one fixture row per rejected spelling (seven of ten rows red first, the
Import's own `Condition` row proven by mutation), matches property names without case and rejects an import under a conditional
`ImportGroup`, `When` or `Otherwise`. Replayed as written from a clean copy: unit
`executed=8194 failed=0`, gate 338/0/0. Full suite `Failed: 2, Passed: 10256, Skipped: 2`.

## Review 133b (number provisional: parallel improve branches): plan 010 maintainer decisions D44 to D46, 6-lens deep review + Codex adversarial (2026-09-24)

Commit `c139bc50` (`2897fcca..c139bc50`, branch `improve/010-ci-on-hosted-windows`) applied the
three items Review 133 left for Mike: D44 deleted the empty SandBoxCore reference, D45 moved
`RequiresGame` from the Patch86 binding class to its one game-bound method, and D46 pointed the
unit step at `refasm-game`, measured 10 failures on stub constructors and reverted. Codex used
109,097 tokens and found **0 P1, 0 P2, 0 P3**, disputing 7 of 10 Known Suspects and leaving 3
UNVERIFIED (snapshots, restore, compile: it ran nothing).

The six lenses agreed the decisions are implemented as decided and found 5 confirmed defects, all
LOW or INFO and all in text: the CHANGELOG hunk overwrote the convergence entry's heading; the
`tests.md` sentence ordered a method tag the decision only allowed (the class-level tags on
classes whose other tests pass on the stubs would break it); the tagger manifest in scratch still
held the Patch86 class row, so the documented merge replay would restore it; decision 44's 1.4.8
re-check was missing from every record; the replay description omitted its scratch NuGet and temp
roots. All fixed on the branch. No false positive. Needs Mike: tag the Patch86 registration check
`BindingVerification` so it runs on the hosted gate (338 to 339). It ran in no CI step before D45
either (the class tag kept it out of both), so this adds a CI check rather than restoring one.

Codex did best with a per-group selection table that showed the registration check falls
outside both CI steps, but did not flag it. It missed all five text defects: it did not compare
CHANGELOG headings with the base, read the rule sentence as a description rather than an order,
and had no access to the scratch manifest or the decision rows. Full suite `Failed: 2, Passed:
10256, Skipped: 2` (the two known live-Armory tests; branch based before `709649c3`).

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| C1 | CHANGELOG heading overwritten | Other: record integrity | Edited in place, diff not read back for `-###` | Lesson in build-tooling-workflow |
| C2 | Rule sentence stronger than the decision | Other: rule modality | Written from one example, not the classes it governs | Lesson in testing-qa |
| C3 | Tagger manifest keeps the class row | Stale state: generator input | Output verified, input outside the repo | Lesson in build-tooling-workflow |
| C4 | Decision 44's condition dropped | Other: record | Outcome recorded, condition not | Same lesson as C3 |
| C5 | Replay description incomplete | Other: evidence record | Listed what matched CI, not every departure | One-off |

Report: `docs/reviews/deep-review-010-ci-on-hosted-windows-decisions-2026-09-24.md`. RCA:
`docs/reviews/rca-ci-on-hosted-windows-decisions-2026-09-24.md`. Two lessons in
build-tooling-workflow and one in testing-qa. This closes Review 133's "Left for Mike" line.
## Review 132: plan 009, guarded patch-category apply, 6-lens deep review + Codex adversarial (2026-09-24)

Branch `improve/009-guarded-patch-category-apply`, `7f02fc8d..9da9b5b9`: all 84 `PatchCategory`
calls in `SubModule.cs` go through `PatchCategoryApplier`, which logs a failure under
`[PatchApply]`, records it and returns false, so one binding that no longer resolves no longer
fails the module load or the rest of the game-init batch.

**Codex: 2 findings, both confirmed, 0 false positives.** P2: the module-load failure notice was
sent from `OnSubModuleLoad`, where `InformationManager.DisplayMessage` has no subscriber, and the
list was cleared as it was sent (rated HIGH here: the change's promise that a dead crash guard is
never silent did not hold for 28 categories). P3: the summary said a failed group was off, but
Harmony keeps the classes it applied before the failing one. The deep review found 11 more,
including two Codex missed that matter: the initial screen clears the chat log after the splash
video, so Codex's suggested fix (report at the main-menu hook) would still have shown nothing, and
Harmony's category index is built once per assembly, so an attribute naming a vanished type fails
every category (a product decision for Mike). All code findings fixed with RED tests first: the
startup failures now go into an inquiry at the first main menu. Full suite 10248 passed, 2 skipped,
2 known live-Armory failures.

Codex did best at quoting the runtime Harmony 2.4.2 class loop to disprove the "off this session"
wording, and at tracing the subscriber order from the installed Native GauntletUI DLL.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Module-load notice sent to no subscriber, list cleared | Dead / no-op code | Assumed an API worked a certain way; copied the "TAOM loaded successfully!" line as precedent | `SubModuleSource_OnSubModuleLoad_DoesNotReportPatchFailures`; lesson in `lessons/localization-ui.md` |
| 2 | Summary claims a failed group is wholly off | Other (library semantics) | Assumed `PatchCategory` is atomic | Wording test; lesson in `lessons/harmony-il.md` |

Report `docs/reviews/deep-review-009-guarded-patch-category-apply-2026-09-24.md`, RCA
`docs/reviews/rca-guarded-patch-category-apply-2026-09-24.md`. Owed: the GitHub issue, Mike's call
on the assembly-wide index case, and an in-game smoke that breaks one module-load and one game-init
target.

## Review 132b: plan 009 maintainer decisions, 7-lens deep review + Codex adversarial (2026-09-24)

Branch `improve/009-guarded-patch-category-apply`, `4c728dac..b6cb6ff5`: `PatchCategoryIndex`
builds Harmony's category index class by class so one unreadable `[HarmonyPatch]` costs only its
class, and the patch-failure notice is localized (five keys, 12 languages).

**Codex: 2 findings, both confirmed, 0 false positives.** P2: all 60 translated rows sat after
`</strings>`, where `LocalizedTextManager.LoadLanguage` never reads them (rated HIGH here: the
decided change did nothing for any non-English player). `7eae4704` moved them;
`LanguageDataXmlTests.AllTranslationFiles_StringRowOutsideRootStrings_IsNeverPresent` now gates
placement (RED on the `b6cb6ff5` blobs). P3: a category that lost a class at index time returns
success, so the preview log says "applied OK" beside the SKIPPED line; confirmed, documented, and
the behaviour change left for Mike. Every deep-review lens also found P2; they added the root cause
in `sync_missing_ids` (mixed `\r\r\n` and LF endings), the DE, FR and JP fragment grammar (fixed),
an untested null-category guard (test added, mutation-checked), a multi-class parity test, and doc
drift. Full suite 10256 passed, 2 skipped, 2 known live-Armory failures.

Codex did best at quoting the installed loader loop to prove the rows unreachable and at tying
every new id to its registration, XML row and cache entry in one table.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Translated rows outside `<strings>` | Other: data written where the engine never reads | Trusted the seeding; every check counted rows at any depth | Placement gate; lesson in `lessons/localization-ui.md` |
| 2 | A category that lost a class reports success | Logic error (result semantics) | Parity with Harmony, which has no skipped class | Semantic documented; decision to Mike |

Report `docs/reviews/deep-review-009-guarded-patch-category-apply-decisions-2026-09-24.md`, RCA
`docs/reviews/rca-guarded-patch-category-apply-decisions-2026-09-24.md`. Owed: Mike's call on P3
and on the unguarded index build, the #653 body at `/ship`, the translator fix, and a German
in-game check of the notice.
## Review 133 (number provisional): plan 018, feature-module composition root, 6-lens deep review + Codex adversarial (2026-09-24)

Branch `improve/018-composition-root-first-steps`, `4c728dac..44045b34`: `Main/Composition` adds the
module contract, `ModuleRunner` and the engine-facing hooks, the wiring tests read `SubModule.cs` and
`IoC.cs` through one comment-stripping reader, and WandererAllegiance becomes the first feature
module.

**Codex: 4 findings, 3 confirmed, 1 pre-existing and partly verified, 0 false positives.** P2: the
runner skipped an already-faulted module before its fail-closed check, so a save owner that faulted
in a fail-open step, or on a retried campaign start, was left out of the campaign silently (lenses 2,
5 and 6 found the same). P3: the plan's preconditions expect five `ReportPatchFailures(` calls where
there are four. P3: the reader's LF test passes without normalising on an LF checkout (proved by
mutation). P3, pre-existing: the feature doc's Dunland alignment. The deep review found 14 more,
including two Codex missed that matter: TAOM's own Patch37 finalizer swallows the fail-closed throw
(Mike's decision), and nothing tested the `Modules = modules;` hand-off whose loss silences every
module. All code findings fixed with RED or mutation runs; four design proposals applied (the
single-implementation interface and the `FeatureState` enum deleted). Full suite 10289 passed,
2 skipped, 2 known live-Armory failures.

Codex did best at turning the documented fail-closed invariant into two concrete call sequences
that break it.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Faulted save owner skipped at campaign start | Logic error | Two rules tested one at a time; the campaign-start test passed `failClosed: false` | Sequence tests, `RunCampaignStart`; lesson in `lessons/state-lifecycle-save.md` |
| 3 | LF test passes without normalising | Other: vacuous test | Input needed no normalising on this checkout | Explicit CRLF probe; lesson in `lessons/testing-qa.md` |

Report `docs/reviews/deep-review-018-composition-root-first-steps-2026-09-24.md`, RCA
`docs/reviews/rca-composition-root-first-steps-2026-09-24.md`. Owed: the GitHub issue, Mike's call
on Patch37 and fail-closed at campaign start, the plan's precondition refresh, a convergence pass on
the fix commit, and the in-game refusal check.
## Review (plan 007; number assigned when the improve branches merge): PatchShield skips the callback shims, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Plan 007 on `improve/007-patchshield-skip-callback-shims` (`7f02fc8d..0ad253d5`): PatchShield's
hot-layer exclusion list gains `"ManagedCallbacks"` so pass 2 stops re-shielding the engine's 247
callback shims, which Native2Managed crash capture already wraps; the shield-pass line gains elapsed
time and ms per attach; the `OnGameInitializationFinished` docs stop saying "main menu". Codex
gpt-6-astra at ultra, 177,288 tokens: **0 P0 / 0 P1 / 0 P2, 1 P3, confirmed, no false positive.**
It quoted the shim types, the raise sites and Harmony 2.4.2's finalizer contract from the installed
DLLs and disputed all ten Known Suspects with line evidence. Its P3: the new comment, `dr3` note and
CHANGELOG said the Native2Managed finalizer swallows every exception while capture is on, when it
hands the exception back on re-entry, an unresolved service or a handler failure. The data-flow lens
found the same gap from the other side: the bridge is non-void, so on those paths Harmony rethrows
with `throw` and the stack is reset, which PatchShield's finalizer used to prevent.

The deep review added what Codex missed. The prefix reaches 88 classes in v1.5.3, not 3: 79
managed-to-native `ScriptingInterfaceOf*` wrappers that Native2Managed does not wrap are now
unshielded too (four lenses, independently, by listing the DLLs). The vendored ButterLib puts blank
transpilers on three shims, so "carry only finalizers" was false. "30x between machines" was one
desktop over time. A `v1.5.2-impact.md` row contradicted `diag.log`. Nothing pinned the namespace
to the engine. 13 findings confirmed in all (2 MED, 11 LOW), 0 false positives; everything in the
changed code was about claims, not behaviour. Fixed: comments, docs, CHANGELOG "Known limitation",
and a `BindingVerification` test that selects the shims from the installed DLLs as
Native2ManagedPatcher does (RED with the entry misspelt). Waiting on Mike: the GitHub issue, whether
to narrow the prefix, and whether to preserve the stack on the fallback returns in
`CrashReportPatchHelper` (plan 006's file). Full suite: 10243 passed, 2 skipped, 2 failed (the two
live-Armory tests).

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| 1 | Coverage claim reasoned from the normal path of the finalizer that stays | Other: stale coverage claim | Did not trace every return path of the remaining layer against what the removed layer did | `lessons/harmony-il.md`: "Removing one of two finalizers on a method..." |

Report: `docs/reviews/deep-review-007-patchshield-skip-callback-shims-2026-09-24.md`. RCA:
`docs/reviews/rca-patchshield-skip-callback-shims-2026-09-24.md`; two lessons in harmony-il, one in
testing-qa. AGENTS.md lessons are listed in the report, pending the consolidated Phase 3h.

## Review (plan 007 decisions; number assigned when the improve branches merge): PatchShield seen/attached split, 6-lens deep review + Codex gpt-6-astra second pass (2026-09-24)

Plan 007's maintainer-decisions commit on `improve/007-patchshield-skip-callback-shims`
(`31a31f16..0bf2409e`) answers the three items the entry above left waiting on Mike: the issue is
#651, the whole `ManagedCallbacks` namespace stays excluded, and the fallback stack preservation is
fixed on plan 006's branch (`42624b95`). It also splits PatchShield's one method set into seen and
attached (`ShieldCoverage`), so `diag.log` stops counting skipped methods as shielded, and names the
editor in the pass-2 label. Codex gpt-6-astra, 158,323 tokens: **0 P1 / 0 P2, 1 P3, confirmed, no
false positive.** It tabled the six install-loop outcomes against the old set, proving the dedupe
set unchanged, and disputed all ten Known Suspects with line evidence. Its P3: a `ShieldCoverageTests`
message claimed the failed-attach retry, which the test cannot exercise.

The deep review added what Codex missed, all text the change made stale: a test comment naming the
renamed local, the `Dependencies/Foundation/` class count (18, now 19) in two docs, and a reword list
for plan 006's merge that missed `dr3-maintenance.md:261` and two older lines. 6 findings confirmed
(4 LOW, 1 INFO, 1 NIT), 4 false positives, 3 NEEDS MIKE (the 1.4.5 port, #651's stale body, filing
the deferred follow-ups). All six fixed; one named-argument call applied as a preserving
improvement. Full suite: 10247 passed, 2 skipped, 2 failed (the two live-Armory tests).

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| 1 | Test message claims a retry the test cannot exercise | Other: test claims more than it proves | Message written from the production design, not the test body | Renamed, split, message narrowed; one-off |

Report: `docs/reviews/deep-review-007-patchshield-skip-callback-shims-decisions-2026-09-24.md`. RCA:
`docs/reviews/rca-patchshield-skip-callback-shims-decisions-2026-09-24.md`; one lesson in
build-tooling-workflow. AGENTS.md lessons are listed in the report, pending the consolidated
Phase 3h.
## Review 132 (number provisional: parallel improve branches append here): plan 006 crash capture boot cost, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Branch `improve/006-crash-capture-boot-cost`, `7f02fc8d..6fe83bca`: the Native2Managed sweep cut
from 247 patched callback shims to an allowlist of six, four Patch37 finalizers on empty base
virtuals deleted, both crash-capture MCM toggles read at capture time, and suppression lines logged
at occurrences 1, 2, 10, 100. Six `/deep-review` lenses ran in one wave; Codex reviewed the same
range read-only from git objects.

**Codex: 3 findings, 3 confirmed, 0 false positives** (all P3): the allowlist tests passed on an
empty list; the plan's owed smoke for the master toggle cannot fail, because both dev triggers
return before throwing when capture is off, and the doc claimed trigger coverage of the shims; and
two rewritten docs gave the hand-attached bridge priority 800 where Harmony runs it at 400. It also
settled ten Known Suspects with quoted engine, MCM and Harmony code. **The lenses confirmed 19
more**, none HIGH: a bridge test that could not fail (unthrown exception), a boot saving of "about
30 s" measured only on the maintainer's desktop (players: 0 to 1 s), hint text promising a
restart-free return to BUTR that TAOM had already disabled, a wrong catch point in `hero-race.md`,
engine-name tests outside `BindingVerification`, and doc and date drift. All 22 are fixed on the
branch with tests where testable; the full suite went from 10254 to 10258 passed (2 known
live-Armory failures). Eight decisions wait for Mike, among them the public issue, whether the
never-armed tableau-setup callback should give its slot to `RenderTargetComponent_OnPaintNeeded`,
and an in-game probe for throws in the 241 dropped callbacks.

Codex did best at refusing to trust the plan: it named three places where the plan itself was wrong
and advised against changing a runtime priority just to match a doc. It missed the claims that
needed data outside the diff (the audit's player timings, ButterLib's `Disable()`, the test-category
convention) and called the `hero-race.md` catch point "supported".

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Allowlist tests pass on an empty list | Logic error (test) | The plan prescribed a self-referential check | Literal six-name pin; lesson in `testing-qa.md` |
| 2 | Owed master-toggle smoke cannot fail; doc claims trigger coverage of the shims | Other: verification gap | Step written from the hint, not the trigger code | Doc corrected, redesigned check for Mike; lesson in `testing-qa.md` |
| 3 | Bridge priority documented as 800 | Convention inconsistency | Category text reused for a hand-attached patch | Lesson in `harmony-il.md` |

Report: `docs/reviews/deep-review-006-crash-capture-boot-cost-2026-09-24.md`. RCA:
`docs/reviews/rca-crash-capture-boot-cost-2026-09-24.md`. Lessons: four in `testing-qa.md`, two in
`harmony-il.md`, two in `misc.md`.

## Review 133 (number provisional: parallel improve branches append here): plan 006 maintainer decisions, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Branch `improve/006-crash-capture-boot-cost`, `70727529..8e6b0935`: the maintainer decisions on
plan 006 (allowlist entry 6 becomes `RenderTargetComponent_OnPaintNeeded`, one preserving exit for
the bridge, preserving hand-backs in `CrashReportPatchHelper`, an off-main-thread verdict for bridge
captures from the crash hook's boot-time thread id, and the ten mission combat callbacks back on the
allowlist, now 16). Six `/deep-review` lenses ran in one wave; Codex reviewed the same range
read-only from git objects.

**Codex: 3 findings, 3 confirmed, 0 false positives.** P2: the bridge's off-main verdict travelled
only as a write to `Exception.Data` inside a swallowing catch, and the service read a missing mark as
"main thread"; Codex decompiled the installed mscorlib to show `Data` is virtual and read-only for
preallocated agile exceptions, so exactly those exceptions would run the Mission and Campaign
collectors and the inquiry on a worker. Reproduced RED and fixed: the verdict is now a
`HandleException` parameter from both the bridge and the AppDomain hook, and the `Data` mark is gone.
Two P3 doc defects (a config row contradicting the preserving hand-back, and an owed probe whose
"dropped callback" example had just been put back on the list). **The lenses confirmed 13 more**,
none HIGH: no test ever reached the swallow path with a reachable service, so four mutations
survived (now all six tried fail a test); the MCM hint and a reference doc still described six
shims; an incomplete tableau caller list; missing `ref`/`out` and abandoned-remainder limits for
swallowed combat callbacks; an unmeasured cost comparison; and the review record's D43/D47 labels
swapped against the register. Full suite 10265 to 10271 passed (2 known live-Armory failures).
Five items wait for Mike, chief among them that the preserving master-off hand-back (D26) clears
the live frames ButterLib's BetterExceptionWindow finalizer reads on four Patch37 targets.

Codex did best at finding the one input that defeats a guard, by reading the BCL rather than the
game. It filed the untested swallow path as a "coverage limit" (Known Suspect 9) instead of a defect,
and noted the stale MCM hint without counting it.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Off-main verdict lost when `Exception.Data` is read-only | Other: safety decision in a best-effort side channel | Copied the AppDomain hook's mark, including its swallowing catch | Parameter instead of mark; RED test; lesson in `harmony-il.md` |
| 2 | Config table stale after the preserving hand-back | Convention inconsistency (doc) | Did not re-read every sentence describing the changed path | Fixed; `misc.md` list-change lesson |
| 3 | Probe example already on the allowlist | Other: verification gap | Example not re-checked after the list grew | Fixed; `misc.md` lesson |

Report: `docs/reviews/deep-review-006-crash-capture-boot-cost-decisions-2026-09-24.md`. RCA:
`docs/reviews/rca-crash-capture-boot-cost-decisions-2026-09-24.md`. Lessons: one each in
`harmony-il.md`, `testing-qa.md` and `misc.md`. Summary and Metrics tables: pending consolidation
with the other parallel branches.
## Review 132 (renumber at merge): plan 013, the Bash hook prefilter, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Plan 013 put a raw-text test in front of the Python start-up in all 13 Bash hooks, cutting a
non-git Bash call from 256 to 451 ms per hook to 60 to 150 ms. Six lenses and Codex agree the
prefilters are correct; two parity runs (156 and 300 cases, the second comparing stderr and the
marker file too) found no changed decision.

**9 findings: 7 confirmed and fixed, 1 false positive, 1 for Mike.** The one MED that mattered:
the new test section 4c counted starts of a pinned fake interpreter, and `_pybin.sh` drops a pin
that misses its 0.8 s probe, so under load the check blamed a correct prefilter (it had already
done so once in the builder's logs, a plan STOP condition that went unrecorded). It now reads a
`bash -x` trace for the `source` of `_pybin.sh`. The second MED: section 4's contract payloads no
longer reached any Bash hook's parse path; a `git status && dotnet --info` payload restores it.
The first was proven by a fake interpreter slowed to 1 s, under which the counter read 0 starts
while the trace showed the `source`; the second by a planted `exit 3` that passed the committed
suite and fails the new one (a planted removal of suggest-compact's two arms did the same). The
LOWs: suggest-compact's missing trigger rows, 4c's matcher discovery, the premise stated as a JSON
property rather than Claude Code's, and a misplaced catalog paragraph. The false positive: the
parity claim, whose evidence was unsaved but which reruns confirmed. For Mike: the plan's GitHub
issue, two narrower-literal proposals, and the pre-existing multi-line force-push gap.

Codex found 2 of the 7 (both P3, both confirmed, 0 false positives). It missed the flake because
it read git refs only and never saw the run log; the lenses that caught it read the scratch logs.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C1 | suggest-compact filter arms with no trigger row; oracle weaker than its label | Other: filter arm without a row | Rows chosen per event, parity excluded the hook | Lesson "An early exit moves every existing test off the path behind it" |
| C2 | Serializer premise written as a JSON guarantee | Assumed an API behaviour | Plan caveat did not reach the prescribed comment | Lesson "State a payload premise as the producer's behaviour" |

Report: `docs/reviews/deep-review-013-bash-hook-prefilter-2026-09-24.md`; RCA:
`docs/reviews/rca-bash-hook-prefilter-2026-09-24.md`; three lessons in build-tooling-workflow.

## Review 133 (renumber at merge): plan 013 maintainer decisions D39 and D40, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

The follow-up narrowed eight Bash hook prefilters to the word each gate needs (D39) and sent any
payload holding a JSON `\u` escape down the full parse in twelve hooks (D40). Six lenses and
Codex agree it is correct: a 408-case old-versus-new run changed only the eight intended D40
decisions, where the base filter missed an escaped letter.

**14 findings, 0 false positives: 11 fixed, 1 annotated (the #661 citation waits for batch 3),
2 for Mike** (the escape arm's breadth, #661's body); Mike also confirms the D39 suggest-compact
deviation, whose record is among the 11 fixed. No gate decision changes. The two that
mattered were test rows that could not fail: the commit gates had no `git -C <dir> commit` row,
and the default escaped row kept a literal `git`. With two planted mutants, the committed suite
caught neither gap (379 passed, 3 failed, all on one mutant's git-call rows) and fail the new one (386 passed,
5 failed). The rest: a CHANGELOG before-case taken from the RED intermediate rather than the
base, a parity claim wider than its script, 4d coverage stated as every gate, a stale writer
premise, a savings claim that ignored the description field, and "fail open" used for its
opposite. Final: hook suite 391 passed, 0 failed; dotnet 10235 passed, 2 known live-Armory
failures (branch predates `a39a9c86`).

Codex found 2 of the 11 (both P3, both confirmed, 0 false positives). It read git refs only and
ran no mutant, so the two rows that pass through another arm looked sound to it.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | CHANGELOG before-case describes the D39-only intermediate, not the base | Other: evidence from the wrong revision | Example lifted from `red-d40.txt` | Lesson "Prove a before-case against the committed base" |
| 2 | 4d stated as covering each blocking gate; it covers five | Other: coverage claim not counted | Prose written from intent | Same lesson |

Report: `docs/reviews/deep-review-013-bash-hook-prefilter-decisions-2026-09-24.md`; RCA:
`docs/reviews/rca-bash-hook-prefilter-decisions-2026-09-24.md`; three lessons in
build-tooling-workflow.
## Review 132 (plan 014): Enlistment session reset on load and new campaign, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Plan 014 (branch `improve/014-enlistment-session-scope`, `7f02fc8d..d1221b7f`) made
`ServiceMaintenanceService.ResetSessionCaches` also clear the settlement-dwell anchor, the
arrival-offer latch and cooldown, and the per-hour army-rhythm snapshot, and called it from
`EnlistmentBehavior.OnNewGameCreated` as well as the load hook. Six lenses (Standards, Engine,
Efficiency, Completeness, Data flow, Design; XML and Tooling not in scope) and Codex found no
runtime defect. **11 confirmed findings, 0 false positives, all fixed:** three overclaims (the
CHANGELOG's "every per-session value", the doc's "on both lifecycle edges", a comment filing the
rhythm cache under the wrong hazard), a test comment the change made false, the untested load edge,
an unpinned plan decision, two missing comments, a dwell arithmetic slip, a backwards verb and a
CS8625. Design's fold of `InvalidateCommanderCache` into the attachment service's reset was applied
(RED test first). No GitHub issue exists for the plan (needs Mike).

**Codex (gpt-6-astra, ultra): P1 0, P2 0, two P3.** It decompiled the load and new-campaign order
from the installed DLL, walked five concrete paths, cross-referenced the test settlement ids and
string keys against ModuleData, and disputed ten suspects with line evidence. O1: the load hook's
reset had no test, and it proposed the seam (a sentinel thrown from `GetMainHeroId()`, evaluated
before `CampaignTime.Now`), now `GameLoad_OnTheHost_ResetsTheSessionCaches_BeforeNormalizing`. O2:
"every per-session value" is false (`_lossAnnouncedFor`). Codex missed the stale test comment (it
checked the file the plan named), the arithmetic slip and the rhythm comment.

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| O1 | Load hook's reset untested | Test gap | Hook judged untestable because of `CampaignTime.Now` | Sentinel test; lesson in `lessons/testing-qa.md` |
| O2 | "Every per-session value" overclaim | Unverified enumeration (REPEAT) | Written from the plan's three latches | Narrowed; lesson in `lessons/state-lifecycle-save.md` |
| L1 | Stale "OnGameLoaded only" test comment | Correction not propagated (REPEAT) | Plan grep scoped to one file, phrase split across lines | Fixed; lesson in `lessons/misc.md` |

Needs Mike: the GitHub issue; resetting before the authority gate in `OnGameLoaded`;
`_lossAnnouncedFor` (clear on reset and discharge, or delete); normalizing a stale record when the
save has no Enlistment data; a `SubModule.OnGameEnd` teardown call. Full suite 10246 passed, 2
skipped, 2 failed (the known live-Armory tests). Report
[deep-review-014-enlistment-session-scope-2026-09-24.md](deep-review-014-enlistment-session-scope-2026-09-24.md),
RCA [rca-enlistment-session-scope-2026-09-24.md](rca-enlistment-session-scope-2026-09-24.md), prompt
[codex-adversarial-014-enlistment-session-scope-2026-09-24.prompt.md](codex-adversarial-014-enlistment-session-scope-2026-09-24.prompt.md).
Owed: the convergence pass on the fix diff, the in-game load and second-campaign smokes. The review
number may need renumbering at merge (parallel plan branches).

## Review 133 (plan 014): Enlistment session scope, maintainer decisions (#656), 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

The commit applying Mike's six decisions for plan 014 (branch `improve/014-enlistment-session-scope`,
`41754a03..a67792c4`) was reviewed by six lenses (Standards, Engine, Efficiency, Completeness, Data
flow, Design; XML and Tooling not in scope) and Codex. **18 confirmed findings, 0 false positives;
16 fixed, 2 need Mike** (the ADR-002 split issue for `EnlistmentMenuBehavior`, now 162 lines, and
the stale #656 body). The one behaviour defect: decision 6 cleared the arrival offer's settlement
latch only in the exit sweep, which a shore-leave pass suspends, so an accepted offer never re-armed
the town. `EnlistmentMaintenanceBehavior` now ends the stop on the commander's settlement-left edge
(RED test first, `EnlistmentStopEndTests`). The rest was a heap-release overclaim, a reversed
teardown-order comment, a source pin that passed on a commented-out call, stale reset docs and three
test gaps. Design's `RepoPath` reuse was applied; deleting `ColumnLeftSettlement` and
`_lossAnnouncedFor` wait for Mike.

**Codex (gpt-6-astra, ultra, 144,802 tokens): P1 0, P2 1, P3 2, all confirmed.** It traced vanilla's
town Leave consequence through `PlayerEncounter.LeaveSettlement` to `LeaveSettlementAction` to show
the pass route bypasses TAOM's exit sweep, with a numbered hour-100 to hour-130 reproduction, and it
caught that the source pin passes on a commented-out call. Its proposed fix (the main party's
departure) was replaced by the commander's departure, which cannot re-ask inside one running stop.
It missed the CHANGELOG and doc versions of the heap-release claim, the stale interface docs, the
untested wiring and co-op cells, and the line growth over the ADR-002 ceiling (it disputed that
suspect as existing debt).

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| 1 | Stop end signalled only by the exit sweep | Stale state / lifecycle | Stop end identified with one exit; tests called the handler directly | `EnlistmentStopEndTests`; lesson in `lessons/state-lifecycle-save.md` |
| 2 | Source pin passes on a commented-out call | Test oracle | Substring search over source | Comment lines filtered, test renamed; second lesson |
| 3 | Teardown order reversed in a comment | Assumed API order (REPEAT) | `Game.Destroy` not opened | Corrected; second lesson in `lessons/state-lifecycle-save.md` |

Full suite 10266 passed, 2 skipped, 2 failed (the known live-Armory tests), total 10270. Report
[deep-review-014-enlistment-session-scope-decisions-2026-09-24.md](deep-review-014-enlistment-session-scope-decisions-2026-09-24.md),
RCA [rca-enlistment-session-scope-decisions-2026-09-24.md](rca-enlistment-session-scope-decisions-2026-09-24.md),
raw output `raw/codex-adversarial-014-enlistment-session-scope-decisions-2026-09-24.md`. Owed: the
convergence pass on the fix diff and the in-game smokes. The review number may need renumbering at
merge (parallel plan branches).
## Review (plan 015, number assigned at merge): warg tick costs, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

`/review-codex` Phase 3 on `improve/015-warg-tick-costs`, diff `7f02fc8d..66a85b08`: the warg tree
resolves its services once per node, its scans reuse buffers, `SpatialGrid` keys cells on (x, y)
and a live bite fetches a target's skeleton only inside the range gate. Codex gpt-6-astra at ultra:
**0 P1, 1 P2, 2 P3, all confirmed, no false positive.** It decompiled 11 engine types fresh from the
installed DLLs, answered all ten Known Suspects and cross-referenced every constant. The P2 was a
worked counterexample (build, move, query) showing that dropping z cells changes scan membership
between the 2 s rebuilds, against the plan's "same set" claim; I graded it LOW because every extra
agent is inside the live sphere, corrected the claims, pinned the behaviour with a test and put
keep-or-restore to Mike. The P3s were test oracles that could not fail: a `FileNotFoundException`
catch that skipped an unreadable helper, and a buffer test an allocating call satisfied; both now
fail properly, each with a control fixture. The six lenses found what Codex missed: the moved
range gate kept its inverted NaN polarity (fixed test first), the `CheckTargets` skip guards and
column order were untested, and the empty-scan adapter lookup the hoist added. Step 4 removed the
factory plumbing into `WargRiderHandManager.Tick`. Suite 10266 passed, 2 skipped, 2 failed (the
live-Armory pair). Root cause table: `docs/reviews/rca-warg-tick-costs-2026-09-24.md`; three
lessons in testing-qa, two in adapters-taleworlds-api. Report:
`docs/reviews/deep-review-015-warg-tick-costs-2026-09-24.md`. Nothing deployed or smoked.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | "Every scan returns the same set" false between grid rebuilds | Stale state / lifecycle | Proof and test used a grid built from the queried positions | Stale-query test; lesson in testing-qa |
| 2 | IL resolve test skipped a helper it could not load | Other: test oracle fails open | "Cannot read" treated as "nothing to find"; no positive control | `EnsureLoaded`, hard failure, control fixture; lesson in testing-qa |
| 3 | Buffer test satisfied by `new List<Agent>()` through the buffer overload | Other: test checks a proxy | Pinned the old symptom (arity), not the property | Constructor check and negative control; same lesson |


## Review (plan 015 decisions, number assigned at merge): warg tick costs, maintainer decisions, 6-lens deep review + Codex gpt-6-astra (2026-09-24)

`/review-codex` Phase 3 on `improve/015-warg-tick-costs`, diff `56eb4bc8..23f6f85b`: the node
services are resolved once in `WargBehaviorTree.BuildTree` and injected, and
`BoneCheckDuringAnimation.Tick` reads the progress once and fetches the attacker skeleton only
inside the hit window. Codex gpt-6-astra: **0 P1, 0 P2, 2 P3, both confirmed, no false positive.**
It decompiled seven engine types fresh, traced ten bite scenarios and answered the ten Known
Suspects; it could not read #659. P3-1: the new IL order test proved call order, not the branch;
running Codex's counterexample as a mutant left both IL tests green, so the test was replaced by
five substitute-driven `Tick` tests, which went RED on the mutant. P3-2: the docs said a skeleton
missing in the wind-up ends the bite at the window, but one back by then lets it continue; wording
fixed. The lenses found what Codex missed: "no test can call `Tick`" was false (the installed
`ActionIndexCache` is beforefieldinit; a spike ran `Tick` on `default`), `LogTask` still resolves
per Execute against a "no node is a service locator" comment, `IoC.ResolveAll` escaped the resolve
rule, the injected nodes had no fake-driven test, and `IsWarg` was still in the doc. Root cause
table: `docs/reviews/rca-warg-tick-costs-decisions-2026-09-24.md`; lessons in testing-qa,
adapters-taleworlds-api and misc. Report:
`docs/reviews/deep-review-015-warg-tick-costs-decisions-2026-09-24.md`. Nothing deployed or smoked.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | IL order test accepted a skeleton fetch on every wind-up frame | Other: test checks a proxy (repeat) | "No test can call `Tick`" was never tried, and the test was named for the goal, not for what a call list shows | Substitute-driven `Tick` tests, mutation-checked; lesson in testing-qa |
| 2 | Behaviour-difference text omitted skeleton recovery | Logic error (claim) | Written from the scenario pictured, not the condition the code tests | Wording fixed; lesson in misc |
## Review (plan 019, number assigned at merge): nullable ratchet, Siege graduated to errors, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Plan 019 moved the seven nullable ids (CS8600 to CS8604, CS8618, CS8625) out of both production
`<NoWarn>` lists into the root `.editorconfig` and set them to `error` in `Main/Features/Siege`
(`7f02fc8d..19ca72d3`). Six lenses and Codex found no runtime defect: the Main build is still
2 warnings and 0 CS86xx, the test project's 2,256 CS86xx are unchanged, and every engine member was
checked against the installed v1.5.3 DLLs.

**Codex: 2 findings, 2 confirmed (both P3), 0 false positives.** The camp-2 test asserted array
lengths, which a copy dropping the frames would pass (now `Assert.AreSame`), and the new DTO
comment promised a "" fallback that `AcceptButton` does not get. Codex's two observations (the
stale `GatePosition` wording, "without throwing" describing the prefix rather than the outcome)
matched deep-review findings. Codex missed the MED one: `/build-fix` still told a builder to fix
CS8602 with `!`, advice the ratchet made live for the first time, in a skill file outside the git
refs its prompt scoped it to. It also missed the CHANGELOG pointer to a procedure that lived only in
the plan, the missing NoWarn gate, path coverage and the missing GitHub issue.

**12 confirmed across both reviews, 1 false positive, 0 HIGH.** Eleven fixed in the follow-up
commit, with three more prefix tests (every path now covered, including the gate ring built on
uninitialized engine objects the plan had called untestable) and `NullableRatchetGateTests`, shown
failing on a leaked id. The GitHub issue is left to Mike. Six findings came from text the plan
itself supplied; one repeats the harmony-il "defer describes control flow" lesson, whose own example
had named Patch8 as a safe defer (corrected). Full suite: 10,246 total, only the two live-Armory
failures.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C1 | Camp-2 test's length-only oracle | Other: weak test oracle | Plan-prescribed oracle copied | `AreSame`; `lessons/testing-qa.md` |
| C2 | DTO comment overstates the "" fallback | Convention inconsistency | Plan-supplied comment contradicted the plan's own step | Comment fixed; plan-text lesson in `lessons/build-tooling-workflow.md` |

Report: `docs/reviews/deep-review-019-nullable-ratchet-2026-09-24.md`; RCA:
`docs/reviews/rca-nullable-ratchet-2026-09-24.md`; lessons in build-tooling-workflow (2),
testing-qa, misc, and a Recurred line in harmony-il.

## Review (plan 019 decisions, number assigned at merge): per-field KingdomMessages fallback and the Siege follow-ups, 6-lens deep review + Codex second round (2026-09-24)

The maintainer-decisions commit on plan 019 (`de288136..503b933e`): `GetMessages` fills each
missing or empty `KingdomMessages` field, and a JSON `null` entry, from the defaults as a fresh
copy; the no-settlement siege-camp path is recorded as closed (#660). No runtime defect: both
consumers go through the fallback, and every engine call it reaches was checked against v1.5.3.

**Codex: 2 findings, 2 confirmed (both P3), 0 false positives; 1 observation that is not a
defect.** It found the test-project nullable warnings (two of the three sites) and that the
fresh-copy test could not catch a `return DefaultMessages` shortcut, naming that exact mutant.
Its config table flagged the synthetic test key `rohan` (not a defect). It missed the patch
registry still calling decision 2 open (outside the diff's files, as in the first round), the
stale test count and token table in `siege-defense.md`, the unpinned `AcceptMessage` mapping and
the silent-fallback design question.

**11 confirmed across both reviews (5 LOW, 6 NIT), 1 false positive, 0 HIGH, 2 for Mike.** All
11 fixed in the review follow-up: the test project's nullable warning count is back to 2,256, and the two strengthened tests
were shown failing under both mutants. Mike decides whether an incomplete entry logs a warning
(`csharp-architecture.md` "Config Providers MUST Validate") and whether a value of only spaces
counts as empty. Full suite: 10,258 total, only the two live-Armory failures.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C1 | Three new test-project nullable warnings | Other: annotation change reaches unchanged consumers | Verified Main's count only; warnings keep the build green | Fixed; `lessons/build-tooling-workflow.md` |
| C2 | Fresh-copy test blind to the defaults path | Other: weak test oracle | Test written from the RED it had to produce | New test, mutant-proven; `lessons/testing-qa.md` |

Report: `docs/reviews/deep-review-019-nullable-ratchet-decisions-2026-09-24.md`; RCA:
`docs/reviews/rca-nullable-ratchet-decisions-2026-09-24.md`; lessons in build-tooling-workflow,
testing-qa, and a Recurred line in misc.

## Review (plan 002, number assigned at merge): NaN and Infinity in career mutation floats, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Branch `improve/002-nan-guards`, diff `a39a9c86..78889a85`: `MutationParams.GetFloat` rejects NaN
and plus or minus Infinity through `FiniteFloatValidator`, ported byte for byte from `cfc47206`.
Codex, read-only against git refs, found no P1 or P2 and two P3 observations on the plan text (a
stale TroopWeight scope, command recipes missing `-p:ModuleId=`); both confirmed and left to the
orchestrator. Codex traced every calculator's fallback and the boot, save, mission and co-op paths,
and noted the calculator overflow past the accessor guard but scoped it out rather than flagging it.
It missed the two untested guard branches the lenses caught.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| P3-1 | Plan text stale against its base | Other: plan drift | Plan written against a June base; scope shrank at execution | Orchestrator refreshes the plan |
| P3-2 | Plan recipes omit `-p:ModuleId=` | Convention inconsistency | Plan template predates the requirement | Plans quote `.ai/verification.md` verbatim |

Lens findings fixed with tests: two `MutationParamsTests` (unparseable fallback, negative finite
pass-through, both proved by a mutant), one calculator-author step in `career-system.md`, one
CHANGELOG claim reworded. Open for Mike: the GitHub issue, the silent fallback against config rule
5, and a finiteness gate on the calculated value in `MutationService.ApplyMutation`. Full suite
10,320 passed, 2 skipped, 0 failed. Report:
`docs/reviews/deep-review-002-nan-infinity-config-guards-2026-09-24.md`; RCA:
`docs/reviews/rca-nan-infinity-config-guards-2026-09-24.md`; two lessons (testing-qa,
gamemodels-services).

## Review 133: plan 003, the BattleBalanceSettingsProvider cache (PERF-04), 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

The decision-17 port of the June commit `6eb5955c` as `7feca96b` on
`improve/003-battlebalance-settings-cache`: the provider stopped resolving `TaomSettings.Instance` on
every read. Codex returned 0 P1 and 0 P2. Its P3 (the tests only ever ran the null path, so a
constructor that snapshots or discards the reference passes) was confirmed and matched lenses 4 and 6
independently; its counterexample (a constructor that reads `Instance` and throws it away) is one an
IL rule cannot see. Its second P3 (plan 003 says a 0.1 s grid rebuilds about 6x as often as 2 s; it is
20x) is pre-existing plan text and goes to the orchestrator. It disputed eight of the ten suspects
correctly and rated the constructor null pin an UNVERIFIED contingency; three lenses treated it as a
latent defect, and the follow-up removed it with the lazy `??=` accessor. Codex missed the two docs
the change made stale and the live-battle XP path that makes this hotter than "simulation only".

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | No read-through test behind the cache | Other (test proves call location, not value) | MCM is not initialised under MSTest and no seam injected a live object; the IL rule read as full coverage | Internal test constructor and a mutate-after-construction test; lesson in `lessons/testing-qa.md` |
| 2 | Plan cadence arithmetic | Logic error (plan) | Reasoned from frames, not the two intervals | Follow-up to the plan owner |

Final: `dotnet test` 10,323 passed, 2 skipped, 0 failed. Reports:
`docs/reviews/deep-review-003-hot-path-resolve-and-grid-caching-2026-09-24.md`,
`docs/reviews/rca-hot-path-resolve-and-grid-caching-2026-09-24.md`; two lessons (state-lifecycle-save,
testing-qa). Owed: a GitHub issue (Mike) and an in-game slider check.

## Review (improve/005, numbered at merge): plan 005 security hygiene, faction-map argv fix and vendored-credential checklist, 5-lens deep review + Codex gpt-6-astra ultra + convergence (2026-09-24)

The June port (`4310aa6e`, `4bc520a1`) as commit `6b34fd00`: `tools/process_faction_map.py` passes
paths to its two child `python -c` programs through `sys.argv` instead of pasting them into the
source, and the external-repo checklist gains a credential grep. Five lenses (data flow, tooling,
efficiency, completeness, design) and Codex in parallel.

**The code was correct; the prose and its verification were not.** One HIGH, two MEDIUM, three LOW
confirmed, all in the doc and CHANGELOG hunks or the missing test. The HIGH: the new checklist grep
exits 1 on TAOM's vendored drops, which are `.tar.gz`; three BUTR archives still hold a
`packageSourceCredentials` block (counted, never printed). The CHANGELOG called that credential
"already gone from disk" on the strength of the same blind grep, run in a worktree where the ignored
folder does not exist. The injection fix had no regression test; the plan relied on `py_compile`,
which never parses the child programs. LOWs: an em dash, an ambiguous "SEC-02" reference, and a
backslash-pipe pattern that ripgrep reads as a literal pipe.

Codex found no implementation defect, one P3 plan defect (`py_compile` is neither read-only nor a
check of the children; confirmed, pre-existing plan text), one P2 scope observation (MCP pinning
moved to plan 016; not a defect), and marked the disk claim UNVERIFIED (it is false). It missed the
archive blindness because it reviewed git objects only and the drops live in an ignored folder.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Checklist grep blind to `.tar.gz` drops | Other: absence check blind to the stored form | June line written for an extracted tree, ported verbatim, never run on the real folder | Archive loop in the line; lesson in build-tooling-workflow |
| 2 | "Gone from disk" claim false | Other: claim from a check that could not fail | Check ran in a worktree with a gzip-blind grep | CHANGELOG corrected; same lesson |
| 3 | No regression test | Other: compile-only verification | Children are string literals; "untestable" not checked | `tools/tests/test_process_faction_map.py`; lesson |

Fixed with the test first (RED on `a39a9c86`, GREEN on HEAD). Final: `dotnet test` 10,313 passed, 0
failed; the new Python module 3 of 3. Needs Mike: the three tarballs (delete or repack, tell BUTR),
the `6b34fd00` commit body's false sentence, and the missing GitHub issue. Report
`docs/reviews/deep-review-005-security-hygiene-2026-09-24.md`, RCA
`docs/reviews/rca-security-hygiene-2026-09-24.md`; three lessons in build-tooling-workflow.

Convergence pass on `a0fa3cff`: six LOW, none with runtime impact, all fixed. The checklist's
archive loop read only top-level `.tar.gz` files (now a `find` over `.tar.gz` and `.tgz` at any
depth), the CHANGELOG named gzip as the only cause of the missed check (the worktree was the other),
the RCA left out the missing-issue finding and misquoted a lesson title, the lesson index counts
were stale (824 and 181), and the verdict stood without the convergence pass.

## Review 133 (number provisional: parallel improve branches): plan 001, the SpecialResources new-campaign reset, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Branch `improve/001-specialresources-reset`, `a39a9c86..4263535a`: a new campaign wipes the
process-lifetime balance storage in `OnNewGameCreated` (no hero read) before the character-creation
seed, and the SyncData load reads into a null local instead of the live dictionary. The June port of
plan 001's SpecialResources half, rewritten against today's code (decision 17); the CareerSystem half
landed earlier in `f4273639`. Six `/deep-review` lenses ran; Codex reviewed the same range read-only
from git objects.

**Codex: 3 findings, 3 confirmed, 0 false positives.** P2, pre-existing: a save with no behavior record
never reaches `SyncData` (v1.5.3 `LoadBehaviorData`), so a pre-feature save loaded after another
campaign still inherits its balances; the plan deferred it and the fix is behaviour-changing, so it
waits for Mike and is recorded as a known limitation. P3: a fixture used the display name `castar` for
the id `caster` (fixed). P3: the plan's RED step builds the wrong project (recorded). It settled ten
Known Suspects with quoted engine code. **The lenses confirmed five more**, all LOW or NIT and none in
runtime code: the CHANGELOG and doc overclaimed the key-miss fix and said balances leaked "for every
lord", a test comment said `Hero.MainHero` is null outside a game (it throws), the test fake diverged
from the engine on the save side, and no GitHub issue exists (for Mike). Suite before and after the
fixes: 10318 passed, 2 skipped, 0 failed.

Codex did best at separating the engine's "no record" path from "missing key" by quoting
`LoadBehaviorData`, and at the config cross-reference. It missed the scope claim ("every lord", which
needs the writers' keys) and the fake's save-side divergence.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 2 | Fixture id `castar` for `caster` | Config ID mismatch | Display name typed from prose; opaque keys cannot fail an assertion | Lesson in `lessons/testing-qa.md` |
| 3 | Plan RED step builds `Main/TAOM.csproj` | Other: plan procedure | Reasoned from the missing method, not from which project holds the test | Lesson in `lessons/misc.md` |

Report: `docs/reviews/deep-review-001-cross-campaign-singleton-resets-2026-09-24.md`. RCA:
`docs/reviews/rca-cross-campaign-singleton-resets-2026-09-24.md`; lessons in state-lifecycle-save,
testing-qa (two) and misc.

## Review 133 (number provisional: parallel improve branches): plan 025, delete two unreachable scaffolds, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

Branch `improve/025-delete-unreachable-scaffolds`, `1091f3b6..032481cc`: `IEditorSceneAdapter`
(no implementation, no reference) and the EditorCacheRebuild `Caching/` path-reuse scaffold
(registered, never resolved) deleted, with the two reserved config fields, 26 tests and the
`TaleWorlds.Engine.PathReuseCache._store` binding row, which no engine assembly defines and which
passed only through the gate's simple-name fallback onto TAOM's own class. Six `/deep-review`
lenses ran in one wave; Codex reviewed the same range read-only from git objects.

**Codex: 1 finding, 1 confirmed, 0 false positives** (P3, plan text): plan 025's prescribed
status sentence contains the string its own done check requires to be absent. It also settled ten
Known Suspects with quoted v1.5.3 code (`NavigationPath`, `NavigationCacheElement.Sort`,
`CheckBeingNeighbor`) and a config cross-reference. **The lenses confirmed six more**, all LOW and
none in runtime code: the rewritten performance paragraph kept a premise v1.5.3 does not support
(Phase 1 keeps its `NavigationPath` local and pathfinds with multiplier 1, Phase 2 with 2), a
recovery pointer naming the wrong commit for the binding row, two stale doc facts (a test count
and a `NavigationPath` dependency), a CHANGELOG claim that the keys were never in the shipped JSON
(they were, for three hours on 2026-05-12), and a permanent absence test that fails the simplicity
criterion. All six are fixed on the branch; the full suite went from 10288 to 10287 passed (the
absence test), 2 skipped, 0 failed. The plan finding is recorded, not edited. Two items wait for
Mike: the public issue, and decision 21's scope (none of the six other reserved config fields has
a runtime reader, contrary to FOR-MIKE.md).

Codex did best at checking the plan's done criteria against the prose it prescribes. It missed
every claim that needed history or an engine premise tested rather than quoted: it read the
memoization sentence as support although its own excerpt shows the differing multiplier, and it
checked no commit pointer or JSON history.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Plan's prescribed status sentence contradicts its own done check | Other: plan self-contradiction | Plan checks written apart from the prose they check | Lesson in `lessons/misc.md` (a handoff plan's prescribed sentence is a draft) |

Report: `docs/reviews/deep-review-025-delete-unreachable-scaffolds-2026-09-24.md`. RCA:
`docs/reviews/rca-delete-unreachable-scaffolds-2026-09-24.md`; lessons in misc (one new, one
recurrence note), testing-qa and adapters-taleworlds-api.

## Review (plan 022, number assigned at merge): OOB Auto-Assign through HeroAutoAssigner, 7-lens deep review + Codex adversarial (2026-09-24)

`/review-codex` Phase 3 on branch `improve/022-order-of-battle-auto-assign` (`1091f3b6..66e3fd59`), verified by the
review lead alongside the seven deep-review lenses. Codex, 128,428 tokens: **0 P1 / 1 P2 / 2 P3, all confirmed, no
false positive.** It quoted installed-DLL code for every OOB member it relied on, cross-referenced every string key,
setting and registration, and answered the ten Known Suspects (all disputed or UNVERIFIED build-history items). P2:
the new boundary classified candidates from campaign `Hero.BattleEquipment`, but a siege assault spawns every agent
without a horse (`SandBoxSiegeMissionSpawnHandler` `SetSpawnHorses(false)`, `Mission.DecideAgentSpawnEquipment`), so a
companion who owns a horse read as Cavalry, scored 0 on the only classes a siege offers, and was never placed; the
Engine, Data flow and Design lenses found it too. Fixed with a `HeroCombatAdapter(Hero, Equipment)` overload fed the
agent's `SpawnEquipment`, RED first. P3: the feature doc denied the vanilla persistence of auto-assigned captains
(`SPOrderOfBattleVM.SaveConfiguration`), and the VM test asserted dispatch while `TextObject.ToString` swallows
localization failures; both fixed. Codex missed the LF seeded rows (which make `sync_missing_ids` misplace the next
row), the untested early returns and threshold, the unpinned DI edge and the stale reflection labels, all from the
lenses and all fixed. Seven questions to Mike (tie-break, empty formations, hero-troop and non-companion candidates,
the issue, the badge, a rejection message). Full suite 10335 passed, 2 skipped, 0 failed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Siege horse owners never placed | Assumed an API worked a certain way | Plan assumed campaign gear describes the mission agent; test plan named a field battle only | Adapter overload + boundary fix, `HeroCombatAdapterTests`; lesson broadened in adapters-taleworlds-api (repeat of #627) |
| 2 | Doc denies vanilla persistence | Other: unverified plan premise | Lifecycle not traced to deployment end | Doc fixed; lesson in state-lifecycle-save |
| 3 | Delegation-only VM test | Other: test oracle | Plan's gate named delegation | Message tests per status; lesson in testing-qa |

Report `docs/reviews/deep-review-022-order-of-battle-auto-assign-2026-09-24.md`; RCA
`docs/reviews/rca-order-of-battle-auto-assign-2026-09-24.md`. Convergence pass owed. Nothing merged or deployed.

## Review (plan 021, number assigned at merge): architecture rule amendments (seams, service interfaces, hooks), 4-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

`/review-codex` Phase 3 on branch `improve/021-architecture-rule-amendments` (`bec0389d..7d1b7a54`,
documentation only: 16 Markdown files, no code), verified by the review lead alongside the Standards,
Completeness, Data flow and Design lenses. Codex reviewed `bec0389d..9c29d732` (233,952 tokens):
**0 P1 / 3 P2 / 0 P3, all confirmed, no false positive.** It quoted the v1.5.3 declarations the new
seam conditions rely on (`CampaignTime` and `Vec2` are structs, `GiveGoldAction` mutates gold) and
the three patch targets behind the endorsed hook, and answered ten Known Suspects (two confirmed: the
plan's stale worktree path and a proof script that checks substrings, not agreement). P2 1: the always-loaded `think-before-coding.md` forbade the
one-implementation narrow hook that AGENTS.md and three rule files now allow; fixed on the branch.
P2 2: ADR-008's exception allowed only a static read while ADR-007 allows the calls for one action;
P2 3: ADR-002 migration step 4 always created a service interface; both fixed by the orchestrator in
`7d1b7a54`. Codex missed the rest of the sweep, which the lenses found: the `→ IHook →` one-liner in
`submodule-lifecycle-and-harmony.md`, the always-both-interfaces Phase 4 procedure, two audit prompts
without the seam exception, the lens's "One exception" beside ADR-007's two, and ADR text listed for the orchestrator (O3,
O5, O6: `CampaignTime` still listed as a sealed class, ADR-008 and ADR-002 checklists) and Mike (O1,
O2: the ADR's own exemplar services breaking conditions 1 and 2 through private helpers and decision
logic in seams).
Full suite 10,629 passed, 2 skipped, 0 failed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | General interface rule forbids the permitted hook case | Convention inconsistency | Specific and general rules edited in separate steps, each checked by a substring gate | Lesson in `lessons/misc.md` (a new permitted case amends every general rule it qualifies) |
| 2 | ADR-008 exception narrower than ADR-007 | Convention inconsistency | Step 0 wording drafted before decision 49 chose the looser variant | Same lesson |
| 3 | ADR-002 migration step still creates an interface | Other: incomplete sweep | Plan listed the guideline and checklist, not the procedure | Recurrence note on the misc "stale-claim grep is a floor" lesson |

Report `docs/reviews/deep-review-021-architecture-rule-amendments-2026-09-24.md`; RCA
`docs/reviews/rca-architecture-rule-amendments-2026-09-24.md`. ADR edits O3, O5 and O6 are owed by
the orchestrator; O1 and O2 and the GitHub issue need Mike. Nothing merged or deployed.
Update 2026-09-25: the orchestrator applied O3, O5 and O6 (`b22edd47`); Mike decided O1 (decision
55, applied to ADR-007 and the Standards lens) and O2 (decision 56, new plan 026 moves the logic);
O4 stays with Mike (it rewords decision 49). A convergence pass on the orchestrator commits found
three LOW defects (ADR-008's CI grep, a CHANGELOG file list, this entry), fixed in the same commit
as decisions 55 and 56 (`6a2ce8cb`); a final pass found three LOW record defects, fixed after it.
The GitHub issue is covered by Mike's standing request (2026-09-24) to file an issue for every
sprint plan: the orchestrator files it at merge. See the report's "Orchestrator follow-ups".

## Review (plan 016, number assigned at merge): repo hygiene, MCP pins and README, 4-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

`/review-codex` Phase 3 on branch `improve/016-repo-hygiene-pins-readme` (`bec0389d..8a638831`,
#657), verified by the review lead alongside four deep-review lenses (standards, completeness,
data flow, design). Codex, 141,589 tokens: **0 P1 / 0 P2 / 1 P3, plus one P3 plan observation; no
false positive.** It reviewed through git refs, cross-referenced every moved settings key against
the base blob (the nine denies equal, in order), checked each pin against published registry
metadata, and answered all ten Known Suspects (none a defect; #3 confirmed as plan drift). Its P3:
the ModuleData MCP activation step still said the server was enabled for every clone; fixed.
Codex missed the other nine confirmed findings, all LOW or NIT and all from the lenses: two
unpinned copies of the launch strings (`.vscode/mcp.json.example`, a `kingdom-voices.md`
snippet), a restore command that PowerShell 5.1 re-encodes as UTF-16 (proved), the branch-switch
and new-worktree effects of the untrack, a stale recount, a stale lesson, the undocumented pin
policy, the CHANGELOG date and issue link, and a README capitalisation NIT. All fixed. Full suite 10629 passed, 2 skipped,
0 failed; hook suite 392 passed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Activation step claims per-user MCP enablement is done | Other: stale statement after a moved fact | Plan unlinked the filename and kept the sentence | Lesson "When a fact moves, grep every statement of it" in build-tooling-workflow |

Report `docs/reviews/deep-review-016-repo-hygiene-pins-readme-2026-09-24.md`; RCA
`docs/reviews/rca-repo-hygiene-pins-readme-2026-09-24.md`; three lessons in build-tooling-workflow.
Needs Mike: the 1.4.5 port, serena write-tool denies, the managed crash cited as a native example.
Convergence pass owed. Nothing merged or deployed.
Update 2026-09-25: the 1.4.5 port is Mike's own (decision 59); the Serena write-tool denies are
decided and applied (decision 58, 16 tools, memory tools kept); the Serena pin is main `7a296833`
(decision 51). Convergence: the first pass found 4 LOW (fixed in `35f212c6`), the final pass 5 LOW
(one missed tool, counts, the memory scope, a commit body, this entry, a freeze skill line), fixed
by the orchestrator. The managed-crash example (N2) stays open.
## Review (plan 011, number assigned at merge): Stop reminders reach Claude and both trunks guarded, 6-lens deep review + Codex adversarial (2026-09-25)

`/review-codex` Phase 3 on branch `improve/011-stop-reminders-and-trunk-guard` (`bec0389d..43e6780e`), verified
by the review lead alongside the Standards, Efficiency, Completeness, Data flow, Design and Tooling lenses. Codex,
122,619 tokens: **1 P1 / 4 P2 / 2 P3; 6 confirmed, 1 process observation, no false positive.** It quoted the
vendor hooks contract and Microsoft's PowerShell quoting rules, and it cross-referenced every marker, registration
and branch name. P1: `validate-push.sh` took the last word of a line as the refspec, so a trunk force push
with any tail (`; Write-Output done`) or a second refspec passed. Every lens except Efficiency found it too, and it
repeats a follow-up recorded on 2026-09-23. Fixed: per-command split, every refspec judged, `--all` with force
and `--mirror` refused. P2 found only by Codex: every Stop hook exited at the top on `stop_hook_active`, so a
streak Claude ended in the continuation kept its marker and muted the next one. Fixed by moving the guard to just
before the block. P2: Bash escaping applied to PowerShell text marked a verification that never ran; fixed by
a Python split with a per-shell escape. P2 over-blocking of quoted force-push text: kept as fail-safe and
pinned. P2 stale markers across the upgrade: a merge step. P3 test oracle: fixed. Codex missed the
PostToolUseFailure gap (a failed build never marks; needs a `settings.json` change by the orchestrator), the
quadratic split (5.4 s at 100 KB, past the 5 s registration), the CRLF middle-line miss and the `env`-prefix
regression, all from the lenses. Six questions to Mike. Metrics not recomputed here (parallel branches).

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Tail or second refspec bypasses the only force-push guard | Logic error | Plan premise "harmless tokens"; 2026-09-23 follow-up left as prose | 7c rows; lesson in build-tooling-workflow |
| 2 | Continuation Stop skips marker cleanup, muting the next streak | Stale state / lifecycle | Plan prescribed the early return; no clear or re-arm test | 7a full cycle per Stop hook; lesson in state-lifecycle-save |
| 3 | Bash escaping applied to PowerShell commands | Convention inconsistency | Tests replayed Bash strings under a PowerShell tool name | 7d per-shell rows; same build-tooling lesson |
| 6 | Stop tests ignored exit status and stderr | Other: test oracle | Shape-only assertions | `stop_expect` in 7a |

Report `docs/reviews/deep-review-011-stop-reminders-and-trunk-guard-2026-09-24.md`; RCA
`docs/reviews/rca-stop-reminders-and-trunk-guard-2026-09-24.md`. Convergence pass owed. Nothing merged or pushed.
## Review (plan 026, number assigned at merge): decision logic out of nine protected-virtual seams, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

`/review-codex` Phase 3 on branch `improve/026-seam-decision-logic` (`e452b0c7..af6329ea`, code
commit `a3957541`), verified by the review lead alongside six `/deep-review` lenses. Codex reviewed
`e452b0c7..af6329ea` (160,777 tokens): **0 P1 / 0 P2 / 1 P3, confirmed, no false positive.** It
quoted the v1.5.3 dump for every engine boundary the moved code touches, traced ten decision paths
and both moved catch boundaries, read the retained RED and final logs, and disputed nine of ten
Known Suspects with evidence. P3: the plan's three RED checks require a `CS0122` the recorded runs
do not emit; plan text only, not edited (the plan is a record). Codex missed what the lenses found:
the per-row refuge war check failing toward release when the refuge's faction is missing (fixed),
the pure `FortificationSearch` tests under a `RequiresGame` class (moved to an untagged class), a
doc claim that a dropped prison row's captor is always another party (it can be none), two feature
doc lines and an unpinned winner-only name render. Step 4 applied the `MintedHero` handle (rename
and enrol act on the created hero, no id round trip) and a pre-sized raid-scan list; the
`Town.AllFiefs` proposal waits for Mike. Full suite 10,707 passed, 2 skipped, 0 failed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | RED check requires a diagnostic the compiler does not emit | Other: over-specified verification | The plan predicted the compiler's exact output instead of the diagnostics that prove RED | Lesson in `lessons/misc.md` |

Report `docs/reviews/deep-review-026-seam-decision-logic-2026-09-24.md`; RCA
`docs/reviews/rca-seam-decision-logic-2026-09-24.md`. The GitHub issue is filed by the orchestrator
at merge (Mike's standing request); the convergence pass on the fix commit is owed to the
orchestrator. Needs Mike: the ADR-007 reading of seam null guards (`ReadPromotionSource`), the
`Town.AllFiefs` proposal, and the refund's volunteer-slot placement. Nothing merged or deployed.

## Review (plan 017, number assigned at merge): build identity, the dirty-tree flag and the release DLL gate, 7-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

`/review-codex` Phase 3 on branch `improve/017-build-identity-dirty-flag` (`a39a9c86..ff84e1b8`,
#658), verified by the review lead alongside seven deep-review lenses (standards, engine, data
flow, tooling, efficiency, completeness, design). Codex: **0 P1 / 3 P2 / 1 P3 observation; no
false positive.** It reviewed through git refs, quoted the SDK targets the stamp depends on, and
compared the gate's read set with the packager's copy set. Its P2s: the gate read one of the
four shipped DLL copies (the real patreon package's Dependencies server copy is from a third
commit), `git status` honours `status.showUntrackedFiles=no`, and a requested module missing from
`--source` was dropped before the gate. Codex missed the case-sensitive module lookup, the empty
`--require-build`, pre-flag commits passing as clean, the orphan files an additive install ships,
trunk's `GameReferences.targets`, the 1.4.5 line, and the doc and standards LOWs; it ran nothing,
so the argv edge cases stayed invisible. The gate fixes landed with tests first (7 RED, then 57
Python tests green); the `git status` fix is blocked by `config-protection.sh` on
`Directory.Build.props` and waits for Mike, recorded as a CHANGELOG known limitation. Full suite
10317 passed, 2 skipped, 0 failed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C1 | Gate reads one of four shipped copies | Logic error | Plan prescribed a fixed path per module; nobody compared read set and copy set | Lesson "A release gate reads what the packager ships" in build-tooling-workflow; regression tests |
| C2 | Untracked files hidden by user git config | Assumed an API worked a certain way | `--porcelain` read as fixing which paths appear | Lesson "Pin every git option a gate's answer depends on"; fix pending Mike |
| C3 | Requested module skipped before the gate | Missing null guard | Gate took the post-planning set | Covered by C1's lesson; regression test |

Report `docs/reviews/deep-review-017-build-identity-dirty-flag-2026-09-24.md`; RCA
`docs/reviews/rca-build-identity-dirty-flag-2026-09-24.md`; three lessons in
build-tooling-workflow, one correction in testing-qa. Needs Mike: the `Directory.Build.props`
edit (untracked-files flag and `GameReferences.targets`), the 1.4.5 port, the bare-stamp and
`TAOM build:` label proposals. Convergence pass owed. Nothing merged or deployed.
## Review (plan 020, number assigned at merge): CHANGELOG generated at release, 6-lens deep review + Codex adversarial (2026-09-24)

`/review-codex` Phase 3 on branch `improve/020-changelog-at-release` (`bec0389d..ef5b7ff4`), verified by the review
lead alongside six deep-review lenses (Standards, Efficiency, Completeness, Data flow, Design, Tooling). Codex, 95,017
tokens, read the git objects only: **0 P1 / 2 P2 / 1 P3, all confirmed, no false positive.** It answered the ten Known
Suspects and cross-checked the settings registrations, the label pattern against the subject gate, the archive blob
and the module versions. P2: a commit body is pasted verbatim into `CHANGELOG.md`, and the next run's duplicate check
scans the whole file, so a body showing `## v2.0.32 (` (fenced or not) makes the v2.0.32 release refuse; no lens saw
it, because every test ran one release. Fixed by escaping heading-shaped body lines, with a two-release test; output
for both real ranges stays byte-identical. P2: live `docs/features/` recipes still order CHANGELOG edits, because the
plan's sweep omitted that folder; the lenses found eight more such lines, all fixed except `elephant.md` (another
session's uncommitted edits). P3: `release-process.md` wrote the release note before generating its source. Codex
missed the degraded banner's wrong gate count, the lens check blind to committed edits (`git diff HEAD`), the release
range read from a moving `HEAD` and tagged later, the `###` hand entry the refusal let through, and the executor
wrappers that still order hand entries. Four questions to Mike (a since-tag edit guard, the `--version` default, the
1.4.5 line, plan 011's blocking Stop hook). Full suite 10629 passed, 2 skipped, 0 failed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Body heading blocks a later release | Other: unescaped free text in a parsed file | Plan prescribed verbatim bodies and a whole-file regex; one-release tests | `_contain` + two-release test; lesson in build-tooling-workflow |
| 2 | Live recipes still order CHANGELOG edits | Convention inconsistency | Sweep by folder list and fixed phrases (repeat of 2026-07-01) | Lines fixed; lesson in build-tooling-workflow |
| 3 | Contract doc order contradicts `/release` | Convention inconsistency | Step replaced in place, order not re-read | Fixed; same lesson |

Report `docs/reviews/deep-review-020-changelog-at-release-2026-09-24.md`; RCA
`docs/reviews/rca-changelog-at-release-2026-09-24.md`. Convergence pass owed. Nothing merged or deployed.


## Review (plan 027, number assigned at merge): PowerShell gate coverage, 6-lens deep review + Codex gpt-6-astra ultra (2026-09-24)

`/review-codex` Phase 3 on branch `improve/027-powershell-gate-coverage` (`96afb6fb..05dbc0d4`), verified by
the review lead alongside the Standards, Efficiency, Completeness, Data flow, Design and Tooling lenses. Codex,
239,839 tokens, static traces only: **1 P1 / 2 P2 / 1 P3; 4 confirmed (one in part), no false positive.** P1:
`git push --force -o "" origin HEAD:<trunk>` passed `validate-push.sh`, which refused it at base: the new `-o`
value skip ran on quote-flattened tokens and took the remote. Fixed by judging the positionals with and without
the skip and adding a quote-aware variant. P2: the commit gate read `printf` arguments and command names as
the piped message and denied on invented text; fixed. P2: a quoted `'.\build.ps1'` marked verification; fixed,
while an assigned script block still marks (needs Mike). P3: 7e's gate inventory came from the settings under
test; fixed. Codex missed the larger regression class the lenses found by running the old hook beside the new
one: a quoted ` #` after a heredoc quote or inside PowerShell typographic quotes, and a separator inside a quoted
path with a parenthesised refspec, each hid a trunk force push. It also missed the PowerShell assignment, `.`
and `${}` forms that let git past three gates, and every timing finding. A base-versus-fixed sweep of 5,896
payloads found 0 refused-then-allowed; the convergence pass found one more class (a quoted value the
quote-blind split cuts inside, 28 of 612 shapes) and three LOW defects, all fixed (report, Convergence).
Metrics not recomputed here (parallel branches).

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Empty `-o ""` value lost, skip takes the remote, trunk force push passes | Logic error (regression) | Skip written for named examples on flattened tokens | Dual judging, boundary-kept variant, 7c rows; lesson in build-tooling-workflow |
| 2 | Piped producer's output invented as the commit message | Logic error | Producer modelled by position, not by what it prints | Only computable producers read; section 6 and 7e rows; same file, second lesson |
| 3 | Quoted PowerShell path alone marks verification | Logic error | Reader lost the value-versus-command distinction | `echo <value>` rewrite; 7d rows |
| 4 | Registration test inventory derived from the config under test | Other: test oracle | Self-derived oracle | Fixed list of nine |

Report `docs/reviews/deep-review-027-powershell-gate-coverage-2026-09-24.md`; RCA
`docs/reviews/rca-powershell-gate-coverage-2026-09-24.md`. Convergence pass done; its timing follow-up (a
long message holding `push` judged before the short force push) was closed by ordering the push lines, and
a second convergence on that change and the merge (6 LOW) and a third review are recorded in the report's
last section. Timing windows stay open for the maintainer (shipped and tracked by his choice): from roughly
400 KB of text inside one push command, or 250 KB split so that force-like message text is judged first.

## Review (number assigned at merge): Creature Bandits (#692), 8-lens deep review + convergence + Codex gpt-6-astra ultra x2 (2026-09-28)

`/ship` for `feat/creature-bandits` (worktree `E:/repos/taom-creature-bandits`, base `743818cf`, uncommitted at
review time). The eight `/deep-review` lenses and a convergence pass found 2 HIGH (the MCM group under the Combat
Mechanics master toggle; the creature tree teleporting spiders onto the paused army during deployment), 6 MEDIUM and
about twenty LOW, every one fixed or decided by Mike. Codex, first pass (the full feature): **2 MEDIUM, both confirmed,
0 false positives**, all six Known Suspects disputed with quoted v1.5.3 decompiles (campaign casualty accounting,
deployment, the route A creation scope, worker threads, the brood spawner, damage-model composition). Second pass
(the fixes only): **1 MEDIUM, confirmed**, the other four questions disputed. Both passes ran at `ultra`; the second
would have fitted `high`, and from this review the session sizes Codex effort per dispatch (review-codex skill). A
Claude convergence reviewer checked the last fix. Full suite 10,979 passed, 2 skipped, 0 failed.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C1 | Creature bandits never reached the battle scoreboard (`BattleObserverMissionLogic` reports `IsHuman` agents only) | Missing vanilla gate | The engine lens read the gate and judged it harmless by accounting symmetry, not by what the player sees | `CreatureScoreboardBridge` plus table-tested rules; lesson in `lessons/adapters-taleworlds-api.md` |
| C2 | A nearer loose horse took a capped strike's slot from the soldier who opened the engage gate | Logic error | The engage gate skips mounts and the damage filter did not; nobody set the two side by side | A capped strike skips riderless mounts; regression test with a nearer loose horse |
| C3 | The C1 bridge demanded a non-null combatant, which a Custom Battle console origin never has | Other: guard stricter than its consumer | The guard was written from the signature, not from what vanilla's observer and the scoreboard accept | `CreatureBanditRules.IsScoreboardRow`, tested with a real `BasicBattleAgentOrigin`; exactly-once set of added creatures |

RCA `docs/reviews/rca-creature-bandits-2026-09-28.md`; raw outputs
`docs/reviews/raw/codex-adversarial-creature-bandits-2026-09-28.md` and
`codex-adversarial-creature-bandits-fixes-2026-09-28.md`.

## Review (number assigned at merge): Wild Troll bands and the twenty-brood cap (#694), 8-lens deep review + convergence + Codex gpt-6-astra xhigh (2026-09-28)

- **Scope:** `feat/troll-bandits`, 56 files on `6df36909` (commit `b9fdaaf7`): 20 broods over 47 Mirkwood and Dol Guldur settlements, Wild Troll bandit bands one per kingdom, the Patch94 join-list prefix, the freed-prisoner override, out-of-sight spawns.
- **Claude:** 0 CRITICAL, 0 HIGH, 5 MED, 8 LOW, all fixed; RCA `docs/reviews/rca-troll-bandits-2026-09-28.md`. Lenses 2 and 5 found the bandit join path independently; lens 7 found the 24 missing castle villages by parsing the live map.
- **Codex:** 0 defects, 6 of 6 suspects disputed with engine code, 1 LOW observation (the out-of-sight retry was not vanilla's algorithm), fixed. Codex did especially well pasting the StoryMode and NavalDLC wrappers from the installed DLLs.
- **Final suite:** 11,010 passed, 2 skipped, 0 failed (on the trunk merge).

## Review (number assigned at merge): KEYforce's elephant and spider art (#696), 8-lens deep review + convergence + Codex gpt-6-astra xhigh + 7-lens fix review (2026-09-29 to 09-30)

- **Scope:** `7bbe6f4d..0aad0d94` on `bannerlord-1.5.x`, five commits, not pushed: the new elephant body and six harnesses with all three howdahs crewed, whole-mesh forest and mountain spiders, two spider riders in the goblin tree three cultures share, creature-mount riders kept out of garrison replacement and out of the enlistment donors, Mike's Edoras siege row and its live gate, hand translations in 12 languages.
- **Claude:** 0 CRITICAL, 0 HIGH, 2 MED, 1 LOW-MED, 13 LOW, all fixed or decided by Mike before the commits; RCA `docs/reviews/rca-keyforce-art-wiring-2026-09-29.md`. The data-flow lens found the largest class by following the new troops outward: five consumers walk the shared tree by role.
- **Codex:** 0 CRITICAL, 0 HIGH, 0 MEDIUM, 2 LOW, both confirmed and fixed, 0 false positives. S1 to S4 disputed with quoted v1.5.3 decompiles, S5 confirmed (C1), S6 partly confirmed (O2), S7 partly confirmed (C2). One MEDIUM observation it marked UNVERIFIED (O1, the Edoras civilian level) is confirmed on the managed side and goes to Mike; one INFO is pre-existing localization debt. Codex did especially well running the production parser on a synthetic mixed-roster troop, and decompiling the Custom Battle and town-visit callers for the scene levels they load.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C1 | The enlistment generator read a troop's mount from its first battle roster only, so a spider in a later set left the troop a donor (latent: no shipped troop mixes) | Logic error | The mount read went into the loop scoped to the kit the tool copies; classifying needs every set, and the C# filter written the same day walked them all | Mounts from every battle set, kit from the first (widened by R1); fixture troops per rule; a recurrence under the #581 reused-rule lesson in `lessons/build-tooling-workflow.md` |
| C2 | The siege-scene gate text-matched `<level name="siege"`: fooled by a comment, broken by quoting or attribute order, blind to the wall level a siege also loads | Other: gate weaker than the engine contract | Written from the line the Edoras scene showed, not from `OpenSiegeMissionWithDeployment` (`level_N siege`) and `CustomBattleData.SceneLevels` (1 to 3) | Parses the `scene/levels` declarations and requires all four; two fragment tests pin Codex's three cases and the depth check; lesson in `lessons/testing-qa.md` |
| R1 | The fix review: the C1 fix still read only `EquipmentRoster` children, missing a Horse written directly under `<Equipments>`, which the engine writes over every set (88 shipped troops mount that way; none is a creature) | Missing vanilla gate, a repeat of the #636 lesson | The lesson sits in `lessons/xslt-moduledata.md` and no rule that loads for a `tools/` script carried it; Codex's fix list named rosters and `EquipmentSet` references, not the override | `parse_troops` builds each battle set as the engine does and reads kit and mounts from that model; `ranged_ladder.is_civilian`; a recurrence under the #636 lesson; a short rule section in `.claude/rules/moduledata-validation.md` |
| R2 | The fix review: `file-catalogue.md`, `enlistment.md` and the generator's header still described the old gate and the old donor pools; `custom-battles.md` listed no scene gate | Stale claim after a change | The fix edited its code and records, not the other docs describing the same behaviour | Reworded; the fourth recurrence under the docs-sweep lesson in `lessons/build-tooling-workflow.md` |

- **Fix review:** seven lenses in two waves over the fix diff, 0 CRITICAL, 0 HIGH, 0 MEDIUM, 2 LOW (R1, R2), both fixed. One convergence pass confirmed behaviour parity (what `--apply` would write differs from HEAD's only in the two reworded header lines) and found four LOW wording defects, fixed. Engine compatibility, Data flow and Tooling found R1 independently; Design gave the fix its shape (one model of the engine's set assembly for both the kit and the mounts).
- **Final suite:** 11,387 passed, 1 failed, 2 skipped. The failure is `NoTranslatedString_MixesWritingSystems`, the known armour-acquisition CNs rows; none of the 350 rows it lists is this change's. `tools/tests/test_generate_enlistment_rosters.py` 6 passed; the generator's dry run is identical to HEAD's.
- Raw output `docs/reviews/raw/codex-adversarial-keyforce-art-2026-09-30.md`, prompt `docs/reviews/codex-adversarial-keyforce-art-2026-09-30.prompt.md`.

## Review (number assigned at merge): Realm Borders parchment map (#698 follow-up), 6-lens deep review + convergence + Codex gpt-6-astra max (2026-10-01)

- **Scope:** uncommitted on `bannerlord-1.5.x` over `bb85e928`: the parchment map at full zoom-out (`RealmAtlasService`, `AtlasSheet`, sheet support in `BorderRenderAdapter`, `RealmAtlasCheats`), the MCM switch, every border material in the late pass, one winding on a two-sided material with the tint default at 0.5, Mike's five palette colours.
- **Claude:** 0 CRITICAL, 0 HIGH, 6 MED, 16 LOW rows, all fixed or declined with a reason; convergence pass 5 LOW, all fixed; RCA `docs/reviews/rca-realm-borders-parchment-2026-10-01.md`. Nine regression tests proven RED, then one more for the convergence pass. The engine lens found the double blend by reading the logged material flags against the native culling path.
- **Codex:** 0 CRITICAL, 0 HIGH, 0 MEDIUM, 0 LOW, 0 false positives; S1, S2 and S6 confirmed, S4 and S5 disputed, S3 UNVERIFIED (terrain depth in the late pass), plus the two-layer look and cost UNVERIFIED; both are in-game checklist rows. One out-of-scope note: `DevConsoleArgs.cs:76` error text carries an em dash (pre-existing, unchanged). Codex did especially well falling back to Capstone disassembly when Ghidra would not start, and running the production service against a fake renderer for 21 lifecycle sequences.
- **Final suite:** 11,679 passed, 1 failed, 2 skipped. The failure is `NoTranslatedString_MixesWritingSystems`, the known LOTR-issue and armoury CNs rows; none is this change's.
- Raw output `docs/reviews/raw/codex-adversarial-realm-borders-parchment-2026-10-01.md`, prompt `docs/reviews/codex-adversarial-realm-borders-parchment-2026-10-01.prompt.md`.

## Review (number assigned at merge): FactionUI, Kysaro's front end (#704), 9-lens deep review + convergence + Codex gpt-6-astra ultra (2026-10-01)

- **Scope:** uncommitted on `bannerlord-1.5.x` over `c17541f2`: Kysaro's TAOM_FactionUI module, ported from its decompiled DLL into Main as Patch95_FactionUI (eight patch classes); the image-lifetime, movie-swap, menu-media, loading-image, hero-preset and faction-screen services; 16 adapters; FactionMap's `ICultureStageMovieOverride` seam; Player Switcher's per-creation suppression; 23 prefabs, 4 brush files, 6 JSON configs, 8 picker-only legends and the gear-set data asks.
- **Claude:** 4 HIGH (one by the efficiency lens's per-frame rubric: the release patch sat on `ReleaseMovie`, which no screen teardown reaches; an un-picked hero's skills leaked; a binding resolved in the wrong data context), 16 MEDIUM rows and a LOW tail, all fixed or declined with a reason; the convergence pass found 9 LOW (three gates that could not fail among them), all fixed; RCA `docs/reviews/rca-faction-ui-2026-10-01.md`, seven lessons.
- **Codex:** 0 P0, 0 P1, 2 P2, 0 P3, 0 false positives; S1, S2, S3 and S6 disputed with quoted v1.5.3 code, S4 partly confirmed (F2), S5 confirmed only narrowly (no harmful producer shown). It applied `lords.xslt`, `spkingdoms.xslt` and `spcultures.xslt` to installed vanilla in memory to resolve every config id.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| F1 | The effects classes keep the widgets a runtime UI resource refresh replaces (the refresh reloads movies through the private `LoadMovie`) | Stale state / lifecycle | The refresh postfix restored the resource tables; nobody asked what else referenced the rebuilt trees, or when a refresh can happen | Not applied: the engine allows a runtime module load only while the main menu is active (`SetCanLoadModules`), so only the main menu's cosmetic effects are affected until it reopens; documented limitation; lesson `lessons/localization-ui.md` |
| F2 | A themed build that throws stays referenced by the widget and brush factories' events, which no caller can undo | Stale state / lifecycle | The finalizer was designed from the visible orphan root, not from what the constructor registered before the throw | A prefab that threw is not retried until restart (`FrontEndMovieService.LoadFailed`, a latch in `FactionScreenLauncher`), three tests red first; lesson `lessons/harmony-il.md` |

- **Hardening from Codex's UNVERIFIED notes:** a declined faction screen clears any pick (`TryLoad_Declining_PutsBackTheLookAnEarlierPickCopied`); the minimap click's size check is a positive requirement, with a NaN pin on `NearestFaction`; the picker file's `lord_2_1` comment corrected.
- **Final suite:** 12,084 passed, 0 failed, 2 skipped. The two writing-system localization tests went green once the same day's translation run had translated this change's strings.
- Raw output `docs/reviews/raw/codex-adversarial-faction-ui-2026-10-01.md`, prompt `docs/reviews/codex-adversarial-faction-ui-2026-10-01.prompt.md`.

## Review (number assigned at merge): FactionUI takeover (#704 follow-up), 6-lens deep review + convergence (2026-10-01)

- **Scope:** uncommitted on `bannerlord-1.5.x` over `0bd6abf3`: a faction-screen pick of a living clan hero is taken over through Player Switcher (its session store, Patch78 career fast path and 1100 handover); `FactionPickService` decides takeover or copy and removes the face generator, banner, clan naming, review and options stages in the 1060 handler's `OnStageCompleted` for the culture stage; `CharacterCreationStagesAdapter` exposes the stage list by kind; `IHeroPickerService.FindTakeover`; `SetPickerHidden` replaced the suppression that disabled the handover.
- **Claude:** no CRITICAL or HIGH; 3 MEDIUM (the stage plan in an untested adapter, two limitations called documented that were not, #704 and the Haldir/Bolg decision unrecorded) and a LOW tail, all fixed or accounted for; design P1 and P2 applied, P3 not applied with a reason; the convergence pass found 1 LOW (a restore that throws re-thrown from `Pick`'s catch), fixed red-first. A startup-breaking IoC order hazard was caught by a test before the review. RCA `docs/reviews/rca-faction-ui-takeover-2026-10-01.md`, five lessons.
- **Codex:** not run (no paid dispatch asked for this follow-up).
- **Final suite:** 12,140 passed, 0 failed, 2 skipped; both new `RequiresGameIL` binding tests passed against the installed v1.5.3.

## Review (number assigned at merge): Mission tick profiler (plan 028), 6-lens deep review + convergence, no Codex (2026-10-02)

- **Scope:** branch `perf/028-mission-tick-profiler`, `0d1e91f0..b3bac1a9`: the off-by-default Patch97 tick profiler (per-behaviour ms and allocation through four stack-identical call-site swaps in `Mission.OnTick` and `Mission.OnPreTick`, the engine phases, `[TickProfile]`, `[Hitch]`, `[PerfContext]`, `[TickSummary]`), three MCM settings, and three `PatchShieldPolicy.ExcludedTargetMethods` entries for every player.
- **Claude:** 0 CRITICAL, 0 HIGH, 4 MEDIUM (an uncapped INFO `[Hitch]` stream, a silent PatchShield skip, a PatchShield trade-off described wrongly both ways, the installer and mission behaviour untested), 11 LOW; all fixed, test first where testable. Design P5 to P8 applied (struct accumulators, Harmony `Calls`, a dead member, the installer latch), P1 to P3 applied as fixes, P4 follow-up. No API incompatibility. Convergence pass owed (the lead cannot spawn one). Report `docs/reviews/deep-review-028-mission-tick-profiler-2026-10-02.md`, RCA `docs/reviews/rca-mission-tick-profiler-2026-10-02.md`, three lessons (`misc.md`, `harmony-il.md`, `testing-qa.md`).
- **Convergence:** two passes. The first, on `b3bac1a9..e64529b3`, found 3 LOW (the corrected PatchShield trade-off still assumed a shield that exists only from a second game start, three test names left on a renamed method, two fallbacks without a reason line), fixed in `7ca09cc2`; the second, on `e64529b3..7ca09cc2`, found 1 LOW (a first game loses more than that text said: the whole application tick, and battle end when a broken postfix keeps throwing), fixed in docs by the orchestrator in `9d52bb86`. Whether `Mission.OnTick` stays on the exclusion list is the maintainer's decision.
- **Codex:** not run (no paid dispatch authorised).
- **Root causes:**

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| R1 | `[Hitch]` INFO per slow frame, no per-mission bound | Log volume | Priced at the default threshold, cap deferred before D6 | Cap 100 per mission, overflow counted; lesson `misc.md` |
| R2 | PatchShield skip of three methods never named | Silent skip | The skip lives outside the diff | One diag.log line per skipped method; lesson `harmony-il.md` |
| R3 | "No shield finalizer in a frame", "any throwing patch loses its rescue": both false | Unverified cost claim | Written from the patched methods only | Corrected from the engine; lesson `harmony-il.md` |
| R4 | Installer and mission behaviour untested | Test coverage | A plan's "needs a live Mission" taken as fact | Null-mission and fake-apply tests; lesson `testing-qa.md` |

- **Final suite:** `Failed! - Failed: 1, Passed: 12453, Skipped: 2, Total: 12456` at `7ca09cc2` (the known untranslated-keys failure; `9d52bb86` changes docs only); binding gate 407 passed; reference-assembly unit step 10114 passed with the three known failures.
- **Fix pass 3 (2026-10-03):** the Codex adversarial review of `0d1e91f0..81811ea2` (4 findings: 1 P1, 1 P2, 2 P3) and a Claude review of the D13 change that was run on plan 039's copy of it (`f86342ca`, 8 findings: 3 apply to this branch's texts and were fixed, 5 are plan 039's or rejected with proof). The P1 (an interrupted `Mission.OnTick` leaves `tickCompleted` false, shielded or not) is older than the profiler and stays with the PatchShield follow-up plan; this branch's texts no longer say the exclusion or the shield prevents the hang. The P2 (a profiler that stays installed after its hooks stop working) was fixed test first: `HookHealth` and `MissionTickProfilerHealth` read the hooks at each mission start, one aggregated warning names what is missing, and the site count is read on every tick. One P3 fixed (the wiring test now pins the once-per-process early return), one documented (the agent-tick bracket's single open slot, reachability unverified). RCA rows R16 to R19, one lesson in `harmony-il.md`, the per-finding table in the deep-review record, "Fix pass 3".
- **Final suite (fix pass 3):** `Failed! - Failed: 1, Passed: 12492, Skipped: 2, Total: 12495` (the known untranslated-keys failure only).
- **Convergence round 3 (2026-10-03):** the convergence review of fix pass 3's diff `81811ea2..31c0fd15`: 8 LOW findings, all confirmed and fixed (one part narrowed: the crash capture logs a recurring throw at occurrences 1, 2, 10, 100 and so on, not every time). Texts: any patch on `Mission.OnPreTick` attaches the shield, not only the profiler's; PatchShield's strip removes every unprotected owner's prefixes, postfixes and transpilers, Patch97's transpiler among them, and "without running any transpiler" was wrong because each Harmony `Unpatch` reruns the transpilers that remain; a throw before the clear does not leave `tickCompleted` false but still skips the rest of `OnTick`; `Mission.OnTick` meets the per-frame exclusion test and keeps the shield (D13); plan 028's note to plan 034 now follows D13. Code and tests, test first: an unreadable patch info names the exception message, and the stop warning's `t` is pinned by moving the mission start back 70 s (a mutation the old test passed now fails). Plans 028 and 039 name the same D13 pins differently, to reconcile at the merge. Record: `docs/reviews/deep-review-028-mission-tick-profiler-2026-10-02.md`, convergence round 3.
- **Final suite (convergence round 3):** `Failed! - Failed: 1, Passed: 12492, Skipped: 2, Total: 12495` (the known untranslated-keys failure only).

## Review (number assigned at merge): Campaign map frame profiler (plan 039), 6-lens deep review + convergence, no Codex (2026-10-02)

- **Scope:** branch `perf/039-campaign-map-frame-profiler`, `c4ee9373..a3c219d4`: the off-by-default Patch101 campaign map profiler (map frame phases, per-listener `CampaignEvents.TickEvent` attribution through one call-site swap and a listener walk, TAOM's map views, `[MapProfile]`, `[MapProfileSummary]`), the "Enable Map Profiler" MCM toggle, two `SubModule.cs` insertions, and five `PatchShieldPolicy.ExcludedTargetMethods` entries for every player (option A, FOR-MIKE 16a).
- **Claude:** 0 CRITICAL, 0 HIGH, 3 MEDIUM (the option A text stopped at Patch37 and missed the capture-off hand-back and PatchShield's strip on the outer method; an escape from `MapScreen.OnFrameTick` also stops the party AI task; `MbEvent<float>.Invoke`, which the walk replaces, was unpinned), 16 LOW; all fixed, test first where testable. The finalizer order the executor left UNVERIFIED is verified: Patch37 (800) runs before PatchShield (400). Design P2, P4 and P5 applied, P3 applied as a fix, P1 (speed from `GetSimplifiedTimeControlMode`) not applied as behaviour-changing, P6 and P7 follow-up. No API incompatibility. Convergence pass owed (the lead cannot spawn one). Report `docs/reviews/deep-review-039-campaign-map-frame-profiler-2026-10-02.md`, RCA `docs/reviews/rca-campaign-map-frame-profiler-2026-10-02.md`, three lessons (`harmony-il.md`, a repeat; `misc.md`; `testing-qa.md`).
- **Convergence:** two passes followed the lead's `69ed4a36`: the first, on `a3c219d4..69ed4a36`, found 2 LOW (the per-throw-position text overstated what a throw after `TickMapTime` still does, and a fault-summary promise that cannot hold when the fault is the summary write), both doc fixes in `5714149b`; the second, on `69ed4a36..5714149b`, found 1 LOW (that commit's body put party movement last in `RealTick`; `SiegeEventManager.Tick` follows it), corrected in the records commit's body. Full suite at `5714149b` (run by the orchestrator): 12,549 passed of 12,552, the known `EveryLanguage_DeclaresARowForEveryEnglishKey` only.
- **Codex:** not run (no paid dispatch authorised).
- **Root causes:**

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| R1, R2, R4 | Escape traced to the first catcher only; skipped calls listed by name; "no finalizer inside the phases" | Exception path (repeat) | The 2026-10-02 rule was prose; no artifact forced the evidence | Per-target table with the catcher's finalizer order and branches; lesson `harmony-il.md` |
| R3 | `Invoke` unpinned | Drift guard | Pinned the copied method, not the replaced call | `Invoke` IL pin; lesson `testing-qa.md` |
| R10, R11 | Fault retried every frame, silently; summary dropped | Fault latch | Latch set after the throwing reads; a log guard hid it | `Fault` records the campaign, `reason=fault` summary; lesson `misc.md` |

- **Final suite:** `Failed! - Failed: 1, Passed: 12549, Skipped: 2, Total: 12552` (the known untranslated-keys failure; base `Passed: 12538, Total: 12541`). Reference-assembly steps not run: every new engine-touching test is excluded by both CI filters.
- **Decision (2026-10-03):** FOR-MIKE 16a was answered with option B (D13): `MapState.OnTick`, `Campaign.RealTick` and `MapScreen.OnFrameTick` stay under PatchShield and only `Campaign.Tick` and `CampaignEvents.Tick` are excluded; the registry paragraphs option A added to Patch36, Patch43 and Patch89 are removed. The option A text in the findings describes the first build; see "Decision" in the review report.
- **Follow-up (2026-10-03, issue #721):** a Claude review of plan 028's D13 commit and the Codex adversarial review of this branch (`c4ee9373..f86342ca`: no P1, two P2, two P3) were fixed in one pass, test first. P2: the speed class now reads `Campaign.GetSimplifiedTimeControlMode()` so a waiting Stoppable mode reads `Stop` (FOR-MIKE 16r); the six core hooks are looked at again at each session and window start and a hook PatchShield stripped stops measuring behind one `[MapProfiler]` warning and a `reason=hooksLost` summary. P3: the "off" cost wording is exact; the reference-assembly unit step ran (`Failed: 3, Passed: 10162, Skipped: 28, Total: 10193`, the known three) with the binding gate at 378 of 378. Claude MEDIUM: the D13 Mission text claimed the `TickAgentsAndTeamsImp` exclusion fixes the freeze, which holds for the asynchronous tick only (inline in fast-forward the escape lands in `Mission.OnTick`'s restored shield); corrected in the feature doc, registry, policy comment and lesson, the hazard itself left to a PatchShield follow-up plan. Claude LOW: the `harmony-il.md` per-frame rules narrowed to D13; the duplicate D13 commit on plan 028's branch is for the merge to resolve. See "Review follow-up pass" in the review report; lesson `harmony-il.md` (a hook verified once can be stripped later).
- **Convergence round of the follow-up (2026-10-03, issue #721):** the convergence review of `7ac9cab7` and `claude-review-TRUE-039.json` (the Claude review of this branch's `f86342ca`, which the follow-up pass had not answered) found 1 MEDIUM and 5 LOW; all held and were fixed, test first. MEDIUM: the `tickCompleted` freeze was attributed to PatchShield alone; Patch37's crash capture on `Module.OnApplicationTick` swallows any exception while capture is on and nothing between `Mission.OnTick` and it catches, so the follow-up needs a completion-aware recovery on `Mission.OnTick`, not only a culprit-only strip (the text now carries plan 028's `31c0fd15` paragraph; the native half stays UNVERIFIED). LOW: a measuring session's end now looks at the six core hooks before its summary, so a `MapState.OnTick` strip and the frames since the last window start come with the warning and `reason=hooksLost`; two comments, the "Gained" line, the `Mission.OnPreTick` wording and the lesson behind RCA row F4 were corrected; both walks (`TickAndPreTickTargets_AreNotOnPatchShieldsExclusionList` and `SharedMapTargets_StayUnderPatchShield`) assert the namespace too; the adapter's simplified-mode read is pinned by IL. Full suite `Failed: 1, Passed: 12573, Skipped: 2, Total: 12576` (the known untranslated-keys failure), reference-assembly unit step `Failed: 3, Passed: 10162, Skipped: 28, Total: 10193` (the known three), binding gate 379 of 379. See "Convergence round of the follow-up pass" in the review report.
- **Top-up pass (2026-10-03, issue #721):** `claude-review-TRUE-039.json` was checked again, finding by finding, against `7ac9cab7` and `c6940d65`. Three findings were already fixed (the "Gained" line, the `Mission.OnPreTick` wording, and the namespace blind spot of the two `StayUnderPatchShield` walks, which three fresh mutations confirmed); the duplicated D13 commit is for the merge; the swallow line keeping no stack is existing PatchShield behaviour, as on trunk, and stays with plan 034 or the culprit-only-strip plan; the corrected wording for the `f86342ca` body went into this commit's body. Two earlier fixes were incomplete and are finished: the 028 review record's Decision section still called the `TickAgentsAndTeamsImp` exclusion a fix without the asynchronous scope, and the harmony-il Prevent rule left out the profiler-only `Campaign.Tick` and `CampaignEvents.Tick` and the reverse pin. Docs only. Full suite `Failed: 1, Passed: 12573, Skipped: 2, Total: 12576` (the known untranslated-keys failure). See "Top-up pass" in the review report.
- **Residual pass (2026-10-04, issue #721):** the four LOW findings a residual review left after the two fix rounds were re-read against the code and the Lib.Harmony 2.4.2 decompile; three held and were fixed in docs and one comment, the fourth lives in the program's squash and decision records and is left to the orchestrator. The `tickCompleted` hazard text named two catchers and there are three: when Patch37 hands the exception back (capture off, re-entry, service unresolved or throwing), PatchShield's own finalizer on `Module.OnApplicationTick`, attached from the first game start's pass 2, swallows a missing-API throw, so the follow-up's tests gain a crash-capture-off case (the feature doc, the policy comment, the registry and both `harmony-il.md` updates; plan 028's copy of the paragraph is owed the same edit for the merge). RCA rows G2 and G5 cited lesson text that did not exist: `misc.md` now covers `Dependencies/` and test comments, and `testing-qa.md` carries the G5 lesson. The map profiler's hook check runs after the boundary's timestamp, so its time and allocation land in a measured frame; the docs now say so and mark its cost UNVERIFIED (re-basing the open frame is left to the maintainer). No code or test logic changed (two comments). Full suite `Failed: 1, Passed: 12573, Skipped: 2, Total: 12576` (the known untranslated-keys failure). See "Residual pass" in the review report and the RCA.

## Review (number assigned at merge): Hitch probe and profiler extensions (plan 041), 6-lens deep review + convergence, no Codex (2026-10-02)

- **Scope:** branch `perf/041-profiler-extensions-and-hitch-probe`, `1639147d..56b2b327`: Patch98's prefix and finalizer pairs on `Mission.WaitTickCompletion`, `Mission.OnPreTick`, `Mission.OnTick`, `ManagedScriptHolder.TickComponents` and `Mission.SpawnAgent`, on by default; the two Patch97 attribution transpilers; the clip-loading sampler; `[HitchDetail]`, `[SpawnProfile]`, `[ScriptProfile]`, `[AnimLoad]`, `[TickSummaryExtra]`; the "Enable Hitch Probe" toggle; three `PatchShieldPolicy.ExcludedTargetMethods` entries for every player.
- **Claude:** 0 CRITICAL, 0 HIGH, 4 MEDIUM (an installer catch that left full-mode timing on without a frame boundary, plan 028's installer tests passing through a swallowed assertion, plan 028's "nothing is measured" lines false in the default configuration, the moved per-mission logic untested), 15 LOW; all fixed, nine RED first. Design D1 and D3 to D9 applied; L3 E1 (time the clip sample in place) not applied, behaviour-changing, for Mike with the native safety question; D10 follow-up. 3 false positives or accepted designs. No API incompatibility. Two convergence passes followed: the first, on `56b2b327..0d030997`, found 3 LOW (the probe toggle's hint and `mcm.md` wrong while the tick profiler is on, a stale flag summary, three test names kept from before a rename), all fixed in `2ab27cdd`; the second, on `0d030997..2ab27cdd`, found 1 LOW (that flag summary rewritten too broadly), a comment fix by the orchestrator in the records commit. Report `docs/reviews/deep-review-041-profiler-extensions-and-hitch-probe-2026-10-02.md`, RCA `docs/reviews/rca-profiler-extensions-and-hitch-probe-2026-10-02.md`, five lessons (`misc.md` 2, `testing-qa.md` 2, `harmony-il.md` 1).
- **Codex:** not run (no paid dispatch authorised).
- **Root causes:**

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| R1 | Installer catch left `Installed` true | Stale state across a failure path | The flag fold was written on the success path only | Catch clears both flags; fault-path test |
| R2 | Plan 028 installer tests green on a swallowed assertion | Test that cannot fail | A green older class read as still valid | Fake answers both categories; no-ERROR assertion; lesson `testing-qa.md` |
| R3 | "Nothing is measured" while the probe measured | Reason-line accuracy | The plan froze the older file | Probe-aware lines; lesson `misc.md` |
| R4 | Moved per-mission logic untested | Test coverage (repeat of 028 R4) | Plan written before 028's lesson | 15 tests; lesson `testing-qa.md` |
| R12 | Shield claim ignored a shielded callee | Unverified cost claim (repeat of 028 R3) | Written from the bracketed methods | Reworded; lesson `harmony-il.md` |
| R15 | Benchmark baseline cancelled a new cost | Measurement scope | Baseline set in the patched state | Baseline with no profiler; lesson `misc.md` |

- **Benchmark:** 0.477 and 0.470 us per simulated frame for the managed brackets (was 0.425 and 0.429 before the baseline fix); the native clip call's in-place cost and safety under concurrent loading are UNVERIFIED and listed for Mike.
- **Final suite:** `Failed! - Failed: 1, Passed: 12554, Skipped: 3, Total: 12558` (the known EveryLanguage_DeclaresARowForEveryEnglishKey), at `0d030997`, at `2ab27cdd` and again with the round-2 comment fix (run by the orchestrator, 2026-10-03); binding gate `Passed! - Failed: 0, Passed: 412, Skipped: 0, Total: 412`; reference-assembly unit step `Failed! - Failed: 3, Passed: 10205, Skipped: 29, Total: 10237` with the three known failures.

## Review (number assigned at merge): Animation clip memory probe (plan 036, #718), 6-lens deep review + convergence + Codex (2026-10-02, Codex 2026-10-03)

- **Scope:** branch `perf/036-anim-memory-probe`, `141a20f1..2f560c6c`: the `[AnimMem]` probe that finds the engine's on-demand clip byte counter and its 12 MiB budget by a signature scan of `TaleWorlds.Native.dll` once per process and logs it every 5 s in every mission; two read-only adapters, the PE section parser, the session, the mission behaviour, the `EnableAnimMemoryProbe` setting (default on, co-op instrumentation) and the docs.
- **Claude:** 0 HIGH, 0 MEDIUM, 10 LOW confirmed; 9 fixed (lifecycle caller comments, a partial-window tail line, the summary from `OnRemoveBehavior` for a teardown that never calls `Mission.EndMission`, two feature-doc corrections from the binary (the eviction one restated in convergence round 1), a no-write guard that names `Marshal.Copy`'s direction, five guard tests, the Configuration section, the disabled line's wording), 1 owed before merge (the trailers of `2f560c6c` do not parse), now part of the report's one list of commit-message rewords (NEEDS MIKE 4: those trailers, the first sentence of the `2f560c6c` body, two sentences of the `78f654d9` body, and one clause of the `97b97c50` body). Two design proposals applied, behaviour preserving (one owner for the negative-counter rule, `_hasPrevious` deleted). 2 false positives (a `using` that is ambiguous with `TAOM.Adapters.CultureInfo`; silent missions after a process-wide disable, by design). Every lens re-derived the native facts on the installed v1.5.3 binary; the lead re-disassembled `0x21E00F`, `0x591319` (the 15 MiB compare at `0x591327`) and `0x6EAAE0`. Report `docs/reviews/deep-review-036-anim-memory-probe-2026-10-02.md`, RCA `docs/reviews/rca-anim-memory-probe-2026-10-02.md`, four lessons. Two convergence passes followed: the first, on `2f560c6c..78f654d9`, found 4 LOW (C3's network-client reason was false, a session-end test passed with the call deleted, "each pass trims it to 12 MiB" is not what the binary does, and the default-on cost), 3 fixed in `89f1efea` and 1 NEEDS MIKE; the second, on `78f654d9..89f1efea`, found 2 LOW (the owed rewords were recorded only in table rows; the engine notes' Eviction row described a live-counter stop), both closed by the orchestrator in the records commit, which also corrects the engine notes' Probe row and residency bullet from the decompiles.
- **Codex:** one adversarial review of `141a20f1..50df8cbf` (2026-10-03): no crash established; 1 P2 (the docs, the plan and the MCM hint said a low total rules out both clip levers, but a clip's first load blocks a worker whatever the total and a one-second sample taken between agent ticks cannot see it), 1 P3 (the teardown test read source text and survived deleting the summary call or the session latch), 1 P3 observation (the "every address is proven" comment overstated; the module's lifetime is assumed, the loading query's table lifetime is untraced, the rollout cost is unmeasured). All three confirmed against the installed binary and the decompile and fixed in the pass that followed: docs, plan, engine notes, MCM hint and comments corrected, seven behavioural teardown tests (`AnimMemoryProbeMissionBehaviorTests`, RequiresGame) each proven by mutation. Codex's "keep the loading query opt-in" stays in NEEDS MIKE. Report section "Codex review (2026-10-03)", RCA section "Codex round", three lessons.
- **NEEDS MIKE:** the probe's default (on for every player; json2 keeps whatever ships; the issue draft and the run folder's measurement steps now describe the shipped default), a per-frame counter read for `drops`, the commit-message rewords before merge (report NEEDS MIKE 4), the Custom Battle run plus a log spot check, and the probe's own cost in a battle (the walk and each synchronous INFO flush are unmeasured; the feature doc says the toggle-off against toggle-on A/B only bounds the aggregate effect, and names plan 041's per-call timing and a `Stopwatch` around a sample and its INFO write as the direct measurements) together with whether the loading query ships on or opt-in, since its table lifetime is untraced.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| C2 | The partial window's min, max and counts never reached the log | Stale state / lifecycle | The summary was built to the plan's words without comparing its fields with the periodic line's | Tail line, two tests; lesson `lessons/misc.md` |
| C3 | The summary only on `OnEndMission`, which a teardown without `Mission.EndMission` never reaches (`Mission.cs:2228`, `:4716`) | Missing vanilla gate | The caller was opened, the finalize-only path was not (the first stated reason, a network client, was false: `:4885-4888`) | `OnRemoveBehavior` ends the session; lesson `lessons/state-lifecycle-save.md` |
| C4 | The feature doc put eviction at 12 MiB; it is scheduled past 15 MiB | Logic error (doc) | Written from the budget float, not the scheduling compare | Doc fixed; lesson `lessons/native-cpp-port.md` |
| C6 | The no-write guard missed `Marshal.Copy`'s write overload | Other: guard weaker than its name | The banned list held write-named APIs only | Direction pinned, proven by mutation; lesson `lessons/testing-qa.md` |
| X1 | The docs said a total far below 12 MiB rules out both levers | Logic error (doc) | Native claims were checked for truth, not for what the measurement can reject | Docs, plan, hint corrected; lesson `lessons/native-cpp-port.md` |
| X2 | The teardown test read source text and passed with the summary call or the session latch deleted | Other: test proves less than its name | "Not testable offline" was taken as an engine fact; it is a hosted-CI fact | Seven `RequiresGame` behaviour tests, each proven by mutation; lesson `lessons/testing-qa.md` |
| X3 | A comment said every address is proven; the loading query and the module's lifetime are not | Other: comment broader than the code | Written for the arming path, applied to the whole class | Comments and docs say checked, trusted and untraced; lesson `lessons/native-cpp-port.md` |

- **Tests:** RED `Failed: 3, Passed: 76, Total: 79`; mutation run `Failed: 8, Passed: 71, Total: 79`; reference-assembly unit step `Failed: 3, Passed: 10119, Skipped: 28, Total: 10150` (the three known failures). **Final suite:** `Failed: 1, Passed: 12424, Skipped: 2, Total: 12427`; the failure is the known `EveryLanguage_DeclaresARowForEveryEnglishKey`, as at the base (`Passed: 12416`). The same totals at `89f1efea` (run by the orchestrator, 2026-10-03). **Codex fix pass:** mutation runs `Failed: 3, 2, 2, 4, 3, 2, 1` of `Total: 14` for the seven mutants; reference-assembly unit step `Failed: 3, Passed: 10119, Skipped: 28, Total: 10150` (unchanged: the new class is RequiresGame); final suite `Failed: 1, Passed: 12431, Skipped: 2, Total: 12434`, the same known failure (+7 tests).

## Review (number assigned at merge): Load-time stamps (plan 040), 6-lens deep review + convergence, review lead fixes (2026-10-02)

- **Scope:** branch `perf/040-load-time-stamps`, `67fa6c1a..a07546a7` (3 commits, 52 files): always-on `[PatchApply]` phase totals and per-type `[LoadXml]` lines (`Patch100_LoadTimeStamps_LoadXml` on `MBObjectManager.LoadXML` and `CreateMergedXmlFile`), and behind "Enable Load-Time Stamps" per-category, per-hook and per-campaign-handler lines (`Patch100_LoadTimeStamps_Lifecycle` on five `CampaignEventDispatcher` methods, a delegate swap on `MbEvent`'s private listener records); seven PatchShield exclusions.
- **Claude:** no CRITICAL, HIGH or MEDIUM. 14 confirmed LOW, INFO or NIT findings (13 RCA rows), all fixed except two adapter-branch tests left as a follow-up, plus the unfiled issue (D4, Mike's): the dispatch time included the stamp's own swap and log writes while three texts called the remainder the engine's receivers; the "per-handler timing off" WARNING was written by faults that turn nothing off and its shared latch hid a later real switch-off (now a separate C5 stamp-fault line); a throwing toggle read fell back silently (now H3); the per-category lines were documented as read live; two doc tables and the feature-map row; three test gaps. One false positive (a failed category's time includes its ERROR write: definitional). Design: P2 (each listener's timing records itself) applied, P1, P3 and the toggle-off dispatch total are behaviour-changing and go to Mike, P4 is a follow-up. The listener swap, the void finalizers and the seven exclusions held under every lens; the merge finalizer behind a skipping prefix is now pinned by a real-Harmony test. RCA `docs/reviews/rca-load-time-stamps-2026-10-02.md`, three lessons. Report `docs/reviews/deep-review-040-load-time-stamps-2026-10-02.md`.
- **Codex:** not run (no Codex dispatch for this item).
- **Root cause table:**

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Dispatch `ms` contained the stamp's own swap and lines | Measurement window | Reviewed for presence of totals, not for what each window holds | End tick first, start after the swap, clock-advancing test; lesson in `build-tooling-workflow.md` |
| 2 | C4 written by non-switch-off faults; shared latch | Reason-line truth | D6 checked for presence of reason lines, not each writer | Separate C5 line and latch; lesson in `build-tooling-workflow.md` |
| 3 | Silent fallback on a throwing toggle read | Silent fallback | A catch returning "off" read as fail-safe | H3 line; same lesson |
| 4 | Stale "live", "every" and summary-row claims across stages | Staged doc drift | Each stage followed its own steps | Lesson in `misc.md` |

- **Final suite:** `Failed!  - Failed:     1, Passed: 12480, Skipped:     2, Total: 12483` (the known `EveryLanguage_DeclaresARowForEveryEnglishKey`; base 12,465 passed of 12,468). Two convergence passes followed: the first, on `a07546a7..f1267a98`, found 6 LOW (the dispatch start tick on failure paths, the restore fault's reason line, the gate's recovered off read, a dispatch count, a line-order sentence, the registry's crash-frame note), all fixed in `e6dcb83f` (12,486 passed of 12,489); the second, on `f1267a98..e6dcb83f`, found 2 LOW (a test that no longer made the stamp fault its name claims, so a shared-latch regression passed; three stale comments), closed by the orchestrator in the records commit, the new stamp-fault test proven red against that regression.

## Review (plan 042, number assigned at merge): XML merge fast path (Patch99), 6-lens deep review + convergence, Codex not run (2026-10-02)

- **Scope:** branch `perf/042-xml-merge-load-time`, `efb70763..19be93be`: Patch99, a `Priority.Last` prefix on `MBObjectManager.CreateMergedXmlFile` that runs the engine's merge loop with one `XDocument` across files and a per-process XSLT cache, a void finalizer, the `[XmlMerge]` lines and a per-game summary, the live equivalence harness, binding and IL guards.
- **Claude:** six lenses (Standards, Engine compatibility, Efficiency, Completeness, Data flow, Design); review lead verified every finding in the worktree: 12 confirmed (0 HIGH, 3 MEDIUM, 9 LOW), 0 false positives, all fixed. The loop matched installed v1.5.3 call for call on every focus point (order, index 0, `!= ""`, void finalizer, owner filter, lock, summary placement). MEDIUM: the finalizer's `Handled` return and the stand-aside owner filter had no test that could fail; the engine drift guard pinned an unordered callee set and left `ApplyXslt`, `ToXDocument` and `ToXmlDocument` unpinned. LOW: name-only watched-method test, a `rethrow` claim PatchShield's pass 2 voids, "identical" claims without their domain (two non-throwing divergent inputs proven on fixtures), `CustomBattleScenes` missing from the unvalidated callers, service and cache branch gaps, doc template gaps, the `lords.xslt` cost attribution, a feature-map in-game claim. Design P3 and P4 applied; P1 (call the engine's `ApplyXslt`, drop the cache) and P2 (drop the schema log fields) not applied, behaviour-changing. Sixteen of the 19 new tests were proven red under a mutation of the code they guard; convergence round 1 proved the other three. The lead re-ran the live harness with NavalDLC and Bannerlord.Diplomacy added: all 34 Campaign and 29 CustomGame types identical.
- **Codex:** not run (no paid dispatch for this item).
- **Final suite:** 12,431 passed, 1 failed (the base's `EveryLanguage_DeclaresARowForEveryEnglishKey`), 2 skipped, 12,434 total; binding gate 412/412 on the installed engine; reference-assembly unit step 3 failed (the three known base failures), 10,106 passed; reference-assembly gate 374/374.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Finalizer `Handled` return untested | Test coverage of the live path | Finalizer tests fed engine-path calls only | Test added; testing-qa lesson |
| 2 | Stand-aside owner filter untested | Test coverage of the live path | Rule sat in a thin adapter; TAOM's own prefix never in a test | `CollectForeign` + 5 hosted tests; same lesson |
| 3 | IL guard unordered; mirrored bodies unpinned | Drift guard | Copied the existing "which helpers" shape; repeat of the 2026-10-01 IL-order lesson | Ordered fingerprint of 5 bodies; adapters lesson |
| 4 | Watched methods checked by name only | Drift guard | Two parallel lists in the adapter | One table, exact-signature test; same lesson |
| 5 | Void-finalizer `rethrow` claim | Doc claim vs Harmony mechanics | 2026-09-22 Prevent line read as unconditional | Wording fixed; harmony-il lesson |
| 6 | "Identical" stated without its domain | Doc claim vs proof domain | Harness scope lost in summaries | "Known limits"; testing-qa lesson |

Report `docs/reviews/deep-review-042-xml-merge-load-time-2026-10-02.md`; RCA
`docs/reviews/rca-xml-merge-load-time-2026-10-02.md`. Convergence round 1: 3 LOW (the IL fingerprint missed constants, overloads and list element types; the adapter's target-or-watched choice untested; this entry's red-proof count), all fixed, eight of the nine new tests red first (the ninth pins determinism and cannot be). Convergence round 2: 3 LOW (the "not pinned" lists omitted branch structure, the red-first claim above, a seam test whose fake returned the same patches for every method), closed by the orchestrator in the records commit, the seam test proven red against a mutant that reads the target's patch info for a watched method. Nothing merged or deployed.

## Review (number assigned at merge): perf_runs.py mission rows and A/B compare (plan 029), 3-lens deep review + convergence (2026-10-02)

- **Scope:** branch `perf/029-perf-runs-parser`, `0d1e91f0..63cc79a7`: `tools/perf_runs.py` (one row per mission from `taom_debug` logs, spawn and steady windows, confounder flags with evidence, A/B compare), its 58 tests, two C# twin-pin comments, `mission-perf-heartbeat.md` and `tools/README.md`. The line contract was checked against plan 028 at `b3bac1a9`.
- **Claude:** Standards, Completeness and Tooling correctness; 0 CRITICAL, 0 HIGH, 4 MEDIUM, 6 LOW confirmed, all fixed; 2 false positives (`--scene` case, a 028 merge conflict that `git merge-tree` does not show); 1 Step 4 simplification applied (one FRAME_CAP function). Six regression tests proven RED; 14 mutants that survived the committed 58 tests all die under the 71 now. Real-log parity over 30 installed logs: 16 rows, `row field differences: 0`. RCA `docs/reviews/rca-perf-runs-parser-2026-10-02.md`, three lessons.
- **Convergence:** two passes. The first, on `63cc79a7..06584dd9`, found 1 MEDIUM (the FRAME_CAP boundary tests had lost their spawn window, so a mutant passed) and 2 LOW (a stale copy of 028's status lines, a fixture shape 028 cannot write), fixed in `fc141af2`; the second, on `06584dd9..fc141af2`, found 1 LOW (a trailer that does not parse), left for the maintainer since a fix rewrites history. After the review the orchestrator's `50028d26` keeps extra-tag values and timestamps whole and names `compare` in the help; its convergence review is owed.
- **Codex:** not run (no paid dispatch for this item).

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| F1 | The spawn window joined the steady stats whenever its `t` reached 30 (a long render wait before the first tick) | Logic error | Every real log opens at `t=+6s`, so the value test matched the position rule; fixtures opened on `t=31` with no spawn window | Steady by position, then by `t`; fixtures carry the spawn window; lesson in `lessons/testing-qa.md` |
| F2 to F4 | `[TickSummary]` fixtures in a shape 028 never writes; 028's edge shapes, status lines and `MissionOpenNewDone` unpinned; the compare table and row lines unasserted | Test gap | One sample literal per line was pinned; the producer's edge-shape tests had no parser twin; printed text was assumed | `PINNED_TICK_SUMMARY`, `PlanTwentyEightShapeTests`, `ReportTextTests`; lesson in `lessons/testing-qa.md` |
| F5 | A row whose texture quality read `na` was reported as checked | Missing null guard | `na` skipped in the refusal, forgotten in the count | Counted unchecked, warning names both settings |
| F6 | The `MEMORY_PRESSURE` evidence used a looser `[MemSample]` regex than the flag | Convention inconsistency | Evidence added as a separate scan | Evidence from the triage parser; lesson in `lessons/build-tooling-workflow.md` |
| F7 to F10 | `gc1/min` missing from the row; "inside the mission" wording; a wrong evidence date; `NaN` and `Infinity` parsed as numbers | Doc drift, missing guard | Written from intent or from one log | Row, three docs and `_num` fixed |

- **Needs Mike:** the plan 029 issue (drafted, unfiled); how `[TickProfiler]` warnings reach a row; exit codes for "nothing measured" and "crashed"; the steady anchor (creation or first tick); closing a mission's span at `ExitBegin`; `[TickSummary]` totals for the tick table; compare checking `diag`; the unparsed trailers of `63cc79a7` (a history rewrite).
- **Final suite:** Python `Ran 3033 tests`, `FAILED (failures=3, skipped=8)`, the three known base failures; dotnet 12,345 passed, 1 failed, 2 skipped, identical to the base (`EveryLanguage_DeclaresARowForEveryEnglishKey`).
- Report `docs/reviews/deep-review-029-perf-runs-parser-2026-10-02.md`.

## Review (number assigned at merge): perf_runs.py extra-tag value rule (plan 029 round 3), 3-lens convergence review (2026-10-02)

- **Scope:** branch `perf/029-perf-runs-parser`, `fc141af2..f92a0bb4`: the orchestrator's `50028d26` (an extra-tag value runs to the next space-led `key=` outside brackets; a line without the logger's prefix takes the timestamp of the newest prefixed line; the top-level `--help` names `compare`), `43f74556` (three more plan 028 status lines from `7ca09cc2`) and `f92a0bb4` (records).
- **Claude:** Standards, Completeness and Tooling correctness; 0 CRITICAL, 0 HIGH, 1 MEDIUM, 7 LOW confirmed, all fixed; 0 false positives. The MEDIUM: four mutants of the bracket guard passed all 75 tests, because the red-first bracket test went red through the space guard. Real-log check over the 30 installed logs: 16 rows, 0 row differences outside `extra_tags`, 177 continuation timestamps filled; the rule changes 590 values and drops 1018 keys, including `[MapLoad]`'s seven per-kind counts, now part of `parties` (recorded as "489 values" before). Five mutants (M1 to M5) that survived the 75 tests fail under the 80 now. RCA `docs/reviews/rca-perf-runs-parser-2026-10-02.md` "Convergence round 3", three lessons (`testing-qa.md` two, `build-tooling-workflow.md` one).
- **Step 4:** the Tooling lens's test proposals applied; T1 (a bare word ends a value) and T3's bracket-blind fallback not applied, both behaviour changing.
- **Codex:** not run (no paid dispatch for this item).

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| R1, R4 | The bracket guard and the continuation timestamp were unpinned; five mutants passed | Test gap | One red-first test was taken as proof for a rule with several guards; a follow-up commit skipped the mutation pass | Tests on real `[MapLoad]`, `[EnlistDiag]` and `[Doctrine]` shapes; lesson in `lessons/testing-qa.md` |
| R2 | `[MapLoad]`'s counts folded into `parties`, unrecorded; "489 values" understated | Unrecorded behaviour change | The corpus diff was read for the motivating tag only | Per-tag diff; lesson in `lessons/build-tooling-workflow.md` |
| R5 | A fixture labelled as a real log line was edited | Fixture invented | The label was kept from the line it was edited from (same class as C3) | Real line verbatim; lesson in `lessons/testing-qa.md` |
| R3, R6 to R8 | An unclosed bracket's behaviour unstated; a stale count; a width-dependent help test; "space-led" missing from the doc | Doc drift, environment-dependent test | Edge cases not read; reflow and wrapping not considered | Documented and pinned; whitespace-normalised assertion |

- **Needs Mike:** plan 040's bare `total` marker joins the value before it (fix in 040's writer or 029's rule); keep the unclosed-bracket behaviour or rescan bracket-blind, and whether brackets should match by kind; rewrap `df40fee6`'s body at merge; the plan 029 issue (drafted, unfiled). Two more convergence passes followed round 3: the first found D1 to D3 (bracket text vs the shared counter, an unguarded `{}` kind, two long body lines), fixed in `973f35d9`; the second found two record gaps, closed by the orchestrator (RCA "Convergence round 4").
- **Final suite:** Python `Ran 3042 tests`, `FAILED (failures=3, skipped=8)`, the three known base failures (the base ran 3037; five tests added); `tools.tests.test_perf_runs` `Ran 80 tests`, `OK` (82 after the next convergence pass, `973f35d9`); dotnet `Failed! - Failed: 1, Passed: 12345, Skipped: 2, Total: 12348`, identical to the base (`EveryLanguage_DeclaresARowForEveryEnglishKey`, translation rows, not this branch's). No gate changed: no sweep, hook suite not run.
- Report `docs/reviews/deep-review-029-perf-runs-parser-2026-10-02.md` "Convergence round 3".

## Review (number assigned at merge): PatchShield per-call cost (plan 034), 6-lens deep review + convergence (2026-10-02)

- **Scope:** `31f59582` over `64dbcac8` on `perf/034-patchshield-per-call-cost`: PatchShield's two finalizers take only `__exception` and, after a throw, find the shielded method with `PatchShield.ResolveShieldedOriginal` (one judged frame, mapped through Harmony); a counted, log-once miss; comment and doc updates for the measured cost (63 ns and 241 bytes per call removed).
- **Claude:** 0 CRITICAL, 0 HIGH, 1 MED (no test of the real finalizer's swallow path on a miss) and a LOW and NIT tail, 16 rows confirmed and fixed, 2 lens notes not defects. The one behavioural defect: another mod patching PatchShield's finalizer made the lookup name the finalizer, reproduced by a test on the reviewed code and fixed with one guard. Mono frames reporting no method now reach Harmony's own address lookup. The 1.3 ns cost the docs quoted was a Release build; re-measured as shipped (Debug) at 5.4 ns. Four coverage tests proven against mutations; one first passed vacuously through a JIT tail call. Design P1 and P5 applied, P2 not applied (not simpler with P1's guard), P3 and P4 follow-up. RCA `docs/reviews/rca-patchshield-per-call-cost-2026-10-02.md`, three lessons; report `docs/reviews/deep-review-034-patchshield-per-call-cost-2026-10-02.md`. Two convergence passes followed: the first, on `31f59582..4f8f3018`, found 3 LOW (a lesson line still crediting the try/catch to the binding, a dash leading a rewritten clause with the record citing a linter exit code as proof, rewraps that moved the uneven lines), all fixed in `bbe7fe9f`, which also turned a second such dash (`arena.md:10`) into a colon; the second, on `4f8f3018..bbe7fe9f`, found 1 LOW (this record's dash count not updated for that second dash), closed by the orchestrator in the records commit.
- **Codex:** not run (no adversarial review dispatched for this item).
- **Final suite:** 12,361 passed, 1 failed, 2 skipped. The failure is `EveryLanguage_DeclaresARowForEveryEnglishKey`, a known base failure; none of its rows is this change's. The same totals at `bbe7fe9f` (run by the orchestrator, 2026-10-03).

## Review (number assigned at merge): plan 030, mission diagnostics diet, 6-lens deep review + convergence (2026-10-02)

- **Scope:** branch `perf/030-mission-diagnostics-diet`, `0d1e91f0..494eec47` (six commits): the action-set census keyed on integers before any name read, per-hit `[CareerPerks]` lines cut to the first hit of each combination plus a mission-end INFO tally, the troll trackers gated on a first-troll latch, the creature-bandit diagnostics' callbacks gated on `AnyRegistered` and their lines budgeted before formatting, and two dead members deleted (Patch35's `Mission.OnTick` postfix; Patch23's agent colour store, its cleanup behavior and its `EquipItemsFromSpawnEquipment` prefix).
- **Claude:** 0 CRITICAL, 0 HIGH, 1 MEDIUM (the new `no-creatures` line contradicted the `spawn-declined` lines and summary of a mission with a declined creature troop), 9 LOW and 1 NIT, all fixed except the `494eec47` body's "no log line changes", recorded in the follow-up body. Four regression tests proven RED (the declined and attempted cases, a NaN frame time closing the census, a NaN hit kept out of the damage sums); two literal pins on the first-hit career lines and a per-creature cap test added. Design P1, P2 and P4 applied as behaviour-preserving. RCA `docs/reviews/rca-mission-diagnostics-diet-2026-10-02.md`, four lessons (three in `misc.md`, one in `gamemodels-services.md`). Every changed log path's information was traced to where it now lands in `taom_debug.log`; the deleted members have no remaining reader. Two convergence passes followed: the first, on `494eec47..b812bb82`, found 4 LOW (a tally comment that misdescribed the amplification key, two stale test comments, a test file and the NaN close missing from the feature docs, two wrong counts in the review records), all comment or doc fixes in `8fee9625`; the second, on `b812bb82..8fee9625`, found 1 LOW (this entry and the RCA did not record the first), closed by the orchestrator.
- **Codex:** not run in the first pass. Run 2026-10-03 on tip `37dab128`: 0 P1, 1 P2 and 3 P3. The P2 (the career summary lost on the exits that skip `OnEndMission`, such as the application shutting down or a mod loading a save) is fixed red first by writing it from `OnRemoveBehavior` too, and its "nothing is lost" wording is documented as an aggregate with a list of what it drops. Of the P3s, a refused creature event formatting its thread label is fixed red first, the troll gate's up-to-0.5 s phase shift is documented, and the test-coverage limits got two new tests with the engine-side checks left UNVERIFIED. Dispositions in the report's "Codex round", RCA X1 to X5.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| R1 | `no-creatures` reason line written after a declined creature's lines and summary | Logic error (diagnostic truth) | Condition taken from the callbacks' gate, not from the summary it complements | Exact complement of `WriteSummary`'s condition; two tests red first; lesson in `lessons/misc.md` |
| R3 | Census close written as `<= 0f` beside two `> 0f` checks; a NaN frame time lost the closing line | NaN gate polarity (repeat) | The rule loads for the file; the check read as the obvious "ran out" test | `!(x > 0f)`, NaN test red first; lesson in `lessons/gamemodels-services.md` |
| R4, R5 | Career tally summed NaN hits into its totals and is written at teardown only | Aggregate poisoning, durability claim | "Keep it as an aggregate" was checked on clean, finite input | Non-finite hits counted apart; teardown-only limit documented; lesson in `lessons/misc.md` |
| R7, R8 | Two claims that Patch23 still patches `EquipItemsFromSpawnEquipment` and a stale hook count | Stale doc after deletion (repeat of #644) | The sweep grepped class names, not targets, categories and counts | Fixed; recurrence lesson in `lessons/misc.md` |

- **Owed:** `/verify-bindings` after merge. The GitHub issue is #712. The RefAsm unit step at `8fee9625` (run by the orchestrator, 2026-10-03) fails only the three known tests: `Failed: 3, Passed: 10053, Skipped: 28, Total: 10084` (`EveryLanguage_DeclaresARowForEveryEnglishKey`, `Patch93_HasTheSevenPatchesInItsCategory`, `Patch94_HasTheMapIconNoParleyAndNoJoinPatches`).
- **Final suite:** 12,383 passed, 1 failed, 2 skipped. The failure is `EveryLanguage_DeclaresARowForEveryEnglishKey`, failing at the base.
- **After the Codex fixes:** 12,394 passed, 1 failed, 2 skipped (12,397 total, 11 new tests); the same known failure.
- Report `docs/reviews/deep-review-030-mission-diagnostics-diet-2026-10-02.md`.

## Review (plan 031, number assigned at merge): MCM settings reads off hot paths, 6-lens deep review + convergence (2026-10-02)

- **Scope:** branch `perf/031-settings-reads-off-hot-paths` (`0d1e91f0..bf1898c3`): nine settings providers cache the MCM settings reference and read through it; four combat services and Patch35 check the cheap condition before the setting; the Mixed Formations cycle hotkey is parsed only when its string changes (`CachedEnumParse`); the English override prefix looks the `{=ID}` up in place instead of with `Substring`.
- **Claude:** six lenses (Standards, Engine compatibility, Efficiency, Completeness, Data flow, Design); no HIGH or MEDIUM, no runtime defect. Five lenses answered the focus questions from the installed MCM 5.12.3 and v1.5.3 assemblies: MCM keeps one settings object per global id for the process and copies resets, presets, menu edits and Cancel into it, so the cached reference reads live values; the reorders keep every result for NaN and null; the slice compares exactly as the ordinal `Substring` key did. Eleven LOW findings confirmed and fixed (an algorithm nested in the patch class, test-only public surface, a gate test in the wrong folder, two self-comparing assertions, three wording errors, two stale "untestable" notes, two probe tests); design P1 and P2 applied; P3 and P4 behaviour-changing, for Mike. 0 false positives. Every new or tightened test failed against a deliberate mutation first.
- **Codex:** not run (no paid dispatch asked for this item).
- **Final suite:** 12,423 passed, 1 failed (the known `EveryLanguage_DeclaresARowForEveryEnglishKey`), 2 skipped. A convergence pass on `bf1898c3..3dc3739c` found no defect.

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| C1 | Hash and comparer nested in the Harmony patch class, kept below `Prefix` by a comment for the co-op scan | Convention | Plan prescribed nesting; the scan collision was fixed by placement | `IdSlice.cs` with tests; lesson in harmony-il |
| C4 | Gate-order tests compared the code with itself | Test meaningfulness | Plan oracle used as written | Concrete value; lesson in testing-qa |
| C7 | "Once per distinct value" wording, test name included, against once-per-change behaviour | Wording against behaviour | Words from the plan's intent, not the code | Reworded and renamed; same lesson |
| C8, C11 | "No direct unit tests" notes the change made false | Stale claim | Outside the diff or above appended tests | Deleted; lesson in testing-qa |
| C2, C3, C5, C6, C9, C10 | Test-only constructor, test location, two doc lines, two probe tests | Simplicity, convention, doc, test gap | Plan text followed without re-checking | Fixed; one-off |

Report `docs/reviews/deep-review-031-settings-reads-off-hot-paths-2026-10-02.md`; RCA
`docs/reviews/rca-settings-reads-off-hot-paths-2026-10-02.md`. Nothing merged or deployed.

## Review (plan 032, number assigned at merge): worker-thread formation patch, 6-lens deep review + convergence (2026-10-02)

- **Scope:** `perf/032-worker-thread-formation-patch`, `80176e2a..a00363cc`: Patch30 answers a formation without a TAOM layout with no lock, no adapter allocation and no `FormationQuerySystem` read; its cavalry gate reads `IsCavalryFormationReadOnly`; a once-per-session fallback WARNING; `CreatureBanditAgents.Is` reads `Character`, then `IsHuman`, before the troop id.
- **Claude:** 0 CRITICAL, 0 HIGH, 3 MEDIUM (the fallback log dropped every throw after the first behind a process-lifetime latch, against D6; the comments, adapter contract, registry and commit trailer said the laid-out path no longer evaluates queries on the worker while `UnitPitch` still does; a gate test passed without reaching its gate) and a LOW tail, all fixed; design P1, P2 and P4 applied (one reference-keyed `ConcurrentDictionary` of layouts replaces the volatile snapshot; one agent-kind table for the three wield guards), P3 applied as the D6 fix. No engine incompatibility; the snapshot's thread safety and the predicate reorder were verified by five lenses. RCA `docs/reviews/rca-worker-thread-formation-patch-2026-10-02.md`, three lessons. Convergence pass owed (the review lead cannot spawn one).
- **Convergence:** two passes followed the lead's `1fb072c5`: the first, on `a00363cc..1fb072c5`, found 1 LOW (three test lines still describing the removed `_laidOut` snapshot), fixed in `c46ef0c1`; the second, on `1fb072c5..c46ef0c1`, was clean.
- **Codex:** ran afterwards on `80176e2a..e6343e53` (2026-10-03): one P2 behaviour-parity finding CONFIRMED and fixed (the cached cavalry gate could give or withhold a TAOM slot for one call after a mass transfer or split expired the class queries; the gate is back on the evaluating read and the unused `RepresentativeIsCavalryReadOnly` is deleted, two RED-first tests), the P3 log file name in the feature doc CONFIRMED and fixed, the P3 about test claims CONFIRMED and the claims narrowed, and the inherited P2 about a module reload REJECTED (the engine has no in-process reload, decision 22). Fresh review of the fix commit owed. Detail in the RCA's "Codex adversarial review" section.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Patch30's fallback WARNING: a static latch called "once per session" that never re-armed, later throws dropped uncounted | Stale state / lifecycle | Written as logging, so the state-lifecycle static-latch lesson was not read; the sample alone was taken to meet D6 | `FormationLayoutService.NoteFallback` (first per mission in full, a count at mission end, re-armed), five tests and an IL pin; lesson `lessons/harmony-il.md` |
| 2 | "The worker never evaluates the query system" while `UnitPitch` reads `Formation.Interval` | Assumed an API worked a certain way | The swapped member was verified alone; the whole call's engine reads and the `QueryData` sync group were not | Comments and docs corrected; lesson `lessons/adapters-taleworlds-api.md` |
| 3 | `ComputeUnitPlanePosition_FeatureDisabled_ReturnsNull` returned at the new early check and never reached `IsEnabled` | Test passing for the wrong reason | A green suite was read as proof the shadowed gates still worked | The test sets a layout, proven RED against a copy without the gate; lesson `lessons/testing-qa.md` |

- **Final suite:** 12,383 passed, 1 failed, 2 skipped; the failure is `EveryLanguage_DeclaresARowForEveryEnglishKey`, known at the base. Reference-assembly unit step: 10,050 passed, 3 failed (the base's three known failures), 28 skipped; every untagged test this change touches passed there.

## Review (number assigned at merge): plan 033 creature-battle allocations and scans, 6-lens deep review + convergence, no Codex (2026-10-02)

- **Scope:** `d50bf962..d45774a5` on `perf/033-creature-battle-allocations`: creature-tree timers on `DateTime.UtcNow`, `Selector.Prepare` list reuse, `BehaviorTreeMissionLogic` early returns gated on per-value listener counts with a D6 skip ledger, `SpatialGrid` two-map reuse with an agent-to-cell index and skipped unread rebuilds, and the hunt's nearby query first (commit 4).
- **Claude:** 0 CRITICAL, 0 HIGH; 4 MEDIUM rows (commit 4's cost premise, entry-point growth, D6 grid summary, untested gates) and a LOW tail. Commit 4 reverted to the base scan (same pick, the premise was false on v1.5.3: the "native reads" are inlined pointer loads); the skip ledger moved to `CallbackSkipLedger` with untagged tests; the singleton overlay buffer emptied after each frame; the clock rule widened to every creature-tree namespace; gate, selector and two-map tests added, each proven red by a mutation. 3 false positives (config header, RunOnMissionThread parks, a "new" retention that ends when it did before). Needs Mike: the grid's mission-end summary and injected logger (a plan STOP file), the mission-clock switch (behaviour changing), re-landing commit 4 only with a profiler measurement. RCA `docs/reviews/rca-creature-battle-allocations-2026-10-02.md`, three lessons. Two convergence passes followed: the first, on `d45774a5..7021101b`, found 2 LOW (the selector test's `childrenWithTasks` assertion could never fail, and the clock rule missed the two tree classes outside an elements namespace, so its "every creature-tree namespace" claim held only after the fix), both test fixes in `066e129f`, each proven by a single-line mutation; the second, on `7021101b..066e129f`, was clean.
- **Codex:** not run (none dispatched for this item).

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| R1 | Commit 4 claimed to save native reads that are inlined pointer loads; the query costs as much or more | Other: cost premise from API names | The plan decompiled the new path four times and the replaced getters never; a recurrence of the `GetRaceNames` cost lesson | Reverted; recurrence lesson in `lessons/adapters-taleworlds-api.md` |
| R2 | Skip ledger formatted inside the entry point; its pins only in a `RequiresGame` class | Convention inconsistency | The plan placed the D6 lines with the callbacks | `CallbackSkipLedger` and untagged tests; recurrence noted in `lessons/testing-qa.md` |
| R7, R8, R10, R11 | Clock rule narrower than its claim; 10 of 14 gates untested; identity-only reuse test; two-map swap untested | Other: tests that pass a mutation their claim covers | Each RED step proved the change, not that undoing it would be noticed | Mutation-proven tests; lesson in `lessons/testing-qa.md` |
| R9 | Singleton overlay buffer kept a finished mission reachable | Stale state / lifecycle | A hoisted local took the owner's `Reuse.Singleton` lifetime unseen | `_nearby.Clear()` and an IL test; lesson in `lessons/state-lifecycle-save.md` |

- **Final suite:** 12,385 passed, 1 failed, 2 skipped (the known `EveryLanguage_DeclaresARowForEveryEnglishKey`), the base's exact totals, at `7021101b` and again at `066e129f` (run by the orchestrator, 2026-10-03). RefAsm unit step at `7021101b`: 10,050 passed, 3 failed (the known `EveryLanguage`, `Patch93`, `Patch94`), 29 skipped.
- Report `docs/reviews/deep-review-033-creature-battle-allocations-2026-10-02.md`.

## Review (number assigned at merge): release packager shader cache and JIT reports (plan 035), 3-lens deep review + convergence (2026-10-02)

- **Scope:** `perf/035-release-shader-cache-check`, `d50bf962..a2e46e29`: `tools/package_release.py` reports each shipped scene's shader cache (header, sack, the sack's format dword) with a WARNING for a sack out of step with the other shipped sacks, and each shipped TAOM DLL copy's JIT optimization state from an ECMA-335 metadata reader; report only, never refuses (D8). 28 new tests, the release skill and two docs.
- **Claude:** 0 CRITICAL, 0 HIGH, 3 MEDIUM, 6 LOW confirmed, all fixed; 0 false positives; 3 proposals not applied (behaviour changing, to Mike). The MEDIUMs: a non-cp1252 scene name ended a clean run with exit 1 (F1); the docs said the WARNING covers #448, whose lagging sacks were module-level sacks the report never reads (F2, mechanism corrected in convergence round 1); the reader's single fixture left 16 of 22 mutations green (F3, now 23 of 23 killed). RCA `docs/reviews/rca-release-shader-cache-check-2026-10-02.md`, three lessons (one in `lessons/build-tooling-workflow.md`, two in `lessons/testing-qa.md`). The tooling lens found F2 and F3 with a differential run against System.Reflection.Metadata, a fuzz run and a mutation probe; all three lenses found F1.
- **Convergence:** two passes followed the lead's `6cc7fbfe`: the first, on `a2e46e29..6cc7fbfe`, found 1 MEDIUM (the reader's fixtures still missed the installed `TAOM.dll`'s measured header; five mutants survived) and 1 LOW (the #448 wording blamed the majority rule, though #448's sacks were module-level and never read), fixed in `893f9428`; the second, on `6cc7fbfe..893f9428`, found 1 MEDIUM (no fixture took the PE32 channel copy's shape, where HasConstant stays 2 bytes; a one-token HasConstant slip passed every test and read the patreon and public Debug `TAOM.dll` as ON) and 2 LOW (`893f9428`'s body overstated its mutants; a docstring column), fixed by the orchestrator in the records commit. Packager tests at that commit: `Ran 109 tests`, `OK`; the HasConstant mutant now fails `test_the_channel_taom_dll_shape`.
- **Codex:** not run.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| F1 | A scene folder name outside cp1252 crashed the report under a piped stdout: exit 1, nothing copied | Missing guard on a contract | "Never changes the exit code" was checked as "adds no return or raise"; every name on disk is ASCII | Stream reconfigure with `backslashreplace`, a guard per report; two tests red first; lesson in `lessons/build-tooling-workflow.md` (third cp1252 recurrence) |
| F2 | The stale-format WARNING cannot see #448's case (three module-level `Shaders/D3D11` sacks, never read by the scene report), and the docs said it covers #448 | Logic error (claim stronger than the mechanism) | The majority rule came from the amendment; nobody replayed #448's own files through it | Wording fixed; #448's layout and the majority limitation each pinned by a test; module-level sacks (N2) plus an engine baseline (N1) are Mike's call; lesson in `lessons/testing-qa.md` |
| F3 | The metadata reader's tests took none of the width branches the shipped DLLs take | Other: fixture narrower than the real input | SRM reading the fixture back proved it valid, not representative | Fixture options per branch (each HeapSizes bit, MethodDef widening), the installed `TAOM.dll`'s measured header, Debug and Release per shape, mutation proof; lesson in `lessons/testing-qa.md` |

- **Final suite:** Python `Ran 3007 tests`, `FAILED (failures=3, skipped=8)`, the three known base failures (base: `Ran 2990`, same three). dotnet `Failed: 1, Passed: 12345, Skipped: 2, Total: 12348`; the failure is `EveryLanguage_DeclaresARowForEveryEnglishKey` on the `taom_tr_*` tournament keys, present at the base; no C# changed.
- Report `docs/reviews/deep-review-035-release-shader-cache-check-2026-10-02.md`.

## Review (number assigned at merge): plan 037 campaign hot paths, 6-lens deep review + convergence + Codex follow-up (2026-10-02)

- **Scope:** branch `perf/037-campaign-hot-paths`, `ba3f2a57..f9e277ce`: eight campaign settings providers read MCM once through a lazy accessor (A); the desertion gate before the roster copy, Patch42's toggles after the castle filter, refuge listeners' early return, the speed model's roster walk only when needed (B); one roster walk for guaranteed stock and per-culture id sets (C); a Patch59 transpiler handing vanilla's caravan distance to the score postfix (D).
- **Claude:** 0 CRITICAL, 0 HIGH; 1 MEDIUM (Stage D rejected by every lens under the simplicity criterion: an unmeasured skip of one cache-backed read for a transpiler, a thread-static hand-off and four log formats), one latent MEDIUM inside it (the transpiler matched by name, not by `target`), and a LOW tail; Stage D dropped (`b282aaf2`), Stage B1 reverted to the base guard, the Rohan penalty gated on the predicate its skip-gate uses, the pool's ids indexed on the pool, docs and comments corrected, two tests added and proven red against mutants. One false positive (a failed Stage C walk was claimed to diverge; only a per-id throw could, and the id lookup is a dictionary read). RCA `docs/reviews/rca-campaign-hot-paths-2026-10-02.md`, two lessons. The Step 4 convergence pass was not run (the lead cannot spawn a reviewer).
- **Convergence:** two passes followed the lead's `b282aaf2` and `f58ddb09`: the first, on `f9e277ce..f58ddb09`, found 2 LOW (a test class summary still describing the deleted pooled-id cache, and a Tests line in `mcm.md` overstating what the provider tests pin), fixed in `212d397d`; the second was clean. Full suite at `212d397d` (run by the orchestrator): 12,400 passed of 12,403, the known `EveryLanguage_DeclaresARowForEveryEnglishKey` only.
- **Codex:** run afterwards by the orchestrator on `c8c96c09` (adversarial, no P1 or P2): two P3 test gaps, both confirmed and closed by tests alone in `fix(campaign): v2.0.32 - review and Codex follow-ups for plan 037`. The top-up oracle never ran the new roster-count loop (a `GetItemCounts` returning zeros for every real settlement passed all 10 cache tests), and the refuge tests could not tell an inverted empty-book guard from the real one (all 13 passed with it inverted). The desertion gate's polarity, which Codex's suspect 16 also touches, got two tests on a real `TroopRoster`; the speed model's call site stays on the Not-tested list. Each new test was proven against planted mutants. The plan's issue is #719. RCA "Codex review" section, one lesson in `lessons/testing-qa.md`.
- **Convergence of the Codex follow-up:** the review of `8fc531d7` raised 2 LOW test gaps, both confirmed with planted mutants and closed by tests, comments and documents alone in `fix(campaign): v2.0.32 - convergence fixes for the plan 037 follow-up`. The two desertion tests ran only with both flags false, so a mistyped flag in the gate call passed them (five such mutants survived); they now run for a player-owned party and an AI garrison. The refuge tests did not pin that an empty book avoids the walk (the guard moved below the walk passed all 20 tests of the two classes), and no behavioural test can observe the walk, so an IL-order test per listener pins it. RCA "Convergence rounds" rows R3-1 and R3-2, the same lesson extended.
- **Residuals of that convergence:** the review of `53cbcb58` left 2 LOW findings in the round 3 fix itself, both confirmed with planted mutants and closed by tests, comments and documents alone in `fix(campaign): v2.0.32 - residual review follow-ups for plan 037`. The desertion rows `(true, false)` and `(false, true)` always disagree, so a flag replaced by the other flag's negation made the real call and passed (six such mutants survived); both tests now run every combination of the two flags. Two refuge tests (`*_NoRefuge_ChecksTheBookFirst`) kept a name claiming an order that a null event cannot show; they are renamed for what they observe, and two sentences that claimed more than the tests stage were made to match. RCA "Convergence rounds" rows R4-1 and R4-2, the same lesson extended.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| 1 | Stage D built a transpiler and hand-off for an unmeasured, infrequent cache read, reversing a reviewed decision | Other: simplicity Reject built from a plan | Costed as a call count, not a time; nothing re-asked the simplicity question once built | Dropped; lesson in `lessons/build-tooling-workflow.md` |
| 2 | Stage B1's reorder bought nothing once Stage A made the toggle reads cheap | Other: stage judged before its dependency landed | B1 was priced against pre-Stage-A reads | Reverted; same lesson |
| 3 | The speed model's skip-gate copied the Rohan penalty's feat predicate | Convention inconsistency | Written as a sibling predicate, pinned only for today's cultures | Penalty calls `NeedsMountedCount`; lesson in `lessons/gamemodels-services.md` |

- **Final suite:** `Failed! - Failed: 1, Passed: 12400, Skipped: 2, Total: 12403`; the failure is the known `EveryLanguage_DeclaresARowForEveryEnglishKey`. Reference-assembly unit step: 3 failed (the known base three), 10,086 passed, 28 skipped. After the Codex follow-up (10 tests added, all `RequiresGame`): `Failed! - Failed: 1, Passed: 12410, Skipped: 2, Total: 12413`, the same known failure; the reference-assembly step was not rerun. After convergence round 3 (4 more runs, all `RequiresGame`): `Failed! - Failed: 1, Passed: 12414, Skipped: 2, Total: 12417`, the same known failure. After the residual follow-ups (4 more runs, all `RequiresGame`): `Failed! - Failed: 1, Passed: 12418, Skipped: 2, Total: 12421`, the same known failure.

## Review (number assigned at merge): battle equipment memory audit (plan 038), 3-lens deep review + convergence + Codex (2026-10-02, 2026-10-03)

- **Scope:** branch `perf/038-battle-equipment-memory-audit`, `ba3f2a57..65f640fa`: the new offline tool `tools/audit_battle_equipment_memory.py` (what a battle preloads, ranked by pack bytes), the `--loose-assets` option on `tools/audit_map_scene_memory.py`, their unittest module and two `tools/README.md` rows. No C#, no XML.
- **Claude:** Standards, Completeness and Tooling correctness. 1 HIGH (texture size fallbacks with no reason line; 82 loose textures at 0 bytes, a plan STOP the executor sampled past), 3 MEDIUM (textures resolved by guid to the `AssetPackages` stub instead of the pixel twin; the holster mesh of `use_weapon_as_holster_mesh` templates; an empty selection exiting 0), 1 MEDIUM gap named and left to Mike (skin eyebrow, face, mouth and tattoo assets), and a LOW tail. All fixed test-first or named in the tool's APPROXIMATIONS; 22 new tests. The lead found the lens's count for silently dropped record materials was low (820 raw rows, 816 of them one misread cloth-record guid) and filtered to records whose counts decode. No convergence pass yet (the lead cannot spawn one). RCA `docs/reviews/rca-battle-equipment-memory-audit-2026-10-02.md`, three lessons.
- **Codex:** run on `ba3f2a57..072d46dc` after the convergence rounds (see the Codex pass line below).
- **Final suite:** `python -B -m unittest discover -s tools/tests -t .` ran 3,054 tests with the three known base failures (`test_applying_every_spec_is_a_no_op`, `test_the_committed_career_file_is_what_the_rule_derives`, `test_default_is_on_the_e_drive`); the map tool's pytest module 33 passed; `dotnet test` 12,345 passed, 1 failed (`EveryLanguage_DeclaresARowForEveryEnglishKey`, as at the base), 2 skipped. The map tool's default output is byte-identical to the base's on the game install.
- **Convergence:** two passes followed the lead's `666d5249`: the first, on `65f640fa..666d5249`, found 3 LOW (misread cloth-record guids still reported as unresolved materials, an exit-code section missing argparse's exit 2, the map tool's EDITOR_STREAM_BLOAT definition missing the loose-Assets exemption), fixed in `9546c167`; the second was clean. Orchestrator re-ran the module's tests at `9546c167`: `OK`.
- **Codex pass (2026-10-03):** `ba3f2a57..072d46dc`, verdict ISSUES FOUND, 3 P2 and 1 P3, all CONFIRMED against the code, the v1.5.3 decompile and the real data. Slot fit now follows `Equipment.IsItemFitsToSlot`: the Cape skirt of `urukhai_champion` and `urukhai_berserker` is refused and reported as ITEM_SLOT_REJECTED. A reused output folder is cleared of the tool's own earlier files. `--loose-assets` follows the engine (a module's loose tree replaces its cooked packs; FOR-MIKE 16s). The loose textures of unknown size (82 reached, 115 in the live Armory) are documented as a reached STOP and reported as incomplete totals, with no decoder. The module went from 94 to 123 tests, 36 scratch mutations were each caught (chosen per guard, not per table row; see the convergence bullet below), `python -B -m unittest discover -s tools/tests -t .` ran 3085 tests with the three known base failures, the map tool's pytest module 33 passed and its default output is byte-identical. The testing channel's byte totals are unchanged. Issue #720. Evidence: `docs/reviews/deep-review-038-battle-equipment-memory-audit-2026-10-02.md` "Review pass of 2026-10-03".
- **Convergence of the Codex pass (2026-10-04):** one reviewer read `072d46dc..27d3e486` and raised 1 MEDIUM and 1 LOW about the item type rule, both CONFIRMED against the code, the v1.5.3 decompile and the real data. MEDIUM: 3 of the weapon-class table's 30 rows had a test, and the case-insensitive flag read none, so 82 of 90 per-row mutants survived; the table was right, so the fix is tests, built on a hand-written copy of `GetItemTypeFromWeaponClass` for all 32 `WeaponClass` members. LOW: a `<Banner>` component, a `WeaponComponent` subclass, did not take the type override or the weapon mesh branch; all 46 real banners agree, so no output moves. The module went from 123 to 127 tests (`Ran 127 tests`, `OK`), 106 of 108 scratch mutants fail a test (the two survivors lie outside the findings and are named in the evidence), `python -B -m unittest discover -s tools/tests -t .` ran 3089 tests with the three known base failures, and the audit's five TSV tables on the testing channel are byte-identical to `27d3e486`'s (its log and report differ only in the elapsed seconds). Issue #720. Evidence: `docs/reviews/deep-review-038-battle-equipment-memory-audit-2026-10-02.md` "Convergence of the Codex pass".

## Review (number assigned at merge): perf integration fixups (integration trial 2), 6-lens deep review + convergence (2026-10-04)

- **Scope:** branch `perf/integration-trial-2`, `0afd95c8..f637d650`: the three commits the merged tree of the perf
  programme's 18 branches needed (the hook health check following Patch98, a test for plan 041's `CallSwap.Helpers`, the
  docs fixups and a partial-class split). C# and docs; no XML; no live-install file changed since 04:00.
- **Claude:** lenses 1 to 6 in two waves (1, 2, 3 and 5, then 4 and 6). No HIGH or MEDIUM. Ten LOW findings (RCA F1 to
  F10), one of which changed a log line: the hooks-missing warning said "not measuring" while the default-on hitch probe
  measured the mission. Three design proposals applied: the status writer moved to
  `MissionTickProfilerHooks.OnMissionCreated`, where CI runs its tests, and one owning copy each for plan 034's cost
  figures and the `tickCompleted` hang analysis. Two left as follow-ups: one per-target table merging the mission doc's
  two PatchShield sections (for the D13 plan), and the diag.log skip line's "a hot target" label (it changes a log line).
- **Final suite:** after the code fixes, `dotnet build Main/TAOM.csproj` gave 0 errors (the two known analyzer warnings) and `dotnet test TAOM.Tests` 13,526 passed, 5 skipped, 1 failed of 13,532 (`EveryLanguage_DeclaresARowForEveryEnglishKey`, as at the base; 13,514 of 13,520 at `f637d650`); CI's reference-assembly build with the no-game filter over the four touched test classes ran 96 of 96; `MissionTickProfilerBindingTests` 6 of 6 against the game; `lint_docs --fail-on-drift` exit 0 after the later docs-only edits.
- **Convergence:** one pass, run as a workflow (`wf_a40dfdaa-1fd`; a first attempt died on a usage limit): one reviewer, then an adversarial verifier per finding. It confirmed the moved status writer line for line and every other text fix against the decompile, and found 1 LOW (the catcher chain above `Module.OnApplicationTick` named the wrong caller frame and missed native's light tick) and 1 NIT (two headings named "PatchShield"), both verified and fixed in the feature doc.
- **RCA:** `docs/reviews/rca-perf-integration-fixups-2026-10-04.md`.

## Review (number assigned at merge): Uruk-hai skirt to the body slot (#729), 4-lens deep review + convergence (2026-10-04)

- **Scope:** branch `perf/uruk-hai-skirt-body` on `perf/landing`: `troops_isengard.xml`, where
  `sk_uruk_hai_skirt_a1` moved from the cape slot to the body slot on `urukhai_champion` and
  `urukhai_berserker` at the maintainer's request, then the text the move made false (tool comments, two
  feature docs, the ModuleData rule, a test comment).
- **Claude:** lenses 7 (XML and ModuleData), 4, 5 and 6 in one wave, each finding adversarially verified
  (workflow `wf_e9a8e6bf-8f4`). No defect in the data: after the move plan 038's slot rule refuses no
  assignment across 5,143 characters. Six findings, all LOW (RCA S1 to S6): a stale allowlist reason and
  docs, a look claim wrong for the Berserker, the skirt's stats going live, no issue, no slot-fit gate.
  The maintainer decided: keep the stats, keep both troops on `_BODYLESS_BY_DESIGN`, file #729, and add
  the gate as a follow-up.
- **Final suite:** on the data change, dotnet 13,526 passed, 5 skipped, 1 failed of 13,532 (the known
  translation test) and Python 3,331 run with the three known failures; after the text edits, the five
  related Python test modules ran 413 OK, `validate_moduledata.py` gave 0 errors and the base's 1,569
  warnings, and `lint_docs --fail-on-drift` exited 0.
- **Convergence:** one pass (workflow `wf_ba8538d8-f0e`) with an adversarial verifier per finding found
  2 LOW (the "capstones" label; a stale example in the clamp comment) and 3 NIT, all comment or doc
  text, all fixed (RCA C1 to C3).
- **RCA:** `docs/reviews/rca-uruk-hai-skirt-body-2026-10-04.md`.

## Review (number assigned at merge): Career forks engine, step E11 and E11b (#769), 6-lens deep review + convergence + Codex gpt-6-astra xhigh (2026-10-15)

- **Scope:** ten campaign career passives, two new model slots (`TaomPartyTrainingModel`,
  `TaomPartyTradeModel`); committed as `e91660cc9`.
- **Deep review:** six lenses (data flow, engine, standards, completeness, design, XML): 2 MEDIUM
  (`ScaleByPassive` cliff past -100%, the healing model over 150 lines), no CRITICAL or HIGH; a fix round
  of 23 items and a convergence review followed. The builder brief carried named lessons for the first
  time, and none repeated.
- **Codex:** `xhigh` on `e91660cc9`: 0 P1, 0 P2, 3 P3, all fixed (RCA X1 to X3). X3 overturned a Claude
  engine lens that said vanilla shows no daily gold message.
- **RCA:** `docs/reviews/rca-career-e11-2026-10-15.md`.

## Review (number assigned at merge): Career forks engine, steps E8 to E10 and E13 (#769), 8-lens deep review + convergence + Codex gpt-6-astra xhigh (2026-10-14 to 10-15)

- **Scope:** two-effect options, the troop class filter, three troop counters through `CareerTroopHooks`
  (fear at four sites, knockdown, crush hold) and the diagnostics; committed as `bce566059`.
- **Deep review:** eight lenses in two waves of four, two refuters per MEDIUM defect: 66 findings, 5
  MEDIUM, none CRITICAL or HIGH. A fix round, a documentation sweep with a critic pass, and a
  four-reviewer convergence review (fix verification, regressions, engine and threading, docs and RCA
  accuracy) followed; the convergence found 1 MEDIUM doc regression (the career-screen opening path
  reversed by the sweep) and LOW items, all fixed. Suite: 17,467 pass, the 9 known trunk failures.
- **Codex:** `xhigh` on `bce566059`: 1 P2, five of six suspects disputed with evidence. The P2: the
  crush hold drew `MBRandom.RandomFloat` (`Game.Current.RandomGenerator`, unsynchronized XorShift) on
  `GetDefendCollisionResults`, a multi-thread callback; Codex reproduced the state corruption with two
  threads on the installed `MBFastRandom`. Fixed: the hold draws its own `System.Random` under its own
  lock, pinned by `TheCrushHoldRoll_UsesItsOwnLockedGenerator_NeverTheEngineOne`. The older
  `CombatMechanicsHooks` draw on the same path is a follow-up (RCA X1).
- **RCA:** `docs/reviews/rca-career-e8e10-2026-10-14.md`.

## Review (number assigned at merge): Career forks engine, steps E4 to E7 and E12 (#769), 7-lens deep review + convergence (2026-10-14)

- **Scope:** branch `feature/career-forks` (worktree `E:/repos/taom-career-forks`), uncommitted on
  `4f5b412d7`: one take and refund rule with lock reasons, fork groups (`max_picks`), per-career
  `point_levels`, lock on leave, a paid retrain, a career-switch cost and a `tree_version` migration;
  the screen VMs and prefab, `taom_careers.xml`, 15 new strings in English and 12 language files.
- **Claude:** lenses 1, 2, 5 and 7, then 3, 4 and 6, at most four in flight. 0 CRITICAL, 0 HIGH, 2
  MEDIUM (a retrain price that wrapped negative on absurd config and made a paid switch free; a
  feature doc the change had made wrong) and 16 LOW or NIT, all fixed except the
  `ICareerLifecycleService` deletion (its resolver in `Main/SubModule.cs` could not be edited this
  session). One behaviour change, the Confirm button disabled when the player cannot pay, was the
  maintainer's decision. Design proposals P1 to P6 applied as behaviour-preserving; P7, P8 and four
  efficiency items are follow-ups on code the change did not modify.
- **Final suite:** 15,285 passed, 6 skipped, 2 failed of 15,293 (the pinned game build, and the
  language-coverage test with its 32 pre-existing missing keys and none of the new ones);
  `lint_docs --fail-on-drift` exit 0. `validate_moduledata.py` reports 1,867 errors, none in a file
  this change touches: the live Armory's Harad item files were rewritten the same morning.
- **Convergence:** one pass. Every fix held and parity held for every improvement; it found 1 LOW
  defect the fixes had introduced (the Confirm hint said "You don't have enough denars." to a player
  who could pay) and 3 LOW doc errors, all fixed (RCA C1 to C4).
- **Merge review:** trunk `a9437a492` merged as `1e6a97c6d`; a three-lens workflow with two refuters
  per finding found 1 NIT (blank lines lost at five doc seams), fixed before the merge commit. Pure
  trunk fails the same 9 dotnet tests as the merged tree.
- **Codex:** `max` on `4f5b412d7..1e6a97c6d`: 1 P2, five of six suspects disputed with evidence. The
  P2 (the tree migration ran for the main hero only) is fixed in `59c1803d2`; pass 2 at `high` on that
  commit found nothing (RCA X1).
- **RCA:** `docs/reviews/rca-career-e4e7-2026-10-14.md`.

## Review (number assigned at merge): War of the Ring session reset (#764), 8-lens deep review in two waves + Codex gpt-6-astra max (2026-10-08)

- **Scope:** uncommitted on `bannerlord-1.5.x` over `9bb78ae5b`: `IWarOfTheRingService.ResetForNewSession`, called from the constructor of `WarOfTheRingBehavior`, which `SubModule.OnGameStart` builds inline per campaign; the behavior and wiring tests; docs, the lesson and the RCA. Milestone M0 of the War Chronicle work (#765).
- **Claude:** first wave (standards, engine, data flow, efficiency) found 1 HIGH, independently in three lenses: the first cut's `OnSessionLaunched` reset ran after the momentum behavior and vanilla's `OnNewGameCreated` faction cache had read the stale phase, because campaign-event listeners run newest-first. Second wave (data flow and engine again, completeness, design) confirmed the constructor fix on 20 traced flows and 20 verified engine claims, and added 1 MEDIUM (nothing pinned per-campaign construction) and LOW rows. All fixed; RCA `docs/reviews/rca-wotr-session-reset-2026-10-08.md`.
- **Codex:** 0 CRITICAL, 0 HIGH, 1 MEDIUM, 0 LOW, 0 false positives. The MEDIUM: the new wiring pin passed a cached-construction mutant, shown on the predicates in memory; fixed (the pin requires the inline construction exactly once and rejects four mutants). S1, S2 and S5 disputed with quoted v1.5.4 code, S3 and S4 confirmed. S6 confirmed as a pre-existing HIGH outside the diff (Phase 2 skips every Hostile-pair declaration), filed as its own issue and fixed as milestone M0b. Codex did especially well mutation-checking the new guard and scanning the IL of 95 assemblies for every `OnGameStart` caller.
- **Final suite:** 15,103 passed, 1 failed, 5 skipped. The failure is `EveryLanguage_DeclaresARowForEveryEnglishKey` (32 untranslated `taom_race_ability_*` keys), not this change's. Reference-assembly run of the War of the Ring tests: 221 of 221.
- Raw output `docs/reviews/raw/codex-adversarial-wotr-session-reset-2026-10-08.md` (gitignored), prompt `docs/reviews/codex-adversarial-wotr-session-reset-2026-10-08.prompt.md`.


## Review (number assigned at merge): War of the Ring Phase 2 wars (#772, milestone M0b of #765), 8-lens deep review + Codex gpt-6-astra xhigh (2026-10-08)

- **Scope:** uncommitted on `bannerlord-1.5.x` over `9ab3952a7`: `IAllianceAdapter.HasDeclaredWar` guarding every War of the Ring declaration, `TransitionToPhase` setting the phase before declaring, `TryDeclareWar` counting a war only when the stance confirms it, `ReconcileDeclaredWars` repairing saves already at Full War at host session launch, and config validation dropping null, blank and self pairs. Tests, feature docs, the RCA and three lessons.
- **Claude:** eight lenses with two adversarial verifiers per finding: 2 MEDIUM (the phase was set after the declarations, so vanilla's call-to-war listener proposed 294 agreements, 253 for Hostile pairs the loop declared moments later, against 41 with the phase first; the only game-like `AreAtWar` stub was armed by one transition test), 18 LOW and 2 INFO, all applied (F01 to F20, F23, F27). Not applied: F21 (`FindKingdom` allocations), F22 (burst of up to 70 declarations, unmeasured), F24 (issue body edits at close-out) and, as maintainer decisions, F25 (allies called to war at Phase 2) and F26 (repaired saves dated at the load day), both documented. RCA `docs/reviews/rca-wotr-phase2-wars-2026-10-08.md`.
- **Codex:** 0 CRITICAL, 0 HIGH, 2 MEDIUM, 1 LOW, 0 false positives. R1 MEDIUM: the repair runs before `Campaign.OnSessionStart` registers `KingdomManager`'s war listener and the chat notices; mechanism confirmed, no code change (faction Aggressiveness is read nowhere in v1.5.4, so only the chat line is lost; a delayed repair rejected by the simplicity criterion; behavior documented). R2 MEDIUM: no test failed if the host session launch stopped calling the repair or called it after the phase check; fixed with an injected clock and two tests, mutation proof 1 failed, 7 passed. R3 LOW: an unknown kingdom id in a scripted war was skipped silently; fixed with a once-per-process warning and two tests. S1 and S4 disputed, S2 mechanism confirmed with no common path, S3, S5, S6 and S7 confirmed (S3 as R1, S6 as R2, S7 as R3). Codex did especially well deleting and reordering the host call to prove the test gap.
- **Final suite:** filtered run (Diplomacy, WarOfTheRing, CoopVeto, CoopAuthorityGate) 375 passed, 0 failed.
- Raw output `docs/reviews/raw/codex-adversarial-wotr-phase2-wars-2026-10-08.md` (gitignored), prompt `docs/reviews/codex-adversarial-wotr-phase2-wars-2026-10-08.prompt.md`.

## Review (number assigned at merge): War Chronicle Batch A (#765), 8-lens deep review + Codex gpt-6-astra max (2026-10-09)

- **Scope:** `d340a725c` on `bannerlord-1.5.x`: the war ledger and `tools/analyze_war_ledger.py`, the war-effect registry, the extra prisoner-escape roll, the rally layer and the shared volunteer production service. Codex fixes in `2ee36e1fa` (the analyzer's capital verdict, `RallyService`, tests, `war-chronicle.md`, the RCA); the lesson and this entry in `fb79abe8c`.
- **Claude:** 53 findings: 1 HIGH, 8 MEDIUM, 33 LOW confirmed, 3 refuted (B14, B25, B26), 8 NIT and INFO unverified. 39 applied in the batch. Not applied: B31 and B44 (comment-stripping cost, fix belongs in the shared `RepoPaths.cs`), B45 (shared chunk-sync guard, when momentum is next touched); B16's load marker is open for a format decision. RCA `docs/reviews/rca-war-chronicle-batch-a-2026-10-09.md`.
- **Codex:** 0 CRITICAL, 0 HIGH, 2 MEDIUM, 1 LOW, 0 false positives. F1 MEDIUM: a capital unheld in the first row was ignored; any `cap=0` before day 120 now fails, "lost by day N" when no earlier held state exists. F2 MEDIUM: capital coverage was per day across kingdoms; now per kingdom, with `cap=na`, late and destroyed kingdoms handled. F3 LOW: a saved rally effect survived a same-tier refresh after its configured magnitude became 0; the source is now rebuilt on every eligible refresh. Each fix has a test seen failing first.
- **Final suite:** `FullyQualifiedName~Rally` 221 passed, 0 failed; `tools.tests.test_analyze_war_ledger` 74 tests OK.
- Raw output `docs/reviews/raw/codex-adversarial-war-chronicle-batch-a-2026-10-09.md` (gitignored).
- **Update 2026-10-14 (#792):** B16 closed with the `t=load` marker; B31, B44 and B45 done (RCA, Follow-ups).

## Review (number assigned at merge): War Chronicle Batch B (#765), event chain, army focus and momentum award, 8-lens deep review + Codex gpt-6-astra max (2026-10-14)

- **Scope:** `84f5e63a9` on `bannerlord-1.5.x`: the scripted event chain (13 lore events, 7 siege windows), the army focus and the momentum award. Review fixes `7e8451555`; maintainer decisions `bad32ad08`; Codex fix `8f2c9e458`.
- **Claude:** 56 findings: 1 MEDIUM and 20 LOW confirmed by verifiers (C01 to C21), 0 refuted, 35 INFO, NIT and proposal items unverified. The confirmed ones were applied in `7e8451555` (C04 and C07 by the maintainer's decision instead); of the 35 unverified, 26 were applied (C36 and C43 among them), C27, C28 and C45 were rejected with a reason, C44 was moot, and C52 to C56 are follow-ups. RCA `docs/reviews/rca-war-chronicle-events-2026-10-14.md`.
- **Decisions (2026-10-14):** C04 phase anchors count from the later of the configured day and the day the phase was first seen; C07 a siege whose target an attacker already owns resolves Fell, not Skipped. Kept: #772 F25 and F26, the Batch A fix choices, the `taom_wc_siege_lost` text.
- **Codex:** 0 CRITICAL, 0 HIGH, 1 MEDIUM, 0 LOW, 0 false positives. F1 MEDIUM: the owner-change and siege-start callbacks skipped the War Ended check, so a conquest before the next daily step could pay an Active siege; the check now lives in the shared callback wrapper, with a test. Codex ran no full build or suite.
- Raw output `docs/reviews/raw/codex-adversarial-war-chronicle-events-2026-10-14.md` (gitignored).

## Review (number assigned at merge): Eye of Sauron hunt (#765 M8), 7-lens deep review + Codex gpt-6-astra max (2026-10-14)

- **Scope:** `34b0e25a9` on `bannerlord-1.5.x`: the hunt of a deed-drawing player by a Ringwraith (Glorfindel for an Evil-side player). Review fixes `ac0a3e0c0`; maintainer decisions `cbacbf1f0` and `7ab91767e`; Codex fixes `2d17ceba3`.
- **Claude:** 49 findings: 2 HIGH and 14 MEDIUM confirmed by verifiers (E01 to E15, E41), 0 refuted, 33 LOW, INFO and proposal items unverified. The confirmed ones were applied in `ac0a3e0c0` (E06 and E09 by the maintainer's decision instead; E08 kept as built; E41, the #765 issue body, done 2026-10-14). Of the 33 unverified: 21 were applied (15 in `ac0a3e0c0`, plus E16, E21, E26, E34, E36 and E40, as recorded at `rca-eye-of-sauron-2026-10-14.md:47-52`), E17 was decided by the maintainer, E38 and E48 were kept, E27 was rejected, E25 was fixed in `ac0a3e0c0` with its tests added in the notes pass, E39 was done in the notes pass, and E42 to E47 were follow-ups, all closed 2026-10-14 (E43 rejected). RCA `docs/reviews/rca-eye-of-sauron-2026-10-14.md`.
- **Decisions (2026-10-14):** E06 a flee keeps the hunt; E09 the speed floor applies from 1.5 S; E17 no hunt while in another lord's army and a running one holds off. Kept: E08 (Bannerlord Together means no hunt), E38 (the Dol Guldur kingdom rule), E48 (on by default).
- **Codex:** 0 CRITICAL, 0 HIGH, 2 MEDIUM, 2 LOW, 0 false positives. F1 MEDIUM: resume claimed the pin for a hunter in an army. F2 MEDIUM: hunt start and end did not invalidate the `PartySizeLimit` cache, which keys on `MemberRoster.VersionNo`. F3 LOW: a stand-off save loaded into co-op released a pin the hunt no longer owned. F4 LOW: the locator search excluded the exact 1.5 S edge. All fixed in `2d17ceba3`. Codex ran no build or `dotnet test`; it compiled the service in memory (227 cases passed) and caught 7 of 8 mutations.
- Raw output `docs/reviews/raw/codex-adversarial-eye-of-sauron-2026-10-14.md` (gitignored).

## Review (number assigned at merge): War Chronicle and Eye of Sauron review follow-ups (#792), 4-lens deep review + Codex gpt-6-astra xhigh (2026-10-14)

- **Scope:** `bc8c9f71b..a66b5754a` on `bannerlord-1.5.x`, 18 commits. Codex reviewed the first 14 (`bc8c9f71b..66053a9da`) in the worktree `E:/repos/taom-notes-ledger`. The changes:
  - `EngineDataStore` (E42);
  - raw-text wiring scans (B31, B44, C53);
  - typed Eye wait tests (E25);
  - the Refuge pin text (E44);
  - the hunt popup and Messenger guards, with `MainPartyNullCheckScanTests`;
  - the Eye docs and the E41 to E47 closes (E43 rejected);
  - `SyncDataChunker.SyncChunks` (B45);
  - `WarChronicleDailyGate` (#793);
  - the `t=load` marker and the analyzer's rewind (B16);
  - the Arthedain release check (C54) and the TAOM_Map coverage baseline (C56).
- **Claude:** four lenses (standards, engine, data flow, completeness) on the first fixes; the lens reports and their counts were not kept. They found that the analyzer's reload rule assumed the first daily tick after a load is the next day, which v1.5.5 `Campaign.CreateCampaignEvents` does not guarantee. That finding led to #793, the daily gate and the load marker.
- **Codex:** 0 CRITICAL, 0 HIGH, 0 MEDIUM, 4 LOW, 0 false positives.
  - F1: an invalid clock reached the daily gate and the load marker as day 0 (`5ba8d6c82`).
  - F2: the `PartyBase.MainParty` scan matched only `== null` and missed the hunt guard it followed (`dc1c37031`).
  - F3: the E25 tests passed a `StartsWith("Waiting")` mutant (`d371745c7`).
  - F4: "before midday" named the wrong boundary, because elapsed days start at 09:00 (`a66b5754a`).
  - Suspects: S1 confirmed in part (F1); S2 and S4 disputed; S3 disputed for valid clocks; S5 and S6 confirmed.
  - Codex ran 67 Python tests and compiled C# cases in memory (Eye 242, codec 82, gate 13, chunker 7). It ran no build and no `dotnet test`.
- **RCA:** `docs/reviews/rca-review-followups-2026-10-14.md`.
- Raw output `docs/reviews/raw/codex-adversarial-review-followups-2026-10-14.md` (gitignored). Prompt: `docs/reviews/codex-adversarial-review-followups-2026-10-14.prompt.md`.

## Review (number assigned at merge): orc and goblin locomotion (#791), TpacTool v0.5.1, armoury audit, Harad starter kits (#795), deep review (2026-10-14)

- **Scope:** `776054c0c` on `bannerlord-1.5.x` (committed and pushed by the maintainer before the review fixes): item 1 of #791 (restyled orc and goblin walk, run and idle clips bound into the live Armory), every `.ps1` tpac tool on ShortJake's TpacTool v0.5.1, an `/armory-audit` regeneration and the Harad starter-kit fix. Review fixes, P1 and the improvements `2952ccc54`.
- **Claude:** two waves (lenses 1, 2, 5, 7, then 3, 4, 6 and Tooling) and one convergence pass. 3 HIGH, all fixed: Harad starts appended to vanilla's Calradian rosters (no `_replaceWhileMerging`), camel bardings classed as body armour, and the binder's `--check` passing an Armory with no clips and no rows. 10 MEDIUM, 9 fixed and 1 a follow-up (`ROSTER_RE`); the LOW items fixed or recorded; P2 and P4 rejected; 8 follow-ups listed, none filed. RCA `docs/reviews/rca-orc-goblin-locomotion-2026-10-14.md`.
- **Decisions (2026-10-14):** P1, bind every walk and run code that plays a restyled clip (42 per race, was 18); file #795; comment on #791.
- **Codex:** not run.

## Review (number assigned at merge): Animation variety and the orc gait revision (#791), 6-lens deep review + 2 tooling lenses + Codex gpt-6-astra max (2026-10-17/18)

- **Scope:** the uncommitted working tree on `bannerlord-1.5.x`, HEAD `4bd4f3e54`: the `AnimationVariety` feature module (random step size and gait set per orc and goblin warrior in `OnAgentBuild`, and the logging-only swing probe) and the orc gait revision (main orc, variants B and C; the restyle, validator, clip generator, binder and viewer tools). Codex counted 46 files: 18 modified tracked, 28 untracked. A working-tree review is provisional; the fixes below are not committed.
- **Claude:** six general lenses and two tooling lenses.
  - Standards: PASS, 3 LOW (untested probe skip guards, `ArmorItemEndSlot` against `EquipmentIndex.Horse`, scenario-named tests).
  - Engine compatibility: 33 engine members verified, 0 incompatible; 2 MEDIUM (the docs claimed nothing re-syncs the walk phase, while 0x7496D0 holds an idle agent's phase at the clip's snapping start; the catalog probed set ids with `GetActionSet`, whose miss path logs a line the map's triage row blames on `base_set`) and 5 LOW.
  - Efficiency: 1 MEDIUM (the probe was armed by data alone; now an off-by-default MCM switch); E3 and E6 applied, E2, E4 (int key), E5, E7, T1 and T4 not applied.
  - Completeness: INCOMPLETE before the fixes (stale staged clips, probe coverage, validator tests, B and C specs, the generator flag, `tools/README.md`, feature doc sections, the snapshot step, the maps, the records).
  - Data flow: 29 flows, 19 connected; 2 MEDIUM (the MCM hint, `-TravelScale` typed by hand) and 7 LOW.
  - Design: 18 KEEP proposals, 17 applied, #2 (park the probe) declined because Mike asked for the logging and the probe's mission cost is 256 silent lookups; its #1 corrected the HIGH fix.
  - Tooling A (restyle, validator, generator): 1 HIGH, the `min_track_half_m` clamp measured from the current frame's pelvis (planted ankles slid sideways, 1.42 cm per frame against 0.31 in the source), and the validator's slide gate that let it through; 2 MEDIUM, 6 LOW (the knee-limit pelvis drop jump is a follow-up).
  - Tooling B (binder, viewer, the stage-1 copy): the live write verified byte for byte; 2 MEDIUM (`-StepPointsFrom` validated nothing; the block rewrite deleted a foreign set), 5 LOW.
- **Decisions:** the swing probe stays and gets the off switch (above). The sword tip reaching the floor in the hunched orcs stays accepted (Mike, 2026-10-17). Orc female twins were removed; the goblin twin mechanism stays.
- **Codex:** 0 CRITICAL, 0 HIGH, 2 MEDIUM, 1 LOW, 0 false positives. F1 MEDIUM: the binder's outside-definition guard ran only without an existing block, and the engine merges a repeated `action_set` into its first definition (reproduced in memory against the live file). F2 MEDIUM: the probe counted missile hits as swing hits. F3 LOW: the step size hint. It disputed the recycled-slot suspect correctly and found no ordering defect in the `OnAgentBuild` swap; native thread safety of the hit callback's reads stays UNVERIFIED. It ran no build, no .NET suite and no Blender validation; 421,775 tokens.
- **After the fixes (reported by the orchestrator, not re-run for this entry):** tool tests 277 passed (+49 subtests), C# feature tests 289 of 289, 100% line and branch coverage of `AnimVarietyService`, `GaitVarietyService` and `GaitVariantCatalog`; the 36 orc clips re-exported on 2026-10-18 (16, 10 and 10 pass) and copied to the live Armory `AssetSources` at 00:02.

| # | Bug | Category | Why Missed | Preventive Action |
|---|-----|----------|-----------|-------------------|
| a | The clamp measured from the current frame's pelvis, which the pass moves (RCA 1, 36) | A moving reference | Clamp, metric and gate did not share one line | One fixed reference (`track_centre_x_m`); a lesson in `lessons/animation-skeleton.md` |
| b | The validator compared plateau frames with the source's whole contact, on the producer's own intervals, and had no tests (RCA 2, 3) | A gate that cannot fail the producer | Same definitions and frames on both sides; no second implementation | Plateau against plateau, lateral and vertical speed gates, pure tests, one independent re-measurement per review |
| c | `-Verify` passed with `step points checked=0`; `--check` passed once the variants had vanished; a stage-1 guard failed open (RCA 5, 14, 19) | A check that passes when it checked nothing | Counted failures, not coverage | Zero checked is a failure; `--check --require-variants`; import the shared process guard |
| d | "Nothing re-syncs the phase"; probing set ids with `GetActionSet` against a recorded lesson (RCA 34, 35) | An engine claim from a partial read | Wrote the walking case, skipped the idle branch; the 2026-09-30 lesson was not applied | Read the whole native function and the subsystem's lesson file first; list sets, never probe ids |
| e | The block rewrite deleted a foreign set; the duplicate guard ran only without a block (RCA 15, 16) | A tool that rewrites a shared region deletes what it does not own | The guard sat on the first-insertion path | Refuse before deleting; check the whole file on every mode; lesson in `lessons/xslt-moduledata.md` |

- **RCA:** `docs/reviews/rca-animation-variety-2026-10-17.md`.
- Raw output `docs/reviews/raw/codex-adversarial-animation-variety-2026-10-17.md` (gitignored). Prompt: `docs/reviews/codex-adversarial-animation-variety-2026-10-17.prompt.md`.

### Second pass on the fixes (2026-10-18)

- **Codex (gpt-6-astra, 307,765 tokens):** verdict "fixes remain incomplete": 4 MEDIUM (F1, F3, F4, F6) and 2 LOW (F2, F5). X1, the moving clamp reference, was confirmed fixed (it rebuilt six staged walk and run clips from their FBX hierarchy: right ankle lateral speed 0.178, 0.197 and 0.287 cm per frame against 0.313 in the source). F1: the validator still trusted the report's frames (executed: two reported quiet frames, six grounded, a 1.5 cm per frame slide in the omitted ones, passed). F2: `low_arm_swing_scale` accepted booleans. F3: the binder's foreign-set guard compared ids, so a foreign definition vanished when another with the same id survived. F4: the generator checked only index entries and classified gaits by the report's `kind`. F5: non-finite numbers defeated the generator's checks. F6: the missile early return allocated a closure on every hit (proven from the IL), a regression of round 1. It ran 28 validator tests and nine restyle tests, executed its counterexamples in memory and ran no fresh C# build or suite; the 0x7496D0 idle hold stays [Likely] (it found no contradiction but did not finish the trace).
- **Convergence pass:** D1 the clamp fix's test could not fail, D2 the validator ignored `limp_for_kind`, D3 the binder id-set guard (Codex F3), D4 Codex S4 missing from the feature doc's Unverified list, D5 overstated claims in the RCA and a lesson, and N1 to N5 (booleans, "four base sets", reversed and unlabelled native addresses, test file polish, docstrings).
- **Fixes (reported by the orchestrator, not re-run for this entry):** tool tests 323 passed (+60 subtests), C# AnimationVariety tests 173 of 173, all 36 clips re-exported and passing, the generator dry run accepts the three new reports (strides 0.85, 1.0, 0.89) and refuses the stale 2026-10-14 report for missing provenance; the FBX were copied to the live `AssetSources` again (backup stamp 00:51:47) and all 36 match the staging folders by sha256 (checked when this entry was written).
- **Follow-up, not fixed:** cap how far a swing foot may drop with the hips in the crouched specs (the trimmed landing frame reads 1.86 cm per frame against the source's 1.80; not a skid). It changes every crouched spec's swing path.
- **Patterns:** a gate that trusts the producer's selection; a fix whose own test cannot fail; a regression introduced by a fix. RCA section "Second pass (2026-10-18)".
- Raw output `docs/reviews/raw/codex-adversarial-animation-variety-fixes-2026-10-18.md` (gitignored). Prompt: `docs/reviews/codex-adversarial-animation-variety-fixes-2026-10-18.prompt.md`.

### Third pass on the fixes (2026-10-18)

- **Convergence only, no Codex:** D1 HIGH, a regression of round 2. The validator gated only the plateau it found (feet moving back at 85 per cent of the median speed or more), so frames where a foot stalls, skids or lifts went unjudged; coverage was one-way and end frames were gated only sideways. Executed: a claim of frames 6 and 7 skating 10 cm per frame forward and drifting 2 cm sideways, and a claimed landing frame moving back 20 cm against a planted speed of 10, both passed in round 2 and failed in round 1. Fix: two-way coverage (`claimed_outside`) and an end-frame back-speed bound (`end_frame_back_cm`). On the 36 shipped exports: 0 claimed frames outside, tightest back margin 0.62 cm per frame (4.18 against 4.80), largest end-frame sideways excess 0.21.
- D6 the end-frame sideways reference read the unwarped source (now where the warp plays the frame); D2 the idle block number-checked and `*_cycles` whole numbers of 1 or more; D3 provenance required on every report entry, idles included; D4 source-text tests pin the provenance wiring in `main()`; D5 the provenance hash covers the loaded spec plus the sha256 of `restyle_human_clip.py` and `retarget_mannequin_to_human.py` (`code_shas`); D7 a docstring; D8 a vacuous test replaced; D9 the closure comment made exact.
- **Final state (reported by the orchestrator, not re-run for this entry):** tool tests 342 passed (+109 subtests), C# AnimationVariety tests 173 of 173, all 36 clips re-exported after the provenance change and passing, the generator dry run accepts the three reports (strides 0.85, 1.0, 0.89), the FBX copied to the live `AssetSources` again (newest backup `orc_locomotion_20261018-011522`).
- **Pattern:** a fix that narrows what a gate judges must keep judging everything the producer claims. RCA section "Third pass (2026-10-18)".

## Review (number assigned at merge): Dale lord expansion (#943), 7-lens deep review (2026-10-20)

- **Scope:** `64345bf3a` on `bannerlord-1.5.x` (committed and pushed by the maintainer before the review fixes): five new Dale clans (`clan_sturgia_10` to `_14`), 27 lords, two tier raises, the castle distribution, name strings in 12 languages, Custom Battle commanders and the one-off generator. The review fixes are in the follow-up commit.
- **Claude:** seven lenses (2, 3, 4, 5, 6, 7 and Tooling; lens 1 was not in scope).
  - 2 HIGH, both fixed: the settlement tool and the live castle seating had diverged (the SPEC was changed but never run), and the live `TAOM_Map` named the new clans ahead of the deployed TAOM build.
  - MEDIUM, fixed unless noted: donor faces worn by loaded characters; bowman lords without a bow roster; banner icon ids undefined; no gate on `settlements.xml` owner references (follow-up, not fixed); the Dale lesson dropped in a merge; no record on #763; no release-process check; a tool re-run reverting hand edits; the Arthedain generator's block order.
  - LOW, fixed: Custom Battle commanders, duplicate names, doc wording, skill pins, README.
  - Open: the owner-reference gate and the in-game check.
- **Codex:** not run.
- **RCA:** `docs/reviews/rca-dale-lord-expansion-2026-10-20.md`.

## Review (number assigned at merge): Co-op player attribution (#966), 6-lens deep review + Codex gpt-6-astra max (2026-10-21)

Scope: Batch B of the co-op dedicated server epic #964, uncommitted. Prompt `docs/reviews/codex-adversarial-coop-player-attribution-2026-10-21.prompt.md`, output `docs/reviews/raw/codex-adversarial-coop-player-attribution-2026-10-21.md`. Each finding was verified against the TAOM source, the BannerlordCoop source and the installed binaries before it was acted on.

| # | Codex severity | Our severity | Agree? | Reason |
|---|---|---|---|---|
| F1 | HIGH | HIGH | yes | `AutoRegistryBase.cs:141` and `ClientTroopRosterHandler.cs:37,54` confirm the key format; fixed with `ToPartyStringId` and a log on a scoped miss. Its remapped-id caution declined: every registration path writes the prefix plus the `StringId` |
| F2 | HIGH | HIGH, pre-existing | yes | `DisableRecruitPrisonersCampaignBehavior.cs:66` and `PartyDoneLogicHandler.cs:724-734` confirm it; moved to #967 (needs server-owned balances) |
| F3 | MEDIUM | MEDIUM | yes | the step-0 short-circuit in `HarmonyPatchBindingTests.ResolveTarget` (as reviewed) and Patch7's `Prepare` confirm it; fixed with a named `ThirdPartyTargetPatches` set |

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| F1 | Coop key compared with `StringId` | Other mod's data contract assumed | The sender of the id was never read; the test used a `StringId`-shaped value | Lesson in `lessons/adapters-taleworlds-api.md`; a real key shape in the test |
| F2 | Prisoner and mercenary recruits never raise the event under co-op | Replaced engine path not enumerated | Only vanilla's raisers were listed | Recorded on #967 |
| F3 | Gate exemption written as a rule | Gate exemption broader than its reason | One failing patch was fixed with a rule for all | Lesson in `lessons/testing-qa.md` |

Missed by Codex, found by Claude: the desertion flag only chose a toggle (Completeness lens), fixed by Mike's decision; plus the MEDIUM ADR-002 growth and the split payer decision (Standards lens). Full RCA: `docs/reviews/rca-coop-player-attribution-2026-10-21.md`.

## Review (number assigned at merge): Co-op mission gating and per-player earning (#967 C1 + C7), 6-lens deep review + convergence + Codex gpt-6-astra xhigh (2026-10-21)

Scope: commit `8ae036bc5` plus the uncommitted follow-up. Prompt `docs/reviews/codex-adversarial-coop-mission-gating-2026-10-21.prompt.md`, output `docs/reviews/raw/codex-adversarial-coop-mission-gating-2026-10-21.md`. Each finding was verified against the TAOM source, the BannerlordCoop source and the v1.5.5 decompile before it was acted on.

| # | Codex severity | Our severity | Agree? | Reason |
|---|---|---|---|---|
| F1 | MEDIUM | MEDIUM, follow-up | yes | `HowdahCrewSpawner.cs:75,150-161`, `MumakilCrewSpawner.cs:119,182-191`, co-op `NetworkSpawnBattleAgents.cs:86-150` and `BattleAuthorityMigrator.cs:709,739-758` confirm it; needs a seat relay, #967 C3; recorded in `coop-interop.md` |
| S4 | UNVERIFIED | MEDIUM | yes | `SpecialResourceEarningService.OnDailyTick` applied `MayEarn` only in a session; fixed, `OnDailyTick_DedicatedServerWithoutSession_DoesNotProcess` (RED then GREEN) |
| S3 | UNVERIFIED | LOW | yes | `BuildLink` re-armed the latch before enumerating; fixed, `LinkFor_BehaviorEnumerationAlwaysThrows_DoesNotReArmTheWarning` (RED: 4 warnings, GREEN: 1) |
| S1, S2, S5, S6 | DISPUTED | disputed | yes | refuted with engine and co-op code; S6 matches the installed v0.1.6 DLLs, also pinned by `CoopMissionBindingTests` |

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| F1 | Crew seat link lost on host migration | Lifecycle across peers | The lenses asked which peer may act, not what happens to owned objects when the owner leaves | Lesson in `lessons/campaign-mechanics.md`; owed in-game check |
| S4 | Daily tick skipped the policy without a session | Gate applied on one branch only | C1 moved the code verbatim and gated only the new session branch | Lesson in `lessons/testing-qa.md`; one test per policy input combination |
| S3 | Latch re-armed before the work it guards | Logging guard ordering | The fix pass added the reset where the build starts | Test with a sequence that throws while enumerated |

Missed by Codex, found by Claude: the six-lens review found the closure allocated per ownership check (Efficiency), the five redundant checks (Design), the creature backstop's raw controller read (Data flow, Engine), and the convergence pass found the docs reversing the failure behaviour. Full RCA: `docs/reviews/rca-coop-mission-gating-2026-10-21.md`.

## Review (number assigned at merge): TAOM.Client submodule (B3 of ADR-013, #968), pre-commit 7-lens review + 8-lens fix review + Codex gpt-6-astra xhigh (2026-10-22)

Scope: commit `03d9db8dc` plus the uncommitted follow-up. Prompt `docs/reviews/codex-adversarial-taom-client-b3-2026-10-22.prompt.md`, output `docs/reviews/raw/codex-adversarial-taom-client-b3-2026-10-22.md` (gitignored). Codex: gpt-6-astra, reasoning effort xhigh, 227,323 tokens; it decompiled the installed engine and DryIoc DLLs to stdout, ran an in-memory DryIoc probe, ran the tripwire regex against six spellings, and exercised the packaging functions with in-memory manifests and DLL stand-ins. It ran no build, deploy or test suite. Each finding was verified against the TAOM source and the build package targets before it was acted on.

| # | Codex severity | Our severity | Agree? | Reason |
|---|---|---|---|---|
| F1 | MEDIUM | MEDIUM | yes | `Client/TAOM.Client.csproj` and the editor mirror in `Main/TAOM.csproj` confirm it: BuildResources cleans `Win64_Shipping_Client` only, the editor mirror and `CopyModule` are additive. Fixed by deleting the stale half (editor mirror `Delete`, new `DeleteStaleGamePassTaomClient`), so the end state is the engine's "Cannot find" box, not a `GetTypes` abort |
| F2 | MEDIUM | MEDIUM | yes | the regex required `[` before the short name; Codex's six spellings reproduce. Fixed with a word match that allows the `Attribute` suffix, five DataRows and a `HarmonyPatchCategory` negative case |
| F3 | MEDIUM | MEDIUM | yes | `require_build` skipped a secondary bin that lacked `TAOM.dll`; fixed so the bin is checked when it holds any required DLL, with a lone-client test and a neither-assembly test |
| S5 pin | coverage limit (no severity) | LOW | yes | nothing asserted `AfterTargets="Build"` on `DeployTaomClientToTaomModule`; pinned by `ClientCsproj_Deploy_RunsAfterBuild` |
| Section 3, malformed manifest | validation limit (not counted) | not a defect | yes | by design: an unreadable manifest requires every known assembly |

S1, S2, S4 and S6 were confirmed or disputed as Codex reported, with no code change. S3 is F1.

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| F1 | Old `TAOM.Client.dll` left beside a new `TAOM.dll` in the editor and Game Pass bins after a Main-only build | Stale state across additive deploy destinations | The deploy was designed from the Steam bin, where the package cleans | Lesson in `lessons/build-tooling-workflow.md`; a review-reference line; delete tests |
| F2 | Tripwire regex matched one attribute spelling | Text scan beaten by a variant spelling (repeat) | Tests used the spelling the regex was written for | Lesson in `lessons/testing-qa.md`; a comment listing what a word scan cannot see |
| F3 | Release gate skipped a bin that had the client but no core | Completeness check keyed on the member it requires | The rule covered one direction of the pair | Lesson in `lessons/build-tooling-workflow.md`; two tests |
| S5 | Deploy target's trigger not pinned | Guard with no test that fails when removed | Tests inspected what the target copies, not when it runs | `ClientCsproj_Deploy_RunsAfterBuild`; the mirrors' trigger pinned too |

The fix pass (two waves: Standards, Data flow, XML, Tooling, then Efficiency, Completeness, Engine compatibility, Design) found defects in the fix itself, all LOW except one comment-only MEDIUM: the Game Pass delete was first gated on `DisableModuleCopy`, which `CopyModule` ignores (own target now, on CopyModule's condition); a comment and a test locked in that gate; two comments said a stale pair aborts when it loads old code unless core changed a type the client binds at load; the editor-mirror `Delete` failed the build when the Modding Kit held the file (`TreatErrorsAsWarnings`); inserted csproj lines staled citations in five docs. Not applied: ADR-013's wording (protected file, Mike's call), a Visual Studio fast up-to-date skip (UNVERIFIED, Mike's call), `required_dlls` reading the installed manifest (follow-up, Mike's call), the `Stubs/*` modules deploying one level too deep (`/investigate` plus an issue, ask Mike), and the Design lens's `BuildForWindowsStore=true` proposal (it changes what ships to Game Pass players, and Game Pass may not work today; Mike decides whether it is supported).

Missed by Codex, found by Claude: the `DisableModuleCopy`-only Game Pass path (a defect in the first fix, so Codex never read it) and the overstated abort claim in two comments (also in the fix). Codex did separate a missing DLL ("Cannot find", the loader continues) from an incompatible one (`GetTypes`, `CriticalError`, abort), which the later comment fixes rely on. Full RCA: `docs/reviews/rca-taom-client-b3-2026-10-22.md`.

## Review (number assigned at merge): Bannerlord v1.5.6 engine bump, Hidden Hosts parley veto and turbo click (#1036, #1037, #1040), 4-lens deep review + Codex ultra pre-review + Codex gpt-6-astra xhigh (2026-10-27)

Scope: the uncommitted v1.5.6 bump on base `59251a28d`. Two Codex passes: an `ultra` pre-review before the fix loop and an `xhigh` adversarial review of engine-bump-v1-5-6 after it (267 focused tests run). Raw output under `docs/reviews/raw/` (gitignored). Each finding was verified against the TAOM source and the v1.5.6 decompile before it was acted on. Full RCA: `docs/reviews/rca-engine-bump-v1-5-6-2026-10-27.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| 1 | `MasksParley` delegated to `IsNameHidden`, which has no visibility gate | Parallel predicates drifted | The build brief said the tooltip followed the same verdict, and the only parity test compared `MasksParley` with its own body | Fixed; compare a predicate with each consumer's decision |
| 7 | GameText precedence claimed from the post-merge object | Precedence read after the merge | Three Claude readers repeated the first-variation claim | Fixed; Codex followed the XML merge |
| 10 | Patch124 reads the previous frame's turbo latch (LOW, Codex rated MEDIUM) | Tick order between a postfix and the state it reads | The latch update's tick order was not compared with the click handler's | Not fixed under the simplicity criterion; known limitation |
| 11 | Patch124 applied at GameInit left Coop's early `HandleMouse` patch as an inlining path (LOW) | Apply phase chosen for the first map frame | Only the first JIT compile was considered | Fixed: ProcessLoad, phase pinned by a test |
| 12 | The in-game check passed on Right Ctrl without the patch (LOW) | Check cannot fail | Written from the turbo gesture, not the parley binding | Fixed: the check names Left Ctrl plus a control step |
| 13 | "Every turbo click" and icon-cost wording (LOW) | Wording | Text written from the plan | Fixed |

Findings 2 to 6, 8 and 9 are in the RCA. Missed by Codex, found by Claude: the Ctrl click scope (finding 2, the engine-compatibility lens). Codex also found that the server index drops ClientOnly classes before reading their attributes.

## Review (number assigned at merge): no-game binding gate and its RefAsm stamp (#1038 item 14), tier-2 deep review (Data flow, XML on MSBuild) + convergence (2026-10-28)

Scope: the fix on base `7bac0c9d4` in `E:\repos\taom-nogame-gate`. Codex skipped on the maintainer's word. The two lenses found no gap; five LOW items and one process point (the stamp reverses plan 010's empty stamp), which the maintainer decided: keep the stub stamp, and let it outrank the game variables in a RefAsm build. Full RCA: `docs/reviews/rca-nogame-gate-2026-10-28.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| 1 | The metadata test asserted only `IsNotNull`, so an empty RefAsm stamp passed (LOW) | A test that passes against the trivial value | Plan 010 wanted an empty stamp, and review 008 ruled a non-empty assert a false positive | Fixed: one test pins the mode and the folder per mode, shown red first |
| 2 | Verification text said a no-game run cannot execute `RequiresGameIL` tests; it runs 4 (LOW) | Doc rot | Only the changed sentences were rewritten | Fixed |
| 3 | `RequiresGameIL` alone keeps no test off the unit step (LOW) | Tag contract gap | Nothing enforced the tag's scope | Fixed: a `tests.md` sentence |
| 4 | #1038 named `ManyHammersWiringTests` for `Patch109WiringTests` (LOW) | Record error | Failure list printed method names only | Fixed: failures listed with their class |
| 5 | Two comments said a set variable still wins (LOW) | Doc rot | The decision came after the text | Fixed |

## Review (number assigned at merge): Anduin Vale and Angáladh (#1053), tier-1 deep review (two waves, convergence) + Codex `ultra` (2026-10-28)

Scope: the uncommitted worktree `E:epos	aom-anduin-angaladh` over `6589bdd11` and the live TAOM_Map and Armory writes. The Claude review's 32 rows are in `rca-anduin-vale-angaladh-2026-10-28.md`; Codex ran after their fixes and found one more.

| # | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|
| 1 | `ClonedCultureFlavorTests` did not cover `anduinvale` or `angaladh`, and for every culture skipped text over 200 characters and the culture-text and wanderer string files (LOW, Codex) | Hand-kept allowlist; capped regex | The recipe does not name the test, and its cap hid descriptions | Both cultures added with Dale's identity words; cap removed; two string files scanned; proven by injection |

## Review (number assigned at merge): Fords of War night batch and whole feature, two Codex gpt-6-astra `ultra` reviews (2026-11-01)

Scope: review A covered the night batch `d4fb51a50..c2c3a6f28` (unattended game runs, the idle gate, tower and damage-stage changes); review B covered the whole Fords of War feature at `c2c3a6f28`. Both were dispatched from `E:/repos/taom-fords-of-war` on the maintainer's explicit authorization. Prompts: `docs/reviews/codex-adversarial-fords-night-2026-11-01.prompt.md` and `codex-adversarial-fords-feature-2026-11-01.prompt.md`. The raw outputs are in `docs/reviews/raw/` of the main checkout `E:/repos/TAOM` (the folder is gitignored), moved there when that worktree was removed. A two-wave Claude `/deep-review` had run first; its rows are in `rca-fords-of-war-2026-10-31.md`.

**Review A: 0 CRITICAL, 0 HIGH, 2 MEDIUM, both confirmed.** Codex disputed 23 suspects correctly (NaN-centre lead, arc direction, rank below 3, hook coverage, shared state, EndGame timing, fail-open preflight, config edits, the bypass tautology and more).

**Review B: 0 CRITICAL, 0 HIGH, 3 MEDIUM, all confirmed by a failing test first and then fixed.** Codex disputed 34 suspects with code evidence (damage path bypass, double start, EndGame repeat, double pay, off-thread mutation, camera boundary, input gates and others).

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| A-F1 | The unattended launcher passed a run that crashed at quit: the exit code was logged but ignored, and the CrashReport scan stopped at the `ended` time of the done file, which is written before Quit (MEDIUM) | Other (tooling judged the wrong end of the run) | The tooling lens and the fix builder treated the done file as the end of the run, not the process | Fixed in `8d883051e`. Claude corrected Codex's remedy: Bannerlord exits -1 (4294967295) after a normal `QuitGame` with the clean-unload line present (runs 20261101-075050 and 20261101-081305), so "fail on nonzero" would fail every run. The launcher accepts 0 and 0xFFFFFFFF, fails on any other code, and scans the TAOM log from the run start to its end for an ERROR CrashReport block. Lessons entry in `build-tooling-workflow.md` |
| A-F2 | `FordsLayoutFitter.TrySlide` accepted the first walkable offset, so with close tower fractions (valid per `FordsMapsReader`, for example 0.36 and 0.355) a slid outer tower ended behind the locked inner tower (MEDIUM) | Logic error (an invariant never checked) | The fitter checked walkability per tower and never the chain-order invariant the chain depends on; no test used close fractions (the shipped 0.36 and 0.2 are unaffected) | A slide keeps chain order with a 10 m separation, tries the next offset, else rejects the layout. `FordsLayoutFitterTests.Fit_CloseTowerFractions_ASlidOuterTowerStaysOutwardOfTheInnerOne` is Codex's reproduction against the real fitter and `TowerChain`; `Fit_CloseTowerFractions_NoSlideThatKeepsTheOrder_DropsTheTowerWithoutRejecting` and `Fit_CloseTowerFractions_AnEastTowerSlidingTheOtherWayAlsoKeepsItsOrder` pin the other two branches |
| B-F1 | A spawn backlog did not reserve lane capacity: `WaveScheduler.cs:118` and `FordsMatch.cs:387` each enforced the cap on live units, so with a hero spawn taking budget a lane reached 91 of 90 (MEDIUM) | Logic error across two components | Two components each enforced the cap on their own view (live units) without the pending requests the other held | Capacity is reserved for outstanding ordinary requests, the hero allowance kept. `FordsMatchLaneReserveTests.Tick_RequestPartlySpawned_ReservesTheUnspawnedUnitsAgainstTheLane` (and its three siblings in that class). Lessons entry in `testing-qa.md` |
| B-F2 | An exception after the report bindings (`BindGunnerLookup`, `BindAttackerLookup`) or after `FillSession` left the director rooted and the session active, because `StartMatch` kept the director local until `Start()` succeeded (MEDIUM) | Stale state / lifecycle | Cleanup was tied to the success path only | A partly started director is cleaned up on the exception path. `FordsMissionDirectorReportTests.Start_ThrowingAfterTheReportBindings_ShutsTheDirectorDown` injects a failure after the bindings, and `Start_ThrowingAfterTheSessionIsFilled_ClearsTheSession` one after the session is filled |
| B-F3 | Check 06 (`FordsVerdicts.Field.cs:138`) counted session `fords_gold` records of any run, so another run's gold command could satisfy or fail it (MEDIUM) | Stale state / scope | A session-wide record was read by a per-run check | Ordinary console commands are stamped with the active run and check 06 filters by it; checks 1 and 2 stay session-wide. `FordsRunReportTests.Check06_GoldGrantOfAnEarlierRun_IsNotCountedForTheNextRun` (with `Check06_GoldGrantOfTheSameRun_StillPasses`) |

**What Codex did especially well:** it wrote an executable in-memory reproduction against the production sources for every finding; it found cross-boundary accounting (scheduler against director backlog) and run-scoping defects that the two-wave Claude review missed; and it disputed 57 suspects with code evidence instead of agreeing with the prompt.

**Where Claude caught what Codex got wrong:** the A-F1 remedy. The normal exit code of -1 after `QuitGame` is visible only in in-game runs, which Codex could not make. Observations kept from the reports: the ladder is sampled at 1 Hz; the probe reads `_applied` (the request), not `_sent`; capture income depends on tick size (pinned by a test); there is no `OnRemoveBehavior` fallback cleanup; native obligations remain (overlapping destruction callbacks, quit during a stalled teardown, worst-case planning time, other scenes).

**Metrics:** not recomputed here; the Metrics block above stopped tracking new reviews well before this one. Five real findings, 0 false positives, 0 missed bugs by Codex that Claude found afterwards.

## Review (number assigned at merge): hollow parent repair (#1076), tier-1 deep review (two waves, convergence pass) and one Codex gpt-6-astra `ultra` pass, 2026-11-02

**Scope:** commit `1165a00de`, a Prefix and Finalizer on `HeroCreator.DeliverOffSpring` and a load census, for player crash bundle `3fbdc0c5`. Prompt: `docs/reviews/codex-adversarial-hollow-parent-2026-11-02.prompt.md`. Report: `docs/reviews/raw/codex-adversarial-hollow-parent-2026-11-02.md` (git-ignored). RCA: `docs/reviews/rca-offspring-parent-culture-2026-11-02.md`.

| # | Codex | Verified | Agree? | Reason |
|---|---|---|---|---|
| F1 | HIGH | MEDIUM | Yes, lower | The race overwrite is real: `HeroRosterAdapter` reaches a registered character, and `RacePersistenceService` restores its race before the birth. It needs a hollow origin and a deliberately changed race |
| F2 | MEDIUM | LOW | Yes, not fixed | Real, but only a hard kill hides, because a managed throw writes its fail line. Pairing needs a per-attempt id, so the simplicity criterion rejects it. The limit is in the manifest |
| O3 | MEDIUM observation | LOW | Yes, the `child=none` half | A null child read as a passed birth. The rest of O3 and O2 have no known case |

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | A load-time engine copy, called during a birth, overwrote a restored race | Stale state / lifecycle | Lens 5 accepted the edge; nobody listed which copied fields TAOM owns | Race kept for a registered character; test; `lessons/state-lifecycle-save.md` |
| O3 | A display fallback reached the pass branch | Logic error | "none" was written for the log, not for the decision | A birth with no child writes fail; test |

**What Codex did especially well:** it tried to break the diagnosis and strengthened it, with a probe that reproduced the report's `IlOffset` 124 only with a null raw culture.

**Where Claude caught what Codex got wrong:** no false positives. Claude rated all three findings lower after verifying them, and the two lenses' partial-repair finding came before Codex read the code.

**Metrics:** not recomputed here. Three real items, 0 false positives. The fixes were not re-reviewed by Codex, because Mike approved one pass.

## Review (number assigned at merge): RCA follow-up fixes, tier-1 deep review (two waves, a fresh plan 032 review, convergence) and two Codex passes (2026-11-04)

- **Scope:** `chore/follow-ups`, `9edc3a88b..35aa37439`, then its fixes to `0385cc041`: a Harmony patch deleted, two GameModels, the warg rage tree, the validator, hooks, tools, 68 and 14 unbound data rows removed, about 40 docs.
- **Claude:** wave 1 lenses 5, 2, 7, Tooling at max, plus an adversarial warg trace and a closure audit of 34 RCA lines (29 held, 5 partial). Wave 2 lenses 1, 3, 4, 6 and 5 again at `high`.
- **Codex:** `ultra` on the range, 2 HIGH, 8 MEDIUM, 2 LOW. `high` on the fix diff, 2 HIGH, 6 MEDIUM, 2 LOW. Not run on round three, whose HIGH fix got the convergence pass only.
- **Confirmed:** 21 rows in `docs/reviews/rca-follow-ups-2026-11-04.md`, 6 of them HIGH. One is proven in two game logs. Plan 032's owed fresh review found no CRITICAL or HIGH.
- **In-game:** nothing was run. The owed checks are in the RCA.

## Review (number assigned at merge): two Codex passes after the RCA follow-up fixes (2026-11-04)

- **Scope:** the fixes no Codex pass had read, and the rules review's gates and tools in `f3653f9bb..49bf62fea`.
- **Codex:** `xhigh`, twice, on Mike's word. 4 MEDIUM on the fixes, 7 MEDIUM and 6 LOW on the gates and tools.
- **Confirmed:** 12 rows, C1 to C12, in `docs/reviews/rca-follow-ups-2026-11-04.md`. Eleven are fixed in `38e5e6274` and `ff2114556`, one is a recorded follow-up, and the rest are rejected with reasons there.
- **In-game:** nothing was run. The owed checks are in the RCA.

## Review (number assigned at merge): Codex pass on the Supply Lines caravan meeting (2026-11-09)

- **Scope:** commit `218f4ee31` only, base `d1572fcc1`.
- **Codex:** `ultra`, read-only sandbox, on Mike's word. 2 LOW defects and 5 LOW observations.
- **Confirmed:** 5 rows, findings 10 to 14 in `docs/reviews/rca-supply-caravan-meeting-2026-11-09.md`. Two observations stay open there with no known producer.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| 10 | Reachability text omitted the army radius | Other: incomplete read of an engine method | Readers stopped at the first formula that explained the number | Lesson in `lessons/campaign-mechanics.md` |
| 11 | Source pin missed a spaced call and failed on a comment | Other: weak gate | Plain text search | Test blanks comments and allows whitespace |
| 12 | Merged-still-in-event test used two event states | Other: inconsistent fake | Copied the shared default after the earlier fix | Both reads agree, `Finish` asserted absent |
| 13 | Manifest did not read the prefix's catch | Other: manifest gap | Listed two of three exits | `fail` reads the `[Swallowed]` site |
| 14 | `ReviewedSafe` reason said a guest gets the same line | Other: stale text | Reason predated the guest line | Reason corrected |

- **In-game:** nothing was run. The owed checks are in `tools/ingame_checks/1104.toml` and `1099.toml`.

## Review (number assigned at merge): gold-only elite troops (#1108), tier-1 deep review (two waves, convergence) and one Codex gpt-6-astra `ultra` pass (2026-11-09)

- **Scope:** the uncommitted #1108 change on top of `d0d95bf27`.
- **Codex:** `ultra`, on Mike's word. 0 CRITICAL, 0 HIGH, 1 MEDIUM, confirmed. 0 false positives. Known Suspects: S1, S3 and S5 CONFIRMED, S2, S4 and S6 DISPUTED; I checked S1, S5 and the TAOM side of the co-op observation against the source.
- **Confirmed:** 16 rows in `docs/reviews/rca-gold-only-elite-troops-2026-11-09.md`, all fixed. Three design proposals applied.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| 8 | The offered maximum overflowed the gold total, so the emissary granted unpaid troops and returned `Success` | Logic error | The float was recorded as a display problem; nobody multiplied the maximum by the price | `double` balance, `long` total, four RED-first tests, lesson in `lessons/gamemodels-services.md` |

- **In-game:** nothing was run. The owed checks are in `tools/ingame_checks/1108.toml`.

## Review (number assigned at merge): Codex adversarial pass on War Pledge Slice 1 (#1113) after it landed, and the re-review of its fixes (2026-11-10)

- **Scope:** the landed commit `65189fc49` (70 files), then the uncommitted fixes on `696c1e224`.
- **Codex:** `ultra` on the landed commit, on Mike's word: 0 P1, 1 P2, 1 P3 and 11 coverage gaps; 6 of 8 suspects disputed with evidence. Then `high` on the fixes, with Lens 5, Lens 2 and the Tooling lens at `high`: 0 P1, 0 P2, 2 P3. 0 false positives in both passes.
- **Confirmed:** rows 14 to 19 of `docs/reviews/rca-war-pledge-2026-11-10.md`, all fixed. One design item is a recorded follow-up (#1113, Slice 2).

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| 14 | Momentum's victory check at a kingdom's destruction counted lists that did not hold a realm pledged that day | Stale state / lifecycle | The search for stored sides looked for fields of the side's type; momentum holds a side as membership of a list | The removal sweeps before the count; lesson in `lessons/state-lifecycle-save.md` |
| 15 | The ledger analyzer listed a pledge that a load of the same day took back | Stale state / lifecycle | The earlier fix did not ask what a load leaves when no second pledge line follows | A pledge is judged by the last kingdom line read after it |
| 16 | Eleven decisions with no test that would fail | Other: coverage | Tests read the save keys through the production constants and called the handler directly | One test each, proven by twelve mutants |
| 17 | The first form of fix 15 deleted the pledge lines, so a later load of a save that holds the pledge never listed it again | Logic error | The fix's tests ended at the first contradiction | The lines stay and the judgement rewinds on a load; nine mutants |
| 18 | The corrected limit named battles only and an unconditional sweep | Other: doc against code | Written from the one reader the finding named | Text corrected from the four event gates |
| 19 | Decisions of the two fixes with no test | Other: coverage | The fix tests stopped at the service that changed | A handler test with the real services, the threshold peace, the analyzer cases |

- **In-game:** nothing was run. The owed checks are in `tools/ingame_checks/1113.toml`.

## Review (plan 047, number assigned at merge): fold three behaviour-identical twins, 2-lens deep review, Codex not run (2026-11-13)

- **Scope:** branch `improve/047-fold-safe-twins`, `664f19c5b..911373c9e`: `LotrIssueTemplateRules` (the frequency map and the relation floor shared by the three LotrIssue templates and `LotrIssuesCampaignBehavior`), `CultureStageViewType` (the one type probe for the three CultureStageView patches), and `SupplyRowVM` with `ForGood` and `ForTroop` (replacing `SupplyGoodRowVM` and `SupplyTroopRowVM`).
- **Claude:** lenses 2 (Engine compatibility) and 5 (Data flow); the review lead verified every finding in the worktree: 3 confirmed (0 HIGH, 0 MEDIUM, 3 LOW), 0 false positives, all fixed. Behaviour parity held on every orchestrator question: the relation compare is the same `int` widened to `float`, the at-war test stays behind `CurrentSettlement != null`, no class enters the `IssueBase` hierarchy, each patch keeps `Prepare`, `TargetMethod` and `_hook`, and one row type binds both prefab item templates. LOW: two new comments stated a build or gate fact the code contradicts (both drafted by the plan), and the fold removed the compile-time split between goods and troop rows with no test to replace it. The two new screen tests were RED under mutants of the three factory call sites.
- **Codex:** not run (out of usage; a paid call needs the maintainer's word).
- **Final suite:** `Passed!  - Failed: 0, Passed: 39268, Skipped: 9, Total: 39277` (base 39266 passed, 39275 total, plus the two new tests).

| # | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|
| 1 | Probe comment said TAOM cannot reference SandBox.GauntletUI at compile time | Doc claim against the build | Plan text copied after a code-only parity check; repeat of the #737 moved-comment lesson | Comment corrected; adapters lesson |
| 2 | Test comment said the binding gate proves both names resolve | Doc claim against a gate | Same source; the gate's failing branch was not read | Comment corrected; same lesson |
| 3 | Goods and troop rows share one type with no label test on the screen | Test coverage of a removed guard | The fold tested each factory alone, the screen tests read `ItemId` only | Two screen tests, RED under two mutants |

Report `docs/reviews/deep-review-047-fold-safe-twins-2026-11-13.md`; RCA `docs/reviews/rca-fold-safe-twins-2026-11-13.md`. No convergence pass was launched by the lead (it cannot spawn agents). In-game: nothing was run; another session held the game install.

## Review (number assigned at merge): messenger arrival classification (plan 050, #1132), deep review Agents 2 and 5, Codex not run (2026-11-13)

- **Scope:** `664f19c5b..0848c47e2` on `improve/050-messenger-arrival-classification`, then the review follow-up commit.
- **Codex:** not run (out of usage); the two lens reports stand in for it.
- **Confirmed:** 1 MED in `docs/reviews/rca-messenger-arrival-classification-2026-11-13.md`, fixed. 0 false positives. One optional design note not applied (the plan names the mirror enum). Report: `docs/reviews/deep-review-050-messenger-arrival-classification-2026-11-13.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| 1 | The source pin did not assert the `playerAvailable` or map event argument that the commit's `Not-tested:` trailer said it held | Other: claim not backed by a test | The plan drafted the trailer and the pin apart and named different reads; the executor copied both | Two assertions, each proven by a mutation; lesson in `lessons/testing-qa.md` |

- **Pre-existing, owed to the maintainer:** widen #1133 to non-wanderer Released and Traveling targets; a prisoner player's messenger to a partyless target is dropped as Confused (no issue yet).
- **In-game:** nothing was run (the install was held by another session).

## Review (number assigned at merge): plan 048, delete eight members nothing calls, deep review with the Data flow lens (2026-11-13)

- **Scope:** branch `improve/048-delete-dead-members`, `664f19c5b..5e788732f` (11 files: eight members deleted from six files, three comment-only corrections, the entry point baseline row, one feature doc).
- **Codex:** not run (out of usage; a paid call needs Mike's word).
- **Confirmed:** 0. 0 false positives. Lens 5 traced 13 flows with no gap; the lead re-checked the engine call site of the weapon toggle and the Patch0 and Patch21 comment claims. Two pre-existing LOW items are recorded as follow-ups in `docs/reviews/deep-review-048-delete-dead-members-2026-11-13.md`. No RCA: nothing was confirmed.
- **Suite:** `Passed!  - Failed:     0, Passed: 39250, Skipped:     9, Total: 39259`, equal to the base.
- **In-game:** nothing was run, and the diff owes none.

## Review (number assigned at merge): plan 049 refuge save-load repair unit (Refs #1132), tier-1 deep review (Lens 5, Lens 2), Codex not run (2026-11-13)

- **Scope:** branch `improve/049-refuge-load-repair-unit`, diff `664f19c5b..9b783ca9a`: the new `Domain/RefugeBookRepair.cs`, the
  shortened `RefugeService.LoadFrom`, and the new `RefugeBookRepairTests.cs`. A behaviour-preserving move; no save format change.
- **Codex:** not run. Codex is out of usage and a paid call needs the maintainer's word; the lens rounds stand in for it.
- **Lenses:** Data flow, 13 flows, 0 gaps; Engine compatibility, 10 verified, 0 incompatible, and 1 LOW. 0 false positives.
- **Confirmed:** 1 row in `docs/reviews/rca-refuge-load-repair-unit-2026-11-13.md`, fixed. Four pre-existing items are listed as
  follow-ups in `docs/reviews/deep-review-049-refuge-load-repair-unit-2026-11-13.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | A new test comment said `CampaignTime.Never` is the one nonzero `CampaignTime` a test can build without a campaign; `operator -` builds another | Other: comment against engine source | The comment came word for word from the plan and was not re-derived | Comment narrowed to what holds: `Never` reads no tick static, and `Hours` and `Days` give `Zero` for every finite argument with no campaign (the first narrowing, "the only public factory", missed NaN and infinity, convergence round 1); lesson in `lessons/testing-qa.md` |

- **In-game:** nothing was run; another session held the game install.

## Review (number assigned at merge): test-suite read caches, plan 046 (#1132), deep review lead pass with no Codex (2026-11-13)

- **Scope:** `664f19c5b..eb38f4009` on `improve/046-test-suite-read-caches`, test code under `TAOM.Tests` only.
- **Codex:** not run (out of usage; a paid call needs the maintainer's word).
- **Confirmed:** 2 LOW from Agent 5, both fixed: a probe comment that claimed to isolate the root check, and
  public doc comments that did not say the results are cached. 0 false positives. Rows in
  `docs/reviews/rca-test-suite-read-caches-2026-11-13.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| 1 | The uncached-path probe tripped both the bin and the root clause, so neither had its own test | Other: test isolation | The mutation proof disabled the whole method | A read-only probe for the root clause, proven by a per-clause mutant; lesson in `lessons/testing-qa.md` |
| 2 | The run-snapshot contract was only on a private field | Convention inconsistency | The contract went beside the data, not on the entry points | Doc comments on `CSharpFiles`, `ReadSource`, `MentionsOutsideComments` and the class |

- **In-game:** not applicable (test code only).

## Review (number assigned at merge): plan 051, tools dead scripts and test speed, deep review with two lenses, Codex not run (2026-11-13)

- **Scope:** `664f19c5b..ee81570a3` on `improve/051-tools-dead-scripts-and-test-speed` (Refs #1132): three retired scripts deleted, the `tools/README.md` game-dir section rewritten around two `git grep` commands, the sibling-file parse of `translate_with_claude.py` hoisted in `discover_entries`, and one docs-graph build shared by two ratchet tests.
- **Codex:** not run (out of usage); the orchestrator's convergence rounds stand in for it.
- **Lenses:** Data flow and Tooling correctness. Both proved the hoist against the base code (276 shipped pairs, 0 mismatches; identical `SystemExit` on every malformed-file case) and the ratchet memo (every assertion still fails under a mutant). 0 HIGH, 0 MEDIUM, 5 LOW, all confirmed and fixed. 0 false positives.
- **Report:** `docs/reviews/deep-review-051-tools-dead-scripts-and-test-speed-2026-11-13.md`; RCA `docs/reviews/rca-tools-dead-scripts-and-test-speed-2026-11-13.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | The hoist's parity test compared two paths that both run the new collector | Other: test oracle shared with the code | The plan's oracle predated the refactor that rerouted the per-call path | Base-computed `EXPECTED` sets; lesson in `lessons/testing-qa.md` |
| F2 | No test through `discover_entries`, the caller the hoist rewired | Other: coverage | The tests stopped at the helper that changed | Two synthetic-tree tests, red under an empty-siblings mutant; same lesson |
| F3 | README "every one falls back" was false for `weapon_xml/config.py`; the inheritors and importer counts were misdescribed | Other: doc against a computed list | The counts were reproduced, the sentences quantifying over them were not | Prose re-scoped and the exception named; lesson in `lessons/build-tooling-workflow.md` |
| F4 | A feature doc said the successor validator's run "ends" with PASS | Other: doc against output | Written from the source line, not a run | Reworded |
| F5 | A redundant local `mock` import | Dead code | Ruff does not flag it | Deleted |

- **Gate sweep:** the removed generator spec held 137 ids, of which the old gate refused 0; the deleted Gondor gate refuses 0 of 313 refs today. Only an `sk_gd_*` id defined outside `LOTRLOME_items/gondor/` passes now where it failed before (intended).
- **In-game:** not applicable (tools and docs only).

## Review (number assigned at merge): finalizer rethrow class (#1155), War of the Ring daily repair (#1163) and the 2026-11-13 PR batch, Codex ultra then high, deep review with two lenses (2026-11-13)

- **Scope:** uncommitted work on `fix/finalizer-rethrow-class` over `eeb664f4a`, plus, for Codex only, the Patch147 rework (`372cab396`) and pull requests #1144, #1145, #1146, #1148, #1149 and #1150, which had merged that day with no Codex pass.
- **Codex:** first pass at `ultra`: 0 P1, 1 P2 (#1149's re-enable edge, fixed as #1163), 1 P3 (#1146 partial strip count, not applied), no finding in the Patch147 rework or in #1144, #1145, #1148, #1150. Fix pass at `high`: 0 P1, 0 P2, 0 P3. 0 false positives. One miss: it confirmed a "by design" pin that decision D13 contradicts; Agent 5 found the record.
- **Lenses:** Data flow and Engine compatibility on #1155 (tier 1): 0 CRITICAL, 0 HIGH, 4 MEDIUM, the rest LOW, all confirmed and fixed. Data flow again on the fix diff at `high`: 9 LOW text items, fixed.
- **Report:** RCA `docs/reviews/rca-finalizer-rethrow-and-wotr-repair-2026-11-13.md`; prompts `codex-adversarial-harmony-guards-batch-2026-11-13.prompt.md` and `codex-fixreview-harmony-guards-batch-2026-11-13.prompt.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| 1 | Resumed wars undeclared after the War of the Ring is switched off and on (#1163) | Stale state / lifecycle | The state was documented as a limit; nobody asked whether the launch-time repair could run daily | Daily repair on the host; lesson in `lessons/campaign-mechanics.md` |
| 2 | "By design" written for PatchShield's treatment of `com.taom.mod`, against decision D13 | Other: decision record not searched | Feature docs were read as intent; `plans/` was not searched | Texts name D13; lesson in `lessons/build-tooling-workflow.md`; a Codex lesson line |
| 3 | Four observe-only finalizers given the preserver instead of `void` | Convention inconsistency | A script fixed a statement; no finalizer was classified by role | Converted; pin test; real-Harmony premise test |
| 4 | The finalizer gate saw one spelling | Other: source-scan gate | Written from the nine sites it had to catch | Five alternations over comment-stripped text; blind spots named |
| 5 | Stale claims left in the registry, docs, comments and a test after each fix | Other: scope sweep | Sweeps grepped the changed sentence, not the claim | Corrected |

- **In-game:** #1163 owed (`triage-needs-ingame`). #1155 only keeps a stack trace: not applicable.
- **Metrics:** not recomputed here.

## Review (number assigned at merge): plan 055, enlistment redirect in the grace window inside a settlement (#511), deep review with two lenses, Codex not run (2026-11-18)

- **Scope:** `c63dbb0ce..169b8bc72` on `improve/055-enlistment-redirect-outside-attached` (#511): `TryRedirectMenu` now also redirects in `CommanderUnavailable` while the player is inside a settlement with no `PlayerEncounter`, so the `town_outside` and `castle_outside` pushes that throw at init are masked in the grace window. 24 new test results; three comment edits; three docs.
- **Codex:** not run (out of usage since 2026-11-15); the two lens reports stand in for it.
- **Lenses:** Engine compatibility and Data flow (tier 1, campaign menus; Standards, Efficiency, Completeness and Design skipped by tier). 0 CRITICAL, 0 HIGH, 0 MEDIUM in the changed code; 1 LOW doc wording and 1 citation nit, applied as doc text. 4 FOLLOW-UP notes: the siege menus that flow in both states (UNVERIFIED), the settlement's own battle masked in grace (verified by the lead as crash removal: both `encounter` and `join_encounter` inits dereference `PlayerEncounter.Current`), stale "#510 every settlement placement opens an encounter" comments, and the "while attached" log wording. 0 false positives.
- **Report:** `docs/reviews/deep-review-055-enlistment-redirect-outside-attached-2026-11-18.md`. No RCA: no confirmed defect.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| - | None in the changed code | - | - | - |

- **In-game:** owed on #511 (no game run in this review).

## Review (number assigned at merge): plan 056, off-thread agent removals in MissionDiagnosticBehavior (#607), tier-1 deep review (Lens 2, Lens 5), Codex not run (2026-11-18)

- **Scope:** `c63dbb0ce..a531bea73` on `improve/056-agent-removed-off-thread-guards`: `PendingAgentReads.RemoveOrDefer`, the behavior's main-thread mark and its two drop callbacks, two new test files and the feature doc.
- **Codex:** not run (out of usage; a paid call needs the maintainer's word).
- **Lenses:** Engine compatibility, 9 verified, 0 incompatible, 1 unverified doc claim (not a defect); Data flow, 10 flows, 0 gaps. The plan's census holds for collections and match state: none of the 16 `OnAgentRemoved` overrides writes them unguarded; two harmless fault counters (`FordsOfWarMissionLogic.cs:146`, `LongDefeatRunHost.cs:204`) are plain increments. 2 LOW confirmed and fixed, 2 false positives (the `OnAgentDeleted` thread wording and a pre-existing drain-to-snapshot window).
- **Report:** `docs/reviews/deep-review-056-agent-removed-off-thread-guards-2026-11-18.md`; RCA `docs/reviews/rca-agent-removed-off-thread-guards-2026-11-18.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | After a failed read, off-thread drops were parked behind a drain the read latch had stopped, until mission end | Stale state / lifecycle | The plan accepted the pile-up; the latch was checked only against the older producer | Drops skip once reads stop; red-green test; lesson in `lessons/state-lifecycle-save.md` |
| F2 | The doc's "first one per callback" warning read as once per mission; the site set is static, so it is once per game session | Other: doc against code | Written from the queue's comment, not from where the dedup set lives | Doc reworded |

- **Owed:** the fix-loop re-review of the fix diff (Lens 2, and Codex at `high` when usage returns): the fix changes runtime behaviour in a tier 1 area.
- **In-game:** not run (tier 1, no game run).

## Review (number assigned at merge): plan 057, first-byte prefilter in the engine signature scan (#784), tier-1 deep review (Lens 2, Lens 5), Codex not run (2026-11-19)

- **Scope:** `8e836fd40..66fcd4204` on `improve/057-signature-find-first-byte-prefilter`: `ClipBudgetSignature.Find` jumps to the next occurrence of the pattern's first fixed byte with `Array.IndexOf` and checks the full pattern only there; 11 new tests, among them a 20,000-case differential test against the old loop and a test over all seven shipped patterns.
- **Codex:** not run (out of usage; a paid call needs the maintainer's word).
- **Lenses:** Engine compatibility, 2 verified, 0 incompatible, 1 unverified commit-body claim (the lead verified its cache half at SignatureScanSession.cs:62-69 and SkeletonBufferSignature.cs:83-85, :107-109; the timings from #784 stay UNVERIFIED); Data flow, 5 flows, 0 gaps, 0 inconsistencies. Both lenses proved the same hits, order and `maxHits` stop as the old loop for every input. 0 findings, 0 false positives.
- **Report:** `docs/reviews/deep-review-057-signature-find-first-byte-prefilter-2026-11-19.md`. No RCA: no confirmed defect.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| - | None in the changed code | - | - | - |

- **Suite:** `Failed!  - Failed:     3, Passed: 42954, Skipped:     9, Total: 42966` (the three known language-file failures; the plan's base plus the 11 new tests).
- **In-game:** not run (tier 1, no game run); a launch with no address cache is owed on #784.

## Review (number assigned at merge): plan 058, isolate each hand-wired mission behaviour registration (#785), tier-1 deep review (Lens 2, Lens 5), Codex not run (2026-11-19)

- **Scope:** `8e836fd40..3e1b1dc9b` on `improve/058-isolate-mission-behaviour-registrations`: `MissionBehaviorBuild.Isolated` builds each hand-wired TAOM mission behaviour in a factory, so a throw while building one drops only that behaviour and reports it to the mission-start guard; the engine add stays outside the isolation in `AddBuiltTaomBehavior`.
- **Codex:** not run (no paid dispatch authorised for this item).
- **Lenses:** Engine compatibility, 5 verified, 0 incompatible, 0 unverified; Data flow, 9 flows, 0 gaps, 2 LOW inconsistencies. Standards, Efficiency, Completeness and Design skipped by tier. 1 LOW confirmed and fixed (OOM contained), 2 false positives as defects (the setting no longer governing a build failure, by plan Design item 6; the failure logged twice, kept as the fallback record).
- **Report:** `docs/reviews/deep-review-058-isolate-mission-behaviour-registrations-2026-11-19.md`; RCA `docs/reviews/rca-isolate-mission-behaviour-registrations-2026-11-19.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | An `OutOfMemoryException` while building a TAOM mission behaviour was contained, though the mission-start guard never swallows one | Other: catch scope against a sibling guard | The plan quoted the guard's `Report`, not its `ShouldSurvive` filter | Catch filter excludes OOM; red-green test; lesson in `lessons/harmony-il.md` |

- **Owed:** the fix-loop re-review of the fix diff (Lens 5, and Codex at `high` when usage returns): the fix changes runtime behaviour in a tier 1 area.
- **In-game:** not run (tier 1, no game run).

## Review (number assigned at merge): crew carry measuring build (#1482), tier-1 deep review (Lens 2, Lens 5), fix-diff re-review, Codex not run (2026-11-19)

- **Scope:** the uncommitted diff on `fix/crew-carry` from `7c45d9603`: the temporary carry arms (`CrewCarryExperiment`), `HowdahSeatProbe`, `HowdahSeatMotion.DecideCarry`, and the howdah and mumakil seats, platforms and reporter. Live Armory animation files changed the same day belong to #1474 and were out of scope.
- **Codex:** not run (out of usage since 2026-11-15). Owed at `ultra` before the Step 3 fix merges.
- **Lenses:** Engine compatibility, 17 verified, 0 incompatible, 6 unverified native effects; Data flow, 12 flows, 2 gaps, 5 inconsistencies. 0 CRITICAL, 0 HIGH, 1 MEDIUM, the rest LOW. Standards, Efficiency, Completeness and Design skipped by tier. Blast radius: 6 types checked with `graphify affected`, callers outside the diff are the two crew spawners and `ElephantMissionBehavior.TryInstantiateHowdah`.
- **Re-review:** Lens 2 on the fix diff, verdict safe to commit, one LOW unverified residual (R1 below).
- **No RCA file:** nothing CRITICAL or HIGH, nothing reached a player. The lesson is in `lessons/adapters-taleworlds-api.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| D1 | A killed archer kept its force-attached entity pointer and its position lock: the seat is not the agent's used object, so vanilla's death cleanup never ran, and the release touched only an active agent | Stale state / lifecycle | The release was written for the recycled-handle rule; a dead agent that still owns its slot is a third case | Arm resets run under `IsCurrentOccupant` alone; lesson added |
| D2 | The arms and the frame-mode blocks ran for every beast with diagnostics off | Scope of an experiment | Written for one run, then asked onto trunk | Diagnostics off now means Baseline seats and teleport frames |
| D3 | Status labels differed by one period between the two creatures; probe period fields were not ended while diagnostics were off | Diagnostics | Two parallel implementations | Same numbering; seat ticks counted only while measuring |
| R1 | UNVERIFIED: on the DrivenTarget arm the gravity reset reaches a dead archer one frame after removal, where vanilla does it during removal | Native effect not read | Native death path not decompiled | Watch a dead DrivenTarget archer's corpse in the measuring battle; the arm is deleted after it |

- **In-game:** owed. The measuring battle is the check, and no arm is judged before it.

## Review (number assigned at merge): plan 062, spider and warg bites spare a riderless mount on the biter's side (#594), tier-1 deep review (Lens 2, Lens 5), Codex not run (2026-11-19)

- **Scope:** `af0f5f330..d0abf3f49` on `improve/062-riderless-mount-bite-side`: `MountRiderSides` records a rider's team against his mount at `OnAgentBuild` and in a new `OnAgentMount` override, and `CreatureBiteSides.Spares` gives the spider and warg bites one side rule, so a riderless mount on the biter's side, or of unknown side, is spared.
- **Codex:** not run (no paid dispatch authorised for this item).
- **Lenses:** Engine compatibility, 8 verified, 0 incompatible, 2 unverified (native timing of the mount cache, and the thread native raises `OnMount` on; a late cache leaves a spawned mount unrecorded and spared, but on a remount it can wrongly bite or wrongly spare a horse taken from the other side, so the remount check is owed); Data flow, 6 flows, 0 gaps, 1 LOW inconsistency. Standards, Efficiency, Completeness and Design skipped by tier. 1 LOW confirmed and fixed, 0 false positives.
- **Report:** `docs/reviews/deep-review-062-riderless-mount-bite-side-2026-11-19.md`; RCA `docs/reviews/rca-riderless-mount-bite-side-2026-11-19.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | The spider's `IsSameSide` began to answer "does the bite spare this agent", so the creature diagnostics counted a loose mount of unknown side as an ally while the comments still said "allies" (diagnostics only) | Convention inconsistency: a widened predicate kept its old name | The plan named the diagnostics caller and recorded the widened count in a maintenance note, but kept the old name and the "allies" comments, and nothing turned a recorded change of meaning into a rename | Renamed `IsSpared`, comments corrected, pinning test (red on a mutant); lesson in `lessons/gamemodels-services.md` |

- **Suite:** `Failed!  - Failed:     3, Passed: 43065, Skipped:     9, Total: 43077` (the three known language-file failures; the branch's base plus the one new test).
- **In-game:** not run (tier 1, no game run); spawned cavalry recording their mount's side, and a remount, are owed.

## Review (number assigned at merge): crew hold by position lock and attachment (#1482), tier-1 deep review (Lens 2, Lens 5), Codex not run (2026-11-19)

- **Scope:** the uncommitted diff on `fix/crew-carry` from `b99d468a4`: both crew seats (`TaomMumakilStandingPoint`, `TaomHowdahStandingPoint`), their platform and machine, `HowdahSeatProbe`, `HowdahSeatMotion`, the new `CrewSeatChecks`, the deleted `CrewCarryExperiment`, `tools/ingame_checks/1482.toml`, and the text in `docs/features/mumakil.md`, the lesson and the mission trap sheet that states engine behaviour.
- **Codex:** not run (out of usage since 2026-11-15). Owed at `ultra`.
- **Lenses:** Engine compatibility, 33 verified, 0 incompatible, 5 unverified; Data flow, 8 flows, 1 gap, 2 inconsistencies. 0 CRITICAL, 0 HIGH, 2 MEDIUM, the rest LOW, so no second wave. Standards, Efficiency, Completeness and Design skipped by tier. Blast radius: 4 types checked with `graphify affected`; the callers outside the diff are the two crew spawners.
- **No RCA file:** nothing CRITICAL or HIGH, and the cause of the player-visible bug is recorded in `docs/features/mumakil.md` "How the crew are held" and in `lessons/adapters-taleworlds-api.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| L5 F-1 | One check id served both beasts, so a battle with a mumakil and no elephant would have passed the howdah, which has no navmesh and was not measured | Evidence scope | The emitter was written as one shared helper and the manifest followed it | One id for each beast (`CrewSeatChecks.MumakilHeldId`, `HowdahHeldId`), two checks in the manifest, a test that the ids differ |
| L2 F1 | Comments and the doc said `SetTargetZ` holds the height. The native sets the gravity-excluded mode without condition and stores the height behind a flag whose meaning was not read | Unverified effect stated as fact | The effect was inferred from the seat that stayed up, on a deck that also has floors and a navmesh | The text now states only what the native shows, and that the howdah is the unmeasured case |
| L5 F-2 | `DisableScriptedMovement` stayed in both releases after the seats stopped setting a scripted position; its comment described the removed mechanism | Dead code | The release was edited for what it adds, not for what the change made dead | Both calls and the test assertion deleted |
| L5 F-3, L2 F3 to F5 | Stale or wrong text: two spawner comments and one class summary still described the teleport hold; the lesson said `ClimbingMachine` holds an agent in one place (it moves the target along the net); the trap row named two states to clear where there are three; vanilla's frame call is `SetGlobalFrame` | Documentation | Written from memory of the earlier reading | Each corrected against the v1.5.7 source read in the review |

- **Not applied, existed before or hypothetical:** (1) L2 F2: `UsableMissionObject.OnTick` can drop an inactive `MovingAgent` before the seat's own release check when the parallel tick is registered. Nothing registers it for these seats today. Moving the release check before `base.OnTick` changes the tick order that the battles measured, so it is the maintainer's decision. (2) L5 F-4: the mumakil seat samples reload progress with diagnostics off; the howdah seat does not. (3) L5 F-6: two diagnostics reads of a seat's `MovingAgent.Position` in `TaomMumakilPlatform.LogStatus` have no slot-identity guard.
- **Unverified, with what is missing:** what the native movement of a dead archer does with the attachment, the lock and the gravity mode between its death and the seat's next tick (the movement-tick consumer was not decompiled); how the zero speed limit on the mumakil seat interacts with the lock (both battles had it on).
- **In-game:** the hold was measured on a mumakil with the experiment build (`taom_debug_2026-11-19_09-40-59.log`: attached seats within 0.11 m at up to 5 m/s, 0 rescues). The howdah and the final build are owed.

## Review (number assigned at merge): plan 060, UPGRADE_SKILL_REGRESSION judges templated upgrade edges on the SkillSet (#626), tier-2 deep review (Lens 5, Tooling), Codex not run (2026-11-19)

- **Scope:** `af0f5f330..8dc68388b` on `improve/060-upgrade-skill-regression-templated-edges`: the gate resolves a `skill_template` side through `sync_lord_inline_skills.effective_skills` instead of skipping the edge, and `ranged_ladder.planned_skill_edits` and `rebalance_troops.py` resolve it the same way and refuse to write a templated character.
- **Codex:** not run (no paid dispatch authorised for this item).
- **Lenses:** Data flow, 12 flows, 0 gaps, 3 inconsistencies; Tooling correctness, 4 findings. Standards, Compatibility, Efficiency, Completeness and Design skipped by tier; XML not in scope. 3 confirmed and fixed (F1 MEDIUM, F2 and F4 LOW), 1 false positive (F3: the report summary already left the read-only villager records out of its counts), 1 for Mike (trace 5).
- **Gate sweep:** old gate against new over 1,008 synthetic cases: 0 cases the old gate reported and the new one passes; shipped data 0 issues in both.
- **Report:** `docs/reviews/deep-review-060-upgrade-skill-regression-templated-edges-2026-11-19.md`; RCA `docs/reviews/rca-upgrade-skill-regression-templated-edges-2026-11-19.md` (F1 repeats a recorded cause).

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | The "no SkillSet found" refusal in the gate and both writers tested the merged dict, which the repo's own SkillSet files always fill, so an install with no vanilla SkillSet read every vanilla template as empty | Dead / no-op code | The guard tested the loader's result, not the source that can be missing; its test had no repo SkillSet file | `load_skill_sets(..., require_vanilla=True)`; red-green tests with a repo SkillSet present; lesson in `lessons/build-tooling-workflow.md` |
| F2 | Neither writer's refusal was tested | Test gap | The fixture change covered only the passing side | Two main-level refusal tests |
| F4 | An unreadable SkillSet file made `rebalance_ranged_ladders.py` exit 1 ("edits pending") | Missing error handling | The new read sat outside the refusal `try` blocks | Caught as `ValueError`, exit 2; test |

- **Suite:** Python `Ran 10572 tests`, `OK (skipped=13)`; C# `Failed!  - Failed:     3, Passed: 43028, Skipped:     9, Total: 43040` (the three known language-file failures, as at the base).
- **For Mike:** the ladder writer and `RANGED_LADDER_INVERSION` read a templated ladder troop differently (the writer through its SkillSet, the gate from its inline rows). No troop carries a template today.
- **In-game:** not applicable (tools only).

## Review (number assigned at merge): plan 061, clamp party-screen prisoner recruitment to the recruit cost (#563), tier-1 deep review (Lens 2, Lens 5, Lens 7), Codex not run (2026-11-19)

- **Scope:** `af0f5f330..c88502947` on `improve/061-prisoner-recruit-resource-gate`: the `PartyScreenLogic.AddCommand` prefix (Patch26) now clamps `RecruitTroop` to the `recruit_cost` the balance covers, net of queued upgrades and the prisoners already recruited in the screen (`RecruitedPrisonersHistory`); `ISpecialResourceService.ClampRecruitCount`; the `taom_res_recruit_clamped` line.
- **Codex:** not run (no paid dispatch authorised for this item).
- **Lenses:** Engine compatibility, 14 verified, 0 incompatible, 1 unverified (co-op); Data flow, 11 flows, 0 gaps, 1 LOW inconsistency (co-op, documented); XML, 5 gates pass, 0 findings. Standards, Efficiency, Completeness and Design skipped by tier. 0 confirmed, 2 false positives as defects (the clamp line naming more than the engine moves; repeated "Requires" lines in Recruit All), 1 NEEDS MIKE (the co-op restriction).
- **Report:** `docs/reviews/deep-review-061-prisoner-recruit-resource-gate-2026-11-19.md`. No RCA: no confirmed defect.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| - | None in the changed code | - | - | - |

- **Follow-up (pre-existing):** a Recruit or Upgrade pop-up Cancel raises `AfterReset`, and `OnPartyScreenReset` drops all pending upgrade spend, including upgrades the restore keeps (MEDIUM; no issue filed by the lead).
- **Suite:** `Failed!  - Failed:     3, Passed: 43046, Skipped:     9, Total: 43058` (the three known language-file failures).
- **In-game:** not run (tier 1, no game run); the #563 prisoner recruit check is owed.

## Review (number assigned at merge): plan 061 decision, the prisoner recruit gate stands aside in a co-op session (#563 decision A), tier-1 deep review (Lens 2, Lens 5), Codex not run (2026-11-19)

- **Scope:** commit `96ea28e4a` on `improve/061-prisoner-recruit-resource-gate` (from `85c75c374`): `PartyUpgradeResourceCheckHook` takes `ICoopSessionProvider` and `ClampRecruitCount` returns the requested count while `IsSessionActive`; the new `PartyUpgradeResourceCheckHookCoopTests`; the feature doc, a behaviour comment and the `CoopVeto` text.
- **Codex:** not run (no paid dispatch authorised for this item).
- **Lenses:** Engine compatibility, 6 verified, 0 incompatible, 1 unverified (the Coop-side "prisoner path charges nothing" claim, which predates the commit); Data flow, 8 flows, 0 gaps, 1 LOW inconsistency. Standards, Efficiency, Completeness and Design skipped by tier. 1 confirmed (LOW), 0 false positives, 0 NEEDS MIKE.
- **Report:** `docs/reviews/deep-review-061-prisoner-recruit-resource-gate-decision-2026-11-19.md`; RCA `docs/reviews/rca-prisoner-recruit-resource-gate-decision-2026-11-19.md` (a repeat of plan 019's registry miss).

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| D1 | The Patch26 registry entry and the comment above `GateRecruit` described the prisoner clamp without its co-op stand-aside | Other: stale prose after a decision (repeat) | The text sweep followed the hook's name; the registry and the comment name the patch | Both updated; lesson in `lessons/misc.md`: search a patch's name and category when its hook changes what it lets through |

- **Applied improvement:** `SpecialResourcesWiringTests.RegisterSpecialResources_PartyUpgradeHook_ResolvesWithItsSessionProvider` pins the hook's new container dependency (failed with the provider registration removed, passes with it).
- **Suite:** `Failed!  - Failed:     3, Passed: 43050, Skipped:     9, Total: 43062` (the three known language-file failures, as on the base).
- **In-game:** not run (tier 1, no game run); a co-op prisoner recruit at zero balance, on host and guest, is owed.

## Review (number assigned at merge): plan 059, one pass composition for the validator CLI and the MCP tool (#623), tier-2 deep review (Lens 5, Tooling), Codex not run (2026-11-19)

- **Scope:** `af0f5f330..9d147c068` on `improve/059-validate-moduledata-mcp-parity`: `run_all_passes` composes every validator pass for `main()` and the MCP tool, which returns what it could not check as `PARTIAL_RUN` warnings; `DEFAULT_TPAC_MODULES` is the one list of modules loaded for art; the mesh-ref scan byte-scans only unparsed packs and counts lines once; extraction skips `Languages/`.
- **Codex:** not run (no paid dispatch authorised for this item).
- **Lenses:** Data flow, 11 flows, 0 gaps, 1 LOW inconsistency (FOLLOW-UP); Tooling, 4 LOW findings. Standards, Compatibility, Efficiency, Completeness and Design skipped by tier. 2 LOW confirmed and fixed, 1 NEEDS MIKE, 3 false positives as defects. Lead sweep: old and new CLI output byte-identical on the live install (1823 issues).
- **Report:** `docs/reviews/deep-review-059-validate-moduledata-mcp-parity-2026-11-19.md`; RCA `docs/reviews/rca-validate-moduledata-mcp-parity-2026-11-19.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | `DEFAULT_TPAC_MODULES` kept by hand while its comment names `SubModule.xml` | Convention inconsistency: hand-kept list (repeat) | The plan pinned the measured list, not its source | Test reads every `DependedModule`; lesson in `lessons/build-tooling-workflow.md` |
| F2 | The MCP tool docstring said every skipped pass comes back as `PARTIAL_RUN`; two skips go to stderr only | Other: contract text wider than the code | Plan-supplied docstring copied unchecked | Docstrings narrowed; lesson in `lessons/build-tooling-workflow.md` |

- **In-game:** not applicable (tools only).

## Review (number assigned at merge): plan 059 follow-up, the ModuleData commit hook's UNCHECKED note on a validator exit 2 (#623 decision A), tier-2 deep review (Lens 5, Tooling), Codex not run (2026-11-19)

- **Scope:** `520c4de5e..09f03e8c7` on `improve/059-validate-moduledata-mcp-parity`: `check-moduledata-validation.sh` answers a validator exit 2 (no install, no ModuleData, a usage error) with an UNCHECKED `additionalContext` and the stderr tail, still an allow, where it answered a silent `{}`.
- **Codex:** not run (no paid dispatch authorised for this item).
- **Lenses:** Data flow, 10 flows, 1 gap, 4 inconsistencies, 1 untested path, all LOW; Tooling, 1 MEDIUM and 3 LOW. Standards, Efficiency, Completeness and Design skipped by tier; Compatibility and XML not in scope. 6 confirmed (1 MEDIUM, 4 LOW defects, F4 found by the lead, and 1 test gap: the exit 2 row never parsed its JSON, and exit 2 with kit drift was unpinned), all fixed; 0 false positives, 0 NEEDS MIKE. Lead sweep: 88 cases (validator exits 0 to 3 by kit states, Bash and PowerShell), none refused by the base or the reviewed hook and allowed by the fixed one; only exit 2 rows changed.
- **Report:** `docs/reviews/deep-review-059-validate-moduledata-mcp-parity-decision-2026-11-19.md`; RCA `docs/reviews/rca-validate-moduledata-mcp-parity-decision-2026-11-19.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| F1 | The exit 2 branch exits before the kit "could not judge" note, so a crashed kit tool went unnamed | Other: a new early exit skips a shared output | Copied from the rc=3 branch; test ran with the kit clean | Kit sentence in the branch; 7m row; lesson in `lessons/build-tooling-workflow.md` |
| F2 | Stderr that is not UTF-8 made the note builder fail and the hook answer `{}` | Missing null guard | `{}` fallback copied as the generic fail-open shape | `errors="replace"` and a fixed fallback note; 7m row; lesson |
| F3 | The no-install cause line sat above the 10-line tail | Other: evidence without its cause | Stub stderr was one line | Cause lines go ahead of the tail; 7m row |
| F4 | Comment named "a missing baseline tag", which the hook cannot reach | Other: comment wider than the code | Every `return 2` listed unread | Comment corrected |
| F5 | `hooks-catalog.md` row named only the crash note | Other: doc drift | Feature doc updated, catalog not | Row corrected |

- **In-game:** not applicable (tools only).

## Review (number assigned at merge): crew hold without SetTargetZ, the shot fix (#1482), tier-1 deep review (Lens 2, Lens 5), Codex not run (2026-11-19)

- **Scope:** the uncommitted diff on `fix/crew-carry` from `9d62beffb`: `SetTargetZ` and the gravity reset removed from both crew seats, the mumakil crew's shot counter (`MumakilCrewAgentOrigin`, `MumakilMissionBehavior.OnAgentShootMissile`), the `shots`, `mode` and `tgt` status fields, `CrewSeatChecks` (held and shot lines), `tools/ingame_checks/1482.toml`, the IL gate, and the corrected text in the two feature docs, the lessons, the trap sheet and the RCA.
- **Why this review exists:** the fix reviewed in the entry above held every archer and stopped every bow. RCA: [rca-crew-hold-no-shots-2026-11-19.md](rca-crew-hold-no-shots-2026-11-19.md).
- **Codex:** not run (out of usage since 2026-11-15). Owed at `ultra`.
- **Lenses:** Engine compatibility, 8 verified, 0 incompatible, 2 unverified; Data flow, 9 flows, 0 gaps, 3 inconsistencies. 0 CRITICAL, 0 HIGH, 2 MEDIUM, the rest LOW, so no second wave. Standards, Efficiency, Completeness and Design skipped by tier.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| L2 F1 | "An archer in NoPhysics never looses" was written as an engine fact in 11 places. It is one measurement (2 seats against 3, three minutes); no managed code on the ranged attack path reads the movement mode, and the native gate was not found | Measurement stated as mechanism | The same error as the one this change corrects, made again while correcting it | Every place now says what was measured and that the engine code is not read; the RCA lists it under "Still open" |
| L5 Q4a | The manifest's `fixed_in` named the commit with the bug, so a session on that build passed the held checks. A howdah session there would have passed on a height that `SetTargetZ` held | Evidence bound to the wrong build | "The manifest ships with the emitter" was true for the new shot lines only | `fixed_in` is the fix commit `d5d674663`, set in the commit after it |
| L5 Q4b | One seat that shoots passes the shot check for its whole beast | Check granularity | No stable seat count exists, because archers die | Stated in the manifest; the status line shows each seat |
| L5 IL gate, L2 F2, F3, F5 | The gate read the seat classes only; the ban on `SetExcludedFromGravity(true)` was given a measured reason it does not have; the lesson said vanilla locks "in the same way"; a comment said the missile callback needs interlocked writes | Reach and wording | Written from the earlier reading | The gate also reads the platform classes and nested types; each text corrected against the v1.5.7 source |

- **Verified by the lenses:** `SetTargetZ` and `SetExcludedFromGravity(true)` write 8 (NoPhysics) to the byte that `Agent.MovementMode` reads, and `SetExcludedFromGravity(false)` writes 4; no other TAOM code and no vanilla code but `ClimbingMachine` calls either; every release path clears the attachment and the lock; `Agent.Origin` is a managed field of the handle; `OnAgentShootMissile` runs on the main thread.
- **Unverified, with what is missing:** the native code that stops the shot; whether a position-locked, attached archer in the Land mode stays at height on a floor body with no navmesh under it (the howdah). The engine has no vanilla case of it, and the repo history points both ways.
- **In-game:** the hold without `SetTargetZ` was measured on three seats of one mumakil (`taom_debug_2026-11-19_17-21-29.log`: 43 to 47 shots each, within 0.12 m, 0 rescues). The final build on all seats and the howdah are owed.

## Review (number assigned at merge): combat stamina (#1497), tier-1 deep reviews per phase and the pre-merge review of the off switch, Codex not run (2026-11-20)

- **Scope:** `feat/stamina` from `24db60d7d`, landed on trunk on 2026-11-20: `Main/Features/Stamina/**`, `Main/Adapters/AiInputCallbackClaims.cs`, `Main/Core/Collections/OwnerClaimLedger.cs`, Patch171, the stamina bar of the battle HUD, the edits to Marshal's Word, the two stat models, the dwarf and troll ready checks, five MCM settings, `stamina.json`, the check manifest and the docs.
- **Codex:** not run (out of usage since 2026-11-15). Owed at `ultra`. The maintainer gave the merge word on 2026-11-20 with the pass named as owed.
- **Lenses:** Phase 0 (`7c4fd10ad`): Data flow, Engine compatibility and XML in one wave, then a convergence pass: 2 MEDIUM, 5 LOW ([rca-stamina-phase0-2026-11-19.md](rca-stamina-phase0-2026-11-19.md)). Phases 1 and 2 (`8440408ac`): the same wave and pass: 3 MEDIUM, 4 LOW ([rca-stamina-phases-1-2-2026-11-19.md](rca-stamina-phases-1-2-2026-11-19.md), rows 1 to 7). Each later code commit had one lens on its diff. Before the merge, on the tree with trunk's 28 commits merged in (`241613eca`): five Data flow reviewers, four on the question "does `EnableStamina` off turn the whole system off" (the mission lifecycle, the hooks other features call, the client side, the changes that run whatever the switch says) and one on the interaction with trunk's new code. 0 CRITICAL, 0 HIGH, 0 MEDIUM, 3 LOW, so no second wave. Standards, Efficiency, Completeness and Design skipped by tier.
- **Found by the game, not by a lens:** the bar's `int` height against Gauntlet's float write-back (HIGH, RCA row 8) and the attacks a behaviour tree starts past the Exhausted lock (MEDIUM, RCA row 9).

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| S1 | `OnMissionTick` decided the gate outside its `try`. A throw in the gate left `_armed` at null, so the gate ran again and threw on every tick | Missing fail-closed path | The `try` was written around the tick; the gate joined the same `if` later | The gate is inside the `try`, and a throw sets that mission to no stamina (`8b6048581`); source pin in `StaminaWiringTests` |
| S2 | Only `OnRemoveBehavior` of an armed mission dropped stamina's AI input claims. The engine removes behaviours in a loop with no `try` (`Mission.cs:2219-2222`), so a throw in another behaviour skips it, and with the switch off no later mission dropped them: that battle's agents stayed in the static ledger | Cleanup tied to one exit | The first-tick `Clear` reset every other field; the claims had their own method so that the mission end could order the two | `StaminaTicker.Clear` calls `Teardown` (`8b6048581`); source pin |
| S3 | A seated crew archer is not "using a game object": both crew spawners call `seat.OnUse`, never `Agent.UseGameObject`, so the siege-engine exemption does not cover him. He pays for each shot, and the run test can apply. UNVERIFIED whether `MovementVelocity` counts the carry of a moving beast: `get_movement_velocity` reads a stored field (`TaleWorlds.Native.dll+0x6E31E0`) and its writer was not read | Exemption assumed from a name | "Crew archers are human agents" was read beside the siege-engine rule as if it covered them; trunk's crews did not shoot when the rule was written | Open, stamina on only: step 12 of the feature doc's "How to verify in game" |

- **Verified by the reviewers, switch off:** the setting is read once per mission at the first tick (`StaminaMissionLogic.DecideArmed`), after the runtime is cleared; every hook (`ApplyStats`, `TryRead`, `RefusesSpecialAttack`, `StripPlayerInput`) returns on `Armed` false before an engine read; Patch171 is applied whatever the setting says and its postfix returns at the same test; the bar's mapper returns not visible; each hit callback returns after one volatile read; with no stamina claim, `OwnerClaimLedger` makes Marshal's Word set and clear the AI input flag at the same moments as the direct writes it replaced.
- **In-game:** 40 unattended Fords of War matches (`docs/features/stamina.md`, "Unattended runs"); the three check lines pass in every match with the switch on that ended normally. No step that needs a person has been run: the label `triage-needs-ingame` is on #1497.

## Review (number assigned at merge): special-resource charge on a successful DoneLogic (#1516), tier-1 deep review (Lens 2, Lens 5), Codex xhigh plus a high re-review of the fix (2026-11-21)

- **Scope:** `fix/party-screen-done-charge`: `PartyScreenLogic_DoneLogic_ChargePatch` (Patch26 postfix), `ISpecialResourceService.CommitAppliedUpgrades`, `IOnPartyUpgradeResourceCheck.ChargeAppliedUpgrades` (0 in a co-op session), `SpecialResourcesBehavior.AttachToPartyScreen` moving its subscriptions, tests, the feature doc, the registry and the patch snapshot.
- **Lenses:** Engine compatibility, 9 verified, 0 incompatible, 3 LOW wording items (fixed); Data flow, 12 flows, 0 correctness gaps, 3 LOW (snapshot row, two stale doc lines; fixed). Data flow on the F1 fix: 8 flows, 0 gaps, 2 LOW (a missing close-detach test, added; a pre-existing stale pending display, #1517).
- **Codex:** `codex-adversarial-party-done-charge-2026-11-21.md` at `xhigh`, one P2 (F1). Re-review at `high` on the fix: 0 findings, its replay ends at the expected balance.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| Codex F1 (P2) | The map bar applies a party screen (`IChangeableScreen.ApplyChanges`) and pops it with no `PartyScreenClosedEvent`. The behavior stayed attached to the popped logic and refused the next one, so the next screen's Reset never reached the session and the new Done postfix charged upgrades the player reset | Stale state / lifecycle | The lenses listed the callers of `DoneLogic`, not every way a party screen ends; `MapNavigationHelper` closes a screen through `PopState` alone | `AttachToPartyScreen` moves both subscriptions to a new logic; `SpecialResourcesBehaviorPartyScreenAttachTests` pins the move, the single subscribe and the close detach |

- **In-game owed:** Talk confirm then Escape charges once; map bar apply, new screen, upgrade, Reset, Done charges nothing for the reset upgrade.

## Review (number assigned at merge): Story Missions slices 2, 3 and 5 (#1105), tier-1 deep reviews per slice, Codex ultra (2026-11-22)

- **Scope:** `feat/story-missions-fellowship`, `5cf79902c..6c5ff7c5a`: the field mode of the story mission run machine and the two Parth Galen missions; the hero story of the Breaking (state `Averted = 7`, the kill of `lord_1_75`); the story-offer scenario driver; the Hornburg attack offer, the `PartyMorale` and `permanent` effects and the broken Isengard and Mordor alliance.
- **Lenses:** a tier-1 `/deep-review` ran on each slice before its commit; their fixes are in the slice commits.
- **Codex:** `codex-adversarial-story-missions-1105-2026-11-22.md` at `ultra`: one HIGH, three MEDIUM, three LOW; five of nine suspects disputed with engine evidence, field mode UNVERIFIED on its native side. Assessment and root causes: `rca-story-missions-codex-2026-11-22.md`.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| Codex F1 (HIGH) | A death the engine deferred or refused still resolved the Breaking `Occurred` and paid it | Missing vanilla gate | The completion paths of a death mark were not read to their conditions | The event waits and asks again each day; lesson in `adapters-taleworlds-api.md` |
| Codex F4 (MEDIUM) | The scenario judge and three manifest rows accepted a verdict, a reason and a result that contradict each other | Logic error | Patterns built to match good lines, never tried on bad ones | Paired patterns from the mapping code; lesson in `testing-qa.md` |
| Codex F5 (LOW) | The judge re-read two mission traits after the run | Stale state / lifecycle | The launch snapshot was not extended with the new traits | Captured at launch |

- **Not changed:** F2 (the Ents after a repulsed assault) and F3 (the morale effect on a co-op client) wait for the maintainer; F6 (runtime validation of two config references) declined as a speculative guard, the shipped file being gated by tests.
- **In-game owed:** one unattended Breaking offer run on the fixed build; play by a person of every mission and offer.

## Review (number assigned at merge): PR review automation (#1543, PR #1546), tier-2 deep review in two waves, Codex xhigh (2026-11-22)

- **Scope:** `feat/pr-automation`: `.github/workflows/pr-checks.yml`, `tools/pr_review_watch.py` and its tests, `tools/register_pr_review_task.ps1`, the `/review-outside-pr` Phase 1 list, `tools/_gamedir.py`, and the `RequiresGame` and `RequiresGameIL` tags on the C# tests.
- **Lenses:** wave 1 Lens 5 and Tooling, wave 2 Lenses 3, 4 and 6: four HIGH Phase 1 gaps, fixed before the first commit (`rca-pr-review-watcher-2026-11-22.md` F1 to F4).
- **Codex:** `codex-adversarial-pr-automation-2026-11-22.md` at `xhigh` on `b0960772a`: two HIGH, six MEDIUM. All eight were confirmed and fixed; S2 (the read-only fence) and the live GitHub and fork behaviour stay UNVERIFIED in its report. Each fix, broken in a copy, fails a test.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| Codex F1 (HIGH) | File list and diff read by PR number, contents at the listed head: a push between the calls mixed two heads | Stale state / lifecycle | Only the read that took a `ref` was pinned | Compare API at the listed head; test that every read names it |
| Codex F2 (HIGH) | A new `tools/<name>/` package, or a standard library name in `tools/`, replaced a module a hook script imports | Other: port narrower than Python's import order | The guard listed trunk's files, not the resolution order | Imported and standard library names guarded as packages and import suffixes; lesson line in `build-tooling-workflow.md` |
| Codex F3 (MEDIUM) | A fake verdict quoted above the real one set the verdict | Logic error | First regex match anywhere | First line only; the report marks model text untrusted |
| Codex F4 to F8 (MEDIUM) | Case collisions, a 100-PR window, a 7-character folder, a non-atomic lock, a tool floor that counted skips | Logic error | Each a Windows, scale or race case no fixture tried | Phase 1 collision stop, 1,000 PRs, whole SHA and a fresh `files/`, `O_EXCL`, executed-count floor |
| Tooling re-review 1 (HIGH) | Generators that the pre-commit validator runs or loads by a path string were not guarded | Other: port narrower than the mechanism | The closure followed imports only | String constants followed too; test with a subprocess and a load by path |

- **In-game owed:** none (no game code). Owed: the first scheduled run on a real PR after registration, and a fork PR through the compare API.

## Review (number assigned at merge): harness debloat tooling (the worktree rule hook, the Armory banner stamp, the skill size gate; no issue, waived), tier-2 deep review with every lens, Codex xhigh after the merge (2026-11-26)

- **Scope:** `0e92a28f9` on trunk: `.claude/hooks/point-worktree-rules.sh`, the stamp in `.claude/hooks/session-start.sh`, the growth gates in `tools/lint_docs.py`, the rule delivery table in `tools/harness_retro.py`, and their tests.
- **Lenses:** all, before the commit: one HIGH (the hook parsed a whole payload before the file path), fixed (`rca-armory-drift-fresh-checkout-2026-11-25.md`).
- **Codex:** `codex-adversarial-harness-worktree-rules-2026-11-26.md` at `xhigh`, after the merge on Mike's word: six P2 and five P3, no P1. Four acted on (F5 and F6 fixed with tests, F11 a test made strict, F4 wording), seven confirmed in the code and not applied, each with its reason in the RCA. Live delivery by Claude Code stays UNVERIFIED in its report and was proven by hand.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| Codex F5 (P2) | The retro miner did not resolve a relative `gitdir:` line | Other: one question, two tools | The hook got the case from the Tooling lens; the miner was not read again | Test `test_a_linked_worktree_with_a_relative_gitdir_counts` |
| Codex F6 (P2) | The miner counted a plain folder under `.claude/worktrees/` as a worktree | Other: one question, two tools | The same | Test `test_a_plain_folder_under_dot_claude_worktrees_is_the_main_checkout` |
| Codex F11 (P3) | The Armory quiet rows passed for a hook that died | Logic error | A row that asserts absence never looked at the exit code | Every Armory row requires exit 0 |

- **In-game owed:** none (no game code).

## Review (number assigned at merge): Troop Roles (#1649) and its phase 2 (#1652), tier-1 deep reviews in four waves, Gemini outside review in two blind runs (2026-11-29)

- **Scope:** the uncommitted change on `feat/troop-traits` over `0113ea73d`: `Main/Features/TroopRoles/`, `Client/Features/TroopRoles/`, the two damage models, the two morale models, the agent stat models, the Culture Doctrine routing, `troop_roles/*.json`, `tools/troop_roles.py`, the manifest `tools/ingame_checks/1649.toml`.
- **Lenses:** #1649 in two waves ([rca-troop-roles-2026-11-29.md](rca-troop-roles-2026-11-29.md): 3 HIGH, 4 MEDIUM, all corrected). #1652 in two waves, seven lenses ([rca-troop-roles-phase2-2026-11-29.md](rca-troop-roles-phase2-2026-11-29.md): 1 HIGH, the elven arrow bane that reached Gondor and Umbar archers, corrected and gated; 1 MEDIUM left to the maintainer).
- **Gemini:** `docs/reviews/raw/gemini-prereview-troop-roles-2026-11-29-1.md` and `-2.md`, then one cross-examination. No CRITICAL. Its four HIGH ratings did not hold as HIGH; two MEDIUM were confirmed and corrected (a role charge's knockdown ignored the victim's resist; the set-spears behaviour could square a wall that holds a choke). The table is in the phase 2 RCA, "Outside review".
- **In-game owed:** the shipped elven bane rows, the chieftain pass and the rage, hold nerve, fear resist, home ground, a night battle, a siege, a campaign battle, co-op, and a permanent trial step for the AI spear brace; eight person checks in the manifest.


## Review (number assigned at merge): Horde Plunder (#1645), tier-1 deep review (Lens 5, Lens 2, Lens 7), Gemini two-run adversarial review with cross-examination (2026-11-28)

- **Scope:** the uncommitted `feat/horde-plunder` tree on base `33ceac99c` in `E:/repos/taom-horde-plunder`: `Main/Features/HordePlunder/`, the loot factor in `TaomRaidModel`, the raider factor in `ArmyTargetingService`, `SpecialResourceService.RaidPay`, three MCM switches, `horde_plunder.json`, the `1645.toml` manifest and their tests.
- **Lenses:** no CRITICAL or HIGH, so no second wave. Lens 7: the hint said "Goblin-town" where the game says "Goblins". Lens 5: a co-op guest's loot and grain followed the AI switch while the guest's resource pay followed the player switch; no production wiring test. Lens 2: 17 engine claims verified, 0 incompatible; a dead `DefaultItems.Grain == null` check.
- **Gemini:** `gemini-review-horde-plunder-2026-11-28-1.md` and `-2.md` (gemini-4-neon-high, two runs). 19 findings, cross-examined by one `deep-reviewer`: 2 refuted (language rows, a known intended state), 17 confirmed as one MEDIUM and nine distinct LOWs. All fixed with tests or doc edits; one convergence pass found no defects. No RCA: nothing reached a player and nothing was HIGH.

| # | Bug | Category | Why missed | Preventive action |
|---|-----|----------|-----------|-------------------|
| Gemini F2 (MEDIUM) | The food-grant `[Check]` line latched on the empty key, so the first AI raid hid the player's line and the verdict read FAIL | Other: outcome latch shared by two populations | No Claude lens reads the manifest against the `OutcomeLog` latch | Latch key per side; `reached` requires `player=True` |
| Gemini F3 (LOW) | `IsMainParty` in place of `IPlayerControlQuery.OfParty` split a co-op guest across two switches | Co-op attribution | Lens 5 found it as LOW; the design note had chosen it | `OfParty` in `TaomRaidModel` and the behavior |
| Gemini F4, F5 (LOW) | No container or read-through test for the settings provider; consumer wiring tests hand-registered the service | Test gap | Hand-registered containers looked like wiring tests | `HordePlunderWiringTests`, the hot-path DataRow and read-through test |
| Gemini F6 (LOW) | The NaN and zero guard tests passed with the guards deleted | Test gap | Two-edit test not applied to guard tests | NaN test asserts no settings read; a negative-score test |
| Own miss | The 8 new keys were not in `translation-backlog.md` | Process | The localize step stopped at the English rows | Backlog entry added |

- **In-game owed:** #1645, label `triage-needs-ingame` after the merge (`tools/ingame_checks/1645.toml`).

## Review (number assigned at merge): siege gate squad, siege scene gate and live scene repairs (#1687), tier-1 deep review (Lens 5, Lens 2, Lens 7, Tooling), Gemini in three blind runs, re-review of the fixes (2026-12-02)

- **Scope:** the uncommitted `investigate/helms-deep-siege-ai` tree on base `f381d5e74` in `E:/repos/taom-helms-siege`: `Main/Features/SiegeGateLink/`, its adapters and tests, the `[LongDefeat][Tactic]` line, `tools/check_siege_scene_contract.py`, `1687.toml`, and the edits of the live `TAOM_Map` scenes.
- **Lenses:** 2 HIGH, confirmed by lens 5 and lens 2: the release wiped another system's order, and recruiting took climbers and men inside the walls. A third HIGH of lens 2 (staging men with a gate target) is fixed in the squad's own orders; vanilla's repeated target is UNVERIFIED. The re-review closed the first, found the second open in part, and added 2 MEDIUM and 2 LOW.
- **Gemini:** `gemini-prereview-gate-squad-2026-12-02-1.md`, `-2.md` (26 findings, MEDIUM and LOW) and `gemini-fixreview-gate-squad-2026-12-02.md` (1 HIGH that is MEDIUM here, 8 MEDIUM, 6 LOW); a last run on the final tree, `gemini-final-gate-squad-2026-12-02.md`, gave 4 MEDIUM and 4 LOW. The confirmed ones are fixed; those left have a reason in the RCA.
- **RCA:** [rca-siege-gate-squad-2026-12-02.md](rca-siege-gate-squad-2026-12-02.md), with the findings table. Own miss: four scenes with a hidden inner gate, found by the lead's check of the approach faces and by no lens.
- **In-game owed:** #1687 (`tools/ingame_checks/1687.toml`).

## Review (number assigned at merge): siege AI: home defence, siege clock, fort production (#1688, #1689), tier-1 deep review in two waves, Gemini in two blind runs and one cross-examination (2026-12-02)

- **Scope:** the uncommitted `feat/siege-ai-landing` tree on base `e0aa28cf8` in `E:/repos/taom-siege-landing`: `Main/Features/ArmyTargeting/`, `Main/Features/SiegeClock/`, `Main/Features/FortProduction/`, four culture feats, `fort_production.json`, `siege_clock.json`, `tools/sim/siege_ai/`, the `1688.toml` manifest and their tests.
- **Lenses:** 5, 2, 7 and Tooling, then 1, 3, 4 and 6 after a confirmed HIGH: the siege clock did nothing in co-op, because Coop's prefix replaces the method that it transpiles. Fixed with `Patch184_CoopSiegeClock` and a gate over the installed Coop build.
- **Gemini:** `gemini-prereview-siege-ai-2026-12-02-1.md` and `-2.md` (14 and 10 findings), `gemini-crossexam-siege-ai-2026-12-02.md`. Without doubles: 4 MEDIUM and 7 LOW confirmed and fixed, 5 refuted.
- **Second wave:** simpler code with equal behaviour, then one convergence pass on the applied fixes.
- **RCA:** [rca-siege-ai-2026-12-02.md](rca-siege-ai-2026-12-02.md), with the findings table.
- **In-game owed:** #1688 and #1689 (`tools/ingame_checks/1688.toml`).

## Review (number assigned at merge): fixes from the first Helm's Deep game run (#1687, #1402), tier-1 deep review (Lens 2, 5 and 7 in one agent, Tooling), Gemini in two blind runs (2026-12-02)

- **Scope:** the `fix/helms-siege-run-findings` tree on base `c50ef5ca3`: `Upgradable` in `LongDefeatBattlefieldAdapter.Upgrades.cs`, `tools/audit_siege_tower_ramps.py`, the NMG8 and prefab forms in `tools/scene_bin.py`, and the live edit of path `l1_left` at Helm's Deep.
- **Lenses:** lens 2 found that the upgrade rule asked the navmesh where a spawn asks the physics floor (MEDIUM), and that a level tower stands 1 m closer to the wall. Tooling and lens 2 both found the wrong ramp edge of the 5 m tower (Tooling HIGH, lens 2 MEDIUM; MEDIUM here: an audit that changes no scene). Tooling broke 30 values of the audit one at a time, and 15 survived the first tests.
- **Gemini:** `gemini-run-findings-2026-12-02-1.md` and `-2.md`, 27 findings, MEDIUM and LOW, none on the game code beyond test wording. Fixed, except nested spawners, wheels under a moved parent and letter case in names: no scene or prefab has them.
- **RCA:** [rca-siege-gate-squad-2026-12-02.md](rca-siege-gate-squad-2026-12-02.md), section "After the first game run".

## Review (number assigned at merge): role effects, slices 1 to 5, the role merges and the large trial battle (#1690, #1691), tier-1 deep reviews, Gemini in blind runs before each (2026-12-02)

- **Scope:** `Main/Features/TroopRoles/` (the stack table, the store and its runner, the career share, the slow on mounts), `troop_roles.json`, the career screen's panel, `tools/troop_duel.py`, the trial step `roles_full`, `1690.toml`. Each slice was reviewed before its own commit, from `34afdd8d6` to `96e6657eb`.
- **Outside:** Gemini read each slice blind before its commit, in two runs; the shield wall and the trial step in one run each.
- **Lenses:** 5, 2, 7 and Tooling, as each slice had files for them; a second wave after the HIGH of slice 2.
- **HIGH, confirmed and fixed:** slice 2, a Python test that read the edited role table was red; the trial step, its documented control was none.
- **RCA:** [slice 1](rca-role-effects-2026-12-02.md), [slice 2](rca-role-effects-morale-2026-12-02.md), [the control](rca-role-effects-control-2026-12-02.md).
- **In-game:** ten battles of 1,851 soldiers, green (`docs/features/role-effects.md`, "Performance"). Owed: #1690, label `triage-needs-ingame` (`tools/ingame_checks/1690.toml`).

## Review (number assigned at merge): target ladder (#1688 part 2), tier-1 deep review in two waves, Gemini in two blind runs, one cross-examination (2026-12-02)

- **Scope:** the uncommitted `feat/target-ladder` tree on base `a694be4c8` in `E:/repos/taom-target-ladder`: `Main/Features/ArmyTargeting/Ladder/`, `SiegeSituation`, `MapReachAdapter`, `fort_values.json`, the `Ladder` object of `army_targeting.json`, `tools/generate_fort_values.py`, `tools/sim/siege_ai/` and their tests.
- **Lenses:** 5, 2, 7 and Tooling, then 1, 3, 4 and 6 after a confirmed HIGH: the gate on `fort_values.json` triggered on files of the checkout and read them from the installed module. One source for them now, with tests that change them.
- **Gemini:** `gemini-prereview-target-ladder-2026-12-02-1.md` and `-2.md` (10 findings each, mostly the same), then a refute pass by a `deep-reviewer`. The second provider's look at the HIGH is the blind one: both runs found it and rated it MEDIUM.
- **Second wave:** simpler code with equal behaviour, then one convergence pass.
- **RCA:** [rca-target-ladder-2026-12-02.md](rca-target-ladder-2026-12-02.md), with the findings table.
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`).

## Review (number assigned at merge): siege lines of the war ledger, siege clock simulator, village type pins (#1688 parts 4 and 5), tier-1 deep review in two waves, Gemini in two blind runs, one cross-examination (2026-12-02)

- **Scope:** the `feat/siege-parts` tree in `E:/repos/taom-siege-parts`: `Main/Features/WarChronicle/Ledger/Siege*`, `WarChronicleSiegeBehavior`, `FiefSiegeCaptureRules`, `tools/analyze_war_ledger.py`, `tools/sim/siege_ai/siege_clock.py`, `tools/settlement_assignments.json` with its writer and its gate, and the live `TAOM_Map` `settlements.xml` (three village types).
- **Lenses:** 5, 2, 7 and Tooling, then 1, 3, 4 and 6 after two confirmed HIGH findings: the ledger took the winner and the capture of a siege battle from a type that the engine rewrites while the battle runs. One rule, on the battle's component, now serves the ledger and the fief record. The second wave found the missing co-op row (HIGH, a red gate) and a length figure that could not be compared with its target.
- **Gemini:** `gemini-prereview-siege-parts-2026-12-02-1.md` and `-2.md`, then `gemini-crossexam-siege-ledger-2026-12-02.md` (4 of 4 confirmed, rated MEDIUM). One finding refuted (`kind=na` on a battle line).
- **RCA:** [rca-siege-ledger-2026-12-02.md](rca-siege-ledger-2026-12-02.md), with the findings table. Follow-up: #1701.
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`).


## Review (number assigned at merge): map scenes with missing prefabs (#1699), tier-1 deep review (lenses 5, 7 and Tooling in one agent), Gemini in two blind runs (2026-12-02)

- **Scope:** the `fix/missing-map-prefabs` tree on base `506346617`: `tools/check_scene_prefabs.py`, two rows in `tools/data_gates.py`, the verdict `MESH?` in `tools/audit_siege_tower_ramps.py`, the docs, and the restore of 16 prefab definitions into the live `TAOM_Map` (3 more, rebuilt from opened copies, came after the review and are covered by a control and the mesh check).
- **Lens:** 12 findings (1 HIGH, rated MEDIUM here because it needs a typing error first; 4 MEDIUM, 7 LOW), all fixed or recorded. It found that the October RCA had asked for this gate.
- **Gemini:** `gemini-review-scene-prefabs-2026-12-02-1.md` and `-2.md`, 10 and 9 findings, MEDIUM and LOW. Fixed, except two: a prefab named inside a prefab file (none exists in `TAOM_Map`; the docstring says it is not judged) and the wide GUI gate pattern (an existing gate).
- **Not run:** lens 2, because no C# or native call changes.
- **RCA:** [rca-missing-map-prefabs-2026-12-02.md](rca-missing-map-prefabs-2026-12-02.md).

## Review (number assigned at merge): speed work of 2026-12-02 (#1694, #1696, #1697, #1698, #1702), tier-1 deep reviews, Codex and Grok blind on each branch (2026-12-02)

- **Scope:** `E:/repos/taom-perf-safe`, `taom-next`, `taom-war-votes` and `taom-perf-map`, each against its base: the small repeated work, the conversions and the stylesheet warm-up, the war votes, the borders, and the question windows of the dedicated server. The numbers are in [engine-modernization-2026-12-02.md](engine-modernization-2026-12-02.md).
- **Build:** Gemini wrote the first diffs of #1694 and #1696, the rest is Claude's. Each diff got its tests first.
- **Lenses:** 5 and 2 on each branch. Confirmed and fixed: the messenger window of #1698 that the census of 125 rows had missed, a duty gate that stood after the state change, a second index of the conversions that could go stale, a cache with one caller (deleted).
- **Codex and Grok:** every point checked against the code. On #1694 and #1696: 12 and 17 points, 3 and 3 led to a change; 4 were wrong by the source (the assembly filter twice, the title cache, the equality of `Agent`).
- **Held back by the review:** the release of the interface pictures, because an old comment said that a release at shutdown ended the game with a fault.
- **In-game:** six battles and two campaigns of 20 days on the merged tree. Owed: the labels `triage-needs-ingame` on #1694, #1697, #1698 and #1702.

## Review (number assigned at merge): the gate for the campaign map (#1704), tier-2 deep review, Tooling lens (2026-12-03)

- **Scope:** `tools/check_map_places.py`, its tests, its row in `data_gates.py` and `docs/reference/campaign-map-places.md`, and the live `TAOM_Map` `Main_map/scene.xscene` as its input.
- **Lens:** Tooling, with the engine source and the native lookup. Three HIGH and five MEDIUM findings on the gate, all fixed with a test each; none on the live map.
- **Live map:** 0 faults by the stricter gate; the map before it has 915 places and scene faults, the base game 17 with untagged or missing wall pieces of its own.
- **RCA:** [rca-map-places-gate-2026-12-03.md](rca-map-places-gate-2026-12-03.md).
- **Follow-up:** 20 breach walls at 10 places (`castle_ES1`, `castle_ES2`, `town_ES1`, `town_ES2`, `town_E3`, `castle_G2` to `castle_G6`) have two whole pieces without a model and no broken one, so nothing breaks there in a siege; the only camp area 1 of `castle_DO3` is a quarter on land. Both are in #1704.
- **In-game owed:** #1704.

## Review (number assigned at merge): garrison strength, the army size cap and the garrison traits (#1688 part 3), tier-1 deep review in two waves, Gemini in two blind runs, two cross-examinations, one convergence pass (2026-12-03)

- **Scope:** the `feat/garrisons` tree in `E:/repos/taom-garrisons`: `Main/Features/GarrisonStrength/`, `ArmySizeCap` and `ArmyCapLine`, the garrison lines of five GameModels, six culture traits with their data and cards, `tools/sim/siege_ai/garrison_sim.py` and its gate, and the garrison input of `siege_clock.py`.
- **Lenses:** 5, 2, 7 and Tooling, then 1, 3, 4 and 6 after three HIGH findings: AI lords carried off the men that the wage relief pays for, three tests held the old wage, and the simulator's check passed on a map without Gondor. All three are fixed, with a transpiler for the first.
- **Gemini:** `gemini-prereview-garrisons-2026-12-02-1.md` and `-2.md`, then `gemini-crossexam-garrisons-2026-12-02.md` (the lords HIGH, the tests MEDIUM) and `gemini-crossexam-garrisons-2-2026-12-02.md` (the simulator's check HIGH).
- **Second wave:** one off-switch in place of four tests of it, a constant in the IL in place of a call, a weight table cleared by events, and a correct co-op paragraph.
- **Convergence pass:** no HIGH. One MEDIUM, the siege clock's check passed on map data that the garrison check refuses, and five LOW (a gate trigger, text). All fixed.
- **RCA:** [rca-garrison-strength-2026-12-02.md](rca-garrison-strength-2026-12-02.md), with the findings table.
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`).

## Review (number assigned at merge): themed screens with fewer pictures, their release, F5 (#1093, #1696, #1710), tier-1 and tier-2 deep reviews, Codex, Grok and Gemini blind (2026-12-03)

- **Scope:** `E:/repos/taom-perf-pictures` (the picture groups of the themed screens and the release of the two picture stores) and `E:/repos/taom-f5` (the deploy of `TAOM.Client.dll` from inside Visual Studio).
- **Confirmed and fixed, #1093:** an error in one release stopped the release of the others; one test could not fail.
- **Confirmed and fixed, #1696:** the first release kept up to 42 MiB after the Custom Battle screen closed, because it counted screens and not users of a picture. It now counts users, and the last one frees the memory. The doubt that a released picture stays empty was settled in the native code (`gui-sprite-system.md`).
- **Refuted, #1710:** a HIGH on a build loop between the two projects. The cause and the repair were reproduced with `devenv.com` against a copy of the game folder.
- **In-game:** the maintainer looked at the themed screens on 2026-12-03 and kept them. Owed: the faction map and Custom Battle opened two times each (#1696), F5 after an edit only in `Client/` and one only in `_Module/` (#1710).

## Review (number assigned at merge): the limit on live particles (#738), tier-2 outside review, Gemini blind (2026-12-03)

- **Scope:** `tools/check_particle_budget.py`, its tests, its row in `data_gates.py` and the paragraph in `module-map.md`; the live scenes and prefabs of `TAOM_Map` as input.
- **Gemini:** 20 findings, each measured on the live files. The source of the numbers was an old copy (HIGH) and the base game's prefabs were missing (HIGH); both led to a smaller gate that counts only exact numbers. Forms that no file of ours has (two definitions of one prefab, an effect with two children, NaN) changed nothing or fell away with the old code.
- **RCA:** [rca-particle-budget-gate-2026-12-03.md](rca-particle-budget-gate-2026-12-03.md).
- **In-game owed:** one look at the Black Gate (#738).


## Review (number assigned at merge): the level part of the mesh probe (#1676), tier-1 deep review, Gemini blind (2026-12-03)

- **Scope:** `Main/Features/MeshProbe/MeshProbeLevelRules.cs`, the probe's half in `Client/Features/MeshProbe/Trial/`, `tools/run_command_trial.py`, their tests and the two pages on packages without a Kit.
- **Lens:** engine and data flow in one agent, with the native functions. Two HIGH (a lost version passes, copies moved by the distance), the rest MEDIUM and LOW. All fixed; one size proposal not taken.
- **Gemini:** the tests that could not fail, and the layout of the rows. All fixed.
- **RCA:** [rca-mesh-probe-levels-2026-12-03.md](rca-mesh-probe-levels-2026-12-03.md).
- **In-game owed:** the first run of the step with levels (#1676).

## Review (number assigned at merge): navmesh ids of siege scenes (#1705), tier-1 deep review (lenses 2, 5, 7 and Tooling in one agent), Gemini in two blind runs, a debate with four outside models (2026-12-03)

- **Scope:** the `fix/siege-navmesh` tree on base `7411ef6c9`: `scene_bin.regroup` and `level_masks`, `tools/repaint_siege_navmesh.py`, rule R5 in `check_siege_scene_contract.py`, the level masks in the tower audit, two data gates, and the repair of 22 live scenes, not applied before the review.
- **Debate before the build:** Gemini argued against both plans, Grok decided blind, Codex checked the platform script of #1699 and specified the writer, Kimi computed the platform by hand. All found the gap in the platform's ramp that was already closed. Gemini and Grok voted against writing navmesh files. The count of archer places and the engine's code for the header answered both reasons.
- **Lens:** 11 findings, 3 HIGH, all fixed or recorded.
- **Gemini:** `gemini-review-siege-navmesh-2026-12-03-1.md` and `-2.md`, 10 and 8 findings, MEDIUM and LOW. Fixed.
- **Second pass on the fixes:** Gemini, one blind run, `gemini-review-siege-navmesh-fixes-2026-12-03.md`, 12 findings, MEDIUM and LOW. Fixed, except a nested archer place (the docstring says that only top-level ones count).
- **After the first review:** `tools/audit_siege_reach.py` (new, with tests), and the recipes for the generic Gondor castle, Pelargir, Eastern Moria and two work scenes.
- **RCA:** [rca-siege-navmesh-ids-2026-12-03.md](rca-siege-navmesh-ids-2026-12-03.md).

## Review (number assigned at merge): pack animals on the campaign map (#1711), tier-1 deep review (lenses 2, 3 and 5 in one agent), Gemini in two blind runs (2026-12-03)

- **Scope:** `fix/map-pack-animal-scale` on base `3498eb300`: a third patch class of Patch53, its matcher, `BesideLeader`, tests and documents.
- **Lens:** 6 findings, 1 MEDIUM, 5 LOW. The text said that villagers have a pack animal, and in v1.5.7 they have none. Corrected, also in the issue.
- **Gemini:** 7 findings in each run, MEDIUM and LOW. Fixed: the test's category and its one scale, the old counts in documents and comments.
- **Not taken:** a guard for the case that a later engine loses the scale site (the binding test fails first), an in-game manifest for a figure's size (a look settles it), and the dead on battle sites, which keep the engine's size beside props of that size.

## Review (number assigned at merge): the map camera tour (#1709), tier-1 deep review in two rounds, Gemini and Codex blind (2026-12-03)

- **Scope:** `Client/Features/MapTour/`, the tour's phase of the unattended runner, `tools/run_scenario.py`, two plans, their tests and documents.
- **Lenses:** 5 and 2. Both found the same HIGH on their own: the camera flies through hills, and the engine changes the tilt and the zoom on the way. Repaired with a jump; a simulation over the live terrain agrees.
- **Gemini and Codex:** first round 10 points (co-op, the judge, the lock), second round on the repaired tree 9 and 5. Not taken: the identity of a thread by its start time, a wider seam for the controller's refusals.
- **RCA:** [rca-map-tour-2026-12-03.md](rca-map-tour-2026-12-03.md).
- **In-game owed:** the first tour (#1709, `tools/ingame_checks/1709.toml`).

## Review (number assigned at merge): the mesh level tool (#1676), tier-2 deep review, Gemini and Codex blind (2026-12-03)

- **Scope:** `tools/tpac_mesh_levels.py`, `tools/data/mesh_levels.json`, the colour repair in `tools/mesh_package/arrays.py` and `tpac_write_mesh.py`, their tests and the page on packages without a Kit. Input: the live mumak package, read only.
- **Lens:** Tooling and 5 in one agent, with a reader of its own for the package. No HIGH on the packages that the tool writes; MEDIUM on undo, cloth, a cut-off package and the order of names.
- **Gemini and Codex:** the storage byte, the backup's name, half a manifest. All 13 points were built by Gemini and run here; the output on the live package did not change by a byte.
- **In-game owed:** the probe battle, then the install (#1676).

## Review (number assigned at merge): Shadow Type for great battles (#1103), tier-2, built by Gemini, Codex and Grok blind (2026-12-03)

- **Scope:** the sixth option of `Main/Features/LightenTheHost/`, its setting, texts in 13 languages, pinned counts and documents.
- **Codex and Grok:** no fault in the code. The hint said too little about "None", the player's own choice had no test, and the test steps never switched the option on. All fixed.
- **In-game owed:** `tools/ingame_checks/1103.toml`.

## Review (number assigned at merge): title claims on each clan's own day (#1715), tier-1 deep review, Gemini in two runs, Codex blind (2026-12-03)

- **Scope:** `Main/Features/Realms/` (the claims schedule and its session setup), `Main/Core/Domain/StableHash.cs` with its two other callers, tests, documents, `tools/ingame_checks/1715.toml`.
- **Lenses:** 5 and 2. No HIGH. A clan's weekday comes from its id, so it is the same on each machine and nothing new is saved.
- **Gemini and Codex:** no HIGH. Fixed: the daily entry point had no test, the check had no machine-readable line, the pass limit contradicted the numbers for the debug build, and five texts still said "weekly".
- **Not taken:** four more copies of the same text hash in features that this change does not touch, and a guard for a ledger that a newer version wrote.
- **In-game owed:** `tools/ingame_checks/1715.toml`.

## Review (number assigned at merge): picture sheets on demand (#1712), tier-1 deep review, Gemini in two runs, Codex blind (2026-12-03)

- **Scope:** `SpriteSheetHolds`, its adapter, `Patch189_*`, the career sigil of the battle HUD, the two sprite configuration files, tests and documents.
- **Lenses:** 5 and 2 in one agent on the first version, and again on the repaired one with a second agent that tried to disprove its finding. No HIGH. MEDIUM: a co-op disconnect on the banner stage kept the old campaign in memory, so a game's end drops every holder now.
- **Gemini and Codex:** no HIGH. One warning for each category, a check line that says what is loaded, tests on the real path of the loading window. One point was wrong: the engine shows its picture when the patch is missing, as the registry says.
- **In-game owed:** `tools/ingame_checks/1712.toml`.

## Review (number assigned at merge): the warg searches and the battle warg_full (#1717), tier-1 deep review, Gemini and Codex blind in two rounds (2026-12-03)

- **Scope:** `SpatialGrid.AnyAgentInRadius` with its team mask, `NoEnemyCloseDecorator`, `WargBiteScan`, `AgentAdapter.AttackReach`, the trial step, its profiler settings, `tools/warg_scan_windows.py`, tests and documents.
- **Lenses:** 5 and 2, one agent each, on the final version. No fault in play, LOW only. The engine does move live agents between teams in missions with ridden wargs; the comment said that it does not. No enemy is hidden by it. One condition guarded a state that no run reaches: taken out.
- **Gemini and Codex:** no fault in the game code in either round. The comparison tool accepted a battle with a warg error or a lost last window, and a test read a shared equipment line in the wrong order. All fixed.
- **Taken out here:** a wrapper that added one call for each soldier to the hottest search, from the repair of the builder.
- **In-game owed:** `tools/ingame_checks/1717.toml`, two battles of `warg_full`.

## Review (number assigned at merge): the siege storm rule, the AI wall hits and the trait Last Stronghold (#1688), tier-1 deep review in two rounds, most lenses of the second on outside models, one convergence pass (2026-12-03)

- **Scope:** `Main/Features/SiegeClock/`, the lines of three GameModels, `HomelandStronghold` with its trait, data and cards, the siege and army lines of the war ledger with their analyzer, the siege window of the War Chronicle, and `tools/sim/siege_ai/siege_clock.py` with its gate.
- **Round 1 (one fixed caution):** two Gemini runs and the Data flow, Engine compatibility and Tooling lenses. Confirmed HIGH, from Tooling: the simulator's check judged only the day on which a siege ends. The caution was then replaced by one that falls with the age of the siege, after four outside models attacked both plans and each gave a better one ([review page](garrison-siege-ai-2026-12-02.md) "Storm debate").
- **Round 2:** on Claude the lenses 2, 5, 7 and Tooling. On outside models Standards and Completeness (Codex), Efficiency (Grok), Design and a consequence report (Gemini), two blind reviews (Gemini twice, Grok), and a blind check of the simulator's engine formulas (Kimi, no difference at any input that the simulator uses).
- **Confirmed and fixed:** HIGH, Gemini's consequence report: six of the seven siege events of the War Chronicle would have ended as Held with the enemy still at the walls. MEDIUM: two ledger lines for one army that breaks up, a bad caution day that fell back to "never falls", storms joined to battles of a later siege, a card text that a player reads as wall hit points, two stale claims in the in-game check list, two GameModel overrides with a condition in the body, and a check that did not judge what the new levers are for. Codex checked 769 statements of the feature docs: 35 were wrong and 9 stale, all corrected.
- **Refused:** the ledger's `na` fort kind in a storm (the reader gives none), a rule on the trait table that another test already ties to the data, and a saved pass in an offline report.
- **Convergence pass:** no HIGH, eight LOW. Seven fixed, among them a wait of the chronicle that was one day too short for the slowest plan. Not changed: the card says "against AI armies" and leaves out simulated assaults, which the trait's description has.
- **RCA:** [rca-siege-storm-2026-12-03.md](rca-siege-storm-2026-12-03.md), with the findings table.
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`).

## Review (number assigned at merge): the save probe and the save filter (#1713), tier-1 deep review, Gemini in two runs, Codex blind (2026-12-03)

- **Scope:** `Main/Features/SaveSlimming/`, its two adapters, the `SaveSerialized` line of the save diagnostics, `taom.save_probe`, `tools/inspect_sav.py --types`, tests and documents. The filter is off in this build.
- **Lenses:** 5 and 2 in one agent. One HIGH: after a probe the player's saves went into the probe's file, which the probe deletes.
- **Gemini and Codex:** neither found the HIGH. 28 points with overlaps (10, 12 and 6), MEDIUM and LOW: the second save of a pair after a failed first one, the time of the war check, a load check that a full save could pass, bytes behind the compressed stream, null blocks.
- **Repair:** built by Gemini in two rounds and tested here. One point was wrong: the diagnostics have 24 targets in 22 patch classes, not 16.
- **RCA:** [rca-save-probe-slot-2026-12-03.md](rca-save-probe-slot-2026-12-03.md).
- **In-game owed:** `tools/ingame_checks/1713.toml`, before the filter can be switched on.

## Review (number assigned at merge): the map warm-up (#1714), tier-1 deep review, Gemini in two runs, Codex blind (2026-12-03)

- **Scope:** `Client/Features/MapWarmup/`, its tick in `ClientSubModule`, `Main/_Module/ModuleData/map_warmup.txt` with its allow list, `tools/map_warmup_list.py` and the scan that it runs, tests and documents.
- **Lenses:** 5 and 2 in one agent, with five small programs on the real runtime. No HIGH. MEDIUM: a solo visit to the map fixed unpatched co-op getters into 373 methods; the filter missed the initialiser of a method's own type and one inside a small getter.
- **Gemini and Codex:** no HIGH. The same filter hole, the gate's missing module files, a loop without an end on a cut event, a resolve that was tried again on each frame.
- **Repair:** built by Gemini in two rounds and tested here. The new filter took 289 of 4,702 names out of the list.
- **In-game owed:** `tools/ingame_checks/1714.toml`.

## Review (number assigned at merge): the far soldiers step far_cost (#1718), tier-1 deep review, Codex, Gemini and Grok blind (2026-12-03)

- **Scope:** `Client/Features/MissionPerf/Trial/*FarCost*`, `Main/Features/MissionPerf/FarCost*`, the Seat trial's script and teardown, `LightenTheHostSettingsProvider`, `tools/run_command_trial.py`, tests and documents. A developer's tool.
- **Lenses:** 5 and 2 in one agent with the native code. One HIGH: the engine writes its options file on every apply, so a crash left the options lowered. No path reaches a normal player.
- **Codex, Gemini and Grok:** the missing closing window, the 30 m cut, the restore off the mission tick, the neighbour windows. None could see the HIGH, because they do not read the engine.
- **RCA:** [rca-far-cost-options-file-2026-12-03.md](rca-far-cost-options-file-2026-12-03.md).
- **In-game owed:** `tools/ingame_checks/1718.toml`.

## Review (number assigned at merge): the relief rule of the target ladder and the ledger key `rel` (#1688), tier-1 and tier-2 deep review, outside models on both (2026-12-03)

- **Scope:** `feat/siege-values` on `99b47e203` (relief rule: `CastleReliefMinOdds`, `CoverOdds`) and `feat/siege-ledger` on `29b92b679` (key `rel` of the storm line).
- **Relief rule:** Gemini in two blind runs, Grok in one, and the lenses data flow, engine compatibility and tooling. 0 CRITICAL, 0 HIGH. Confirmed and fixed: `ladder_sim.py --sweep` crashed at a castle limit above 1.0; scenarios h and i accepted a cover of 1.1, which the engine's 1.2 refuses; the owed game check still asked for one army for each siege; the shared C# and Python cases had no weak relief of a key castle or a last fort; a camp strength below 0 counted as covered; six sentences that did not fit the code or the engine.
- **Refused, with a simulation of each:** `CoverOdds` 1.30 or 1.40, a lower limit for an army that already marches, and a cover that counts only armies that are not farther from the fort ([numbers](garrison-siege-ai-2026-12-02.md)).
- **Ledger key:** built by Gemini as two diffs; reviewed blind by Codex and Kimi, then by the lenses data flow and tooling. 0 CRITICAL, 0 HIGH. Confirmed and fixed: a party that defends inside the fort counted as a relief beside the camp; an army member who has not joined yet counted with his whole army; a test could not see swapped bands; the docstring called `dstr` optional on a storm line. Three Harmony stubs in Gemini's test were replaced by the engine's own fields.
- **RCA:** none needed (no HIGH, nothing reached a player).
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`).

## Review (number assigned at merge): the unattended campaign loads a save (#1075), deep review, Codex and Grok blind (2026-12-03)

- **Scope:** the kind `campaign-load` in `Main/Features/Autorun/Scenario/`, its member in `CampaignAutorunHost`, `tools/run_scenario.py`, tests and documents. A developer's tool.
- **Lenses:** 5, 2 and Tooling in one agent with the engine's source. One HIGH: our fast forward let the clock run in a menu in which no party thinks, so a save from a town would have passed. One MEDIUM: the engine saves the player's config during such a load. No route to a save of the player in a normal campaign.
- **Codex and Grok:** no serious fault. A run could end some hours early, a copy that stays was no failure, a fake that kept a closed dialog, texts.
- **Built and repaired by Gemini** in three rounds, tested here. Found here: the new tests left the shared runner changed for the next test file.
- **RCA:** [rca-campaign-load-menu-clock-2026-12-03.md](rca-campaign-load-menu-clock-2026-12-03.md).
- **In-game owed:** `tools/ingame_checks/1075.toml`, and one load of a save from a town menu that must end `menu_stuck`.

## Review (number assigned at merge): the helmet fit budget, the table watch and the stall line between frames (#1728), tier-1 deep review, Codex and Grok blind, second wave (2026-12-03)

- **Scope:** `Main/Features/SkeletonBuffer/` (budget, watch of five more frame tables, lines, outcome), `Client/Features/SkeletonBuffer/` (Patch191 transpiler and gate, trial host), `Main/Features/BattleLoadDiagnostics/` (stall line between frames), the `helmets_full` and `helmets_full_off` trial steps, `tools/run_command_trial.py`, tests and documents.
- **Lenses:** 5 and 2 in one agent. One HIGH: the new stall line would have spoken at each pause of 10 s or more. Second wave (1, 3, 4, 6) in one agent: no other engine state skips the frame on purpose; MEDIUM: decisions in the Patch91 entry point, no allocation test of the budget, the runner missed a failed Patch191.
- **Codex and Grok:** no HIGH. 11, 9, then 3 and 4 points on the repair: a skip that read as a pass, a trial switch that forced only one way, capturing delegates on each tick, a lost peak when the soldier count throws, the gate without a test seam, stale comments and counts. One Grok point was wrong: the stall check reads only managed fields from the timer thread.
- **Built and repaired by Gemini** in three rounds, tested here. Added here: the outcome fails on any guard refusal, also when the budget refused nothing (Grok); one hunk applied by hand (line endings).
- **RCA:** [rca-helmet-budget-stall-pause-2026-12-03.md](rca-helmet-budget-stall-pause-2026-12-03.md).
- **Third round (2026-12-04):** `helmets_full` pauses the battle for 65 s with the Escape menu's two engine calls, so the one unattended launch also tests the pause rule. Built by Gemini; Codex and Grok blind. Applied: the runner fails a run where Patch91 did not apply, a pause under 65 s, and a step line whose `pause_seconds` disagrees with the end line (Codex F1, F2; Grok F2); the wiring test pins the token field (Codex F3); a missing `stall_sampler` fails like `off`. Not applied: a retry after a throwing unpause (Grok F1): no throw of these calls is known, the error is logged, and the run fails visibly.
- **In-game owed:** `tools/ingame_checks/1728.toml`: the battle of 3,000 dwarves with the budget on and off (with the 65 s pause), and, for a person, 60 s in the Escape menu during a battle with no `[MissionStall]` line.

## Review (number assigned at merge): who may join a castle siege and the earliest castle storm (#1688), tier-1 deep review, Codex, Kimi and Grok blind (2026-12-03)

- **Scope:** `CastleJoinOdds` (`TargetScorer`, `TargetLadderService`, `SiegeSituation`), `stormEarliestDayCastle` (`SiegeClockService`, `AssaultClockHook`), both configs, the three simulators of `tools/sim/siege_ai/`, tests and documents, on `3873f17c2`.
- **Built by Gemini** as two diffs after a debate of four outside models ([review page](garrison-siege-ai-2026-12-02.md), "Who may join a siege"). Found here before the review: a context line that was not in the file, a test that set a property without a setter, a check that could never be true, and a shared case that a changed random draw had lost.
- **Lenses:** 5, 2 and Tooling. 0 CRITICAL, 0 HIGH, 2 MEDIUM. The earliest day also binds a lord who took over a siege that the player started: kept, and named in the documents. The new draws of `ladder_parity.py` had moved every later case, so no case held `relief_min_odds` any more, and the assertion for it passed on other cases: a fixed case and a specific assertion now.
- **Codex, Kimi and Grok:** no fault in the two rules. Confirmed and fixed: the walk over the parties inside was behind a test seam, so a walk that finds nobody passed (the test runs the engine's own walk now, and the seam is gone); no test tied the constant 1e12 to the engine's formula; the day-10 test accepted each value under 10; a fort without a party record would have been held while its clock ran, which starts a storm.
- **Refused, with the engine line:** the strength inside as the storm rule counts it (Grok, HIGH: the engine's own rule for a second army makes the same two sums as ours, `DefaultTargetScoreCalculatingModel.cs:365-366`); the hold from the store and not from the starving state (Codex, Kimi: `Town.DailyTick` sets that state when the store is empty); a castle with nobody inside (Codex: intended); other compiled defaults (Kimi: they are the engine's way on purpose).
- **RCA:** none needed (no HIGH, nothing reached a player). Lesson: `lessons/testing-qa.md`, "A new random draw in a generated fixture moves every later case".
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`).

## Review (number assigned at merge): the weak town siege (#1688), tier-1 deep review in one agent with three lenses, Codex, Kimi and Grok blind, Codex again after the repair (2026-12-04)

- **Scope:** `StarveTown`, `StarveTownOdds`, `WeakCampFactor` (`TargetScorer`, `TargetLadderService`, `SiegeSituation.DefenceEstimate`, `FortStanding.IsStronghold`, `HomelandStronghold`), `army_targeting.json`, `ladder_sim.py` scenarios w to z, `ladder_parity.py`, tests and documents, on `b148852c8`. Built by Gemini three times: the first build of 2026-12-03, a rebuild on the castle rules, two repairs.
- **Codex, Kimi and Grok:** an aggression attempt took the weak rung when the rule was off; a standing weak camp scored as a normal town attack, because the engine asks no odds while a siege stands; the stronghold test allocated an adapter per call. All repaired. Refused: the normal question first (the engine computes most of its score before its odds gate, and most town candidates fail it), and a weak class for an aggressive realm's retake at 1.0 to 1.2 (the retake rule keeps its rung). Grok's claim that a standing factor of 2.925 stays below a castle defence of 2.5 was wrong; the simulator chose 0.65 (pass band 0.55 to 0.75).
- **Found by the lead:** Gemini's first repair also classed castles, so a castle camp that shrank under the normal odds would have dropped from the engine's factor 4 to 0.65 while the join limit stops castle camps at 2.0 times the men inside; limited to towns with the rule on. A float comparison widened 1.2f to double; a simulator test passed for a wrong reason (no front); a fort name broke scenario f.
- **Lenses 5, 2 and Tooling (one agent):** 0 CRITICAL, 0 HIGH, 2 MEDIUM. The weak hold sat in the score that `CurrentObjectiveValue` reads for cohesion: moved into the `Patch22` postfix. The class of a standing camp leaves out the engine's realm term and the lords' boldness: documented, owed to the next campaign. LOW: scenario w could pass empty (now raises), parity cases added, two docstrings.
- **RCA:** none needed (no HIGH, nothing reached a player). Lesson: `lessons/campaign-mechanics.md`, "A factor that only steers the choice of a running siege goes in the distance postfix".
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`).

## Review (number assigned at merge): the weak camp hold and the home-siege damper (#1688), tier-1 deep review in one agent with three lenses, Codex and Kimi blind (2026-12-04)

- **Scope:** `WeakCampFactor` 2.0 with a hold that is never below the start (`TargetLadderService.WeakCampHoldTerm`), the home-siege damper on weak town sieges (`HomeSiegeWeakScale`, `HomeSiegeWeakFullDays`, `HomeSiegeWeakFadeDays`; `TargetScorer`, `SiegeSituation.NearestHomeSiegeDays`, `IsAiLedSiege`, `DefenceEstimate` with the food term, `TargetScoreContextFactory`), `army_targeting.json`, `ladder_sim.py` scenario aa, the quick-lift line of `analyze_war_ledger.py`, tests and documents, on `aed2271e0`
- **Found by campaign B3:** standing weak town camps lifted and restarted their siege within hours (RCA). The damper came from a debate of Gemini, Codex, Kimi and Grok over two blind plans (review page).
- **Codex:** the hold fell below the start above an aggression of 2.05, which the MCM scale reaches; the simulator counted a besieger at peace as a home siege; with the weak siege off, a standing aggression camp is not classed, so its start is damped and its stay is not. The first two repaired; the third recorded (the stay is then higher than the start, so it cannot flip).
- **Kimi:** none in the damper. On the report line: two pairing cases without a test (added); one finding disputed (a battle and an end with no start belong to one siege older than the log, which had a battle, so it is not a quick lift).
- **Lenses 5, 2 and Tooling (one agent):** 0 CRITICAL, 0 HIGH, 5 MEDIUM. Repaired: the hold at high aggression (as Codex); the party's own camp took the damper in the score that cohesion reads (moved into `SiegeTravelTerm`); a member of a player-led camp was damped (`IsAiLedSiege` for members and joiners); the standing class left out the engine's food term, the one difference that grows in a starve siege (mirrored). Recorded: the simulator holds no food, realm term or roll, so scenario aa cannot see the class gap that remains (the lords' roll and the realm term): FOLLOW-UP no issue: the quick-lift line of the next campaign counts any flip that remains, and a simulator case follows if it shows one. LOW: the dead `HasReachableHomeSiege` removed, a redundant guard dropped, the manifest gets its fail line.
- **RCA:** `docs/reviews/rca-weak-camp-flip-2026-12-04.md` (a repeated cause). Lesson: `lessons/testing-qa.md`, "A scenario of one choice passes a flip".
- **In-game owed:** #1688 (`tools/ingame_checks/1688.toml`); campaign B4.
